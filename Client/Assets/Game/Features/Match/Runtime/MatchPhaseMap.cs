/// <summary>
/// 표준안 6단계 페이즈를 클라이언트 3단계로 옮깁니다.
/// </summary>
/// <remarks>
/// <para>
/// 표준안은 <c>waiting · drawing · chaos · evaluation · roundresult · gameresult</c>로
/// 여섯 단계, 클라이언트 화면은 <c>Day · Night · Morning</c>으로 세 단계입니다. 팀 결정
/// d3은 <b>"매핑만"</b> — <see cref="GamePhase"/>를 교체하면 <c>DayNightController</c>와
/// UI가 함께 흔들리고, 이번 목표는 "라운드가 넘어가는 것"이라 그 대가를 치를 이유가
/// 없습니다.
/// </para>
/// <para>
/// 매핑이 단순한 표가 아닌 이유는 <b>여섯 값이 셋으로 접히면서 정보가 사라지기</b>
/// 때문입니다. <c>evaluation</c>과 <c>roundresult</c>는 둘 다 아침이지만, 라운드 점수를
/// 정산하는 순간은 <c>roundresult</c>로 넘어갈 때 한 번뿐입니다. 그래서 이 클래스는
/// 페이즈 값만 바꿔 주는 데서 멈추지 않고 <see cref="CommitsRound"/>·
/// <see cref="OpensReview"/>처럼 <b>경계에서 무엇이 일어나야 하는지</b>를 함께
/// 대답합니다. 이 판단이 여기 없으면 호출하는 쪽마다 <c>if (phase == ...)</c>가 하나씩
/// 복사되고, 그 복사본들이 서로 어긋나는 순간 라운드 점수가 두 배가 되거나 빠집니다.
/// </para>
/// </remarks>
public static class MatchPhaseMap
{
    /// <summary>
    /// 화면에 보일 페이즈입니다.
    /// </summary>
    /// <remarks>
    /// <c>waiting</c>이 <see cref="GamePhase.Day"/>인 것은 의도한 선택입니다. 아직 아무
    /// 라운드도 시작하지 않은 대기 상태에서 아침(평가) 화면을 띄우면 평가할 그림이 없는
    /// 리뷰 창이 열립니다. 낮은 "그리기 전"과 모양이 같아 대기 화면으로도 성립합니다 —
    /// 대기 중이라는 사실 자체는 <see cref="IsPlaying"/>로 따로 알립니다.
    /// </remarks>
    public static GamePhase ToGamePhase(DrawingSessionPhase phase)
    {
        switch (phase)
        {
            case DrawingSessionPhase.Chaos:
                return GamePhase.Night;
            case DrawingSessionPhase.Evaluation:
            case DrawingSessionPhase.EvaluationResult:
            case DrawingSessionPhase.GameResult:
                return GamePhase.Morning;
            default:
                return GamePhase.Day;
        }
    }

    /// <summary>라운드가 진행 중입니까. 대기와 최종 결과는 아닙니다.</summary>
    public static bool IsPlaying(DrawingSessionPhase phase) =>
        phase != DrawingSessionPhase.Waiting && phase != DrawingSessionPhase.GameResult;

    /// <summary>이 페이즈에서 이젤에 그릴 수 있습니까 (완전판 §2.1의 낮·밤).</summary>
    public static bool AllowsPainting(DrawingSessionPhase phase) =>
        phase == DrawingSessionPhase.Drawing || phase == DrawingSessionPhase.Chaos;

    /// <summary>
    /// 이 페이즈에서 평가 화면이 열려 있어야 합니까.
    /// </summary>
    /// <remarks>
    /// <c>roundresult</c>는 제외합니다 — 점수가 이미 확정된 뒤라 그때도 평가창이 열려
    /// 있으면 반영되지 않는 표를 계속 넣을 수 있습니다.
    ///
    /// 기절 상태는 여기 관여하지 않습니다 (팀 결정 d11: "평가 페이즈에서는 기절과
    /// 무관하게 평가 가능"). 조작 불능 상태 효과도 마찬가지입니다 — 평가는 이동이
    /// 아니라 화면 입력이고, 기절 중에 평가를 못 하면 맞은 사람이 점수까지 잃습니다.
    /// </remarks>
    public static bool OpensReview(DrawingSessionPhase phase) =>
        phase == DrawingSessionPhase.Evaluation;

