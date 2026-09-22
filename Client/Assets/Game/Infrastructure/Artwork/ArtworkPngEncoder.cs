using UnityEngine;

/// <summary>
/// 캔버스 텍스처를 판정기에 보낼 PNG로 만듭니다.
///
/// 보내기 전에 줄이는 이유가 둘입니다. 토큰 비용이 해상도에 붙고, 낙서를 알아보는 데는
/// 512px이면 충분합니다(2026-09-18 측정: 512px로 백지 0점·낙서 1점·고양이 6점이
/// 갈렸습니다). 캔버스는 <see cref="PaintingSurface"/>가 설정의 세로 해상도와 판 비율로
/// 만들기 때문에 프로젝트마다 크기가 달라질 수 있어, 여기서 한 번 정규화합니다.
///
/// RenderTexture로 줄이지 않고 CPU에서 직접 섞습니다 — 그리기 경로 한복판에서 GPU
/// 상태를 건드리지 않아도 되고, 씬 없이 EditMode 테스트로 확인할 수 있습니다.
///
/// <b>주의 — 텍스처는 한 프레임 늦습니다.</b> <see cref="PaintingSurface"/>는 바뀐 픽셀을
/// <c>LateUpdate</c>에서 한 번만 텍스처로 올립니다. 그래서 붓질을 넣은 <b>같은 프레임</b>에
/// 여기를 부르면 그 붓질이 빠진 그림이 나오고, 캔버스가 방금 만들어졌다면 아예 백지가
/// 나옵니다(2026-09-18에 실제로 겪어 0점 판정이 나왔습니다). 판정은 붓질 다음 프레임
/// 이후에 부르십시오 — 아침 페이즈로 넘어가는 순간 자동으로 판정을 걸 때 특히 중요합니다.
/// 참고 구현: <c>ArtworkEvaluationProbe.RequestJudge</c>가 한 프레임을 미룹니다.
/// </summary>
public static class ArtworkPngEncoder
{
    /// <summary>판정기에 보낼 기본 한 변 크기입니다.</summary>
    public const int DefaultMaximumSize = 512;

    /// <summary>텍스처를 PNG 바이트로 만듭니다. 읽을 수 없는 텍스처나 null이면
    /// null을 돌려줍니다 — 호출하는 쪽이 "보낼 그림이 없다"를 판단할 수 있어야 합니다.</summary>
    public static byte[] Encode(Texture2D texture, int maximumSize = DefaultMaximumSize)
    {
        if (texture == null)
        {
            return null;
        }

        if (maximumSize < 32)
        {
            maximumSize = 32;
        }

        Texture2D source = texture;
        Texture2D resized = null;

        if (texture.width > maximumSize || texture.height > maximumSize)
        {
            resized = Downscale(texture, maximumSize);
            if (resized != null)
            {
                source = resized;
            }
        }

        byte[] png;
        try
        {
            png = source.EncodeToPNG();
        }
        catch (UnityException)
        {
            // 읽기 불가 텍스처입니다. 캔버스는 코드에서 만든 것이라 보통 여기 오지
            // 않지만, 남의 텍스처가 들어왔을 때 판정 경로 전체가 예외로 죽지 않도록
            // 막아 둡니다.
            png = null;
        }

        if (resized != null)
        {
            DestroyTexture(resized);
        }

        return png;
    }

    /// <summary>임시 텍스처를 놓습니다.
    ///
    /// <c>Object.Destroy</c>는 <b>에디터(비 Play Mode)에서 아무것도 지우지 않고 오류만
    /// 냅니다.</b> 그래서 EditMode 테스트나 에디터 도구에서 판정할 때마다 축소 텍스처가
    /// 한 장씩 남았습니다. 런타임에는 영향이 없어 눈에 띄지 않는 종류입니다.
    /// (2026-09-18, 옆 작업에서 같은 증상을 먼저 확인했습니다.)</summary>
    private static void DestroyTexture(Texture2D texture)
    {
        if (Application.isPlaying)
        {
            Object.Destroy(texture);
        }
        else
        {
            Object.DestroyImmediate(texture);
        }
    }

    /// <summary>한 변이 <paramref name="maximumSize"/>를 넘지 않도록 비율을 지켜 줄입니다.
    /// 원본 여러 픽셀을 평균 내므로(단순 표본 추출이 아니라) 가는 붓선이 통째로
    /// 사라지지 않습니다.</summary>
    private static Texture2D Downscale(Texture2D texture, int maximumSize)
    {
        float scale = Mathf.Min(maximumSize / (float)texture.width,
            maximumSize / (float)texture.height);
        int width = Mathf.Max(1, Mathf.RoundToInt(texture.width * scale));
        int height = Mathf.Max(1, Mathf.RoundToInt(texture.height * scale));

        Color32[] sourcePixels;
        try
        {
            sourcePixels = texture.GetPixels32();
        }
        catch (UnityException)
        {
            return null;
        }

        Color32[] targetPixels = new Color32[width * height];

        // 목표 픽셀 하나가 원본에서 차지하는 사각형을 통째로 평균 냅니다.
        float xStep = texture.width / (float)width;
        float yStep = texture.height / (float)height;

        for (int y = 0; y < height; y++)
        {
            int sourceYStart = Mathf.FloorToInt(y * yStep);
            int sourceYEnd = Mathf.Min(texture.height, Mathf.CeilToInt((y + 1) * yStep));

            for (int x = 0; x < width; x++)
            {
                int sourceXStart = Mathf.FloorToInt(x * xStep);
                int sourceXEnd = Mathf.Min(texture.width, Mathf.CeilToInt((x + 1) * xStep));

                int red = 0;
                int green = 0;
                int blue = 0;
                int alpha = 0;
                int count = 0;

                for (int sourceY = sourceYStart; sourceY < sourceYEnd; sourceY++)
                {
                    int rowOffset = sourceY * texture.width;
                    for (int sourceX = sourceXStart; sourceX < sourceXEnd; sourceX++)
                    {
                        Color32 pixel = sourcePixels[rowOffset + sourceX];
                        red += pixel.r;
                        green += pixel.g;
                        blue += pixel.b;
                        alpha += pixel.a;
                        count++;
                    }
                }

                if (count == 0)
                {
                    count = 1;
                }

                targetPixels[y * width + x] = new Color32(
                    (byte)(red / count), (byte)(green / count),
                    (byte)(blue / count), (byte)(alpha / count));
            }
        }

        Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = texture.name + "_Scaled",
        };
        result.SetPixels32(targetPixels);
        result.Apply(false, false);
        return result;
    }
}
