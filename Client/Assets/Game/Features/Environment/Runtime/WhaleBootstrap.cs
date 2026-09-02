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

    // 마을 코어(설치물 구역)와 산 경계 사이 하늘에 흩뿌린다 — 어차피 4~6m 상공을
    // 떠다녀 지상 오브젝트와 겹치지 않는다. 반경은 MapLayoutConfig가 들고 있다.
    public static void EnsureBuilt(PrefabFactory prefabs, MapLayoutConfig layout)
    {
        if (Object.FindFirstObjectByType<WanderingWhale>() != null)
        {
            return;
        }

        GameObject root = new GameObject("Whales");

        for (int i = 0; i < WhaleVariants.Length; i++)
        {
            float angleDeg = i * (360f / WhaleVariants.Length);
            float radius = Random.Range(layout.WhaleSpawnRadiusMin, layout.WhaleSpawnRadiusMax);
            Vector3 position = MapLayoutConfig.PositionOnRing(radius, angleDeg);

            GameObject whale = prefabs.Create(WhaleVariants[i], position, Quaternion.identity);
            whale.transform.SetParent(root.transform, true);

            WanderingWhale wander = whale.AddComponent<WanderingWhale>();
            wander.Configure(
                Random.Range(layout.WhaleRoamRadiusMin, layout.WhaleRoamRadiusMax),
                layout.WhaleHoverHeight);

            // CatBootstrap과 같은 이유로 배회 컴포넌트 뒤에 붙인다.
            MakeHittable(prefabs, whale, starHeight: 1.95f, displayName: "하늘고래");
        }
    }
    /// <summary>
    /// 맞으면 기절하고 밀려나게, 그리고 <b>집어 들 수 있게</b> 만듭니다 —
    /// 더미(PF_DummyTarget)·그림과 같은 구성입니다.
    ///
    /// 더미는 프리팹에 <see cref="StunReaction"/>이 박혀 있지만, 여기 대상들은 서드파티
    /// 원본 프리팹을 건드리지 않는다는 방침이라 런타임에 붙이고 이펙트를 넘겨줍니다.
    /// </summary>
    private static void MakeHittable(
        PrefabFactory prefabs, GameObject target, float starHeight, string displayName)
    {
        if (target.GetComponent<StunnableActor>() == null)
        {
            target.AddComponent<StunnableActor>();
        }

        // 그림을 옮기는 것과 같은 경로(E 집기 / R 던지기)를 그대로 씁니다 — 잡는 동작을
        // 따로 만들면 조작이 두 가지가 되고, 이미 되는 것을 두 번 만드는 셈입니다.
        if (target.GetComponent<CarryableObject>() == null)
        {
            target.AddComponent<CarryableObject>().Configure(displayName);
        }

        if (target.GetComponent<StunReaction>() != null)
        {
            return;
        }

        StunReaction reaction = target.AddComponent<StunReaction>();

        // 이펙트를 못 찾아도 기절 판정 자체는 돌아갑니다(팩이 없는 저장소 대비).
        prefabs.TryGetPrefab(ePrefabId.FX_STUN_STARS, out GameObject stars);
        reaction.Configure(stars, starHeight);
    }

}
