using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

/// <summary>
/// SSketch PlayerMovement UDP 명세대로 말하는 <b>가짜 UDP 서버</b>입니다.
/// C++ 서버에 3000번대가 올라오기 전에도 클라이언트를 실제 소켓으로 관통 검증합니다.
/// </summary>
/// <remarks>
/// <see cref="SpecCompliantTestServer"/>와 같은 원칙입니다: 클라이언트의
/// <see cref="UdpPacketEncoder"/>나 codec을 <b>쓰지 않고</b> 명세만 보고 바이트를 직접
/// 해석·조립합니다. 클라이언트 코덱으로 읽고 쓰면 클라이언트가 혼자 틀린 규격을 써도
/// 통과해 버립니다. 즉 이 파일은 C++ 서버가 해야 할 일을 C#으로 먼저 적어 둔 것이고,
/// 백엔드는 이 동작을 그대로 구현하면 됩니다.
///
/// 헤더 (Little Endian, 8 bytes): <c>size(u16)</c> | <c>packetId(u16)</c> | <c>sequence(u32)</c>
///
/// 서버가 하는 일:
/// 1. 3003을 받아 Entity별 <b>최신</b> 상태만 보관한다(무한 큐잉하지 않는다).
/// 2. sequence가 구형이면 덮어쓰지 않는다.
/// 3. 약 30Hz로 방 전체 상태를 3004 하나로 묶어 아는 endpoint 전부에 보낸다.
/// </remarks>
internal sealed class UdpSpecCompliantTestServer : IDisposable
{
    public const int HeaderSize = 8;
    public const ushort UpdateCharacterStateRequestId = 3003;
    public const ushort RoomCharacterSnapshotNotificationId = 3004;

    /// <summary>명세 §4: 3003 본문 크기입니다.</summary>
    public const int UpdateBodySize = 43;

    /// <summary>명세 §5.2: snapshot record 하나의 크기입니다.</summary>
    public const int SnapshotRecordSize = 39;

    /// <summary>서버가 보관하는 Entity 하나의 최신 상태입니다.</summary>
    internal sealed class EntityState
    {
        public ushort EntityIdentifier;
        public uint LastSequence;
        public bool HasSequence;
        public float PositionX, PositionY, PositionZ;
        public float Yaw;
        public float VelocityX, VelocityY, VelocityZ;
        public ushort Flags;
        public byte ActionState;
        public ushort ActionSequence;
        public uint ActionStartTick;
    }

    /// <summary>수신한 datagram 하나입니다(헤더 파싱 결과 + 본문).</summary>
    internal sealed class ReceivedDatagram
    {
        public ReceivedDatagram(ushort packetId, uint sequence, byte[] payload, byte[] raw)
        {
            PacketId = packetId;
            Sequence = sequence;
            Payload = payload;
            Raw = raw;
        }

        public ushort PacketId { get; }
        public uint Sequence { get; }
        public byte[] Payload { get; }

        /// <summary>헤더를 포함해 선으로 실제로 도착한 바이트 전부입니다.</summary>
        public byte[] Raw { get; }
    }

    private readonly UdpClient _socket;
    private readonly Thread _receiveThread;
    private readonly Thread _broadcastThread;
    private readonly object _gate = new object();
    private readonly List<ReceivedDatagram> _received = new List<ReceivedDatagram>();
    private readonly List<string> _protocolViolations = new List<string>();
    private readonly Dictionary<ushort, EntityState> _entities = new Dictionary<ushort, EntityState>();
    private readonly HashSet<IPEndPoint> _peers = new HashSet<IPEndPoint>();
    private readonly Random _random = new Random(12345);

    private volatile bool _running = true;
    private uint _serverTick;
    private uint _snapshotSequence;

