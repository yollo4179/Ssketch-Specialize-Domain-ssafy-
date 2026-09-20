using System;
using System.Collections.Generic;

/// <summary>호스트 월드가 actor에게 요구하는 최소 계약입니다.</summary>
public interface IHostAuthoritativeActor
{
    uint EntityIdentifier { get; }
    uint StateRevision { get; }

    void Simulate(in HostResolvedInput input, float fixedDeltaTime);
    CharacterMotorState CaptureMotorState();
}

/// <summary>한 actor의 물리 후 authoritative 상태입니다.</summary>
public readonly struct HostActorSnapshot
{
    public HostActorSnapshot(
        uint entityIdentifier,
        uint stateRevision,
        uint hostTick,
        uint lastResolvedInputTick,
        CharacterMotorState motorState)
    {
        EntityIdentifier = entityIdentifier;
        StateRevision = stateRevision;
        HostTick = hostTick;
        LastResolvedInputTick = lastResolvedInputTick;
        MotorState = motorState;
    }

    public uint EntityIdentifier { get; }
    public uint StateRevision { get; }
    public uint HostTick { get; }
    public uint LastResolvedInputTick { get; }
    public CharacterMotorState MotorState { get; }
}

/// <summary>한 host tick이 끝난 뒤 캡처한 모든 actor 상태입니다.</summary>
public sealed class HostWorldSnapshotFrame
{
    public HostWorldSnapshotFrame(uint hostTick, HostActorSnapshot[] actors)
    {
        HostTick = hostTick;
        Actors = actors ?? throw new ArgumentNullException(nameof(actors));
    }

    public uint HostTick { get; }
    public IReadOnlyList<HostActorSnapshot> Actors { get; }
}

/// <summary>
/// 모든 actor의 tick 입력 소비, 한 번의 월드 물리, 결과 캡처 순서를 소유합니다.
/// 네트워크와 MonoBehaviour 수명에서 분리되어 fake actor로 검증할 수 있습니다.
/// </summary>
public sealed class HostWorldSimulation
{
    public const int MaximumInputBatchCount = 8;
    public const float DefaultFixedDeltaTime = 1f / 60f;

    private sealed class ActorSlot
    {
        public ActorSlot(IHostAuthoritativeActor actor, HostInputBuffer inputs)
        {
            Actor = actor;
            Inputs = inputs;
        }

        public IHostAuthoritativeActor Actor { get; }
        public HostInputBuffer Inputs { get; }
    }

    private readonly SortedDictionary<uint, ActorSlot> _actors = new();
    private readonly List<HostActorSnapshot> _snapshotScratch = new();
    private bool _isStepping;
    private uint _nextTick;

    public HostWorldSimulation(
        uint firstHostTick = 0,
        float fixedDeltaTime = DefaultFixedDeltaTime)
    {
        if (fixedDeltaTime <= 0f
            || float.IsNaN(fixedDeltaTime)
            || float.IsInfinity(fixedDeltaTime))
        {
            throw new ArgumentOutOfRangeException(nameof(fixedDeltaTime));
        }

        _nextTick = firstHostTick;
        FixedDeltaTime = fixedDeltaTime;
    }

    public float FixedDeltaTime { get; }
    public int ActorCount => _actors.Count;
    public uint NextTick => _nextTick;
    public bool HasCompletedTick { get; private set; }
    public uint LastCompletedTick { get; private set; }
    public HostWorldSnapshotFrame LastSnapshot { get; private set; }

    /// <summary>
    /// 다음 권위 tick의 입력을 Resolve 직전에 준비하도록 알리는 시점을 나타내는 상태입니다.
    /// 구독자는 물리 실행 횟수를 늘리지 않고 전달받은 tick의 명령만 동기적으로 제출해야 합니다.
    /// </summary>
    public event Action<uint> TickPreparing;

    /// <summary>물리 후 snapshot이 완성됐을 때만 호출됩니다.</summary>
    public event Action<HostWorldSnapshotFrame> TickCompleted;

