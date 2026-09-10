using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 대기 마당의 프리팹 세 장을 만듭니다 — 마당 전체(<c>PF_WaitingYard</c>), 거울
/// (<c>PF_SkinMirror</c>), 승강장(<c>PF_TeleportPad</c>). 만든 뒤 <c>PrefabCatalog</c>에도
/// 등록합니다.
///
/// <b>왜 도구인가.</b> 마당은 산 14개 + 화판 4개 + 거울 4개라 손으로 놓으면 좌표가
/// 설정값(<see cref="WaitingYardConfig"/>)과 어긋나고, 어긋난 것은 플레이해 봐야
/// 드러납니다. 여기서 설정을 읽어 배치하면 <b>설정이 곧 진실</b>이 되고, 반경을 바꾼
/// 뒤 이 메뉴를 다시 누르면 프리팹이 따라옵니다.
///
/// 산 스케일은 <see cref="MapDressingBootstrap"/>과 같은 방식으로 실측해서 설정 폭에
/// 맞춥니다 — 프리팹이 바뀌어도 "산 폭 &gt; 이웃 간격"이라는 빈틈 없음 보장이 유지됩니다.
/// 산의 방향은 난수 대신 고정 수열을 써서 몇 번을 눌러도 같은 마당이 나옵니다.
/// </summary>
public static class WaitingYardBuilder
{
    private const string FeatureRoot = "Assets/Game/Features/WaitingYard";
    private const string PrefabFolder = FeatureRoot + "/Prefabs";
    private const string ConfigFolder = FeatureRoot + "/Config";
    private const string MaterialFolder = FeatureRoot + "/Materials";
    private const string ConfigPath = ConfigFolder + "/WaitingYardConfig.asset";

    private const string YardPrefabPath = PrefabFolder + "/PF_WaitingYard.prefab";
    private const string MirrorPrefabPath = PrefabFolder + "/PF_SkinMirror.prefab";
    private const string PadPrefabPath = PrefabFolder + "/PF_TeleportPad.prefab";

    private const string UsedPrefabs =
        "Assets/ThirdPartyUsed/polyperfect/Low Poly Ultimate Pack/_M/Prefabs_M/";
    private const string MirrorMeshPath = UsedPrefabs + "Furniture_M/Mirror_Tall.prefab";
    private const string PadFloorPath = UsedPrefabs + "Fantasy_M/Dungeon_Floor_Stone.prefab";
    private const string PadBeamPath = UsedPrefabs + "Fantasy_M/Enter_Light.prefab";

