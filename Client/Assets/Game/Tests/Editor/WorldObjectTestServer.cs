using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

/// <summary>
/// 공용 오브젝트 명세(2404~2407)대로 말하는 <b>가짜 TCP 서버</b>입니다.
/// </summary>
/// <remarks>
/// <see cref="SpecCompliantTestServer"/>·<see cref="UdpSpecCompliantTestServer"/>와 같은
/// 원칙입니다: 클라이언트의 codec을 <b>쓰지 않고</b> 명세만 보고 바이트를 직접 해석·조립합니다.
/// 클라이언트 코덱으로 읽고 쓰면 클라이언트가 혼자 틀린 규격을 써도 통과해 버립니다.
/// 이 파일은 C++ 서버가 해야 할 일을 C#으로 먼저 적어 둔 것이고, 백엔드는 이 판정을
/// 그대로 구현하면 됩니다.
///
/// 기존 TCP 더미와 달리 <b>클라이언트를 여러 개 받습니다</b>. 두 사람이 같은 그림을 동시에
/// 집으려 할 때 한 명만 성공하는지가 서버 권위 설계의 핵심인데, 연결이 하나면 그걸
/// 시험할 수 없기 때문입니다.
///
/// 헤더는 TCP 규격 4바이트입니다: <c>size(u16)</c> | <c>packetId(u16)</c>, Little Endian.
/// </remarks>
internal sealed class WorldObjectTestServer : IDisposable
{
    public const int HeaderSize = 4;
    public const ushort CommandRequestId = 2404;
    public const ushort CommandResponseId = 2405;
    public const ushort ChangedNotificationId = 2406;
    public const ushort SnapshotNotificationId = 2407;

    /// <summary>명세상 오브젝트 한 건의 크기입니다.</summary>
    public const int RecordSize = 10;

    public const byte NoLocationSlot = 0xFF;

    // 명령 번호 — 클라이언트 enum을 참조하지 않고 명세 값을 직접 씁니다.
    private const byte CommandPickUp = 1;
    private const byte CommandDrop = 2;
    private const byte CommandPlace = 3;

    // PacketResultCode 값 — 마찬가지로 직접 씁니다.
    private const ushort ResultSuccess = 0;
    private const ushort ResultInvalidState = 13;
    private const ushort ResultNotInRoom = 18;

    private const ushort FlagStolen = 1 << 0;

    /// <summary>서버가 보관하는 오브젝트 하나의 권위 상태입니다.</summary>
    internal sealed class ObjectState
    {
        public ushort EntityIdentifier;
        public byte Kind = 1; // Painting
        public ushort OwnerEntityIdentifier;
        public ushort HolderEntityIdentifier;
        public byte LocationSlot = NoLocationSlot;
        public ushort Flags;
    }

    private sealed class Peer
    {
        public TcpClient Client;
        public NetworkStream Stream;

        /// <summary>이 연결이 조종하는 캐릭터의 EntityId입니다.</summary>
        public ushort EntityIdentifier;
    }

    private readonly TcpListener _listener;
    private readonly Thread _acceptThread;
    private readonly object _gate = new object();
    private readonly List<Peer> _peers = new List<Peer>();
    private readonly Dictionary<ushort, ObjectState> _objects = new Dictionary<ushort, ObjectState>();
    private readonly List<string> _violations = new List<string>();

    private volatile bool _running = true;
    private ushort _nextPeerEntityIdentifier = 1;

    public WorldObjectTestServer()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;

