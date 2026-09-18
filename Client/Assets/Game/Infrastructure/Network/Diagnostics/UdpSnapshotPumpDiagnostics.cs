using System;
using System.Globalization;

/// <summary>
/// UDP 월드 snapshot이 소켓에서 수신된 뒤 Unity 메인 스레드에서 처리될 때까지의 지연을
/// 짧은 구간으로 집계합니다.
/// </summary>
/// <remarks>
/// 실제 수신 시각은 백그라운드 수신 콜백에서 찍히고, Pump 시각은 Unity 메인 스레드에서
/// 찍힙니다. 둘을 분리해야 네트워크 지터와 프레임 정체를 구별할 수 있습니다.
/// </remarks>
public sealed class UdpSnapshotPumpDiagnostics
{
    public const float ReportingIntervalSeconds = 1f;
    private const int MaximumStoredSamples = 64;

    private readonly float[] _socketIntervalsMilliseconds = new float[MaximumStoredSamples];
    private readonly float[] _pumpIntervalsMilliseconds = new float[MaximumStoredSamples];
    private readonly float[] _queueDelaysMilliseconds = new float[MaximumStoredSamples];

    private float _windowStartedAt;
    private int _windowStartedFrame;
    private bool _hasLastSocketReceivedAt;
    private DateTimeOffset _lastSocketReceivedAt;
    private bool _hasLastPumpedAt;
    private float _lastPumpedAt;

    private int _packets;
    private int _socketIntervalSamples;
    private int _storedSocketIntervalSamples;
    private float _socketIntervalTotalMilliseconds;
    private float _socketIntervalMaximumMilliseconds;
    private int _pumpIntervalSamples;
    private int _storedPumpIntervalSamples;
    private float _pumpIntervalTotalMilliseconds;
    private float _pumpIntervalMaximumMilliseconds;
    private int _storedQueueDelaySamples;
    private float _queueDelayTotalMilliseconds;
    private float _queueDelayMaximumMilliseconds;
    private int _samePumpPackets;
    private int _maximumPumpBatch;
    private int _maximumQueueDepth;
    private float _maximumFrameMilliseconds;

    public UdpSnapshotPumpDiagnostics(float startedAt, int startedFrame)
    {
        _windowStartedAt = startedAt;
        _windowStartedFrame = startedFrame;
    }

    public void ObserveSnapshot(
        DateTimeOffset socketReceivedAt,
        DateTimeOffset pumpedAt,
        float pumpedAtSeconds)
    {
        _packets++;

        if (_hasLastSocketReceivedAt)
        {
            float interval = ClampMilliseconds(socketReceivedAt - _lastSocketReceivedAt);
            _socketIntervalSamples++;
            _socketIntervalTotalMilliseconds += interval;
            if (interval > _socketIntervalMaximumMilliseconds)
                _socketIntervalMaximumMilliseconds = interval;
            Store(_socketIntervalsMilliseconds, ref _storedSocketIntervalSamples, interval);
        }

        if (_hasLastPumpedAt)
        {
            float interval = Math.Max(0f, (pumpedAtSeconds - _lastPumpedAt) * 1000f);
            _pumpIntervalSamples++;
            _pumpIntervalTotalMilliseconds += interval;
            if (interval > _pumpIntervalMaximumMilliseconds)
                _pumpIntervalMaximumMilliseconds = interval;
            Store(_pumpIntervalsMilliseconds, ref _storedPumpIntervalSamples, interval);
        }

        float queueDelay = ClampMilliseconds(pumpedAt - socketReceivedAt);
        _queueDelayTotalMilliseconds += queueDelay;
        if (queueDelay > _queueDelayMaximumMilliseconds)
            _queueDelayMaximumMilliseconds = queueDelay;
        Store(_queueDelaysMilliseconds, ref _storedQueueDelaySamples, queueDelay);

        _lastSocketReceivedAt = socketReceivedAt;
        _hasLastSocketReceivedAt = true;
        _lastPumpedAt = pumpedAtSeconds;
        _hasLastPumpedAt = true;
    }

