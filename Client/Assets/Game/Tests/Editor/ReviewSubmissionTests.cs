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
/// 서버에 <c>7011~7016</c> relay가 아직 없어(안건 2 미결) 실제 왕복은 확인할 수
/// 없습니다. 그래서 <see cref="ReviewService"/>는 송신 함수를 주입받게 만들어 두었고,
/// 여기서는 그 자리에 가짜를 넣어 <b>보내는 내용과 실패 처리</b>를 검사합니다.
/// 서버가 붙으면 같은 코드가 그대로 동작합니다.
/// </remarks>
public sealed class ReviewSubmissionTests
{
    private sealed class FakeSender
    {
        public readonly List<(ushort Kind, byte[] Payload)> Sent =
            new List<(ushort, byte[])>();

        public bool Accept = true;
        public TaskCompletionSource<bool> Gate;

        public async Task<bool> SendAsync(
            ushort kind, byte[] payload, TimeSpan timeout, CancellationToken token)
        {
            Sent.Add((kind, payload));
            if (Gate != null) await Gate.Task;
            return Accept;
        }
    }

    private static PaintingReview Review(uint paintingIdentifier = 100) =>
        new PaintingReview(null, "Rival1", 0, paintingIdentifier);

    [Test]
    public async Task 제출은_명령_17로_6바이트를_보낸다()
    {
        FakeSender sender = new FakeSender();
        ReviewService service = new ReviewService(sender.SendAsync);

        PaintingReview review = Review(paintingIdentifier: 0x11223344);
        review.SubmitLocalReview(7, string.Empty);

        Assert.IsTrue(await service.SubmitAsync(review, roundIndex: 2, score: 7));

        Assert.AreEqual(1, sender.Sent.Count);
        Assert.AreEqual((ushort)HostWorldCommandKind.SubmitReview, sender.Sent[0].Kind);
        CollectionAssert.AreEqual(
            new byte[] { 0x44, 0x33, 0x22, 0x11, 0x02, 0x07 },
            sender.Sent[0].Payload);
        Assert.AreEqual(1, service.AcceptedCount);
        Assert.IsTrue(review.IsLocalReviewConfirmed);
    }

    /// <summary>
    /// 네트워크에 등록되지 않은 그림(방 없이 도는 단독 씬)은 보내지 않습니다. 호스트가
    /// 어느 그림인지 알 수 없기 때문입니다.
    /// </summary>
    [Test]
    public async Task 등록되지_않은_그림은_보내지_않는다()
    {
        FakeSender sender = new FakeSender();
        ReviewService service = new ReviewService(sender.SendAsync);

        PaintingReview review = Review(paintingIdentifier: 0);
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
    /// 사람이 버튼을 두 번 누르면 두 요청이 경쟁하고, 어느 쪽이 마지막인지 호스트가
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
    /// 호스트가 받아들이지 않아도(지금은 타임아웃) 로컬 점수는 남습니다. 화면이 자기가
    /// 낸 점수를 잃으면 사용자는 두 번 내게 되고, 그것이 진짜 중복 제출이 됩니다.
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
        Assert.IsFalse(review.IsLocalReviewConfirmed);
        Assert.AreEqual(1, service.FailedCount);
    }

    /// <summary>같은 그림은 늘 같은 requestId를 씁니다 — 재전송이 표를 두 번 세지 않게.</summary>
    [Test]
    public void requestId는_그림마다_고정된다()
    {
        ReviewService service = new ReviewService(
            (kind, payload, timeout, token) => Task.FromResult(true));

        ulong next = 10;
        Func<ulong> allocate = () => next++;

        ulong first = service.RequestIdentifierFor(100u, allocate);
        ulong again = service.RequestIdentifierFor(100u, allocate);
        ulong other = service.RequestIdentifierFor(200u, allocate);

        Assert.AreEqual(first, again, "같은 그림에 새 ID를 발급했습니다.");
        Assert.AreNotEqual(first, other);

        service.Reset();
        Assert.AreNotEqual(first, service.RequestIdentifierFor(100u, allocate),
            "세계가 바뀐 뒤에도 옛 ID를 재사용했습니다.");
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
