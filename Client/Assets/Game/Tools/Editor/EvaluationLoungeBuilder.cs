using UnityEditor;
using UnityEngine;

/// <summary>
/// 평가 라운지 프리팹(<c>PF_EvaluationLounge</c>)을 굽습니다.
/// </summary>
/// <remarks>
/// 시각 요소는 런타임에 절차적으로 조립하지 않고 프리팹으로 빼 둡니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-1) — Project 창 썸네일에서 눈으로 검증할 수 있어야
/// 합니다. 런타임(<see cref="EvaluationLoungeBootstrap"/>)이 하는 일은 이 프리팹을
/// 제자리에 놓는 것뿐입니다.
///
/// <b>가구는 이미 반출된 것만 씁니다.</b> <c>Assets/ThirdParty/</c> 는 .gitignore 대상이라
/// 거기를 참조하면 팀원 쪽에서 프리팹이 깨집니다. 여기서 쓰는 소파·액자·카펫·촛대·
/// 샹들리에는 모두 <c>Assets/ThirdPartyUsed/</c> 에 이미 올라가 있는 것들이고, 각자
/// ThirdParty 잔존 의존이 0 인 것을 확인했습니다 (Docs/THIRD_PARTY_ASSETS.md).
///
/// 다시 실행하면 결과 프리팹의 수동 편집을 덮어씁니다.
/// </remarks>
public static class EvaluationLoungeBuilder
{
    private const string Folder = "Assets/Game/Features/EvaluationLounge/Prefabs";
    private const string Path = Folder + "/PF_EvaluationLounge.prefab";
    private const string ConfigPath =
        "Assets/Game/Features/EvaluationLounge/Config/EvaluationLoungeConfig.asset";

    private const string FurnitureRoot =
        "Assets/ThirdPartyUsed/polyperfect/Low Poly Ultimate Pack/_M/Prefabs_M/";

    private const string SofaPath = FurnitureRoot + "Furniture_M/Sofa.prefab";
    private const string FramePath = FurnitureRoot + "Furniture_M/Picture_Nature_Mountains.prefab";
    private const string CarpetPath = FurnitureRoot + "Fantasy_M/Carpet.prefab";
    private const string ChandelierPath = FurnitureRoot + "Fantasy_M/Chandelier.prefab";
    private const string CandlestickPath = FurnitureRoot + "Fantasy_M/Candlestick.prefab";

    /// <summary>소파 한 개의 가로 길이(m)입니다. 에셋에서 잰 값입니다.</summary>
    private const float SofaWidth = 2.25f;

    [MenuItem("Tools/Evaluation Lounge/평가 라운지 프리팹 만들기")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
            throw new System.InvalidOperationException("Play Mode 를 먼저 멈추십시오.");

        EnsureFolders();

        EvaluationLoungeConfig config =
            AssetDatabase.LoadAssetAtPath<EvaluationLoungeConfig>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<EvaluationLoungeConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            Debug.Log($"[EvaluationLounge] 설정 에셋을 새로 만들었습니다: {ConfigPath}");
        }

        var root = new GameObject("PF_EvaluationLounge");
        try
        {
            Material floor = CreateMaterial("LoungeFloor", new Color(0.30f, 0.24f, 0.19f), 0.15f);
            Material wall = CreateMaterial("LoungeWall", new Color(0.46f, 0.42f, 0.40f), 0.05f);
            Material display = CreateMaterial("LoungeDisplayWall", new Color(0.28f, 0.26f, 0.31f), 0.08f);

            BuildShell(root.transform, config, floor, wall, display);
            BuildSeating(root.transform, config);
            BuildFrames(root.transform, config);
            BuildDressing(root.transform, config);
            BuildLighting(root.transform, config);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, Path);
            if (saved == null)
                throw new System.InvalidOperationException("평가 라운지 프리팹을 저장하지 못했습니다.");

