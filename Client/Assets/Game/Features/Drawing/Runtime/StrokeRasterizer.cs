using System;
using UnityEngine;

/// <summary>
/// 벡터 스트로크를 픽셀 버퍼에 그리는 순수 함수 모음입니다. Unity 오브젝트를 만들지 않고
/// <see cref="Color32"/> 배열만 다루므로, 나중에 서버나 테스트에서도 같은 코드로 같은
/// 그림을 재현할 수 있습니다(완전판 §2.1의 "재접속 복구"가 이 성질에 기댑니다).
///
/// 좌표계: UV (0,0)이 좌하단 — Unity <see cref="Texture2D"/>의 픽셀 원점과 같습니다.
/// </summary>
public static class StrokeRasterizer
{
    /// <summary>다시 그린 픽셀 영역입니다. 매 프레임 텍스처 전체를 업로드하지 않고
    /// 이 범위만 올리기 위해 씁니다.</summary>
    public struct PixelBounds
    {
        public int MinX;
        public int MinY;
        public int MaxX;
        public int MaxY;
        public bool HasValue;

        public static PixelBounds Empty => default;

        public int Width => MaxX - MinX + 1;

        public int Height => MaxY - MinY + 1;

        public void Include(int minX, int minY, int maxX, int maxY)
        {
            if (!HasValue)
            {
                MinX = minX;
                MinY = minY;
                MaxX = maxX;
                MaxY = maxY;
                HasValue = true;
                return;
            }

            if (minX < MinX) MinX = minX;
            if (minY < MinY) MinY = minY;
            if (maxX > MaxX) MaxX = maxX;
            if (maxY > MaxY) MaxY = maxY;
        }

        public void Include(PixelBounds other)
        {
            if (other.HasValue)
            {
                Include(other.MinX, other.MinY, other.MaxX, other.MaxY);
            }
        }
    }

    public static void Fill(Color32[] pixels, Color32 color)
    {
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = color;
        }
    }

    /// <summary>두 점을 잇는 캡슐(둥근 끝 선분)을 그립니다. 점 하나짜리 붓질도
    /// from == to로 호출하면 원 하나가 됩니다.</summary>
    public static PixelBounds DrawSegment(
        Color32[] pixels,
        int width,
        int height,
        Vector2 fromUv,
        Vector2 toUv,
        float widthUv,
        Color32 color)
    {
        // 굵기는 세로축 기준으로 픽셀로 바꾼다. 텍스처 가로 해상도를 캔버스 실제 비율에
        // 맞춰 잡으므로(PaintingSurface) 픽셀이 정사각에 가깝고, 축마다 따로 계산하지
        // 않아도 붓이 타원으로 찌그러지지 않는다.
        float radius = Mathf.Max(0.5f, widthUv * height * 0.5f);

        Vector2 a = new Vector2(fromUv.x * width, fromUv.y * height);
        Vector2 b = new Vector2(toUv.x * width, toUv.y * height);

        int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - radius - 1f));
        int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + radius + 1f));
        int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - radius - 1f));
        int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + radius + 1f));

        PixelBounds bounds = PixelBounds.Empty;
        if (minX > maxX || minY > maxY)
        {
            return bounds;
        }

        Vector2 ab = b - a;
        float abLengthSquared = ab.sqrMagnitude;

        for (int y = minY; y <= maxY; y++)
        {
            int rowOffset = y * width;

            for (int x = minX; x <= maxX; x++)
            {
                Vector2 point = new Vector2(x + 0.5f, y + 0.5f);

                // 점-선분 거리. 선분 길이가 0이면 그냥 점과의 거리다.
                float t = abLengthSquared > 0.0001f
                    ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / abLengthSquared)
                    : 0f;
                float distance = Vector2.Distance(point, a + ab * t);

                // 경계 1픽셀을 부드럽게 — 계단이 그대로 보이면 붓질처럼 읽히지 않는다.
                float coverage = Mathf.Clamp01(radius + 0.5f - distance);
                if (coverage <= 0f)
                {
                    continue;
                }

                int index = rowOffset + x;
                pixels[index] = Blend(pixels[index], color, coverage);
            }
        }

        bounds.Include(minX, minY, maxX, maxY);
        return bounds;
    }

    /// <summary>스프레이 브러쉬 — 선분 주변에 알갱이를 흩뿌립니다. 같은
    /// <paramref name="random"/> 시퀀스를 주면 같은 결과가 나오므로 다시 그리기에서
    /// 그림이 바뀌지 않습니다.</summary>
    public static PixelBounds DrawSpraySegment(
        Color32[] pixels,
        int width,
        int height,
        Vector2 fromUv,
        Vector2 toUv,
        float widthUv,
        Color32 color,
        int dotCount,
        float scatterMultiplier,
        float dotWidthRatio,
        System.Random random)
    {
        PixelBounds bounds = PixelBounds.Empty;
        float scatterRadius = widthUv * 0.5f * scatterMultiplier;
        float dotWidth = Mathf.Max(0.0005f, widthUv * dotWidthRatio);

        for (int i = 0; i < dotCount; i++)
        {
            float t = (float)random.NextDouble();
            Vector2 center = Vector2.Lerp(fromUv, toUv, t);

            // 원 안에 고르게 뿌린다(sqrt를 빼면 가운데로 몰린다).
            double angle = random.NextDouble() * Math.PI * 2.0;
            float distance = scatterRadius * Mathf.Sqrt((float)random.NextDouble());
            Vector2 offset = new Vector2(
                (float)Math.Cos(angle) * distance,
                (float)Math.Sin(angle) * distance);

            Vector2 dot = center + offset;
            if (dot.x < 0f || dot.x > 1f || dot.y < 0f || dot.y > 1f)
            {
                continue;
            }

            bounds.Include(DrawSegment(pixels, width, height, dot, dot, dotWidth, color));
        }

        return bounds;
    }

    private static Color32 Blend(Color32 destination, Color32 source, float amount)
    {
        if (amount >= 1f)
        {
            return source;
        }

        return new Color32(
            (byte)Mathf.RoundToInt(destination.r + (source.r - destination.r) * amount),
            (byte)Mathf.RoundToInt(destination.g + (source.g - destination.g) * amount),
            (byte)Mathf.RoundToInt(destination.b + (source.b - destination.b) * amount),
            255);
    }
}
