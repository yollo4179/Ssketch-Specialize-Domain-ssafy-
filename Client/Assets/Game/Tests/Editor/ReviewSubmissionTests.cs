using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 평가 제출 경로를 고정합니다 — 무엇을 보내는가, 무엇을 보내지 않는가, 실패하면
/// 무엇이 남는가.
/// </summary>
/// <remarks>
/// 팀 결정에 따라 전용 패킷 <c>SubmitReviewRequest</c>(2300)로 보냅니다. 서버 핸들러가
/// 아직 없어 실제 왕복은 확인할 수 없으므로, <see cref="ReviewService"/>가 송신 함수를
/// 주입받게 만들어 두고 여기서 가짜를 넣어 <b>보내는 내용과 실패 처리</b>를 검사합니다.
/// 서버가 붙으면 같은 코드가 그대로 동작합니다.
///
/// 응답을 기다리지 않는 것이 이전 설계와 다른 점입니다 — 집계는 서버가 2301로 방
/// 전체에 돌려주고, 그 경로가 점수를 반영합니다.
/// </remarks>
public sealed class ReviewSubmissionTests
{
    private sealed class FakeSender
    {
        public readonly List<SubmitReviewRequest> Sent = new List<SubmitReviewRequest>();

        public bool Accept = true;
        public TaskCompletionSource<bool> Gate;

        public async Task<bool> SendAsync(SubmitReviewRequest request, CancellationToken token)
        {
            Sent.Add(request);
            if (Gate != null) await Gate.Task;
            return Accept;
        }
    }

    private static PaintingReview Review(ulong targetPlayerIdentifier = 100) =>
        new PaintingReview(null, "Rival1", 0, targetPlayerIdentifier);

    [Test]
    public async Task UnchangedReviewDoesNotSendAgain()
    {
        var sender = new FakeSender();
        var service = new ReviewService(sender.SendAsync);
        PaintingReview review = Review();
        review.SubmitLocalReview(5, null);
        Assert.IsTrue(await service.SubmitAsync(review, 1u, 1, 5));
        for (int i = 0; i < 5; i++)
        {
            review.SubmitLocalReview(5, string.Empty);
            Assert.IsTrue(review.IsLocalReviewSent);
            Assert.IsTrue(await service.SubmitAsync(review, 1u, 1, 5));
        }
        Assert.AreEqual(1, sender.Sent.Count);
        Assert.AreEqual(1, service.SentCount);
        Assert.AreEqual(0, service.PendingCount);
    }

    [Test]
    public async Task ScoreOrCommentChangeSendsUpdatedCumulativeList()
    {
        var sender = new FakeSender();
        var service = new ReviewService(sender.SendAsync);
        PaintingReview first = Review(100);
        PaintingReview second = Review(200);
        // 점수는 0~5점입니다(PaintingReview.MaximumScore). 넘기면 5로 잘려 바뀐 것으로 보지 않습니다.
        first.SubmitLocalReview(3, "first");
        second.SubmitLocalReview(4, "second");
        Assert.IsTrue(await service.SubmitAsync(first, 1u, 1, 3));
        Assert.IsTrue(await service.SubmitAsync(second, 1u, 1, 4));
        first.SubmitLocalReview(5, "first");
        Assert.IsFalse(first.IsLocalReviewSent);
        Assert.IsTrue(await service.SubmitAsync(first, 1u, 1, 5));
        first.SubmitLocalReview(5, "changed");
        Assert.IsTrue(await service.SubmitAsync(first, 1u, 1, 5));
        Assert.AreEqual(4, sender.Sent.Count);
        Assert.AreEqual(2, sender.Sent[3].Evaluations.Count);
        EvaluationEntry entry = new List<EvaluationEntry>(sender.Sent[3].Evaluations)
            .Find(value => value.ArtworkIdentifier == 100);
        Assert.AreEqual(5, entry.Score);
        Assert.AreEqual("changed", entry.Comment);
    }