    public void ObservePump(
        int snapshotPackets,
        int queueDepthAtStart,
        float frameMilliseconds)
    {
        if (snapshotPackets <= 0) return;

        if (snapshotPackets > 1) _samePumpPackets += snapshotPackets - 1;
        if (snapshotPackets > _maximumPumpBatch) _maximumPumpBatch = snapshotPackets;
        if (queueDepthAtStart > _maximumQueueDepth) _maximumQueueDepth = queueDepthAtStart;
        if (frameMilliseconds > _maximumFrameMilliseconds)
            _maximumFrameMilliseconds = frameMilliseconds;
    }

    public bool TryFlush(float now, int frame, out UdpSnapshotPumpMetrics metrics)
    {
        float duration = now - _windowStartedAt;
        if (duration < ReportingIntervalSeconds)
        {
            metrics = default;
            return false;
        }

        if (_packets == 0)
        {
            ResetWindow(now, frame);
            metrics = default;
            return false;
        }

        metrics = new UdpSnapshotPumpMetrics(
            duration,
            Math.Max(0, frame - _windowStartedFrame),
            _packets,
            Average(_socketIntervalTotalMilliseconds, _socketIntervalSamples),
            Percentile95(_socketIntervalsMilliseconds, _storedSocketIntervalSamples),
            _socketIntervalSamples > 0 ? _socketIntervalMaximumMilliseconds : -1f,
            Average(_pumpIntervalTotalMilliseconds, _pumpIntervalSamples),
            Percentile95(_pumpIntervalsMilliseconds, _storedPumpIntervalSamples),
            _pumpIntervalSamples > 0 ? _pumpIntervalMaximumMilliseconds : -1f,
            _packets > 0 ? _queueDelayTotalMilliseconds / _packets : -1f,
            Percentile95(_queueDelaysMilliseconds, _storedQueueDelaySamples),
            _packets > 0 ? _queueDelayMaximumMilliseconds : -1f,
            _samePumpPackets,
            _maximumPumpBatch,
            _maximumQueueDepth,
            _maximumFrameMilliseconds);

        ResetWindow(now, frame);
        return true;
    }

    private void ResetWindow(float now, int frame)
    {
        _windowStartedAt = now;
        _windowStartedFrame = frame;
        _packets = 0;
        _socketIntervalSamples = 0;
        _storedSocketIntervalSamples = 0;
        _socketIntervalTotalMilliseconds = 0f;
        _socketIntervalMaximumMilliseconds = 0f;
        _pumpIntervalSamples = 0;
        _storedPumpIntervalSamples = 0;
        _pumpIntervalTotalMilliseconds = 0f;
        _pumpIntervalMaximumMilliseconds = 0f;
        _storedQueueDelaySamples = 0;
        _queueDelayTotalMilliseconds = 0f;
        _queueDelayMaximumMilliseconds = 0f;
        _samePumpPackets = 0;
        _maximumPumpBatch = 0;
        _maximumQueueDepth = 0;
        _maximumFrameMilliseconds = 0f;
    }

    private static void Store(float[] samples, ref int count, float value)
    {
        if (count >= samples.Length) return;
        samples[count++] = value;
    }

    private static float Average(float total, int count) => count > 0 ? total / count : -1f;

    private static float Percentile95(float[] samples, int count)
    {
        if (count == 0) return -1f;
        Array.Sort(samples, 0, count);
        int index = (int)Math.Ceiling(count * 0.95f) - 1;
        if (index < 0) index = 0;
        if (index >= count) index = count - 1;
        return samples[index];
    }

    private static float ClampMilliseconds(TimeSpan duration)
    {
        double milliseconds = duration.TotalMilliseconds;
        if (milliseconds <= 0d) return 0f;
        return milliseconds >= float.MaxValue ? float.MaxValue : (float)milliseconds;
    }
}

