using NUnit.Framework;

/// <summary>
/// AI 판정은 보관하되 현재 순위 점수에는 넣지 않는 방식을 고정합니다.
///
/// <code>
/// 그림 한 점 = 참가자 사람 점수 평균(0~5)
/// </code>
///
/// 사람 점수는 <b>평균</b>입니다 — 몇 명이 평가했든 한 그림의 값이 같은 자에서 읽히고,
/// "미제출자는 분모에서 제외"(팀 결정 d4)가 성립합니다. 인원수를 곱해 합산하던 방식은
/// 2026-09-21에 되돌렸습니다.
///
/// 여기서 지키는 핵심은 둘입니다.
/// <list type="number">
///   <item><b>AI 판정이 없으면 점수가 사람 점수와 정확히 같다</b> — AI 기능을 꺼도
///         순위가 달라지지 않아야 합니다.</item>
///   <item><b>실패한 판정은 0점으로 기록되지 않는다</b> — 서버가 죽어 점수를 못 받은
///         것과 백지라서 0점인 것은 다른 사건입니다.</item>
/// </list>
/// </summary>
public sealed class AiVerdictScoringTests
{
    private static PaintingReview Review(int autoScore = 4) =>
        new PaintingReview(null, "Rival1", autoScore, targetPlayerIdentifier: 100);

    private static ArtworkVerdict Verdict(int score, bool matched = true) =>
        ArtworkVerdict.Success(score, matched, "고양이", "잘 그렸어요", "gms", 900);

    [Test]
    public void 판정이_없으면_사람_점수와_같다()
    {
        PaintingReview review = Review(autoScore: 4);

        Assert.IsFalse(review.HasAiScore);
        Assert.AreEqual(review.RoundScore, review.CombinedRoundScore,
            "AI 기능이 꺼져 있으면 점수가 달라지면 안 된다");
    }

    [Test]
    public void AI_점수는_보관하지만_사람_점수에_더하지_않는다()
    {
        PaintingReview review = Review();
        review.SubmitLocalReview(4, "괜찮네요");

        Assert.IsTrue(review.ApplyAiVerdict(Verdict(7)));
        Assert.AreEqual(4, review.RoundScore, "사람 점수는 그대로여야 한다");
        Assert.AreEqual(7, review.AiScore);
        Assert.AreEqual(4, review.CombinedRoundScore);
    }

    [Test]
    public void 실패한_판정은_0점으로_기록되지_않는다()
    {
        PaintingReview review = Review(autoScore: 4);
        review.SubmitLocalReview(4, string.Empty);

        Assert.IsFalse(review.ApplyAiVerdict(ArtworkVerdict.Failure("연결 실패")));
        Assert.IsFalse(review.HasAiScore);
        Assert.AreEqual(4, review.CombinedRoundScore,
            "판정에 실패했으면 사람 점수만 남아야 한다");
    }

    [Test]
    public void null_판정도_받지_않는다()
    {
        PaintingReview review = Review();

        Assert.IsFalse(review.ApplyAiVerdict(null));
        Assert.IsFalse(review.HasAiScore);
    }

    [Test]
    public void 상한을_넘는_판정_점수는_잘린다()
    {
        PaintingReview review = Review();

        Assert.IsTrue(review.ApplyAiVerdict(Verdict(99)));
        Assert.AreEqual(PaintingReview.MaximumAiScore, review.AiScore);
    }

    [Test]
    public void 백지_판정_0점은_정상_결과로_기록된다()
    {
        PaintingReview review = Review(autoScore: 0);

        Assert.IsTrue(review.ApplyAiVerdict(
            ArtworkVerdict.Success(0, false, string.Empty, "그림이 비어 있습니다", "gms", 800)));
        Assert.IsTrue(review.HasAiScore, "0점도 판정된 결과다 — 실패와 구분되어야 한다");
        Assert.AreEqual(0, review.AiScore);
        Assert.IsFalse(review.AiMatched);
    }

    [Test]
    public void 판정_내용이_화면에_쓸_수_있게_남는다()
    {
        PaintingReview review = Review();
        review.ApplyAiVerdict(Verdict(8));

        Assert.AreEqual("고양이", review.AiSeen);
        Assert.AreEqual("잘 그렸어요", review.AiComment);
        Assert.AreEqual("gms", review.AiSource);
        Assert.IsTrue(review.AiMatched);
    }
}
