using UnityEngine;

/// <summary>
/// Suriyun Whale 팩의 색상 변형 25종 전부를 맵 위에 풀어놓고 자유롭게 배회하게 합니다.
/// 원본 프리팹(Assets/ThirdParty/Suriyun/Whale)은 건드리지 않고, 생성한 인스턴스에만
/// 런타임으로 <see cref="WanderingWhale"/>(및 그게 요구하는 Rigidbody/CapsuleCollider)를
/// 붙입니다 — 벤더 에셋 원본은 그대로 두고 동작만 이 프로젝트 쪽에서 얹는 방식.
///
/// ASSET_분류기준문서: 죽거나 다시 생성되지 않고 씬 내내 하나로 살아있는 대상이라
/// PrefabFactory.Create()로 한 번만 만듭니다(DUMMY_TARGET과 같은 분류).
/// </summary>
public static class WhaleBootstrap
{
    private static readonly ePrefabId[] WhaleVariants =
    {
        ePrefabId.WHALE_01, ePrefabId.WHALE_02, ePrefabId.WHALE_03, ePrefabId.WHALE_04,
        ePrefabId.WHALE_05, ePrefabId.WHALE_06, ePrefabId.WHALE_07, ePrefabId.WHALE_08,
        ePrefabId.WHALE_09, ePrefabId.WHALE_10, ePrefabId.WHALE_11, ePrefabId.WHALE_12,
        ePrefabId.WHALE_13, ePrefabId.WHALE_14, ePrefabId.WHALE_15, ePrefabId.WHALE_16,
        ePrefabId.WHALE_17, ePrefabId.WHALE_18, ePrefabId.WHALE_19, ePrefabId.WHALE_20,
        ePrefabId.WHALE_21, ePrefabId.WHALE_22, ePrefabId.WHALE_23, ePrefabId.WHALE_24,
        ePrefabId.WHALE_25,
    };

    // 마을 코어(그림 스테이션/더미/콘솔/핵버튼, 반경 10m 이내)와 산 경계(반경 48m 안쪽
    // 면)를 피해 그 사이 하늘에 흩뿌린다 — 어차피 4~6m 상공을 떠다녀 지상 오브젝트와
    // 겹치지 않는다.
    private const float SpawnRadiusMin = 16f;
    private const float SpawnRadiusMax = 40f;
    private const float RoamRadiusMin = 8f;
    private const float RoamRadiusMax = 14f;

    public static void EnsureBuilt(PrefabFactory prefabs)
    {
        if (Object.FindFirstObjectByType<WanderingWhale>() != null)
        {
            return;
        }

        GameObject root = new GameObject("Whales");

        for (int i = 0; i < WhaleVariants.Length; i++)
        {
            float angleDeg = i * (360f / WhaleVariants.Length);
            float angleRad = angleDeg * Mathf.Deg2Rad;
            float radius = Random.Range(SpawnRadiusMin, SpawnRadiusMax);
            Vector3 position = new Vector3(Mathf.Cos(angleRad) * radius, 0f, Mathf.Sin(angleRad) * radius);

            GameObject whale = prefabs.Create(WhaleVariants[i], position, Quaternion.identity);
            whale.transform.SetParent(root.transform, true);

            WanderingWhale wander = whale.AddComponent<WanderingWhale>();
            wander.Configure(Random.Range(RoamRadiusMin, RoamRadiusMax));
        }
    }
}
