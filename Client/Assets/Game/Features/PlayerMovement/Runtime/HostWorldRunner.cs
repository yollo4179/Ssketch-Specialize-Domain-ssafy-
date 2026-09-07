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

    public event Action<HostWorldSnapshotFrame> SnapshotCaptured;

    /// <summary>
    /// 9105가 정한 시작 tick과 주기로 권위 시뮬레이션을 초기화합니다.
    /// 첫 물리 tick 전에만 호출해야 하며, 동일 Unity 프로세스에서 이 Runner 하나만
    /// <see cref="Physics.Simulate(float)"/>를 소유합니다.
    /// </summary>
    public void Configure(int tickRate, uint firstHostTick)
    {
        if (tickRate < 1) throw new ArgumentOutOfRangeException(nameof(tickRate));
        if (Simulation != null && Simulation.HasCompletedTick)
            throw new InvalidOperationException("이미 시작된 호스트 시뮬레이션은 재설정할 수 없습니다.");

        if (Simulation != null)
            Simulation.TickCompleted -= OnTickCompleted;

        _tickRate = tickRate;
        _firstHostTick = firstHostTick;
        Simulation = new HostWorldSimulation(firstHostTick, 1f / tickRate);
        Simulation.TickCompleted += OnTickCompleted;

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
            Debug.LogError(
                "HostWorldRunner가 둘 이상 활성화되어 물리 이중 실행을 막았습니다.", this);
            enabled = false;
            return;
        }

        s_physicsOwner = this;
        _previousSimulationMode = Physics.simulationMode;
        _previousFixedDeltaTime = Time.fixedDeltaTime;
        Physics.simulationMode = SimulationMode.Script;
        Time.fixedDeltaTime = Simulation.FixedDeltaTime;
        _ownsPhysics = true;
    }

    private void FixedUpdate()
    {
        if (!_ownsPhysics || Simulation == null) return;

        // 다른 FixedUpdate가 바꾼 Transform을 물리 월드에 반영한 뒤 정확히 한 번 진행합니다.
        Simulation.Step(deltaTime =>
        {
            Physics.SyncTransforms();
            Physics.Simulate(deltaTime);
        });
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
        SnapshotCaptured?.Invoke(snapshot);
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
