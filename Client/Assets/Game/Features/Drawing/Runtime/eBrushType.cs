/// <summary>
/// 완전판 §2.1이 정한 브러쉬 3종입니다(Passpartout과 동일 구성).
/// </summary>
public enum eBrushType
{
    /// <summary>일반 붓 — 커서를 그대로 따라갑니다.</summary>
    Normal = 0,

    /// <summary>스프레이 — 경로 주변에 알갱이를 흩뿌립니다.</summary>
    Spray = 1,

    /// <summary>스테디 펜 — 도구가 커서를 천천히 따라와 매끄러운 선을 만듭니다.
    /// 조작 실력과 그림 실력을 분리하는 것이 목적입니다.</summary>
    SteadyPen = 2,
}
