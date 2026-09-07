/// <summary>
/// QTE가 무엇을 여는 것인지입니다. 제한 시간과 연속 횟수가 여기서 갈립니다
/// (<see cref="SecurityRules"/>).
///
/// 세 용도가 같은 <see cref="QteSession"/>을 쓰는 이유는, 규칙이 "제한 시간 안에 주어진
/// 키를 순서대로, 틀리면 처음부터"로 셋 다 동일하고 파라미터만 다르기 때문입니다.
/// 용도마다 상태기계를 따로 만들면 세 벌을 나란히 고쳐야 합니다.
/// </summary>
public enum eQtePurpose : byte
{
    /// <summary>CHS-016 — C등급 방어 아이템.</summary>
    Padlock = 0,

    /// <summary>CHS-017 — B등급 방어 아이템.</summary>
    Doorlock = 1,

    /// <summary>PEN-007 — 구치소 탈옥. 3회 연속.</summary>
    Jailbreak = 2
}
