using NUnit.Framework;

/// <summary>
/// 평가 점수가 확정되는 방식을 고정합니다 — 팀 결정 d4("제출하지 않을시 평균값에서
/// 제외")와 d5("자기 그림에 점수를 줄 수 있어야 함")가 코드에서 실제로 성립하는지.
/// </summary>
/// <remarks>
/// 이전 구현은 <c>내 점수 + 자동점수 × 3</c>으로 0~40을 냈고, 사람이 한 명뿐이라는
/// 가정 위에 서 있었습니다. 그 가정이 깨진 뒤에도 통과하던 테스트가 없어서 아무도
/// 눈치채지 못했습니다.
/// </remarks>
public sealed class PaintingReviewTests
{
    /// <summary>씬 오브젝트 없이 만듭니다 — 점수 계산은 <c>Painting</c>을 보지 않습니다.</summary>
    private static PaintingReview Review(int autoScore = 4, ulong targetPlayerIdentifier = 100) =>
        new PaintingReview(null, "Rival1", autoScore, targetPlayerIdentifier);

    [Test]
    public void 확정_점수는_제출된_것들의_평균이다()
    {
        PaintingReview review = Review();

        // 네 명이 8·7·6·7을 냈다 → 합 28, 평균 7.
        Assert.IsTrue(review.ApplyConfirmedScore(reviewerCount: 4, scoreTotal: 28, revision: 1));

        Assert.AreEqual(7, review.RoundScore);
        Assert.AreEqual(7f, review.AverageScore, 0.001f);
        Assert.AreEqual(4, review.ReviewerCount);
    }

    /// <summary>
    /// d4의 핵심입니다. 제출하지 않은 사람은 분모에서 빠지므로, 두 명만 낸 그림의
    /// 점수는 "합 ÷ 2"입니다 — 넷으로 나누면 안 냈다는 사실이 감점으로 바뀝니다.
    /// </summary>
    [Test]
    public void 미제출자는_분모에서_빠진다()
    {
        PaintingReview review = Review();

        // 둘만 냈고 둘 다 9점. 넷으로 나누면 4.5로 떨어진다.
        Assert.IsTrue(review.ApplyConfirmedScore(reviewerCount: 2, scoreTotal: 18, revision: 1));

        Assert.AreEqual(9, review.RoundScore, "미제출자를 분모에 넣어 점수가 깎였습니다.");
    }

    [Test]
    public void 아무도_평가하지_않으면_0점이다()
    {
        PaintingReview review = Review(autoScore: 7);

        Assert.IsTrue(review.ApplyConfirmedScore(reviewerCount: 0, scoreTotal: 0, revision: 1));

        Assert.AreEqual(0, review.RoundScore, "확정이 왔는데 자동 점수로 내려갔습니다.");
    }

    /// <summary>
    /// d5는 분모에 자신을 포함한다는 뜻이고, 클라이언트가 따로 할 일은 없습니다 —
    /// 호스트가 세어 보낸 인원에 이미 들어 있습니다. 자가 채점을 막는 코드가 실수로
    /// 들어오면 4인이 낸 그림의 인원이 3으로 보일 것이므로, 그 상황을 고정합니다.
    /// </summary>
    [Test]
    public void 자가_채점은_인원에_그대로_포함된다()
    {
        PaintingReview review = Review();

        Assert.IsTrue(review.ApplyConfirmedScore(reviewerCount: 4, scoreTotal: 40, revision: 1));

        Assert.AreEqual(4, review.ReviewerCount);
        Assert.AreEqual(10, review.RoundScore);
    }

    /// <summary>
    /// 확정이 오기 전에는 자기가 낸 점수를 보여줍니다. 서버가 7011을 처리하지 않는
    /// 동안(안건 2 미결) 화면이 빈 값이 되면 안 됩니다.
    /// </summary>
    [Test]
    public void 확정_전에는_로컬_점수를_보여준다()
    {
        PaintingReview review = Review(autoScore: 3);

        Assert.AreEqual(3, review.RoundScore, "제출 전이면 자동 점수여야 합니다.");

        review.SubmitLocalReview(8, "좋다");

        Assert.AreEqual(8, review.RoundScore);
        Assert.IsTrue(review.HasLocalReview);
        Assert.IsFalse(review.IsLocalReviewSent, "보내기 전인데 전송으로 표시됐습니다.");
    }

    [Test]
    public void 확정이_오면_로컬_점수를_대체한다()
    {
        PaintingReview review = Review();
        review.SubmitLocalReview(10, string.Empty);

        review.ApplyConfirmedScore(reviewerCount: 4, scoreTotal: 20, revision: 1);

        Assert.AreEqual(5, review.RoundScore, "확정보다 로컬 점수가 이겼습니다.");
        Assert.IsTrue(review.IsLocalReviewConfirmed);
    }

    /// <summary>
    /// 늦게 도착한 옛 확정이 최신 점수를 덮으면, 누군가 늦게 제출해 점수가 오른 것이
    /// 되돌아갑니다.
    /// </summary>
    [Test]
    public void 지난_revision_확정은_무시한다()
    {
        PaintingReview review = Review();

        Assert.IsTrue(review.ApplyConfirmedScore(3, 27, revision: 5));
        Assert.AreEqual(9, review.RoundScore);

        Assert.IsFalse(review.ApplyConfirmedScore(1, 1, revision: 4),
            "지난 revision을 반영했습니다.");
        Assert.AreEqual(9, review.RoundScore);

        Assert.IsTrue(review.ApplyConfirmedScore(4, 40, revision: 6));
        Assert.AreEqual(10, review.RoundScore);
    }

    [Test]
    public void 점수는_0에서_10_사이로_묶인다()
    {
        PaintingReview review = Review();

        review.SubmitLocalReview(999, null);
        Assert.AreEqual(PaintingReview.MaximumScore, review.LocalScore);

        review.SubmitLocalReview(-5, null);
        Assert.AreEqual(0, review.LocalScore);
        Assert.AreEqual(string.Empty, review.LocalComment, "null 한줄평이 그대로 남았습니다.");
    }

    /// <summary>
    /// 방 없이 도는 단독 씬의 그림은 그린 사람의 PlayerId가 0입니다. 제출 경로가
    /// 그것으로 조용히 비활성화되므로, 값 자체가 보존돼야 합니다.
    /// </summary>
    [Test]
    public void 등록되지_않은_그림은_PlayerId가_0이다()
    {
        Assert.AreEqual(0UL, new PaintingReview(null, "Player", 0).TargetPlayerIdentifier);
        Assert.AreEqual(77UL, Review(targetPlayerIdentifier: 77).TargetPlayerIdentifier);
    }
}
