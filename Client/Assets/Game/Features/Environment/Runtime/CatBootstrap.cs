using UnityEngine;

/// <summary>
/// Suriyun Pspsps Cat 팩의 색상 변형 10종 전부를 맵 위에 풀어놓고 자유롭게 배회하게
/// 합니다. WhaleBootstrap과 같은 방식 — 원본 프리팹은 건드리지 않고(단, 빠진 애니메이터
/// 컨트롤러만 에디터에서 한 번 채워둠 — CatAnimatorSetup 참고), 생성한 인스턴스에만
/// 런타임으로 <see cref="WanderingCat"/>을 붙입니다.
/// </summary>
public static class CatBootstrap
{
    private static readonly ePrefabId[] CatVariants =
    {
        ePrefabId.CAT_00, ePrefabId.CAT_01, ePrefabId.CAT_02, ePrefabId.CAT_03, ePrefabId.CAT_04,
        ePrefabId.CAT_05, ePrefabId.CAT_06, ePrefabId.CAT_07, ePrefabId.CAT_08, ePrefabId.CAT_09,
    };

    // 고래는 하늘, 고양이는 땅 — 마을 코어(반경 10m)와 그림 스테이션/더미/콘솔/핵버튼을
    // 피해 안쪽 잔디밭(반경 12~30m)에 흩뿌린다. 나무/덤불 장식과 겹쳐도 콜라이더로 알아서
    // 방향을 바꾸니 문제없다.
    private const float SpawnRadiusMin = 12f;
    private const float SpawnRadiusMax = 30f;
    private const float RoamRadiusMin = 5f;
    private const float RoamRadiusMax = 9f;

    public static void EnsureBuilt(PrefabFactory prefabs)
    {
        if (Object.FindFirstObjectByType<WanderingCat>() != null)
        {
            return;
        }

        GameObject root = new GameObject("Cats");

        for (int i = 0; i < CatVariants.Length; i++)
        {
            float angleDeg = i * (360f / CatVariants.Length);
            float angleRad = angleDeg * Mathf.Deg2Rad;
            float radius = Random.Range(SpawnRadiusMin, SpawnRadiusMax);
            Vector3 position = new Vector3(Mathf.Cos(angleRad) * radius, 0.5f, Mathf.Sin(angleRad) * radius);

            GameObject cat = prefabs.Create(CatVariants[i], position, Quaternion.identity);
            cat.transform.SetParent(root.transform, true);

            WanderingCat wander = cat.AddComponent<WanderingCat>();
            wander.Configure(Random.Range(RoamRadiusMin, RoamRadiusMax));
        }
    }
}
