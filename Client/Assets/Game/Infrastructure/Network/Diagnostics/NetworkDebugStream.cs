using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

public sealed class NetworkDebugStream : INetworkDebugStream
{
    private enum NotificationKind { Added, Updated, Cleared }
    private readonly struct Notification
    {
        public Notification(NotificationKind kind, NetworkDebugRecord record)
        { Kind = kind; Record = record; }
        public NotificationKind Kind { get; }
        public NetworkDebugRecord Record { get; }
    }

    private readonly object _gate = new object();
    private readonly List<NetworkDebugRecord> _records;
    private readonly ConcurrentQueue<Notification> _notifications = new ConcurrentQueue<Notification>();
    private readonly int _capacity;
    private readonly NetworkDebugCategorizer _categorizer = new NetworkDebugCategorizer();
    private readonly NetworkDebugPayloadFormatter _formatter = new NetworkDebugPayloadFormatter();
    private long _nextRecordId;
    private volatile bool _isCaptureEnabled;
    private volatile bool _isPaused;
    private volatile bool _isHighFrequencyCaptureEnabled;
    private volatile bool _isPlayerInputBatchDetailCaptureEnabled;
    private int _highFrequencySampleCounter;

    public NetworkDebugStream(int capacity = 2000)
    {
        if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
        _capacity = capacity;
        _records = new List<NetworkDebugRecord>(capacity);
        IsCaptureEnabled = true;
    }

    public bool IsCaptureEnabled { get => _isCaptureEnabled; set => _isCaptureEnabled = value; }
    public bool IsPaused { get => _isPaused; set => _isPaused = value; }

    /// <summary>
    /// 30Hz 이동 패킷(<see cref="NetworkDebugDomain.PlayerMovement"/>)을 기록할지입니다.
    /// <b>기본은 꺼짐</b>입니다.
    /// </summary>
    /// <remarks>
    /// 6인 방이면 초당 최소 200건이 들어옵니다. 링버퍼는 가득 차면 오래된 것부터
    /// 버리므로, 켜 두면 로그인·방 패킷이 몇 초 만에 전부 밀려나 정작 디버깅하려던
    /// 기록이 사라집니다. 이동 자체를 들여다볼 때만 켜고,
    /// <see cref="HighFrequencySampleInterval"/>로 솎아 냅니다.
    /// </remarks>
    public bool IsHighFrequencyCaptureEnabled
    {
        get => _isHighFrequencyCaptureEnabled;
        set => _isHighFrequencyCaptureEnabled = value;
    }

    /// <summary>
    /// 정상 수신된 2001 입력 batch의 상세 payload를 기록할지입니다.
    /// 일반 고빈도 캡처와 분리해, 이 값을 켰을 때는 해당 필터로 다시 차단하지 않습니다.
    /// </summary>
    public bool IsPlayerInputBatchDetailCaptureEnabled
    {
        get => _isPlayerInputBatchDetailCaptureEnabled;
        set => _isPlayerInputBatchDetailCaptureEnabled = value;
    }

    /// <summary>
    /// 고빈도 기록을 켰을 때 몇 건 중 하나를 남길지입니다. 1이면 전부 남깁니다.
    /// 기본 30은 30Hz 기준으로 초당 약 1건입니다.
    /// </summary>
    public int HighFrequencySampleInterval { get; set; } = 30;
    public int Count { get { lock (_gate) return _records.Count; } }
    public event Action<NetworkDebugRecord> RecordAdded;
    public event Action<NetworkDebugRecord> RecordUpdated;
    public event Action RecordsCleared;

