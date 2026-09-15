using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 결투장 프리팹(<c>PF_DuelArena</c>)을 굽습니다.
/// </summary>
/// <remarks>
/// 시각 요소는 런타임에 절차적으로 조립하지 않고 프리팹으로 빼 둡니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-1) — Project 창 썸네일에서 눈으로 검증할 수 있어야
/// 합니다. 런타임(<see cref="DuelArenaBootstrap"/>)이 하는 일은 이 프리팹을 제자리에
/// 놓는 것뿐입니다.
///
/// <b>둘레를 막지 않습니다.</b> 대기 마당은 산으로 둘러 빠져나가지 못하게 했지만 결투장은
/// 밀려 떨어지는 것이 승부입니다. 테두리 바위는 가장자리를 눈으로 알리는 표시일 뿐이고,
/// 콜라이더도 바위 자체 것만 둡니다 — 사이로 밀려 떨어지는 것이 정상 동작입니다.
///
/// 다시 실행하면 결과 프리팹의 수동 편집을 덮어씁니다.
/// </remarks>
public static class DuelArenaBuilder
{
    private const string Folder = "Assets/Game/Features/DuelArena/Prefabs";
    private const string Path = Folder + "/PF_DuelArena.prefab";
    private const string ConfigPath = "Assets/Game/Features/DuelArena/Config/DuelArenaConfig.asset";

    /// <summary>테두리에 쓸 Synty 바위입니다. 자연물은 Synty 팩에서 가져옵니다.</summary>
    private static readonly string[] RimRockCandidates =
    {
        "Assets/ThirdParty/Synty/PolygonNature/Prefabs/Rocks/SM_Rock_01.prefab",
        "Assets/ThirdParty/Synty/PolygonNature/Prefabs/Rocks/SM_Rock_02.prefab",
        "Assets/ThirdParty/Synty/PolygonNature/Prefabs/Rocks/SM_Rock_03.prefab",
    };

    [MenuItem("Tools/Duel Arena/결투장 프리팹 만들기")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
            throw new System.InvalidOperationException("Play Mode 를 먼저 멈추십시오.");

        EnsureFolder();

        DuelArenaConfig config = AssetDatabase.LoadAssetAtPath<DuelArenaConfig>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<DuelArenaConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            Debug.Log($"[DuelArena] 설정 에셋을 새로 만들었습니다: {ConfigPath}");
        }

        var root = new GameObject("PF_DuelArena");
        try
        {
            BuildPlatform(root.transform, config);
            BuildRimRocks(root.transform, config);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, Path);
            if (saved == null)
                throw new System.InvalidOperationException("결투장 프리팹을 저장하지 못했습니다.");

