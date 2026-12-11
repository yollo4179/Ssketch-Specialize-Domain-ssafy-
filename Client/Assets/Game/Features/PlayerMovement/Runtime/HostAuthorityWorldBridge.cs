using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;

/// <summary>
/// Unity 물리 호스트의 네트워크 경계입니다.
/// 참가자의 2001 입력과 호스트 본인의 로컬 명령을 같은 <see cref="HostWorldRunner"/>
/// 입력 버퍼에 넣고, 한 번의 60Hz 물리 처리 결과를 2002으로 올립니다. 일반 참가자가
/// 보낸 좌표를 권위 상태로 채택하는 경로는 없습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class HostAuthorityWorldBridge : MonoBehaviour
{
    private const string DisableDetailedInputDiagnosticsArgument =
        "-disable-rubber-banding-detail";

    /// <summary>일반 입력별 삽입과 tick별 fallback 상세 문자열을 출력할지를 나타내는 상태입니다.</summary>
    private static readonly bool DetailedInputDiagnosticsEnabled =
        ReadDetailedInputDiagnosticsEnabled();

    /// <summary>게스트 입력 batch의 월드 검증부터 명령별 처리가 끝날 때까지를 나타내는 상태입니다.</summary>
    private static readonly ProfilerMarker GuestInputHandlerProfilerMarker =
        new ProfilerMarker("HostAuthority.PlayerInputBatch.Handler");
    /// <summary>게스트 명령 하나를 권위 입력 버퍼에 삽입하는 구간을 나타내는 상태입니다.</summary>
    private static readonly ProfilerMarker GuestInputSubmitProfilerMarker =
        new ProfilerMarker("HostAuthority.PlayerInputBatch.SubmitInput");
    /// <summary>게스트 명령의 최초 삽입 통계와 상세 로그를 기록하는 구간을 나타내는 상태입니다.</summary>
    private static readonly ProfilerMarker GuestInputDiagnosticsProfilerMarker =
        new ProfilerMarker("HostAuthority.PlayerInputBatch.Diagnostics");

    private const int MinimumHostFrameRate = 60;
    private const float DiagnosticsIntervalSeconds = 1f;
    private const int MaximumGuestInputBatchesPerTick = 64;

    private readonly Dictionary<uint, HostAuthoritativeCharacter> _actors = new();
    // 권위 actor 를 어떤 캐릭터로 세웠는지. 스킨이 바뀜으면 이 값과 달라집니다.
    private readonly Dictionary<uint, ePrefabId> _actorPrefabByEntity = new();
    private readonly List<uint> _staleActors = new();

    /// <summary>
    /// 스킨 교체로 잠시 내렸다가 다시 세우는 actor 의 <b>서 있던 자리</b>입니다.
    /// </summary>
    /// <remarks>
    /// <see cref="RegisterRemoteActors"/>는 본래 새로 들어온 사람을 세우는 곳이라 스폰
    /// 지점에 놓습니다. 스킨 교체에도 그 경로를 그대로 쓰면 <b>서 있던 자리를 잃고
    /// 대기방 중앙으로 순간이동</b>합니다 — 호스트가 권위라 그 좌표가 다음 스냅샷으로
    /// 나가고, 당사자 화면에서는 자기가 끌려간 것으로 보입니다.
    ///
    /// 그래서 교체일 때만 좌표를 남겨 두고, 재등록이 끝나면 비웁니다. 진짜 입장은
    /// 여기에 값이 없으므로 예전처럼 스폰 지점에 섭니다.
    /// </remarks>
    private readonly Dictionary<uint, StandingPlacement> _placementBeforeSkinSwap = new();

    /// <summary>
    /// 스킨 교체로 다시 세울 때 물려받을 자리와 <b>바라보던 방향</b>입니다.
    /// </summary>
    /// <remarks>
    /// 위치와 시선이 <b>서로 다른 Transform</b>에 있습니다. 위치는 루트
    /// (<see cref="CharacterController"/>)가 갖고, 시선은
    /// <see cref="CharacterRig.VisualRoot"/>가 갖습니다
    /// (<see cref="CharacterMotor.VisualYaw"/>). 루트만 물려받으면 제자리에 서기는 하지만
    /// <b>프리팹 기본 방향</b>을 보고 서 있습니다 — 처음에 이걸 빠뜨려 스킨을 바꾼
    /// 게스트가 한 방향으로 돌아갔습니다.
    /// </remarks>
    private readonly struct StandingPlacement
    {
        public StandingPlacement(Vector3 position, Quaternion rotation, float visualYaw)
        {
            Position = position;
            Rotation = rotation;
            VisualYaw = visualYaw;
        }

        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
        public float VisualYaw { get; }
    }

    private readonly struct InputDiagnosticsSnapshot
    {
        public InputDiagnosticsSnapshot(HostInputDiagnostics diagnostics)
        {
            Accepted = diagnostics.Accepted;
            Duplicates = diagnostics.Duplicates;
            Conflicts = diagnostics.Conflicts;
            Stale = diagnostics.Stale;
            StaleAfterFallback = diagnostics.StaleAfterFallback;
            StaleDuplicate = diagnostics.StaleDuplicate;
            StaleUnclassified = diagnostics.StaleUnclassified;
            Invalid = diagnostics.Invalid;
            CapacityRejected = diagnostics.CapacityRejected;
            ReceivedResolved = diagnostics.ReceivedResolved;
            HeldFallbacks = diagnostics.HeldFallbacks;
            NeutralFallbacks = diagnostics.NeutralFallbacks;
        }

        public int Accepted { get; }
        public int Duplicates { get; }
        public int Conflicts { get; }
        public int Stale { get; }
        public int StaleAfterFallback { get; }
        public int StaleDuplicate { get; }
        public int StaleUnclassified { get; }
        public int Invalid { get; }
        public int CapacityRejected { get; }
        public int ReceivedResolved { get; }
        public int HeldFallbacks { get; }
        public int NeutralFallbacks { get; }

        /// <summary>새 입력 버퍼로 교체되어 누계가 이전 기준선보다 작아졌는지를 나타내는 상태입니다.</summary>
        public bool HasRegressedFrom(in InputDiagnosticsSnapshot previous) =>
            Accepted < previous.Accepted ||
            Duplicates < previous.Duplicates ||
            Conflicts < previous.Conflicts ||
            Stale < previous.Stale ||
            StaleAfterFallback < previous.StaleAfterFallback ||
            StaleDuplicate < previous.StaleDuplicate ||
            StaleUnclassified < previous.StaleUnclassified ||
            Invalid < previous.Invalid ||
            CapacityRejected < previous.CapacityRejected ||
            ReceivedResolved < previous.ReceivedResolved ||
            HeldFallbacks < previous.HeldFallbacks ||
            NeutralFallbacks < previous.NeutralFallbacks;
    }

    /// <summary>고유 게스트 명령의 첫 호스트 삽입 결과를 1초 동안 집계하는 상태입니다.</summary>
    private sealed class GuestInsertWindow
    {
        public readonly HashSet<uint> ObservedInputTicks = new();
        public int FirstArrivals;
        public int Accepted;
        public int RejectedStale;
        public int OtherRejected;
        public int EdgeCommands;
        public int NonPositiveSlack;
        public int OneTickSlack;
        public int MinimumSlack;
        public int MaximumSlack;
        public bool HasSlack;
        public int QueuedBeforeResolveStale;
        public double QueueWaitMillisecondsTotal;
        public double MaximumQueueWaitMilliseconds;
        public int QueueWaitSamples;

        public void Reset()
        {
            FirstArrivals = 0;
            Accepted = 0;
            RejectedStale = 0;
            OtherRejected = 0;
            EdgeCommands = 0;
            NonPositiveSlack = 0;
            OneTickSlack = 0;
            MinimumSlack = 0;
            MaximumSlack = 0;
            HasSlack = false;
            QueuedBeforeResolveStale = 0;
            QueueWaitMillisecondsTotal = 0d;
            MaximumQueueWaitMilliseconds = 0d;
            QueueWaitSamples = 0;
        }
    }

    /// <summary>게스트별 연속 fallback과 이동 중 Neutral을 1초 동안 집계하는 상태입니다.</summary>
    private sealed class GuestResolutionWindow
    {
        public readonly GuestFallbackInputDiagnostics FallbackInputs = new();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public GuestFallbackInputDiagnostics BenchmarkFallbackInputs;
        public long BenchmarkStart;
        public int BenchmarkReceived;
#endif
        public int CurrentFallbackRun;
        public int MaximumFallbackRun;
        public int MovingNeutralTicks;
        public bool LastReceivedWasMoving;

        public void Observe(in HostResolvedInput input)
        {
            if (input.Source == HostInputResolutionSource.Received)
            {
                CurrentFallbackRun = 0;
                LastReceivedWasMoving =
                    input.Command.MoveX != 0 || input.Command.MoveZ != 0;
                return;
            }

            CurrentFallbackRun++;
            MaximumFallbackRun = Math.Max(MaximumFallbackRun, CurrentFallbackRun);
            if (input.Source == HostInputResolutionSource.NeutralFallback &&
                LastReceivedWasMoving)
            {
                MovingNeutralTicks++;
            }
        }

        public void ResetWindow()
        {
            // 연속 공백은 1초 경계를 넘어갈 수 있으므로 현재 길이는 유지하는 상태입니다.
            MaximumFallbackRun = CurrentFallbackRun;
            MovingNeutralTicks = 0;
        }
    }

    private readonly List<GameObject> _remoteActors = new();
    private readonly HashSet<uint> _registeredCharacterEntities = new();
    private readonly Dictionary<uint, bool> _stunStateByEntity = new();
    private readonly Dictionary<uint, uint> _lastStunSnapshotTickByEntity = new();
    private readonly Dictionary<uint, InputDiagnosticsSnapshot> _lastInputDiagnosticsByEntity = new();
    /// <summary>Entity별 고유 명령 첫 삽입 여유를 1초 단위로 집계하는 상태입니다.</summary>
    private readonly Dictionary<uint, GuestInsertWindow> _guestInsertWindowByEntity = new();
    /// <summary>actor 교체가 걸쳐 완전하지 않은 다음 입력 요약의 사유를 나타내는 상태입니다.</summary>
    private readonly Dictionary<uint, string> _partialInputSummaryReasonByEntity = new();
    /// <summary>게스트별 연속 fallback과 이동 중 Neutral 집계를 나타내는 상태입니다.</summary>
    private readonly Dictionary<uint, GuestResolutionWindow> _guestResolutionWindowByEntity = new();
    private HostWorldContext _inputDiagnosticsWorld;

    private IHostAuthoritySession _session;
    private IHostMigrationSession _migrationSession;
    private IUdpNetworkClient _udp;
    private IWorldSnapshotService _snapshots;
    private IPlayerInputStream _localInput;
    private UserSessionManager _userSession;
    private IRoomService _room;
    private IEntityIdRegistry _entityIds;
    private PrefabFactory _prefabs;
    private ePrefabId _characterPrefab;
    private PlayerMovementConfig _movementConfig;
    private PlayerAnimationConfig _animationConfig;
    private GameObject _localPlayer;
    private CharacterMotor _localMotor;
    private HostAuthorityCharacterSpawner _remotePresentation;
    private Func<int, Vector3> _spawnPoint;
    private RoomCharacterResolver _characters;
    private Func<uint, bool> _isActorCarrying;
    private IDisposable _inputSubscription;
    private IDisposable _clockProbeSubscription;
    private IDisposable _stunLogSubscription;
    private IDisposable _localTickBinding;
    private HostWorldRunner _runner;
    private HostAuthoritativeCharacter _localActor;
    private uint _nextSnapshotIdentifier = 1;
    private int _snapshotStride = 2;

    /// <summary>같은 GameObject 의 그림 다리입니다. 스냅샷에 실을 그림을 여기서 받습니다.</summary>
    private PaintingNetworkBridge _paintingBridge;

    /// <summary>스냅샷마다 재사용하는 버퍼입니다. 매 프레임 새로 할당하지 않기 위함입니다.</summary>
    private readonly List<HostBodyStateRecord> _bodyScratch = new List<HostBodyStateRecord>(8);
    private bool _running;
    private bool _migrationPrepared;
    private ulong _preparedMigrationIdentifier;
    private HostWorldContext _preparedMigrationWorld;
    private bool _guestVisualInterpolationEnabled;
    private bool _guestVisualMeasurementEnabled;
    private bool _hostPerformanceModeApplied;
    private int _previousVSyncCount;
    private int _previousTargetFrameRate;
    private double _diagnosticsWindowStartedAt;
    private float _diagnosticsMaximumFrameDelta;
    private int _diagnosticsUpdateCalls;
    private ulong _diagnosticsLastFixedUpdateCalls;
    private ulong _diagnosticsLastSimulationSteps;
    /// <summary>입력 공급 규칙을 검사할 수 있었던 로컬 호스트 실행 tick 수를 나타내는 상태입니다.</summary>
    private int _localEligibleSteps;
    /// <summary>Resolve 전에 올바른 로컬 명령이 실제 입력 버퍼에 준비된 tick 수를 나타내는 상태입니다.</summary>
    private int _localPreparedTicks;
    /// <summary>로컬 최초 제출이 이미 확정된 tick이라 거절된 횟수를 나타내는 상태입니다.</summary>
    private int _localFirstSubmitStale;
    /// <summary>준비한 지속 입력과 실제 소비한 지속 입력이 달랐던 tick 수를 나타내는 상태입니다.</summary>
    private int _localHeldMismatchTicks;
    /// <summary>유효한 비중립 입력이 있었지만 Neutral fallback을 소비한 tick 수를 나타내는 상태입니다.</summary>
    private int _localAvoidableNeutral;
    /// <summary>pre-tick 전용 큐에서 실제 전달한 게스트 입력 batch 수를 나타내는 상태입니다.</summary>
    private int _preTickGuestInputBatches;
    /// <summary>pre-tick 전용 큐에서 실제 전달한 게스트 입력 command 수를 나타내는 상태입니다.</summary>
    private int _preTickGuestInputCommands;
    /// <summary>빈 큐 확인을 포함해 pre-tick 입력 Pump를 호출한 횟수를 나타내는 상태입니다.</summary>
    private int _preTickGuestInputPumpCalls;
    /// <summary>한 개 이상의 batch를 실제 전달한 pre-tick 입력 Pump 호출 횟수를 나타내는 상태입니다.</summary>
    private int _preTickGuestInputNonEmptyPumpCalls;
    /// <summary>빈 큐 확인을 포함한 모든 pre-tick 입력 Pump 호출 경과시간 합계를 나타내는 상태입니다.</summary>
    private double _preTickGuestInputTotalPumpElapsedMilliseconds;
    /// <summary>batch를 실제 전달한 pre-tick 입력 Pump 호출 경과시간 합계를 나타내는 상태입니다.</summary>
    private double _preTickGuestInputNonEmptyPumpElapsedMilliseconds;
    /// <summary>틱별 처리 상한 때문에 전용 큐를 남긴 횟수를 나타내는 상태입니다.</summary>
    private int _preTickGuestInputBudgetExhausted;
    /// <summary>상한 도달 때 남은 전용 입력 batch 수의 최댓값을 나타내는 상태입니다.</summary>
    private int _preTickGuestInputMaximumRemaining;
    /// <summary>pre-tick에서 처리한 입력 batch의 최대 큐 대기시간을 나타내는 상태입니다.</summary>
    private double _preTickGuestInputMaximumQueueWaitMilliseconds;
    /// <summary>pre-tick 입력 Pump 한 번의 최대 메인 스레드 처리시간을 나타내는 상태입니다.</summary>
    private double _preTickGuestInputMaximumPumpElapsedMilliseconds;
    /// <summary>상한 때문에 남은 가장 오래된 batch의 최대 대기시간을 나타내는 상태입니다.</summary>
    private double _preTickGuestInputOldestRemainingWaitMilliseconds;
    /// <summary>전용 입력 Pump 구독자 안에서 command 수를 집계 중인지를 나타내는 상태입니다.</summary>
    private bool _isPumpingGuestInputsBeforeTick;
    /// <summary>현재 tick에서 실제 입력 버퍼에 준비됐다고 확인한 로컬 명령이 있는지를 나타내는 상태입니다.</summary>
    private bool _hasExpectedLocalInput;
    /// <summary>현재 tick에서 실제 소비 내용과 비교할 로컬 명령을 나타내는 상태입니다.</summary>
    private HostInputCommand _expectedLocalInput;
    /// <summary>현재 로컬 명령에 연결된 점프 진단 이벤트 번호를 나타내는 상태입니다.</summary>
    private uint _expectedJumpEventIdentifier;
    /// <summary>현재 로컬 명령에 연결된 발사 진단 이벤트 번호를 나타내는 상태입니다.</summary>
    private uint _expectedFireEventIdentifier;

    public bool IsLocalAuthorityHost =>
        _session != null &&
        _session.IsSimulating &&
        _userSession != null &&
        _userSession.PlayerId == _session.HostPlayerIdentifier;

    private bool IsLocalSelectedAuthorityHost =>
        _session != null &&
        _session.HasWorld &&
        _userSession != null &&
        _userSession.PlayerId == _session.HostPlayerIdentifier;

    /// <summary>권위 actor가 한 tick의 입력을 물리에 반영한 직후 발생합니다.</summary>
    public event Action<HostAuthoritativeCharacter, HostResolvedInput> AuthorityInputResolved;

    public void Configure(
        IHostAuthoritySession session,
        IUdpNetworkClient udp,
        IWorldSnapshotService snapshots,
        IPlayerInputStream localInput,
        UserSessionManager userSession,
        IRoomService room,
        IEntityIdRegistry entityIds,
        PrefabFactory prefabs,
        ePrefabId characterPrefab,
        PlayerMovementConfig movementConfig,
        PlayerAnimationConfig animationConfig,
        GameObject localPlayer,
        CharacterMotor localMotor,
        HostAuthorityCharacterSpawner remotePresentation,
        Func<int, Vector3> spawnPoint = null,
        RoomCharacterResolver characters = null,
        Func<uint, bool> isActorCarrying = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _migrationSession = session as IHostMigrationSession;
        _udp = udp ?? throw new ArgumentNullException(nameof(udp));
        _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
        _localInput = localInput ?? throw new ArgumentNullException(nameof(localInput));
        _userSession = userSession ?? throw new ArgumentNullException(nameof(userSession));
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _entityIds = entityIds ?? throw new ArgumentNullException(nameof(entityIds));
        _prefabs = prefabs ?? throw new ArgumentNullException(nameof(prefabs));
        _characterPrefab = characterPrefab;
        _movementConfig = movementConfig
            ? movementConfig
            : throw new ArgumentNullException(nameof(movementConfig));
        _animationConfig = animationConfig
            ? animationConfig
            : throw new ArgumentNullException(nameof(animationConfig));
        _localPlayer = localPlayer
            ? localPlayer
            : throw new ArgumentNullException(nameof(localPlayer));
        _localMotor = localMotor
            ? localMotor
            : throw new ArgumentNullException(nameof(localMotor));
        _remotePresentation = remotePresentation;
        // 대기실은 개울이 원점을 가로지르므로 권위 actor도 맵이 정한 자리에 세웁니다.
        _spawnPoint = spawnPoint ?? NetworkCharacterSpawner.DefaultSpawnPoint;
        _characters = characters;
        _isActorCarrying = isActorCarrying;
        string[] commandLineArguments = Environment.GetCommandLineArgs();
        _guestVisualInterpolationEnabled =
            HostAuthorityGuestVisualInterpolator.IsEnabledFromArguments(commandLineArguments);
        _guestVisualMeasurementEnabled =
            HostAuthorityGuestVisualInterpolator.IsMeasurementEnabledFromArguments(
                commandLineArguments);

        // 2001는 릴레이가 actorEntityId를 세션 값으로 덮어쓴 메시지입니다. 2000을
        // 호스트가 직접 구독하면 클라이언트가 다른 actor를 가장할 수 있습니다.
        _inputSubscription = _udp.Messages.Subscribe<PlayerInputBatchNotification>(OnInputBatch);
        _clockProbeSubscription =
            _udp.Messages.Subscribe<HostClockProbeNotification>(OnClockProbe);
        _stunLogSubscription =
            _udp.Messages.Subscribe<WorldSnapshotNotification>(OnSnapshotForStunLog);
        _localInput.EdgeTraced += OnLocalEdgeTraced;
        _session.Started += OnSimulationStarted;
        _session.Ended += OnSimulationEnded;
        _session.WorldChanged += OnWorldChanged;
        if (_migrationSession != null)
            _migrationSession.MigrationSeedReceived += OnMigrationSeedReceived;
        _entityIds.Changed += OnKnownCharacterEntitiesChanged;
        _room.Changed += OnRoomChangedForSkins;

        if (_session.HasWorld) SyncKnownCharacterEntities();
        if (_session.IsSimulating) OnSimulationStarted();
    }

    public bool TryGetActorTransform(uint entityIdentifier, out Transform actorTransform)
    {
        if (_actors.TryGetValue(entityIdentifier, out HostAuthoritativeCharacter actor) && actor != null)
        {
            actorTransform = actor.transform;
            return true;
        }

        actorTransform = null;
        return false;
    }

    public bool TryGetActor(uint entityIdentifier, out HostAuthoritativeCharacter actor) =>
        _actors.TryGetValue(entityIdentifier, out actor) && actor != null;

    /// <summary>
    /// 서버가 확정한 그림 Holder 상태를 호스트 권위 모터에 반영합니다. 원격 actor에는
    /// PlayerInteractor가 없으므로 이 연결이 없으면 호스트가 그림 운반자를 알고도 기본
    /// 속도로 시뮬레이션합니다.
    /// </summary>
    public void SetActorCarrying(uint entityIdentifier, bool carrying)
    {
        if (!_actors.TryGetValue(entityIdentifier, out HostAuthoritativeCharacter actor) ||
            actor == null)
        {
            return;
        }

        CharacterMotor motor = actor.GetComponent<CharacterMotor>();
        if (motor != null) motor.SetCarrying(carrying);
    }

    /// <summary>지금 이 월드에 있는 권위 캐릭터 전부입니다. 폭발처럼 <b>한 명이 아니라
    /// 범위</b>를 보는 판정이 씁니다.</summary>
    public IReadOnlyCollection<HostAuthoritativeCharacter> Actors => _actors.Values;

    private void OnDestroy()
    {
        if (_session != null)
        {
            _session.Started -= OnSimulationStarted;
            _session.Ended -= OnSimulationEnded;
            _session.WorldChanged -= OnWorldChanged;
        }
        if (_migrationSession != null)
            _migrationSession.MigrationSeedReceived -= OnMigrationSeedReceived;
        if (_entityIds != null)
            _entityIds.Changed -= OnKnownCharacterEntitiesChanged;
        if (_room != null)
            _room.Changed -= OnRoomChangedForSkins;
        if (_localInput != null)
            _localInput.EdgeTraced -= OnLocalEdgeTraced;

        _inputSubscription?.Dispose();
        _inputSubscription = null;
        _clockProbeSubscription?.Dispose();
        _clockProbeSubscription = null;
        _stunLogSubscription?.Dispose();
        _stunLogSubscription = null;
        StopAuthorityWorld();
        UnregisterKnownCharacterEntities();
    }

    private void Update()
    {
        // 호스트든 게스트든 먼저 봅니다. 아래 줄은 호스트에서만 지나갑니다.
        HostWorldRunner.ReconcileUnownedPhysics();

        if (!_hostPerformanceModeApplied) return;

        // 설정 UI나 포커스 전환이 런타임 값을 다시 적용하더라도, 권위 호스트의
        // 60Hz 물리와 네트워크 Pump가 렌더링 대기에 묶이지 않게 유지합니다.
        MaintainHostPerformanceMode();
        _diagnosticsUpdateCalls++;
        _diagnosticsMaximumFrameDelta =
            Mathf.Max(_diagnosticsMaximumFrameDelta, Time.unscaledDeltaTime);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (InputPathTrace.Enabled && _running && _runner?.Simulation != null &&
            TestInputController.IsMeasurementTick(_runner.Simulation.NextTick))
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            InputPathTrace.Tick("hostFrame", _inputDiagnosticsWorld, _session.SelfEntityIdentifier,
                _runner.Simulation.NextTick,
                (Time.unscaledDeltaTime * 1000f).ToString("F3", System.Globalization.CultureInfo.InvariantCulture),
                now, Time.frameCount);
        }
#endif
        TryLogHostDiagnostics(Time.realtimeSinceStartupAsDouble);
    }

    private void TryLogHostDiagnostics(double now)
    {
        if (!_running || _runner == null || _runner.Simulation == null)
            return;

        double duration = now - _diagnosticsWindowStartedAt;
        if (duration < DiagnosticsIntervalSeconds) return;

        ulong fixedUpdateCalls = _runner.FixedUpdateCalls;
        ulong simulationSteps = _runner.SimulationSteps;
        ulong fixedCallsDelta = fixedUpdateCalls - _diagnosticsLastFixedUpdateCalls;
        ulong stepsDelta = simulationSteps - _diagnosticsLastSimulationSteps;
        HostWorldSimulation simulation = _runner.Simulation;
        HostWorldContext world = _session.World;

        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][host-simulation] time={now:F3} frame={Time.frameCount} " +
            $"utc={DateTime.UtcNow:O} scene={gameObject.scene.name} " +
            $"focused={(Application.isFocused ? 1 : 0)} " +
            $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"windowMs={duration * 1000d:F1} updates={_diagnosticsUpdateCalls} " +
            $"updateHz={_diagnosticsUpdateCalls / duration:F1} fixedCalls={fixedCallsDelta} " +
            $"fixedHz={fixedCallsDelta / duration:F1} steps={stepsDelta} " +
            $"stepHz={stepsDelta / duration:F1} maxFrameMs={_diagnosticsMaximumFrameDelta * 1000f:F1} " +
            $"nextHostTick={simulation.NextTick} " +
            $"lastCompletedTick={(simulation.HasCompletedTick ? simulation.LastCompletedTick : 0u)} " +
            $"actors={simulation.ActorCount}",
            this);

        foreach (uint entityIdentifier in _actors.Keys)
        {
            if (!simulation.TryGetInputBuffer(entityIdentifier, out HostInputBuffer buffer))
                continue;

            InputDiagnosticsSnapshot current = new InputDiagnosticsSnapshot(buffer.Diagnostics);
            bool hasPrevious = _lastInputDiagnosticsByEntity.TryGetValue(
                entityIdentifier, out InputDiagnosticsSnapshot previous);

            // actor 교체는 같은 EntityId에 누계가 0인 새 입력 버퍼를 연결할 수 있습니다.
            // 이전 세대의 누계를 빼면 음수 처리량이 되므로, 이 창은 합산하지 않고 새
            // 버퍼의 현재 누계를 다음 창의 기준선으로 다시 잡습니다.
            if (hasPrevious && current.HasRegressedFrom(previous))
            {
                LogPrinter.LogNoStacktrace(
                    LogTag.RubberBanding,
                    $"[rubber-banding][host-input-summary-reset] time={now:F3} frame={Time.frameCount} " +
                    $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
                    $"entity={entityIdentifier} reason=counter-regressed summaryValid=0 partial=1 " +
                    $"previousAccepted={previous.Accepted} currentAccepted={current.Accepted} " +
                    $"previousResolved={previous.ReceivedResolved} currentResolved={current.ReceivedResolved}",
                    this);

                _lastInputDiagnosticsByEntity[entityIdentifier] = current;
                _partialInputSummaryReasonByEntity.Remove(entityIdentifier);
                if (_guestInsertWindowByEntity.TryGetValue(
                        entityIdentifier, out GuestInsertWindow invalidWindow))
                {
                    invalidWindow.Reset();
                }
                if (_guestResolutionWindowByEntity.TryGetValue(
                        entityIdentifier, out GuestResolutionWindow invalidResolutionWindow))
                {
                    invalidResolutionWindow.ResetWindow();
                }
                continue;
            }

            int accepted = current.Accepted - previous.Accepted;
            int duplicates = current.Duplicates - previous.Duplicates;
            int conflicts = current.Conflicts - previous.Conflicts;
            int stale = current.Stale - previous.Stale;
            int staleAfterFallback = current.StaleAfterFallback - previous.StaleAfterFallback;
            int staleDuplicate = current.StaleDuplicate - previous.StaleDuplicate;
            int staleUnclassified = current.StaleUnclassified - previous.StaleUnclassified;
            int invalid = current.Invalid - previous.Invalid;
            int capacityRejected = current.CapacityRejected - previous.CapacityRejected;
            int receivedResolved = current.ReceivedResolved - previous.ReceivedResolved;
            int heldFallbacks = current.HeldFallbacks - previous.HeldFallbacks;
            int neutralFallbacks = current.NeutralFallbacks - previous.NeutralFallbacks;
            _guestInsertWindowByEntity.TryGetValue(
                entityIdentifier, out GuestInsertWindow insertWindow);
            _guestResolutionWindowByEntity.TryGetValue(
                entityIdentifier, out GuestResolutionWindow resolutionWindow);
            bool isPartial = _partialInputSummaryReasonByEntity.TryGetValue(
                entityIdentifier, out string partialReason);
            double averageQueueWaitMilliseconds =
                insertWindow != null && insertWindow.QueueWaitSamples > 0
                    ? insertWindow.QueueWaitMillisecondsTotal / insertWindow.QueueWaitSamples
                    : 0d;

            LogPrinter.LogNoStacktrace(
                LogTag.RubberBanding,
                $"[rubber-banding][host-input-summary] time={now:F3} frame={Time.frameCount} " +
                $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
                $"entity={entityIdentifier} windowMs={duration * 1000d:F1} " +
                $"summaryValid={(isPartial ? 0 : 1)} partial={(isPartial ? 1 : 0)} " +
                $"partialReason={(isPartial ? partialReason : "none")} " +
                $"accepted={accepted} duplicate={duplicates} stale={stale} " +
                $"staleAfterFallback={staleAfterFallback} staleDuplicate={staleDuplicate} " +
                $"staleUnclassified={staleUnclassified} conflict={conflicts} " +
                $"invalid={invalid} capacityRejected={capacityRejected} " +
                $"receivedResolved={receivedResolved} heldFallback={heldFallbacks} " +
                $"neutralFallback={neutralFallbacks} pending={buffer.Count} " +
                $"lastResolvedTick={(buffer.HasResolvedTick ? buffer.LastResolvedTick : 0u)} " +
                $"firstArrivals={insertWindow?.FirstArrivals ?? 0} " +
                $"firstAccepted={insertWindow?.Accepted ?? 0} " +
                $"firstStale={insertWindow?.RejectedStale ?? 0} " +
                $"firstOtherRejected={insertWindow?.OtherRejected ?? 0} " +
                $"firstEdgeCommands={insertWindow?.EdgeCommands ?? 0} " +
                $"insertSlackNonPositive={insertWindow?.NonPositiveSlack ?? 0} " +
                $"insertSlackOne={insertWindow?.OneTickSlack ?? 0} " +
                $"insertSlackMin={(insertWindow != null && insertWindow.HasSlack ? insertWindow.MinimumSlack : 0)} " +
                $"insertSlackMax={(insertWindow != null && insertWindow.HasSlack ? insertWindow.MaximumSlack : 0)} " +
                $"queuedBeforeResolveStale={insertWindow?.QueuedBeforeResolveStale ?? 0} " +
                $"hostQueueWaitAvgMs={averageQueueWaitMilliseconds:F3} " +
                $"hostQueueWaitMaxMs={insertWindow?.MaximumQueueWaitMilliseconds ?? 0d:F3} " +
                $"maxFallbackRun={resolutionWindow?.MaximumFallbackRun ?? 0} " +
                $"movingNeutralTicks={resolutionWindow?.MovingNeutralTicks ?? 0}",
                this);

            _lastInputDiagnosticsByEntity[entityIdentifier] = current;
            _partialInputSummaryReasonByEntity.Remove(entityIdentifier);
            insertWindow?.Reset();
            resolutionWindow?.ResetWindow();
            if (resolutionWindow != null)
            {
                LogGuestFallbackInputs(entityIdentifier, resolutionWindow, "window");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                LogGuestBenchmarkInputs(entityIdentifier, resolutionWindow);
#endif
            }
        }

        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][host-local-pre-tick] time={now:F3} frame={Time.frameCount} " +
            $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"entity={_session.SelfEntityIdentifier} " +
            $"windowMs={duration * 1000d:F1} eligibleSteps={_localEligibleSteps} " +
            $"preparedTicks={_localPreparedTicks} localFirstSubmitStale={_localFirstSubmitStale} " +
            $"heldMismatchTicks={_localHeldMismatchTicks} avoidableNeutral={_localAvoidableNeutral}",
            this);

        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][host-input-pre-tick-pump] time={now:F3} frame={Time.frameCount} " +
            $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"windowMs={duration * 1000d:F1} batches={_preTickGuestInputBatches} " +
            $"commands={_preTickGuestInputCommands} " +
            $"detailOutput={(DetailedInputDiagnosticsEnabled ? 1 : 0)} " +
            $"pumpCalls={_preTickGuestInputPumpCalls} " +
            $"nonEmptyPumpCalls={_preTickGuestInputNonEmptyPumpCalls} " +
            $"pumpTotalElapsedMs={_preTickGuestInputTotalPumpElapsedMilliseconds:F3} " +
            $"nonEmptyPumpTotalElapsedMs={_preTickGuestInputNonEmptyPumpElapsedMilliseconds:F3} " +
            $"budgetExhausted={_preTickGuestInputBudgetExhausted} " +
            $"maximumRemaining={_preTickGuestInputMaximumRemaining} " +
            $"maximumQueueWaitMs={_preTickGuestInputMaximumQueueWaitMilliseconds:F3} " +
            $"pumpMaxElapsedMs={_preTickGuestInputMaximumPumpElapsedMilliseconds:F3} " +
            $"oldestRemainingWaitMs={_preTickGuestInputOldestRemainingWaitMilliseconds:F3}",
            this);

        _diagnosticsLastFixedUpdateCalls = fixedUpdateCalls;
        _diagnosticsLastSimulationSteps = simulationSteps;
        _diagnosticsWindowStartedAt = now;
        _diagnosticsMaximumFrameDelta = 0f;
        _diagnosticsUpdateCalls = 0;
        ResetLocalPreTickDiagnostics();
    }

    private void ResetHostDiagnostics(double now)
    {
        _inputDiagnosticsWorld = _session.World;
        _diagnosticsWindowStartedAt = now;
        _diagnosticsMaximumFrameDelta = 0f;
        _diagnosticsUpdateCalls = 0;
        _diagnosticsLastFixedUpdateCalls = _runner != null ? _runner.FixedUpdateCalls : 0ul;
        _diagnosticsLastSimulationSteps = _runner != null ? _runner.SimulationSteps : 0ul;
        _lastInputDiagnosticsByEntity.Clear();
        _guestInsertWindowByEntity.Clear();
        _partialInputSummaryReasonByEntity.Clear();
        _guestResolutionWindowByEntity.Clear();
        ResetLocalPreTickDiagnostics();
    }

    private void ResetLocalPreTickDiagnostics()
    {
        _localEligibleSteps = 0;
        _localPreparedTicks = 0;
        _localFirstSubmitStale = 0;
        _localHeldMismatchTicks = 0;
        _localAvoidableNeutral = 0;
        _preTickGuestInputBatches = 0;
        _preTickGuestInputCommands = 0;
        _preTickGuestInputPumpCalls = 0;
        _preTickGuestInputNonEmptyPumpCalls = 0;
        _preTickGuestInputTotalPumpElapsedMilliseconds = 0d;
        _preTickGuestInputNonEmptyPumpElapsedMilliseconds = 0d;
        _preTickGuestInputBudgetExhausted = 0;
        _preTickGuestInputMaximumRemaining = 0;
        _preTickGuestInputMaximumQueueWaitMilliseconds = 0d;
        _preTickGuestInputMaximumPumpElapsedMilliseconds = 0d;
        _preTickGuestInputOldestRemainingWaitMilliseconds = 0d;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (_hostPerformanceModeApplied) MaintainHostPerformanceMode();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (_hostPerformanceModeApplied) MaintainHostPerformanceMode();
    }

    private void OnSimulationStarted()
    {
        if (!IsLocalAuthorityHost || _running) return;

        SyncKnownCharacterEntities();

        _nextSnapshotIdentifier = 1;
        _snapshotStride = Mathf.Max(
            1,
            Mathf.RoundToInt((float)_session.SimulationHz / Mathf.Max((ushort)1, _session.SnapshotHz)));

        bool preparedForThisMigration =
            _migrationPrepared && _preparedMigrationIdentifier != 0 &&
            _preparedMigrationWorld == _session.World;
        if (!preparedForThisMigration && !PrepareAuthorityWorld(_session.StartHostTick))
            return;

        ApplyHostPerformanceMode();

        _runner.Simulation.TickPreparing += OnLocalTickPreparing;
        _runner.SnapshotCaptured += OnSnapshotCaptured;
        ResetHostDiagnostics(Time.realtimeSinceStartupAsDouble);

        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][host-authority-guest-visual-interpolation] " +
            $"enabled={(_guestVisualInterpolationEnabled ? 1 : 0)} " +
            $"measurement={(_guestVisualMeasurementEnabled ? 1 : 0)} " +
            $"mode=position-only renderBoundary=srp-camera delayTicks=1",
            this);

        // PlayerInputStream이 추정 시계가 아니라 이 Runner의 실제 다음 tick을 사용하게
        // 합니다. 명령 생성은 TickPreparing에서 일어나므로 같은 tick의 Resolve보다 항상 앞섭니다.
        _localTickBinding?.Dispose();
        Func<uint> nextHostTick = () => _runner != null && _runner.Simulation != null
            ? _runner.Simulation.NextTick
            : _session.NextInputTick;
        _localTickBinding = _localInput.BindAuthorityTickSource(nextHostTick);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _localPlayer?.GetComponent<HostAuthorityLocalCharacter>()?.BindTestHostTickSource(nextHostTick);
