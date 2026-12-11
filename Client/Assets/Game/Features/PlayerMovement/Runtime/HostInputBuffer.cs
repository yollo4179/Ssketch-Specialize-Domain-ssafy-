using System;
using System.Collections.Generic;

/// <summary>
/// actor 한 명의 입력을 tick별로 재정렬하고 정확히 한 번씩 확정합니다.
/// </summary>
/// <remarks>
/// UDP batch는 역순·중복으로 도착할 수 있으므로 packet sequence가 아니라 각
/// <see cref="HostInputCommand.InputTick"/>을 기준으로 저장합니다. 이미 확정한 과거 입력은
/// 늦게 도착해도 다시 실행하지 않습니다.
/// </remarks>
public sealed class HostInputBuffer
{
    public const int DefaultCapacity = 256;
    public const int DefaultHeldFallbackTicks = 2;
    private const int ResolvedFallbackHistoryCapacity = 4096;

    private const HostHeldButtons KnownHeldButtons = HostHeldButtons.Known;
    private const HostPressedButtons KnownPressedButtons =
        HostPressedButtons.Jump | HostPressedButtons.Fire;

    private readonly int _capacity;
    private readonly int _heldFallbackTicks;
    private readonly Dictionary<uint, HostInputCommand> _pending = new();
    private readonly List<uint> _removeScratch = new();
    private readonly Dictionary<uint, bool> _resolvedFallbackLateArrival = new();
    private readonly Queue<uint> _resolvedFallbackOrder = new();

    private HostInputCommand _lastReceived;
    private bool _hasLastReceived;
    private uint _lastResolvedTick;
    private bool _hasResolved;
    private long _lastResolvedTimestamp;
    private int _consecutiveMissingTicks;

    public HostInputBuffer(
        int capacity = DefaultCapacity,
        int heldFallbackTicks = DefaultHeldFallbackTicks)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (heldFallbackTicks < 0)
            throw new ArgumentOutOfRangeException(nameof(heldFallbackTicks));

