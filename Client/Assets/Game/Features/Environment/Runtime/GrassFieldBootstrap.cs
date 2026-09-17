using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 바닥에 실제 풀을 심습니다. 잔디 텍스처만으로는 눈높이에서 여전히 평평한 판이라,
/// 짧은 풀 덩어리 수천 개를 깔아 결을 만듭니다.
///
/// <b>덩어리 하나하나를 GameObject로 두지 않습니다.</b> 수천 개를 그대로 세우면
/// Transform 갱신과 드로우 콜이 그 수만큼 늘어납니다. 대신 격자 칸별로
/// <see cref="Mesh.CombineMeshes"/>로 하나의 메쉬에 구워, 칸 수만큼만 렌더러를 둡니다.
/// 칸을 쪼개 두는 이유는 절두체 컬링입니다 — 통짜 하나로 만들면 화면에 한 포기만 보여도
/// 풀밭 전체가 그려집니다.
///
/// 풀 프리팹이 LOD 를 갖고 있으면 LOD0만 씁니다 — 구운 뒤에는 LODGroup 이 개별 덩어리를
/// 알지 못하고, 애초에 한 포기가 수십 삼각형이라 거리별로 낮출 이유가 없습니다.
///
/// 콜라이더는 붙이지 않습니다. 원본 프리팹에도 없고, 풀이 이동을 막으면 안 됩니다.
///
/// <b>PNB(Nature Biomes)의 <c>SM_Env_Grass_01</c>은 쓰지 않습니다.</b> 26삼각형에 1.9m라
/// 밀집 배치에 가장 좋아 보였지만, 그 재질의 <c>Synty/Foliage</c> 셰이더가 씬의
/// <c>WeatherControl</c>이 매 프레임 넣어 주는 전역값에 기대고 있습니다. 그게 없으면
/// 프리팹을 그냥 씬에 놔도 아무것도 안 그려집니다(경고도 없습니다). 같은 팩이라도
/// PolygonNature 쪽 <c>PolygonNature_Plants_01</c> 재질은 그런 의존이 없어 그쪽을 씁니다.
/// </summary>
public static class GrassFieldBootstrap
{
    private const string RootName = "GrassField";

    /// <summary>
    /// 섞어 심을 풀 종류. 같은 재질을 공유해야 한 덩어리로 구울 수 있습니다 —
    /// 셋 다 <c>PolygonNature_Plants_01</c>이라 청크 하나에 재질 하나로 끝납니다.
    ///
    /// 표에 여러 번 넣은 만큼 확률이 올라갑니다. 작은 것(<c>Grass_01</c>, 42삼각형)을
    /// 다섯 번 넣어 바닥을 메우고, 크고 비싼 것은 한 번씩만 섞습니다. 반반으로 섞었더니
    /// 큰 잎이 도드라져 풀밭이 아니라 갈대밭처럼 보였고 삼각형도 배로 들었습니다.
    /// </summary>
    private static readonly ePrefabId[] GrassVariants =
    {
        ePrefabId.DECOR_GRASS_FIELD, ePrefabId.DECOR_GRASS_FIELD,
        ePrefabId.DECOR_GRASS_FIELD, ePrefabId.DECOR_GRASS_FIELD,
        ePrefabId.DECOR_GRASS_FIELD,
        ePrefabId.DECOR_GRASS_FIELD_MID, ePrefabId.DECOR_GRASS_FIELD_TALL,
    };

    /// <summary>구운 메쉬 하나가 가질 수 있는 정점 수 상한. 넘으면 32비트 인덱스로
    /// 올려야 하는데, 칸 크기를 적당히 잡으면 여기 닿을 일이 없습니다.</summary>
    private const int VertexLimit16Bit = 65000;

    /// <summary>풀 한 포기의 정점 수 상한(넉넉히). 인덱스 폭을 미리 정하는 데만 씁니다.</summary>
    private const int MaxVertsPerClump = 700;