    public UdpSpecCompliantTestServer(bool broadcast = true)
    {
        _socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        Port = ((IPEndPoint)_socket.Client.LocalEndPoint).Port;

        _receiveThread = new Thread(ReceiveLoop)
        { IsBackground = true, Name = "UdpSpecCompliantTestServer.Receive" };
        _receiveThread.Start();

        if (broadcast)
        {
            _broadcastThread = new Thread(BroadcastLoop)
            { IsBackground = true, Name = "UdpSpecCompliantTestServer.Broadcast" };
            _broadcastThread.Start();
        }
    }

    public int Port { get; }

    /// <summary>브로드캐스트 주기입니다. 명세는 약 33ms(30Hz)입니다.</summary>
    public int BroadcastIntervalMilliseconds { get; set; } = 33;

    /// <summary>
    /// 0이면 유실 없음, 0.2면 보낼 snapshot의 20%를 버립니다. 보간 파라미터를 튜닝할 때
    /// 씁니다.
    /// </summary>
    public double SnapshotLossRate { get; set; }

    public IReadOnlyList<ReceivedDatagram> ReceivedDatagrams
    {
        get { lock (_gate) { return _received.ToArray(); } }
    }

    /// <summary>
    /// 명세를 어긴 수신 내역입니다. 비어 있지 않으면 클라이언트가 규격을 어긴 것입니다.
    /// </summary>
    public IReadOnlyList<string> ProtocolViolations
    {
        get { lock (_gate) { return _protocolViolations.ToArray(); } }
    }

    /// <summary>
    /// 클라이언트가 보낸 적 없는 Entity를 방에 끼워 넣습니다. 클라이언트 두 대를 띄우지
    /// 않고도 원격 캐릭터 표시와 보간을 볼 수 있습니다.
    /// </summary>
    public void AddBot(ushort entityIdentifier, float x, float z)
    {
        lock (_gate)
        {
            _entities[entityIdentifier] = new EntityState
            {
                EntityIdentifier = entityIdentifier,
                PositionX = x,
                PositionZ = z
            };
        }
    }

    /// <summary>봇을 원 궤도로 한 스텝 움직입니다. 브로드캐스트 스레드가 부릅니다.</summary>
    public bool AnimateBots { get; set; }

    public bool TryGetEntity(ushort entityIdentifier, out EntityState state)
    {
        lock (_gate) { return _entities.TryGetValue(entityIdentifier, out state); }
    }

    public int PeerCount { get { lock (_gate) { return _peers.Count; } } }

    public bool WaitForDatagrams(int count, int timeoutMilliseconds = 3000)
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

    /// <summary>브로드캐스트 스레드를 기다리지 않고 지금 즉시 한 번 보냅니다.</summary>
    public void BroadcastOnce()
    {
        byte[] frame = BuildSnapshotFrame();
        IPEndPoint[] targets;
        lock (_gate) { targets = new List<IPEndPoint>(_peers).ToArray(); }
        foreach (IPEndPoint peer in targets) SendTo(frame, peer);
    }

    public void Dispose()
    {
        _running = false;
        try { _socket.Close(); } catch { /* 종료 경로 */ }
        try { _receiveThread?.Join(500); } catch { }
        try { _broadcastThread?.Join(500); } catch { }
    }

    // ------------------------------------------------------------------ 수신

    private void ReceiveLoop()
    {
        IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
        while (_running)
        {
            byte[] datagram;
            try { datagram = _socket.Receive(ref sender); }
            catch { return; /* 종료로 소켓이 닫혔다 */ }

            HandleDatagram(datagram, new IPEndPoint(sender.Address, sender.Port));
        }
    }

