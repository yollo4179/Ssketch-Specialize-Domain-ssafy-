using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 오두막 안을 가구로 채웁니다. <see cref="HouseDoorSplitter"/>가 만들어 둔 빈
/// <c>Interior</c> 컨테이너 밑에 <c>Furniture</c> 를 짓고 그 안에 폴리퍼펙트 가구
/// 프리팹을 중첩 프리팹으로 얹습니다.
///
/// <b>왜 도구인가.</b> 손으로 프리팹을 열어 끌어다 놓으면 두 가지가 깨집니다.
/// 1) <c>HouseDoorSplitter.SplitAll</c> 이 <c>Interior</c> 를 통째로 지우고 다시 만듭니다
///    (같은 파일 420행). 문 분리를 다시 돌리는 순간 가구가 전부 사라지므로, 그 뒤에
///    이 메뉴를 한 번 더 눌러 복구할 수 있어야 합니다.
/// 2) 좌표를 눈대중으로 잡으면 벽을 뚫거나 문 앞을 막습니다. 아래 표의 수치는 실측한
///    실내 상자 안에서 계산한 것이라 근거가 남습니다.
///
/// <b>실측값</b>(프리뷰 씬에서 <c>Physics.queriesHitBackfaces</c> 켜고 레이캐스트):
///   Small — 바닥 y=1.02, x -1.69~1.88, z -0.74~3.08, 천장 4.67, 문 구멍 -Z(x 약 -0.5)
///   Big   — 바닥 y=1.20, x -3.80~4.00, z -3.50~4.69, 천장 6.88, 문 구멍 -Z 중앙(2짝)
/// 두 오두막 모두 기둥 위에 올라앉은 구조라 바닥이 지면(y=0)이 아닙니다. 가구 y 는
/// 지면이 아니라 그 바닥 높이에서 시작합니다.
///
/// <b>문 앞은 비웁니다.</b> 들어오자마자 가구에 막히면 "들어갈 수 있는 집"이 아닙니다.
/// Small 은 x -1.2~0.2 / z -0.74~0.6, Big 은 x -1.2~1.2 / z -3.5~-1.0 을 통로로 둡니다.
///
/// 가구는 <c>Assets/ThirdPartyUsed/</c> 에 반출된 것만 씁니다(Docs/THIRD_PARTY_ASSETS.md).
/// <c>Assets/ThirdParty/</c> 는 .gitignore 대상이라 팀원 PC 에서 Missing Prefab 이 됩니다.
/// </summary>
public static class CottageInteriorBuilder
{
    private const string UsedPrefabs =
        "Assets/ThirdPartyUsed/polyperfect/Low Poly Ultimate Pack/_M/Prefabs_M/";

    /// <summary>가구 한 점의 배치입니다. 좌표는 오두막 루트 로컬입니다.</summary>
    private struct Placement
    {
        public string Asset;
        public Vector3 Pos;
        public float Yaw;

        public Placement(string asset, float x, float y, float z, float yaw = 0f)
        {
            Asset = asset;
            Pos = new Vector3(x, y, z);
            Yaw = yaw;
        }
    }