    [Test]
    public async Task RepeatedClicksDuringSendAreDeduplicated()
    {
        var sender = new FakeSender { Gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously) };
        var service = new ReviewService(sender.SendAsync);
        PaintingReview review = Review();
        review.SubmitLocalReview(5, "same");
        Task<bool> first = service.SubmitAsync(review, 1u, 1, 5);
        Task<bool> second = service.SubmitAsync(review, 1u, 1, 5);
        Task<bool> third = service.SubmitAsync(review, 1u, 1, 5);
        sender.Gate.SetResult(true);
        Assert.IsTrue(await first);
        Assert.IsTrue(await second);
        Assert.IsTrue(await third);
        Assert.AreEqual(1, sender.Sent.Count);
        Assert.AreEqual(0, service.PendingCount);
    }

    [Test]
    public async Task ChangedReviewIsNotMarkedSentByOlderInFlightRequest()
    {
        var sender = new FakeSender { Gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously) };
        var service = new ReviewService(sender.SendAsync);
        PaintingReview review = Review();
        review.SubmitLocalReview(5, "old");
        Task<bool> first = service.SubmitAsync(review, 1u, 1, 5);
        review.SubmitLocalReview(4, "new");
        sender.Gate.SetResult(true);
        Assert.IsTrue(await first);
        Assert.IsFalse(review.IsLocalReviewSent);
        Assert.IsTrue(await service.SubmitAsync(review, 1u, 1, 4));
        Assert.IsTrue(review.IsLocalReviewSent);
        Assert.AreEqual(2, sender.Sent.Count);
    }

    [Test]
    public async Task FailedSendCanRetryUnchangedReview()
    {
        var sender = new FakeSender { Accept = false };
        var service = new ReviewService(sender.SendAsync);
        PaintingReview review = Review();
        review.SubmitLocalReview(5, "retry");
        Assert.IsFalse(await service.SubmitAsync(review, 1u, 1, 5));
        sender.Accept = true;
        Assert.IsTrue(await service.SubmitAsync(review, 1u, 1, 5));
        Assert.AreEqual(2, sender.Sent.Count);
        Assert.AreEqual(1, service.FailedCount);
        Assert.AreEqual(1, service.SentCount);
    }

    [Test]
    public async Task RoundLoopAndResetAllowSameReviewToSendAgain()
    {
        var sender = new FakeSender();
        var service = new ReviewService(sender.SendAsync);
        PaintingReview review = Review();
        review.SubmitLocalReview(5, "same");
        Assert.IsTrue(await service.SubmitAsync(review, 1u, 1, 5));
        Assert.IsTrue(await service.SubmitAsync(review, 1u, 2, 5));
        Assert.IsTrue(await service.SubmitAsync(review, 2u, 2, 5));
        service.Reset();
        Assert.IsTrue(await service.SubmitAsync(review, 2u, 2, 5));
        Assert.AreEqual(4, sender.Sent.Count);
    }

    [Test]
    public async Task 제출은_게임루프_라운드와_누적_평가목록을_보낸다()
    {
        FakeSender sender = new FakeSender();
        ReviewService service = new ReviewService(sender.SendAsync);

        PaintingReview review = Review(targetPlayerIdentifier: 0x11223344);
        review.SubmitLocalReview(4, string.Empty);

        Assert.IsTrue(await service.SubmitAsync(
            review, gameLoopId: 9u, currentRound: 2, score: 4));

        Assert.AreEqual(1, sender.Sent.Count);
        Assert.AreEqual(9u, sender.Sent[0].GameLoopId);
        Assert.AreEqual(2, sender.Sent[0].CurrentRound);
        Assert.AreEqual(1, sender.Sent[0].Evaluations.Count);
        Assert.AreEqual(0x11223344UL, sender.Sent[0].Evaluations[0].ArtworkIdentifier);
        Assert.AreEqual(4, sender.Sent[0].Evaluations[0].Score);
        Assert.AreEqual(string.Empty, sender.Sent[0].Evaluations[0].Comment);
        Assert.AreEqual(1, service.SentCount);
        Assert.IsTrue(review.IsLocalReviewSent);
    }

    /// <summary>
    /// 2300 가변 본문의 바이트 배치를 서버의 packed prefix와 맞춰 고정합니다.
    /// </summary>
    [Test]
    public void 제출_본문은_서버의_가변길이_배치와_같다()
    {
        byte[] payload = new SubmitReviewRequestCodec().Encode(
            new SubmitReviewRequest(0x11223344u, 2, new[]
            {
                new EvaluationEntry(0x1122334455667788UL, 9, "ok")
            }));

        CollectionAssert.AreEqual(
            new byte[]
            {
                0x44, 0x33, 0x22, 0x11,                          // gameLoopId
                0x02,                                            // currentRound
                0x01,                                            // evaluationCount
                0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11,  // artworkId
                0x09,                                            // score
                0x02, 0x00,                                      // commentByteLength
                0x6f, 0x6b                                       // "ok"
            },
            payload);
        SubmitReviewRequest decoded = new SubmitReviewRequestCodec().Decode(payload);
        Assert.AreEqual("ok", decoded.Evaluations[0].Comment);
    }

    /// <summary>
    /// 2301 가변 본문의 작품별 평균과 댓글 배치를 고정합니다.
    /// </summary>
    [Test]
    public void 집계_본문은_서버의_가변길이_배치와_같다()
    {
        EvaluationResultNotificationCodec codec = new EvaluationResultNotificationCodec();

        byte[] payload = codec.Encode(
            new EvaluationResultNotification(0x11223344u, 2, new[]
            {
                new ArtworkEvaluationResult(
                    0x1122334455667788UL, 7.5f, new[] { "ok" })
            }));

        CollectionAssert.AreEqual(
            new byte[]
            {
                0x44, 0x33, 0x22, 0x11,                          // gameLoopId
                0x02,                                            // currentRound
                0x01,                                            // artworkResultCount
                0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11,  // artworkId
                0x00, 0x00, 0xf0, 0x40,                          // averageScore = 7.5f
                0x01,                                            // commentCount
                0x02, 0x00,                                      // commentByteLength
                0x6f, 0x6b                                       // "ok"
            },
            payload);

        EvaluationResultNotification decoded = codec.Decode(payload);
        Assert.AreEqual(0x11223344u, decoded.GameLoopId);
        Assert.AreEqual(2, decoded.CurrentRound);
        Assert.AreEqual(7.5f, decoded.ArtworkResults[0].AverageScore);
        Assert.AreEqual("ok", decoded.ArtworkResults[0].Comments[0]);

        Assert.Throws<ProtocolViolationException>(() => codec.Encode(
            new EvaluationResultNotification(1u, 1, new[]
            {
                new ArtworkEvaluationResult(1UL, 10.01f, Array.Empty<string>())
            })));
    }

    [Test]
    public void 서버의_최대_방인원인_여섯_작품까지_허용한다()
    {
        EvaluationEntry[] six = new EvaluationEntry[6];
        for (int i = 0; i < six.Length; i++)
            six[i] = new EvaluationEntry((ulong)(i + 1), 10, string.Empty);

        Assert.DoesNotThrow(() => new SubmitReviewRequestCodec().Encode(
            new SubmitReviewRequest(1u, 1, six)));

        EvaluationEntry[] seven = new EvaluationEntry[7];
        for (int i = 0; i < seven.Length; i++)
            seven[i] = new EvaluationEntry((ulong)(i + 1), 10, string.Empty);

        Assert.Throws<ProtocolViolationException>(() => new SubmitReviewRequestCodec().Encode(
            new SubmitReviewRequest(1u, 1, seven)));
    }

    /// <summary>
    /// 방 없이 도는 단독 씬의 그림은 그린 사람의 PlayerId가 0입니다. 서버가 어느
    /// 그림인지 알 수 없으므로 보내지 않습니다.
    /// </summary>
    [Test]
    public async Task 등록되지_않은_그림은_보내지_않는다()
    {
        FakeSender sender = new FakeSender();
        ReviewService service = new ReviewService(sender.SendAsync);

        PaintingReview review = Review(targetPlayerIdentifier: 0);
        review.SubmitLocalReview(5, null);

        Assert.IsFalse(await service.SubmitAsync(review, 1u, 1, 5));
        Assert.AreEqual(0, sender.Sent.Count);
    }

    [Test]
    public async Task 범위를_벗어난_점수와_라운드는_보내지_않는다()
    {
        FakeSender sender = new FakeSender();
        ReviewService service = new ReviewService(sender.SendAsync);
        PaintingReview review = Review();

        Assert.IsFalse(await service.SubmitAsync(review, 1u, currentRound: 1, score: 11));
        Assert.IsFalse(await service.SubmitAsync(review, 1u, currentRound: 1, score: -1));
        Assert.IsFalse(await service.SubmitAsync(review, 1u, currentRound: 0, score: 5));
        Assert.IsFalse(await service.SubmitAsync(review, 1u, currentRound: 256, score: 5));
        Assert.IsFalse(await service.SubmitAsync(review, 0u, currentRound: 1, score: 5));

        Assert.AreEqual(0, sender.Sent.Count);
    }

    /// <summary>
    /// 동시에 들어온 제출은 직렬화하며, 뒤 요청은 앞선 작품도 포함한 전체 목록을 보냅니다.
    /// </summary>
    [Test]
    public async Task 동시_제출은_직렬화하고_누적목록을_보낸다()
    {
        FakeSender sender = new FakeSender
        {
            Gate = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously)
        };
        ReviewService service = new ReviewService(sender.SendAsync);
        PaintingReview firstReview = Review(100);
        PaintingReview secondReview = Review(200);
        firstReview.SubmitLocalReview(5, "first");
        secondReview.SubmitLocalReview(6, "second");

        Task<bool> first = service.SubmitAsync(firstReview, 3u, 1, 5);
        Assert.AreEqual(1, service.PendingCount);

        Task<bool> second = service.SubmitAsync(secondReview, 3u, 1, 6);
        Assert.AreEqual(2, service.PendingCount);
        Assert.AreEqual(1, sender.Sent.Count);

        sender.Gate.SetResult(true);
        Assert.IsTrue(await first);
        Assert.IsTrue(await second);
        Assert.AreEqual(0, service.PendingCount);
        Assert.AreEqual(2, sender.Sent.Count);
        Assert.AreEqual(2, sender.Sent[1].Evaluations.Count);
    }

    /// <summary>
    /// 보내지 못해도 로컬 점수는 남습니다. 화면이 자기가 낸 점수를 잃으면 사용자는
    /// 두 번 내게 되고, 그것이 진짜 중복 제출이 됩니다.
    /// </summary>
    [Test]
    public async Task 실패해도_로컬_점수는_남는다()
    {
        FakeSender sender = new FakeSender { Accept = false };
        ReviewService service = new ReviewService(sender.SendAsync);

        PaintingReview review = Review();
        review.SubmitLocalReview(4, "그럭저럭");

        Assert.IsFalse(await service.SubmitAsync(review, 1u, 1, 4));

        Assert.AreEqual(4, review.LocalScore);
        Assert.AreEqual(4, review.RoundScore);
        Assert.IsFalse(review.IsLocalReviewSent);
        Assert.AreEqual(1, service.FailedCount);
    }
}

