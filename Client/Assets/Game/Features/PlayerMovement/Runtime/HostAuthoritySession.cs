using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 호스트 권위 월드의 <b>세대와 시간축</b>을 관리하는 앱 수명 서비스입니다.
/// </summary>
/// <remarks>
/// 이동과 공격이 성립하기 위한 최소 전제 — 내 EntityId가 무엇인지, 지금이 몇 번째 월드
/// 인지, 호스트의 tick이 지금 몇인지 — 를 한곳에 모읍니다. 이것들이 서비스마다 흩어져
/// 있으면 세대가 바뀌는 순간 일부만 갱신되어 "이전 매치의 패킷이 새 매치에 섞이는" 종류의
/// 버그가 납니다.
///
/// <b>tick 추정이 이 서비스의 핵심입니다.</b> 클라이언트는 호스트의 tick을 직접 볼 수
/// 없고, 입력에는 "이 입력을 적용할 목표 tick"을 적어야 합니다. 너무 과거를 적으면
/// 호스트가 이미 지나쳐 버리고, 너무 미래를 적으면 입력이 그만큼 늦게 반영됩니다.
/// </remarks>
public interface IHostAuthoritySession : IDisposable
{
    /// <summary>현재 월드 세대입니다. 아직 권위 구성을 받지 못했으면 기본값입니다.</summary>
    HostWorldContext World { get; }

    /// <summary>권위 구성을 받아 세대가 정해졌으면 true입니다.</summary>
    bool HasWorld { get; }

    /// <summary>내가 조종할 캐릭터 Entity입니다. 모르면 0입니다.</summary>
    uint SelfEntityIdentifier { get; }

    /// <summary>물리 권위를 가진 플레이어입니다. 로비 방장과 다를 수 있습니다.</summary>
    uint HostPlayerIdentifier { get; }

    ushort SimulationHz { get; }
    ushort InputSendHz { get; }
    ushort SnapshotHz { get; }

    /// <summary>호스트가 동적 Entity를 발급하기 시작하는 번호입니다.</summary>
    uint DynamicEntityBase { get; }

    byte MaximumPlayers { get; }

    /// <summary>시뮬레이션이 시작되어 입력을 보낼 수 있는 상태면 true입니다.</summary>
    bool IsSimulating { get; }

    /// <summary>시뮬레이션 시작 tick입니다.</summary>
    uint StartHostTick { get; }

    /// <summary>호스트가 준 RNG seed입니다. 연출 재현용입니다.</summary>
    uint RandomSeed { get; }

    /// <summary>현재 월드에서 2603 게임 단계 확정을 하나라도 받았으면 true입니다.</summary>


    /// <summary>시계 왕복을 한 번이라도 성공했으면 true입니다.</summary>
    bool HasClock { get; }

    /// <summary>마지막으로 측정한 왕복 시간(초)입니다. 아직 없으면 음수입니다.</summary>
    float RoundTripSeconds { get; }

    /// <summary>지금 호스트가 돌고 있을 것으로 추정하는 tick입니다.</summary>
    uint EstimatedHostTick { get; }

    /// <summary>
    /// 지금 만드는 입력에 적을 목표 tick입니다.
    /// </summary>
    /// <remarks>
    /// 추정 tick보다 <b>앞선</b> 값입니다. 입력이 호스트에 도착하기까지 걸리는 시간을
    /// 미리 더해 두지 않으면, 도착했을 때는 이미 지나간 tick이라 호스트가 버립니다.
    /// </remarks>
    uint NextInputTick { get; }

    HostAuthorityDiagnostics Diagnostics { get; }

    /// <summary>새 월드의 권위 구성을 받았습니다. 모든 이동 상태를 비워야 합니다.</summary>
    event Action<HostWorldContext> WorldChanged;

    /// <summary>시뮬레이션이 시작됐습니다.</summary>
    event Action Started;

    /// <summary>시뮬레이션이 끝났습니다. 호스트 이탈이면 세션 종료입니다.</summary>
    event Action<SimulationEndReason> Ended;

    /// <summary>서버가 검증한 새 인게임 단계를 받았습니다.</summary>

    /// <summary>
    /// 받은 패킷이 현재 세대의 것인지 확인합니다. 상태를 바꾸기 전에 반드시 부릅니다.
    /// </summary>
    bool Accepts(in HostWorldContext world);

    /// <summary>로딩이 끝났음을 서버에 알립니다.</summary>
    Task MarkReadyAsync(ulong contentHash, CancellationToken cancellationToken = default);

