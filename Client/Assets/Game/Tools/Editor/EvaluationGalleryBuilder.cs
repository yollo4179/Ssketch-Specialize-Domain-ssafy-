using UnityEditor;
using UnityEngine;

/// <summary>
/// 평가 갤러리 프리팹(<c>PF_EvaluationGallery</c>)을 굽습니다.
/// </summary>
/// <remarks>
/// 시각 요소는 런타임에 절차적으로 조립하지 않고 프리팹으로 빼 둡니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-1) — Project 창 썸네일에서 눈으로 검증할 수 있어야
/// 합니다. 런타임(<see cref="EvaluationGalleryBootstrap"/>)이 하는 일은 이 프리팹을
/// 제자리에 놓는 것뿐입니다.
///
/// <b>야외 전시장입니다.</b> 처음에는 지하에 벽·천장·샹들리에를 두른 방으로 구웠는데,
/// 마을 한가운데 놓기로 하면서 열었습니다. 목재 마감 전시 벽, 작품별 전시등,
/// 소파, 카펫, 화분과 테이블을 굽고 바닥은 마을 지면을 그대로 씁니다.
///
/// <b>가구는 이미 반출된 것만 씁니다.</b> <c>Assets/ThirdParty/</c> 는 .gitignore 대상이라
/// 거기를 참조하면 팀원 쪽에서 프리팹이 깨집니다. 여기서 쓰는 소파·액자·카펫은 모두
/// <c>Assets/ThirdPartyUsed/</c> 에 이미 올라가 있습니다 (Docs/THIRD_PARTY_ASSETS.md).
///
/// 다시 실행하면 결과 프리팹의 수동 편집을 덮어씁니다.
/// </remarks>
public static class EvaluationGalleryBuilder
{
    private const string Folder = "Assets/Game/Features/EvaluationGallery/Prefabs";
    private const string Path = Folder + "/PF_EvaluationGallery.prefab";
    private const string ConfigPath =
        "Assets/Game/Features/EvaluationGallery/Config/EvaluationGalleryConfig.asset";

    private const string FurnitureRoot =
        "Assets/ThirdPartyUsed/polyperfect/Low Poly Ultimate Pack/_M/Prefabs_M/";

    private const string SofaPath = FurnitureRoot + "Furniture_M/Sofa.prefab";
    private const string FramePath = FurnitureRoot + "Furniture_M/Picture_Nature_Mountains.prefab";
    private const string CarpetPath = FurnitureRoot + "Fantasy_M/Carpet.prefab";

    /// <summary>소파 한 개의 가로 길이(m)입니다. 에셋에서 잰 값입니다.</summary>
    private const float SofaWidth = 2.25f;

    [MenuItem("Tools/Evaluation Gallery/평가 갤러리 프리팹 만들기")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
            throw new System.InvalidOperationException("Play Mode 를 먼저 멈추십시오.");

        EnsureFolders();

        EvaluationGalleryConfig config =
            AssetDatabase.LoadAssetAtPath<EvaluationGalleryConfig>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<EvaluationGalleryConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            LogPrinter.Log(LogTag.EvaluationGallery, $"[EvaluationGallery] 설정 에셋을 새로 만들었습니다: {ConfigPath}");
        }

        var root = new GameObject("PF_EvaluationGallery");
        try
        {
            BuildDisplayWall(root.transform, config);
            BuildFrames(root.transform, config);
            BuildSeating(root.transform, config);
            BuildCarpet(root.transform, config);
            BuildLighting(root.transform, config);
            BuildDetails(root.transform, config);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, Path);
            if (saved == null)
                throw new System.InvalidOperationException("평가 갤러리 프리팹을 저장하지 못했습니다.");

            LogPrinter.Log(LogTag.EvaluationGallery, $"[EvaluationGallery] 프리팹을 구웠습니다: {Path} "
                + $"(전시 벽 {config.DisplayWallWidth}x{config.DisplayWallHeight}m, "
                + $"액자 {config.FrameCount}, 좌석 {config.SeatCount}, "
                + $"차지 반경 {config.Footprint:0.##}m)");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// 그림을 거는 벽 한 장입니다. <b>액자 줄보다 넓게</b> 세웁니다 — 컷신 카메라가
    /// 액자와 액자 사이를 지날 때 이 벽이 마을 배경을 덮어 줍니다.
    /// </summary>
    /// <remarks>
    /// 상자는 <see cref="PrimitiveType.Cube"/> 로 만듭니다. 실린더와 달리 큐브는
    /// BoxCollider 라 눌러도 모양이 유지됩니다 — 결투장 원판에서 캡슐이 공으로 부풀어
    /// 무한 낙하했던 것과 같은 함정이 여기서는 없습니다.
    /// </remarks>
    private static void BuildDisplayWall(Transform parent, EvaluationGalleryConfig config)
    {
        Material stone = CreateMaterial("GalleryWall", new Color(0.64f, 0.60f, 0.49f), 0.08f);

        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "Wall_Display";
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition =
            new Vector3(0f, config.DisplayWallHeight * 0.5f, config.DisplayWallZ);
        wall.transform.localScale = new Vector3(
            config.DisplayWallWidth, config.DisplayWallHeight, config.DisplayWallThickness);
        wall.GetComponent<Renderer>().sharedMaterial = stone;
    }

