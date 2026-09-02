using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

/// <summary>
/// <c>PACKET_SPEC.md</c>대로 말하는 <b>가짜 서버</b>입니다. C++ 서버가 준비되기 전에도
/// 클라이언트를 실제 소켓으로 관통 검증하기 위한 것입니다.
///
/// 중요한 점: 이 서버는 클라이언트의 <see cref="PacketCodec"/>을 <b>쓰지 않고</b> 명세만 보고
/// 바이트를 직접 해석·조립합니다. 클라이언트 코덱으로 읽고 쓰면 클라이언트가 혼자 틀린 규격을
/// 써도 통과해버리기 때문입니다. 즉 이 파일은 C++ 서버가 해야 할 일을 C#으로 먼저 적어둔 것이고,
/// 백엔드는 이 동작을 그대로 구현하면 됩니다.
///
/// 헤더 (Little Endian, 4 bytes): <c>size(u16)</c> | <c>packetId(u16)</c>
/// </summary>
internal sealed class SpecCompliantTestServer : IDisposable
{
    /// <summary>수신한 프레임 한 개입니다(헤더 파싱 결과 + 본문).</summary>
    internal sealed class ReceivedFrame
    {
        public ReceivedFrame(ushort packetId, uint sequence, byte[] payload, byte[] rawFrame)
        {
            PacketId = packetId;
            Sequence = sequence;
            Payload = payload;
            RawFrame = rawFrame;
        }

        public ushort PacketId { get; }
        public uint Sequence { get; }
        public byte[] Payload { get; }

        /// <summary>헤더를 포함해 선으로 실제로 도착한 바이트 전부입니다.</summary>
        public byte[] RawFrame { get; }
    }

    public const int HeaderSize = 4;

    private readonly TcpListener _listener;
    private readonly Thread _thread;
    private readonly List<ReceivedFrame> _received = new List<ReceivedFrame>();
    private readonly object _gate = new object();
    private volatile bool _running = true;
    private volatile TcpClient _client;

    public SpecCompliantTestServer()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;

