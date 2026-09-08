using UnityEngine;

/// <summary>
/// 침입 경보/검거 알림을 띄우는 진입점입니다.
///
/// 예전에는 이 클래스가 문자열 하나를 들고 OnGUI로 직접 그렸습니다. 그래서 경보가
/// 연달아 발생하면 뒤엣것이 앞엣것을 덮어써, 밤에 침입이 두 번 겹치면 첫 경보를 읽기도
/// 전에 사라졌습니다(요구사항 명세 CLI-009가 지적한 유실입니다).
///
/// 지금은 큐잉·병합·표시를 <see cref="ToastQueue"/>와 <see cref="ToastPresenter"/>가
/// 맡고, 이 클래스는 "경보 문구를 만들어 큐에 넣는" 역할만 합니다.
/// </summary>
public static class AlarmToast
{
    public const float DefaultDurationSeconds = 3.5f;

    /// <summary>병합 없이 한 줄로 띄웁니다. 기존 호출부와 호환되는 형태입니다.</summary>
    public static void Show(string text, float durationSeconds = DefaultDurationSeconds)
    {
        Show(null, text, durationSeconds);
    }

    /// <summary>
    /// <paramref name="mergeKey"/>가 같은 경보는 새 줄을 만들지 않고 하나로 합쳐
    /// "(2회)"처럼 표시합니다. 같은 집에 대한 침입 경보처럼 반복될 수 있는 알림에 씁니다.
    /// </summary>
    public static void Show(
        string mergeKey,
        string text,
        float durationSeconds = DefaultDurationSeconds)
    {
        ToastPresenter.Ensure();
        ToastPresenter.Queue.Enqueue(mergeKey, text, durationSeconds, Time.time);
    }

    /// <summary>페이즈 전환 등에서 남은 경보를 지웁니다.</summary>
    public static void Clear()
    {
        ToastPresenter.Queue.Clear();
    }
}