#endif

        // 모든 actor와 입력 tick 소스가 준비된 뒤에만 실행 상태를 공개합니다.
        _runner.enabled = true;
        _running = true;

        // 호스트에서는 이 권위 actor들이 화면상의 캐릭터이기도 합니다. 2003 기반 원격
        // 표현을 동시에 만들면 같은 플레이어가 두 개 생기므로 비활성화합니다.
        if (_remotePresentation != null) _remotePresentation.enabled = false;

        _migrationPrepared = false;
        _preparedMigrationIdentifier = 0;
        _preparedMigrationWorld = default;
    }

    /// <summary>
    /// actor와 물리 root만 준비합니다. Runner는 비활성 상태라 tick과 snapshot이 아직
    /// 발생하지 않습니다. 호스트 migration의 복원 barrier가 이 경계를 사용합니다.
    /// </summary>
    private bool PrepareAuthorityWorld(uint startHostTick)
    {
        // Bridge 수명 동안 Runner 하나를 보존해 같은 프레임의 context 교체에도 재사용합니다.
        if (_runner == null) _runner = GetComponent<HostWorldRunner>();
        if (_runner == null) _runner = gameObject.AddComponent<HostWorldRunner>();
        if (_runner == null)
        {
            LogPrinter.LogError("[HostAuthority] HostWorldRunner를 준비하지 못했습니다.");
            return false;
        }

        _runner.enabled = false;
        _runner.Configure(_session.SimulationHz, startHostTick);
        RegisterLocalActor();
        RegisterRemoteActors();
        return true;
    }

    private async void OnMigrationSeedReceived(HostMigrationSeedNotification notification)
    {
        if (_migrationSession == null || !IsLocalSelectedAuthorityHost ||
            !_session.Accepts(notification.World) || notification.MigrationIdentifier == 0)
        {
            return;
        }

        if (_running || _actors.Count > 0)
            StopAuthorityWorld();
        SyncKnownCharacterEntities();
        if (!PrepareAuthorityWorld(1)) return;

        HostMigrationRestoreDisposition disposition;
        if (notification.HasSeed)
        {
            var seeds = new Dictionary<uint, HostMigrationCharacterSeed>(
                notification.Characters.Count);
            for (int index = 0; index < notification.Characters.Count; index++)
            {
                HostMigrationCharacterSeed seed = notification.Characters[index];
                seeds[seed.EntityIdentifier] = seed;
            }

            foreach (KeyValuePair<uint, HostAuthoritativeCharacter> pair in _actors)
            {
                if (!seeds.TryGetValue(pair.Key, out HostMigrationCharacterSeed seed))
                {
                    LogPrinter.LogError(
                        $"[HostAuthority] migration seed에 Entity {pair.Key}가 없어 시작 승인을 요청하지 않습니다.");
                    StopAuthorityWorld();
                    return;
                }
                pair.Value.TeleportTo(
                    new Vector3(seed.PositionX, seed.PositionY, seed.PositionZ),
                    seed.VisualYaw);
            }
            if (seeds.Count != _actors.Count)
            {
                LogPrinter.LogError("[HostAuthority] migration seed와 현재 Room actor 명단이 다릅니다.");
                StopAuthorityWorld();
                return;
            }
            disposition = HostMigrationRestoreDisposition.SeedApplied;
        }
        else
        {
            RoomSnapshot room = _room.Current;
            if (room == null || room.Players.Count != _actors.Count)
            {
                LogPrinter.LogError("[HostAuthority] spawn fallback에 필요한 Room actor 명단이 없습니다.");
                StopAuthorityWorld();
                return;
            }
            for (int index = 0; index < room.Players.Count; index++)
            {
                uint entityIdentifier = room.Players[index].EntityIdentifier;
                if (!_actors.TryGetValue(entityIdentifier, out HostAuthoritativeCharacter actor))
                {
                    LogPrinter.LogError(
                        $"[HostAuthority] spawn fallback actor {entityIdentifier}를 찾지 못했습니다.");
                    StopAuthorityWorld();
                    return;
                }
                actor.TeleportTo(_spawnPoint(index), 0f);
            }
            disposition = HostMigrationRestoreDisposition.SpawnFallback;
        }

        ResetMigrationPresentationState();

        _migrationPrepared = true;
        _preparedMigrationIdentifier = notification.MigrationIdentifier;
        _preparedMigrationWorld = notification.World;
        if (_remotePresentation != null) _remotePresentation.enabled = false;

        try
        {
            await _migrationSession.MarkMigrationReadyAsync(
                notification.MigrationIdentifier, disposition);
        }
        catch (Exception exception)
        {
            LogPrinter.LogError(
                $"[HostAuthority] migration 복원 완료 전송 실패: {exception.Message}");
        }
    }

    private void ResetMigrationPresentationState()
    {
        if (_actors.TryGetValue(
                _session.SelfEntityIdentifier,
                out HostAuthoritativeCharacter localAuthorityActor) &&
            localAuthorityActor != null)
        {
            CharacterMotorState restored = localAuthorityActor.CaptureMotorState();
            HostAuthorityLocalCharacter localPresentation =
                _localPlayer.GetComponent<HostAuthorityLocalCharacter>();
            localPresentation?.ResetForAuthorityRestore(
                restored.Position, restored.VisualYaw);
        }

        foreach (HostAuthoritativeCharacter actor in _actors.Values)
        {
            if (actor == null || actor == _localActor) continue;
            HostAuthorityGuestVisualInterpolator interpolation =
                actor.GetComponent<HostAuthorityGuestVisualInterpolator>();
            interpolation?.CaptureAuthoritativeTick();
        }
    }

    private void RegisterLocalActor()
    {
        _localActor = _localPlayer.GetComponent<HostAuthoritativeCharacter>();
        if (_localActor == null)
            _localActor = _localPlayer.AddComponent<HostAuthoritativeCharacter>();

        // 로컬 Animator는 HostAuthorityLocalCharacter가 렌더 프레임 입력으로 즉시
        // 갱신합니다. 권위 tick에서도 같은 Animator를 쓰면 이전 tick 명령이 최신 로컬
        // 입력을 덮어 Speed가 흔들리므로, 로컬 actor에는 Animator writer를 주지 않습니다.
        _localActor.Configure(_session.SelfEntityIdentifier, _localMotor);
        _localMotor.SetCarrying(_isActorCarrying?.Invoke(_session.SelfEntityIdentifier) == true);
        _localActor.InputResolved += OnActorInputResolved;
        _runner.RegisterActor(_localActor);
        _actors.Add(_session.SelfEntityIdentifier, _localActor);
    }

    private void RegisterRemoteActors()
    {
        RoomSnapshot room = _room.Current;
        if (room == null) return;

        for (int index = 0; index < room.Players.Count; index++)
        {
            RoomPlayer player = room.Players[index];
            uint entityIdentifier = player.EntityIdentifier;
            if (entityIdentifier == 0 || entityIdentifier == _session.SelfEntityIdentifier ||
                _actors.ContainsKey(entityIdentifier))
            {
                continue;
            }

            ePrefabId characterPrefab = _characters != null
                ? _characters.ForEntity(entityIdentifier)
                : _characterPrefab;
            GameObject instance = _prefabs.Create(characterPrefab);
            instance.name = $"HostAuthorityActor_{entityIdentifier}";

            // 스킨 교체로 다시 세우는 경우에는 서 있던 자리를 물려받습니다. 진짜 입장이면
            // 남겨 둔 값이 없으므로 스폰 지점에 섭니다. 시선은 VisualRoot 에 있어
            // 모터를 조립한 뒤에 따로 되돌립니다(아래).
            bool inherited = _placementBeforeSkinSwap.TryGetValue(
                entityIdentifier, out StandingPlacement kept);
            instance.transform.SetPositionAndRotation(
                inherited ? kept.Position : _spawnPoint(index),
                inherited ? kept.Rotation : Quaternion.identity);
            DisableLocalOnlyComponents(instance);

            CharacterController controller = instance.GetComponent<CharacterController>();
            CharacterRig rig = instance.GetComponent<CharacterRig>();
            CharacterMotor motor = instance.GetComponent<CharacterMotor>();
            PlayerAnimatorDriver animator = instance.GetComponent<PlayerAnimatorDriver>();
            if (controller == null || rig == null || motor == null || animator == null)
            {
                LogPrinter.LogError($"[HostAuthority] {_characterPrefab}에 권위 캐릭터 필수 컴포넌트가 없습니다.");
                Destroy(instance);
                continue;
            }

            controller.enabled = true;
            rig.ValidateConfiguration();
            rig.Animator.applyRootMotion = false;
            animator.Configure(rig.Animator, _animationConfig);

            PlayerUpperBodyAnimator upperBody = instance.GetComponent<PlayerUpperBodyAnimator>();
            if (upperBody == null) upperBody = instance.AddComponent<PlayerUpperBodyAnimator>();
            upperBody.Configure(
                rig.Animator,
                observeLocalEquipment: false,
                observeLocalCarrying: false);

            CharacterModeSelector attackable = instance.GetComponent<CharacterModeSelector>();
            if (attackable == null) attackable = instance.AddComponent<CharacterModeSelector>();
            attackable.Configure(rig, animator, upperBody,
                _animationConfig.CharacterModeCatalog, observeLocalEquipment: false);

            if (_characters != null &&
                _characters.TryGetPlayer(entityIdentifier, out RoomPlayer identifiedPlayer))
            {
                PlayerNameplate.Attach(instance, rig, identifiedPlayer);
            }

            motor.ConfigureAuthoritative(controller, rig.VisualRoot, _movementConfig);
            motor.SetCarrying(_isActorCarrying?.Invoke(entityIdentifier) == true);

            // 모터가 VisualRoot 를 잡은 뒤에 되돌립니다. 앞에서 돌려도 결과는 같지만,
            // 시선의 주인이 모터라는 것을 호출 순서로 드러냅니다.
            if (inherited)
                rig.VisualRoot.rotation = Quaternion.Euler(0f, kept.VisualYaw, 0f);
            EnsureAuthorityStunnable(instance);

            HostAuthoritativeCharacter actor = instance.GetComponent<HostAuthoritativeCharacter>();
            if (actor == null) actor = instance.AddComponent<HostAuthoritativeCharacter>();
            actor.Configure(entityIdentifier, motor, animator);

            if (_guestVisualMeasurementEnabled)
            {
                HostAuthorityGuestVisualInterpolator visualInterpolation =
                    instance.GetComponent<HostAuthorityGuestVisualInterpolator>();
                if (visualInterpolation == null)
                {
                    visualInterpolation =
                        instance.AddComponent<HostAuthorityGuestVisualInterpolator>();
                }

                visualInterpolation.Configure(
                    actor,
                    rig.VisualRoot,
                    _runner.Simulation.FixedDeltaTime,
                    _guestVisualInterpolationEnabled);
            }

            actor.InputResolved += OnActorInputResolved;
            _runner.RegisterActor(actor);
            _actors.Add(entityIdentifier, actor);
            _actorPrefabByEntity[entityIdentifier] = characterPrefab;
            _remoteActors.Add(instance);
        }
    }

    private static void DisableLocalOnlyComponents(GameObject instance)
    {
        Disable<OfflinePlayerController>(instance);
        Disable<PlayerInputReader>(instance);
        Disable<PlayerInteractor>(instance);
        Disable<LocalFirstPersonVisibility>(instance);
        Disable<LocalCharacterStateReporter>(instance);
        Disable<HostAuthorityLocalCharacter>(instance);
    }

    private static void Disable<T>(GameObject instance) where T : Behaviour
    {
        T component = instance.GetComponent<T>();
        if (component != null) component.enabled = false;
    }

    /// <summary>
    /// Host가 시뮬레이션하는 원격 플레이어에도 로컬 플레이어와 같은 기절 상태를 둡니다.
    /// 이 컴포넌트가 없으면 명중과 넉백은 처리되지만 ApplyStun이 null 조건부 호출에서
    /// 사라져 스냅샷의 Stunned/stunUntilTick이 영원히 생성되지 않습니다.
    /// </summary>
    private static void EnsureAuthorityStunnable(GameObject instance)
    {
        StunnableActor stunnable = instance.GetComponent<StunnableActor>();
        if (stunnable == null) stunnable = instance.AddComponent<StunnableActor>();

        Rigidbody body = instance.GetComponent<Rigidbody>();
        if (body == null) return;

        // 플레이어 이동은 CharacterController/CharacterMotor가 단독으로 담당합니다.
        body.isKinematic = true;
        body.useGravity = false;
        body.detectCollisions = true;
        body.mass = 3f;
    }

    private void OnInputBatch(PlayerInputBatchNotification batch)
    {
        using ProfilerMarker.AutoScope handlerScope = GuestInputHandlerProfilerMarker.Auto();
        if (!_running || !IsLocalAuthorityHost || !_session.Accepts(batch.World)) return;
        if (!_actors.ContainsKey(batch.ActorEntityIdentifier)) return;
        if (_isPumpingGuestInputsBeforeTick)
            _preTickGuestInputCommands += batch.Commands.Count;

        GuestInsertWindow guestWindow = null;
        if (batch.ActorEntityIdentifier != _session.SelfEntityIdentifier &&
            !_guestInsertWindowByEntity.TryGetValue(batch.ActorEntityIdentifier, out guestWindow))
        {
            guestWindow = new GuestInsertWindow();
            _guestInsertWindowByEntity.Add(batch.ActorEntityIdentifier, guestWindow);
        }
        _guestResolutionWindowByEntity.TryGetValue(
            batch.ActorEntityIdentifier, out GuestResolutionWindow resolutionWindow);

        for (int index = 0; index < batch.Commands.Count; index++)
        {
            PlayerInputCommand guestCommand = batch.Commands[index];
            bool isFirstArrival = guestWindow != null &&
                guestWindow.ObservedInputTicks.Add(guestCommand.InputTick);

            bool hadResolvedBoundary = false;
            uint lastResolvedAtInsert = 0;
            long lastResolvedTimestamp = 0;
            if (_runner.Simulation.TryGetInputBuffer(
                    batch.ActorEntityIdentifier, out HostInputBuffer inputBuffer))
            {
                hadResolvedBoundary = inputBuffer.HasResolvedTick;
                if (hadResolvedBoundary)
                {
                    lastResolvedAtInsert = inputBuffer.LastResolvedTick;
                    lastResolvedTimestamp = inputBuffer.LastResolvedTimestamp;
                }
            }

            // 삽입 직전 확정 경계를 읽은 뒤 같은 호출 스택에서 Submit합니다. 따라서
            // insertSlackTicks는 네트워크 왕복 시간이 아니라, 호스트 버퍼에 실제로
            // 처음 도착했을 때 해당 명령에 남아 있던 tick 기한을 나타내는 상태입니다.
            int insertSlackTicks = hadResolvedBoundary
                ? unchecked((int)(guestCommand.InputTick - lastResolvedAtInsert))
                : 0;
            long bufferInsertTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            HostInputInsertResult insertResult;
            using (GuestInputSubmitProfilerMarker.Auto())
            {
                insertResult = _runner.SubmitInput(
                    batch.ActorEntityIdentifier,
                    ToHostInput(guestCommand));
            }

            if (InputPathTrace.Enabled)
                InputPathTrace.Tick("insert", batch.World, batch.ActorEntityIdentifier,
                    guestCommand.InputTick, insertResult.ToString(), bufferInsertTimestamp, Time.frameCount,
                    $"firstArrival={(isFirstArrival ? 1 : 0)};hadResolvedBoundary={(hadResolvedBoundary ? 1 : 0)};lastResolvedAtInsert={lastResolvedAtInsert};insertSlackTicks={insertSlackTicks}");

            if (!isFirstArrival) continue;
            resolutionWindow?.FallbackInputs.ObserveArrival(
                guestCommand.InputTick, batch.ReceiveQueueEnteredTimestamp);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            resolutionWindow?.BenchmarkFallbackInputs?.ObserveArrival(
                guestCommand.InputTick, batch.ReceiveQueueEnteredTimestamp);
#endif

            bool queuedBeforeResolve =
                batch.ReceiveQueueEnteredTimestamp > 0 &&
                lastResolvedTimestamp >= batch.ReceiveQueueEnteredTimestamp &&
                hadResolvedBoundary &&
                !HostTick.IsNewer(guestCommand.InputTick, lastResolvedAtInsert);
            double queueWaitMilliseconds = TimestampDeltaMilliseconds(
                batch.ReceiveQueueEnteredTimestamp,
                bufferInsertTimestamp);
            using (GuestInputDiagnosticsProfilerMarker.Auto())
            {
                RecordGuestFirstInsert(
                    guestWindow,
                    batch.ActorEntityIdentifier,
                    guestCommand,
                    insertResult,
                    hadResolvedBoundary,
                    lastResolvedAtInsert,
                    insertSlackTicks,
                    batch.ReceiveQueueEnteredTimestamp,
                    lastResolvedTimestamp,
                    bufferInsertTimestamp,
                    queueWaitMilliseconds,
                    queuedBeforeResolve);
            }
        }
    }

    private void RecordGuestFirstInsert(
        GuestInsertWindow window,
        uint entityIdentifier,
        in PlayerInputCommand command,
        HostInputInsertResult insertResult,
        bool hadResolvedBoundary,
        uint lastResolvedAtInsert,
        int insertSlackTicks,
        long receiveQueueEnteredTimestamp,
        long lastResolvedTimestamp,
        long bufferInsertTimestamp,
        double queueWaitMilliseconds,
        bool queuedBeforeResolve)
    {
        window.FirstArrivals++;
        if (insertResult == HostInputInsertResult.Accepted)
            window.Accepted++;
        else if (insertResult == HostInputInsertResult.RejectedStale)
            window.RejectedStale++;
        else
            window.OtherRejected++;

        bool hasEdge = command.PressedButtons != PressedInputButtons.None;
        if (hasEdge) window.EdgeCommands++;
        if (receiveQueueEnteredTimestamp > 0)
        {
            window.QueueWaitSamples++;
            window.QueueWaitMillisecondsTotal += queueWaitMilliseconds;
            window.MaximumQueueWaitMilliseconds = Math.Max(
                window.MaximumQueueWaitMilliseconds,
                queueWaitMilliseconds);
        }
        if (insertResult == HostInputInsertResult.RejectedStale && queuedBeforeResolve)
            window.QueuedBeforeResolveStale++;

        if (hadResolvedBoundary)
        {
            if (!window.HasSlack)
            {
                window.MinimumSlack = insertSlackTicks;
                window.MaximumSlack = insertSlackTicks;
                window.HasSlack = true;
            }
            else
            {
                window.MinimumSlack = Math.Min(window.MinimumSlack, insertSlackTicks);
                window.MaximumSlack = Math.Max(window.MaximumSlack, insertSlackTicks);
            }

            if (insertSlackTicks <= 0) window.NonPositiveSlack++;
            if (insertSlackTicks == 1) window.OneTickSlack++;
        }

        // 상세 출력 OFF에서도 Jump/Fire 연결과 예상하지 못한 검증 거절은 남깁니다.
        // 일반 Accepted·Duplicate·stale은 위 집계를 유지하고 문자열 생성부터 건너뜁니다.
        bool unexpectedRejection =
            insertResult == HostInputInsertResult.RejectedConflict ||
            insertResult == HostInputInsertResult.RejectedInvalid ||
            insertResult == HostInputInsertResult.RejectedCapacity;
        bool shouldWriteDetail =
            hasEdge ||
            unexpectedRejection ||
            (DetailedInputDiagnosticsEnabled &&
             insertResult != HostInputInsertResult.Accepted);
        if (!shouldWriteDetail) return;

        HostWorldContext world = _session.World;
        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][guest-input-insert] time={Time.realtimeSinceStartupAsDouble:F3} " +
            $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"entity={entityIdentifier} inputTick={command.InputTick} " +
            $"pressed={command.PressedButtons} insert={insertResult} " +
            $"hasResolvedBoundary={(hadResolvedBoundary ? 1 : 0)} " +
            $"lastResolvedAtInsert={lastResolvedAtInsert} insertSlackTicks={insertSlackTicks} " +
            $"receiveQueueTimestamp={receiveQueueEnteredTimestamp} " +
            $"lastResolvedTimestamp={lastResolvedTimestamp} " +
            $"bufferInsertTimestamp={bufferInsertTimestamp} " +
            $"hostQueueWaitMs={queueWaitMilliseconds:F3} " +
            $"queuedBeforeResolve={(queuedBeforeResolve ? 1 : 0)}",
            this);
    }

    private static double TimestampDeltaMilliseconds(long started, long ended)
    {
        if (started <= 0 || ended < started) return 0d;
        return (ended - started) * 1000d / System.Diagnostics.Stopwatch.Frequency;
    }

    /// <summary>
    /// relay가 검증해 전달한 2506에 현재 Unity 물리 시계로 답합니다. 마지막으로 완료한
    /// tick의 종료 시각까지 함께 보내야 게스트가 호스트 프레임 지연을 로컬 경과 시간으로
    /// 오인하지 않습니다.
    /// </summary>
    private void OnClockProbe(HostClockProbeNotification probe)
    {
        if (!_running || !IsLocalAuthorityHost || !_session.Accepts(probe.World)) return;
        if (_runner == null || _runner.Simulation == null ||
            !_runner.Simulation.HasCompletedTick ||
            _runner.LastCompletedTickEndMicroseconds == 0)
        {
            return;
        }

        ulong hostReceiveMicroseconds = HostWorldRunner.MonotonicMicroseconds();
        uint hostTick = _runner.Simulation.LastCompletedTick;
        ulong hostTickEndMicroseconds = _runner.LastCompletedTickEndMicroseconds;
        ulong hostSendMicroseconds = HostWorldRunner.MonotonicMicroseconds();

        HostClockReplyRequest reply = new HostClockReplyRequest(
            probe.World,
            probe.ProbeIdentifier,
            probe.ActorEntityIdentifier,
            probe.ClientSendMicroseconds,
            hostReceiveMicroseconds,
            hostSendMicroseconds,
            hostTick,
            hostTickEndMicroseconds);
        _ = ObserveClockReplySendAsync(reply);
    }

    private async Task ObserveClockReplySendAsync(HostClockReplyRequest reply)
    {
        try
        {
            await _udp.SendAsync(reply);
        }
        catch (Exception exception)
        {
            LogPrinter.LogWarning($"[HostAuthority] 2507 시계 응답 전송 실패: {exception.Message}");
        }
    }

    /// <summary>
    /// 이번 HostTick을 Resolve하기 직전에 로컬 입력 명령을 준비하는 시점을 나타내는 상태입니다.
    /// Update에서 마지막으로 읽은 held 입력은 매 tick 복사하고 Jump/Fire edge는 한 번만 연결합니다.
    /// </summary>
    private void OnLocalTickPreparing(uint hostTick)
    {
        _hasExpectedLocalInput = false;
        _expectedJumpEventIdentifier = 0;
        _expectedFireEventIdentifier = 0;

        if (!_running || !IsLocalAuthorityHost || _runner == null) return;

        // 백그라운드 수신 경계에서 이미 2001 전용 큐에 들어온 batch만 먼저 전달하는
        // 과정입니다. 이 호출이 끝난 뒤 로컬 입력을 준비하고, 그 다음 ResolveTick이 실행됩니다.
        PumpGuestInputsBeforeTick();

        uint selfEntityIdentifier = _session.SelfEntityIdentifier;
        if (selfEntityIdentifier == 0 || !_actors.ContainsKey(selfEntityIdentifier)) return;

        AuthorityInputPreparationResult preparation =
            _localInput.PrepareAuthorityTick(hostTick);
        if (preparation.IsEligible)
            _localEligibleSteps++;

        if (!preparation.HasCommand)
        {
            LogLocalPreTickFailure(
                hostTick,
                preparation.Status,
                null,
                default,
                "command-not-prepared");
            return;
        }

        HostInputCommand command = ToHostInput(preparation.Command);
        HostInputInsertResult insertResult = _runner.SubmitInput(
            selfEntityIdentifier,
            command);

        // Accepted 또는 내용이 같은 Duplicate는 해당 tick에 올바른 명령이 준비됐음을 나타내는 상태입니다.
        bool prepared = insertResult == HostInputInsertResult.Accepted ||
                        insertResult == HostInputInsertResult.Duplicate;
        if (prepared)
        {
            _localPreparedTicks++;
            _hasExpectedLocalInput = true;
            _expectedLocalInput = command;
            _expectedJumpEventIdentifier = preparation.JumpEventIdentifier;
            _expectedFireEventIdentifier = preparation.FireEventIdentifier;
            return;
        }

        // 중계본의 stale이 아니라, 이번 호출에서 처음 만든 로컬 명령 자체가 늦었음을 나타내는 수치입니다.
        if (preparation.WasRecordedNow && insertResult == HostInputInsertResult.RejectedStale)
            _localFirstSubmitStale++;

        LogLocalPreTickFailure(
            hostTick,
            preparation.Status,
            insertResult,
            command,
            "buffer-insert-rejected");
    }

    private void PumpGuestInputsBeforeTick()
    {
        PlayerInputBatchPumpResult result;
        _isPumpingGuestInputsBeforeTick = true;
        try
        {
            result = _udp.PumpPlayerInputBatches(MaximumGuestInputBatchesPerTick);
        }
        finally
        {
            _isPumpingGuestInputsBeforeTick = false;
        }

        _preTickGuestInputPumpCalls++;
        _preTickGuestInputBatches += result.ProcessedBatches;
        _preTickGuestInputTotalPumpElapsedMilliseconds += result.PumpElapsedMilliseconds;
        if (result.ProcessedBatches > 0)
        {
            _preTickGuestInputNonEmptyPumpCalls++;
            _preTickGuestInputNonEmptyPumpElapsedMilliseconds += result.PumpElapsedMilliseconds;
        }
        _preTickGuestInputMaximumQueueWaitMilliseconds = Math.Max(
            _preTickGuestInputMaximumQueueWaitMilliseconds,
            result.MaximumProcessedQueueWaitMilliseconds);
        _preTickGuestInputMaximumPumpElapsedMilliseconds = Math.Max(
            _preTickGuestInputMaximumPumpElapsedMilliseconds,
            result.PumpElapsedMilliseconds);
        _preTickGuestInputOldestRemainingWaitMilliseconds = Math.Max(
            _preTickGuestInputOldestRemainingWaitMilliseconds,
            result.OldestRemainingQueueWaitMilliseconds);

        if (!result.BudgetExhausted) return;
        _preTickGuestInputBudgetExhausted++;
        _preTickGuestInputMaximumRemaining = Math.Max(
            _preTickGuestInputMaximumRemaining,
            result.RemainingBatches);
    }

    private void OnLocalEdgeTraced(InputEdgeTrace trace)
    {
        if (!_session.IsSimulating || _session.SelfEntityIdentifier == 0) return;

        HostWorldContext world = _session.World;
        string category = IsLocalAuthorityHost
            ? "host-local-edge"
            : "guest-local-edge";
        float firstSendDelayMilliseconds =
            trace.CommandCreatedAt >= 0f && trace.FirstSendRequestedAt >= 0f
                ? (trace.FirstSendRequestedAt - trace.CommandCreatedAt) * 1000f
                : -1f;

        // 게스트도 같은 eventId를 Captured부터 출력해야 생성·명령 연결·첫 송신 요청을
        // 한 흐름으로 묶을 수 있습니다. 프로세스 간 time 값은 빼지 않고, 같은 게스트
        // 내부의 createdAt→firstSendRequestedAt 대기시간만 계산합니다.
        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][{category}] time={Time.realtimeSinceStartupAsDouble:F3} " +
            $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"entity={_session.SelfEntityIdentifier} " +
            $"eventId={trace.EventIdentifier} kind={trace.Kind} stage={trace.Stage} " +
            $"relatedEventId={trace.RelatedEventIdentifier} inputTick={trace.InputTick} " +
            $"pressed={trace.PressedButtons} createdAt={trace.CommandCreatedAt:F6} " +
            $"firstSendRequestedAt={trace.FirstSendRequestedAt:F6} " +
            $"firstSendDelayMs={firstSendDelayMilliseconds:F3} " +
            $"desiredTick={trace.DesiredTickBeforeClamp} assignedTick={trace.AssignedTickAfterClamp} " +
            $"lastResolvedAtCreate={trace.LastResolvedTickAtCreation} " +
            $"estimatedHostTickAtCreate={trace.EstimatedHostTickAtCreation} " +
            $"clampReason={trace.ClampReason}",
            this);
    }

    private void LogLocalPreTickFailure(
        uint hostTick,
        AuthorityInputPreparationStatus preparationStatus,
        HostInputInsertResult? insertResult,
        in HostInputCommand command,
        string reason)
    {
        HostWorldContext world = _session.World;
        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][host-local-pre-tick-failure] " +
            $"time={Time.realtimeSinceStartupAsDouble:F3} room={world.RoomIdentifier} " +
            $"world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"entity={_session.SelfEntityIdentifier} hostTick={hostTick} " +
            $"reason={reason} preparation={preparationStatus} " +
            $"insert={(insertResult.HasValue ? insertResult.Value.ToString() : "NotAttempted")} " +
            $"commandTick={command.InputTick} move=({command.MoveX},{command.MoveZ}) " +
            $"held={command.HeldButtons} pressed={command.PressedButtons}",
            this);
    }

    private static HostInputCommand ToHostInput(PlayerInputCommand input) =>
        new HostInputCommand(
            input.InputTick,
            input.MoveX,
            input.MoveZ,
            input.AimYaw,
            input.AimPitch,
            (HostHeldButtons)input.HeldButtons,
            (HostPressedButtons)input.PressedButtons,
            input.ShotIdentifier,
            input.ViewTick,
            input.EquippedObjectEntityIdentifier,
            input.EquipmentRevision,
            input.ViewOriginX,
            input.ViewOriginY,
            input.ViewOriginZ);

    private void OnActorInputResolved(
        HostAuthoritativeCharacter actor,
        HostResolvedInput input)
    {
        if (InputPathTrace.Enabled)
            InputPathTrace.Tick("resolvedInput", _session.World, actor.EntityIdentifier,
                input.Command.InputTick, input.Source.ToString(), frame: Time.frameCount,
                detail: $"usedFallback={(input.UsedFallback ? 1 : 0)}");

        if (actor.EntityIdentifier != _session.SelfEntityIdentifier)
        {
            if (!_guestResolutionWindowByEntity.TryGetValue(
                    actor.EntityIdentifier, out GuestResolutionWindow resolutionWindow))
            {
                resolutionWindow = new GuestResolutionWindow();
                _guestResolutionWindowByEntity.Add(actor.EntityIdentifier, resolutionWindow);
            }

            // 실제 명령 소비와 연속 fallback 길이를 같은 Entity 단위로 연결하는 과정입니다.
            // 이동 중 Neutral은 마지막으로 받은 실제 이동 명령 뒤에 Neutral이 선택된 tick을 나타냅니다.
            resolutionWindow.Observe(input);
            bool observeResolution = input.UsedFallback;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            observeResolution |= TestInputController.MeasurementStartedAt > 0;
#endif
            if (observeResolution && _runner.Simulation.TryGetInputBuffer(
                    actor.EntityIdentifier, out HostInputBuffer inputBuffer))
            {
                bool previouslyObserved = _guestInsertWindowByEntity.TryGetValue(
                    actor.EntityIdentifier, out GuestInsertWindow insertWindow) &&
                    insertWindow.ObservedInputTicks.Contains(input.Command.InputTick);
                long resolvedAt = inputBuffer.LastResolvedTimestamp;
                if (input.UsedFallback)
                {
                    resolutionWindow.FallbackInputs.ObserveFallback(
                        input.Command.InputTick, input.Source, resolvedAt, previouslyObserved);
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                ObserveGuestBenchmarkInput(
                    resolutionWindow, actor.EntityIdentifier, input, resolvedAt, previouslyObserved);
#endif
            }
        }

        if (actor == _localActor && _hasExpectedLocalInput)
        {
            bool sameTick = input.Command.InputTick == _expectedLocalInput.InputTick;
            bool sameHeldInput = sameTick &&
                                 input.Command.MoveX == _expectedLocalInput.MoveX &&
                                 input.Command.MoveZ == _expectedLocalInput.MoveZ &&
                                 input.Command.HeldButtons == _expectedLocalInput.HeldButtons;

            if (!sameHeldInput)
            {
                _localHeldMismatchTicks++;
                LogLocalResolvedMismatch(input, "held-input-mismatch");
            }

            // 준비한 비중립 명령이 있었는데 Neutral fallback을 소비했는지를 나타내는 상태입니다.
            if (input.Source == HostInputResolutionSource.NeutralFallback &&
                IsNonNeutral(_expectedLocalInput))
            {
                _localAvoidableNeutral++;
                LogLocalResolvedMismatch(input, "avoidable-neutral");
            }

            if (_expectedJumpEventIdentifier != 0 &&
                (input.Command.PressedButtons & HostPressedButtons.Jump) != 0)
            {
                LogConsumedEdge(
                    _expectedJumpEventIdentifier,
                    InputEdgeKind.Jump,
                    input.Command.InputTick);
            }

            if (_expectedFireEventIdentifier != 0 &&
                (input.Command.PressedButtons & HostPressedButtons.Fire) != 0)
            {
                LogConsumedEdge(
                    _expectedFireEventIdentifier,
                    InputEdgeKind.Fire,
                    input.Command.InputTick);
            }

            _hasExpectedLocalInput = false;
            _expectedJumpEventIdentifier = 0;
            _expectedFireEventIdentifier = 0;
        }

        // 상세 출력 OFF에서는 fallback 통계 집계는 유지하고 tick별 문자열 생성부터 생략합니다.
        if (input.UsedFallback && DetailedInputDiagnosticsEnabled)
        {
            int pending = -1;
            int receivedResolved = -1;
            int heldFallbacks = -1;
            int neutralFallbacks = -1;
            if (_runner != null && _runner.Simulation != null &&
                _runner.Simulation.TryGetInputBuffer(actor.EntityIdentifier, out HostInputBuffer buffer))
            {
                pending = buffer.Count;
                receivedResolved = buffer.Diagnostics.ReceivedResolved;
                heldFallbacks = buffer.Diagnostics.HeldFallbacks;
                neutralFallbacks = buffer.Diagnostics.NeutralFallbacks;
            }

            HostWorldContext world = _session.World;
            LogPrinter.LogNoStacktrace(
                LogTag.RubberBanding,
                $"[rubber-banding][host-input] time={Time.realtimeSinceStartupAsDouble:F3} " +
                $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
                $"entity={actor.EntityIdentifier} hostTick={input.Command.InputTick} " +
                $"source={input.Source} move=({input.Command.MoveX},{input.Command.MoveZ}) " +
                $"pending={pending} receivedResolved={receivedResolved} " +
                $"heldFallbacks={heldFallbacks} neutralFallbacks={neutralFallbacks}",
                this);
        }

        AuthorityInputResolved?.Invoke(actor, input);
    }

    private static bool IsNonNeutral(in HostInputCommand command) =>
        command.MoveX != 0 ||
        command.MoveZ != 0 ||
        command.HeldButtons != HostHeldButtons.None ||
        command.PressedButtons != HostPressedButtons.None;

    private void LogGuestFallbackInputs(
        uint entityIdentifier, GuestResolutionWindow window, string reason)
    {
        HostWorldContext world = _inputDiagnosticsWorld;
        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][host-fallback-input-summary] " +
            $"utc={DateTime.UtcNow:O} monotonicTicks={System.Diagnostics.Stopwatch.GetTimestamp()} " +
            $"monotonicHz={System.Diagnostics.Stopwatch.Frequency} " +
            $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"entity={entityIdentifier} reason={reason} " +
            DescribeFallbackInputs(window.FallbackInputs),
            this);
    }

    private static string DescribeFallbackInputs(GuestFallbackInputDiagnostics diagnostics)
    {
        GuestFallbackInputDiagnostics.Counts held = diagnostics.Held;
        GuestFallbackInputDiagnostics.Counts neutral = diagnostics.Neutral;
        return $"heldTicks={held.Total} heldLate={held.Late} heldQueuedBeforeResolve={held.QueuedBeforeResolve} " +
               $"heldPreviouslyObserved={held.PreviouslyObserved} heldUnknownTiming={held.UnknownTiming} " +
               $"heldNotObserved={held.NotObserved} " +
               $"neutralTicks={neutral.Total} neutralLate={neutral.Late} " +
               $"neutralQueuedBeforeResolve={neutral.QueuedBeforeResolve} " +
               $"neutralPreviouslyObserved={neutral.PreviouslyObserved} " +
               $"neutralUnknownTiming={neutral.UnknownTiming} neutralNotObserved={neutral.NotObserved}";
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void ObserveGuestBenchmarkInput(
        GuestResolutionWindow window, uint entityIdentifier, in HostResolvedInput input,
        long resolvedAt, bool previouslyObserved)
    {
        long start = TestInputController.MeasurementStartedAt;
        if (start == 0 || !TestInputController.IsMeasurementTick(input.Command.InputTick)) return;

        if (window.BenchmarkStart != start)
        {
            window.BenchmarkStart = start;
            window.BenchmarkReceived = 0;
            window.BenchmarkFallbackInputs = new GuestFallbackInputDiagnostics();
        }

        if (input.UsedFallback)
        {
            window.BenchmarkFallbackInputs.ObserveFallback(
                input.Command.InputTick, input.Source, resolvedAt, previouslyObserved);
            if (InputPathTrace.Enabled)
                InputPathTrace.Tick("fallback", _inputDiagnosticsWorld, entityIdentifier,
                    input.Command.InputTick, input.Source.ToString(), resolvedAt, Time.frameCount);
        }
        else
            window.BenchmarkReceived++;
    }

    private void LogGuestBenchmarkInputs(uint entityIdentifier, GuestResolutionWindow window)
    {
        if (window.BenchmarkFallbackInputs == null ||
            window.BenchmarkStart != TestInputController.MeasurementStartedAt) return;

        HostWorldContext world = _inputDiagnosticsWorld;
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        long end = TestInputController.MeasurementEndsAt;
        int hostActors = _runner?.Simulation?.ActorCount ?? 0;
        Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, this, "{0}",
            $"[host-benchmark-input-summary] utc={DateTime.UtcNow:O} " +
            $"scene={gameObject.scene.name} room={world.RoomIdentifier} world={world.WorldEpoch} " +
            $"authority={world.AuthorityEpoch} entity={entityIdentifier} " +
            $"start={window.BenchmarkStart} end={end} monotonicHz={System.Diagnostics.Stopwatch.Frequency} " +
            $"startHostTick={TestInputController.MeasurementStartHostTick} " +
            $"endHostTickExclusive={TestInputController.MeasurementEndHostTick} " +
            $"hostTicks={TestInputController.MeasurementHostTickCount} " +
            $"guestCount={Math.Max(0, hostActors - 1)} " +
            $"complete={(TestInputController.MeasurementCompleted && now >= end ? 1 : 0)} " +
            $"receivedResolved={window.BenchmarkReceived} " +
            DescribeFallbackInputs(window.BenchmarkFallbackInputs));
    }