    private void HandleDatagram(byte[] datagram, IPEndPoint sender)
    {
        // 명세 §7: 헤더보다 짧거나 size가 실제 길이와 다르면 프로토콜 위반이다.
        if (datagram.Length < HeaderSize)
        {
            Violation($"datagram이 {datagram.Length}바이트로 헤더 {HeaderSize}보다 짧다.");
            return;
        }

        int size = ReadUInt16(datagram, 0);
        if (size != datagram.Length)
        {
            Violation($"size 필드는 {size}인데 실제 datagram은 {datagram.Length}바이트다.");
            return;
        }

        ushort packetId = ReadUInt16(datagram, 2);
        uint sequence = ReadUInt32(datagram, 4);
        byte[] payload = new byte[size - HeaderSize];
        Buffer.BlockCopy(datagram, HeaderSize, payload, 0, payload.Length);

        // <b>상태를 먼저 반영하고 수신 카운터를 나중에 올립니다.</b> 순서가 중요합니다.
        //
        // 예전에는 반대였습니다. 그러면 WaitForDatagrams(n)이 true를 돌려준 시점에
        // Entity 표는 아직 갱신되지 않았을 수 있고, 테스트가 그 사이에 상태를 읽으면
        // <b>직전 값</b>을 봅니다 — "서버가 최신 상태로 덮어쓰지 않았다"로 간헐적으로
        // 실패하던 원인입니다(재현률 약 1/20).
        //
        // 이 순서면 "카운터가 n이다"가 곧 "n개가 처리까지 끝났다"가 되어, 모든 테스트가
        // 전제하는 의미와 일치합니다. 프로토콜 위반 기록도 같은 이유로 먼저 남습니다.
        if (packetId == UpdateCharacterStateRequestId) HandleUpdateCharacterState(payload, sequence);

        lock (_gate)
        {
            _received.Add(new ReceivedDatagram(packetId, sequence, payload, datagram));
            _peers.Add(sender);
        }
    }

    /// <summary>명세 §4의 offset 표대로 43바이트 본문을 읽습니다.</summary>
    private void HandleUpdateCharacterState(byte[] payload, uint sequence)
    {
        if (payload.Length != UpdateBodySize)
        {
            Violation($"3003 본문이 {payload.Length}바이트다. {UpdateBodySize}여야 한다.");
            return;
        }

        ushort entityIdentifier = ReadUInt16(payload, 0);

        lock (_gate)
        {
            if (!_entities.TryGetValue(entityIdentifier, out EntityState state))
            {
                state = new EntityState { EntityIdentifier = entityIdentifier };
                _entities.Add(entityIdentifier, state);
            }

            // 명세 §10: 오래된 sequence의 3003이 최신 state를 덮어쓰지 못하게 한다.
            if (state.HasSequence && unchecked((int)(sequence - state.LastSequence)) <= 0) return;

            state.LastSequence = sequence;
            state.HasSequence = true;

            // clientTick(offset 2..6)은 진단용이라 보관하지 않는다.
            state.PositionX = ReadSingle(payload, 6);
            state.PositionY = ReadSingle(payload, 10);
            state.PositionZ = ReadSingle(payload, 14);
            state.Yaw = ReadSingle(payload, 18);
            state.VelocityX = ReadSingle(payload, 22);
            state.VelocityY = ReadSingle(payload, 26);
            state.VelocityZ = ReadSingle(payload, 30);
            state.Flags = ReadUInt16(payload, 34);
            state.ActionState = payload[36];
            state.ActionSequence = ReadUInt16(payload, 37);
            state.ActionStartTick = ReadUInt32(payload, 39);
        }
    }

    // ------------------------------------------------------------------ 송신

    private void BroadcastLoop()
    {
        while (_running)
        {
            Thread.Sleep(BroadcastIntervalMilliseconds);
            if (!_running) return;

            if (AnimateBots) StepBots();

            try { BroadcastOnce(); }
            catch { return; /* 종료로 소켓이 닫혔다 */ }
        }
    }

