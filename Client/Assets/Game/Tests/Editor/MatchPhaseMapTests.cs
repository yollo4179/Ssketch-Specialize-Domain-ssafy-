using NUnit.Framework;

/// <summary>
/// 표준안 6단계를 클라이언트 3단계로 접는 규칙과, 그 과정에서 사라지는 정보를 되살리는
/// 경계 판단을 고정합니다 (팀 결정 d3: "매핑만").
/// </summary>
/// <remarks>
/// 이 표가 틀리면 증상이 "라운드 점수가 두 배" 또는 "마지막 라운드 점수 누락"으로
/// 나타납니다 — 인게임에서 한 판을 끝까지 돌려야 보이는 종류라, 여기서 잡습니다.
/// </remarks>
public sealed class MatchPhaseMapTests
{
    [Test]
    public void 여섯_단계가_셋으로_접힌다()
    {
        Assert.AreEqual(GamePhase.Day, MatchPhaseMap.ToGamePhase(DrawingSessionPhase.Drawing));
        Assert.AreEqual(GamePhase.Night, MatchPhaseMap.ToGamePhase(DrawingSessionPhase.Chaos));
        Assert.AreEqual(GamePhase.Morning, MatchPhaseMap.ToGamePhase(DrawingSessionPhase.Evaluation));
        Assert.AreEqual(GamePhase.Morning, MatchPhaseMap.ToGamePhase(DrawingSessionPhase.EvaluationResult));
        Assert.AreEqual(GamePhase.Morning, MatchPhaseMap.ToGamePhase(DrawingSessionPhase.GameResult));
    }

    /// <summary>
    /// 대기는 아침이 아니라 낮입니다. 아침으로 접으면 평가할 그림이 하나도 없는 상태에서
    /// 리뷰 창이 열립니다.
    /// </summary>
    [Test]
    public void 대기는_아침이_아니라_낮이다()
    {
        Assert.AreEqual(GamePhase.Day, MatchPhaseMap.ToGamePhase(DrawingSessionPhase.Waiting));
        Assert.IsFalse(MatchPhaseMap.OpensReview(DrawingSessionPhase.Waiting));
        Assert.IsFalse(MatchPhaseMap.IsPlaying(DrawingSessionPhase.Waiting));
    }

    [Test]
    public void 그리기는_낮과_밤에만_허용된다()
    {
        Assert.IsTrue(MatchPhaseMap.AllowsPainting(DrawingSessionPhase.Drawing));
        Assert.IsTrue(MatchPhaseMap.AllowsPainting(DrawingSessionPhase.Chaos));
        Assert.IsFalse(MatchPhaseMap.AllowsPainting(DrawingSessionPhase.Waiting));
        Assert.IsFalse(MatchPhaseMap.AllowsPainting(DrawingSessionPhase.Evaluation));
        Assert.IsFalse(MatchPhaseMap.AllowsPainting(DrawingSessionPhase.EvaluationResult));
        Assert.IsFalse(MatchPhaseMap.AllowsPainting(DrawingSessionPhase.GameResult));
    }

    /// <summary>
    /// 평가창은 evaluation 동안만 열려 있습니다. roundresult까지 열어 두면 이미 확정된
    /// 점수에 표를 계속 넣을 수 있습니다.
    /// </summary>
    [Test]
    public void 평가창은_evaluation_동안만_열린다()
    {
        Assert.IsTrue(MatchPhaseMap.OpensReview(DrawingSessionPhase.Evaluation));
        Assert.IsFalse(MatchPhaseMap.OpensReview(DrawingSessionPhase.EvaluationResult));
        Assert.IsFalse(MatchPhaseMap.OpensReview(DrawingSessionPhase.GameResult));
    }

    [Test]
    public void 소유권은_밤이_끝날_때_한_번_잠긴다()
    {
        Assert.IsTrue(MatchPhaseMap.LocksOwnership(
            DrawingSessionPhase.Chaos, DrawingSessionPhase.Evaluation));

        // 밤 안에서 같은 페이즈가 다시 오는 것은 경계가 아닙니다.
        Assert.IsFalse(MatchPhaseMap.LocksOwnership(
            DrawingSessionPhase.Chaos, DrawingSessionPhase.Chaos));
        Assert.IsFalse(MatchPhaseMap.LocksOwnership(
            DrawingSessionPhase.Drawing, DrawingSessionPhase.Chaos));
    }

    [Test]
    public void 낮을_벗어날_때_완성_그림을_한_번_만든다()
    {
        Assert.IsTrue(MatchPhaseMap.CompletesDrawing(
            DrawingSessionPhase.Drawing, DrawingSessionPhase.Chaos));
        Assert.IsFalse(MatchPhaseMap.CompletesDrawing(
            DrawingSessionPhase.Drawing, DrawingSessionPhase.Drawing));
        Assert.IsFalse(MatchPhaseMap.CompletesDrawing(
            DrawingSessionPhase.Chaos, DrawingSessionPhase.Evaluation));
    }

