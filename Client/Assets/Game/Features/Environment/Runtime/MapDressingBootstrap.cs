using UnityEngine;

/// <summary>
/// 마을을 순수하게 그래픽으로만 꾸미는 장식(나무/덤불/바위)입니다. 콜라이더가 없어
/// 플레이어/물리와 전혀 상호작용하지 않습니다 — 게임플레이에 영향을 주지 않는 배경
/// 장식만 그려달라는 요청에 따른 것입니다. 그림 스테이션 링(반경 3.2m), 낮/밤 콘솔
/// (반경 8m, 225도), 더미 표적 스폰(반경 9m, 45/135/315도), 오두막(반경 42m)과 겹치지
/// 않는 자리에만 배치합니다.
///
/// ASSET_분류기준문서: 씬 시작 시 한 번만 배치되고 다시 생성/제거되지 않는 오브젝트라
/// COTTAGE/PAINTING_STATION과 같은 분류(PrefabFactory.Create) — Pool 대상이 아닙니다.
/// </summary>
public static class MapDressingBootstrap
{
    private static readonly (float radius, float angleDeg, ePrefabId id, float yaw)[] Layout =
    {
        (13f, 20f, ePrefabId.DECOR_TREE, 12f),
        (15f, 70f, ePrefabId.DECOR_TREE, 200f),
        (12f, 110f, ePrefabId.DECOR_TREE, 88f),
        (16f, 160f, ePrefabId.DECOR_TREE, 300f),
        (13f, 250f, ePrefabId.DECOR_TREE, 40f),
        (15f, 290f, ePrefabId.DECOR_TREE, 170f),
        (26f, 35f, ePrefabId.DECOR_TREE, 5f),
        (28f, 100f, ePrefabId.DECOR_TREE, 220f),
        (27f, 195f, ePrefabId.DECOR_TREE, 60f),
        (29f, 330f, ePrefabId.DECOR_TREE, 140f),

        (10f, 0f, ePrefabId.DECOR_BUSH, 0f),
        (11f, 55f, ePrefabId.DECOR_BUSH, 0f),
        (10f, 140f, ePrefabId.DECOR_BUSH, 0f),
        (12f, 210f, ePrefabId.DECOR_BUSH, 0f),
        (11f, 275f, ePrefabId.DECOR_BUSH, 0f),
        (11f, 315f, ePrefabId.DECOR_BUSH, 0f),

        (18f, 10f, ePrefabId.DECOR_ROCK, 0f),
        (20f, 130f, ePrefabId.DECOR_ROCK, 0f),
        (19f, 180f, ePrefabId.DECOR_ROCK, 0f),
        (21f, 305f, ePrefabId.DECOR_ROCK, 0f),
    };

    public static void EnsureBuilt(PrefabFactory prefabs)
    {
        if (GameObject.Find("MapDressing") != null)
        {
            return;
        }

        GameObject root = new GameObject("MapDressing");

        for (int i = 0; i < Layout.Length; i++)
        {
            (float radius, float angleDeg, ePrefabId id, float yaw) entry = Layout[i];
            float angleRad = entry.angleDeg * Mathf.Deg2Rad;
            Vector3 position = new Vector3(
                Mathf.Cos(angleRad) * entry.radius, 0f, Mathf.Sin(angleRad) * entry.radius);

            GameObject instance = prefabs.Create(entry.id, position, Quaternion.Euler(0f, entry.yaw, 0f));
            instance.transform.SetParent(root.transform, true);
        }
    }
}
