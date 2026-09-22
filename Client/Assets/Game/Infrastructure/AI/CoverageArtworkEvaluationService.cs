using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 판정 서버 없이 화면을 붙여 볼 때 쓰는 대체 채점기입니다. <b>그림이 무엇인지 보지
/// 않습니다</b> — 칠한 넓이만 셉니다.
///
/// 이것은 <see cref="MatchDirector"/>가 지금까지 쓰던 임시 자동 채점과 같은 규칙이고,
/// 일부러 그대로 뒀습니다. 낙서를 마구 칠하면 높은 점수가 나오고 정성껏 그린 고양이가
/// 낮은 점수를 받는 것이 이 방식의 성질이며, AI 판정이 왜 필요한지를 그대로 보여 줍니다.
/// (2026-09-18 프록시 모의 모드 측정: 백지 0점 · 의미 없는 선 7점 · 고양이 2점)
///
/// <see cref="ArtworkVerdict.Source"/>가 <c>coverage</c>로 나오므로, 화면과
/// 로그에서 "지금 보고 있는 점수가 진짜 판정인가"를 구분할 수 있습니다.
/// </summary>
public sealed class CoverageArtworkEvaluationService : IArtworkEvaluationService
{
    /// <summary>만점으로 치는 칠한 넓이 비율입니다. <c>DrawingConfig.CoverageForFullScore</c>
    /// 기본값과 같습니다.</summary>
    public const float DefaultCoverageForFullScore = 0.22f;

    private readonly float _coverageForFullScore;

    public CoverageArtworkEvaluationService(float coverageForFullScore = DefaultCoverageForFullScore)
    {
        _coverageForFullScore = Mathf.Max(0.0001f, coverageForFullScore);
    }

    /// <remarks>PNG를 텍스처로 풀어 보므로 <b>메인 스레드에서 불러야 합니다.</b>
    /// 원격 판정과 같은 자리에서 갈아 끼우기 위해 <c>Task</c>를 돌려줄 뿐,
    /// 실제로 기다리는 일은 없습니다.</remarks>
    public Task<ArtworkVerdict> EvaluateAsync(ArtworkEvaluationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!request.IsValid)
        {
            return Task.FromResult(ArtworkVerdict.Failure("주제나 그림이 비어 있습니다"));
        }

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!texture.LoadImage(request.PngBytes))
            {
                return Task.FromResult(ArtworkVerdict.Failure("PNG를 읽을 수 없습니다"));
            }

            float ratio = PaintedRatio(texture.GetPixels32());
            int score = Mathf.Clamp(
                Mathf.RoundToInt(ratio / _coverageForFullScore * EvaluationProtocol.MaximumScore),
                0, EvaluationProtocol.MaximumScore);

            return Task.FromResult(ArtworkVerdict.Success(
                score,
                score >= 5,
                string.Empty,
                $"대체 채점입니다. 칠한 넓이 {ratio * 100f:0.0}%",
                "coverage",
                0));
        }
        finally
        {
            // Object.Destroy 는 에디터(비 Play Mode)에서 아무것도 지우지 않고 오류만
            // 냅니다 — EditMode 테스트에서 판정마다 텍스처가 한 장씩 남았습니다.
            if (Application.isPlaying)
            {
                Object.Destroy(texture);
            }
            else
            {
                Object.DestroyImmediate(texture);
            }
        }
    }

    /// <summary>바탕색에서 눈에 띄게 벗어난 픽셀의 비율입니다.
    /// <see cref="PaintingSurface.CoverageRatio"/>와 같은 판정 기준(채널 차 합 12 초과)을
    /// 씁니다. 다만 여기서는 캔버스 설정을 모르므로 바탕을 흰색으로 가정합니다 —
    /// 캔버스 바탕색이 바뀌면 이 대체 채점만 어긋납니다.</summary>
    private static float PaintedRatio(Color32[] pixels)
    {
        if (pixels == null || pixels.Length == 0)
        {
            return 0f;
        }

        int painted = 0;
        for (int index = 0; index < pixels.Length; index++)
        {
            Color32 pixel = pixels[index];
            int difference = (255 - pixel.r) + (255 - pixel.g) + (255 - pixel.b);
            if (difference > 12)
            {
                painted++;
            }
        }

        return painted / (float)pixels.Length;
    }
}
