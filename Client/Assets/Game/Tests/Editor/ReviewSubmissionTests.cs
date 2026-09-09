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
    public async Task 제출은_대상_라운드_점수를_보낸다()
    {
        FakeSender sender = new FakeSender();
        ReviewService service = new ReviewService(sender.SendAsync);

        PaintingReview review = Review(targetPlayerIdentifier: 0x11223344);
        review.SubmitLocalReview(7, string.Empty);

        Assert.IsTrue(await service.SubmitAsync(review, roundIndex: 2, score: 7));

        Assert.AreEqual(1, sender.Sent.Count);
        Assert.AreEqual(0x11223344UL, sender.Sent[0].TargetPlayerIdentifier);
        Assert.AreEqual(2, sender.Sent[0].RoundIndex);
        Assert.AreEqual(7, sender.Sent[0].Score);
        Assert.AreEqual(1, service.SentCount);
        Assert.IsTrue(review.IsLocalReviewSent);
    }

    /// <summary>
    /// 2300 본문의 바이트 배치를 고정합니다. 서버가 이 구조체를 그대로 읽으므로
    /// 여기가 어긋나면 점수가 엉뚱한 사람에게 붙습니다.
    /// </summary>
    [Test]
    public void 제출_본문은_12바이트_고정_배치다()
    {
        byte[] payload = new SubmitReviewRequestCodec().Encode(
            new SubmitReviewRequest(0x1122334455667788UL, roundIndex: 2, score: 9));

        CollectionAssert.AreEqual(
            new byte[]
            {
                0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11,  // targetPlayerId
                0x02,                                            // roundIndex
                0x09,                                            // score
                0x00, 0x00                                       // reserved
            },
            payload);
        Assert.AreEqual(SubmitReviewRequest.BodySize, payload.Length);
    }

    /// <summary>
    /// 2301 본문의 바이트 배치입니다. 앞뒤가 맞지 않는 조합은 프로토콜 위반으로
    /// 거부합니다 — 그대로 받으면 평균이 10점을 넘거나 0으로 나누게 되고, 그 증상은
    /// 점수판에서야 드러나 원인을 찾기 어렵습니다.
    /// </summary>
    [Test]
    public void 집계_본문은_16바이트이고_모순값을_거부한다()
    {
        ReviewConfirmedNotificationCodec codec = new ReviewConfirmedNotificationCodec();

        byte[] payload = codec.Encode(
            new ReviewConfirmedNotification(0x1122334455667788UL, 1, 3, 22, 5u));

        CollectionAssert.AreEqual(
            new byte[]
            {
                0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11,  // targetPlayerId
                0x01,                                            // roundIndex
                0x03,                                            // reviewerCount
                0x16, 0x00,                                      // scoreTotal = 22
                0x05, 0x00, 0x00, 0x00                           // revision
            },
            payload);
        Assert.AreEqual(ReviewConfirmedNotification.BodySize, payload.Length);

        ReviewConfirmedNotification decoded = codec.Decode(payload);
        Assert.AreEqual(3, decoded.ReviewerCount);
        Assert.AreEqual(22, decoded.ScoreTotal);

        // 평가자가 없는데 점수 합이 있다.
        Assert.Throws<ProtocolViolationException>(() => codec.Decode(
            codec.Encode(new ReviewConfirmedNotification(1UL, 0, 0, 5, 1u))));

        // 두 명이 만점을 줘도 20인데 합이 21이다.
        Assert.Throws<ProtocolViolationException>(() => codec.Decode(
            codec.Encode(new ReviewConfirmedNotification(1UL, 0, 2, 21, 1u))));

        // 대상이 0이면 어느 그림인지 알 수 없다.
        Assert.Throws<ProtocolViolationException>(() => codec.Decode(
            codec.Encode(new ReviewConfirmedNotification(0UL, 0, 1, 5, 1u))));

        // 경계값은 통과해야 한다 — 두 명이 둘 다 만점.
        Assert.AreEqual(20, codec.Decode(
            codec.Encode(new ReviewConfirmedNotification(1UL, 0, 2, 20, 1u))).ScoreTotal);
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

        Assert.IsFalse(await service.SubmitAsync(review, 0, 5));
        Assert.AreEqual(0, sender.Sent.Count);
    }

    [Test]
    public async Task 범위를_벗어난_점수와_라운드는_보내지_않는다()
    {
        FakeSender sender = new FakeSender();
        ReviewService service = new ReviewService(sender.SendAsync);
        PaintingReview review = Review();

        Assert.IsFalse(await service.SubmitAsync(review, roundIndex: 0, score: 11));
        Assert.IsFalse(await service.SubmitAsync(review, roundIndex: 0, score: -1));
        Assert.IsFalse(await service.SubmitAsync(review, roundIndex: -1, score: 5));
        Assert.IsFalse(await service.SubmitAsync(review, roundIndex: 256, score: 5));

        Assert.AreEqual(0, sender.Sent.Count);
    }

    /// <summary>
    /// 사람이 버튼을 두 번 누르면 두 요청이 경쟁하고, 어느 쪽이 마지막인지 서버가
    /// 알 수 없습니다. 앞선 제출이 날아가 있는 동안에는 보내지 않습니다.
    /// </summary>
    [Test]
    public async Task 같은_그림에_대한_중복_제출은_막는다()
    {
        FakeSender sender = new FakeSender
        {
            Gate = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously)
        };
        ReviewService service = new ReviewService(sender.SendAsync);
        PaintingReview review = Review();

        Task<bool> first = service.SubmitAsync(review, 0, 5);
        Assert.AreEqual(1, service.PendingCount);

        Assert.IsFalse(await service.SubmitAsync(review, 0, 6), "중복 제출이 나갔습니다.");
        Assert.AreEqual(1, sender.Sent.Count);

        sender.Gate.SetResult(true);
        Assert.IsTrue(await first);
        Assert.AreEqual(0, service.PendingCount);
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
        review.SubmitLocalReview(8, "그럭저럭");

        Assert.IsFalse(await service.SubmitAsync(review, 0, 8));

        Assert.AreEqual(8, review.LocalScore);
        Assert.AreEqual(8, review.RoundScore);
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
