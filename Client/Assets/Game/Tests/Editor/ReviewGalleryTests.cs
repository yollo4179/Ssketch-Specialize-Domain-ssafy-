using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 아침 평가 전시장이 그림을 <b>어느 자리에</b> 거는지를 고정합니다.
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
public sealed class ReviewGalleryTests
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
    public void 들어온_순서가_달라도_같은_자리다()
    {
        List<PaintingReview> asFound = FourPaintings();

        List<PaintingReview> reversed = FourPaintings();
        reversed.Reverse();

        Assert.AreEqual(
            Sequence(ReviewGallery.OrderSlots(asFound)),
            Sequence(ReviewGallery.OrderSlots(reversed)));
    }

    /// <summary>
    /// 몇 번을 불러도 같아야 합니다 — 전역 난수를 썼다면 두 번째 호출부터 달라집니다.
    /// </summary>
    [Test]
    public void 두_번_불러도_같다()
    {
        Assert.AreEqual(
            Sequence(ReviewGallery.OrderSlots(FourPaintings())),
            Sequence(ReviewGallery.OrderSlots(FourPaintings())));
    }

    /// <summary>
    /// 자리를 고정한 근거입니다. 라운드가 바뀌어도 같은 사람의 그림은 같은 자리에 걸려야
    /// 합니다 — 매번 바뀌면 어느 그림을 이미 평가했는지 헷갈립니다.
    ///
    /// 그 대가로 익명성은 포기했습니다. 두 번째 라운드부터는 자리만 보고 원작자를 알 수
    /// 있습니다.
    /// </summary>
    [Test]
    public void 라운드가_바뀌어도_자리는_그대로다()
    {
        string round1 = Sequence(ReviewGallery.OrderSlots(FourPaintings()));
        string round2 = Sequence(ReviewGallery.OrderSlots(FourPaintings()));
        string round3 = Sequence(ReviewGallery.OrderSlots(FourPaintings()));

        Assert.AreEqual(round1, round2);
        Assert.AreEqual(round2, round3);
    }

    /// <summary>그림은 한 점도 잃지 않고, 없던 것이 생기지도 않습니다.</summary>
    [Test]
    public void 걸린_그림의_구성은_그대로다()
    {
        List<PaintingReview> ordered = ReviewGallery.OrderSlots(FourPaintings());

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

        Assert.AreEqual(1, ReviewGallery.OrderSlots(reviews).Count);
        Assert.AreEqual(0, ReviewGallery.OrderSlots(null).Count);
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

            // 점수는 0~5점입니다. 자리 번호(3)와 겹치지 않게 4점으로 봅니다.
            stand.Review.SubmitLocalReview(4, "좋다");
            StringAssert.Contains("4점", stand.InteractPromptText);
            Assert.IsFalse(stand.InteractPromptText.Contains("Rival1"));
        }
        finally
        {
            Object.DestroyImmediate(pillar);
        }
    }

    [Test]
    public void 평가_자리의_강조_대상은_콜라이더_앵커가_아니라_실제_그림이다()
    {
        GameObject pillar = new GameObject("PillarForHighlightTest");
        GameObject paintingObject = new GameObject("PaintingForHighlightTest");
        try
        {
            // Painting 은 CarryableObject 를, CarryableObject 는 Collider 를 요구합니다.
            // Collider 는 abstract 라 RequireComponent 가 자동으로 붙이지 못하고, 그러면
            // AddComponent<Painting>() 이 예외도 로그도 없이 null 을 돌려줍니다.
            paintingObject.AddComponent<BoxCollider>();

            Painting painting = paintingObject.AddComponent<Painting>();
            PaintingReview review = new PaintingReview(
                painting, "Rival1", autoScore: 4, targetPlayerIdentifier: 22);
            ReviewStand stand = ReviewStand.Attach(
                pillar.transform, Vector3.zero, Quaternion.identity, review, slotNumber: 1);

            Assert.AreSame(painting.transform, stand.InteractionHighlightTarget);
            Assert.AreNotSame(stand.transform, stand.InteractionHighlightTarget);
        }
        finally
        {
            Object.DestroyImmediate(paintingObject);
            Object.DestroyImmediate(pillar);
        }
    }

    [Test]
    public void 낮의_실제_캔버스가_복제되지_않고_Painting으로_이동한다()
    {
        GameObject station = new GameObject("StationForIdentityTest");
        GameObject pivot = new GameObject("CanvasPivot");
        GameObject frame = new GameObject("CanvasFrame");
        GameObject canvas = new GameObject("Canvas");
        DrawingConfig config = ScriptableObject.CreateInstance<DrawingConfig>();
        DrawingService drawing = null;

        try
        {
            pivot.transform.SetParent(station.transform, false);
            frame.transform.SetParent(pivot.transform, false);
            canvas.transform.SetParent(pivot.transform, false);

            CanvasPainter painter = station.AddComponent<CanvasPainter>();
            painter.Configure(config);

            // 인게임에서는 CanvasPainter.Awake 가 CanvasPivot/Canvas 를 찾아 둡니다.
            // EditMode 에서는 Awake 가 돌지 않아 캔버스가 비고, 그러면 FinishPainting 이
            // 첫 줄에서 null 로 빠집니다. SetCanvas 가 바로 그 경우를 위한 것입니다
            // ("AddComponent 직후의 Awake는 CanvasPivot을 못 찾으므로 필요합니다").
            painter.SetCanvas(canvas.transform);

            var network = new FakeNetworkClient { State = NetworkConnectionState.Disconnected };
            drawing = new DrawingService(
                network, roomId: () => 1UL, localPlayerId: () => 42UL);
            painter.BindNetwork(drawing, 42UL);
            NetworkCanvasBinding originalBinding = painter.NetworkBinding;

            Painting painting = painter.FinishPainting("Player:42");

            Assert.IsNotNull(painting);
            Assert.AreSame(painting.transform, frame.transform.parent);
            Assert.AreSame(painting.transform, canvas.transform.parent);
            Assert.IsNull(pivot.transform.Find("CanvasFrame"));
            Assert.IsNull(pivot.transform.Find("Canvas"));
            Assert.IsNull(painter.NetworkBinding);
            Assert.AreSame(
                originalBinding,
                painting.GetComponent<CanvasPainter>().NetworkBinding,
                "네트워크 바인딩도 실제 캔버스와 함께 이동해야 한다.");
        }
        finally
        {
            drawing?.Dispose();
            Object.DestroyImmediate(station);
            Object.DestroyImmediate(config);
            foreach (Painting painting in
                Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
                Object.DestroyImmediate(painting.gameObject);
            PaintingAuthorityService.Reset();
        }
    }

    [Test]
    public void 평가_배치는_같은_Painting을_옮기고_늦은_집배치를_무시한다()
    {
        GameObject frame = new GameObject("CanvasFrame");
        GameObject canvas = new GameObject("Canvas");
        GameObject reviewSlot = new GameObject("ReviewSlot");
        GameObject staleHouseSlot = new GameObject("StaleHouseSlot");
        Painting painting = null;

        try
        {
            painting = Painting.CreateFromCanvas(frame.transform, canvas.transform, "Player");
            reviewSlot.transform.SetPositionAndRotation(
                new Vector3(3f, 2f, 1f), Quaternion.Euler(0f, 90f, 0f));
            staleHouseSlot.transform.position = new Vector3(-10f, 0f, 0f);

            painting.ApplyEvaluationPlacement(reviewSlot.transform);
            Painting sameInstance = painting;
            painting.ApplyConfirmedPlacement(staleHouseSlot.transform);

            Assert.AreSame(sameInstance, painting);
            Assert.IsTrue(painting.HasPresentationOverride);
            Assert.AreEqual(reviewSlot.transform.position, painting.transform.position);
            Assert.AreEqual(reviewSlot.transform.rotation, painting.transform.rotation);
            Assert.IsFalse(painting.GetComponent<Collider>().enabled,
                "평가 중에는 그림을 집어 전시장에서 떼어낼 수 없어야 한다.");
        }
        finally
        {
            if (painting != null) Object.DestroyImmediate(painting.gameObject);
            Object.DestroyImmediate(reviewSlot);
            Object.DestroyImmediate(staleHouseSlot);
            PaintingAuthorityService.Reset();
        }
    }

    [Test]
    public void 세_라운드의_그림은_파괴되지_않고_라운드별로_보관된다()
    {
        MatchDirector match = MatchDirector.CreateOffline();
        var created = new List<Painting>();

        try
        {
            for (int round = 1; round <= 3; round++)
            {
                for (int player = 1; player <= 4; player++)
                {
                    string ownerLabel = player == 1 ? "Player" : "Painter" + player;
                    Painting painting = Painting.CreateFromCanvas(
                        new GameObject($"Frame_{round}_{player}").transform,
                        new GameObject($"Canvas_{round}_{player}").transform,
                        ownerLabel, enableLocalTouchUp: false);
                    painting.AssignRound(round);
                    created.Add(painting);
                }

                match.LockOwnership();
                PaintingRoundArchive archive = match.ArchiveCurrentRound(round);

                Assert.AreEqual(4, archive.Paintings.Count);
                foreach (PaintingReview review in archive.Paintings)
                {
                    Assert.IsNotNull(review.Painting);
                    Assert.IsTrue(review.Painting.IsArchived);
                    Assert.IsFalse(review.Painting.gameObject.activeSelf);
                }
            }

            Assert.AreEqual(3, match.PaintingArchive.Count);
            int total = 0;
            foreach (PaintingRoundArchive archive in match.PaintingArchive)
                total += archive.Paintings.Count;
            Assert.AreEqual(12, total);
        }
        finally
        {
            foreach (Painting painting in created)
                if (painting != null) Object.DestroyImmediate(painting.gameObject);
            PaintingAuthorityService.Reset();
        }
    }

    [Test]
    public void 과거_그림을_다시_보여도_현재_라운드_평가에는_섞이지_않는다()
    {
        MatchDirector match = MatchDirector.CreateOffline();
        var created = new List<Painting>();
        GameObject displaySlot = new GameObject("ArchiveDisplaySlot");

        try
        {
            Painting oldPainting = Painting.CreateFromCanvas(
                new GameObject("OldFrame").transform,
                new GameObject("OldCanvas").transform,
                "Player", enableLocalTouchUp: false);
            created.Add(oldPainting);
            match.LockOwnership();
            match.ArchiveCurrentRound(1);
            oldPainting.ShowArchived(displaySlot.transform);

            for (int player = 1; player <= 4; player++)
            {
                string ownerLabel = player == 1 ? "Player" : "Painter" + player;
                Painting current = Painting.CreateFromCanvas(
                    new GameObject("CurrentFrame" + player).transform,
                    new GameObject("CurrentCanvas" + player).transform,
                    ownerLabel, enableLocalTouchUp: false);
                current.AssignRound(2);
                created.Add(current);
            }

            match.LockOwnership();

            Assert.IsTrue(oldPainting.gameObject.activeSelf, "과거 우수작은 전시 중이어야 한다.");
            Assert.AreEqual(4, match.CurrentRoundPaintings.Count,
                "전시 중인 과거 그림은 현재 라운드 평가 대상이 아니어야 한다.");
        }
        finally
        {
            foreach (Painting painting in created)
                if (painting != null) Object.DestroyImmediate(painting.gameObject);
            Object.DestroyImmediate(displaySlot);
            PaintingAuthorityService.Reset();
        }
    }

    [Test]
    public void LockOwnership_FiltersRoundNonParticipantsAndDuplicateArtists()
    {
        MatchDirector match = MatchDirector.CreateOffline();
        var created = new List<Painting>();

        try
        {
            string[] participants = { "Player", "Painter2", "Painter3", "Painter4" };
            foreach (string owner in participants)
            {
                Painting painting = Painting.CreateFromCanvas(
                    new GameObject("Frame_" + owner).transform,
                    new GameObject("Canvas_" + owner).transform,
                    owner, enableLocalTouchUp: false);
                painting.AssignRound(2);
                created.Add(painting);
            }

            Painting selectedPlayerPainting = created[0];

            Painting duplicate = Painting.CreateFromCanvas(
                new GameObject("Frame_Duplicate").transform,
                new GameObject("Canvas_Duplicate").transform,
                "Player", enableLocalTouchUp: false);
            duplicate.AssignRound(2);
            created.Add(duplicate);

            Painting previousRound = Painting.CreateFromCanvas(
                new GameObject("Frame_Previous").transform,
                new GameObject("Canvas_Previous").transform,
                "Painter2", enableLocalTouchUp: false);
            previousRound.AssignRound(1);
            created.Add(previousRound);

            Painting nonParticipant = Painting.CreateFromCanvas(
                new GameObject("Frame_Outsider").transform,
                new GameObject("Canvas_Outsider").transform,
                "PracticePainter", enableLocalTouchUp: false);
            nonParticipant.AssignRound(2);
            created.Add(nonParticipant);

            match.LockOwnership(roundNumber: 2);

            Assert.AreEqual(4, match.CurrentRoundPaintings.Count);
            CollectionAssert.AreEquivalent(
                participants,
                new List<PaintingReview>(match.CurrentRoundPaintings)
                    .ConvertAll(review => review.ArtistLabel));

            PaintingReview playerReview = new List<PaintingReview>(match.CurrentRoundPaintings)
                .Find(review => review.ArtistLabel == "Player");
            Assert.IsNotNull(playerReview);
            Assert.AreSame(selectedPlayerPainting, playerReview.Painting);
        }
        finally
        {
            foreach (Painting painting in created)
                if (painting != null) Object.DestroyImmediate(painting.gameObject);
            PaintingAuthorityService.Reset();
        }
    }
}