            Debug.Log($"[EvaluationLounge] 프리팹을 구웠습니다: {Path} "
                + $"({config.RoomWidth}x{config.RoomDepth}m, 좌석 {config.SeatCount}, "
                + $"액자 {config.FrameCount})");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// 바닥과 벽입니다. 전시 벽(+Z)만 색을 달리해 <b>어디를 보고 앉는 방인지</b>가
    /// 한눈에 읽히게 합니다.
    /// </summary>
    /// <remarks>
    /// 상자는 <see cref="PrimitiveType.Cube"/> 로 만듭니다. 실린더와 달리 큐브는
    /// BoxCollider 라 눌러도 모양이 유지됩니다 — 결투장 원판에서 캡슐이 공으로 부풀어
    /// 무한 낙하했던 것과 같은 함정이 여기서는 없습니다.
    /// </remarks>
    private static void BuildShell(
        Transform parent, EvaluationLoungeConfig config,
        Material floorMaterial, Material wallMaterial, Material displayMaterial)
    {
        float halfWidth = config.RoomWidth * 0.5f;
        float halfDepth = config.RoomDepth * 0.5f;
        float thickness = config.WallThickness;
        float height = config.WallHeight;

        AddBox(parent, "Floor",
            new Vector3(0f, -thickness * 0.5f, 0f),
            new Vector3(config.RoomWidth, thickness, config.RoomDepth), floorMaterial);

        // 천장이 없으면 지하에서 하늘이 보이지 않아 검게 뚫린 것처럼 보입니다.
        AddBox(parent, "Ceiling",
            new Vector3(0f, height + thickness * 0.5f, 0f),
            new Vector3(config.RoomWidth, thickness, config.RoomDepth), wallMaterial);

        AddBox(parent, "Wall_Display",
            new Vector3(0f, height * 0.5f, halfDepth - thickness * 0.5f),
            new Vector3(config.RoomWidth, height, thickness), displayMaterial);

        AddBox(parent, "Wall_Back",
            new Vector3(0f, height * 0.5f, -halfDepth + thickness * 0.5f),
            new Vector3(config.RoomWidth, height, thickness), wallMaterial);

        AddBox(parent, "Wall_Left",
            new Vector3(-halfWidth + thickness * 0.5f, height * 0.5f, 0f),
            new Vector3(thickness, height, config.RoomDepth), wallMaterial);

        AddBox(parent, "Wall_Right",
            new Vector3(halfWidth - thickness * 0.5f, height * 0.5f, 0f),
            new Vector3(thickness, height, config.RoomDepth), wallMaterial);
    }

