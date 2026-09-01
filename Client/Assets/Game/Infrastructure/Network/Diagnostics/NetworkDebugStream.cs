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

    public NetworkDebugStream(int capacity = 2000)
    {
        if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
        _capacity = capacity;
        _records = new List<NetworkDebugRecord>(capacity);
        IsCaptureEnabled = true;
    }

    public bool IsCaptureEnabled { get => _isCaptureEnabled; set => _isCaptureEnabled = value; }
    public bool IsPaused { get => _isPaused; set => _isPaused = value; }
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
        string detail = _formatter.Format(message, 8000);
        string summary = detail.Length <= 240 ? detail : detail.Substring(0, 239) + "…";
        NetworkDebugRecord record = new NetworkDebugRecord(
            System.Threading.Interlocked.Increment(ref _nextRecordId),
            timestamp ?? DateTimeOffset.Now, direction, transport,
            _categorizer.GetDomain(packetId), packetId, sequence,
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

    private static string SanitizeError(string error)
    {
        if (string.IsNullOrEmpty(error)) return string.Empty;
        return error.Length <= 500 ? error : error.Substring(0, 499) + "…";
    }
}
