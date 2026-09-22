using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

/// <summary>
/// 판정기를 순서대로 넘기는 규칙을 고정합니다.
///
/// 지키려는 것은 단 하나입니다 — <b>"판단 못 했다"(Failure)와 "보고 0점이라고 했다"
/// (Success 0점)를 구분한다.</b> 이걸 뭉개면 접미사 절반이 조용히 0점이 되거나,
/// 백지마다 외부 호출이 나가 크레딧을 씁니다.
/// </summary>
public sealed class FallbackArtworkEvaluationTests
{
    /// <summary>미리 정한 답을 돌려주는 가짜 판정기입니다.</summary>
    private sealed class StubService : IArtworkEvaluationService
    {
        private readonly Func<ArtworkVerdict> _answer;

        public StubService(Func<ArtworkVerdict> answer) => _answer = answer;

        public int CallCount { get; private set; }

        public Task<ArtworkVerdict> EvaluateAsync(ArtworkEvaluationRequest request,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(_answer());
        }
    }

    private static ArtworkEvaluationRequest Request() =>
        new ArtworkEvaluationRequest("잠든 고양이", new byte[] { 1, 2, 3 }, 100UL, 1);

    private static ArtworkVerdict Run(FallbackArtworkEvaluationService service) =>
        service.EvaluateAsync(Request()).GetAwaiter().GetResult();

    [Test]
    public void 앞이_성공하면_뒤는_부르지_않는다()
    {
        var first = new StubService(() =>
            ArtworkVerdict.Success(9, true, "고양이 0.97", string.Empty, "ondevice", 12));
        var second = new StubService(() =>
            ArtworkVerdict.Success(5, true, "고양이", "좋아요", "gms", 900));

        var service = new FallbackArtworkEvaluationService(false, first, second);
        ArtworkVerdict verdict = Run(service);

        Assert.AreEqual(9, verdict.Score);
        Assert.AreEqual("ondevice", verdict.Source);
        Assert.AreEqual(1, first.CallCount);
        Assert.AreEqual(0, second.CallCount, "앞이 답했으면 크레딧을 쓰지 않아야 한다");
        Assert.AreEqual(0, service.LastAnsweredIndex);
    }

    [Test]
    public void 앞이_실패하면_뒤로_넘긴다()
    {
        var first = new StubService(() => ArtworkVerdict.Failure("지원하지 않는 주제"));
        var second = new StubService(() =>
            ArtworkVerdict.Success(6, true, "우주선", "우주선이 보여요", "gms", 900));

        var service = new FallbackArtworkEvaluationService(false, first, second);
        ArtworkVerdict verdict = Run(service);

        Assert.IsTrue(verdict.IsSuccess);
        Assert.AreEqual("gms", verdict.Source);
        Assert.AreEqual(1, second.CallCount);
        Assert.AreEqual(1, service.LastAnsweredIndex);
    }

    [Test]
    public void 성공한_0점은_넘기지_않는다()
    {
        // 백지입니다. 판정기가 못 돈 것이 아니라 정말 아무것도 없는 것이므로
        // 여기서 멈춰야 합니다 — 넘기면 크레딧만 씁니다.
        var first = new StubService(() =>
            ArtworkVerdict.Success(0, false, "빈 캔버스", string.Empty, "ondevice", 8));
        var second = new StubService(() =>
            ArtworkVerdict.Success(0, false, string.Empty, "비어 있습니다", "gms", 900));

        var service = new FallbackArtworkEvaluationService(false, first, second);
        ArtworkVerdict verdict = Run(service);

        Assert.IsTrue(verdict.IsSuccess);
        Assert.AreEqual(0, verdict.Score);
        Assert.AreEqual("ondevice", verdict.Source);
        Assert.AreEqual(0, second.CallCount, "백지는 외부 호출로 넘기지 않아야 한다");
    }

    [Test]
    public void 전부_실패하면_이유를_모아_올린다()
    {
        var first = new StubService(() => ArtworkVerdict.Failure("지원하지 않는 주제"));
        var second = new StubService(() => ArtworkVerdict.Failure("연결 실패"));

        var service = new FallbackArtworkEvaluationService(false, first, second);
        ArtworkVerdict verdict = Run(service);

        Assert.IsFalse(verdict.IsSuccess);
        Assert.AreEqual(0, verdict.Score);
        StringAssert.Contains("지원하지 않는 주제", verdict.FailureReason);
        StringAssert.Contains("연결 실패", verdict.FailureReason);
        Assert.AreEqual(-1, service.LastAnsweredIndex);
    }

    [Test]
    public void 예외를_낸_판정기도_다음으로_넘긴다()
    {
        var first = new StubService(() => throw new InvalidOperationException("모델이 깨졌습니다"));
        var second = new StubService(() =>
            ArtworkVerdict.Success(7, true, "고양이", "좋아요", "gms", 900));

        var service = new FallbackArtworkEvaluationService(false, first, second);
        ArtworkVerdict verdict = Run(service);

        Assert.IsTrue(verdict.IsSuccess, "하나가 무너져도 판정 전체가 없어지면 안 된다");
        Assert.AreEqual("gms", verdict.Source);
    }

    [Test]
    public void null_판정기는_건너뛴다()
    {
        // OnDeviceArtworkEvaluationService.TryCreate 는 모델이 없으면 null 입니다.
        // 부르는 쪽이 매번 분기하지 않아도 되게 여기서 받아 줍니다.
        var second = new StubService(() =>
            ArtworkVerdict.Success(6, true, "고양이", "좋아요", "gms", 900));

        var service = new FallbackArtworkEvaluationService(false, null, second);

        Assert.IsTrue(Run(service).IsSuccess);
        Assert.AreEqual(0, service.LastAnsweredIndex, "null 은 순서에서 빠져야 한다");
    }

    [Test]
    public void 판정기가_하나도_없으면_만들_수_없다()
    {
        Assert.Throws<ArgumentException>(
            () => new FallbackArtworkEvaluationService(false, null, null));
    }

    [Test]
    public void 소유하지_않으면_정리하지_않는다()
    {
        var disposable = new DisposableStub();

        new FallbackArtworkEvaluationService(false, disposable).Dispose();
        Assert.IsFalse(disposable.IsDisposed);

        new FallbackArtworkEvaluationService(true, disposable).Dispose();
        Assert.IsTrue(disposable.IsDisposed, "소유하면 하위 판정기도 정리해야 한다");
    }

    private sealed class DisposableStub : IArtworkEvaluationService, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public Task<ArtworkVerdict> EvaluateAsync(ArtworkEvaluationRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ArtworkVerdict.Failure("stub"));

        public void Dispose() => IsDisposed = true;
    }
}