    [Test]
    public void 라운드_정산은_평가결과까지_끝날_때_한_번이다()
    {
        Assert.IsFalse(MatchPhaseMap.CommitsRound(
            DrawingSessionPhase.Evaluation, DrawingSessionPhase.EvaluationResult));
        Assert.IsTrue(MatchPhaseMap.CommitsRound(
            DrawingSessionPhase.EvaluationResult, DrawingSessionPhase.Drawing));
        Assert.IsFalse(MatchPhaseMap.CommitsRound(
            DrawingSessionPhase.Evaluation, DrawingSessionPhase.Evaluation));
        Assert.IsFalse(MatchPhaseMap.CommitsRound(
            DrawingSessionPhase.Chaos, DrawingSessionPhase.Evaluation));
    }

    /// <summary>
    /// 마지막 라운드는 EvaluateResult에서 GameResult로 가며, 이 경계에서 마지막 점수를
    /// 빠짐없이 정산해야 합니다.
    /// </summary>
    [Test]
    public void 평가결과에서_최종결과로_가면_정산한다()
    {
        Assert.IsTrue(MatchPhaseMap.CommitsRound(
            DrawingSessionPhase.EvaluationResult, DrawingSessionPhase.GameResult));
    }

    [Test]
    public void 라운드_시작은_낮으로_들어올_때다()
    {
        Assert.IsTrue(MatchPhaseMap.StartsRound(
            DrawingSessionPhase.Waiting, DrawingSessionPhase.Drawing));
        Assert.IsTrue(MatchPhaseMap.StartsRound(
            DrawingSessionPhase.EvaluationResult, DrawingSessionPhase.Drawing));
        Assert.IsFalse(MatchPhaseMap.StartsRound(
            DrawingSessionPhase.Drawing, DrawingSessionPhase.Drawing));
        Assert.IsFalse(MatchPhaseMap.StartsRound(
            DrawingSessionPhase.Drawing, DrawingSessionPhase.Chaos));
    }

    /// <summary>
    /// 한 판을 통째로 돌려, 각 정산이 정확히 한 번씩만 일어나는지 셉니다. 경계 판단이
    /// 하나씩 맞는 것과 순서대로 이어졌을 때 맞는 것은 다른 문제입니다.
    /// </summary>
    [Test]
    public void 세_라운드_한_판에서_정산은_라운드마다_한_번이다()
    {
        DrawingSessionPhase[] timeline =
        {
            DrawingSessionPhase.Waiting,
            DrawingSessionPhase.Drawing, DrawingSessionPhase.Chaos,
            DrawingSessionPhase.Evaluation, DrawingSessionPhase.EvaluationResult,
            DrawingSessionPhase.Drawing, DrawingSessionPhase.Chaos,
            DrawingSessionPhase.Evaluation, DrawingSessionPhase.EvaluationResult,
            DrawingSessionPhase.Drawing, DrawingSessionPhase.Chaos,
            DrawingSessionPhase.Evaluation, DrawingSessionPhase.EvaluationResult,
            DrawingSessionPhase.GameResult
        };

        int commits = 0, starts = 0, locks = 0;
        for (int i = 1; i < timeline.Length; i++)
        {
            if (MatchPhaseMap.CommitsRound(timeline[i - 1], timeline[i])) commits++;
            if (MatchPhaseMap.StartsRound(timeline[i - 1], timeline[i])) starts++;
            if (MatchPhaseMap.LocksOwnership(timeline[i - 1], timeline[i])) locks++;
        }

        Assert.AreEqual(3, commits, "라운드 정산이 라운드 수와 다릅니다.");
        Assert.AreEqual(3, starts, "라운드 시작이 라운드 수와 다릅니다.");
        Assert.AreEqual(3, locks, "소유권 잠금이 라운드 수와 다릅니다.");
    }

    /// <summary>
    /// 주제 씨앗은 라운드마다 달라야 합니다. <c>ruleRevision</c>이 라운드마다 반드시
    /// 바뀐다는 보장이 없어 라운드 번호를 섞는데, 그게 실제로 값을 흔드는지 봅니다.
    /// </summary>
    [Test]
    public void 주제_씨앗은_라운드마다_다르다()
    {
        Assert.AreNotEqual(
            MatchPhaseMap.PromptSeed(0u, 1), MatchPhaseMap.PromptSeed(0u, 2));
        Assert.AreNotEqual(
            MatchPhaseMap.PromptSeed(0u, 2), MatchPhaseMap.PromptSeed(0u, 3));

        // 같은 입력이면 같은 값이어야 넷이 같은 주제를 봅니다.
        Assert.AreEqual(
            MatchPhaseMap.PromptSeed(7u, 2), MatchPhaseMap.PromptSeed(7u, 2));
    }

    [Test]
    public void 주제_씨앗은_매치가_바뀌면_달라진다()
    {
        Assert.AreNotEqual(
            MatchPhaseMap.PromptSeed(100u, 7u, 1),
            MatchPhaseMap.PromptSeed(101u, 7u, 1));

        // 같은 매치 정보라면 어느 클라이언트에서 계산해도 같은 값이어야 합니다.
        Assert.AreEqual(
            MatchPhaseMap.PromptSeed(100u, 7u, 1),
            MatchPhaseMap.PromptSeed(100u, 7u, 1));
    }
}
