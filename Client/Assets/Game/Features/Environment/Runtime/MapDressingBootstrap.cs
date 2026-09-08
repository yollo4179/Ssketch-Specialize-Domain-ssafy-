using UnityEngine;

/// <summary>
/// 마을을 순수하게 그래픽으로만 꾸미는 장식(나무/덤불/바위/버섯/꽃)입니다. Low Poly Ultimate
/// Pack(Assets/polyperfect) 실제 에셋을 씁니다 — 이전엔 프리미티브로 직접 만든
/// DECOR_TREE/ROCK/BUSH를 썼지만, 실제 에셋 팩을 받은 뒤로는 그걸로 교체합니다. 콜라이더가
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

    private static readonly ePrefabId[] TreeVariants =
    {
        ePrefabId.DECOR_TREE_OAK, ePrefabId.DECOR_TREE_ROUND,
        ePrefabId.DECOR_TREE_CONIFER, ePrefabId.DECOR_TREE_BIRCH,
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

        GameObject root = new GameObject("MapDressing");

        ScatterRing(prefabs, root.transform, layout.SmallDecorRing, SmallVariants, layout);
        ScatterRing(prefabs, root.transform, layout.InnerTreeRing, TreeVariants, layout);
        ScatterRing(prefabs, root.transform, layout.OuterTreeRing, TreeVariants, layout);
        ScatterRing(prefabs, root.transform, layout.WindbreakRing, TreeVariants, layout);

        BuildMountainBoundary(prefabs, root.transform, layout);
        BuildLandmarks(prefabs, root.transform, layout);
    }

    /// <summary>우물·물레방아처럼 자리를 사람이 정한 것들을 놓습니다.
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
    /// 프리팹(Terrains_M)을 원형으로 겹치게 둘러 세운다. 정사각형 바닥(110x110)의
    /// 네 모서리까지 원형으로 감싸면 자연히 다 덮인다(모서리만 따로 처리할 필요 없음).
    /// 장식(DECOR_*)과 달리 산의 MeshCollider는 그대로 살아있어 실제로 플레이어/더미의
    /// 이동을 막는다. 60m 폭 산 14개를 반경 78m 원(둘레 약 490m)에 균등 배치하면 산
    /// 사이 중심 간격이 약 35m — 폭(60m)보다 좁아 이웃끼리 겹쳐서 빈틈이 없다.</summary>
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
            mountain.transform.SetParent(parent, true);
        }
    }

    private static void ScatterRing(
        PrefabFactory prefabs, Transform parent,
        MapLayoutConfig.ScatterRingSettings ring, ePrefabId[] pool, MapLayoutConfig layout)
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
            int retry = 0;
            while (layout.OverlapsPlacedProp(position, ScatterFootprintRadius) && retry < 12)
            {
                angleDeg = ring.AvoidHouseAngles
                    ? PickAngleAwayFromHouses(layout)
                    : Random.Range(0f, 360f);
                radius = Random.Range(ring.RadiusMin, ring.RadiusMax);
                position = MapLayoutConfig.PositionOnRing(radius, angleDeg);
                retry++;
            }
            if (layout.OverlapsPlacedProp(position, ScatterFootprintRadius)) continue;

            ePrefabId id = pool[Random.Range(0, pool.Length)];
            float yaw = Random.Range(0f, 360f);

            GameObject instance = prefabs.Create(id, position, Quaternion.Euler(0f, yaw, 0f));
            float scale = Random.Range(ring.ScaleMin, ring.ScaleMax);
            instance.transform.localScale = Vector3.one * scale;
            instance.transform.SetParent(parent, true);
        }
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