    /// <summary>
    /// <paramref name="from"/>에서 <paramref name="to"/>로 넘어갈 때 집 소유권을
    /// 잠가야 합니까 (완전판 §2.1: 밤이 끝나면 도둑질 결과가 굳습니다).
    /// </summary>
    public static bool LocksOwnership(DrawingSessionPhase from, DrawingSessionPhase to) =>
        from == DrawingSessionPhase.Chaos && to != DrawingSessionPhase.Chaos;

    /// <summary>
    /// 낮의 캔버스를 운반 가능한 완성 그림으로 바꿔야 하는 경계입니다.
    /// Chaos에서도 그림 보강은 가능하지만 이젤 원본 편집은 끝났으므로, Drawing을
    /// 벗어나는 순간 한 번만 완성해야 합니다.
    /// </summary>
    public static bool CompletesDrawing(DrawingSessionPhase from, DrawingSessionPhase to) =>
        from == DrawingSessionPhase.Drawing && to != DrawingSessionPhase.Drawing;

    /// <summary>
    /// <paramref name="from"/>에서 <paramref name="to"/>로 넘어갈 때 라운드 점수를
    /// 정산해야 합니까.
    /// </summary>
    /// <remarks>
    /// 평가 결과 표시까지 끝나는 <b>단 한 번</b>입니다. Dawn(evaluation)에서
    /// EvaluateResult로 들어가는 순간은 아직 라운드 종료가 아니며, EvaluateResult를
    /// 벗어나 다음 낮이나 최종 결과로 갈 때 비로소 정산합니다.
    /// </remarks>
    public static bool CommitsRound(DrawingSessionPhase from, DrawingSessionPhase to) =>
        from == DrawingSessionPhase.EvaluationResult && to != DrawingSessionPhase.EvaluationResult;

    /// <summary>새 라운드의 낮이 시작됩니까 (주제 재추첨·준비 상태 초기화 시점).</summary>
    public static bool StartsRound(DrawingSessionPhase from, DrawingSessionPhase to) =>
        to == DrawingSessionPhase.Drawing && from != DrawingSessionPhase.Drawing;

    /// <summary>
    /// 라운드 주제를 뽑을 씨앗입니다. 같은 값이면 어느 클라이언트에서든 같은 주제입니다.
    /// </summary>
    /// <remarks>
    /// 팀 결정 d8("4인이 같은 주제를 봐야함")을 <b>주제용 와이어 필드 없이</b> 만족시키는
    /// 방법입니다. 서버가 게임 시작 때 보내는 <c>matchSeed</c>, 호스트가 페이즈와 함께
    /// 보내는 <c>ruleRevision</c>, 라운드 번호를 섞습니다. 매치 씨앗이 없으면 설정과 라운드가
    /// 같을 때 새 게임에서도 항상 같은 주제가 나옵니다.
    ///
    /// 호스트가 나중에 주제를 명시적으로 싣게 되면 그때 이 함수를 버리면 됩니다.
    /// </remarks>
    public static uint PromptSeed(uint ruleRevision, int roundNumber) =>
        unchecked(ruleRevision * 2654435761u + (uint)roundNumber);

    /// <summary>
    /// 매치마다 다른 공통 씨앗까지 섞어, 참가자 전원은 같은 주제를 보면서 새 게임에서는
    /// 다른 주제 조합을 뽑게 합니다.
    /// </summary>
    public static uint PromptSeed(uint matchSeed, uint ruleRevision, int roundNumber) =>
        unchecked(matchSeed * 2246822519u + PromptSeed(ruleRevision, roundNumber));
}
