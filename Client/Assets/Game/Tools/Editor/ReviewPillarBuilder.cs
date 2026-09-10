#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 아침 평가용 전시 기둥(<c>PF_ReviewPillar</c>)과 그 재질을 만듭니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>팩에서 고르지 않고 만드는 이유</b>는 현대 미술관 기둥이 팩에 없기 때문입니다.
/// polyperfect 의 기둥은 전부 도리아·이오니아·코린트·이집트·시골 담장이고, Synty 는
/// 자연물 팩입니다. 미술관 기둥은 결국 <b>모서리가 살아 있는 흰 상자</b>라 프리미티브로
/// 만드는 편이 정확하고 폴리곤도 훨씬 적습니다.
/// </para>
/// <para>
/// <b>런타임이 아니라 에디터에서 굽는 이유</b>는 재질 때문입니다. 런타임에
/// <c>new Material(Shader.Find(...))</c> 로 만들면 배칭이 깨지고 셰이더가 빌드에서
/// 스트립될 수 있습니다(하늘 작업에서 실제로 겪은 문제). 에셋으로 두면 프리팹이
/// 참조하므로 빌드에 확실히 들어갑니다.
/// </para>
/// <para>
/// 크기는 <c>ReviewPillar</c> 가 그림을 거는 높이에 맞춰져 있습니다 — 첫 층 1.35m,
/// 그림 반높이 0.58m 이므로 그림은 0.77~1.93m 를 차지합니다. 몸통을 2.35m 까지 올려
/// 그림 뒤가 비지 않게 하고, 갓은 그 위에 얹습니다.
/// </para>
/// </remarks>
public static class ReviewPillarBuilder
{
    private const string PrefabPath = "Assets/Game/Features/Match/Prefabs/PF_ReviewPillar.prefab";
    private const string MaterialFolder = "Assets/Game/Features/Match/Materials";
    private const string CatalogPath =
        "Assets/Game/Infrastructure/AssetManagement/Catalogs/PrefabCatalog.asset";

    // --- 치수(m). 원점은 바닥 한가운데입니다. ---
    private const float BaseWidth = 1.30f;
    private const float BaseHeight = 0.14f;
    private const float RevealWidth = 1.06f;
    private const float RevealHeight = 0.06f;
    private const float BodyWidth = 1.16f;
    private const float BodyTop = 2.35f;
    private const float CapWidth = 1.30f;
    private const float CapHeight = 0.10f;

    /// <summary>그림 중심 높이입니다. <c>ReviewPillar.FirstTierHeight</c> 와 같아야 합니다.</summary>
    private const float PaintingHeight = 1.35f;

    /// <summary>그림 면까지의 거리입니다(몸통 반너비 + <c>FaceClearance</c>).</summary>
    private const float PaintingReach = BodyWidth * 0.5f + 0.06f;

    private const float ArmReach = 1.05f;
    private const float FixtureHeight = 2.36f;

    /// <summary>
    /// 빛을 겨누는 높이(m)입니다. 그림 한가운데(1.35)가 아니라 그보다 낮게 잡습니다.
    /// </summary>
    /// <remarks>
    /// 한가운데를 겨눴더니 거리 감쇠 때문에 밝은 중심이 그림 <b>위쪽</b>에 맺히고 아래
    /// 절반이 어두웠습니다. 조준을 내리면 밝은 부분이 함께 내려와 그림 전체가 고르게
    /// 덮입니다.
    /// </remarks>
    private const float AimHeight = PaintingHeight - 0.23f;

    // 처음에는 순백(F1EFE9) + 차콜(2E3033) 이었습니다. 마을 한가운데 세워 보니 파스텔
    // 로우폴리 마을에서 이 기둥만 채도 없이 하얗게 튀어, 시선이 먼저 여기로 갔습니다.
    // 그래서 몸통은 따뜻한 아이보리로, 테두리는 짙은 호두나무색으로 낮췄습니다 —
    // 형태는 그대로 현대적이면서 마을 나무·흙과 같은 계열에 들어갑니다.
    // 4A3222 는 메인 화면 밤 스킨의 기둥 색과 같은 값입니다(팔레트 일관성).
    private static readonly Color BodyColor = Hex("EDE3CE");
    private static readonly Color TrimColor = Hex("4A3222");
    private static readonly Color LampColor = Hex("3A2A1E");
    private static readonly Color LampGlow = Hex("FFE9C4");