public readonly struct UdpSnapshotPumpMetrics
{
    public UdpSnapshotPumpMetrics(
        float durationSeconds,
        int frames,
        int packets,
        float socketIntervalAverageMilliseconds,
        float socketIntervalP95Milliseconds,
        float socketIntervalMaximumMilliseconds,
        float pumpIntervalAverageMilliseconds,
        float pumpIntervalP95Milliseconds,
        float pumpIntervalMaximumMilliseconds,
        float queueDelayAverageMilliseconds,
        float queueDelayP95Milliseconds,
        float queueDelayMaximumMilliseconds,
        int samePumpPackets,
        int maximumPumpBatch,
        int maximumQueueDepth,
        float maximumFrameMilliseconds)
    {
        DurationSeconds = durationSeconds;
        Frames = frames;
        Packets = packets;
        SocketIntervalAverageMilliseconds = socketIntervalAverageMilliseconds;
        SocketIntervalP95Milliseconds = socketIntervalP95Milliseconds;
        SocketIntervalMaximumMilliseconds = socketIntervalMaximumMilliseconds;
        PumpIntervalAverageMilliseconds = pumpIntervalAverageMilliseconds;
        PumpIntervalP95Milliseconds = pumpIntervalP95Milliseconds;
        PumpIntervalMaximumMilliseconds = pumpIntervalMaximumMilliseconds;
        QueueDelayAverageMilliseconds = queueDelayAverageMilliseconds;
        QueueDelayP95Milliseconds = queueDelayP95Milliseconds;
        QueueDelayMaximumMilliseconds = queueDelayMaximumMilliseconds;
        SamePumpPackets = samePumpPackets;
        MaximumPumpBatch = maximumPumpBatch;
        MaximumQueueDepth = maximumQueueDepth;
        MaximumFrameMilliseconds = maximumFrameMilliseconds;
    }

    public float DurationSeconds { get; }
    public int Frames { get; }
    public int Packets { get; }
    public float SocketIntervalAverageMilliseconds { get; }
    public float SocketIntervalP95Milliseconds { get; }
    public float SocketIntervalMaximumMilliseconds { get; }
    public float PumpIntervalAverageMilliseconds { get; }
    public float PumpIntervalP95Milliseconds { get; }
    public float PumpIntervalMaximumMilliseconds { get; }
    public float QueueDelayAverageMilliseconds { get; }
    public float QueueDelayP95Milliseconds { get; }
    public float QueueDelayMaximumMilliseconds { get; }
    public int SamePumpPackets { get; }
    public int MaximumPumpBatch { get; }
    public int MaximumQueueDepth { get; }
    public float MaximumFrameMilliseconds { get; }

    public string ToLogLine(float now, int frame, bool focused)
    {
        float fps = DurationSeconds > 0f ? Frames / DurationSeconds : 0f;
        return string.Format(
            CultureInfo.InvariantCulture,
            "[rubber-banding][udp-pump] time={0:F3} frame={1} focused={2} " +
            "windowMs={3:F1} fps={4:F1} packets={5} " +
            "socketAvgMs={6:F1} socketP95Ms={7:F1} socketMaxMs={8:F1} " +
            "pumpAvgMs={9:F1} pumpP95Ms={10:F1} pumpMaxMs={11:F1} " +
            "queueDelayAvgMs={12:F1} queueDelayP95Ms={13:F1} queueDelayMaxMs={14:F1} " +
            "samePump={15} pumpBatchMax={16} queueDepthMax={17} frameMaxMs={18:F1}",
            now,
            frame,
            focused ? 1 : 0,
            DurationSeconds * 1000f,
            fps,
            Packets,
            SocketIntervalAverageMilliseconds,
            SocketIntervalP95Milliseconds,
            SocketIntervalMaximumMilliseconds,
            PumpIntervalAverageMilliseconds,
            PumpIntervalP95Milliseconds,
            PumpIntervalMaximumMilliseconds,
            QueueDelayAverageMilliseconds,
            QueueDelayP95Milliseconds,
            QueueDelayMaximumMilliseconds,
            SamePumpPackets,
            MaximumPumpBatch,
            MaximumQueueDepth,
            MaximumFrameMilliseconds);
    }
}
