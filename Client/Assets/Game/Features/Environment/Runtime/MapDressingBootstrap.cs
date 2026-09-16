using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 마을을 순수하게 그래픽으로만 꾸미는 장식(나무/덤불/바위/버섯/꽃)입니다. 자연물은
/// Synty PolygonNature 를 씁니다(Docs/ASSET_SELECTION.md 0절 — 건물은 polyperfect 그대로).
/// 프리미티브 DECOR_TREE/ROCK/BUSH → polyperfect Nature_M → Synty 순으로 갈아 왔습니다.
/// Synty 잎은 채도가 낮아 머티리얼 _Color_Tint 로 오두막 쪽 색감에 맞춰 두었습니다. 콜라이더가
/// 있는 원본 에셋도 있지만(나무 몸통 등), 플레이어 이동을 막을 의도가 아니라 장식 목적이라
/// 콜라이더를 그대로 둡니다 — 실제로 지나다닐 만한 자리(그림 스테이션 링/더미 스폰/낮밤
/// 콘솔/핵버튼 반경 10m 이내)는 스캐터 범위에서 아예 제외해 겹치지 않습니다.
///
/// 4개의 동심원 밴드로 흩뿌립니다: 마을 코어 바로 바깥(10~20m, 작은 덤불/바위류 위주) →
/// 숲 전이 지대(20~34m, 나무 위주) → 오두막 인접대(36~48m, 오두막이 있는 4방향은 제외해
/// 접근로/시야를 막지 않음) → 맵 가장자리 방풍림(48~53m, 나무만). ASSET_분류기준문서: 씬
/// 시작 시 한 번만 배치되고 다시 생성/제거되지 않는 오브젝트라 PrefabFactory.Create — Pool
/// 대상이 아닙니다.
/// </summary>
public static class MapDressingBootstrap
{
    private static readonly ePrefabId[] SmallVariants =
    {
        ePrefabId.DECOR_BUSH_BIG, ePrefabId.DECOR_SHRUB_ROUND, ePrefabId.DECOR_STONE_BIG,
        ePrefabId.DECOR_ROCKS_SMALL, ePrefabId.DECOR_SHRUB_FLOWERS, ePrefabId.DECOR_MUSHROOM,
    };

    /// <summary>
    /// 심을 나무. 표에 여러 번 넣은 만큼 확률이 올라갑니다.
    ///
    /// 초록 넷을 두 번씩, 색이 다른 넷을 한 번씩 넣어 대략 2:1 로 섞습니다. Synty 데모가
    /// 그 비율입니다 — 색 나무를 초록과 같은 수로 넣으면 숲이 아니라 단풍놀이가 되고,
    /// 아예 빼면 같은 팩인데도 밋밋해집니다. 색은 잎 재질만 바꾼 파생 프리팹입니다.
    /// </summary>
    private static readonly ePrefabId[] TreeVariants =
    {
        ePrefabId.DECOR_TREE_OAK, ePrefabId.DECOR_TREE_OAK,
        ePrefabId.DECOR_TREE_ROUND, ePrefabId.DECOR_TREE_ROUND,
        ePrefabId.DECOR_TREE_CONIFER, ePrefabId.DECOR_TREE_CONIFER,
        ePrefabId.DECOR_TREE_BIRCH, ePrefabId.DECOR_TREE_BIRCH,
        ePrefabId.DECOR_TREE_BIRCH_YELLOW, ePrefabId.DECOR_TREE_BIRCH_BROWN,
        ePrefabId.DECOR_TREE_WILLOW, ePrefabId.DECOR_TREE_WILLOW_PINK,
    };

    /// <summary>지형 굴곡을 만드는 큰 것들. 평평한 판 위에 나무만 세우면 지면이
    /// 판으로 읽히는데, 이만한 덩어리가 몇 개 있으면 땅이 울퉁불퉁해 보입니다.</summary>
    private static readonly ePrefabId[] RockFormationVariants =
    {
        ePrefabId.DECOR_ROCK_CLUSTER, ePrefabId.DECOR_ROCK_PILE,
        ePrefabId.DECOR_GROUND_MOUND_LARGE, ePrefabId.DECOR_GROUND_MOUND_LARGE,
    };

    /// <summary>바닥에 깔리는 것들. 서 있는 장식과 달리 지면에 붙어 있어 넓게 깔아도
    /// 시야나 동선을 막지 않습니다.</summary>
    private static readonly ePrefabId[] GroundDetailVariants =
    {
        ePrefabId.DECOR_GRASS_TUFT, ePrefabId.DECOR_GRASS_TUFT,
        ePrefabId.DECOR_PEBBLES, ePrefabId.DECOR_GROUND_MOUND,
    };

    /// <summary>장식 한 그루가 차지한다고 보는 바닥 반지름(m)입니다. 나무·바위 크기가
    /// 제각각이라 정확히 재지 않고, 랜드마크를 비켜 가기에 충분한 값으로 잡습니다.</summary>
    private const float ScatterFootprintRadius = 1.2f;