    [MenuItem("Tools/Match/Build Review Pillar")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[ReviewPillar] Play Mode를 종료한 뒤 실행해 주세요.");
            return;
        }

        Material body = CreateMaterial("M_ReviewPillar_Body", BodyColor, 0.15f);
        Material trim = CreateMaterial("M_ReviewPillar_Trim", TrimColor, 0.35f);
        Material lamp = CreateMaterial("M_ReviewPillar_Lamp", LampColor, 0.55f, LampGlow * 1.6f);

        GameObject root = new GameObject("PF_ReviewPillar");
        try
        {
            // 바닥판. 콜라이더를 남깁니다 — 사람이 기둥을 통과하지 못하게.
            Box(root.transform, "Base", trim,
                new Vector3(0f, BaseHeight * 0.5f, 0f),
                new Vector3(BaseWidth, BaseHeight, BaseWidth), collider: true);

            // 바닥판과 몸통 사이의 그림자 홈. 현대 건축에서 두 면을 구분하는 흔한 수법이고,
            // 이것 하나로 "쌓아 올린 돌"이 아니라 "짜 맞춘 가구"로 읽힙니다.
            Box(root.transform, "Reveal", trim,
                new Vector3(0f, BaseHeight + RevealHeight * 0.5f, 0f),
                new Vector3(RevealWidth, RevealHeight, RevealWidth), collider: false);

            float bodyBottom = BaseHeight + RevealHeight;
            float bodyHeight = BodyTop - bodyBottom;

            // 그림이 걸리는 면입니다. ReviewPillar.MeasureFaceDistance 가 이 콜라이더를
            // 쏘아 맞혀 거는 거리를 정하므로 콜라이더가 반드시 있어야 합니다.
            Box(root.transform, "Body", body,
                new Vector3(0f, bodyBottom + bodyHeight * 0.5f, 0f),
                new Vector3(BodyWidth, bodyHeight, BodyWidth), collider: true);

            Box(root.transform, "Cap", trim,
                new Vector3(0f, BodyTop + CapHeight * 0.5f, 0f),
                new Vector3(CapWidth, CapHeight, CapWidth), collider: false);

            for (int side = 0; side < 4; side++) BuildFixture(root.transform, side, trim, lamp);

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
        RegisterInCatalog();
        Debug.Log($"[ReviewPillar] {PrefabPath} 생성 완료 (높이 {BodyTop + CapHeight:0.00}m, 조명 4개).");
    }

    /// <summary>
    /// 한 방향의 조명 기구입니다. 갓에서 팔이 뻗고 끝에 등이 달려 그림을 비스듬히
    /// 비춥니다.
    /// </summary>
    /// <remarks>
    /// 등을 기둥 바로 위에 두면 빛이 수직으로 떨어져 그림 <b>윗변</b>만 밝고 화면은
    /// 어둡습니다. 미술관 트랙 조명이 벽에서 떨어져 30도쯤으로 쏘는 것과 같은 이유로
    /// 팔을 {ArmReach}m 까지 빼서 비스듬히 내리꽂습니다.
    /// <para>
    /// 팔과 등에는 <b>콜라이더를 달지 않습니다.</b> 달면
    /// <c>ReviewPillar.MeasureFaceDistance</c> 가 기둥 면 대신 팔 끝을 맞혀 그림이
    /// 허공에 걸립니다(그 함수는 가장 바깥 히트를 씁니다).
    /// </para>
    /// </remarks>
    private static void BuildFixture(Transform parent, int side, Material trim, Material lamp)
    {
        float angle = side * 90f;
        Vector3 outward = new Vector3(
            Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad));