    /// <summary>
    /// 명세 §5의 배치대로 snapshot datagram을 만듭니다:
    /// header(8) + serverTick(4) + entityCount(1) + record(39) × count
    /// </summary>
    private byte[] BuildSnapshotFrame()
    {
        EntityState[] entities;
        uint tick;
        uint sequence;
        lock (_gate)
        {
            entities = new List<EntityState>(_entities.Values).ToArray();
            tick = ++_serverTick;
            sequence = ++_snapshotSequence;
        }

        int size = HeaderSize + 5 + SnapshotRecordSize * entities.Length;
        byte[] frame = new byte[size];

        WriteUInt16(frame, 0, (ushort)size);
        WriteUInt16(frame, 2, RoomCharacterSnapshotNotificationId);
        WriteUInt32(frame, 4, sequence);
        WriteUInt32(frame, 8, tick);
        frame[12] = (byte)entities.Length;

        int offset = 13;
        foreach (EntityState entity in entities)
        {
            WriteUInt16(frame, offset, entity.EntityIdentifier); offset += 2;
            WriteSingle(frame, offset, entity.PositionX); offset += 4;
            WriteSingle(frame, offset, entity.PositionY); offset += 4;
            WriteSingle(frame, offset, entity.PositionZ); offset += 4;
            WriteSingle(frame, offset, entity.Yaw); offset += 4;
            WriteSingle(frame, offset, entity.VelocityX); offset += 4;
            WriteSingle(frame, offset, entity.VelocityY); offset += 4;
            WriteSingle(frame, offset, entity.VelocityZ); offset += 4;
            WriteUInt16(frame, offset, entity.Flags); offset += 2;
            frame[offset] = entity.ActionState; offset += 1;
            WriteUInt16(frame, offset, entity.ActionSequence); offset += 2;
            WriteUInt32(frame, offset, entity.ActionStartTick); offset += 4;
        }

        return frame;
    }

    private void SendTo(byte[] frame, IPEndPoint peer)
    {
        lock (_gate)
        {
            if (SnapshotLossRate > 0d && _random.NextDouble() < SnapshotLossRate) return;
        }

        try { _socket.Send(frame, frame.Length, peer); }
        catch { /* 종료 경로 */ }
    }

    private void StepBots()
    {
        lock (_gate)
        {
            float angle = _serverTick * 0.05f;
            foreach (EntityState entity in _entities.Values)
            {
                // 클라이언트가 보내 주는 Entity는 건드리지 않는다.
                if (entity.HasSequence) continue;

                float radius = 3f;
                entity.PositionX = (float)Math.Cos(angle) * radius;
                entity.PositionZ = (float)Math.Sin(angle) * radius;
                entity.VelocityX = (float)-Math.Sin(angle) * radius * 0.05f * 30f;
                entity.VelocityZ = (float)Math.Cos(angle) * radius * 0.05f * 30f;
                entity.Yaw = (float)((-angle * 180.0 / Math.PI) % 360.0 + 360.0) % 360f;
                entity.Flags = 1; // Grounded
            }
        }
    }

    private void Violation(string message)
    {
        lock (_gate) { _protocolViolations.Add(message); }
    }

    // ------------------------------------------------------- Little Endian

    private static ushort ReadUInt16(byte[] bytes, int offset) =>
        (ushort)(bytes[offset] | (bytes[offset + 1] << 8));

    private static uint ReadUInt32(byte[] bytes, int offset) =>
        (uint)(bytes[offset] | (bytes[offset + 1] << 8) |
               (bytes[offset + 2] << 16) | (bytes[offset + 3] << 24));

    private static float ReadSingle(byte[] bytes, int offset) =>
        BitConverter.Int32BitsToSingle(unchecked((int)ReadUInt32(bytes, offset)));

    private static void WriteUInt16(byte[] bytes, int offset, ushort value)
    {
        bytes[offset] = (byte)value;
        bytes[offset + 1] = (byte)(value >> 8);
    }

    private static void WriteUInt32(byte[] bytes, int offset, uint value)
    {
        bytes[offset] = (byte)value;
        bytes[offset + 1] = (byte)(value >> 8);
        bytes[offset + 2] = (byte)(value >> 16);
        bytes[offset + 3] = (byte)(value >> 24);
    }

    private static void WriteSingle(byte[] bytes, int offset, float value) =>
        WriteUInt32(bytes, offset, unchecked((uint)BitConverter.SingleToInt32Bits(value)));
}