    public static void EnsureBuilt(
        PrefabFactory prefabs, MapLayoutConfig layout, List<Vector3[]> paths)
    {
        if (GameObject.Find(RootName) != null)
        {
            return;
        }

        MapLayoutConfig.GrassFieldSettings settings = layout.GrassField;
        if (settings.Count <= 0 || settings.RadiusMax <= settings.RadiusMin)
        {
            return;
        }

        if (!TryTakeGrassAssets(prefabs, out Mesh[] meshes, out Material material))
        {
            return;
        }

        var root = new GameObject(RootName);
        var byChunk = new Dictionary<Vector2Int, List<CombineInstance>>();

        int placed = ScatterClumps(layout, settings, meshes, paths, byChunk);

        int triangles = 0;
        foreach (KeyValuePair<Vector2Int, List<CombineInstance>> chunk in byChunk)
        {
            triangles += BuildChunk(root.transform, chunk.Key, chunk.Value, material);
        }

        LogPrinter.Log(LogTag.GrassField, $"[GrassField] 풀 {placed}포기를 {byChunk.Count}개 덩어리로 구웠습니다 " +
                  $"(삼각형 {triangles:N0}개).");
    }

    /// <summary>카탈로그에서 풀 프리팹을 하나씩 꺼내 메쉬와 재질만 챙기고 버립니다.
    /// 프리팹 경로를 여기 박아 두지 않으려는 것입니다 — 카탈로그가 진실입니다.
    /// <see cref="GrassVariants"/> 순서 그대로 돌려주므로 뽑기 확률이 그 표를 따릅니다.</summary>
    private static bool TryTakeGrassAssets(
        PrefabFactory prefabs, out Mesh[] meshes, out Material material)
    {
        meshes = null;
        material = null;

        var taken = new Mesh[GrassVariants.Length];
        for (int i = 0; i < GrassVariants.Length; i++)
        {
            GameObject template = prefabs.Create(
                GrassVariants[i], Vector3.zero, Quaternion.identity);
            if (template == null)
            {
                LogPrinter.LogWarning($"[GrassField] {GrassVariants[i]} 프리팹이 없어 풀밭을 건너뜁니다.");
                return false;
            }

            try
            {
                MeshFilter filter = FindLod0Filter(template);
                var renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
                if (filter == null || filter.sharedMesh == null
                    || renderer == null || renderer.sharedMaterial == null)
                {
                    LogPrinter.LogWarning($"[GrassField] {GrassVariants[i]} 에 메쉬나 재질이 없습니다.");
                    return false;
                }

                // CombineMeshes 는 CPU 에서 정점을 읽으므로 임포터의 Read/Write 가 켜져
                // 있어야 합니다. 꺼져 있으면 Unity 는 경고만 남기고 빈 메쉬를 내주는데,
                // 그러면 텅 빈 청크 수십 개가 생겨 원인을 찾기 어렵습니다.
                if (!filter.sharedMesh.isReadable)
                {
                    LogPrinter.LogError(
                        $"[GrassField] {filter.sharedMesh.name} 메쉬가 읽기 불가입니다. " +
                        "FBX 임포터에서 Read/Write Enabled 를 켜세요.");
                    return false;
                }

                // 청크 하나를 재질 하나로 굽습니다. 종류마다 재질이 다르면 전제가 깨집니다.
                if (material == null)
                {
                    material = renderer.sharedMaterial;
                }
                else if (material != renderer.sharedMaterial)
                {
                    LogPrinter.LogError(
                        $"[GrassField] {GrassVariants[i]} 의 재질이 다른 종류와 다릅니다. " +
                        "같은 재질을 쓰는 종류만 섞을 수 있습니다.");
                    return false;
                }

                taken[i] = filter.sharedMesh;
            }
            finally
            {
                Object.Destroy(template);
            }
        }

        meshes = taken;
        return true;
    }

    private static MeshFilter FindLod0Filter(GameObject template)
    {
        LODGroup lodGroup = template.GetComponentInChildren<LODGroup>();
        if (lodGroup != null)
        {
            LOD[] lods = lodGroup.GetLODs();
            if (lods.Length > 0 && lods[0].renderers.Length > 0 && lods[0].renderers[0] != null)
            {
                return lods[0].renderers[0].GetComponent<MeshFilter>();
            }
        }

        return template.GetComponentInChildren<MeshFilter>();
    }