    /// <summary>Small 오두막(실내 약 3.6 x 3.8m, 바닥 y=1.02).
    /// 화가의 작업실 겸 살림 — 문 왼쪽에 이젤과 물감, 안쪽에 침대와 책장을 둡니다.
    /// 가구는 Fantasy_M 목재 계열입니다. Furniture_M 의 흰색 모던 가구는 통나무집
    /// 톤과 맞지 않아 뺐습니다(Docs/ASSET_SELECTION.md 「색이 안 맞을 때」와 같은 문제).</summary>
    private static readonly Placement[] SmallLayout =
    {
        // 침대를 뒷벽에 가로로 눕혀 방 앞쪽 절반을 통째로 비웁니다. 세로로 놓으면
        // 콜라이더 둘레 0.3m(플레이어 반지름)까지 못 지나가 보행 면적이 2.4m2 로
        // 줄었습니다 — 3.6 x 3.8m 방에서는 가구 하나가 동선을 좌우합니다.
        new Placement(UsedPrefabs + "Fantasy_M/Bed_Wood.prefab", 0.60f, 1.02f, 2.45f, 90f),
        new Placement(UsedPrefabs + "Fantasy_M/Carpet.prefab", 0.10f, 1.03f, 0.80f),
        new Placement(UsedPrefabs + "Furniture_M/Stand_Easel_Canvas_Vertical_Nature.prefab", -1.28f, 1.02f, 1.40f, 90f),
        new Placement(UsedPrefabs + "Fantasy_M/Chair_Wood.prefab", 1.45f, 1.02f, 0.90f, 250f),
        new Placement(UsedPrefabs + "Fantasy_M/Candlestick.prefab", 1.55f, 1.02f, -0.35f),
        new Placement(UsedPrefabs + "Fantasy_M/Books_Pile.prefab", -1.45f, 1.02f, 2.60f),
        new Placement(UsedPrefabs + "Construction_M/Bucket_Paint_Medium.prefab", -1.45f, 1.02f, 2.15f, 20f),
        new Placement(UsedPrefabs + "Construction_M/Can_Paint.prefab", -1.30f, 1.02f, 0.55f),
        new Placement(UsedPrefabs + "Construction_M/Can_Paint.prefab", -1.15f, 1.02f, 0.35f, 40f),

        // 벽걸이 — 오른쪽 벽(x=1.88)
        new Placement(UsedPrefabs + "Furniture_M/Picture_Nature_Mountains.prefab", 1.83f, 2.77f, 0.90f, 270f),
    };

    /// <summary>Big 오두막(실내 약 7.8 x 8.2m, 바닥 y=1.20).
    /// 넓으니 왼쪽을 작업 구역(이젤 2대·물감·소파), 오른쪽을 생활 구역
    /// (침대·식탁·책장)으로 나눕니다. 실내 난방기는 넣지 않았습니다 — 이 팩의
    /// Fireplace 2종은 모두 야외 모닥불이라 나무집 안에 두면 어색합니다.
    /// 대신 촛대와 샹들리에로 불빛을 냅니다.</summary>
    private static readonly Placement[] BigLayout =
    {
        new Placement(UsedPrefabs + "Fantasy_M/Carpet.prefab", 0.20f, 1.21f, 1.30f),
        new Placement(UsedPrefabs + "Fantasy_M/Bed_Big_Wood.prefab", 2.90f, 1.20f, 3.50f),
        new Placement(UsedPrefabs + "Fantasy_M/Library_Books.prefab", -1.60f, 1.20f, 4.40f, 180f),
        new Placement(UsedPrefabs + "Fantasy_M/Library_Books.prefab", 3.70f, 1.20f, 0.60f, 90f),
        new Placement(UsedPrefabs + "Furniture_M/Sofa.prefab", -2.60f, 1.20f, 1.90f, 90f),
        new Placement(UsedPrefabs + "Fantasy_M/Table_Wood.prefab", 2.40f, 1.20f, -1.20f),
        new Placement(UsedPrefabs + "Fantasy_M/Chair_Wood.prefab", 2.40f, 1.20f, -0.30f, 180f),
        new Placement(UsedPrefabs + "Fantasy_M/Chair_Wood.prefab", 2.40f, 1.20f, -2.10f),
        new Placement(UsedPrefabs + "Furniture_M/Stand_Easel_Canvas_Horizontal_Blank.prefab", -2.90f, 1.20f, -1.20f, 60f),
        new Placement(UsedPrefabs + "Furniture_M/Stand_Easel_Standing.prefab", -3.10f, 1.20f, 0.20f, 75f),
        new Placement(UsedPrefabs + "Construction_M/Bucket_Paint_Medium.prefab", -2.05f, 1.20f, -0.20f, 15f),
        new Placement(UsedPrefabs + "Construction_M/Can_Paint.prefab", -2.60f, 1.20f, -0.30f),
        new Placement(UsedPrefabs + "Construction_M/Can_Paint.prefab", -2.45f, 1.20f, -0.05f, 30f),
        new Placement(UsedPrefabs + "Fantasy_M/Chest.prefab", 3.30f, 1.20f, -2.30f),
        new Placement(UsedPrefabs + "Fantasy_M/Crate_Box.prefab", -3.20f, 1.20f, 3.60f),
        new Placement(UsedPrefabs + "Fantasy_M/Kettle.prefab", -2.10f, 1.29f, 3.90f),
        new Placement(UsedPrefabs + "Fantasy_M/Jar_Big.prefab", -0.20f, 1.20f, 4.30f),
        new Placement(UsedPrefabs + "Fantasy_M/Books_Pile.prefab", 1.60f, 1.20f, 4.35f),
        new Placement(UsedPrefabs + "Fantasy_M/Candlestick.prefab", -3.40f, 1.20f, -2.60f),
        new Placement(UsedPrefabs + "Fantasy_M/Candlestick.prefab", 3.60f, 1.20f, -3.00f),

        // 천장에 매다는 것 — 바닥 1.20 위 3.0m
        new Placement(UsedPrefabs + "Fantasy_M/Chandelier.prefab", 0.20f, 4.20f, 1.00f),

        // 벽걸이 — 뒷벽(z=4.69)과 왼쪽 벽(x=-3.80)
        new Placement(UsedPrefabs + "Furniture_M/Picture_Nature_Mountains.prefab", 0.80f, 3.00f, 4.62f, 180f),
        new Placement(UsedPrefabs + "Fantasy_M/Picture_Frame.prefab", -3.75f, 3.10f, 1.60f, 90f),
    };

