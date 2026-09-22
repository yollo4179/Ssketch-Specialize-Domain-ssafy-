using System;
using UnityEngine;

/// <summary>
/// Unity 호스트 월드의 60Hz tick과 3D Physics step을 단독 소유합니다.
/// 이 컴포넌트는 host-authority negotiation이 끝난 InGame에서만 활성화해야 합니다.
/// </summary>
[DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public sealed class HostWorldRunner : MonoBehaviour
{
    private const int DefaultTickRate = 60;

    private static HostWorldRunner s_physicsOwner;

    [SerializeField, Min(1)] private int _tickRate = DefaultTickRate;
    [SerializeField] private uint _firstHostTick;

    private SimulationMode _previousSimulationMode;
    private float _previousFixedDeltaTime;
    private bool _ownsPhysics;

    public HostWorldSimulation Simulation { get; private set; }
    public bool OwnsPhysics => _ownsPhysics;
    public ulong LastCompletedTickEndMicroseconds { get; private set; }

    /// <summary>진단용 FixedUpdate 호출 누계입니다. 시뮬레이션 동작에는 사용하지 않습니다.</summary>
    public ulong FixedUpdateCalls { get; private set; }

    /// <summary>실제로 완료한 권위 물리 step 누계입니다.</summary>
    public ulong SimulationSteps { get; private set; }

    public event Action<HostWorldSnapshotFrame> SnapshotCaptured;

    /// <summary>
    /// 9105가 정한 시작 tick과 주기로 권위 시뮬레이션을 초기화합니다.
    /// 실행 중인 물리 소유자에는 호출할 수 없으며, 비활성화해 소유권을 반납한 Runner는
    /// 다음 epoch에 재설정할 수 있습니다. 동일 Unity 프로세스에서는 이 Runner 하나만
    /// <see cref="Physics.Simulate(float)"/>를 소유합니다.
    /// </summary>
    public void Configure(int tickRate, uint firstHostTick)
    {
        if (tickRate < 1) throw new ArgumentOutOfRangeException(nameof(tickRate));
        if (_ownsPhysics)
            throw new InvalidOperationException(
                "실행 중인 호스트 시뮬레이션은 비활성화한 뒤 재설정해야 합니다.");

        if (Simulation != null)
            Simulation.TickCompleted -= OnTickCompleted;

        _tickRate = tickRate;
        _firstHostTick = firstHostTick;
        Simulation = new HostWorldSimulation(firstHostTick, 1f / tickRate);
        Simulation.TickCompleted += OnTickCompleted;
        LastCompletedTickEndMicroseconds = 0;
        FixedUpdateCalls = 0;
        SimulationSteps = 0;

        if (_ownsPhysics)
            Time.fixedDeltaTime = Simulation.FixedDeltaTime;
    }

    private void Awake()
    {
        EnsureSimulation();
    }

    private void OnEnable()
    {
        EnsureSimulation();

        if (s_physicsOwner != null && s_physicsOwner != this)
        {
            LogPrinter.LogError(
                "HostWorldRunner가 둘 이상 활성화되어 물리 이중 실행을 막았습니다.", this);
            enabled = false;
            return;
        }

        s_physicsOwner = this;
        _previousSimulationMode = Physics.simulationMode;
        _previousFixedDeltaTime = Time.fixedDeltaTime;

        // <b>소유 표시를 전역을 건드리기 전에 세웁니다.</b> 아래에서 예외가 나면
        // _ownsPhysics 가 false 로 남고, 그러면 ReleasePhysicsOwnership 이 그냥
        // 돌아가 Script 모드가 영영 남습니다 — 그 상태에서는 아무도
        // Physics.Simulate 를 부르지 않아 <b>모든 동적 바디가 멈춥니다</b>.
        _ownsPhysics = true;
        Physics.simulationMode = SimulationMode.Script;
        Time.fixedDeltaTime = Simulation.FixedDeltaTime;
    }

    private void FixedUpdate()
    {
        if (!_ownsPhysics || Simulation == null) return;

        FixedUpdateCalls++;

        // 다른 FixedUpdate가 바꾼 Transform을 물리 월드에 반영한 뒤 정확히 한 번 진행합니다.
        Simulation.Step(deltaTime =>
        {
            Physics.SyncTransforms();
            Physics.Simulate(deltaTime);
        });
        SimulationSteps++;
    }

    private void OnDisable()
    {
        ReleasePhysicsOwnership();
    }

    private void OnDestroy()
    {
        ReleasePhysicsOwnership();
        if (Simulation != null)
            Simulation.TickCompleted -= OnTickCompleted;
    }

    public void RegisterActor(
        HostAuthoritativeCharacter actor,
        HostInputBuffer inputBuffer = null)
    {
        if (actor == null) throw new ArgumentNullException(nameof(actor));
        EnsureSimulation();
        Simulation.RegisterActor(actor, inputBuffer);
    }

    public bool UnregisterActor(uint entityIdentifier) =>
        Simulation != null && Simulation.UnregisterActor(entityIdentifier);

    public HostInputInsertResult SubmitInput(
        uint entityIdentifier,
        in HostInputCommand command)
    {
        EnsureSimulation();
        return Simulation.SubmitInput(entityIdentifier, command);
    }

    private void EnsureSimulation()
    {
        if (Simulation != null) return;

        int safeTickRate = Mathf.Max(1, _tickRate);
        Simulation = new HostWorldSimulation(
            _firstHostTick,
            1f / safeTickRate);
        Simulation.TickCompleted += OnTickCompleted;
    }

    private void OnTickCompleted(HostWorldSnapshotFrame snapshot)
    {
        // 9113의 hostTickEndUs는 t1/t2와 같은 호스트 단조 시계여야 합니다.
        // 벽시계를 사용하면 OS 시각 보정이 입력 목표 tick의 순간 이동으로 이어집니다.
        LastCompletedTickEndMicroseconds = MonotonicMicroseconds();
        SnapshotCaptured?.Invoke(snapshot);
    }

    public static ulong MonotonicMicroseconds() =>
        (ulong)(Time.realtimeSinceStartupAsDouble * 1_000_000.0);

    /// <summary>
    /// 주인 없이 남은 Script 물리 모드를 되돌립니다.
    /// </summary>
    /// <remarks>
    /// Script 모드는 <b>누군가 <see cref="Physics.Simulate(float)"/>를 부른다</b>는 약속입니다.
    /// Runner 가 사라졌는데 모드만 남으면 그 약속을 지킬 사람이 없어, 게스트에서 던진 그림과
    /// 로켓이 발사 지점에 그대로 멈춥니다. 실제로 그렇게 됐습니다 —
    /// <c>mode=Script host=False runner=없음</c>.
    ///
    /// 원인을 한 곳으로 좁히지 못해 <b>증상이 나타날 수 없게</b> 막습니다. 주인이 있으면
    /// 아무 일도 하지 않으므로 호스트의 60Hz 스텝에는 영향이 없습니다.
    /// </remarks>
    public static void ReconcileUnownedPhysics()
    {
        if (s_physicsOwner != null) return;
        if (Physics.simulationMode != SimulationMode.Script) return;

        Physics.simulationMode = SimulationMode.FixedUpdate;
        LogPrinter.LogWarning(
            "[HostAuthority] 주인 없는 Script 물리 모드를 FixedUpdate 로 되돌렸습니다. " +
            "이 상태에서는 동적 물체가 전부 멈춥니다.");
    }

    private void ReleasePhysicsOwnership()
    {
        if (!_ownsPhysics) return;

        _ownsPhysics = false;
        if (s_physicsOwner == this)
        {
            Physics.simulationMode = _previousSimulationMode;
            Time.fixedDeltaTime = _previousFixedDeltaTime;
            s_physicsOwner = null;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (_tickRate < 1) _tickRate = DefaultTickRate;
    }
#endif
}