        _acceptThread = new Thread(AcceptLoop)
        { IsBackground = true, Name = "WorldObjectTestServer.Accept" };
        _acceptThread.Start();
    }

    public int Port { get; }

    /// <summary>승인한 명령 수입니다. 경합 시험에서 "한 번만 성공"을 확인하는 데 씁니다.</summary>
    public int AcceptedCommands { get; private set; }

    public int RejectedCommands { get; private set; }

    /// <summary>명세를 어긴 수신 내역입니다. 비어 있지 않으면 클라이언트가 규격을 어긴 것입니다.</summary>
    public IReadOnlyList<string> ProtocolViolations
    {
        get { lock (_gate) { return _violations.ToArray(); } }
    }

    public int PeerCount { get { lock (_gate) { return _peers.Count; } } }

    /// <summary>방에 오브젝트를 미리 놓아 둡니다. 연결한 클라이언트에게 전체 목록으로 갑니다.</summary>
    public void AddObject(ushort entityIdentifier, ushort ownerEntityIdentifier, byte locationSlot)
    {
        lock (_gate)
        {
            _objects[entityIdentifier] = new ObjectState
            {
                EntityIdentifier = entityIdentifier,
                OwnerEntityIdentifier = ownerEntityIdentifier,
                LocationSlot = locationSlot
            };
        }
    }

    public bool TryGetObject(ushort entityIdentifier, out ObjectState state)
    {
        lock (_gate) { return _objects.TryGetValue(entityIdentifier, out state); }
    }

    public bool WaitForPeers(int count, int timeoutMilliseconds = 3000)
    {
        int waited = 0;
        while (waited < timeoutMilliseconds)
        {
            lock (_gate) { if (_peers.Count >= count) return true; }
            Thread.Sleep(5);
            waited += 5;
        }

        lock (_gate) { return _peers.Count >= count; }
    }

    public void Dispose()
    {
        _running = false;
        try { _listener.Stop(); } catch { }
        lock (_gate)
        {
            foreach (Peer peer in _peers)
            {
                try { peer.Client.Close(); } catch { }
            }
            _peers.Clear();
        }
        try { _acceptThread?.Join(500); } catch { }
    }

    // ------------------------------------------------------------------ 수신

    private void AcceptLoop()
    {
        while (_running)
        {
            TcpClient client;
            try { client = _listener.AcceptTcpClient(); }
            catch { return; }

            Peer peer = new Peer
            {
                Client = client,
                Stream = client.GetStream()
            };

            lock (_gate)
            {
                peer.EntityIdentifier = _nextPeerEntityIdentifier++;
                _peers.Add(peer);
            }

            // 접속 직후 현재 목록을 보냅니다 — 늦게 들어온 사람도 상태를 맞출 수 있어야 합니다.
            SendTo(peer, BuildSnapshot());

            Thread reader = new Thread(() => ReadLoop(peer))
            { IsBackground = true, Name = $"WorldObjectTestServer.Peer{peer.EntityIdentifier}" };
            reader.Start();
        }
    }

    private void ReadLoop(Peer peer)
    {
        byte[] buffer = new byte[4096];
        List<byte> accumulated = new List<byte>();

        try
        {
            while (_running)
            {
                int read = peer.Stream.Read(buffer, 0, buffer.Length);
                if (read <= 0) break;
                for (int i = 0; i < read; i++) accumulated.Add(buffer[i]);

                // 명세대로 프레임을 분리합니다: 헤더 4바이트를 읽고 size만큼 모였는지 봅니다.
                while (accumulated.Count >= HeaderSize)
                {
                    int size = accumulated[0] | (accumulated[1] << 8);
                    if (size < HeaderSize)
                    {
                        Violation($"size 필드가 {size}로 헤더 {HeaderSize}보다 작다.");
                        return;
                    }
                    if (accumulated.Count < size) break;

                    byte[] frame = accumulated.GetRange(0, size).ToArray();
                    accumulated.RemoveRange(0, size);

                    ushort packetId = (ushort)(frame[2] | (frame[3] << 8));
                    byte[] payload = new byte[size - HeaderSize];
                    Buffer.BlockCopy(frame, HeaderSize, payload, 0, payload.Length);

                    if (packetId == CommandRequestId) HandleCommand(peer, payload);
                }
            }
        }
        catch
        {
            // 테스트 종료로 소켓이 닫히면 여기로 옵니다. 검증 대상이 아닙니다.
        }
    }

    /// <summary>
    /// 명세 2404의 본문을 읽고 <b>서버가</b> 승인 여부를 판정합니다.
    /// </summary>
    /// <remarks>
    /// 이 판정이 서버에 있는 것이 설계의 핵심입니다. 두 사람이 같은 그림을 동시에 집으려
    /// 하면 여기서 순서가 정해지고, 진 쪽은 거절을 받습니다.
    /// </remarks>
    private void HandleCommand(Peer peer, byte[] payload)
    {
        if (payload.Length != 4)
        {
            Violation($"2404 본문이 {payload.Length}바이트다. 4여야 한다.");
            return;
        }

        ushort entityIdentifier = (ushort)(payload[0] | (payload[1] << 8));
        byte command = payload[2];
        byte locationSlot = payload[3];

        ushort result;
        byte[] changed = null;

        lock (_gate)
        {
            if (!_objects.TryGetValue(entityIdentifier, out ObjectState state))
            {
                result = ResultNotInRoom;
            }
            else
            {
                result = Apply(state, peer.EntityIdentifier, command, locationSlot);
                if (result == ResultSuccess)
                {
                    AcceptedCommands++;
                    changed = BuildFrame(ChangedNotificationId, WriteRecord(state));
                }
                else
                {
                    RejectedCommands++;
                }
            }
        }

        SendTo(peer, BuildFrame(CommandResponseId, new byte[]
        {
            (byte)result, (byte)(result >> 8),
            (byte)entityIdentifier, (byte)(entityIdentifier >> 8),
            command
        }));

        // 확정은 방 전체에 알립니다 — 요청자도 포함합니다(정책 A).
        if (changed != null) Broadcast(changed);
    }

    private static ushort Apply(
        ObjectState state, ushort actorEntityIdentifier, byte command, byte locationSlot)
    {
        switch (command)
        {
            case CommandPickUp:
                // 이미 다른 사람이 들고 있으면 진 것입니다. 여기가 경합의 결론입니다.
                if (state.HolderEntityIdentifier != 0) return ResultInvalidState;
                state.HolderEntityIdentifier = actorEntityIdentifier;
                state.LocationSlot = NoLocationSlot;
                if (state.OwnerEntityIdentifier != 0 &&
                    state.OwnerEntityIdentifier != actorEntityIdentifier)
                {
                    state.Flags |= FlagStolen;
                }
                return ResultSuccess;

            case CommandDrop:
                if (state.HolderEntityIdentifier != actorEntityIdentifier) return ResultInvalidState;
                state.HolderEntityIdentifier = 0;
                return ResultSuccess;

            case CommandPlace:
                if (state.HolderEntityIdentifier != actorEntityIdentifier) return ResultInvalidState;
                state.HolderEntityIdentifier = 0;
                state.LocationSlot = locationSlot;
                return ResultSuccess;

            default:
                return ResultInvalidState;
        }
    }

    // ------------------------------------------------------------------ 송신

    private byte[] BuildSnapshot()
    {
        lock (_gate)
        {
            byte[] payload = new byte[1 + RecordSize * _objects.Count];
            payload[0] = (byte)_objects.Count;

            int offset = 1;
            foreach (ObjectState state in _objects.Values)
            {
                Buffer.BlockCopy(WriteRecord(state), 0, payload, offset, RecordSize);
                offset += RecordSize;
            }

            return BuildFrame(SnapshotNotificationId, payload);
        }
    }

    /// <summary>명세 §record 배치대로 10바이트를 씁니다.</summary>
    private static byte[] WriteRecord(ObjectState state) => new[]
    {
        (byte)state.EntityIdentifier, (byte)(state.EntityIdentifier >> 8),
        state.Kind,
        (byte)state.OwnerEntityIdentifier, (byte)(state.OwnerEntityIdentifier >> 8),
        (byte)state.HolderEntityIdentifier, (byte)(state.HolderEntityIdentifier >> 8),
        state.LocationSlot,
        (byte)state.Flags, (byte)(state.Flags >> 8)
    };

    private static byte[] BuildFrame(ushort packetId, byte[] payload)
    {
        payload = payload ?? Array.Empty<byte>();
        byte[] frame = new byte[HeaderSize + payload.Length];
        frame[0] = (byte)frame.Length;
        frame[1] = (byte)(frame.Length >> 8);
        frame[2] = (byte)packetId;
        frame[3] = (byte)(packetId >> 8);
        Buffer.BlockCopy(payload, 0, frame, HeaderSize, payload.Length);
        return frame;
    }

    private void Broadcast(byte[] frame)
    {
        Peer[] targets;
        lock (_gate) { targets = _peers.ToArray(); }
        foreach (Peer peer in targets) SendTo(peer, frame);
    }

    private static void SendTo(Peer peer, byte[] frame)
    {
        try
        {
            lock (peer)
            {
                peer.Stream.Write(frame, 0, frame.Length);
                peer.Stream.Flush();
            }
        }
        catch { /* 종료 경로 */ }
    }

    private void Violation(string message)
    {
        lock (_gate) { _violations.Add(message); }
    }
}
