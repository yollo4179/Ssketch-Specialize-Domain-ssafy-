/// <summary>
/// 기절까지의 누적 피격량을 재는 <b>보이지 않는 게이지</b>입니다.
///
/// 기획서 §4.1 "기본적으로는 손발을 통해 상대를 공격하며, <b>일정 횟수 이상 공격에
/// 성공할 경우</b> 대상을 기절시킬 수 있습니다"를 수치로 옮긴 것입니다. 한 대 맞을
/// 때마다 게이지가 차오르고, 가득 차면 기절합니다.
///
/// <b>UnityEngine에 의존하지 않습니다.</b> 시간을 호출자가 넘기므로 EditMode 테스트에서
/// 프레임 없이 누적·감쇠 규칙을 그대로 확인할 수 있습니다.
///
/// 설계에서 중요한 두 가지:
/// <list type="bullet">
///   <item><b>기절이 풀려도 0으로 돌아가지 않고 <see cref="ResetAfterStun"/>(50)에서
///         다시 시작합니다.</b> 0으로 돌리면 기절에서 깨어난 사람을 다시 눕히는 데
///         처음과 똑같은 노력이 들어, 한 번 도망치면 사실상 무적이 됩니다.</item>
///   <item><b>시간이 지나면 서서히 줄어듭니다</b>(초당 1). 줄지 않으면 라운드 내내
///         맞은 것이 전부 쌓여, 후반에는 한 대만 맞아도 기절합니다.</item>
/// </list>
/// </summary>
public sealed class StunGauge
{
    /// <summary>가득 찬 값입니다. 여기 도달하면 기절합니다.</summary>
    public const float Max = 100f;

    /// <summary>기절에서 깨어난 직후의 시작값입니다. 0이 아닙니다.</summary>
    public const float ResetAfterStun = 50f;

    /// <summary>시간이 지나며 줄어드는 속도(초당)입니다.</summary>
    public const float DecayPerSecond = 1f;

    /// <summary>
    /// 맨손 타격의 누적량입니다. 10이므로 <b>10대</b>를 맞아야 기절합니다
    /// (깨어난 직후라면 <see cref="ResetAfterStun"/>에서 시작하므로 5대).
    ///
    /// <b>아직 쓰이지 않습니다</b> — 맨손 공격(<c>PlayerBasicAttackState</c>)은 애니메이션만
    /// 재생하고 명중 판정이 없습니다(CHS-019 미착수). 판정이 붙을 때 이 값을 쓰면 됩니다.
    /// </summary>
    public const float BareHandImpact = 10f;

    /// <summary>현재 누적량입니다. 0 이상 <see cref="Max"/> 이하입니다.</summary>
    public float Value { get; private set; }

    public bool IsFull => Value >= Max;

    /// <summary>0~1로 정규화한 값입니다. 디버그 표시에 씁니다.</summary>
    public float Ratio => Value / Max;

    /// <summary>
    /// 피격량을 더합니다.
    /// </summary>
    /// <returns><b>이번 타격으로</b> 가득 찼으면 true입니다. 이미 가득 차 있던 상태에서
    /// 또 맞은 경우는 false입니다 — 기절 중에 계속 맞는다고 기절이 겹쳐 걸리면
    /// 최대 3초 규칙(기획서 §7.3)을 넘어서게 됩니다.</returns>
    public bool AddImpact(float amount)
    {
        if (amount <= 0f || IsFull)
        {
            return false;
        }

        Value += amount;
        if (Value < Max)
        {
            return false;
        }

        Value = Max;
        return true;
    }

    /// <summary>시간에 따라 줄입니다. 기절 중에는 호출하지 않습니다.</summary>
    public void Decay(float deltaSeconds)
    {
        if (deltaSeconds <= 0f)
        {
            return;
        }

        Value -= DecayPerSecond * deltaSeconds;
        if (Value < 0f)
        {
            Value = 0f;
        }
    }

    /// <summary>기절이 풀렸습니다. 0이 아니라 절반에서 다시 시작합니다.</summary>
    public void OnStunEnded()
    {
        Value = ResetAfterStun;
    }

    /// <summary>라운드 전환 등에서 완전히 비웁니다.</summary>
    public void Clear()
    {
        Value = 0f;
    }
}