    private static readonly ePrefabId[] MountainVariants =
    {
        ePrefabId.BOUNDARY_MOUNTAIN_A, ePrefabId.BOUNDARY_MOUNTAIN_B,
    };

    /// <remarks>배치 수치는 <see cref="MapLayoutConfig"/>가 들고 있습니다. 예전에는 이
    /// 파일의 const로 흩어져 있었고 다른 Bootstrap과의 관계는 주석으로만 관리됐습니다.</remarks>
    public static void EnsureBuilt(PrefabFactory prefabs, MapLayoutConfig layout)
    {
        if (GameObject.Find("MapDressing") != null)
        {
            return;
        }

        if (layout.EnvironmentPrefab != null)
        {
            GameObject authored = Object.Instantiate(layout.EnvironmentPrefab);
            authored.name = "MapDressing";
            BuildLandmarks(prefabs, authored.transform, layout);
            Physics.SyncTransforms();
            return;
        }

        GameObject root = new GameObject("MapDressing");

        // 길을 먼저 정해야 풀과 장식이 그 자리를 비켜 갑니다. 형상은 난수를 쓰지 않으므로
        // 여기서 한 번 만들어 돌려 쓰면 모두가 같은 선을 봅니다.
        List<Vector3[]> paths = VillagePaths.Build(layout);
        GroundPathBootstrap.EnsureBuilt(layout, paths);

        // 바닥 결을 먼저 깔고 그 위에 서 있는 것들을 놓습니다.
        ScatterRing(prefabs, root.transform, layout.GroundDetailRing, GroundDetailVariants, layout, paths);
        ScatterRing(prefabs, root.transform, layout.RockFormationRing, RockFormationVariants, layout, paths);
        ScatterRing(prefabs, root.transform, layout.SmallDecorRing, SmallVariants, layout, paths);
        ScatterRing(prefabs, root.transform, layout.InnerTreeRing, TreeVariants, layout, paths);
        ScatterRing(prefabs, root.transform, layout.OuterTreeRing, TreeVariants, layout, paths);
        ScatterRing(prefabs, root.transform, layout.WindbreakRing, TreeVariants, layout, paths);

        BuildMountainBoundary(prefabs, root.transform, layout);
        BuildLandmarks(prefabs, root.transform, layout);

        // 풀밭은 포기마다 GameObject 를 두지 않고 메쉬로 구워서 따로 관리합니다.
        GrassFieldBootstrap.EnsureBuilt(prefabs, layout, paths);
    }

    /// <summary>모닥불·급수탑처럼 자리를 사람이 정한 것들을 놓습니다.
    /// 좌표는 <see cref="MapLayoutConfig.PlacedProps"/>가 들고 있고, 겹침은 그쪽
    /// 검증기가 인스펙터에서 미리 잡습니다.</summary>
    private static void BuildLandmarks(PrefabFactory prefabs, Transform parent, MapLayoutConfig layout)
    {
        foreach (MapLayoutConfig.PlacedProp prop in layout.PlacedProps)
        {
            if (prop.Prefab == ePrefabId.NONE) continue;

            Vector3 position = MapLayoutConfig.PositionOnRing(prop.Radius, prop.AngleDeg);
            GameObject instance = prefabs.Create(
                prop.Prefab, position, Quaternion.Euler(0f, prop.YawDeg, 0f));
            instance.transform.SetParent(parent, true);
        }
    }

    /// <summary>맵 가장자리를 "자연스러운 산과 나무로" 막는다 — 펜스 대신 실제 산 지형
    /// 프리팹(Synty PolygonNature 의 SM_Terrain_Mountain)을 원형으로 겹치게 둘러 세운다.
    /// 정사각형 바닥의 네 모서리까지 원형으로 감싸면 자연히 다 덮인다(모서리만 따로
    /// 처리할 필요 없음). 장식(DECOR_*)과 달리 산의 MeshCollider는 그대로 살아있어
    /// 실제로 플레이어/더미의 이동을 막는다. 60m 폭 산 14개를 반경 88m 원(둘레 약 553m)에
    /// 균등 배치하면 산 사이 중심 간격이 약 40m — 폭(60m)보다 좁아 이웃끼리 겹쳐서
    /// 빈틈이 없다. 폭은 프리팹 실측이 아니라 <see cref="ScaleToConfiguredWidth"/>가
    /// 설정값에 맞춰 준다.</summary>
    private static void BuildMountainBoundary(PrefabFactory prefabs, Transform parent, MapLayoutConfig layout)
    {
        int mountainCount = layout.MountainCount;
        float angleStepDeg = 360f / mountainCount;

        for (int i = 0; i < mountainCount; i++)
        {
            float angleDeg = i * angleStepDeg;
            Vector3 position = MapLayoutConfig.PositionOnRing(layout.MountainRingRadius, angleDeg);

            ePrefabId id = MountainVariants[i % MountainVariants.Length];
            float yaw = Random.Range(0f, 360f); // 산은 발자국이 거의 정사각형이라 방향을 섞어도 이가 안 뜬다.

            GameObject mountain = prefabs.Create(id, position, Quaternion.Euler(0f, yaw, 0f));
            ScaleToConfiguredWidth(mountain, layout.MountainWidth);
            mountain.transform.SetParent(parent, true);
        }
    }

