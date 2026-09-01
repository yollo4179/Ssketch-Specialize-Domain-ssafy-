using UnityEngine;

/// <summary>
/// 고양이를 맵 위에 풀어놓고 자유롭게 배회하게 합니다. 생성한 인스턴스에만 런타임으로
/// <see cref="WanderingCat"/>을 붙입니다(WhaleBootstrap과 같은 방식).
///
/// 예전에는 서드파티 Suriyun Pspsps Cat 팩의 색상 변형 10종(CAT_00~09)을 썼습니다.
/// 지금은 직접 만든 BlackCat 하나로 교체했습니다
/// (<c>ProjectDocs/Design/BLACKCAT_MODELING.md</c>). 애니메이터 계약이 같아서
/// (<c>animation</c> 정수: 44 = Idle, 48 = Walk) <see cref="WanderingCat"/>은 손대지
/// 않았습니다.
/// </summary>
public static class CatBootstrap
{
    /// <summary>맵에 풀어놓는 고양이 수입니다. 예전 팩이 색상 변형 10종이라 10마리였고,
    /// 밀도가 적당해서 그대로 둡니다.</summary>
    private const int CatCount = 10;

    // 고래는 하늘, 고양이는 땅 — 마을 코어(설치물 구역) 밖 잔디밭에 흩뿌린다.
    // 나무/덤불 장식과 겹쳐도 콜라이더로 알아서 방향을 바꾸니 문제없다.
    // 반경은 MapLayoutConfig가 들고 있고, 코어를 침범하면 그쪽 검증기가 경고한다.
    public static void EnsureBuilt(PrefabFactory prefabs, MapLayoutConfig layout)
    {
        if (Object.FindFirstObjectByType<WanderingCat>() != null)
        {
            return;
        }

        GameObject root = new GameObject("Cats");

        for (int i = 0; i < CatCount; i++)
        {
            float angleDeg = i * (360f / CatCount);
            float radius = Random.Range(layout.CatSpawnRadiusMin, layout.CatSpawnRadiusMax);
            Vector3 position = MapLayoutConfig.PositionOnRing(radius, angleDeg);
            position.y = 0.5f;

            GameObject cat = prefabs.Create(ePrefabId.CAT_BLACK, position, Quaternion.identity);
            cat.transform.SetParent(root.transform, true);

            WanderingCat wander = cat.AddComponent<WanderingCat>();
            wander.Configure(Random.Range(layout.CatRoamRadiusMin, layout.CatRoamRadiusMax));

            // 발이 지면에 붙어 보이게 걷기 재생 속도를 실제 이동 속도에 맞춥니다.
            // 0.322는 Blender 빌드가 출력한 "한 주기 보폭"입니다.
            Animator animator = cat.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.gameObject.AddComponent<LocomotionAnimatorSync>().Configure(0.322f);
            }

            // 배회 컴포넌트를 먼저 붙인 <b>뒤에</b> 붙인다. StunnableActor는 Awake에서
            // 현재 회전 제약을 "기본값"으로 기억해 두었다가 넘어짐이 끝나면 되돌리는데,
            // 순서가 반대면 WanderingCat이 제약을 걸기 전 상태(제약 없음)를 기억해서
            // 한 번 넘어진 고양이가 영영 옆으로 누운 채로 남는다.
            MakeHittable(prefabs, cat, starHeight: 1.2f, displayName: "고양이");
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
