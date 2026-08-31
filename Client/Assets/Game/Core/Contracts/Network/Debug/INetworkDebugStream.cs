using System;
using System.Collections.Generic;

public interface INetworkDebugStream
{
    bool IsCaptureEnabled { get; set; }
    bool IsPaused { get; set; }
    int Count { get; }
    event Action<NetworkDebugRecord> RecordAdded;
    event Action<NetworkDebugRecord> RecordUpdated;
    event Action RecordsCleared;
    IReadOnlyList<NetworkDebugRecord> GetSnapshot();
    void Clear();
    void PumpNotifications(int maxNotificationsPerFrame = 200);
}