/// <summary>
/// 주제가 네 명에게 같게 보이는지 고정합니다 (팀 결정 d8: "4인이 같은 주제를 봐야함").
/// </summary>
/// <remarks>
/// <see cref="RoundPrompt.Roll()"/>은 <c>Random.Range</c>를 쓰므로 클라이언트마다 따로
/// 돌아 서로 다른 주제가 나옵니다. 그러면 아침에 무엇을 기준으로 평가하는지가 사람마다
/// 달라져 게임이 성립하지 않습니다. 씨앗을 받는 오버로드가 그것을 막습니다 — 주제용
/// 와이어 필드를 새로 파지 않고 호스트의 <c>ruleRevision</c>과 라운드 번호만 씁니다.
/// </remarks>
public sealed class RoundPromptSyncTests
{
    private PromptConfig _config;

    [SetUp]
    public void SetUp() => _config = ScriptableObject.CreateInstance<PromptConfig>();

    [TearDown]
    public void TearDown()
    {
        if (_config != null) UnityEngine.Object.DestroyImmediate(_config);
    }

    [Test]
    public void 같은_씨앗이면_네_명_모두_같은_주제다()
    {
        uint seed = MatchPhaseMap.PromptSeed(ruleRevision: 12u, roundNumber: 1);

        string first = null;
        for (int player = 0; player < 4; player++)
        {
            RoundPrompt prompt = new RoundPrompt(_config);
            prompt.Roll(seed);

            if (first == null) first = prompt.Text;
            else Assert.AreEqual(first, prompt.Text, "플레이어마다 주제가 다릅니다.");
        }

        Assert.AreNotEqual(RoundPrompt.MissingPoolText, first);
    }

