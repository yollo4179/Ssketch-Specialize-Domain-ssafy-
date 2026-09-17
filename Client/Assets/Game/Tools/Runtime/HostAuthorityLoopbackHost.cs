using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

/// <summary>
/// 통신 설계 표준안대로 말하는 <b>가짜 호스트</b>입니다. 개발용입니다.
/// </summary>
/// <remarks>
/// C++ 서버와 Unity 호스트가 올라오기 전에도 인게임에서 호스트 권위 이동·공격을 실제
/// 소켓으로 관통 검증하기 위한 것입니다. 백엔드와 호스트 담당자는 여기 적힌 동작을
/// 그대로 구현하면 됩니다.
///
/// <b>클라이언트의 코덱을 쓰지 않고 바이트를 직접 조립·해석합니다.</b>
/// (<see cref="UdpSpecCompliantTestServer"/>와 같은 원칙입니다.) 클라이언트 코덱으로 읽고
/// 쓰면 클라이언트가 혼자 틀린 규격을 써도 통과해 버립니다.
///
/// 하는 일:
/// <list type="number">
/// <item>TCP 접속을 받으면 2502 권위 구성 → 2710 Spawn → 2600 시작을 보낸다.</item>
/// <item>2000 입력 batch를 받아 tick별로 쌓되, <b>tick당 한 명령만</b> 처리한다.</item>
/// <item>60Hz로 단순 모터를 돌리고 30Hz로 2003 스냅샷을 보낸다.</item>
/// <item>2505에 2508로 답한다.</item>
/// <item>Fire edge를 받으면 2710에 Shot과 MotionEffect를 실어 보낸다.</item>
/// </list>
///
/// <b>진짜 물리가 아닙니다.</b> 충돌도 지형도 없는 평면 위의 적분이며, 조작감이나 4인
/// 물리 정합성을 증명하지 않습니다. 증명하는 것은 wire·시간축·재조정 경로가 실제로
/// 도는가입니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class HostAuthorityLoopbackHost : MonoBehaviour
{
    [Header("주소")]
    [SerializeField] private int _tcpPort = 31000;
    [SerializeField] private int _udpPort = 31001;

    [Header("월드")]
    [SerializeField] private uint _roomIdentifier = 1;
    [SerializeField] private uint _worldEpoch = 1;
    [SerializeField] private uint _authorityEpoch = 1;
    [SerializeField] private ushort _simulationHz = 60;
    [SerializeField] private ushort _snapshotHz = 30;

    [Header("모터")]
    [SerializeField] private float _walkSpeed = 4f;
    [SerializeField] private float _runSpeed = 7f;
    [SerializeField] private float _jumpSpeed = 6.9f;
    [SerializeField] private float _gravity = -20f;
    [SerializeField] private float _knockbackDamping = 4f;

    [Header("공격")]
    [Tooltip("Fire를 받으면 이 거리 안의 다른 캐릭터를 맞은 것으로 확정합니다.")]
    [SerializeField] private float _hitRange = 20f;

    [Tooltip("피격 시 밀어내는 속도(m/s)입니다.")]
    [SerializeField] private float _knockbackSpeed = 8f;

    [Tooltip("피격 시 기절 시간(초)입니다.")]
    [SerializeField] private float _stunSeconds = 1f;

    [Header("라운드·페이즈")]
    [Tooltip("페이즈를 PhaseChange(kind 10)로 발행합니다. 끄면 클라이언트 타이머가 멈춘 채로 남습니다.")]
    [SerializeField] private bool _drivePhases = true;

    [Tooltip("라운드 수입니다. 이 라운드의 평가가 끝나면 최종 결과로 넘어갑니다.")]
    [SerializeField, Min(1)] private int _totalRounds = 3;

    [Tooltip("낮(그리기) 길이(초)입니다. 실제 기획값보다 짧게 두어 한 판을 빠르게 돌립니다.")]
    [SerializeField, Min(1f)] private float _drawingSeconds = 25f;

    [Tooltip("밤(도둑질) 길이(초)입니다.")]
    [SerializeField, Min(1f)] private float _chaosSeconds = 20f;

    [Tooltip("아침(평가) 길이(초)입니다.")]
    [SerializeField, Min(1f)] private float _evaluationSeconds = 20f;

    [Tooltip("라운드 결과 표시 길이(초)입니다.")]
    [SerializeField, Min(1f)] private float _roundResultSeconds = 5f;

    [Tooltip("평가 제출(2300)을 받아 집계하고 2301로 확정하는 로컬 테스트 경로입니다.")]
    [SerializeField] private bool _acceptReviews = true;

    // ---- wire 상수 (표준안). 클라이언트 상수를 참조하지 않는 것은 의도입니다.
    private const int TcpHeaderSize = 8;
    private const int UdpHeaderSize = 8;
    private const ushort PlayerInputBatchRequestId = 2000;
    private const ushort WorldSnapshotNotificationId = 2003;
    private const ushort AuthorityContextNotificationId = 2502;
    private const ushort SimulationStartedNotificationId = 2600;
    private const ushort WorldTransactionNotificationId = 2710;
    private const ushort HostClockProbeRequestId = 2505;
    private const ushort HostClockProbeResponseId = 2508;
    // 평가는 팀 결정에 따라 2300번대 전용 패킷입니다 — 트랜잭션 안의 변경 kind가
    // 아닙니다. 페이즈는 여전히 트랜잭션 안의 변경 kind 10입니다.
    private const ushort SubmitReviewRequestId = 2300;
    private const ushort ReviewConfirmedNotificationId = 2301;
    private const byte MaximumEvaluationCount = 6;
    private const ushort MaximumEvaluationCommentByteLength = 120;
    private const ushort PhaseChangeKind = 10;
    private const int InputCommandSize = 30;
    private const int CharacterRecordSize = 91;

    private TcpListener _listener;
    private UdpClient _udp;
    private Thread _acceptThread;
    private Thread _receiveThread;
    private volatile bool _running;

    private readonly object _gate = new object();
    private readonly List<Peer> _peers = new List<Peer>();
    private readonly Dictionary<uint, Peer> _peersByEntity = new Dictionary<uint, Peer>();

    private uint _nextEntityIdentifier = 1;
    private uint _eventSequence;
    private uint _effectIdentifier;
    private uint _hostTick;
    private uint _snapshotIdentifier;
    private double _accumulator;
    private double _snapshotAccumulator;

    // ---- 라운드 진행. 0 waiting · 1 drawing · 2 chaos · 3 evaluation · 4 roundresult
    //      · 5 gameresult (표준안 PhaseChange).
    private byte _phase;
    private byte _roundIndex;
    private uint _phaseEndTick;
    private uint _ruleRevision;

    /// <summary>그림별 평가 집계입니다. 열쇠는 (paintingId, roundIndex)입니다.</summary>
    private readonly Dictionary<long, ReviewTally> _reviews = new Dictionary<long, ReviewTally>();

    private sealed class ReviewTally
    {
        public ulong TargetPlayerIdentifier;
        public byte RoundIndex;

        /// <summary>제출한 Entity별 점수입니다. 같은 사람이 다시 내면 덮어씁니다 —
        /// 표가 두 번 세어지지 않게 하는 근거입니다.</summary>
        public readonly Dictionary<uint, byte> Scores = new Dictionary<uint, byte>();
        public readonly Dictionary<uint, string> Comments = new Dictionary<uint, string>();

        public int Total { get { int sum = 0; foreach (byte s in Scores.Values) sum += s; return sum; } }
    }

    /// <summary>단조 시계입니다. 벽시계를 쓰면 NTP 보정에 튑니다.</summary>
    private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();

    /// <summary>지금 붙어 있는 피어 수입니다. 진단 HUD가 읽습니다.</summary>
    public int PeerCount { get { lock (_gate) return _peers.Count; } }

    public uint HostTick => _hostTick;

    private sealed class Peer
    {
        public TcpClient Tcp;
        public NetworkStream Stream;
        public IPEndPoint UdpEndpoint;
        public uint EntityIdentifier;

        // 모터 상태
        public Vector3 Position;
        public Vector3 MotorVelocity;
        public Vector3 ExternalVelocity;
        public float Yaw;
        public bool Grounded = true;
        public uint StunUntilTick;
        public uint LastResolvedInputTick;
        public uint LastEffectIdentifier;
        public uint StateRevision = 1;

        /// <summary>아직 처리하지 않은 입력입니다. tick이 열쇠라 중복이 덮어씁니다.</summary>
        public readonly Dictionary<uint, PendingInput> Inputs = new Dictionary<uint, PendingInput>();

        /// <summary>이미 처리한 발사입니다. 재전송된 같은 shotId를 두 번 쏘지 않기 위한 것입니다.</summary>
        public readonly HashSet<uint> HandledShots = new HashSet<uint>();

        /// <summary>
        /// 이번 tick에 처리할 발사입니다.
        /// </summary>
        /// <remarks>
        /// <see cref="Step"/>이 소비한 입력을 들고 있다가 이동이 모두 끝난 뒤에 씁니다.
        /// 발사 판정을 이동 도중에 하면 아직 움직이지 않은 상대를 기준으로 맞고 안 맞고가
        /// 갈려, 같은 tick인데 처리 순서에 따라 결과가 달라집니다.
        /// </remarks>
        public bool HasPendingFire;
        public uint PendingShotIdentifier;
    }

    private struct PendingInput
    {
        public float MoveX, MoveZ;
        public float Yaw;
        public bool Sprint;
        public bool Jump;
        public bool Fire;
        public uint ShotIdentifier;
    }

    private void OnEnable()
    {
        try
        {
            _clock.Start();
            _listener = new TcpListener(IPAddress.Loopback, _tcpPort);
            _listener.Start();
            _udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, _udpPort));
            _running = true;

            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "LoopbackHost-Accept" };
            _acceptThread.Start();
            _receiveThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "LoopbackHost-Udp" };
            _receiveThread.Start();

            LogPrinter.Log(LogTag.LoopbackHost, $"[LoopbackHost] TCP {_tcpPort} / UDP {_udpPort}에서 대기합니다.");
        }
        catch (Exception exception)
        {
            LogPrinter.LogError($"[LoopbackHost] 시작 실패: {exception.Message}");
            enabled = false;
        }
    }

    private void OnDisable()
    {
        _running = false;

        try { _listener?.Stop(); } catch (Exception) { }
        try { _udp?.Close(); } catch (Exception) { }

        lock (_gate)
        {
            foreach (Peer peer in _peers)
            {
                try { peer.Stream?.Dispose(); } catch (Exception) { }
                try { peer.Tcp?.Close(); } catch (Exception) { }
            }
            _peers.Clear();
            _peersByEntity.Clear();
        }

        _clock.Stop();
    }

    /// <summary>
    /// 고정 dt로 시뮬레이션을 돌립니다.
    /// </summary>
    /// <remarks>
    /// 렌더 프레임과 무관하게 <see cref="_simulationHz"/>를 지킵니다. 표준안이 "simulation
    /// tick과 전송 간격을 구분한다"고 한 지점이며, 프레임이 튄다고 tick을 건너뛰면 그
    /// 순간 모든 클라이언트의 예측이 어긋납니다.
    /// </remarks>
    private void Update()
    {
        if (!_running) return;

        double step = 1.0 / Mathf.Max((ushort)1, _simulationHz);
        _accumulator += Time.unscaledDeltaTime;

        // 오래 멈췄다 돌아왔을 때 몰아서 도는 것을 막습니다. 상한을 두지 않으면 씬
        // 로딩 뒤 한 프레임에 수백 tick이 돌아 캐릭터가 순간이동합니다.
        if (_accumulator > 0.25) _accumulator = 0.25;

        while (_accumulator >= step)
        {
            _accumulator -= step;
            Simulate((float)step);
        }

        double snapshotStep = 1.0 / Mathf.Max((ushort)1, _snapshotHz);
        _snapshotAccumulator += Time.unscaledDeltaTime;
        if (_snapshotAccumulator >= snapshotStep)
        {
            _snapshotAccumulator = 0.0;
            BroadcastSnapshot();
        }
    }

    // ------------------------------------------------------------------ 시뮬레이션

    private void Simulate(float deltaTime)
    {
        _hostTick++;

        AdvancePhaseIfDue();

        lock (_gate)
        {
            for (int i = 0; i < _peers.Count; i++) Step(_peers[i], deltaTime);

            // 발사는 모든 피어의 이동이 끝난 뒤에 판정합니다. 순서에 따라 맞고 안 맞고가
            // 갈리면 같은 tick인데 결과가 달라집니다.
            for (int i = 0; i < _peers.Count; i++) ResolveFire(_peers[i]);
        }
    }

    private void Step(Peer peer, float deltaTime)
    {
        // 표준안: 호스트는 tick T에서 각 플레이어의 입력 T 하나만 처리한다. batch에
        // 여러 개가 들어 있어도 한 플레이어가 추가 물리 시간을 얻으면 안 된다.
        bool hasInput = peer.Inputs.TryGetValue(_hostTick, out PendingInput input);

        // 누락 입력은 neutral로 처리하고 jump/fire edge는 재사용하지 않습니다.
        if (!hasInput) input = default;

        bool stunned = peer.StunUntilTick != 0 &&
            unchecked((int)(peer.StunUntilTick - _hostTick)) > 0;

        Vector3 horizontal = Vector3.zero;
        if (!stunned)
        {
            Vector2 move = new Vector2(input.MoveX, input.MoveZ);
            if (move.sqrMagnitude > 1f) move = move.normalized;
            float speed = input.Sprint ? _runSpeed : _walkSpeed;
            horizontal = new Vector3(move.x, 0f, move.y) * speed;
        }

        float vertical = peer.MotorVelocity.y;
        if (peer.Grounded && vertical < 0f) vertical = -2f;
        if (!stunned && input.Jump && peer.Grounded) vertical = _jumpSpeed;
        vertical += _gravity * deltaTime;

        Vector3 total = horizontal + peer.ExternalVelocity + Vector3.up * vertical;
        peer.Position += total * deltaTime;

        // 지형이 없으므로 y = 0이 지면입니다.
        if (peer.Position.y <= 0f)
        {
            peer.Position = new Vector3(peer.Position.x, 0f, peer.Position.z);
            peer.Grounded = true;
            if (vertical < 0f) vertical = 0f;
        }
        else
        {
            peer.Grounded = false;
        }

        Vector3 external = peer.ExternalVelocity;
        if (external.sqrMagnitude > 0f)
            external = Vector3.MoveTowards(external, Vector3.zero, _knockbackDamping * deltaTime);

        peer.MotorVelocity = new Vector3(horizontal.x, vertical, horizontal.z);
        peer.ExternalVelocity = external;
        if (hasInput) peer.Yaw = input.Yaw;

        // 발사는 여기서 소비하되 판정은 미룹니다. 아래에서 입력을 지우기 때문에
        // 나중에 다시 꺼내 볼 수는 없습니다.
        peer.HasPendingFire = hasInput && input.Fire && input.ShotIdentifier != 0u;
        peer.PendingShotIdentifier = peer.HasPendingFire ? input.ShotIdentifier : 0u;

        // 이 tick은 확정됐습니다. 입력이 없었어도 fallback으로 확정한 것이며, 클라이언트가
        // history를 지우는 근거가 됩니다.
        peer.LastResolvedInputTick = _hostTick;
        peer.Inputs.Remove(_hostTick);

        // 지나간 tick의 입력은 버립니다. 늦게 도착한 과거 입력을 다시 적용하지 않습니다.
        PruneStaleInputs(peer);
    }

    private void PruneStaleInputs(Peer peer)
    {
        if (peer.Inputs.Count < 64) return;

        List<uint> stale = new List<uint>();
        foreach (uint tick in peer.Inputs.Keys)
            if (unchecked((int)(tick - _hostTick)) <= 0) stale.Add(tick);
        for (int i = 0; i < stale.Count; i++) peer.Inputs.Remove(stale[i]);
    }

    private void ResolveFire(Peer shooter)
    {
        if (!shooter.HasPendingFire) return;
        shooter.HasPendingFire = false;

        uint shotIdentifier = shooter.PendingShotIdentifier;

        // 재전송된 같은 발사는 한 번만 처리합니다. 클라이언트는 확정 전까지 같은
        // 명령을 다시 싣기 때문입니다.
        if (!shooter.HandledShots.Add(shotIdentifier)) return;

        Vector3 origin = shooter.Position + Vector3.up * 1.2f;
        float yawRadians = shooter.Yaw * Mathf.Deg2Rad;
        Vector3 direction = new Vector3(Mathf.Sin(yawRadians), 0f, Mathf.Cos(yawRadians));

        Peer target = null;
        float bestDistance = _hitRange;
        for (int i = 0; i < _peers.Count; i++)
        {
            Peer candidate = _peers[i];
            if (candidate == shooter) continue;

            Vector3 offset = candidate.Position - shooter.Position;
            float distance = offset.magnitude;
            if (distance > bestDistance) continue;

            // 대충 앞쪽이면 맞은 것으로 봅니다. 진짜 hitscan은 호스트 담당의 몫입니다.
            if (Vector3.Dot(offset.normalized, direction) < 0.85f) continue;

            target = candidate;
            bestDistance = distance;
        }

        Vector3 endPoint = target != null
            ? target.Position + Vector3.up * 1.2f
            : origin + direction * _hitRange;

        List<byte[]> changes = new List<byte[]>();
        changes.Add(BuildShotChange(shooter, shotIdentifier, origin, endPoint, target));

        if (target != null)
        {
            _effectIdentifier++;
            target.ExternalVelocity += direction * _knockbackSpeed;
            target.StunUntilTick = _hostTick + (uint)(_stunSeconds * _simulationHz);
            target.LastEffectIdentifier = _effectIdentifier;
            target.StateRevision++;
            changes.Add(BuildMotionEffectChange(target, direction * _knockbackSpeed));
        }

        BroadcastTransaction(shooter.EntityIdentifier, changes);
    }

    // ------------------------------------------------------------------ TCP

    private void AcceptLoop()
    {
        while (_running)
        {
            TcpClient client;
            try { client = _listener.AcceptTcpClient(); }
            catch (Exception) { return; }

            try
            {
                client.NoDelay = true;
                Peer peer = new Peer
                {
                    Tcp = client,
                    Stream = client.GetStream(),
                    EntityIdentifier = _nextEntityIdentifier++,
                    Position = SpawnPoint((int)_nextEntityIdentifier - 2)
                };

                lock (_gate)
                {
                    _peers.Add(peer);
                    _peersByEntity[peer.EntityIdentifier] = peer;
                }

                SendAuthorityContext(peer);
                BroadcastSpawns();
                SendSimulationStarted(peer);

                // 진행 중인 판에 들어온 사람은 지금 몇 라운드의 어느 페이즈인지 알아야
                // 합니다. PhaseChange는 상태 통보라 다시 보내도 안전합니다 — 받는 쪽이
                // 같은 페이즈를 두 번 정산하지 않습니다.
                if (_drivePhases && _phase != 0)
                    BroadcastTransaction(0u, new List<byte[]> { BuildPhaseChange() });

                // 평가 제출은 TCP로 올라옵니다. 이 호스트는 원래 TCP를 쓰기만 했으므로
                // 피어별 읽기 루프를 여기서 시작합니다.
                if (_acceptReviews) StartTcpReader(peer);

                LogPrinter.Log(LogTag.LoopbackHost, $"[LoopbackHost] Entity {peer.EntityIdentifier} 접속.");
            }
            catch (Exception exception)
            {
                LogPrinter.LogWarning($"[LoopbackHost] 접속 처리 실패: {exception.Message}");
            }
        }
    }

    private static Vector3 SpawnPoint(int slot)
    {
        const float radius = 3f;
        float angle = Mathf.PI * 2f * (slot % 4) / 4f;
        return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
    }

    private void SendAuthorityContext(Peer peer)
    {
        byte[] body = new byte[39];
        int offset = WriteWorldContext(body, 0);
        WriteUInt32(body, ref offset, 1u);                    // hostPlayerId
        WriteUInt32(body, ref offset, peer.EntityIdentifier); // selfEntityId
        WriteUInt16(body, ref offset, _simulationHz);
        WriteUInt16(body, ref offset, 30);                    // inputSendHz
        WriteUInt16(body, ref offset, _snapshotHz);
        WriteUInt32(body, ref offset, 1024u);                 // dynamicEntityBase
        WriteUInt64(body, ref offset, 0UL);                   // contentHash
        body[offset] = 4;                                     // maxPlayers

        SendTcp(peer, AuthorityContextNotificationId, body);
    }

    private void SendSimulationStarted(Peer peer)
    {
        byte[] body = new byte[20];
        int offset = WriteWorldContext(body, 0);
        WriteUInt32(body, ref offset, _hostTick);
        WriteUInt32(body, ref offset, 12345u);
        SendTcp(peer, SimulationStartedNotificationId, body);
    }

    /// <summary>
    /// 지금 붙어 있는 모든 Entity의 Spawn을 모두에게 보냅니다.
    /// </summary>
    /// <remarks>
    /// 새로 들어온 사람은 기존 참가자를 알아야 하고, 기존 참가자는 새 사람을 알아야
    /// 합니다. 표준안: Entity 등장의 근거는 TCP이며 UDP가 Spawn을 만들지 않습니다.
    /// </remarks>
    private void BroadcastSpawns()
    {
        List<byte[]> changes = new List<byte[]>();

        lock (_gate)
        {
            for (int i = 0; i < _peers.Count; i++)
                changes.Add(BuildSpawnChange(_peers[i]));
        }

        BroadcastTransaction(0u, changes);
    }

    // ------------------------------------------------------------------ 페이즈

    /// <summary>
    /// 시한이 지났으면 다음 페이즈로 넘기고 PhaseChange를 발행합니다.
    /// </summary>
    /// <remarks>
    /// 진짜 호스트가 붙기 전까지 라운드 전환을 인게임에서 확인할 수 있게 하는 것이
    /// 목적입니다. 클라이언트는 자기 시계로 페이즈를 넘기지 않으므로, 이것을 끄면
    /// 타이머가 멈춘 채로 남습니다 — 그 상태 자체도 재현하려고 스위치로 두었습니다.
    /// </remarks>
    private void AdvancePhaseIfDue()
    {
        if (!_drivePhases) return;
        if (_phase == 5) return;                                  // 최종 결과에서 멈춥니다.
        if (_phase == 0) { EnterPhase(1); return; }               // 대기 → 첫 낮.
        if (unchecked((int)(_phaseEndTick - _hostTick)) > 0) return;

        switch (_phase)
        {
            case 1: EnterPhase(2); break;                         // 낮 → 밤
            case 2: EnterPhase(3); break;                         // 밤 → 평가
            case 3:
                // 평가가 끝나는 순간 집계를 확정해 보냅니다. 이 뒤에 도착한 제출은
                // 라운드가 어긋나 클라이언트가 버립니다.
                BroadcastReviewResults();

                // 마지막 라운드는 roundresult를 건너뛰고 최종 결과로 갑니다. 클라이언트가
                // 이 직행에서도 라운드를 정산하는지 함께 확인하려는 의도입니다.
                EnterPhase(_roundIndex + 1 >= _totalRounds ? (byte)5 : (byte)4);
                break;
            default:                                              // 라운드 결과 → 다음 낮
                _roundIndex++;
                EnterPhase(1);
                break;
        }
    }

    private void EnterPhase(byte phase)
    {
        _phase = phase;
        _ruleRevision++;

        float seconds =
            phase == 1 ? _drawingSeconds :
            phase == 2 ? _chaosSeconds :
            phase == 3 ? _evaluationSeconds :
            phase == 4 ? _roundResultSeconds : 0f;

        // 최종 결과는 시한이 없습니다(표준안: 0).
        _phaseEndTick = seconds <= 0f
            ? 0u
            : unchecked(_hostTick + (uint)(seconds * Mathf.Max((ushort)1, _simulationHz)));

        BroadcastTransaction(0u, new List<byte[]> { BuildPhaseChange() });
    }

    private byte[] BuildPhaseChange()
    {
        byte[] payload = new byte[10];
        int offset = 0;
        payload[offset++] = _phase;
        payload[offset++] = _roundIndex;
        WriteUInt32(payload, ref offset, _phaseEndTick);
        WriteUInt32(payload, ref offset, _ruleRevision);
        return WrapChange(PhaseChangeKind, payload);
    }

    // ------------------------------------------------------------------ 평가

    /// <summary>
    /// 이번 라운드의 집계를 전부 확정해 보냅니다 (전용 패킷 2301).
    /// </summary>
    /// <remarks>
    /// 실제 서버처럼 라운드의 모든 작품 결과를 가변 길이 패킷 한 통으로 보냅니다.
    /// </remarks>
    private void BroadcastReviewResults()
    {
        if (!_acceptReviews) return;

        List<ReviewTally> due = new List<ReviewTally>();
        lock (_gate)
        {
            foreach (ReviewTally tally in _reviews.Values)
            {
                if (tally.RoundIndex == _roundIndex) due.Add(tally);
            }
        }

        int bodySize = 6;
        List<byte[][]> encodedComments = new List<byte[][]>(due.Count);
        for (int i = 0; i < due.Count; i++)
        {
            List<byte[]> comments = new List<byte[]>();
            foreach (string comment in due[i].Comments.Values)
            {
                if (string.IsNullOrEmpty(comment)) continue;
                byte[] bytes = System.Text.Encoding.UTF8.GetBytes(comment);
                if (bytes.Length <= MaximumEvaluationCommentByteLength) comments.Add(bytes);
            }
            encodedComments.Add(comments.ToArray());
            bodySize += 13;
            for (int j = 0; j < comments.Count; j++) bodySize += 2 + comments[j].Length;
        }

        byte[] body = new byte[bodySize];
        int offset = 0;
        WriteUInt32(body, ref offset, 1u);
        body[offset++] = (byte)(_roundIndex + 1);
        body[offset++] = (byte)due.Count;
        for (int i = 0; i < due.Count; i++)
        {
            ReviewTally tally = due[i];
            WriteUInt64(body, ref offset, tally.TargetPlayerIdentifier);
            float average = tally.Scores.Count > 0 ? tally.Total / (float)tally.Scores.Count : 0f;
            WriteSingle(body, ref offset, average);
            byte[][] comments = encodedComments[i];
            body[offset++] = (byte)comments.Length;
            for (int j = 0; j < comments.Length; j++)
            {
                WriteUInt16(body, ref offset, (ushort)comments[j].Length);
                Buffer.BlockCopy(comments[j], 0, body, offset, comments[j].Length);
                offset += comments[j].Length;
            }
        }

        lock (_gate)
        {
            for (int i = 0; i < _peers.Count; i++)
                SendTcp(_peers[i], ReviewConfirmedNotificationId, body);
        }
    }

    /// <summary>
    /// 피어의 TCP 스트림에서 WorldCommandRequest(2707)를 읽습니다.
    /// </summary>
    /// <remarks>
    /// 이 호스트는 원래 TCP를 쓰기만 했습니다. 평가 제출만 읽으면 되므로 피어당
    /// 배경 스레드 하나로 충분합니다 — 처리량이 문제가 되는 경로가 아닙니다.
    /// </remarks>
    private void StartTcpReader(Peer peer)
    {
        Thread reader = new Thread(() => ReadTcpLoop(peer))
        {
            IsBackground = true,
            Name = "LoopbackHost TCP " + peer.EntityIdentifier
        };
        reader.Start();
    }

    private void ReadTcpLoop(Peer peer)
    {
        byte[] header = new byte[TcpHeaderSize];

        try
        {
            while (_running && peer.Tcp != null && peer.Tcp.Connected)
            {
                if (!ReadExactly(peer.Stream, header, TcpHeaderSize)) return;

                int size = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(0, 2));
                ushort packetId = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(2, 2));
                int bodySize = size - TcpHeaderSize;
                if (bodySize < 0 || bodySize > 64 * 1024) return;

                byte[] body = new byte[bodySize];
                if (bodySize > 0 && !ReadExactly(peer.Stream, body, bodySize)) return;

                if (packetId == SubmitReviewRequestId) HandleSubmitReview(peer, body);
            }
        }
        catch (Exception)
        {
            // 연결이 끊긴 것입니다. 접속 종료 정리는 다른 경로가 담당합니다.
        }
    }

    private static bool ReadExactly(NetworkStream stream, byte[] buffer, int count)
    {
        int read = 0;
        while (read < count)
        {
            int step = stream.Read(buffer, read, count - read);
            if (step <= 0) return false;
            read += step;
        }

        return true;
    }

    /// <summary>
    /// <c>SubmitReviewRequest</c>(2300) 본문을 읽어 집계에 넣습니다.
    /// </summary>
    /// <remarks>
    /// 본문은 gameLoopId · currentRound · evaluationCount 뒤에 작품별
    /// artworkId · score · UTF-8 댓글을 반복합니다.
    /// </remarks>
    private void HandleSubmitReview(Peer peer, byte[] body)
    {
        if (body.Length < 6) return;
        int offset = 0;
        uint gameLoopId = BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(offset, 4));
        offset += 4;
        byte currentRound = body[offset++];
        byte evaluationCount = body[offset++];
        if (gameLoopId != 1u || evaluationCount > MaximumEvaluationCount || _phase != 3 ||
            currentRound != _roundIndex + 1) return;

        var entries = new List<(ulong ArtworkId, byte Score, string Comment)>(evaluationCount);
        var artworkIds = new HashSet<ulong>();
        for (int i = 0; i < evaluationCount; i++)
        {
            if (offset + 11 > body.Length) return;
            ulong artworkId = BinaryPrimitives.ReadUInt64LittleEndian(body.AsSpan(offset, 8));
            offset += 8;
            byte score = body[offset++];
            ushort commentLength = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(offset, 2));
            offset += 2;
            if (artworkId == 0 || !artworkIds.Add(artworkId) || score > 10 ||
                commentLength > MaximumEvaluationCommentByteLength ||
                offset + commentLength > body.Length) return;
            string comment = System.Text.Encoding.UTF8.GetString(body, offset, commentLength);
            offset += commentLength;
            entries.Add((artworkId, score, comment));
        }
        if (offset != body.Length) return;

        lock (_gate)
        {
            foreach (ReviewTally existing in _reviews.Values)
            {
                if (existing.RoundIndex != _roundIndex) continue;
                existing.Scores.Remove(peer.EntityIdentifier);
                existing.Comments.Remove(peer.EntityIdentifier);
            }

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                long key = unchecked((long)(entry.ArtworkId << 8)) | _roundIndex;
                if (!_reviews.TryGetValue(key, out ReviewTally tally))
                {
                    tally = new ReviewTally
                    {
                        TargetPlayerIdentifier = entry.ArtworkId,
                        RoundIndex = _roundIndex
                    };
                    _reviews[key] = tally;
                }
                tally.Scores[peer.EntityIdentifier] = entry.Score;
                if (string.IsNullOrEmpty(entry.Comment))
                    tally.Comments.Remove(peer.EntityIdentifier);
                else
                    tally.Comments[peer.EntityIdentifier] = entry.Comment;
            }
        }
    }

    private byte[] BuildSpawnChange(Peer peer)
    {
        byte[] payload = new byte[48];
        int offset = 0;
        WriteUInt32(payload, ref offset, peer.EntityIdentifier);
        WriteUInt16(payload, ref offset, 1);  // entityKind = player
        WriteUInt32(payload, ref offset, 1u); // definitionId
        WriteUInt32(payload, ref offset, peer.StateRevision);
        WriteVector3(payload, ref offset, peer.Position);
        WriteSingle(payload, ref offset, 0f); // rotation x
        WriteSingle(payload, ref offset, 0f);
        WriteSingle(payload, ref offset, 0f);
        WriteSingle(payload, ref offset, 1f); // rotation w
        WriteUInt32(payload, ref offset, 0u); // parentEntityId
        WriteUInt16(payload, ref offset, 0);  // attachmentId
        return WrapChange(1, payload);
    }

    private byte[] BuildShotChange(
        Peer shooter, uint shotIdentifier, Vector3 origin, Vector3 endPoint, Peer target)
    {
        byte[] payload = new byte[49];
        int offset = 0;
        WriteUInt32(payload, ref offset, shooter.EntityIdentifier);
        WriteUInt32(payload, ref offset, shotIdentifier);
        WriteUInt32(payload, ref offset, _hostTick);
        WriteUInt32(payload, ref offset, 1u); // weaponDefinitionId
        payload[offset++] = 1;                // attackMode = hitscan
        WriteUInt32(payload, ref offset, 0u); // projectileEntityId
        WriteVector3(payload, ref offset, origin);
        WriteVector3(payload, ref offset, endPoint);
        WriteUInt32(payload, ref offset, target?.EntityIdentifier ?? 0u);
        return WrapChange(6, payload);
    }

    private byte[] BuildMotionEffectChange(Peer target, Vector3 deltaVelocity)
    {
        byte[] payload = new byte[32];
        int offset = 0;
        WriteUInt32(payload, ref offset, _effectIdentifier);
        WriteUInt32(payload, ref offset, target.EntityIdentifier);
        WriteUInt32(payload, ref offset, _hostTick);
        WriteVector3(payload, ref offset, deltaVelocity);
        WriteUInt32(payload, ref offset, target.StunUntilTick);
        WriteUInt32(payload, ref offset, target.StateRevision);
        return WrapChange(5, payload);
    }

    /// <summary>ChangeHeader(8) + payload로 감쌉니다.</summary>
    private static byte[] WrapChange(ushort kind, byte[] payload)
    {
        byte[] record = new byte[8 + payload.Length];
        int offset = 0;
        WriteUInt16(record, ref offset, kind);
        WriteUInt16(record, ref offset, (ushort)payload.Length);
        WriteUInt32(record, ref offset, 0u); // audienceEntityId = 공개
        Buffer.BlockCopy(payload, 0, record, offset, payload.Length);
        return record;
    }

    private void BroadcastTransaction(uint actorEntityIdentifier, List<byte[]> changes)
    {
        int size = 34;
        for (int i = 0; i < changes.Count; i++) size += changes[i].Length;

        byte[] body = new byte[size];
        int offset = WriteWorldContext(body, 0);
        WriteUInt32(body, ref offset, ++_eventSequence);
        WriteUInt32(body, ref offset, _hostTick);
        WriteUInt32(body, ref offset, actorEntityIdentifier);
        WriteUInt64(body, ref offset, 0UL); // requestId
        WriteUInt16(body, ref offset, (ushort)changes.Count);

        for (int i = 0; i < changes.Count; i++)
        {
            Buffer.BlockCopy(changes[i], 0, body, offset, changes[i].Length);
            offset += changes[i].Length;
        }

        lock (_gate)
        {
            for (int i = 0; i < _peers.Count; i++)
                SendTcp(_peers[i], WorldTransactionNotificationId, body);
        }
    }

    /// <summary>
    /// 호스트 권위 v3 TCP는 8바이트 헤더입니다 — size(u16) | packetId(u16) |
    /// sequence(u32). 이 개발용 호스트가 보내는 알림은 sequence 0입니다.
    /// </summary>
    private void SendTcp(Peer peer, ushort packetId, byte[] body)
    {
        byte[] frame = new byte[TcpHeaderSize + body.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(0, 2), (ushort)frame.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(2, 2), packetId);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4, 4), 0u);
        Buffer.BlockCopy(body, 0, frame, TcpHeaderSize, body.Length);

        try { peer.Stream.Write(frame, 0, frame.Length); }
        catch (Exception) { /* 끊긴 피어는 다음 정리에서 걷힙니다. */ }
    }

    // ------------------------------------------------------------------ UDP

    private void ReceiveLoop()
    {
        while (_running)
        {
            IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
            byte[] datagram;
            try { datagram = _udp.Receive(ref sender); }
            catch (Exception) { return; }

            try { Handle(datagram, sender); }
            catch (Exception exception)
            {
                LogPrinter.LogWarning($"[LoopbackHost] datagram 처리 실패: {exception.Message}");
            }
        }
    }

    private void Handle(byte[] datagram, IPEndPoint sender)
    {
        // UDP는 datagram 하나가 논리 패킷 하나입니다. size가 실제 길이와 다르면 위반입니다.
        if (datagram.Length < UdpHeaderSize) return;

        ushort size = BinaryPrimitives.ReadUInt16LittleEndian(datagram.AsSpan(0, 2));
        if (size != datagram.Length) return;

        ushort packetId = BinaryPrimitives.ReadUInt16LittleEndian(datagram.AsSpan(2, 2));

        switch (packetId)
        {
            case PlayerInputBatchRequestId:
                HandleInputBatch(datagram, sender);
                break;
            case HostClockProbeRequestId:
                HandleClockProbe(datagram, sender);
                break;
        }
    }

    private void HandleInputBatch(byte[] datagram, IPEndPoint sender)
    {
        int offset = UdpHeaderSize;
        offset += 12; // world — 루프백이라 세대 검증은 생략합니다.
        uint actorEntityIdentifier = ReadUInt32(datagram, ref offset);
        int count = datagram[offset++];
        if (count < 1 || count > 8) return;
        if (datagram.Length - offset != InputCommandSize * count) return;

        lock (_gate)
        {
            if (!_peersByEntity.TryGetValue(actorEntityIdentifier, out Peer peer)) return;

            // UDP endpoint는 첫 입력에서 배웁니다. 실제 서버는 세션 등록으로 확정합니다.
            peer.UdpEndpoint = sender;

            for (int i = 0; i < count; i++)
            {
                uint inputTick = ReadUInt32(datagram, ref offset);
                sbyte moveX = unchecked((sbyte)datagram[offset++]);
                sbyte moveZ = unchecked((sbyte)datagram[offset++]);
                ushort aimYaw = ReadUInt16(datagram, ref offset);
                offset += 2; // aimPitch — 평면 모터라 쓰지 않습니다.
                ushort held = ReadUInt16(datagram, ref offset);
                ushort pressed = ReadUInt16(datagram, ref offset);
                uint shotIdentifier = ReadUInt32(datagram, ref offset);
                offset += 4; // viewTick
                offset += 4; // equippedObjectEntityId — 구형 loopback 전투는 사용하지 않습니다.
                offset += 4; // equipmentRevision

                // 이미 지나간 tick은 버립니다. 확정된 과거 입력을 다시 적용하지 않습니다.
                if (unchecked((int)(inputTick - _hostTick)) <= 0) continue;

                // 같은 tick이 다시 오면 덮어씁니다. 표준안이 "같은 tick 재전송 내용은
                // 불변"이라고 정했으므로 내용은 어차피 같습니다.
                peer.Inputs[inputTick] = new PendingInput
                {
                    MoveX = moveX / 127f,
                    MoveZ = moveZ / 127f,
                    Yaw = (float)(aimYaw * 360.0 / 65536.0),
                    Sprint = (held & 1) != 0,
                    Jump = (pressed & 1) != 0,
                    Fire = (pressed & 2) != 0,
                    ShotIdentifier = shotIdentifier
                };
            }
        }
    }

    private void HandleClockProbe(byte[] datagram, IPEndPoint sender)
    {
        if (datagram.Length != UdpHeaderSize + 28) return;

        int offset = UdpHeaderSize + 12;
        uint probeIdentifier = ReadUInt32(datagram, ref offset);
        uint actorEntityIdentifier = ReadUInt32(datagram, ref offset);
        ulong clientSendMicroseconds = ReadUInt64(datagram, ref offset);

        ulong receiveMicroseconds = NowMicroseconds();

        byte[] body = new byte[56];
        int write = WriteWorldContext(body, 0);
        WriteUInt32(body, ref write, probeIdentifier);
        WriteUInt32(body, ref write, actorEntityIdentifier);
        WriteUInt64(body, ref write, clientSendMicroseconds);
        WriteUInt64(body, ref write, receiveMicroseconds);
        WriteUInt64(body, ref write, NowMicroseconds());
        WriteUInt32(body, ref write, _hostTick);
        WriteUInt64(body, ref write, NowMicroseconds());

        SendUdp(sender, HostClockProbeResponseId, body);
    }

    private void BroadcastSnapshot()
    {
        lock (_gate)
        {
            if (_peers.Count == 0) return;

            _snapshotIdentifier++;

            int size = 28 + CharacterRecordSize * _peers.Count;
            byte[] body = new byte[size];
            int offset = WriteWorldContext(body, 0);
            WriteUInt32(body, ref offset, _snapshotIdentifier);
            WriteUInt32(body, ref offset, _hostTick);
            WriteUInt32(body, ref offset, _eventSequence);
            body[offset++] = 0;                     // partIndex
            body[offset++] = 1;                     // partCount
            body[offset++] = (byte)_peers.Count;    // characterCount
            body[offset++] = 0;                     // bodyCount

            for (int i = 0; i < _peers.Count; i++) WriteCharacterRecord(body, ref offset, _peers[i]);

            for (int i = 0; i < _peers.Count; i++)
            {
                if (_peers[i].UdpEndpoint == null) continue;
                SendUdp(_peers[i].UdpEndpoint, WorldSnapshotNotificationId, body);
            }
        }
    }

    private void WriteCharacterRecord(byte[] body, ref int offset, Peer peer)
    {
        WriteUInt32(body, ref offset, peer.EntityIdentifier);
        WriteUInt32(body, ref offset, peer.StateRevision);
        WriteUInt32(body, ref offset, peer.LastResolvedInputTick);
        WriteVector3(body, ref offset, peer.Position);
        WriteSingle(body, ref offset, peer.Yaw);
        WriteVector3(body, ref offset, peer.MotorVelocity);
        WriteVector3(body, ref offset, peer.ExternalVelocity);

        ushort flags = 0;
        if (peer.Grounded) flags |= 1;
        bool stunned = peer.StunUntilTick != 0 &&
            unchecked((int)(peer.StunUntilTick - _hostTick)) > 0;
        if (stunned) flags |= 16;
        if (!peer.Grounded) flags |= peer.MotorVelocity.y > 0f ? (ushort)4 : (ushort)8;
        WriteUInt16(body, ref offset, flags);

        body[offset++] = (byte)(stunned ? 1 : 0); // movementMode
        WriteUInt16(body, ref offset, 10000);     // moveSpeedRateBp
        WriteUInt32(body, ref offset, peer.StunUntilTick);
        WriteUInt32(body, ref offset, 0u);        // nextJumpTick
        WriteUInt32(body, ref offset, 0u);        // jumpBufferUntilTick
        WriteUInt32(body, ref offset, 0u);        // coyoteUntilTick
        WriteUInt16(body, ref offset, 0);         // actionId
        WriteUInt32(body, ref offset, 0u);        // actionSequence
        WriteUInt32(body, ref offset, 0u);        // actionStartTick
        WriteUInt32(body, ref offset, peer.LastEffectIdentifier);
        WriteUInt32(body, ref offset, 0u);        // carriedPaintingEntityId
    }

    private void SendUdp(IPEndPoint target, ushort packetId, byte[] body)
    {
        byte[] frame = new byte[UdpHeaderSize + body.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(0, 2), (ushort)frame.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(2, 2), packetId);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4, 4), _snapshotIdentifier);
        Buffer.BlockCopy(body, 0, frame, UdpHeaderSize, body.Length);

        try { _udp.Send(frame, frame.Length, target); }
        catch (Exception) { }
    }

    private ulong NowMicroseconds() => (ulong)(_clock.Elapsed.TotalMilliseconds * 1000.0);

    // ------------------------------------------------------------------ 바이트 도우미

    private int WriteWorldContext(byte[] buffer, int offset)
    {
        WriteUInt32(buffer, ref offset, _roomIdentifier);
        WriteUInt32(buffer, ref offset, _worldEpoch);
        WriteUInt32(buffer, ref offset, _authorityEpoch);
        return offset;
    }

    private static void WriteUInt16(byte[] buffer, ref int offset, ushort value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(offset, 2), value);
        offset += 2;
    }

    private static void WriteUInt32(byte[] buffer, ref int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(offset, 4), value);
        offset += 4;
    }

    private static void WriteUInt64(byte[] buffer, ref int offset, ulong value)
    {
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(offset, 8), value);
        offset += 8;
    }

    private static void WriteSingle(byte[] buffer, ref int offset, float value)
    {
        WriteUInt32(buffer, ref offset, unchecked((uint)BitConverter.SingleToInt32Bits(value)));
    }

    private static void WriteVector3(byte[] buffer, ref int offset, Vector3 value)
    {
        WriteSingle(buffer, ref offset, value.x);
        WriteSingle(buffer, ref offset, value.y);
        WriteSingle(buffer, ref offset, value.z);
    }

    private static ushort ReadUInt16(byte[] buffer, ref int offset)
    {
        ushort value = BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(offset, 2));
        offset += 2;
        return value;
    }

    private static uint ReadUInt32(byte[] buffer, ref int offset)
    {
        uint value = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(offset, 4));
        offset += 4;
        return value;
    }

    private static ulong ReadUInt64(byte[] buffer, ref int offset)
    {
        ulong value = BinaryPrimitives.ReadUInt64LittleEndian(buffer.AsSpan(offset, 8));
        offset += 8;
        return value;
    }
}
