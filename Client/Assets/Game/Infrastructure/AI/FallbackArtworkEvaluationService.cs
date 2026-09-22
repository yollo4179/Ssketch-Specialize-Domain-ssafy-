using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 판정기를 순서대로 시도합니다. 앞의 것이 <see cref="ArtworkVerdict.Failure"/>를
/// 돌려주면 다음으로 넘깁니다.
///
/// 기기 내 분류기(<c>OnDeviceArtworkEvaluationService</c>)를 앞에 두고 외부 모델을
/// 뒤에 두면 이렇게 굴러갑니다.
///
/// <list type="bullet">
///   <item>아는 접미사 다섯(고양이·찻잔·등대·사과·구름)은 <b>크레딧 0</b>으로 끝납니다.</item>
///   <item>나머지 다섯(우주선·해파리·탐정·로봇·기사)은 기기 내가 <c>Failure</c>를 내고
///         외부 모델로 넘어갑니다.</item>
///   <item>형용사(접두사) 판정은 기기 내가 못 하므로 외부 모델 몫입니다.</item>
/// </list>
///
/// <b>크레딧 만료(2026-10-02) 뒤에는 순서만 뒤집으면 됩니다</b> — 그때는 기기 내가
/// 주 경로가 되고 외부 모델이 사라집니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>실패와 0점을 구분하는 것이 이 클래스의 전부입니다.</b>
/// </para>
/// <list type="bullet">
///   <item><c>Failure</c> — 판정기가 <b>판단하지 못했다</b>. 다음으로 넘깁니다.</item>
///   <item><c>Success</c>에 0점 — 판정기가 <b>보고 0점이라고 했다</b>(백지 등).
///         여기서 멈춥니다. 넘기면 크레딧만 씁니다.</item>
/// </list>
/// <para>
/// 이 구분을 뭉개면 두 가지가 조용히 망가집니다 — <c>Failure</c>를 0점으로 보면 접미사
/// 절반이 0점이 되고, 0점을 실패로 보면 백지마다 외부 호출이 나갑니다.
/// </para>
/// </remarks>
public sealed class FallbackArtworkEvaluationService : IArtworkEvaluationService, IDisposable
{
    private readonly IArtworkEvaluationService[] _services;
    private readonly bool _ownsServices;
    private bool _disposed;

    /// <param name="ownsServices">true면 <see cref="Dispose"/>에서 하위 판정기도 함께
    /// 정리합니다. 기기 내 판정기는 <c>IDisposable</c>이고 Worker를 물고 있으므로
    /// 수명을 누가 갖는지 분명해야 합니다.</param>
    /// <param name="services">시도할 순서대로. null 항목은 건너뜁니다 —
    /// <c>OnDeviceArtworkEvaluationService.TryCreate</c>가 모델이 없으면 null을
    /// 돌려주므로, 부르는 쪽이 매번 분기하지 않아도 되게 여기서 받아 줍니다.</param>
    public FallbackArtworkEvaluationService(
        bool ownsServices, params IArtworkEvaluationService[] services)
    {
        var usable = new List<IArtworkEvaluationService>();

        if (services != null)
        {
            foreach (IArtworkEvaluationService service in services)
                if (service != null)
                    usable.Add(service);
        }

        if (usable.Count == 0)
            throw new ArgumentException(
                "판정기가 하나도 없습니다.", nameof(services));

        _services = usable.ToArray();
        _ownsServices = ownsServices;
    }

    /// <summary>마지막 판정에서 몇 번째 판정기가 답했는지입니다(0부터). 실패로 끝나면
    /// -1입니다. 로그와 화면이 "지금 점수가 어디서 나왔나"를 말할 수 있게 남깁니다 —
    /// <see cref="ArtworkVerdict.Source"/>로도 알 수 있지만, 몇 단계를 헛돌았는지는
    /// 여기만 압니다.</summary>
    public int LastAnsweredIndex { get; private set; } = -1;

    public async Task<ArtworkVerdict> EvaluateAsync(ArtworkEvaluationRequest request,
        CancellationToken cancellationToken = default)
    {
        LastAnsweredIndex = -1;

        if (_disposed)
        {
            return ArtworkVerdict.Failure("판정기가 이미 정리되었습니다");
        }

        if (!request.IsValid)
        {
            return ArtworkVerdict.Failure("주제나 그림이 비어 있습니다");
        }

        var reasons = new StringBuilder();

        for (int index = 0; index < _services.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            ArtworkVerdict verdict;
            try
            {
                verdict = await _services[index].EvaluateAsync(request, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception error)
            {
                // 판정기가 예외를 내도 다음 것을 시도합니다. 하나가 무너져서 판정
                // 전체가 없어지는 것보다 낫습니다.
                verdict = ArtworkVerdict.Failure($"{error.GetType().Name}: {error.Message}");
            }

            if (verdict != null && verdict.IsSuccess)
            {
                // 0점이어도 여기서 멈춥니다 — 판정기가 보고 0점이라고 한 것입니다.
                LastAnsweredIndex = index;
                return verdict;
            }

            if (reasons.Length > 0) reasons.Append(" / ");
            reasons.Append('[').Append(index).Append("] ")
                .Append(verdict != null ? verdict.FailureReason : "결과 없음");
        }

        // 전부 실패했습니다. 이유를 모아 올립니다 — 어느 단계까지 갔는지 알아야
        // "모델이 없다"와 "서버가 꺼져 있다"를 구분할 수 있습니다.
        return ArtworkVerdict.Failure(reasons.ToString());
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (!_ownsServices) return;

        foreach (IArtworkEvaluationService service in _services)
            (service as IDisposable)?.Dispose();
    }
}
