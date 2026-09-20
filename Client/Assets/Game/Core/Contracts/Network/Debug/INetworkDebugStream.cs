using System;
using System.Collections.Generic;

public interface INetworkDebugStream
{
    bool IsCaptureEnabled { get; set; }
    bool IsPaused { get; set; }

    /// <summary>
    /// 30Hz 이동 패킷을 기록할지입니다. 기본은 꺼짐이며, 켜면
    /// <see cref="HighFrequencySampleInterval"/>건마다 하나만 남습니다.
    /// </summary>
    bool IsHighFrequencyCaptureEnabled { get; set; }

    /// <summary>
    /// 정상 수신된 2001 입력 batch의 상세 payload를 기록할지입니다. 기본은 꺼짐입니다.
    /// 역직렬화 실패 같은 오류 기록과는 별개입니다.
    /// </summary>
    bool IsPlayerInputBatchDetailCaptureEnabled { get; set; }

    /// <summary>고빈도 기록 표본 간격입니다. 1이면 전부 남깁니다.</summary>
    int HighFrequencySampleInterval { get; set; }
    int Count { get; }
    event Action<NetworkDebugRecord> RecordAdded;
    event Action<NetworkDebugRecord> RecordUpdated;
    event Action RecordsCleared;
    IReadOnlyList<NetworkDebugRecord> GetSnapshot();
    void Clear();
    void PumpNotifications(int maxNotificationsPerFrame = 200);
}
