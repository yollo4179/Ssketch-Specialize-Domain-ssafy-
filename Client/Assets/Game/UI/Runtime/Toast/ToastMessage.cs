/// <summary>
/// 토스트 한 건입니다. <see cref="ToastQueue"/>가 보관하고 표시 계층이 읽어 갑니다.
///
/// <see cref="MergeKey"/>가 같은 메시지는 줄을 새로 만들지 않고 하나로 합칩니다
/// (CLI-009 "다중 침입 경보를 순차 표시하기 위한 Toast Queue와 메시지 병합").
/// 밤 페이즈에는 같은 집에 침입 경보가 연달아 뜰 수 있는데, 그때 화면을 같은 문장으로
/// 도배하는 대신 "(2회)"로 묶어 보여 주기 위한 것입니다.
/// </summary>
public sealed class ToastMessage
{
    public ToastMessage(string mergeKey, string text, float durationSeconds)
    {
        MergeKey = mergeKey;
        Text = text;
        DurationSeconds = durationSeconds;
        RepeatCount = 1;
    }

    /// <summary>병합 기준입니다. 비어 있으면 병합하지 않고 항상 새 줄로 쌓입니다.</summary>
    public string MergeKey { get; }

    /// <summary>화면에 그대로 나가는 문장입니다. 병합될 때 최신 문장으로 갱신됩니다.</summary>
    public string Text { get; private set; }

    public float DurationSeconds { get; private set; }

    /// <summary>같은 <see cref="MergeKey"/>로 몇 번 들어왔는지입니다. 1이면 표시하지 않습니다.</summary>
    public int RepeatCount { get; private set; }

    /// <summary>표시가 시작된 시각입니다. 대기 중이면 음수입니다.</summary>
    public float StartedAt { get; private set; } = -1f;

    public bool IsShowing => StartedAt >= 0f;

    /// <summary>병합된 반복 횟수까지 붙인 최종 표시 문장입니다.</summary>
    public string DisplayText =>
        RepeatCount > 1 ? Text + "  (" + RepeatCount + "회)" : Text;

    internal void Merge(string text, float durationSeconds)
    {
        Text = text;
        RepeatCount++;

        // 표시 시간은 둘 중 긴 쪽을 씁니다. 짧은 알림이 뒤에 들어왔다고 해서 이미
        // 읽는 중인 긴 알림을 먼저 지워 버리면 안 됩니다.
        if (durationSeconds > DurationSeconds)
        {
            DurationSeconds = durationSeconds;
        }
    }

    /// <summary>표시 중에 같은 알림이 또 들어오면 남은 시간을 다시 채웁니다.</summary>
    internal void RefreshStart(float now)
    {
        StartedAt = now;
    }

    internal void Start(float now)
    {
        StartedAt = now;
    }

    internal bool HasExpired(float now) =>
        IsShowing && now - StartedAt >= DurationSeconds;
}