#endif

    private static bool ReadDetailedInputDiagnosticsEnabled()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        for (int index = 0; index < arguments.Length; index++)
        {
            if (string.Equals(
                    arguments[index],
                    DisableDetailedInputDiagnosticsArgument,
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private void LogLocalResolvedMismatch(in HostResolvedInput input, string reason)
    {
        HostWorldContext world = _session.World;
        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][host-local-pre-tick-failure] " +
            $"time={Time.realtimeSinceStartupAsDouble:F3} room={world.RoomIdentifier} " +
            $"world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"entity={_session.SelfEntityIdentifier} reason={reason} " +
            $"expectedTick={_expectedLocalInput.InputTick} actualTick={input.Command.InputTick} " +
            $"expectedMove=({_expectedLocalInput.MoveX},{_expectedLocalInput.MoveZ}) " +
            $"actualMove=({input.Command.MoveX},{input.Command.MoveZ}) " +
            $"expectedHeld={_expectedLocalInput.HeldButtons} actualHeld={input.Command.HeldButtons} " +
            $"source={input.Source}",
            this);
    }

    private void LogConsumedEdge(uint eventIdentifier, InputEdgeKind kind, uint inputTick)
    {
        HostWorldContext world = _session.World;
        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][host-local-edge] time={Time.realtimeSinceStartupAsDouble:F3} " +
            $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"entity={_session.SelfEntityIdentifier} " +
            $"eventId={eventIdentifier} kind={kind} stage={InputEdgeTraceStage.Consumed} " +
            $"relatedEventId=0 inputTick={inputTick}",
            this);
    }

    private void OnSnapshotCaptured(HostWorldSnapshotFrame frame)
    {
        if (!_running || !IsLocalAuthorityHost) return;
        if (frame.HostTick % (uint)_snapshotStride != 0) return;

        HostCharacterStateRecord[] records = new HostCharacterStateRecord[frame.Actors.Count];
        for (int index = 0; index < frame.Actors.Count; index++)
        {
            HostActorSnapshot actor = frame.Actors[index];
            CharacterMotorState state = actor.MotorState;
            HostCharacterFlags flags = HostCharacterFlags.None;
            if (state.IsGrounded) flags |= HostCharacterFlags.Grounded;
            if (state.IsCarrying) flags |= HostCharacterFlags.Carrying;
            uint stunUntilTick = 0;
            HostMovementMode movementMode = HostMovementMode.Normal;
            if (_actors.TryGetValue(actor.EntityIdentifier, out HostAuthoritativeCharacter liveActor) &&
                liveActor != null)
            {
                if (liveActor.IsIncapacitated)
                {
                    flags |= HostCharacterFlags.Stunned;
                    movementMode = HostMovementMode.Stunned;
                    stunUntilTick = frame.HostTick + (uint)Mathf.Max(1,
                        Mathf.CeilToInt(liveActor.StunRemaining * _session.SimulationHz));
                }

                // 귀가(422)가 이 비트의 첫 사용처입니다. 여기서 소비하는 이유는
                // ConsumePendingTeleport의 주석을 보세요 — 이 지점이 "실제로 보내는
                // snapshot"이며, 위의 stride 검사를 이미 통과한 뒤입니다.
                if (liveActor.ConsumePendingTeleport())
                    flags |= HostCharacterFlags.Teleport;
            }
            if (state.MotorVelocity.y > 0.01f) flags |= HostCharacterFlags.Jumping;
            else if (!state.IsGrounded && state.MotorVelocity.y < -0.01f)
                flags |= HostCharacterFlags.Falling;

            records[index] = new HostCharacterStateRecord(
                actor.EntityIdentifier,
                actor.StateRevision,
                actor.LastResolvedInputTick,
                state.Position.x, state.Position.y, state.Position.z,
                state.VisualYaw,
                state.MotorVelocity.x, state.MotorVelocity.y, state.MotorVelocity.z,
                state.ExternalVelocity.x, state.ExternalVelocity.y, state.ExternalVelocity.z,
                flags,
                movementMode,
                state.IsCarrying ? PaintingLedger.CarryMoveSpeedRateBp : (ushort)10_000,
                stunUntilTick, 0, 0, 0,
                0, 0, 0, 0, 0);
        }

        HostWorldSnapshotRequest request = new HostWorldSnapshotRequest(
            _session.World,
            NextSnapshotIdentifier(),
            frame.HostTick,
            0,
            0,
            1,
            records,
            CollectBodies());
        _ = ObserveSnapshotSendAsync(request);
    }

    /// <summary>
    /// 이번 스냅샷에 실을 동적 물체들입니다. 지금은 <b>바닥에 놓인 그림</b>뿐입니다.
    /// </summary>
    /// <remarks>
    /// 예전에는 여기가 <c>Array.Empty</c> 였습니다. 프로토콜에 채널이 있고 게스트
    /// 수신부(<c>WorldSnapshotService.ApplyBody</c>)도 다 있는데 <b>아무도 채우지
    /// 않아서</b>, 그림 위치가 네트워크로 흐르지 않았습니다. 그 결과 각 클라이언트가
    /// 자기 물리로 따로 떨어뜨려 화면마다 그림이 다른 자리에 있었습니다.
    ///
    /// 로켓 같은 다른 동적 물체는 아직 넣지 않습니다 — 그림부터 안정시킨 뒤 같은
    /// 채널로 넓히면 됩니다.
    /// </remarks>
    private HostBodyStateRecord[] CollectBodies()
    {
        if (_paintingBridge == null)
        {
            _paintingBridge = GetComponent<PaintingNetworkBridge>();
            if (_paintingBridge == null) return Array.Empty<HostBodyStateRecord>();
        }

        _bodyScratch.Clear();
        _paintingBridge.CollectFloorBodies(_bodyScratch);
        return _bodyScratch.Count == 0
            ? Array.Empty<HostBodyStateRecord>()
            : _bodyScratch.ToArray();
    }

    private uint NextSnapshotIdentifier()
    {
        uint result = _nextSnapshotIdentifier++;
        if (_nextSnapshotIdentifier == 0) _nextSnapshotIdentifier = 1;
        return result;
    }

    private async Task ObserveSnapshotSendAsync(HostWorldSnapshotRequest request)
    {
        try
        {
            await _udp.SendAsync(request);
        }
        catch (Exception exception)
        {
            LogPrinter.LogWarning($"[HostAuthority] 2002 snapshot 전송 실패: {exception.Message}");
        }
    }

    private void OnSimulationEnded(SimulationEndReason reason)
    {
        ResetStunLogState();
        StopAuthorityWorld();
    }

    private void OnWorldChanged(HostWorldContext world)
    {
        if (_running || _actors.Count > 0 || _migrationPrepared)
            StopAuthorityWorld();
        ResetStunLogState();
        // WorldSnapshotService가 같은 이벤트에서 먼저 전체 상태를 비웠으므로, 로컬
        // 추적표도 비워 새 epoch의 TCP 명단을 다시 등록합니다.
        _registeredCharacterEntities.Clear();
        SyncKnownCharacterEntities();
    }

    /// <summary>
    /// 호스트가 확정해 중계한 2003 상태에서 기절 시작 전환을 찾아 임시 콘솔 표시를 남깁니다.
    /// 명중 요청이나 로컬 예측을 기준으로 삼지 않으므로 빗나감과 롤백에는 출력되지 않습니다.
    /// </summary>
    private void OnSnapshotForStunLog(WorldSnapshotNotification notification)
    {
        if (_session == null || !_session.Accepts(notification.World)) return;

        for (int index = 0; index < notification.Characters.Count; index++)
        {
            HostCharacterStateRecord record = notification.Characters[index];
            uint entityIdentifier = record.EntityIdentifier;

            // 분할 패킷과 UDP 재정렬로 과거 상태가 다시 도착해도 같은 기절을 재출력하지 않습니다.
            if (_lastStunSnapshotTickByEntity.TryGetValue(entityIdentifier, out uint lastTick) &&
                !SequenceComparison.IsNewer(notification.HostTick, lastTick))
            {
                continue;
            }

            HostCharacterState state = HostCharacterState.FromRecord(record);
            bool stunned = state.IsStunned && state.IsStunnedAt(notification.HostTick);
            bool wasStunned = _stunStateByEntity.TryGetValue(entityIdentifier, out bool previous) &&
                previous;

            _lastStunSnapshotTickByEntity[entityIdentifier] = notification.HostTick;
            _stunStateByEntity[entityIdentifier] = stunned;

            if (stunned && !wasStunned)
            {
                string playerName = ResolvePlayerName(entityIdentifier);
                LogPrinter.Log(LogTag.Stun, $"[Stun] 플레이어 {playerName}이(가) 기절했습니다. " +
                    $"(EntityId={entityIdentifier})");
            }
        }
    }

    private string ResolvePlayerName(uint entityIdentifier)
    {
        RoomSnapshot room = _room?.Current;
        if (room != null)
        {
            for (int index = 0; index < room.Players.Count; index++)
            {
                RoomPlayer player = room.Players[index];
                if ((uint)player.EntityIdentifier != entityIdentifier) continue;
                if (!string.IsNullOrWhiteSpace(player.Nickname)) return player.Nickname;
                break;
            }
        }

        if (_session != null && entityIdentifier == _session.SelfEntityIdentifier &&
            _userSession != null && !string.IsNullOrWhiteSpace(_userSession.Nickname))
        {
            return _userSession.Nickname;
        }

        return $"Entity {entityIdentifier}";
    }

    private void ResetStunLogState()
    {
        _stunStateByEntity.Clear();
        _lastStunSnapshotTickByEntity.Clear();
    }

    /// <summary>
    /// 2003 UDP만 보고 캐릭터를 생성하지 않도록, 신뢰 가능한 TCP Room 명단을 먼저
    /// snapshot 서비스에 등록합니다. 이 단계가 없으면 게스트는 정상 2003도 unknown
    /// entity로 버려 서로를 볼 수 없습니다.
    /// </summary>
    /// <summary>
    /// 스킨을 바꾸면 이미 서 있는 권위 actor 를 새 캐릭터로 다시 세웁니다.
    /// </summary>
    /// <remarks>
    /// 퇴장 때 쓰는 경로를 그대로 씭니다 — actor 를 내리고 다시 등록합니다.
    /// 자기 캐릭터는 여기서 만들지 않고 무대가 넘겨준 것이라 제외합니다.
    /// </remarks>
    private void OnRoomChangedForSkins(RoomSnapshot room, RoomChange change)
    {
        if (_characters == null || !_running) return;

        _staleActors.Clear();
        foreach (KeyValuePair<uint, ePrefabId> pair in _actorPrefabByEntity)
        {
            if (pair.Key == _session.SelfEntityIdentifier) continue;
            if (_characters.ShouldReplace(pair.Key, pair.Value)) _staleActors.Add(pair.Key);
        }

        if (_staleActors.Count == 0) return;

        // 내리기 전에 서 있던 자리를 남깁니다. UnregisterAuthorityActor 가 인스턴스를
        // 파괴하므로 그 뒤에는 읽을 수 없습니다.
        _placementBeforeSkinSwap.Clear();
        for (int i = 0; i < _staleActors.Count; i++)
        {
            uint entityIdentifier = _staleActors[i];
            if (_actors.TryGetValue(entityIdentifier, out HostAuthoritativeCharacter standing)
                && standing != null)
            {
                // 시선은 모터에게 묻습니다. VisualRoot 를 직접 뒤지는 것과 같은 값이지만,
                // 어느 Transform 이 시선을 갖는지를 모터만 알면 되게 둡니다.
                CharacterMotor standingMotor = standing.GetComponent<CharacterMotor>();
                _placementBeforeSkinSwap[entityIdentifier] = new StandingPlacement(
                    standing.transform.position,
                    standing.transform.rotation,
                    standingMotor != null ? standingMotor.VisualYaw : 0f);
            }

            UnregisterAuthorityActor(entityIdentifier, "actor-replaced");
        }

        RegisterRemoteActors();

        // 남겨 둔 자리는 이번 교체에만 씁니다. 두면 다음에 같은 번호로 진짜 입장한
        // 사람이 지난 사람의 자리에 섭니다.
        _placementBeforeSkinSwap.Clear();
    }

    private void SyncKnownCharacterEntities()
    {
        if (_snapshots == null || _entityIds == null || !_session.HasWorld) return;

        var current = new HashSet<uint>();
        foreach (ushort entityIdentifier in _entityIds.EntityIdentifiers)
        {
            uint canonical = entityIdentifier;
            current.Add(canonical);
            if (_registeredCharacterEntities.Add(canonical))
                _snapshots.RegisterEntity(canonical);
        }

        var removed = new List<uint>();
        foreach (uint entityIdentifier in _registeredCharacterEntities)
            if (!current.Contains(entityIdentifier)) removed.Add(entityIdentifier);
        foreach (uint entityIdentifier in removed)
        {
            // TCP Room 명단에서 사라진 캐릭터는 권위 시뮬레이션에서도 같은 프레임에
            // 제거해야 합니다. snapshot 서비스만 정리하면 Runner가 퇴장 actor를 계속
            // 캡처해 2002 전체가 서버의 state 검증에서 거부됩니다.
            UnregisterAuthorityActor(entityIdentifier, "actor-removed");
            _registeredCharacterEntities.Remove(entityIdentifier);
            _snapshots.UnregisterEntity(entityIdentifier);
        }
    }

    /// <summary>
    /// TCP 방 명단 변경을 snapshot 허용 목록과 호스트 권위 actor에 함께 반영합니다.
    /// </summary>
    /// <remarks>
    /// 대기실에 참가자가 추가되어도 기존 world/authority epoch는 유지됩니다. 따라서
    /// 기존 actor를 다시 만들지 않고, <see cref="RegisterRemoteActors"/>의 중복 방지
    /// 규칙으로 새 Entity만 현재 시뮬레이션에 추가해야 합니다.
    /// </remarks>
    private void OnKnownCharacterEntitiesChanged()
    {
        SyncKnownCharacterEntities();
        if (_running && IsLocalAuthorityHost) RegisterRemoteActors();
    }

    private void UnregisterAuthorityActor(uint entityIdentifier, string diagnosticsReason)
    {
        // 명단 Changed는 네트워크 Pump(Update)에서 오므로 FixedUpdate의 Step 도중에는
        // 실행되지 않습니다. 다음 host tick 전에 슬롯을 먼저 빼 퇴장 Entity가 이후
        // snapshot에 다시 들어가지 않게 합니다.
        _runner?.UnregisterActor(entityIdentifier);

        // actor 교체 전후의 버퍼 누계를 한 구간처럼 빼지 않도록 세대 경계를 기록하는
        // 과정입니다. 다음 요약의 전체 windowMs를 새 버퍼 처리 시간으로 오해하지 않게 합니다.
        MarkInputSummaryPartial(entityIdentifier, diagnosticsReason);

        // 같은 EntityId가 새 HostInputBuffer로 재등록될 때 이전 세대 누계를 빼지 않도록
        // 진단 기준선과 미완료 1초 창을 actor 수명과 함께 제거하는 과정입니다.
        _lastInputDiagnosticsByEntity.Remove(entityIdentifier);
        _guestInsertWindowByEntity.Remove(entityIdentifier);
        if (_guestResolutionWindowByEntity.Remove(entityIdentifier, out GuestResolutionWindow window))
            LogGuestFallbackInputs(entityIdentifier, window, diagnosticsReason);

        if (!_actors.TryGetValue(entityIdentifier, out HostAuthoritativeCharacter actor)) return;
        _actors.Remove(entityIdentifier);
        _actorPrefabByEntity.Remove(entityIdentifier);
        if (actor != null) actor.InputResolved -= OnActorInputResolved;

        // 자기 Entity가 사라지는 경우에는 곧 권위 세션 전체가 종료됩니다. 다음 epoch에
        // 재사용하는 로컬 컴포넌트를 여기서 파괴하지 않습니다.
        if (actor == null || actor == _localActor) return;

        GameObject instance = actor.gameObject;
        _remoteActors.Remove(instance);
        Destroy(instance);
    }

    private void MarkInputSummaryPartial(uint entityIdentifier, string reason)
    {
        if (!_running || _session == null || !_session.HasWorld) return;

        HostWorldContext world = _session.World;
        _guestInsertWindowByEntity.TryGetValue(
            entityIdentifier, out GuestInsertWindow insertWindow);

        // 다음에 같은 EntityId가 재등록되면 첫 요약이 집계 창 일부만 포함함을 나타내는
        // 상태입니다. 제거만 된 Entity는 아래 reset 로그가 마지막 경계 기록이 됩니다.
        _partialInputSummaryReasonByEntity[entityIdentifier] = reason;

        LogPrinter.LogNoStacktrace(
            LogTag.RubberBanding,
            $"[rubber-banding][host-input-summary-reset] " +
            $"time={Time.realtimeSinceStartupAsDouble:F3} frame={Time.frameCount} " +
            $"room={world.RoomIdentifier} world={world.WorldEpoch} authority={world.AuthorityEpoch} " +
            $"entity={entityIdentifier} reason={reason} summaryValid=0 partial=1 " +
            $"discardedFirstArrivals={insertWindow?.FirstArrivals ?? 0}",
            this);
    }

    private void UnregisterKnownCharacterEntities()
    {
        if (_snapshots != null)
            foreach (uint entityIdentifier in _registeredCharacterEntities)
                _snapshots.UnregisterEntity(entityIdentifier);
        _registeredCharacterEntities.Clear();
    }

    private void StopAuthorityWorld()
    {
        foreach (var pair in _guestResolutionWindowByEntity)
            LogGuestFallbackInputs(pair.Key, pair.Value, "world-ended");

        _localTickBinding?.Dispose();
        _localTickBinding = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _localPlayer?.GetComponent<HostAuthorityLocalCharacter>()?.BindTestHostTickSource(null);
#endif
        _running = false;
        _migrationPrepared = false;
        _preparedMigrationIdentifier = 0;
        _preparedMigrationWorld = default;

        // Runner와 로컬 actor는 다음 epoch가 같은 프레임에 시작돼도 바로 재사용할 수 있게
        // 보존합니다. 둘 다 단독으로는 Update하지 않아 등록 해제 상태에서 동작하지 않습니다.
        if (_runner != null)
        {
            if (_runner.Simulation != null)
                _runner.Simulation.TickPreparing -= OnLocalTickPreparing;
            _runner.SnapshotCaptured -= OnSnapshotCaptured;
            _runner.enabled = false;
        }

        foreach (HostAuthoritativeCharacter actor in _actors.Values)
            if (actor != null) actor.InputResolved -= OnActorInputResolved;
        foreach (GameObject actor in _remoteActors)
            if (actor != null) Destroy(actor);
        _remoteActors.Clear();
        _actors.Clear();
        _lastInputDiagnosticsByEntity.Clear();
        _guestInsertWindowByEntity.Clear();
        _guestResolutionWindowByEntity.Clear();
        _partialInputSummaryReasonByEntity.Clear();
        _hasExpectedLocalInput = false;
        _expectedJumpEventIdentifier = 0;
        _expectedFireEventIdentifier = 0;

        // 호스트 역할을 잃은 경우 다시 2003 원격 표현을 사용해야 합니다.
        if (_remotePresentation != null) _remotePresentation.enabled = true;

        RestoreHostPerformanceMode();
    }

    private void ApplyHostPerformanceMode()
    {
        if (!_hostPerformanceModeApplied)
        {
            _previousVSyncCount = QualitySettings.vSyncCount;
            _previousTargetFrameRate = Application.targetFrameRate;
            _hostPerformanceModeApplied = true;

            LogPrinter.Log(LogTag.HostAuthority,
                $"[HostAuthority] 호스트 성능 모드 적용: " +
                $"runInBackground=true, vSync=0, targetFrameRate=" +
                $"{Mathf.Max(MinimumHostFrameRate, _session.SimulationHz)}");
        }

        MaintainHostPerformanceMode();
    }

    private void MaintainHostPerformanceMode()
    {
        Application.runInBackground = true;

        if (QualitySettings.vSyncCount != 0)
            QualitySettings.vSyncCount = 0;

        int simulationRate = _session != null ? _session.SimulationHz : 0;
        int targetFrameRate = Mathf.Max(MinimumHostFrameRate, simulationRate);
        if (Application.targetFrameRate != targetFrameRate)
            Application.targetFrameRate = targetFrameRate;
    }

    private void RestoreHostPerformanceMode()
    {
        if (!_hostPerformanceModeApplied) return;

        QualitySettings.vSyncCount = _previousVSyncCount;
        Application.targetFrameRate = _previousTargetFrameRate;
        _hostPerformanceModeApplied = false;

        LogPrinter.Log(LogTag.HostAuthority,
            $"[HostAuthority] 호스트 성능 모드 해제: " +
            $"vSync={_previousVSyncCount}, targetFrameRate={_previousTargetFrameRate}");
    }
}