            Debug.Log($"[DuelArena] 프리팹을 구웠습니다: {Path} "
                + $"(반지름 {config.PlatformRadius}m, 테두리 바위 {config.RimRockCount}개)");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// 싸우는 원판입니다. 실린더 하나로 둡니다 — 밟는 면과 옆면만 있으면 되고, 형태가
    /// 단순해야 어디가 가장자리인지 눈으로 바로 읽힙니다.
    /// </summary>
    private static void BuildPlatform(Transform parent, DuelArenaConfig config)
    {
        GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        platform.name = "Platform";
        platform.transform.SetParent(parent, false);

        // Unity 실린더는 높이가 2 라 두께의 절반을 스케일로 씁니다.
        platform.transform.localScale = new Vector3(
            config.PlatformRadius * 2f,
            config.PlatformThickness * 0.5f,
            config.PlatformRadius * 2f);
        platform.transform.localPosition = Vector3.zero;
        ReplaceCapsuleWithMeshCollider(platform);

        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            name = "DuelArenaStone",
        };
        material.SetColor("_BaseColor", new Color(0.42f, 0.41f, 0.39f));
        material.SetFloat("_Smoothness", 0.12f);
        AssetDatabase.CreateAsset(material, Folder + "/DuelArenaStone.mat");
        platform.GetComponent<Renderer>().sharedMaterial = material;
    }

    /// <summary>
    /// 실린더 기본 콜라이더(Capsule)를 실제 모양대로 된 MeshCollider 로 바꿉니다.
    /// </summary>
    /// <remarks>
    /// <b>이것을 안 하면 바닥이 원판이 아니라 공입니다.</b> Unity 는 CapsuleCollider 의
    /// 반지름을 <c>max(scale.x, scale.z)</c> 로 늘리고 높이를 <c>2 × 반지름</c> 아래로
    /// 내려가지 못하게 잡습니다. 원판처럼 납작하게(28, 0.75, 28) 늘리면 그 규칙에 걸려
    /// <b>반지름 14m 짜리 공</b>이 되고, 보이는 원판은 아래에 있는데 실제로 밟히는 면은
    /// 14m 위의 구면이 됩니다. 승강장 도착 좌표가 그 공 안쪽이라 밀려 나왔다가 구면을
    /// 타고 미끄러져 무한 낙하했습니다.
    ///
    /// 박스로 바꾸지 않는 이유는 모서리입니다. 원판을 감싸는 박스는 네 귀퉁이가 원 밖으로
    /// 8m 씩 튀어나와, <b>보이지 않는 바닥에 서서 장외를 면할 수 있게</b> 됩니다.
    /// </remarks>
    private static void ReplaceCapsuleWithMeshCollider(GameObject platform)
    {
        Collider primitive = platform.GetComponent<Collider>();
        if (primitive != null) Object.DestroyImmediate(primitive);

        MeshFilter filter = platform.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
        {
            Debug.LogWarning("[DuelArena] 원판 메쉬를 찾지 못해 콜라이더를 바꾸지 못했습니다. "
                + "바닥이 없는 원판이 구워집니다.");
            return;
        }

        MeshCollider collider = platform.AddComponent<MeshCollider>();
        collider.sharedMesh = filter.sharedMesh;

        // 움직이지 않는 지형이라 볼록 근사가 필요 없습니다. 볼록으로 두면 Unity 가
        // 다시 둥글려 같은 문제가 재발합니다.
        collider.convex = false;
    }

    /// <summary>
    /// 가장자리를 알리는 바위입니다. <b>벽이 아닙니다</b> — 사이가 벌어져 있어야 밀려
    /// 떨어질 수 있습니다.
    /// </summary>
    private static void BuildRimRocks(Transform parent, DuelArenaConfig config)
    {
        if (config.RimRockCount <= 0) return;

        List<GameObject> sources = new List<GameObject>();
        foreach (string path in RimRockCandidates)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source != null) sources.Add(source);
        }

        if (sources.Count == 0)
        {
            Debug.LogWarning("[DuelArena] 테두리 바위 원본을 찾지 못해 표시 없이 굽습니다. "
                + "경로가 바뀌었는지 확인하십시오.");
            return;
        }

        var rim = new GameObject("Rim");
        rim.transform.SetParent(parent, false);

        for (int index = 0; index < config.RimRockCount; index++)
        {
            float angle = Mathf.PI * 2f * index / config.RimRockCount;
            GameObject source = sources[index % sources.Count];

            GameObject rock = (GameObject)PrefabUtility.InstantiatePrefab(source, rim.transform);
            rock.name = $"RimRock_{index:00}";

            // 원본 Synty 바위는 0.3m 자갈입니다. 목표 높이에서 배율을 역산해
            // 에셋이 바뀌어도 보이는 크기가 유지되게 합니다.
            rock.transform.localScale = Vector3.one * RimRockScale(source, config.RimRockHeight);
            rock.transform.localPosition = new Vector3(
                Mathf.Cos(angle) * config.RimRockRadius,
                config.PlatformThickness * 0.5f,
                Mathf.Sin(angle) * config.RimRockRadius);

            // 바깥을 등지고 서게 돌려, 안쪽에서 봤을 때 테두리가 이어져 보입니다.
            rock.transform.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
        }
    }

    /// <summary>원본 높이에서 목표 높이까지의 배율을 구합니다.</summary>
    private static float RimRockScale(GameObject source, float targetHeight)
    {
        Renderer renderer = source.GetComponentInChildren<Renderer>(true);
        float sourceHeight = renderer != null ? renderer.bounds.size.y : 0f;
        if (sourceHeight <= 0.001f) return 1f;

        return targetHeight / sourceHeight;
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Game/Features/DuelArena"))
            AssetDatabase.CreateFolder("Assets/Game/Features", "DuelArena");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Game/Features/DuelArena", "Prefabs");
        if (!AssetDatabase.IsValidFolder("Assets/Game/Features/DuelArena/Config"))
            AssetDatabase.CreateFolder("Assets/Game/Features/DuelArena", "Config");
    }
}