    /// <summary>풀 포기를 뽑아 칸별로 나눠 담고, 실제로 놓인 개수를 돌려줍니다.</summary>
    private static int ScatterClumps(
        MapLayoutConfig layout, MapLayoutConfig.GrassFieldSettings settings, Mesh[] meshes,
        List<Vector3[]> paths, Dictionary<Vector2Int, List<CombineInstance>> byChunk)
    {
        float[] houseAngles = layout.HouseAnglesDeg;
        float minSquared = settings.RadiusMin * settings.RadiusMin;
        float maxSquared = settings.RadiusMax * settings.RadiusMax;
        int placed = 0;

        for (int i = 0; i < settings.Count; i++)
        {
            // 반경을 그냥 Range(min, max)로 뽑으면 안쪽에 몰립니다. 링의 면적은 반경의
            // 제곱에 비례하므로, 제곱 구간에서 고르게 뽑아 다시 제곱근을 취합니다.
            float radius = Mathf.Sqrt(Random.Range(minSquared, maxSquared));
            float angleDeg = Random.Range(0f, 360f);
            Vector3 position = MapLayoutConfig.PositionOnRing(radius, angleDeg);

            if (layout.OverlapsPlacedProp(position, settings.PropClearance))
            {
                continue;
            }

            if (IsNearHouse(layout, houseAngles, position, settings.HouseClearance))
            {
                continue;
            }

            // 길 위에 풀이 자라면 길이 아니게 됩니다. 가장자리는 조금 물려 두어
            // 흙과 풀 사이가 칼로 자른 듯 떨어지지 않게 합니다.
            if (VillagePaths.IsNearPath(paths, position, settings.PathClearance))
            {
                continue;
            }

            float scale = Random.Range(settings.ScaleMin, settings.ScaleMax);
            GetOrCreate(byChunk, ChunkOf(position, settings.ChunkSize))
                .Add(new CombineInstance
                {
                    mesh = meshes[Random.Range(0, meshes.Length)],
                    transform = Matrix4x4.TRS(
                        position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
                        new Vector3(scale, scale, scale)),
                });
            placed++;
        }

        return placed;
    }

    /// <summary>집 앞이 풀에 묻히지 않게 비웁니다. 그림을 걸고 배달하는 자리라
    /// 시야가 막히면 곤란합니다.</summary>
    private static bool IsNearHouse(
        MapLayoutConfig layout, float[] houseAngles, Vector3 position, float clearance)
    {
        if (clearance <= 0f || houseAngles == null)
        {
            return false;
        }

        float squared = clearance * clearance;
        foreach (float angleDeg in houseAngles)
        {
            Vector3 house = MapLayoutConfig.PositionOnRing(layout.HouseRingRadius, angleDeg);
            if ((position - house).sqrMagnitude < squared)
            {
                return true;
            }
        }

        return false;
    }

    private static Vector2Int ChunkOf(Vector3 position, float chunkSize)
    {
        float size = Mathf.Max(1f, chunkSize);
        return new Vector2Int(
            Mathf.FloorToInt(position.x / size), Mathf.FloorToInt(position.z / size));
    }

    /// <summary>칸 하나를 구워 세우고, 구운 삼각형 수를 돌려줍니다.</summary>
    private static int BuildChunk(
        Transform parent, Vector2Int cell, List<CombineInstance> clumps, Material material)
    {
        var combined = new Mesh { name = $"GrassChunk_{cell.x}_{cell.y}" };
        // 종류가 섞이므로 포기당 정점 수를 미리 알 수 없습니다. 가장 큰 종류 기준으로
        // 넉넉히 잡고, 넘칠 것 같으면 32비트 인덱스로 올립니다.
        if (clumps.Count * MaxVertsPerClump > VertexLimit16Bit)
        {
            combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }

        combined.CombineMeshes(clumps.ToArray(), true, true);

        var chunk = new GameObject(combined.name);
        chunk.transform.SetParent(parent, false);
        chunk.AddComponent<MeshFilter>().sharedMesh = combined;

        var renderer = chunk.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;

        // 풀 수천 포기가 그림자를 드리우면 섀도우 패스가 그만큼 무거워지는데, 얻는 것은
        // 발밑의 작은 얼룩뿐입니다. 받기는 그대로 두어 나무 그늘 안에서는 어두워집니다.
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        return combined.triangles.Length / 3;
    }

    private static List<CombineInstance> GetOrCreate(
        Dictionary<Vector2Int, List<CombineInstance>> map, Vector2Int key)
    {
        if (!map.TryGetValue(key, out List<CombineInstance> list))
        {
            list = new List<CombineInstance>();
            map.Add(key, list);
        }

        return list;
    }
}
