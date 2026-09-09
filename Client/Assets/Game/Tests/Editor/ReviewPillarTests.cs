using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 아침 평가 기둥이 그림을 <b>어느 자리에</b> 거는지를 고정합니다.
/// </summary>
/// <remarks>
/// 두 가지가 동시에 성립해야 합니다.
/// <list type="number">
///   <item>넷이 <b>같은 순서</b>를 본다 — 아니면 "북쪽 그림"이 사람마다 다른 작품이 되고,
///     같은 자리에 서서 서로 다른 그림을 평가합니다.</item>
///   <item>라운드마다 <b>순서가 바뀐다</b> — 고정이면 같은 사람의 그림이 매 라운드 같은
///     방향에 서서, 완전판 §3의 익명 평가가 세 라운드 만에 무너집니다.</item>
/// </list>
/// 둘 다 인게임에서는 한 판을 두 클라이언트로 돌려야 보이는 종류라 여기서 잡습니다.
/// </remarks>
public sealed class ReviewPillarTests
{
    /// <summary>씬 오브젝트 없이 만듭니다 — 자리 순서는 <c>Painting</c>을 보지 않습니다.</summary>
    private static PaintingReview Review(ulong identifier, string artist) =>
        new PaintingReview(null, artist, autoScore: 4, targetPlayerIdentifier: identifier);

    private static List<PaintingReview> FourPaintings() => new List<PaintingReview>
    {
        Review(11, "Player"),
        Review(22, "Rival1"),
        Review(33, "Rival2"),
        Review(44, "Rival3"),
    };

    /// <summary>순서를 눈으로 비교할 수 있게 식별자만 뽑습니다.</summary>
    private static string Sequence(IReadOnlyList<PaintingReview> reviews)
    {
        StringBuilder builder = new StringBuilder();
        foreach (PaintingReview review in reviews)
        {
            if (builder.Length > 0) builder.Append('-');
            builder.Append(review.TargetPlayerIdentifier);
        }

        return builder.ToString();
    }

    /// <summary>
    /// <c>MatchDirector.LockOwnership</c>이 만드는 목록은 <c>FindObjectsByType</c> 순서라
    /// 클라이언트마다 다를 수 있습니다. 그 순서가 결과에 새어 나오면 안 됩니다.
    /// </summary>
    [Test]
    public void 들어온_순서가_달라도_같은_씨앗이면_같은_자리다()
    {
        List<PaintingReview> asFound = FourPaintings();

        List<PaintingReview> reversed = FourPaintings();
        reversed.Reverse();

        Assert.AreEqual(
            Sequence(ReviewPillar.OrderSlots(asFound, 12345u)),
            Sequence(ReviewPillar.OrderSlots(reversed, 12345u)));
    }

    /// <summary>
    /// 같은 씨앗이면 몇 번을 불러도 같아야 합니다 — 전역 난수를 썼다면 두 번째 호출부터
    /// 달라집니다.
    /// </summary>
    [Test]
    public void 같은_씨앗을_두_번_불러도_같다()
    {
        uint seed = MatchPhaseMap.PromptSeed(ruleRevision: 7u, roundNumber: 2);

        Assert.AreEqual(
            Sequence(ReviewPillar.OrderSlots(FourPaintings(), seed)),
            Sequence(ReviewPillar.OrderSlots(FourPaintings(), seed)));
    }

    /// <summary>
    /// 익명성의 근거입니다. 세 라운드가 전부 같은 순열이면 방향만 보고 원작자를 맞출 수
    /// 있습니다 — 셋 중 적어도 하나는 달라야 합니다.
    /// </summary>
    [Test]
    public void 라운드가_바뀌면_자리도_바뀐다()
    {
        const uint ruleRevision = 7u;

        string round1 = Sequence(ReviewPillar.OrderSlots(
            FourPaintings(), MatchPhaseMap.PromptSeed(ruleRevision, 1)));
        string round2 = Sequence(ReviewPillar.OrderSlots(
            FourPaintings(), MatchPhaseMap.PromptSeed(ruleRevision, 2)));
        string round3 = Sequence(ReviewPillar.OrderSlots(
            FourPaintings(), MatchPhaseMap.PromptSeed(ruleRevision, 3)));

        Assert.IsFalse(
            round1 == round2 && round2 == round3,
            "세 라운드의 자리 순열이 모두 같습니다: " + round1);
    }

    /// <summary>그림은 한 점도 잃지 않고, 없던 것이 생기지도 않습니다.</summary>
    [Test]
    public void 걸린_그림의_구성은_그대로다()
    {
        List<PaintingReview> ordered = ReviewPillar.OrderSlots(FourPaintings(), 99u);

        Assert.AreEqual(4, ordered.Count);
        CollectionAssert.AreEquivalent(
            new ulong[] { 11, 22, 33, 44 },
            ordered.ConvertAll(review => review.TargetPlayerIdentifier));
    }

    /// <summary>파괴된 그림이 null로 섞여 들어와도 자리 계산이 무너지지 않아야 합니다.</summary>
    [Test]
    public void 빈_항목은_자리를_차지하지_않는다()
    {
        List<PaintingReview> reviews = new List<PaintingReview> { Review(11, "Player"), null };

        Assert.AreEqual(1, ReviewPillar.OrderSlots(reviews, 5u).Count);
        Assert.AreEqual(0, ReviewPillar.OrderSlots(null, 5u).Count);
    }

    /// <summary>
    /// 완전판 §3의 익명 규칙입니다. 자리에 붙는 문구는 "그림 n"뿐이고 원작자는 어디에도
    /// 나오지 않아야 합니다 — <see cref="PaintingReview.ArtistLabel"/>을 이 컴포넌트가
    /// 알고 있기 때문에 실수로 새어 나갈 수 있는 자리입니다.
    /// </summary>
    [Test]
    public void 자리_문구에_원작자가_드러나지_않는다()
    {
        GameObject pillar = new GameObject("PillarForTest");
        try
        {
            ReviewStand stand = ReviewStand.Attach(
                pillar.transform, Vector3.zero, Quaternion.identity,
                Review(22, "Rival1"), slotNumber: 3);

            Assert.AreEqual("그림 3", stand.SlotLabel);
            StringAssert.Contains("그림 3", stand.InteractPromptText);
            Assert.IsFalse(stand.InteractPromptText.Contains("Rival1"));

            stand.Review.SubmitLocalReview(8, "좋다");
            StringAssert.Contains("8", stand.InteractPromptText);
            Assert.IsFalse(stand.InteractPromptText.Contains("Rival1"));
        }
        finally
        {
            Object.DestroyImmediate(pillar);
        }
    }
}