    /// <summary>
    /// 중간에 접속한 사람도 같은 주제를 봐야 합니다 — 씨앗 결과가 로컬 기록(직전 라운드
    /// 회피)에 의존하면 그 성질이 깨집니다.
    /// </summary>
    [Test]
    public void 라운드를_건너뛰고_들어와도_같은_주제다()
    {
        RoundPrompt fromStart = new RoundPrompt(_config);
        for (int round = 1; round <= 3; round++)
            fromStart.Roll(MatchPhaseMap.PromptSeed(3u, round));

        RoundPrompt lateJoiner = new RoundPrompt(_config);
        lateJoiner.Roll(MatchPhaseMap.PromptSeed(3u, 3));

        Assert.AreEqual(fromStart.Text, lateJoiner.Text);
    }

    [Test]
    public void 라운드가_바뀌면_주제도_바뀐다()
    {
        RoundPrompt prompt = new RoundPrompt(_config);

        prompt.Roll(MatchPhaseMap.PromptSeed(0u, 1));
        string round1 = prompt.Text;

        prompt.Roll(MatchPhaseMap.PromptSeed(0u, 2));
        string round2 = prompt.Text;

        prompt.Roll(MatchPhaseMap.PromptSeed(0u, 3));
        string round3 = prompt.Text;

        Assert.AreNotEqual(round1, round2);
        Assert.AreNotEqual(round2, round3);
    }

    /// <summary>
    /// 접두사와 접미사가 같은 값에서 나란히 움직이면 목록 길이가 같을 때 늘 짝지어진
    /// 단어만 나옵니다. 씨앗을 갈래마다 다르게 섞는 이유입니다.
    /// </summary>
    [Test]
    public void 조합이_한_쌍에_묶이지_않는다()
    {
        RoundPrompt prompt = new RoundPrompt(_config);
        HashSet<string> seen = new HashSet<string>();

        for (uint seed = 0; seed < 40; seed++)
        {
            prompt.Roll(seed);
            seen.Add(prompt.Text);
        }

        Assert.GreaterOrEqual(seen.Count, 25, "조합이 몇 가지에 묶여 있습니다.");
    }

    [Test]
    public void 단어_목록이_없으면_원인을_적는다()
    {
        RoundPrompt prompt = new RoundPrompt(null);
        prompt.Roll(1u);

        Assert.AreEqual(RoundPrompt.MissingPoolText, prompt.Text);
    }
}