        _capacity = capacity;
        _heldFallbackTicks = heldFallbackTicks;
    }

    public int Count => _pending.Count;
    public int Capacity => _capacity;
    public bool HasResolvedTick => _hasResolved;
    public uint LastResolvedTick => _lastResolvedTick;
    /// <summary>프로세스 단조 시계로 마지막 tick을 확정한 시점을 나타내는 상태입니다.</summary>
    public long LastResolvedTimestamp => _lastResolvedTimestamp;
    public HostInputDiagnostics Diagnostics { get; } = new HostInputDiagnostics();

    /// <summary>같은 tick의 동일 재전송은 허용하고, 다른 내용으로 바뀐 재전송은 거절합니다.</summary>
    public HostInputInsertResult Insert(in HostInputCommand command)
    {
        if (!IsValid(command))
        {
            Diagnostics.Invalid++;
            return HostInputInsertResult.RejectedInvalid;
        }

        if (_hasResolved && !HostTick.IsNewer(command.InputTick, _lastResolvedTick))
        {
            Diagnostics.Stale++;
            ClassifyStale(command.InputTick);
            return HostInputInsertResult.RejectedStale;
        }

        if (_pending.TryGetValue(command.InputTick, out HostInputCommand existing))
        {
            if (existing == command)
            {
                Diagnostics.Duplicates++;
                return HostInputInsertResult.Duplicate;
            }

            Diagnostics.Conflicts++;
            return HostInputInsertResult.RejectedConflict;
        }

        if (_pending.Count >= _capacity)
        {
            Diagnostics.CapacityRejected++;
            return HostInputInsertResult.RejectedCapacity;
        }

        _pending.Add(command.InputTick, command);
        Diagnostics.Accepted++;
        return HostInputInsertResult.Accepted;
    }

    /// <summary>
    /// batch의 각 입력을 독립적으로 검사합니다. 일부가 stale이어도 필요한 미래 tick은
    /// 보존합니다.
    /// </summary>
    public HostInputBatchResult InsertBatch(IReadOnlyList<HostInputCommand> commands)
    {
        if (commands == null) throw new ArgumentNullException(nameof(commands));

        int accepted = 0;
        int duplicate = 0;
        int rejected = 0;

        for (int i = 0; i < commands.Count; i++)
        {
            HostInputInsertResult result = Insert(commands[i]);
            if (result == HostInputInsertResult.Accepted) accepted++;
            else if (result == HostInputInsertResult.Duplicate) duplicate++;
            else rejected++;
        }

        return new HostInputBatchResult(accepted, duplicate, rejected);
    }

    /// <summary>
    /// 지정 tick을 실제 입력 또는 명시적인 fallback으로 확정합니다. 첫 호출 뒤에는 반드시
    /// 연속 tick으로 호출해야 <c>lastResolvedInputTick</c>이 빈틈 없는 경계가 됩니다.
    /// </summary>
    public HostResolvedInput ResolveTick(uint inputTick)
    {
        if (_hasResolved && inputTick != unchecked(_lastResolvedTick + 1u))
        {
            throw new InvalidOperationException(
                $"입력 tick은 연속으로 확정해야 합니다. expected={unchecked(_lastResolvedTick + 1u)}, actual={inputTick}");
        }

        HostResolvedInput resolved;
        if (_pending.TryGetValue(inputTick, out HostInputCommand received))
        {
            _pending.Remove(inputTick);
            _lastReceived = received;
            _hasLastReceived = true;
            _consecutiveMissingTicks = 0;
            Diagnostics.ReceivedResolved++;
            resolved = new HostResolvedInput(received, HostInputResolutionSource.Received);
        }
        else
        {
            _consecutiveMissingTicks++;
            if (_hasLastReceived && _consecutiveMissingTicks <= _heldFallbackTicks)
            {
                Diagnostics.HeldFallbacks++;
                resolved = new HostResolvedInput(
                    _lastReceived.AsHeldFallback(inputTick),
                    HostInputResolutionSource.HeldFallback);
            }
            else
            {
                Diagnostics.NeutralFallbacks++;
                HostInputCommand neutral = _hasLastReceived
                    ? _lastReceived.AsNeutralFallback(inputTick)
                    : HostInputCommand.Neutral(inputTick);
                resolved = new HostResolvedInput(
                    neutral,
                    HostInputResolutionSource.NeutralFallback);
            }
        }

        if (resolved.UsedFallback)
        {
            _resolvedFallbackLateArrival[inputTick] = false;
            _resolvedFallbackOrder.Enqueue(inputTick);
            while (_resolvedFallbackOrder.Count > ResolvedFallbackHistoryCapacity)
            {
                uint expiredTick = _resolvedFallbackOrder.Dequeue();
                _resolvedFallbackLateArrival.Remove(expiredTick);
            }
        }

        _lastResolvedTick = inputTick;
        _hasResolved = true;
        _lastResolvedTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        RemoveTicksAtOrBefore(inputTick);
        return resolved;
    }

    public void Clear()
    {
        _pending.Clear();
        _removeScratch.Clear();
        _resolvedFallbackLateArrival.Clear();
        _resolvedFallbackOrder.Clear();
        _lastReceived = default;
        _hasLastReceived = false;
        _lastResolvedTick = 0;
        _hasResolved = false;
        _lastResolvedTimestamp = 0;
        _consecutiveMissingTicks = 0;
    }

    private void ClassifyStale(uint inputTick)
    {
        if (_resolvedFallbackLateArrival.TryGetValue(inputTick, out bool lateArrivalSeen))
        {
            if (lateArrivalSeen)
            {
                Diagnostics.StaleDuplicate++;
            }
            else
            {
                Diagnostics.StaleAfterFallback++;
                _resolvedFallbackLateArrival[inputTick] = true;
            }

            return;
        }

        uint age = unchecked(_lastResolvedTick - inputTick);
        if (age <= ResolvedFallbackHistoryCapacity)
            Diagnostics.StaleDuplicate++;
        else
            Diagnostics.StaleUnclassified++;
    }

    private static bool IsValid(in HostInputCommand command)
    {
        if ((command.HeldButtons & ~KnownHeldButtons) != 0) return false;
        if ((command.PressedButtons & ~KnownPressedButtons) != 0) return false;
        if (command.AimPitch < -9000 || command.AimPitch > 9000) return false;

        bool hasFire = (command.PressedButtons & HostPressedButtons.Fire) != 0;
        return hasFire ? command.ShotIdentifier != 0 : command.ShotIdentifier == 0;
    }

    private void RemoveTicksAtOrBefore(uint inputTick)
    {
        _removeScratch.Clear();
        foreach (uint pendingTick in _pending.Keys)
        {
            if (!HostTick.IsNewer(pendingTick, inputTick))
                _removeScratch.Add(pendingTick);
        }

        for (int i = 0; i < _removeScratch.Count; i++)
            _pending.Remove(_removeScratch[i]);
    }
}

/// <summary>uint tick의 wrap-around 안전 비교입니다.</summary>
public static class HostTick
{
    public static bool IsNewer(uint value, uint baseline) =>
        unchecked((int)(value - baseline)) > 0;
}
