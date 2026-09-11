using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 마을 중심에서 집 넷으로 뻗는 흙길의 <b>형상</b>입니다. 길을 그리는 쪽
/// (<see cref="GroundPathBootstrap"/>)과 길을 피해야 하는 쪽(풀밭·장식 스캐터)이 같은
/// 선을 봐야 하므로 여기 한 곳에서 만듭니다.
///
/// <b>난수를 쓰지 않습니다.</b> 각도만 넣으면 늘 같은 선이 나오도록 사인 곡선으로
/// 굽혔습니다. 난수로 흔들면 길을 그린 뒤 풀을 심을 때 다른 선이 나와, 길 위에 풀이
/// 자라고 풀밭 한가운데가 흙으로 뚫립니다.
/// </summary>
public static class VillagePaths
{
    /// <summary>길 반폭(m). 캐릭터 둘이 비껴갈 만큼입니다.</summary>
    public const float HalfWidth = 1.9f;

    /// <summary>길이 옆으로 흔들리는 폭(m). 0이면 곧은 바큇살이 되어 인공적으로 보입니다.</summary>
    private const float WobbleAmplitude = 4.5f;

    /// <summary>한 길을 몇 토막으로 쪼갤지. 많을수록 곡선이 매끄럽지만 삼각형이 늡니다.</summary>
    private const int SegmentCount = 26;

    /// <summary>길이 시작하는 반경. 마을 코어 안쪽까지 들어가면 설치물 밑을 지납니다.</summary>
    private const float StartRadiusMargin = 2f;

    /// <summary>
    /// 집 중심에서 이만큼 앞에서 멈춥니다. 집 밑으로 파고들지 않게 합니다.
    ///
    /// 귀가(<see cref="HomecomingDirector"/>)도 같은 값을 씁니다. 마을 길이 멈추는 자리가
    /// 곧 "집 앞"이고, 그보다 가까이 두면 집 콜라이더 안에 들어갑니다. 두 곳이 각자
    /// 숫자를 들고 있으면 한쪽만 고쳐졌을 때 캐릭터가 집 안에 박힙니다.
    /// </summary>
    public const float HouseStopDistance = 7f;

    /// <summary>집 각도마다 하나씩, 중심에서 집 앞까지의 폴리라인을 만듭니다.</summary>
    public static List<Vector3[]> Build(MapLayoutConfig layout)
    {
        var paths = new List<Vector3[]>();
        float inner = Mathf.Max(1f, layout.VillageCoreRadius - StartRadiusMargin);
        float outer = Mathf.Max(inner + 1f, layout.HouseRingRadius - HouseStopDistance);

        foreach (float angleDeg in layout.HouseAnglesDeg)
        {
            var points = new Vector3[SegmentCount + 1];
            for (int i = 0; i <= SegmentCount; i++)
            {
                float t = i / (float)SegmentCount;
                float radius = Mathf.Lerp(inner, outer, t);

                // 양 끝은 흔들지 않습니다. 시작점이 흔들리면 광장에서 길이 어긋나 보이고,
                // 끝점이 흔들리면 집 정면에서 비껴 들어갑니다.
                float wobble = Mathf.Sin(t * Mathf.PI * 1.5f) * WobbleAmplitude * Mathf.Sin(t * Mathf.PI);

                // 반경이 커질수록 같은 각도 차이가 더 큰 거리가 되므로, 거리로 환산해 흔듭니다.
                float offsetDeg = wobble / Mathf.Max(1f, radius) * Mathf.Rad2Deg;
                points[i] = MapLayoutConfig.PositionOnRing(radius, angleDeg + offsetDeg);
            }

            paths.Add(points);
        }

        return paths;
    }

    /// <summary>어떤 자리가 길 위(또는 <paramref name="margin"/> 안)인지입니다.
    /// 풀과 장식이 길을 비켜 가는 데 씁니다.</summary>
    public static bool IsNearPath(List<Vector3[]> paths, Vector3 position, float margin)
    {
        if (paths == null)
        {
            return false;
        }

        float limit = HalfWidth + margin;
        float limitSquared = limit * limit;

        foreach (Vector3[] points in paths)
        {
            for (int i = 0; i < points.Length - 1; i++)
            {
                if (DistanceToSegmentSquared(position, points[i], points[i + 1]) < limitSquared)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>XZ 평면에서 점과 선분 사이 거리의 제곱입니다. 높이는 보지 않습니다 —
    /// 길도 풀도 지면에 붙어 있어 y 를 넣으면 판정만 흐려집니다.</summary>
    private static float DistanceToSegmentSquared(Vector3 point, Vector3 a, Vector3 b)
    {
        var p = new Vector2(point.x - a.x, point.z - a.z);
        var ab = new Vector2(b.x - a.x, b.z - a.z);

        float lengthSquared = ab.sqrMagnitude;
        if (lengthSquared < 1e-6f)
        {
            return p.sqrMagnitude;
        }

        float t = Mathf.Clamp01(Vector2.Dot(p, ab) / lengthSquared);
        return (p - ab * t).sqrMagnitude;
    }
}