    /// <summary>
    /// 걸릴 액자입니다. <b>지금은 빈 액자</b>이고, 라운드 그림을 실제로 거는 일은
    /// 다음 작업(기둥 대체)에서 붙입니다.
    /// </summary>
    private static void BuildFrames(Transform parent, EvaluationGalleryConfig config)
    {
        GameObject source = Load(FramePath, "액자");
        if (source == null) return;

        var frames = new GameObject("Frames");
        frames.transform.SetParent(parent, false);

        for (int index = 0; index < config.FrameCount; index++)
        {
            GameObject frame = (GameObject)PrefabUtility.InstantiatePrefab(source, frames.transform);
            frame.name = $"Frame_{index:00}";
            frame.transform.localPosition =
                config.FramePoint(index, config.FrameCount) - config.Origin;
            frame.transform.localRotation = config.FrameRotation;
        }
    }

    /// <summary>
    /// 소파입니다. 한 개(2.25m)로는 넷이 앉기 좁아 좌석 줄 길이에 맞춰 여러 개를
    /// 이어 놓습니다 — 옆으로 붙여 한 벌처럼 보이게 합니다.
    /// </summary>
    private static void BuildSeating(Transform parent, EvaluationGalleryConfig config)
    {
        GameObject source = Load(SofaPath, "소파");
        if (source == null) return;

        var seating = new GameObject("Seating");
        seating.transform.SetParent(parent, false);

        // 좌석 줄을 덮을 만큼만 깝니다. 여기에 소파 한 개 너비를 더해 올림하면 양끝에
        // 아무도 안 앉는 소파가 한 벌씩 남습니다.
        float seatRowWidth = (config.SeatCount - 1) * config.SeatSpacing;
        int sofaCount = Mathf.Max(1, Mathf.CeilToInt(seatRowWidth / SofaWidth));

        for (int index = 0; index < sofaCount; index++)
        {
            GameObject sofa = (GameObject)PrefabUtility.InstantiatePrefab(source, seating.transform);
            sofa.name = $"Sofa_{index:00}";
            sofa.transform.localPosition = new Vector3(
                (index - (sofaCount - 1) * 0.5f) * SofaWidth, 0f, config.SofaZ);
        }

        // 좌석 자리를 눈으로 확인할 수 있게 표식을 남깁니다. 런타임이 캐릭터를 앉힐 때
        // 쓰는 것은 설정의 SeatPoint 이고, 이 표식은 굽고 나서 대조하는 용도입니다.
        var seats = new GameObject("SeatMarkers");
        seats.transform.SetParent(parent, false);
        for (int index = 0; index < config.SeatCount; index++)
        {
            var marker = new GameObject($"Seat_{index:00}");
            marker.transform.SetParent(seats.transform, false);
            marker.transform.localPosition =
                config.SeatPoint(index, config.SeatCount) - config.Origin;
        }
    }

    /// <summary>소파와 전시 벽 사이를 덮어 "여기가 한 자리"임을 알립니다.</summary>
    private static void BuildCarpet(Transform parent, EvaluationGalleryConfig config)
    {
        GameObject source = Load(CarpetPath, "카펫");
        if (source == null) return;

        GameObject carpet = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
        carpet.name = "Carpet";

        // 원본이 2x2m 라 늘려 깝니다. 마을 지면에 살짝 띄워 z-파이팅을 피합니다.
        carpet.transform.localPosition = new Vector3(
            0f, 0.01f, (config.SofaZ + config.DisplayWallInnerZ) * 0.5f);
        carpet.transform.localScale = new Vector3(2.2f, 1f, 1.2f);
    }