    public void RegisterActor(
        IHostAuthoritativeActor actor,
        HostInputBuffer inputBuffer = null)
    {
        if (actor == null) throw new ArgumentNullException(nameof(actor));
        ThrowIfStepping();
        if (actor.EntityIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(actor), "EntityIdentifier 0은 예약 값입니다.");
        if (_actors.ContainsKey(actor.EntityIdentifier))
            throw new InvalidOperationException(
                $"Entity {actor.EntityIdentifier}가 이미 호스트 월드에 등록되어 있습니다.");

        _actors.Add(
            actor.EntityIdentifier,
            new ActorSlot(actor, inputBuffer ?? new HostInputBuffer()));
    }

    public bool UnregisterActor(uint entityIdentifier)
    {
        ThrowIfStepping();
        return _actors.Remove(entityIdentifier);
    }

    public bool TryGetInputBuffer(uint entityIdentifier, out HostInputBuffer buffer)
    {
        if (_actors.TryGetValue(entityIdentifier, out ActorSlot slot))
        {
            buffer = slot.Inputs;
            return true;
        }

        buffer = null;
        return false;
    }

    /// <summary>로컬 호스트 입력과 relay 입력 모두 이 경로로 넣어 자기 loopback을 막습니다.</summary>
    public HostInputInsertResult SubmitInput(
        uint entityIdentifier,
        in HostInputCommand command)
    {
        if (!_actors.TryGetValue(entityIdentifier, out ActorSlot slot))
            return HostInputInsertResult.RejectedInvalid;

        return slot.Inputs.Insert(command);
    }

    public HostInputBatchResult SubmitInputBatch(
        uint entityIdentifier,
        IReadOnlyList<HostInputCommand> commands)
    {
        if (commands == null) throw new ArgumentNullException(nameof(commands));
        if (commands.Count < 1 || commands.Count > MaximumInputBatchCount)
            throw new ArgumentOutOfRangeException(nameof(commands));
        if (!_actors.TryGetValue(entityIdentifier, out ActorSlot slot))
            return new HostInputBatchResult(0, 0, commands.Count);

        return slot.Inputs.InsertBatch(commands);
    }

    /// <summary>
    /// actor별 입력 하나 → 월드 물리 한 번 → actor별 상태 capture 순으로 실행합니다.
    /// <paramref name="simulatePhysics"/>는 Unity runner가 <c>Physics.Simulate</c>를 주입하고
    /// 테스트는 fake callback을 주입합니다.
    /// </summary>
    public HostWorldSnapshotFrame Step(Action<float> simulatePhysics = null)
    {
        if (_isStepping)
            throw new InvalidOperationException("HostWorldSimulation.Step은 재진입할 수 없습니다.");

        _isStepping = true;
        try
        {
            uint tick = _nextTick;
            TickPreparing?.Invoke(tick);
            foreach (ActorSlot slot in _actors.Values)
            {
                HostResolvedInput input = slot.Inputs.ResolveTick(tick);
                slot.Actor.Simulate(input, FixedDeltaTime);
            }

            simulatePhysics?.Invoke(FixedDeltaTime);

            _snapshotScratch.Clear();
            foreach (ActorSlot slot in _actors.Values)
            {
                _snapshotScratch.Add(new HostActorSnapshot(
                    slot.Actor.EntityIdentifier,
                    slot.Actor.StateRevision,
                    tick,
                    slot.Inputs.LastResolvedTick,
                    slot.Actor.CaptureMotorState()));
            }

            LastCompletedTick = tick;
            HasCompletedTick = true;
            _nextTick = unchecked(tick + 1u);
            LastSnapshot = new HostWorldSnapshotFrame(tick, _snapshotScratch.ToArray());
            TickCompleted?.Invoke(LastSnapshot);
            return LastSnapshot;
        }
        finally
        {
            _isStepping = false;
        }
    }

    private void ThrowIfStepping()
    {
        if (_isStepping)
            throw new InvalidOperationException("호스트 tick 실행 중에는 actor 명단을 바꿀 수 없습니다.");
    }
}