    [MenuItem("Tools/Waiting Yard/대기 마당 프리팹 다시 만들기")]
    private static void BuildAll()
    {
        EnsureFolders();

        WaitingYardConfig config = EnsureConfig();
        GameObject mirror = BuildMirrorPrefab();
        GameObject pad = BuildPadPrefab();
        GameObject yard = BuildYardPrefab(config, mirror, pad);

        RegisterInCatalog(new Dictionary<ePrefabId, GameObject>
        {
            { ePrefabId.SKIN_MIRROR, mirror },
            { ePrefabId.TELEPORT_PAD, pad },
            { ePrefabId.WAITING_YARD, yard },
        });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[WaitingYardBuilder] 프리팹 3장과 카탈로그 등록을 마쳤습니다.\n"
            + $"  {MirrorPrefabPath}\n  {PadPrefabPath}\n  {YardPrefabPath}");
    }

    // ------------------------------------------------------------------ 거울

    /// <summary>벤더 거울 메쉬를 자식으로 달고 루트에 <see cref="SkinMirror"/>를 답니다.
    /// 콜라이더는 메쉬 프리팹이 들고 있는 것을 그대로 씁니다 — 거울은 통과하면 안 되는
    /// 물건이라 트리거로 바꾸지 않습니다. <c>PlayerInteractor</c>는
    /// <c>OverlapSphere</c> 뒤 <c>GetComponentInParent</c>로 찾으므로 루트에 있으면 됩니다.</summary>
    private static GameObject BuildMirrorPrefab()
    {
        var root = new GameObject("PF_SkinMirror");
        try
        {
            GameObject mesh = InstantiateVendor(MirrorMeshPath, root.transform);
            if (mesh != null) mesh.name = "MirrorMesh";

            root.AddComponent<SkinMirror>();
            return SaveAndReturn(root, MirrorPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ---------------------------------------------------------------- 승강장

    /// <summary>돌바닥 + 빛기둥. 빛기둥(<c>Enter_Light</c>)에는 콜라이더가 없어서
    /// 통과해 들어가 설 수 있고, 8m 높이라 멀리서도 승강장을 찾을 수 있습니다.</summary>
    private static GameObject BuildPadPrefab()
    {
        var root = new GameObject("PF_TeleportPad");
        try
        {
            GameObject floor = InstantiateVendor(PadFloorPath, root.transform);
            if (floor != null) floor.name = "PadFloor";

            GameObject beam = InstantiateVendor(PadBeamPath, root.transform);
            if (beam != null)
            {
                beam.name = "PadBeam";
                beam.transform.localScale = new Vector3(0.5f, 0.55f, 0.5f);
            }

            root.AddComponent<TeleportPad>();
            return SaveAndReturn(root, PadPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ------------------------------------------------------------------ 마당

    private static GameObject BuildYardPrefab(
        WaitingYardConfig config, GameObject mirrorPrefab, GameObject padPrefab)
    {
        PrefabCatalog catalog = LoadCatalog();
        var root = new GameObject("PF_WaitingYard");

        try
        {
            BuildGround(root.transform, config);
            BuildMountainRing(root.transform, config, catalog);
            BuildEasels(root.transform, config, catalog);
            BuildMirrors(root.transform, config, mirrorPrefab);
            BuildReturnPad(root.transform, config, padPrefab);
            BuildLight(root.transform, config);

            return SaveAndReturn(root, YardPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    /// <summary>마당 바닥. 마을 바닥(<c>DevWaitingRoomStage.CreateGroundIfMissing</c>)과 같이
    /// 납작한 Cube 를 씁니다 — 지형 메쉬를 새로 굽는 것보다 검증이 쉽고, 마당은 평평한
    /// 연습장이라 굴곡이 필요 없습니다.</summary>
    private static void BuildGround(Transform parent, WaitingYardConfig config)
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Ground";
        ground.transform.SetParent(parent, false);

        float size = config.GroundRadius * 2f;
        // 윗면이 마당 원점(로컬 y=0)에 오도록 두께의 절반만큼 내립니다.
        ground.transform.localPosition = new Vector3(0f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(size, 1f, size);
        ground.GetComponent<MeshRenderer>().sharedMaterial = EnsureGroundMaterial();
    }

    private static Material EnsureGroundMaterial()
    {
        string path = MaterialFolder + "/M_WaitingYardGround.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            name = "M_WaitingYardGround",
        };
        material.SetColor("_BaseColor", new Color(0.36f, 0.48f, 0.29f));
        material.SetFloat("_Smoothness", 0f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// <summary>사방을 산으로 막습니다. 스케일을 실측해서 설정 폭에 맞추므로 산 프리팹을
    /// 바꿔도 빈틈 검사(<see cref="WaitingYardConfig.OnValidate"/>)가 계속 유효합니다.</summary>
    private static void BuildMountainRing(
        Transform parent, WaitingYardConfig config, PrefabCatalog catalog)
    {
        var ring = new GameObject("MountainRing");
        ring.transform.SetParent(parent, false);

        ePrefabId[] variants = { ePrefabId.BOUNDARY_MOUNTAIN_A, ePrefabId.BOUNDARY_MOUNTAIN_B };
        int count = config.MountainCount;

        for (int i = 0; i < count; i++)
        {
            if (!catalog.TryGet(variants[i % variants.Length], out GameObject prefab)) continue;

            var mountain = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ring.transform);
            float angleDeg = 360f * i / count;
            float radians = angleDeg * Mathf.Deg2Rad;
            mountain.transform.localPosition = new Vector3(
                Mathf.Sin(radians) * config.MountainRingRadius,
                0f,
                Mathf.Cos(radians) * config.MountainRingRadius);

            // 난수 대신 고정 수열 — 몇 번을 다시 만들어도 같은 마당이 나와야 합니다.
            mountain.transform.localRotation = Quaternion.Euler(0f, (i * 47f) % 360f, 0f);
            ScaleToWidth(mountain, config.MountainWidth);
        }
    }

    /// <summary>누구나 그릴 수 있는 화판 4개. 마을 이젤과 같은 프리팹이지만
    /// <c>_freeDraw</c>를 켜서 페이즈·소유권 검사를 건너뜁니다.</summary>
    private static void BuildEasels(
        Transform parent, WaitingYardConfig config, PrefabCatalog catalog)
    {
        var group = new GameObject("Easels");
        group.transform.SetParent(parent, false);

        if (!catalog.TryGet(ePrefabId.PAINTING_STATION, out GameObject prefab))
        {
            Debug.LogWarning("[WaitingYardBuilder] PAINTING_STATION 이 카탈로그에 없습니다.");
            return;
        }

        for (int i = 0; i < config.EaselCount; i++)
        {
            var easel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
            // 링을 반 칸(45도) 돌립니다 — 0도에 놓으면 승강장에서 내린 사람이 정면으로
            // 이젤 뒷판을 마주 봅니다(뒷판이 커서 마당이 안 보입니다).
            PlaceOnRing(easel.transform, config.EaselRingRadius,
                WaitingYardConfig.RingAngleDeg(i, config.EaselCount) + 45f);

            var painting = easel.GetComponentInChildren<PaintingEasel>(true);
            if (painting == null) continue;

            var serialized = new SerializedObject(painting);
            serialized.FindProperty("_freeDraw").boolValue = true;
            // 소유자 표시가 비면 다른 코드가 "주인 없는 캔버스"로 읽으므로 마당 이름을 둡니다.
            serialized.FindProperty("_ownerLabel").stringValue = "WaitingYard";
            serialized.FindProperty("_isOwnedByPlayer").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void BuildMirrors(
        Transform parent, WaitingYardConfig config, GameObject mirrorPrefab)
    {
        var group = new GameObject("Mirrors");
        group.transform.SetParent(parent, false);

        int count = Mathf.Max(1, config.MirrorCount);
        for (int i = 0; i < count; i++)
        {
            var mirror = (GameObject)PrefabUtility.InstantiatePrefab(mirrorPrefab, group.transform);
            // 화판과 같은 45도 오프셋 — 승강장에서 마당 중심으로 들어오는 길(180도)을
            // 비워 둡니다. 여기에 거울이 서 있으면 내리자마자 앞이 막힙니다.
            PlaceOnRing(mirror.transform, config.MirrorRingRadius,
                WaitingYardConfig.RingAngleDeg(i, count) + 45f);
            // 벤더 거울은 1.66m 라 마당에서는 존재감이 약합니다. 전신 거울 크기로 키웁니다.
            mirror.transform.localScale = Vector3.one * 1.25f;
        }
    }

    private static void BuildReturnPad(
        Transform parent, WaitingYardConfig config, GameObject padPrefab)
    {
        var pad = (GameObject)PrefabUtility.InstantiatePrefab(padPrefab, parent);
        pad.name = "ReturnPad";
        // 도착 지점 바로 위에 둡니다 — 내리자마자 돌아갈 수 있어야 테스트가 편합니다.
        pad.transform.localPosition = config.YardArrivalPosition - config.Origin;
    }

    /// <summary>마당은 마을 지하라 태양 그림자에 묻힙니다. 방향광을 하나 더 두면 마을까지
    /// 밝아지므로(방향광은 위치를 따지지 않습니다) 넓은 점광원으로 마당만 밝힙니다.</summary>
    private static void BuildLight(Transform parent, WaitingYardConfig config)
    {
        var lightObject = new GameObject("YardLight");
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.localPosition = new Vector3(0f, 22f, 0f);

        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = config.MountainInnerEdgeRadius * 3f;
        light.intensity = 3.2f;
        light.color = new Color(1f, 0.97f, 0.9f);
        light.shadows = LightShadows.None;
    }

    // ------------------------------------------------------------------ 공통

    /// <summary>링 위에 놓고 마당 중심을 보게 돌립니다.</summary>
    private static void PlaceOnRing(Transform target, float radius, float angleDeg)
    {
        float radians = angleDeg * Mathf.Deg2Rad;
        Vector3 local = new Vector3(Mathf.Sin(radians) * radius, 0f, Mathf.Cos(radians) * radius);
        target.localPosition = local;
        // 로컬 +Z가 정면인 프리팹을 중심 쪽으로 돌립니다.
        target.localRotation = Quaternion.LookRotation(-local.normalized, Vector3.up);
    }

    private static void ScaleToWidth(GameObject target, float targetWidth)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        float measured = Mathf.Max(bounds.size.x, bounds.size.z);
        if (measured < 0.01f) return;

        target.transform.localScale *= targetWidth / measured;
    }

    private static GameObject InstantiateVendor(string path, Transform parent)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (source == null)
        {
            Debug.LogWarning($"[WaitingYardBuilder] 에셋을 찾지 못했습니다: {path}. "
                + "ThirdPartyUsed 로 반출됐는지 확인하십시오.");
            return null;
        }

        return (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
    }

    private static GameObject SaveAndReturn(GameObject root, string path)
    {
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        if (saved == null) Debug.LogError($"[WaitingYardBuilder] 저장 실패: {path}");
        return saved;
    }

    private static WaitingYardConfig EnsureConfig()
    {
        var existing = AssetDatabase.LoadAssetAtPath<WaitingYardConfig>(ConfigPath);
        if (existing != null) return existing;

        var created = ScriptableObject.CreateInstance<WaitingYardConfig>();
        AssetDatabase.CreateAsset(created, ConfigPath);
        return created;
    }

    private static PrefabCatalog LoadCatalog()
    {
        string[] guids = AssetDatabase.FindAssets("t:PrefabCatalog");
        if (guids.Length == 0)
        {
            Debug.LogError("[WaitingYardBuilder] PrefabCatalog 를 찾지 못했습니다.");
            return null;
        }

        return AssetDatabase.LoadAssetAtPath<PrefabCatalog>(
            AssetDatabase.GUIDToAssetPath(guids[0]));
    }

    /// <summary>카탈로그에 없으면 넣고, 있으면 프리팹 참조만 갱신합니다.</summary>
    private static void RegisterInCatalog(Dictionary<ePrefabId, GameObject> entries)
    {
        PrefabCatalog catalog = LoadCatalog();
        if (catalog == null) return;

        var serialized = new SerializedObject(catalog);
        SerializedProperty list = serialized.FindProperty("_entries");

        foreach (KeyValuePair<ePrefabId, GameObject> pair in entries)
        {
            if (pair.Value == null) continue;

            SerializedProperty slot = null;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty element = list.GetArrayElementAtIndex(i);
                if (element.FindPropertyRelative("_id").intValue == (int)pair.Key)
                {
                    slot = element;
                    break;
                }
            }

            if (slot == null)
            {
                list.InsertArrayElementAtIndex(list.arraySize);
                slot = list.GetArrayElementAtIndex(list.arraySize - 1);
                slot.FindPropertyRelative("_id").intValue = (int)pair.Key;
                slot.FindPropertyRelative("_resourcesPath").stringValue = string.Empty;
            }

            slot.FindPropertyRelative("_prefab").objectReferenceValue = pair.Value;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }

    private static void EnsureFolders()
    {
        EnsureFolder("Assets/Game/Features", "WaitingYard");
        EnsureFolder(FeatureRoot, "Prefabs");
        EnsureFolder(FeatureRoot, "Config");
        EnsureFolder(FeatureRoot, "Materials");
        EnsureFolder(FeatureRoot, "Runtime");
    }

    private static void EnsureFolder(string parent, string child)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + child))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}