    /// <summary>
    /// 산 하나를 <see cref="MapLayoutConfig.MountainWidth"/>에 맞춰 균일 스케일한다.
    ///
    /// 벽에 구멍이 나지 않는다는 보장은 "산 폭 &gt; 이웃 간격"에서 나오는데, 폭은 설정값
    /// (<c>MountainHalfWidth</c>)이고 실제 폭은 프리팹이 정한다. 둘이 어긋나면 검증기는
    /// 통과하는데 화면에는 틈이 보인다 — polyperfect(60m)에서 Synty(49m·39m)로 갈아
    /// 끼우면서 실제로 그럴 뻔했다. 여기서 실측해 맞추면 어떤 산 프리팹을 꽂아도
    /// 설정값이 곧 진실이 된다.
    /// </summary>
    private static void ScaleToConfiguredWidth(GameObject mountain, float targetWidth)
    {
        Renderer[] renderers = mountain.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        float measured = Mathf.Max(bounds.size.x, bounds.size.z);
        if (measured < 0.01f)
        {
            return;
        }

        mountain.transform.localScale *= targetWidth / measured;
    }

    private static void ScatterRing(
        PrefabFactory prefabs, Transform parent,
        MapLayoutConfig.ScatterRingSettings ring, ePrefabId[] pool, MapLayoutConfig layout,
        List<Vector3[]> paths)
    {
        for (int i = 0; i < ring.Count; i++)
        {
            float angleDeg = ring.AvoidHouseAngles
                ? PickAngleAwayFromHouses(layout)
                : Random.Range(0f, 360f);
            float radius = Random.Range(ring.RadiusMin, ring.RadiusMax);
            Vector3 position = MapLayoutConfig.PositionOnRing(radius, angleDeg);

            // 랜드마크 위에 나무가 자라면 안 된다. 몇 번 다시 뽑아 보고 그래도 겹치면
            // 이번 한 그루는 건너뛴다 - 무한 루프보다 한 그루 비는 편이 낫다.
            float footprint = ring.Footprint > 0f ? ring.Footprint : ScatterFootprintRadius;
            int retry = 0;
            while (IsBlocked(layout, paths, position, footprint) && retry < 12)
            {
                angleDeg = ring.AvoidHouseAngles
                    ? PickAngleAwayFromHouses(layout)
                    : Random.Range(0f, 360f);
                radius = Random.Range(ring.RadiusMin, ring.RadiusMax);
                position = MapLayoutConfig.PositionOnRing(radius, angleDeg);
                retry++;
            }
            if (IsBlocked(layout, paths, position, footprint)) continue;

            ePrefabId id = pool[Random.Range(0, pool.Length)];
            float yaw = Random.Range(0f, 360f);

            GameObject instance = prefabs.Create(id, position, Quaternion.Euler(0f, yaw, 0f));
            float scale = Random.Range(ring.ScaleMin, ring.ScaleMax);
            instance.transform.localScale = Vector3.one * scale;
            instance.transform.SetParent(parent, true);
        }
    }

    /// <summary>랜드마크 위이거나 길 위인 자리입니다. 나무가 길 한가운데 자라면
    /// 길이 끊겨 보이고, 실제로 지나다니는 데도 걸립니다.</summary>
    private static bool IsBlocked(
        MapLayoutConfig layout, List<Vector3[]> paths, Vector3 position, float footprint)
    {
        return layout.OverlapsPlacedProp(position, footprint)
            || VillagePaths.IsNearPath(paths, position, footprint);
    }

    /// <summary>집이 서 있는 방향을 비워 접근로와 정면 시야를 막지 않는다.
    /// 집 각도는 <see cref="MapLayoutConfig.HouseAnglesDeg"/>가 개수에서 계산하므로
    /// 집을 4채에서 늘려도 여기가 따로 어긋나지 않는다.</summary>
    private static float PickAngleAwayFromHouses(MapLayoutConfig layout)
    {
        float[] houseAngles = layout.HouseAnglesDeg;

        for (int attempt = 0; attempt < 20; attempt++)
        {
            float angleDeg = Random.Range(0f, 360f);
            bool tooClose = false;
            foreach (float houseAngle in houseAngles)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(angleDeg, houseAngle)) < layout.HouseClearanceDeg)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                return angleDeg;
            }
        }

        // 20번 시도해도 못 찾으면(사실상 발생 안 함) 오두막 사이 중간 각도로 대체.
        return 45f;
    }
}
