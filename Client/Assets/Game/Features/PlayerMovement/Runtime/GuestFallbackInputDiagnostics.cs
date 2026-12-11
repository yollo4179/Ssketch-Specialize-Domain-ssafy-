using System.Collections.Generic;

/// <summary>한 게스트가 fallback으로 확정한 틱과 같은 틱의 첫 입력 수신을 연결합니다.</summary>
public sealed class GuestFallbackInputDiagnostics
{
    public struct Counts
    {
        public int Total { get; internal set; }
        public int Late { get; internal set; }
        public int QueuedBeforeResolve { get; internal set; }
        public int PreviouslyObserved { get; internal set; }
        public int UnknownTiming { get; internal set; }
        public int NotObserved { get; internal set; }
    }

    private readonly Dictionary<uint, (bool Held, long ResolvedAt)> _pending = new();
    private Counts _held;
    private Counts _neutral;

    public Counts Held => _held;
    public Counts Neutral => _neutral;

    // 집계는 actor 수명 동안 누적합니다. 아직 관측되지 않은 틱은 이후 사본이
    // 도착할 수 있도록 1초 요약 창을 넘겨서 보존합니다.
    public void ObserveFallback(
        uint inputTick, HostInputResolutionSource source, long resolvedAt, bool previouslyObserved)
    {
        bool held = source == HostInputResolutionSource.HeldFallback;
        ref Counts counts = ref (held ? ref _held : ref _neutral);
        counts.Total++;
        if (previouslyObserved)
        {
            counts.PreviouslyObserved++;
            return;
        }

        _pending.Add(inputTick, (held, resolvedAt));
        counts.NotObserved++;
    }

    public void ObserveArrival(uint inputTick, long receivedAt)
    {
        if (!_pending.Remove(inputTick, out var observation)) return;

        ref Counts counts = ref (observation.Held ? ref _held : ref _neutral);
        counts.NotObserved--;
        if (receivedAt <= 0 || observation.ResolvedAt <= 0 || receivedAt == observation.ResolvedAt)
            counts.UnknownTiming++;
        else if (receivedAt < observation.ResolvedAt)
            counts.QueuedBeforeResolve++;
        else
            counts.Late++;
    }
}
