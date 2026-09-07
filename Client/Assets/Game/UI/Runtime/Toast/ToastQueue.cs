using System.Collections.Generic;

/// <summary>
/// 토스트를 한 줄씩 순서대로 내보내고, 같은 알림은 하나로 합칩니다 (CLI-009).
///
/// <b>UnityEngine에 의존하지 않습니다.</b> 시간은 전부 호출자가 넘겨 주므로 EditMode
/// 테스트에서 프레임 없이 그대로 돌릴 수 있습니다. 화면에 그리는 일은
/// <see cref="ToastPresenter"/>가 맡습니다.
///
/// 이것이 없던 동안에는 <c>AlarmToast</c>가 문자열 하나를 계속 덮어썼습니다. 밤에
/// 침입 경보가 두 번 이상 겹치면 앞의 경보가 읽히기도 전에 사라졌고, 그래서
/// 요구사항 명세가 "다중 침입 경보가 유실될 수 있음"을 위험으로 적어 두었습니다.
/// </summary>
public sealed class ToastQueue
{
    /// <summary>한 번에 화면에 보이는 줄 수입니다. 이 이상은 대기시킵니다.</summary>
    public const int MaxVisible = 3;

    /// <summary>대기열 상한입니다. 넘치면 <b>가장 오래된 대기 항목</b>을 버립니다 —
    /// 최신 상황이 더 쓸모 있고, 무한히 쌓아 두면 페이즈가 끝난 뒤에도 옛 경보가
    /// 계속 튀어나옵니다.</summary>
    public const int MaxPending = 16;

    private readonly List<ToastMessage> _messages = new List<ToastMessage>();

    /// <summary>표시 중이거나 대기 중인 전체 항목입니다(표시 중이 앞).</summary>
    public IReadOnlyList<ToastMessage> Messages => _messages;

    public int Count => _messages.Count;

    /// <summary>
    /// 토스트를 넣습니다. 같은 <paramref name="mergeKey"/>가 이미 큐에 있으면 새 줄을
    /// 만들지 않고 그 줄에 합칩니다.
    /// </summary>
    /// <param name="mergeKey">병합 기준. 비어 있으면 병합하지 않습니다.</param>
    public void Enqueue(string mergeKey, string text, float durationSeconds, float now)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (durationSeconds <= 0f)
        {
            return;
        }

        ToastMessage existing = FindMergeable(mergeKey);
        if (existing != null)
        {
            existing.Merge(text, durationSeconds);

            // 이미 화면에 떠 있었다면 남은 시간을 다시 채워, 방금 또 일어난 일이
            // 곧바로 사라지지 않게 합니다.
            if (existing.IsShowing)
            {
                existing.RefreshStart(now);
            }

            return;
        }

        _messages.Add(new ToastMessage(mergeKey, text, durationSeconds));
        TrimPending();
        Tick(now);
    }

    /// <summary>만료된 줄을 걷어내고 빈 자리에 대기 중인 줄을 올립니다.</summary>
    public void Tick(float now)
    {
        for (int i = _messages.Count - 1; i >= 0; i--)
        {
            if (_messages[i].HasExpired(now))
            {
                _messages.RemoveAt(i);
            }
        }

        int showing = 0;
        for (int i = 0; i < _messages.Count; i++)
        {
            if (_messages[i].IsShowing)
            {
                showing++;
            }
        }

        for (int i = 0; i < _messages.Count && showing < MaxVisible; i++)
        {
            if (!_messages[i].IsShowing)
            {
                _messages[i].Start(now);
                showing++;
            }
        }
    }

    /// <summary>지금 화면에 보여야 하는 줄만 위에서부터 채워 돌려줍니다.</summary>
    public void CollectVisible(List<ToastMessage> buffer)
    {
        if (buffer == null)
        {
            return;
        }

        buffer.Clear();
        for (int i = 0; i < _messages.Count; i++)
        {
            if (_messages[i].IsShowing)
            {
                buffer.Add(_messages[i]);
            }
        }
    }

    /// <summary>페이즈 전환이나 씬 이탈에서 남은 알림을 지웁니다.</summary>
    public void Clear()
    {
        _messages.Clear();
    }

    private ToastMessage FindMergeable(string mergeKey)
    {
        if (string.IsNullOrEmpty(mergeKey))
        {
            return null;
        }

        for (int i = 0; i < _messages.Count; i++)
        {
            if (_messages[i].MergeKey == mergeKey)
            {
                return _messages[i];
            }
        }

        return null;
    }

    /// <summary>상한을 넘으면 아직 표시되지 않은 것 중 가장 오래된 것부터 버립니다.
    /// 표시 중인 줄은 읽는 중이므로 건드리지 않습니다.</summary>
    private void TrimPending()
    {
        while (_messages.Count > MaxPending)
        {
            int removeAt = -1;
            for (int i = 0; i < _messages.Count; i++)
            {
                if (!_messages[i].IsShowing)
                {
                    removeAt = i;
                    break;
                }
            }

            if (removeAt < 0)
            {
                return;
            }

            _messages.RemoveAt(removeAt);
        }
    }
}