        _thread = new Thread(Run) { IsBackground = true, Name = "SpecCompliantTestServer" };
        _thread.Start();
    }

    public int Port { get; }

    /// <summary>요청 프레임 하나를 받아 돌려줄 응답 프레임을 만듭니다. null이면 응답하지 않습니다.</summary>
    public Func<ReceivedFrame, byte[]> Responder { get; set; }

    /// <summary>true면 응답을 두 조각으로 쪼개 보냅니다 — 클라이언트의 재조립을 강제로 시험합니다.</summary>
    public bool SplitResponses { get; set; }

    public IReadOnlyList<ReceivedFrame> ReceivedFrames
    {
        get { lock (_gate) { return _received.ToArray(); } }
    }

    /// <summary>연결된 클라이언트에게 서버가 먼저 보냅니다(브로드캐스트 시험용).</summary>
    public void Push(byte[] frame)
    {
        TcpClient client = null;
        for (int waited = 0; waited < 1000; waited += 5)
        {
            client = _client;
            if (client != null && client.Connected) break;
            Thread.Sleep(5);
        }
        if (client == null || !client.Connected) return;
        NetworkStream stream = client.GetStream();
        stream.Write(frame, 0, frame.Length);
        stream.Flush();
    }

    public void CloseClient()
    {
        try { _client?.Close(); } catch { /* 테스트 종료 경로 */ }
        _client = null;
    }

    public bool WaitForFrames(int count, int timeoutMilliseconds = 3000)
    {
        int waited = 0;
        while (waited < timeoutMilliseconds)
        {
            lock (_gate) { if (_received.Count >= count) return true; }
            Thread.Sleep(5);
            waited += 5;
        }

        lock (_gate) { return _received.Count >= count; }
    }

    // ------------------------------------------------------------ 프레임 조립

    public static byte[] BuildFrame(ushort packetId, uint sequence, byte[] payload)
    {
        payload = payload ?? Array.Empty<byte>();
        byte[] frame = new byte[HeaderSize + payload.Length];
        WriteUInt16(frame, 0, (ushort)frame.Length); // size는 헤더를 포함한 전체 크기
        WriteUInt16(frame, 2, packetId);
        Buffer.BlockCopy(payload, 0, frame, HeaderSize, payload.Length);
        return frame;
    }

    /// <summary>901 LoginResponse: <c>result(u16)</c> + <c>playerIdentifier(u64)</c></summary>
    public static byte[] BuildLoginResponse(uint sequence, ushort result, ulong playerId)
    {
        byte[] payload = new byte[10];
        WriteUInt16(payload, 0, result);
        WriteUInt64(payload, 2, playerId);
        return BuildFrame(901, sequence, payload);
    }

    /// <summary>902 HeartbeatRequest: payload 없음.</summary>
    public static byte[] BuildHeartbeatRequest() => BuildFrame(902, 0u, null);

    /// <summary>1021 HostChangedNotification: <c>newHostPlayerIdentifier(u64)</c>, sequence 0</summary>
    public static byte[] BuildHostChangedNotification(ulong newHostPlayerId)
    {
        byte[] payload = new byte[8];
        WriteUInt64(payload, 0, newHostPlayerId);
        return BuildFrame(1021, 0u, payload);
    }

    /// <summary>900 LoginRequest의 본문에서 닉네임을 꺼냅니다(서버가 할 일을 흉내낸 것).</summary>
    public static string ReadNickname(byte[] payload)
    {
        if (payload.Length < 1) throw new InvalidOperationException("payload가 비었습니다.");
        int length = payload[0];
        if (payload.Length != 1 + length)
            throw new InvalidOperationException(
                $"선언 길이 {length}와 실제 payload {payload.Length - 1}가 다릅니다.");
        return Encoding.UTF8.GetString(payload, 1, length);
    }

    // ------------------------------------------------------------------ 루프

    private void Run()
    {
        try
        {
            _client = _listener.AcceptTcpClient();
            NetworkStream stream = _client.GetStream();
            byte[] buffer = new byte[8192];
            List<byte> accumulated = new List<byte>();

            while (_running)
            {
                int read = stream.Read(buffer, 0, buffer.Length);
                if (read <= 0) break;

                for (int i = 0; i < read; i++) accumulated.Add(buffer[i]);

                // 명세대로 프레임을 분리한다: 헤더 8바이트를 읽고 size만큼 모였는지 본다.
                while (accumulated.Count >= HeaderSize)
                {
                    int size = accumulated[0] | (accumulated[1] << 8);
                    if (size < HeaderSize) throw new InvalidOperationException($"size {size} < 헤더 8");
                    if (accumulated.Count < size) break;

                    byte[] frame = accumulated.GetRange(0, size).ToArray();
                    accumulated.RemoveRange(0, size);

                    ushort packetId = (ushort)(frame[2] | (frame[3] << 8));
                    uint sequence = 0;
                    byte[] payload = new byte[size - HeaderSize];
                    Buffer.BlockCopy(frame, HeaderSize, payload, 0, payload.Length);

                    ReceivedFrame received = new ReceivedFrame(packetId, sequence, payload, frame);
                    lock (_gate) { _received.Add(received); }

                    byte[] response = Responder?.Invoke(received);
                    if (response != null) Send(stream, response);
                }
            }
        }
        catch (Exception)
        {
            // 테스트 종료로 소켓이 닫히면 여기로 온다. 검증 대상이 아니다.
        }
    }

    private void Send(NetworkStream stream, byte[] response)
    {
        if (!SplitResponses)
        {
            stream.Write(response, 0, response.Length);
            stream.Flush();
            return;
        }

        // 헤더 중간에서 끊어 보낸다 — 클라이언트가 헤더조차 한 번에 못 받는 상황을 만든다.
        int first = Math.Max(1, Math.Min(3, response.Length - 1));
        stream.Write(response, 0, first);
        stream.Flush();
        Thread.Sleep(30);
        stream.Write(response, first, response.Length - first);
        stream.Flush();
    }

    public void Dispose()
    {
        _running = false;
        try { _client?.Close(); } catch { }
        try { _listener.Stop(); } catch { }
        _thread.Join(1000);
    }

    private static void WriteUInt16(byte[] target, int offset, ushort value)
    {
        target[offset] = (byte)(value & 0xFF);
        target[offset + 1] = (byte)((value >> 8) & 0xFF);
    }

    private static void WriteUInt32(byte[] target, int offset, uint value)
    {
        for (int i = 0; i < 4; i++) target[offset + i] = (byte)((value >> (8 * i)) & 0xFF);
    }

    private static void WriteUInt64(byte[] target, int offset, ulong value)
    {
        for (int i = 0; i < 8; i++) target[offset + i] = (byte)((value >> (8 * i)) & 0xFF);
    }
}