    /// <summary>
    /// 야외라 하늘빛이 듭니다. 방 조명은 필요 없고, <b>그림이 어두워지지 않게</b>
    /// 전시 벽 쪽만 약하게 받칩니다 — 밤 페이즈에도 그림이 읽혀야 합니다.
    /// </summary>
    private static void BuildLighting(Transform parent, EvaluationGalleryConfig config)
    {
        Material metal = CreateMaterial("GalleryBronze", new Color(0.16f, 0.12f, 0.075f), 0.38f);
        for (int i = 0; i < config.FrameCount; i++)
        {
            Vector3 target = config.FramePoint(i, config.FrameCount) - config.Origin;
            Vector3 position = new Vector3(target.x, config.DisplayWallHeight - 0.28f,
                config.DisplayWallInnerZ - 0.85f);
            Box(parent, "LampArm_" + i, new Vector3(target.x, position.y + 0.08f,
                config.DisplayWallInnerZ - 0.42f), new Vector3(0.045f, 0.045f, 0.84f), metal);
            Box(parent, "PictureLamp_" + i, position,
                new Vector3(0.34f, 0.12f, 0.20f), metal);
            var host = new GameObject("Light_Artwork_" + i);
            host.transform.SetParent(parent, false);
            host.transform.localPosition = position + Vector3.down * 0.09f;
            host.transform.localRotation = Quaternion.LookRotation(target - host.transform.localPosition);
            Light light = host.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.88f, 0.68f);
            light.intensity = 2.2f;
            light.range = 4.2f;
            light.spotAngle = 72f;
            light.innerSpotAngle = 38f;
            light.shadows = LightShadows.None;
        }
    }

    // Keep all decoration outside Frames: ReviewGallery treats every child there as a painting slot.
    private static void BuildDetails(Transform parent, EvaluationGalleryConfig config)
    {
        Material wood = CreateMaterial("GalleryOak", new Color(0.24f, 0.13f, 0.065f), 0.18f);
        Material stone = CreateMaterial("GalleryLimestone", new Color(0.43f, 0.40f, 0.32f), 0.12f);
        Material linen = CreateMaterial("GalleryLinen", new Color(0.39f, 0.43f, 0.30f), 0.04f);
        Material trim = CreateMaterial("GalleryTrim", new Color(0.55f, 0.40f, 0.20f), 0.3f);
        float z = config.DisplayWallInnerZ;
        float width = config.DisplayWallWidth;
        float height = config.DisplayWallHeight;
        Box(parent, "Wall_Coping", new Vector3(0, height - 0.03f, config.DisplayWallZ),
            new Vector3(width, 0.16f, config.DisplayWallThickness + 0.2f), wood);
        Box(parent, "Wall_Plinth", new Vector3(0, 0.18f, z - 0.035f),
            new Vector3(width, 0.36f, 0.12f), stone);
        Box(parent, "Wall_DadoRail", new Vector3(0, 0.67f, z - 0.035f),
            new Vector3(width, 0.065f, 0.10f), wood);
        for (int i = 0; i <= config.FrameCount; i++)
        {
            float x = (i - config.FrameCount * 0.5f) * config.FrameSpacing;
            Box(parent, "OakUpright_" + i, new Vector3(x, height * 0.5f, z - 0.025f),
                new Vector3(0.12f, height, 0.12f), wood);
        }
        for (int i = 0; i < config.FrameCount; i++)
        {
            float x = (config.FramePoint(i, config.FrameCount) - config.Origin).x;
            Box(parent, "ArtworkLabel_" + i, new Vector3(x, 0.88f, z - 0.075f),
                new Vector3(0.28f, 0.09f, 0.018f), trim);
        }
        // A muted woven runner: no raised platform and no new obstacle on the central route.
        Transform carpet = parent.Find("Carpet");
        if (carpet != null)
        {
            foreach (Renderer renderer in carpet.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = linen;
                renderer.sharedMaterials = materials;
            }
        }
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * (width * 0.5f - 0.48f);
            Vector3 p = new Vector3(x, 0.28f, z - 0.65f);
            Box(parent, "StonePlanter_" + side, p, new Vector3(0.58f, 0.56f, 0.58f), stone);
            Box(parent, "PlanterRim_" + side, p + Vector3.up * 0.27f,
                new Vector3(0.65f, 0.08f, 0.65f), trim);
            GameObject source = Load("Assets/ThirdPartyUsed/Synty/PolygonNature/Prefabs/Plants/SM_Plant_Fern_Leaves_01.prefab", "양치식물");
            if (source != null)
            {
                GameObject plant = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
                plant.name = "PlanterFern_" + side;
                plant.transform.localPosition = new Vector3(x, 0.55f, p.z);
                Bounds bounds = new Bounds(plant.transform.position, Vector3.zero);
                foreach (Renderer r in plant.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                float span = Mathf.Max(bounds.size.x, bounds.size.z);
                if (span > 0.001f) plant.transform.localScale *= 0.85f / span;
                foreach (Collider c in plant.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }
            float tableX = side * 2.85f;
            Box(parent, "SideTableTop_" + side, new Vector3(tableX, 0.51f, config.SofaZ),
                new Vector3(0.58f, 0.075f, 0.58f), wood);
            Box(parent, "SideTableBase_" + side, new Vector3(tableX, 0.25f, config.SofaZ),
                new Vector3(0.32f, 0.5f, 0.32f), stone);
        }
    }

    private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        return part;
    }

    private static Material CreateMaterial(string name, Color color, float smoothness)
    {
        string path = $"{Folder}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static GameObject Load(string path, string label)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            LogPrinter.LogWarning($"[EvaluationGallery] {label} 원본을 찾지 못했습니다: {path}. "
                + "그것 없이 굽습니다 — ThirdPartyUsed 반출 여부를 확인하십시오.");
        }

        return asset;
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Game/Features/EvaluationGallery"))
            AssetDatabase.CreateFolder("Assets/Game/Features", "EvaluationGallery");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Game/Features/EvaluationGallery", "Prefabs");
        if (!AssetDatabase.IsValidFolder("Assets/Game/Features/EvaluationGallery/Config"))
            AssetDatabase.CreateFolder("Assets/Game/Features/EvaluationGallery", "Config");
    }
}