    /// <summary>매 프레임 부릅니다. 시계 probe 주기를 여기서 셉니다.</summary>
    void Tick();
}

/// <summary>호스트 교체 때 actor 복원을 시뮬레이션 시작과 분리하는 제어 계약입니다.</summary>
public interface IHostMigrationSession
{
    event Action<HostMigrationSeedNotification> MigrationSeedReceived;

    Task MarkMigrationReadyAsync(
        ulong migrationIdentifier,
        HostMigrationRestoreDisposition disposition,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// 2603·2502/2600/2601(TCP)과 2505~2508(UDP)로
/// <see cref="IHostAuthoritySession"/>을 구현합니다.
/// </summary>
public sealed class HostAuthoritySession : IHostAuthoritySession, IHostMigrationSession
{
    /// <summary>표준안이 정한 시계 probe 상한입니다 — 최대 1Hz.</summary>
    public const float DefaultClockProbeInterval = 1f;

    /// <summary>
    /// 왕복 시간 위에 얹는 여유입니다.
    /// </summary>
    /// <remarks>
    /// 입력은 목표 tick보다 늦게 도착하면 버려집니다. 왕복 시간은 매번 흔들리므로
    /// 딱 맞춰 보내면 절반은 늦습니다. 두 tick어치 여유가 조작 지연으로는 60Hz 기준
    /// 33ms이고, 그 대가로 입력 유실이 눈에 띄게 줄어듭니다.
    /// </remarks>
    public const int DefaultInputLeadTicks = 2;

    private readonly INetworkClient _tcp;
    private readonly IUdpNetworkClient _udp;
    private readonly Func<float> _clock;
    private readonly float _clockProbeInterval;
    private readonly int _inputLeadTicks;
    private readonly CompositeSubscription _subscriptions = new();

    /// <summary>
    /// 클라이언트 시계의 원점입니다. 단조 시각을 마이크로초로 만들 때 씁니다.
    /// </summary>
    private readonly float _clockOrigin;

    private uint _nextProbeIdentifier = 1;
    private uint _pendingProbeIdentifier;
    private bool _hasPendingProbe;
    private float _nextProbeAt;

    /// <summary>
    /// 마지막 왕복에서 얻은 "호스트 tick과 그 tick이 끝난 로컬 시각"의 짝입니다.
    /// </summary>
    private uint _anchorHostTick;
    private float _anchorLocalTime;

    /// <summary>
    /// 기준점이 하나라도 잡혔는지입니다.
    /// </summary>
    /// <remarks>
    /// <see cref="HasClock"/>과 다릅니다. 시계 왕복이 아직 없어도 시뮬레이션 시작
    /// 알림이 기준점을 줍니다. 둘을 같은 것으로 다루면, probe가 유실되는 동안 추정
    /// tick이 시작값에 얼어붙고 입력이 <b>단 한 tick</b>만 기록됩니다 — 화면에서는
    /// "캐릭터가 처음 한 걸음만 움직이고 멈추는" 증상입니다.
    /// </remarks>
    private bool _hasAnchor;

    private bool _disposed;

    /// <summary>
    /// 방을 나가면 이 세션도 멈춰야 합니다. 방에 종속된 다른 서비스들과 같은 이유입니다.
    /// </summary>
    private readonly IRoomService _room;

    public HostAuthoritySession(
        INetworkClient tcp,
        IUdpNetworkClient udp,
        Func<float> clock = null,
        float clockProbeInterval = DefaultClockProbeInterval,
        int inputLeadTicks = DefaultInputLeadTicks,
        IRoomService room = null)
    {
        if (clockProbeInterval <= 0f) throw new ArgumentOutOfRangeException(nameof(clockProbeInterval));
        if (inputLeadTicks < 0) throw new ArgumentOutOfRangeException(nameof(inputLeadTicks));

        _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
        _udp = udp ?? throw new ArgumentNullException(nameof(udp));

        // 테스트가 시간을 통제할 수 있도록 시계를 주입받습니다. unscaledTime을 쓰는 이유는
        // 일시정지나 슬로모션 중에도 네트워크 주기는 그대로여야 하기 때문입니다.
        _clock = clock ?? (() => Time.unscaledTime);
        _clockProbeInterval = clockProbeInterval;
        _inputLeadTicks = inputLeadTicks;
        _clockOrigin = _clock();

        _subscriptions.Add(_tcp.Messages.Subscribe<AuthorityContextNotification>(OnAuthorityContext));
        _subscriptions.Add(_tcp.Messages.Subscribe<HostMigrationSeedNotification>(OnMigrationSeed));
        _subscriptions.Add(_tcp.Messages.Subscribe<SimulationStartedNotification>(OnSimulationStarted));
        _subscriptions.Add(_tcp.Messages.Subscribe<SimulationEndedNotification>(OnSimulationEnded));
        _subscriptions.Add(_udp.Messages.Subscribe<HostClockProbeResponse>(OnClockReply));

        // 2601은 방에 브로드캐스티됩니다 — 이미 나간 사람에게는 오지 않습니다.
        // 구독하지 않으면 퇴장 후에도 IsSimulating 이 켜져 있어 1초마다 2505를 계속
        // 보내고, 서버는 바인딩이 없는 엔드포인트라며 거부 경고를 무한히 쌓습니다.
        _room = room;
        if (_room != null) _room.Exited += OnRoomExited;
    }

    public HostWorldContext World { get; private set; }
    public bool HasWorld => World.IsValid;
    public uint SelfEntityIdentifier { get; private set; }
    public uint HostPlayerIdentifier { get; private set; }
    public ushort SimulationHz { get; private set; } = 60;
    public ushort InputSendHz { get; private set; } = 30;
    public ushort SnapshotHz { get; private set; } = 30;
    public uint DynamicEntityBase { get; private set; } = 1024;
    public byte MaximumPlayers { get; private set; } = 4;
    public bool IsSimulating { get; private set; }
    public uint StartHostTick { get; private set; }
    public uint RandomSeed { get; private set; }
    public bool HasClock { get; private set; }
    public float RoundTripSeconds { get; private set; } = -1f;
    public HostAuthorityDiagnostics Diagnostics { get; } = new HostAuthorityDiagnostics();

    public event Action<HostWorldContext> WorldChanged;
    public event Action Started;
    public event Action<SimulationEndReason> Ended;
    public event Action<HostMigrationSeedNotification> MigrationSeedReceived;

    public uint EstimatedHostTick
    {
        get
        {
            if (!_hasAnchor) return StartHostTick;

            float elapsed = _clock() - _anchorLocalTime;
            if (elapsed < 0f) elapsed = 0f;

            // 음수 방향으로는 절대 되돌리지 않습니다. tick이 뒤로 가면 입력 history의
            // 순서 가정이 무너집니다.
            long advanced = (long)(elapsed * SimulationHz);
            return unchecked((uint)(_anchorHostTick + (ulong)advanced));
        }
    }

    public uint NextInputTick
    {
        get
        {
            // 왕복의 절반이 편도 지연입니다. 여기에 고정 여유를 더합니다.
            int latencyTicks = RoundTripSeconds > 0f
                ? Mathf.CeilToInt(RoundTripSeconds * 0.5f * SimulationHz)
                : 0;

            return unchecked(EstimatedHostTick + (uint)(latencyTicks + _inputLeadTicks));
        }
    }

    public bool Accepts(in HostWorldContext world)
    {
        if (!HasWorld) return false;

        // 세 값이 모두 같아야 합니다. authorityEpoch까지 보는 것은 이전 호스트가 보낸
        // 패킷을 막기 위해서입니다 — 호스트가 바뀌면 roomId와 worldEpoch는 그대로입니다.
        return world == World;
    }

    public Task MarkReadyAsync(ulong contentHash, CancellationToken cancellationToken = default)
    {
        if (_disposed) return Task.CompletedTask;

        if (!HasWorld)
            throw new InvalidOperationException(
                "권위 구성(2502)을 받기 전에는 Ready를 보낼 수 없습니다.");

        return _tcp.SendAsync(new SimulationReadyRequest(World, contentHash), cancellationToken)
            .AsTask();
    }

    public Task MarkMigrationReadyAsync(
        ulong migrationIdentifier,
        HostMigrationRestoreDisposition disposition,
        CancellationToken cancellationToken = default)
    {
        if (_disposed) return Task.CompletedTask;
        if (!HasWorld || migrationIdentifier == 0)
            throw new InvalidOperationException(
                "현재 권위 context와 유효한 migration ID가 있어야 복원 완료를 보낼 수 있습니다.");

        return _tcp.SendAsync(
            new HostMigrationReadyRequest(World, migrationIdentifier, disposition),
            cancellationToken).AsTask();
    }

    public void Tick()
    {
        // 2601 이후 같은 WorldContext는 더 이상 서버에서 유효하지 않습니다. 종료 상태에서
        // probe를 계속 보내면 context reject만 누적되고 새 2502/2600를 기다리지 못합니다.
        if (_disposed || !HasWorld || !IsSimulating) return;
        if (_udp.State != NetworkConnectionState.Connected) return;

        float now = _clock();
        if (now < _nextProbeAt) return;

        _nextProbeAt = now + _clockProbeInterval;
        SendClockProbe(now);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_room != null) _room.Exited -= OnRoomExited;
        _subscriptions.Dispose();
    }

    // ------------------------------------------------------------------ 생명주기

    private void OnAuthorityContext(AuthorityContextNotification notification)
    {
        if (_disposed) return;

        // 같은 세대를 다시 받는 것은 정상입니다(재전송·재접속). 상태를 두 번 비우지
        // 않도록 값이 실제로 바뀔 때만 갱신합니다.
        bool worldChanged = World != notification.World;

        World = notification.World;
        SelfEntityIdentifier = notification.SelfEntityIdentifier;
        HostPlayerIdentifier = notification.HostPlayerIdentifier;
        SimulationHz = notification.SimulationHz;
        InputSendHz = notification.InputSendHz;
        SnapshotHz = notification.SnapshotHz;
        DynamicEntityBase = notification.DynamicEntityBase;
        MaximumPlayers = notification.MaximumPlayers;

        if (worldChanged)
        {
            // 새 월드의 시간축은 이전 월드와 무관합니다. 시계를 그대로 두면 첫 입력이
            // 엉뚱한 tick을 달고 나갑니다.
            ClearTimeline();

            WorldChanged?.Invoke(World);
        }
    }

    private void OnMigrationSeed(HostMigrationSeedNotification notification)
    {
        if (_disposed || !Accepts(notification.World)) return;
        MigrationSeedReceived?.Invoke(notification);
    }

    /// <summary>
    /// 월드가 바뀌거나 끝났을 때 비우는 시간축 상태입니다.
    /// </summary>
    private void ClearTimeline()
    {
        HasClock = false;
        _hasAnchor = false;
        RoundTripSeconds = -1f;
        _hasPendingProbe = false;
        IsSimulating = false;
        StartHostTick = 0;

        // 다음 프레임에 바로 재보정합니다.
        _nextProbeAt = 0f;
    }

    /// <summary>
    /// 방을 나갔습니다. 권위 월드는 방과 수명이 같으므로 여기서 버립니다.
    /// </summary>
    /// <remarks>
    /// 이 세션은 <c>GameInstance.Update</c> 가 매 프레임 <see cref="Tick"/> 하는 앱 수준
    /// 객체라, 씨이 내려가도 살아있고 재접속도 넘어서 살아남습니다. 2000 을 보내는
    /// 부품들은 씨 오브젝트라 함께 죽지만, 2505 는 이곳에서 나가므로 명시적으로
    /// 멈춰야 합니다.
    /// </remarks>
    private void OnRoomExited(RoomExitedInfo info)
    {
        if (_disposed || !HasWorld) return;

        World = default;
        SelfEntityIdentifier = 0;
        HostPlayerIdentifier = 0;
        ClearTimeline();

        // 권위 시뮬레이션을 물고 있던 쪽도 같은 경로로 정리되게 합니다.
        WorldChanged?.Invoke(World);
    }

    private void OnSimulationStarted(SimulationStartedNotification notification)
    {
        if (_disposed || !Accepts(notification.World)) return;

        StartHostTick = notification.StartHostTick;
        RandomSeed = notification.RandomSeed;
        IsSimulating = true;

        // 아직 시계 왕복이 없으면 시작 tick을 기준점으로 삼습니다. 정확하지는 않지만
        // 첫 probe가 돌아올 때까지 입력을 아예 못 보내는 것보다는 낫습니다.
        if (!HasClock)
        {
            _anchorHostTick = notification.StartHostTick;
            _anchorLocalTime = _clock();
            _hasAnchor = true;
        }

        Started?.Invoke();
    }

    private void OnSimulationEnded(SimulationEndedNotification notification)
    {
        if (_disposed || !Accepts(notification.World)) return;

        IsSimulating = false;
        Ended?.Invoke(notification.Reason);
    }

                // 서버는 같은 revision·같은 내용을 멱등 재전송할 수 있습니다. 내용이
                // 다르면 서버 검증이 깨진 것이므로 기존 확정을 보존하고 버립니다.
    // ------------------------------------------------------------------ 시계

    private void SendClockProbe(float now)
    {
        uint probeIdentifier = _nextProbeIdentifier++;
        if (_nextProbeIdentifier == 0) _nextProbeIdentifier = 1;

        _pendingProbeIdentifier = probeIdentifier;
        _hasPendingProbe = true;

        HostClockProbeRequest request = new HostClockProbeRequest(
            World, probeIdentifier, SelfEntityIdentifier, ToMicroseconds(now));

        Diagnostics.ClockProbesSent++;
        _ = ObserveSendAsync(_udp.SendAsync(request));
    }

    private void OnClockReply(HostClockProbeResponse reply)
    {
        if (_disposed) return;

        if (!Accepts(reply.World))
        {
            Diagnostics.ClockRepliesDropped++;
            return;
        }

        if (reply.ActorEntityIdentifier != SelfEntityIdentifier ||
            reply.HostSendMicroseconds < reply.HostReceiveMicroseconds ||
            reply.HostSendMicroseconds < reply.HostTickEndMicroseconds)
        {
            Diagnostics.ClockRepliesDropped++;
            return;
        }

        // 짝이 맞지 않는 응답은 버립니다. 늦게 도착한 이전 probe의 답으로 시계를
        // 흔들면 tick 추정이 앞뒤로 요동칩니다.
        if (!_hasPendingProbe || reply.ProbeIdentifier != _pendingProbeIdentifier)
        {
            Diagnostics.ClockRepliesDropped++;
            return;
        }

        _hasPendingProbe = false;

        float now = _clock();
        ulong clientReceiveMicroseconds = ToMicroseconds(now);

        // 왕복에서 호스트가 들고 있던 시간을 빼면 순수 네트워크 왕복입니다.
        double totalMicroseconds = clientReceiveMicroseconds - (double)reply.ClientSendMicroseconds;
        double hostHeldMicroseconds =
            (double)reply.HostSendMicroseconds - reply.HostReceiveMicroseconds;
        double roundTripMicroseconds = totalMicroseconds - hostHeldMicroseconds;

        // 시계가 뒤로 간 것처럼 보이면(음수) 측정이 오염된 것이므로 버립니다.
        if (roundTripMicroseconds < 0.0 || double.IsNaN(roundTripMicroseconds))
        {
            Diagnostics.ClockRepliesDropped++;
            return;
        }

        RoundTripSeconds = (float)(roundTripMicroseconds / 1_000_000.0);
        Diagnostics.RoundTripMilliseconds = RoundTripSeconds * 1000f;

        // hostTick이 끝난 순간(hostTickEndUs)이 로컬 시각으로 언제였는지 되짚습니다.
        // 그 시각 이후로는 SimulationHz로 흘렀다고 보고 지금 tick을 셉니다.
        double hostSendToTickEnd =
            (double)reply.HostSendMicroseconds - reply.HostTickEndMicroseconds;
        double localTickEnd =
            now - (roundTripMicroseconds * 0.5 + hostSendToTickEnd) / 1_000_000.0;

        _anchorHostTick = reply.HostTick;
        _anchorLocalTime = (float)localTickEnd;
        _hasAnchor = true;
        HasClock = true;
        Diagnostics.ClockRepliesApplied++;
    }

    /// <summary>
    /// 로컬 <b>단조</b> 시각을 마이크로초로 바꿉니다.
    /// </summary>
    /// <remarks>
    /// 벽시계(<c>DateTime.UtcNow</c>)를 쓰지 않는 이유는 NTP 보정 순간 시각이 앞뒤로
    /// 튀기 때문입니다. 그 튐이 그대로 tick 추정에 들어가면 캐릭터가 순간이동합니다.
    /// 원점은 이 서비스가 만들어진 시각이며, 호스트와 원점을 맞출 필요는 없습니다 —
    /// 왕복 계산은 차이만 쓰기 때문입니다.
    /// </remarks>
    private ulong ToMicroseconds(float localTime)
    {
        double elapsed = localTime - _clockOrigin;
        if (elapsed < 0.0) elapsed = 0.0;
        return (ulong)(elapsed * 1_000_000.0);
    }

    private async Task ObserveSendAsync(ValueTask send)
    {
        try
        {
            await send;
        }
        catch (Exception exception)
        {
            // 1Hz라 로그가 도배되지는 않지만, 연결이 끊긴 동안 계속 남기면 원인
            // 패킷을 찾기 어려워지므로 처음 몇 번만 남깁니다.
            if (Diagnostics.ClockProbesSent <= 3)
                LogPrinter.LogWarning($"[HostAuthority] 시계 probe 전송 실패: {exception.Message}");
        }
    }
}
