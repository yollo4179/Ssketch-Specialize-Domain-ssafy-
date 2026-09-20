/// <summary>
/// 화면에 보이는 페이즈 세 단계입니다. <b>이름과 기획 용어가 다릅니다</b> — 여기서
/// 헷갈리는 사람이 많으니 표를 먼저 보십시오.
///
/// <list type="table">
///   <listheader><term>이 enum</term><description>기획 용어 / 하는 일</description></listheader>
///   <item><term>Day</term><description>점심 — 주제를 받아 그림을 그린다</description></item>
///   <item><term>Night</term><description>저녁 — 남의 집에서 그림을 훔치고 방해한다</description></item>
///   <item><term>Morning</term><description>아침 — 익명 그림을 서로 평가한다</description></item>
/// </list>
///
/// 서버(<c>GameLoopPhase</c>)와 와이어 계약(<c>DrawingSessionPhase</c>)은 여섯 단계라
/// 1:1로 대응하지 않습니다. 접는 규칙은 <see cref="MatchPhaseMap.ToGamePhase"/>가
/// 소유합니다 — 특히 서버의 <c>Dawn</c>과 <c>EvaluationResult</c>가 둘 다 Morning입니다.
///
/// <b>각 페이즈의 길이를 바꾸려면</b> 여기가 아니라 세 곳 중 하나입니다.
/// <c>Client/Docs/Project/Dev/PHASE_TIMING.md</c>를 보십시오.
/// </summary>
public enum GamePhase
{
    /// <summary>점심 — 그리기.</summary>
    Day,

    /// <summary>저녁 — 훔치기·방해.</summary>
    Night,

    /// <summary>아침 — 상호 평가.</summary>
    Morning
}
