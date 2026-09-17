using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// <see cref="VillagePaths"/>가 만든 선을 따라 흙길 띠를 깝니다. 평평한 잔디 판만
/// 있으면 마을이 어디서 어디로 이어지는지 읽히지 않습니다 — 레퍼런스(Synty 데모)에서
/// 길이 하는 일이 그것입니다.
///
/// 지면을 실제로 파지 않고 <b>바닥 바로 위에 띠 하나를 얹습니다.</b> 지면이 Cube 한 장이라
/// 높이를 조각하려면 지형 메쉬로 갈아엎어야 하고, 그러면 스폰·충돌·배치 계약이 전부
/// 딸려 옵니다. 띠는 그 계약을 하나도 건드리지 않습니다.
///
/// 콜라이더는 붙이지 않습니다. 길은 보이기만 하면 되고, 바닥 콜라이더는 지면이 맡습니다.
/// </summary>
public static class GroundPathBootstrap
{
    private const string RootName = "VillagePathMesh";

    /// <summary>바닥 위로 띄우는 높이(m). 0이면 지면과 같은 평면이라 지글거립니다
    /// (z-fighting). 너무 띄우면 비스듬히 볼 때 길이 떠 보입니다.</summary>
    private const float SurfaceOffset = 0.03f;

    /// <summary>흙 텍스처 한 장이 덮는 길이(m). 길이 방향 UV 를 이 값으로 나눕니다.</summary>
    private const float TextureMeters = 5f;

    /// <summary>양 끝에서 폭을 줄이는 비율. 끝이 뭉툭하면 길이 갑자기 잘린 것처럼 보입니다.</summary>
    private const float EndTaper = 0.35f;

    public static void EnsureBuilt(MapLayoutConfig layout, List<Vector3[]> paths)
    {
        if (GameObject.Find(RootName) != null || paths == null || paths.Count == 0)
        {
            return;
        }

        if (layout.PathMaterial == null)
        {
            LogPrinter.LogWarning("[VillagePath] 길 머티리얼이 설정에 없어 흙길을 건너뜁니다.");
            return;
        }

        var root = new GameObject(RootName);
        int quads = 0;

        for (int i = 0; i < paths.Count; i++)
        {
            Mesh mesh = BuildRibbon(paths[i], out int segments);
            if (mesh == null)
            {
                continue;
            }

            mesh.name = $"PathRibbon_{i}";
            var strip = new GameObject(mesh.name);
            strip.transform.SetParent(root.transform, false);
            strip.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = strip.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = layout.PathMaterial;

            // 바닥에 붙은 얇은 띠라 그림자를 드리울 것이 없습니다. 받기만 남깁니다.
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quads += segments;
        }

        LogPrinter.Log(LogTag.VillagePath, $"[VillagePath] 흙길 {paths.Count}갈래를 사각형 {quads}개로 깔았습니다.");
    }

    /// <summary>폴리라인을 따라 좌우로 벌린 띠 메쉬를 만듭니다.</summary>
    private static Mesh BuildRibbon(Vector3[] points, out int segments)
    {
        segments = 0;
        if (points == null || points.Length < 2)
        {
            return null;
        }

        int count = points.Length;
        var vertices = new Vector3[count * 2];
        var uv = new Vector2[count * 2];
        var triangles = new int[(count - 1) * 6];

        float travelled = 0f;
        for (int i = 0; i < count; i++)
        {
            // 진행 방향은 앞뒤 점을 함께 봐서 꺾이는 자리에서도 매끄럽게 잡습니다.
            Vector3 previous = points[Mathf.Max(0, i - 1)];
            Vector3 next = points[Mathf.Min(count - 1, i + 1)];
            Vector3 forward = next - previous;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f)
            {
                forward = Vector3.forward;
            }

            var side = Vector3.Cross(Vector3.up, forward.normalized);

            float t = i / (float)(count - 1);
            float taper = Mathf.Lerp(EndTaper, 1f, Mathf.Sin(t * Mathf.PI));
            float halfWidth = VillagePaths.HalfWidth * taper;

            Vector3 centre = points[i];
            centre.y = SurfaceOffset;

            vertices[i * 2] = centre - side * halfWidth;
            vertices[i * 2 + 1] = centre + side * halfWidth;

            if (i > 0)
            {
                travelled += Vector3.Distance(points[i - 1], points[i]);
            }

            float v = travelled / TextureMeters;
            uv[i * 2] = new Vector2(0f, v);
            uv[i * 2 + 1] = new Vector2(1f, v);
        }

        for (int i = 0; i < count - 1; i++)
        {
            int b = i * 6;
            int v0 = i * 2;
            triangles[b] = v0;
            triangles[b + 1] = v0 + 2;
            triangles[b + 2] = v0 + 1;
            triangles[b + 3] = v0 + 1;
            triangles[b + 4] = v0 + 2;
            triangles[b + 5] = v0 + 3;
            segments++;
        }

        var mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