    /// <summary>
    /// 소파입니다. 한 개(2.25m)로는 넷이 앉기 좁아 좌석 줄 길이에 맞춰 여러 개를
    /// 이어 놓습니다 — 옆으로 붙여 한 벌처럼 보이게 합니다.
    /// </summary>
    private static void BuildSeating(Transform parent, EvaluationLoungeConfig config)
    {
        GameObject source = Load(SofaPath, "소파");
        if (source == null) return;

        var seating = new GameObject("Seating");
        seating.transform.SetParent(parent, false);

        float seatRowWidth = (config.SeatCount - 1) * config.SeatSpacing;
        int sofaCount = Mathf.Max(1, Mathf.CeilToInt((seatRowWidth + SofaWidth) / SofaWidth));

        for (int index = 0; index < sofaCount; index++)
        {
            GameObject sofa = (GameObject)PrefabUtility.InstantiatePrefab(source, seating.transform);
            sofa.name = $"Sofa_{index:00}";
            sofa.transform.localPosition = new Vector3(
                (index - (sofaCount - 1) * 0.5f) * SofaWidth, 0f, config.SofaZ);

            // 소파 등받이가 뒤(-Z)를 보게 돌립니다. 앉은 사람이 전시 벽을 봐야 합니다.
            sofa.transform.localRotation = Quaternion.identity;
        }

        // 좌석 자리를 눈으로 확인할 수 있게 표식을 남깁니다. 런타임이 캐릭터를 세울 때
        // 쓰는 것은 설정의 SeatPoint 이고, 이 표식은 굽고 나서 눈으로 대조하는 용도입니다.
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

    /// <summary>
    /// 전시 벽에 걸릴 액자입니다. <b>지금은 빈 액자</b>이고, 라운드 그림을 실제로 거는
    /// 일은 다음 작업에서 붙입니다.
    /// </summary>
    private static void BuildFrames(Transform parent, EvaluationLoungeConfig config)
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

    /// <summary>카펫·촛대처럼 방이 비어 보이지 않게 하는 소품입니다.</summary>
    private static void BuildDressing(Transform parent, EvaluationLoungeConfig config)
    {
        var dressing = new GameObject("Dressing");
        dressing.transform.SetParent(parent, false);

        GameObject carpet = Load(CarpetPath, "카펫");
        if (carpet != null)
        {
            // 소파와 전시 벽 사이를 덮습니다. 원본이 2x2m 라 가로로 늘려 깝니다.
            GameObject placed = (GameObject)PrefabUtility.InstantiatePrefab(carpet, dressing.transform);
            placed.name = "Carpet";
            placed.transform.localPosition = new Vector3(
                0f, 0.01f, (config.SofaZ + config.DisplayWallInnerZ) * 0.5f);
            placed.transform.localScale = new Vector3(2.2f, 1f, 1.2f);
        }

        GameObject candle = Load(CandlestickPath, "촛대");
        if (candle == null) return;

        // 전시 벽 양끝에 세워 그림 줄의 끝을 알립니다.
        float x = config.RoomWidth * 0.5f - config.WallThickness - 1.0f;
        float z = config.DisplayWallInnerZ - 0.8f;
        for (int side = 0; side < 2; side++)
        {
            GameObject placed = (GameObject)PrefabUtility.InstantiatePrefab(candle, dressing.transform);
            placed.name = side == 0 ? "Candlestick_Left" : "Candlestick_Right";
            placed.transform.localPosition = new Vector3(side == 0 ? -x : x, 0f, z);
        }
    }

    /// <summary>
    /// 지하 실내라 하늘빛이 들지 않습니다. 조명을 안 넣으면 새까맣게만 보입니다.
    /// </summary>
    private static void BuildLighting(Transform parent, EvaluationLoungeConfig config)
    {
        var lighting = new GameObject("Lighting");
        lighting.transform.SetParent(parent, false);

        GameObject chandelier = Load(ChandelierPath, "샹들리에");
        if (chandelier != null)
        {
            GameObject placed =
                (GameObject)PrefabUtility.InstantiatePrefab(chandelier, lighting.transform);
            placed.name = "Chandelier";

            // 방 한가운데에 달면 전시 벽을 보는 각도에서 가운데 액자를 가립니다.
            // 컷신의 목적이 그림을 보여 주는 것이라 관객(소파) 머리 위로 물립니다.
            placed.transform.localPosition =
                new Vector3(0f, config.WallHeight - 1.3f, config.SofaZ);
        }

        AddPointLight(lighting.transform, "Light_Room",
            new Vector3(0f, config.WallHeight - 1.0f, config.SofaZ),
            new Color(1f, 0.93f, 0.80f), intensity: 6f, range: 18f);

        // 그림이 어두우면 컷신이 성립하지 않습니다. 전시 벽 쪽을 따로 밝힙니다.
        AddPointLight(lighting.transform, "Light_Display",
            new Vector3(0f, config.FrameCenterHeight + 1.2f, config.DisplayWallInnerZ - 1.8f),
            new Color(1f, 0.97f, 0.90f), intensity: 5f, range: 12f);
    }

    private static void AddPointLight(
        Transform parent, string name, Vector3 localPosition,
        Color color, float intensity, float range)
    {
        var host = new GameObject(name);
        host.transform.SetParent(parent, false);
        host.transform.localPosition = localPosition;

        Light light = host.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.Soft;
    }

    private static void AddBox(
        Transform parent, string name, Vector3 localPosition, Vector3 size, Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPosition;
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static Material CreateMaterial(string name, Color color, float smoothness)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(material, $"{Folder}/{name}.mat");
        return material;
    }

    private static GameObject Load(string path, string label)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            Debug.LogWarning($"[EvaluationLounge] {label} 원본을 찾지 못했습니다: {path}. "
                + "그것 없이 굽습니다 — ThirdPartyUsed 반출 여부를 확인하십시오.");
        }

        return asset;
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Game/Features/EvaluationLounge"))
            AssetDatabase.CreateFolder("Assets/Game/Features", "EvaluationLounge");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Game/Features/EvaluationLounge", "Prefabs");
        if (!AssetDatabase.IsValidFolder("Assets/Game/Features/EvaluationLounge/Config"))
            AssetDatabase.CreateFolder("Assets/Game/Features/EvaluationLounge", "Config");
    }
}