    private const string SmallCottage = "Assets/Game/Features/Drawing/Prefabs/PF_CottageCabin_Small.prefab";
    private const string BigCottage = "Assets/Game/Features/Drawing/Prefabs/PF_CottageCabin_Big.prefab";

    [MenuItem("Tools/Third Party/7. 오두막 실내 가구 배치")]
    private static void BuildAll()
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine(Build(SmallCottage, SmallLayout));
        report.AppendLine(Build(BigCottage, BigLayout));
        AssetDatabase.SaveAssets();
        LogPrinter.Log(LogTag.CottageInterior, "[CottageInterior] 배치 완료\n" + report);
    }

    /// <summary>오두막 프리팹 하나를 열어 <c>Interior/Furniture</c> 를 다시 짓습니다.
    /// 이미 있으면 지우고 새로 만들므로 몇 번을 눌러도 같은 결과가 됩니다.</summary>
    private static string Build(string cottagePath, IReadOnlyList<Placement> layout)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(cottagePath);
        if (root == null)
        {
            return cottagePath + " : 프리팹을 열지 못했습니다.";
        }

        try
        {
            Transform interior = root.transform.Find("Interior");
            if (interior == null)
            {
                return cottagePath + " : Interior 가 없습니다. 먼저 "
                    + "Tools > Third Party > 6. 오두막 문 분리 를 실행하십시오.";
            }

            Transform old = interior.Find("Furniture");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            var furniture = new GameObject("Furniture");
            furniture.transform.SetParent(interior, false);

            int placed = 0;
            var missing = new List<string>();
            foreach (Placement p in layout)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(p.Asset);
                if (source == null)
                {
                    missing.Add(p.Asset);
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, furniture.transform);
                instance.transform.localPosition = p.Pos;
                instance.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
                placed++;
            }

            PrefabUtility.SaveAsPrefabAsset(root, cottagePath);

            string line = System.IO.Path.GetFileNameWithoutExtension(cottagePath)
                + " : 가구 " + placed + "/" + layout.Count + "점 배치";
            if (missing.Count > 0)
            {
                line += "\n  못 찾은 에셋(반출 안 됨?): " + string.Join(", ", missing.ToArray());
            }

            return line;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
