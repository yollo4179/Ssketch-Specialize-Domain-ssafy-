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

    // 오두막 4채가 서 있는 각도(BuildVillage와 동일) — 이 방향은 오두막 인접대에서 비워
    // 접근로와 정면 시야를 막지 않는다.
    private static readonly float[] HouseAngles = { 0f, 90f, 180f, 270f };
    private const float HouseClearanceDeg = 20f;

    private static readonly ePrefabId[] MountainVariants =
    {
        ePrefabId.BOUNDARY_MOUNTAIN_A, ePrefabId.BOUNDARY_MOUNTAIN_B,
    };

    // 산 프리팹(Terrain_Mountain_Range/Terrain_Mountains) 메쉬 로컬 바운즈가 피벗 중심
    // 기준 X/Z 각각 -30~30(60m 폭, 정사각형에 가까운 발자국) — 중심을 안쪽 경계보다
    // MountainHalfWidth만큼 바깥으로 밀면 산의 안쪽 면이 정확히 그 경계에 걸린다.
    private const float MountainHalfWidth = 30f;
    private const float MountainInnerEdgeRadius = 48f; // 나무 스캐터(10~53m)와 자연스럽게 이어지는 지점
    private const float MountainRingRadius = MountainInnerEdgeRadius + MountainHalfWidth;
    private const int MountainCount = 14; // 60m 폭 산이 둘레(2πR)를 넉넉히 겹치며 두르는 개수

    public static void EnsureBuilt(PrefabFactory prefabs)
    {
        if (GameObject.Find("MapDressing") != null)
        {
            return;
        }

        GameObject root = new GameObject("MapDressing");

        ScatterRing(prefabs, root.transform, 10f, 20f, 26, SmallVariants, 0.8f, 1.4f, false);
        ScatterRing(prefabs, root.transform, 20f, 34f, 30, TreeVariants, 0.85f, 1.25f, false);
        ScatterRing(prefabs, root.transform, 36f, 48f, 34, TreeVariants, 0.9f, 1.3f, true);
        ScatterRing(prefabs, root.transform, 44f, 50f, 22, TreeVariants, 0.95f, 1.35f, false); // 산 바로 앞 방풍림(빈틈 보강)

        BuildMountainBoundary(prefabs, root.transform);
    }

    /// <summary>맵 가장자리를 "자연스러운 산과 나무로" 막는다 — 펜스 대신 실제 산 지형
    /// 프리팹(Terrains_M)을 원형으로 겹치게 둘러 세운다. 정사각형 바닥(110x110)의
    /// 네 모서리까지 원형으로 감싸면 자연히 다 덮인다(모서리만 따로 처리할 필요 없음).
    /// 장식(DECOR_*)과 달리 산의 MeshCollider는 그대로 살아있어 실제로 플레이어/더미의
    /// 이동을 막는다. 60m 폭 산 14개를 반경 78m 원(둘레 약 490m)에 균등 배치하면 산
    /// 사이 중심 간격이 약 35m — 폭(60m)보다 좁아 이웃끼리 겹쳐서 빈틈이 없다.</summary>
    private static void BuildMountainBoundary(PrefabFactory prefabs, Transform parent)
    {
        float angleStepDeg = 360f / MountainCount;

        for (int i = 0; i < MountainCount; i++)
        {
            float angleDeg = i * angleStepDeg;
            float angleRad = angleDeg * Mathf.Deg2Rad;
            Vector3 position = new Vector3(
                Mathf.Cos(angleRad) * MountainRingRadius, 0f, Mathf.Sin(angleRad) * MountainRingRadius);

            ePrefabId id = MountainVariants[i % MountainVariants.Length];
            float yaw = Random.Range(0f, 360f); // 산은 발자국이 거의 정사각형이라 방향을 섞어도 이가 안 뜬다.

            GameObject mountain = prefabs.Create(id, position, Quaternion.Euler(0f, yaw, 0f));
            mountain.transform.SetParent(parent, true);
        }
    }

    private static void ScatterRing(
        PrefabFactory prefabs, Transform parent, float radiusMin, float radiusMax,
        int count, ePrefabId[] pool, float scaleMin, float scaleMax, bool avoidHouseAngles)
    {
        for (int i = 0; i < count; i++)
        {
            float angleDeg = avoidHouseAngles ? PickAngleAwayFromHouses() : Random.Range(0f, 360f);
            float radius = Random.Range(radiusMin, radiusMax);
            float angleRad = angleDeg * Mathf.Deg2Rad;
            Vector3 position = new Vector3(Mathf.Cos(angleRad) * radius, 0f, Mathf.Sin(angleRad) * radius);

            ePrefabId id = pool[Random.Range(0, pool.Length)];
            float yaw = Random.Range(0f, 360f);

            GameObject instance = prefabs.Create(id, position, Quaternion.Euler(0f, yaw, 0f));
            float scale = Random.Range(scaleMin, scaleMax);
            instance.transform.localScale = Vector3.one * scale;
            instance.transform.SetParent(parent, true);
        }
    }

    private static float PickAngleAwayFromHouses()
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            float angleDeg = Random.Range(0f, 360f);
            bool tooClose = false;
            foreach (float houseAngle in HouseAngles)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(angleDeg, houseAngle)) < HouseClearanceDeg)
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
