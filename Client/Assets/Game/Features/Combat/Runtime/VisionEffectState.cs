/// <summary>
/// 시야 방해 효과의 남은 시간과 세기를 계산합니다 (ITM-014).
///
/// <b>UnityEngine에 의존하지 않습니다.</b> 시간은 호출자가 넘기므로 EditMode 테스트에서
/// 프레임 없이 회복 곡선을 그대로 확인할 수 있습니다. 화면에 그리는 일은
/// <see cref="PlayerVisionEffects"/>가 맡습니다.
///
/// 기획 요구는 "일정 시간 후 자동 회복"입니다. 그래서 두 효과 모두 끝나는 순간 툭
/// 사라지지 않고 마지막 구간에서 서서히 옅어집니다 — 갑자기 시야가 돌아오면 맞은
/// 사람이 무슨 일이 있었는지 알지 못한 채 끝납니다.
///
/// 섬광과 연막은 <b>따로</b> 셉니다. 둘 다 맞았을 때 한쪽이 다른 쪽 타이머를 덮어쓰면
/// 나중에 맞은 약한 효과가 강한 효과를 지워 버립니다.
/// </summary>
public sealed class VisionEffectState
{
    /// <summary>효과가 끝나기 전 옅어지기 시작하는 구간(초)입니다.</summary>
    public const float FadeOutSeconds = 0.6f;

    private float _blindUntil = float.NegativeInfinity;
    private float _blindDuration;

    private float _smokeUntil = float.NegativeInfinity;
    private float _smokeDuration;

    /// <summary>섬광(화면 백화)이 남아 있는지입니다.</summary>
    public bool IsBlinded(float now) => now < _blindUntil;

    /// <summary>연막 안에 있는지입니다.</summary>
    public bool IsInSmoke(float now) => now < _smokeUntil;

    public bool HasAnyEffect(float now) => IsBlinded(now) || IsInSmoke(now);

    /// <summary>
    /// 섬광탄에 맞았습니다.
    ///
    /// 이미 걸려 있는 것보다 짧게 끝나는 효과는 무시합니다. 연달아 맞았을 때 뒤엣것이
    /// 앞엣것을 <b>줄여 버리면</b> 약한 섬광으로 강한 섬광을 지우는 셈이 됩니다.
    /// </summary>
    public void ApplyBlind(float seconds, float now)
    {
        if (seconds <= 0f)
        {
            return;
        }

        float until = now + seconds;
        if (until <= _blindUntil)
        {
            return;
        }

        _blindUntil = until;
        _blindDuration = seconds;
    }

    /// <summary>연막 안에 있는 동안 매 프레임 갱신합니다. 밖으로 나가면 호출이 끊겨
    /// 스스로 옅어집니다 — 구름을 벗어났는데 계속 안 보이면 안 됩니다.</summary>
    public void ApplySmoke(float seconds, float now)
    {
        if (seconds <= 0f)
        {
            return;
        }

        float until = now + seconds;
        if (until <= _smokeUntil)
        {
            return;
        }

        _smokeUntil = until;
        _smokeDuration = seconds;
    }

    /// <summary>섬광 세기입니다(0~1). 끝나갈수록 옅어집니다.</summary>
    public float BlindIntensity(float now) =>
        Intensity(now, _blindUntil, _blindDuration);

    /// <summary>연막 세기입니다(0~1).</summary>
    public float SmokeIntensity(float now) =>
        Intensity(now, _smokeUntil, _smokeDuration);

    /// <summary>기절 회복이나 페이즈 전환에서 즉시 걷어냅니다.</summary>
    public void Clear()
    {
        _blindUntil = float.NegativeInfinity;
        _smokeUntil = float.NegativeInfinity;
        _blindDuration = 0f;
        _smokeDuration = 0f;
    }

    private static float Intensity(float now, float until, float duration)
    {
        float remaining = until - now;
        if (remaining <= 0f)
        {
            return 0f;
        }

        // 지속 시간이 fade 구간보다 짧으면 그 시간 전체에 걸쳐 옅어집니다.
        float fade = duration < FadeOutSeconds ? duration : FadeOutSeconds;
        if (fade <= 0f)
        {
            return 1f;
        }

        return remaining >= fade ? 1f : remaining / fade;
    }
}