    public NetworkDebugRecord Add(NetworkDebugDirection direction,
        NetworkDebugTransport transport, PacketId packetId,
        uint sequence, byte[] payload, object message, NetworkDebugRecordStatus status,
        string errorMessage = null, DateTimeOffset? timestamp = null)
    {
        if (!IsCaptureEnabled) return null;
        NetworkDebugDomain domain = _categorizer.GetDomain(packetId);
        if (!ShouldCaptureRecord(packetId, status, domain)) return null;
        string detail = _formatter.Format(message, 8000);
        string summary = detail.Length <= 240 ? detail : detail.Substring(0, 239) + "…";
        NetworkDebugRecord record = new NetworkDebugRecord(
            System.Threading.Interlocked.Increment(ref _nextRecordId),
            timestamp ?? DateTimeOffset.Now, direction, transport,
            domain, packetId, sequence,
            payload?.Length ?? 0, message?.GetType().Name ?? string.Empty,
            summary, detail, string.Empty, status, SanitizeError(errorMessage));
        lock (_gate)
        {
            if (_records.Count == _capacity) _records.RemoveAt(0);
            _records.Add(record);
        }
        _notifications.Enqueue(new Notification(NotificationKind.Added, record));
        return record;
    }

    public void UpdateStatus(long recordId, NetworkDebugRecordStatus status, string errorMessage = null)
    {
        NetworkDebugRecord updated = null;
        lock (_gate)
        {
            int index = _records.FindIndex(record => record.RecordId == recordId);
            if (index < 0) return;
            updated = _records[index].WithStatus(status, SanitizeError(errorMessage));
            _records[index] = updated;
        }
        _notifications.Enqueue(new Notification(NotificationKind.Updated, updated));
    }

    public IReadOnlyList<NetworkDebugRecord> GetSnapshot()
    { lock (_gate) return _records.ToArray(); }

    public void Clear()
    {
        lock (_gate) _records.Clear();
        while (_notifications.TryDequeue(out _)) { }
        _notifications.Enqueue(new Notification(NotificationKind.Cleared, null));
    }

    public void PumpNotifications(int maxNotificationsPerFrame = 200)
    {
        if (maxNotificationsPerFrame < 1) throw new ArgumentOutOfRangeException(nameof(maxNotificationsPerFrame));
        for (int i = 0; i < maxNotificationsPerFrame && _notifications.TryDequeue(out Notification item); i++)
        {
            if (IsPaused && item.Kind != NotificationKind.Cleared) continue;
            if (item.Kind == NotificationKind.Added) RecordAdded?.Invoke(item.Record);
            else if (item.Kind == NotificationKind.Updated) RecordUpdated?.Invoke(item.Record);
            else RecordsCleared?.Invoke();
        }
    }

    /// <summary>
    /// 고빈도 도메인을 솎아 냅니다. 다른 도메인은 항상 통과합니다.
    ///
    /// 카운터는 도메인별이 아니라 하나만 씁니다. 정상 2001은 전용 opt-in 정책으로
    /// 먼저 결정되므로 이 일반 샘플 카운터에는 들어오지 않습니다.
    /// </summary>
    private bool ShouldCaptureRecord(
        PacketId packetId,
        NetworkDebugRecordStatus status,
        NetworkDebugDomain domain)
    {
        if (packetId == PacketId.PlayerInputBatchNotification)
        {
            // 정상 2001은 전용 opt-in만 따릅니다. 실패 상태는 전용 opt-in과
            // 일반 고빈도 샘플링에 관계없이 남기되, 전역 캡처 OFF는 위에서 유지합니다.
            return status != NetworkDebugRecordStatus.Received ||
                   IsPlayerInputBatchDetailCaptureEnabled;
        }

        return ShouldCaptureHighFrequencyDomain(domain);
    }

    private bool ShouldCaptureHighFrequencyDomain(NetworkDebugDomain domain)
    {
        if (domain != NetworkDebugDomain.PlayerMovement) return true;
        if (!_isHighFrequencyCaptureEnabled) return false;

        int interval = HighFrequencySampleInterval;
        if (interval <= 1) return true;

        // 부호가 뒤집혀도 나머지 연산이 깨지지 않도록 양수로 접어 둔다.
        int ticket = System.Threading.Interlocked.Increment(ref _highFrequencySampleCounter);
        return (ticket & int.MaxValue) % interval == 0;
    }

    private static string SanitizeError(string error)
    {
        if (string.IsNullOrEmpty(error)) return string.Empty;
        return error.Length <= 500 ? error : error.Substring(0, 499) + "…";
    }
}
