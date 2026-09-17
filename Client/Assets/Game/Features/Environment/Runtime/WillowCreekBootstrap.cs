using UnityEngine;

/// <summary>
/// <see cref="WillowCreekLayout"/> 배치표를 읽어 개울 숲을 런타임에 세웁니다.
///
/// <see cref="MapDressingBootstrap"/> 과 같은 자리의 물건입니다 — 씬 시작 때 한 번 세우고
/// 다시 만들거나 지우지 않으므로 Pool 대상이 아닙니다. 다른 점은 무작위 스캐터가 아니라
/// <b>사람이 배치한 좌표를 그대로 재현</b>한다는 것입니다. 개울가 바위 하나하나가 물길에
/// 맞춰 놓인 것이라 흩뿌리면 그림이 무너집니다.
///
/// 풀은 여기서 심지 않습니다. 마을의 기존 스캐터(<see cref="MapLayoutConfig"/> 의
/// 13,000포기)가 같은 일을 이미 하고 있어서, 구운 풀밭 967MB 를 들고 올 이유가 없었습니다.
/// </summary>
public static class WillowCreekBootstrap
{
    /// <summary>
    /// 씬의 확장 맵(<c>PF_WillowVillage</c>) 인스턴스가 <c>WillowCreek</c> 라는 이름을 쓰고
    /// 있어, 같은 이름을 쓰면 "이미 세워져 있다"고 판단해 이 숲이 조용히 안 생깁니다.
    /// 둘은 다른 맵이므로 이름을 갈라 둡니다.
    /// </summary>
    private const string RootName = "WillowCreekForest";

    /// <summary>
    /// 이미 서 있으면 아무것도 하지 않습니다. 씬에 손으로 놓아 둔 것과 겹쳐 두 벌이
    /// 세워지는 것을 막습니다.
    /// </summary>
    public static GameObject EnsureBuilt(
        WillowCreekLayout layout, Vector3 origin, float boundaryHalfExtent = 19f)
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null) return existing;

        if (layout == null)
        {
            LogPrinter.LogWarning("[WillowCreek] 배치표가 없어 숲을 세우지 않습니다.");
            return null;
        }

        if (layout.EnvironmentPrefab != null)
        {
            GameObject environment = Object.Instantiate(layout.EnvironmentPrefab, origin, Quaternion.identity);
            environment.name = RootName;
            Physics.SyncTransforms();
            return environment;
        }

        var root = new GameObject(RootName);
        root.transform.position = origin;

        BuildTerrain(layout, root.transform);
        BuildPlacements(layout, root.transform);
        BuildWater(layout, root.transform);
        BuildBoundary(root.transform, boundaryHalfExtent);

        return root;
    }

    /// <summary>
    /// 타일 가장자리를 막는 보이지 않는 벽입니다.
    ///
    /// 이 숲은 40×40m 섬이라 가장자리가 허공에서 끊깁니다. 막지 않으면 걸어 나가 무한
    /// 낙하합니다 — 아래에 받아 줄 바닥이 없습니다. 기본값 19m 는 지형이 가장 짧게
    /// 끝나는 방향(20m)보다 안쪽이라 네 모서리까지 전부 지면 위에 얹힙니다.
    /// </summary>
    private static void BuildBoundary(Transform parent, float halfExtent)
    {
        if (halfExtent <= 0f) return;

        var bounds = new GameObject("AntiFall_Boundary");
        bounds.transform.SetParent(parent, false);
        bounds.transform.localPosition = Vector3.zero;

        const float height = 24f;
        const float thickness = 1f;
        float span = halfExtent * 2f + thickness;

        CreateWall(bounds.transform, "Wall_North", new Vector3(0f, 0f, halfExtent), new Vector3(span, height, thickness));
        CreateWall(bounds.transform, "Wall_South", new Vector3(0f, 0f, -halfExtent), new Vector3(span, height, thickness));
        CreateWall(bounds.transform, "Wall_East", new Vector3(halfExtent, 0f, 0f), new Vector3(thickness, height, span));
        CreateWall(bounds.transform, "Wall_West", new Vector3(-halfExtent, 0f, 0f), new Vector3(thickness, height, span));
    }

    private static void CreateWall(Transform parent, string name, Vector3 localPosition, Vector3 size)
    {
        var wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = localPosition;
        wall.AddComponent<BoxCollider>().size = size;
    }

    private static void BuildTerrain(WillowCreekLayout layout, Transform parent)
    {
        if (layout.Terrain == null) return;

        var go = new GameObject("Sculpted_River_Valley");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = layout.TerrainLocalPosition;

        var terrain = go.AddComponent<Terrain>();
        terrain.terrainData = layout.Terrain;
        if (layout.TerrainMaterial != null) terrain.materialTemplate = layout.TerrainMaterial;

        var collider = go.AddComponent<TerrainCollider>();
        collider.terrainData = layout.Terrain;
    }

    private static void BuildPlacements(WillowCreekLayout layout, Transform parent)
    {
        WillowCreekLayout.Placement[] placements = layout.Placements;
        if (placements == null || placements.Length == 0)
        {
            LogPrinter.LogWarning("[WillowCreek] 배치표가 비어 있습니다. 추출 도구를 먼저 돌리십시오.");
            return;
        }

        var container = new GameObject("Authored_Trees_Rocks_and_Riverbanks");
        container.transform.SetParent(parent, false);

        int missing = 0;
        for (int i = 0; i < placements.Length; i++)
        {
            WillowCreekLayout.Placement p = placements[i];
            if (p.Source == null) { missing++; continue; }

            GameObject go = Object.Instantiate(p.Source, container.transform);
            go.name = p.Source.name;
            go.transform.localPosition = p.LocalPosition;
            go.transform.localRotation = Quaternion.Euler(p.LocalEuler);
            go.transform.localScale = p.LocalScale;

            if (p.MaterialOverrides != null && p.MaterialOverrides.Length > 0)
            {
                var renderer = go.GetComponentInChildren<MeshRenderer>(true);
                if (renderer != null) renderer.sharedMaterials = p.MaterialOverrides;
            }
        }

        if (missing > 0)
            LogPrinter.LogWarning($"[WillowCreek] 원본이 비어 있는 배치 {missing}개를 건너뛰었습니다. "
                + "배치표를 다시 추출해야 할 수 있습니다.");
    }

    private static void BuildWater(WillowCreekLayout layout, Transform parent)
    {
        if (layout.WaterMesh == null) return;

        var go = new GameObject("Shallow_Stream_Water");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = layout.WaterLocalPosition;
        go.transform.localRotation = Quaternion.Euler(layout.WaterLocalEuler);
        go.transform.localScale = layout.WaterLocalScale;

        go.AddComponent<MeshFilter>().sharedMesh = layout.WaterMesh;
        var renderer = go.AddComponent<MeshRenderer>();
        if (layout.WaterMaterial != null) renderer.sharedMaterial = layout.WaterMaterial;
    }
}