        GameObject fixture = new GameObject($"Fixture_{side}");
        fixture.transform.SetParent(parent, false);
        fixture.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);

        // 아래는 전부 기구 로컬 좌표입니다 — +Z 가 바깥.
        float armCenter = (BodyWidth * 0.5f + ArmReach) * 0.5f;
        float armLength = ArmReach - BodyWidth * 0.5f;
        Box(fixture.transform, "Arm", trim,
            new Vector3(0f, BodyTop + CapHeight - 0.03f, armCenter),
            new Vector3(0.05f, 0.05f, armLength), collider: false);

        // 등에서 그림을 겨누는 방향(AimHeight 참고).
        Vector3 aim = new Vector3(0f, AimHeight - FixtureHeight, PaintingReach - ArmReach)
            .normalized;

        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        head.name = "Head";
        head.transform.SetParent(fixture.transform, false);
        head.transform.localPosition = new Vector3(0f, FixtureHeight, ArmReach);
        // 실린더의 축은 로컬 +Y 입니다. 그 축을 빛 방향에 맞춰 눕힙니다.
        head.transform.localRotation = Quaternion.FromToRotation(Vector3.up, aim);
        head.transform.localScale = new Vector3(0.16f, 0.09f, 0.16f);
        head.GetComponent<MeshRenderer>().sharedMaterial = lamp;
        UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());

        GameObject spot = new GameObject("Spot");
        spot.transform.SetParent(fixture.transform, false);
        spot.transform.localPosition = new Vector3(0f, FixtureHeight, ArmReach);
        spot.transform.localRotation = Quaternion.LookRotation(aim, Vector3.up);

        Light light = spot.AddComponent<Light>();
        light.type = LightType.Spot;
        light.range = 3.5f;
        // 처음 42도·8 로 넣었더니 흰 기둥이 하얗게 날아갔습니다. 각도를 좁혀 그림만
        // 감싸고, 강도는 주변광 위에 얹히는 정도로 낮춥니다.
        light.spotAngle = 34f;
        light.innerSpotAngle = 18f;
        light.intensity = 3.4f;
        light.color = new Color(1f, 0.95f, 0.86f);
        // 그림자를 끕니다. 아침 페이즈라 주변광이 이미 밝아 그림자가 거의 보이지 않는데,
        // 추가 광원 그림자는 그림자맵을 넷이나 더 그립니다.
        light.shadows = LightShadows.None;
    }

    private static void Box(
        Transform parent, string name, Material material,
        Vector3 localPosition, Vector3 size, bool collider)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPosition;
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!collider) UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
    }

    private static Material CreateMaterial(
        string name, Color color, float smoothness, Color? emission = null)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit")
            ?? throw new InvalidOperationException("URP Lit 셰이더를 찾지 못했습니다.");

        System.IO.Directory.CreateDirectory(MaterialFolder);
        string path = $"{MaterialFolder}/{name}.mat";

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = shader;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", 0f);

        if (emission.HasValue)
        {
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", emission.Value);
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>
    /// <c>ePrefabId.REVIEW_PILLAR</c> 항목이 새 프리팹을 가리키게 합니다. 손으로 카탈로그를
    /// 열어 끌어다 놓는 것을 잊으면 예전 담장 기둥이 그대로 서기 때문입니다.
    /// </summary>
    private static void RegisterInCatalog()
    {
        PrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(CatalogPath)
            ?? throw new InvalidOperationException($"PrefabCatalog 를 찾지 못했습니다: {CatalogPath}");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)
            ?? throw new InvalidOperationException("방금 만든 프리팹을 다시 읽지 못했습니다.");

        SerializedObject catalogObject = new SerializedObject(catalog);
        SerializedProperty entries = catalogObject.FindProperty("_entries");

        for (int i = 0; i < entries.arraySize; i++)
        {
            SerializedProperty entry = entries.GetArrayElementAtIndex(i);
            if (entry.FindPropertyRelative("_id").intValue != (int)ePrefabId.REVIEW_PILLAR) continue;

            entry.FindPropertyRelative("_prefab").objectReferenceValue = prefab;
            catalogObject.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("[ReviewPillar] PrefabCatalog 의 REVIEW_PILLAR 를 새 프리팹으로 바꿨습니다.");
            return;
        }

        throw new InvalidOperationException(
            "PrefabCatalog 에 REVIEW_PILLAR(646) 항목이 없습니다. 먼저 항목을 추가해 주세요.");
    }

    private static Color Hex(string value)
    {
        if (!ColorUtility.TryParseHtmlString("#" + value, out Color color))
            throw new ArgumentException($"잘못된 색상 값: {value}");
        return color;
    }
}
#endif
