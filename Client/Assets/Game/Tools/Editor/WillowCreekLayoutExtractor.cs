using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 씬에 놓인 <c>WillowCreek</c> 를 훑어 <see cref="WillowCreekLayout"/> 배치표로 굽습니다.
/// <b>일회성 도구입니다</b> — 표를 한 번 뽑고 나면 원본 프리팹과 함께 지워도 됩니다.
///
/// 하는 일은 하나입니다. 구워진 풍경에서 <b>"무엇을 어디에"만 남기고 메쉬를 버리는 것</b>.
/// 각 오브젝트의 이름으로 Synty 원본 프리팹을 되찾습니다. 씬 안의 이름이
/// <c>SM_Rock_Pile_02 (17)</c> 처럼 붙어 있으므로 괄호를 떼고 찾고, 파티클은 프리팹 쪽에만
/// <c>FX_</c> 접두사가 붙어 있어 그것도 함께 시도합니다.
///
/// 찾는 곳이 <c>ThirdParty</c>와 <c>ThirdPartyUsed</c> <b>둘 다</b>인 것은 의도한 것입니다.
/// 이 풍경이 쓰는 바위 일부는 <c>ThirdPartyUsed</c> 에만 있어서, 한쪽만 뒤지면 13개가
/// 조용히 빠집니다.
/// </summary>
public static class WillowCreekLayoutExtractor
{
    private const string RootName = "WillowCreek";
    private const string AuthoredName = "Authored_Trees_Rocks_and_Riverbanks";
    private const string CliffsName = "Background_Cliffs";
    private const string WaterName = "Shallow_Stream_Water";
    private const string TerrainName = "Sculpted_River_Valley";

    private const string OutputPath =
        "Assets/Game/Features/Environment/Config/WillowCreekLayout.asset";

    private static readonly string[] SearchRoots = { "Assets/ThirdParty", "Assets/ThirdPartyUsed" };

    /// <summary>프리팹이 없어 우리가 따로 떠 둔 것들입니다.</summary>
    private static readonly Dictionary<string, string> LocalOverrides = new Dictionary<string, string>
    {
        { "SM_StreamParticle_Wide",
          "Assets/Game/Features/Environment/Prefabs/WillowCreek/PF_StreamParticle_Wide.prefab" },
        { "SM_StreamParticle_Small",
          "Assets/Game/Features/Environment/Prefabs/WillowCreek/PF_StreamParticle_Small.prefab" },
    };

    /// <summary>
    /// 씬 이름과 프리팹 이름이 <c>FX_</c> 접두사만으로는 안 맞는 것들입니다.
    /// 여기 있는 <c>SunBeams_Particle</c> 은 프리팹 쪽에 <c>_01</c> 이 더 붙어 있습니다.
    /// </summary>
    private static readonly Dictionary<string, string> NameAliases = new Dictionary<string, string>
    {
        { "SunBeams_Particle", "FX_SunBeams_Particle_01" },
    };

    [MenuItem("Tools/WillowCreek/배치표 추출")]
    public static void Extract()
    {
        GameObject root = GameObject.Find(RootName);
        if (root == null)
        {
            EditorUtility.DisplayDialog("WillowCreek",
                $"씬에서 '{RootName}' 을 찾지 못했습니다. 프리팹을 씬에 올린 뒤 다시 실행하십시오.", "확인");
            return;
        }

        Dictionary<string, string> index = BuildNameIndex();
        Transform rootTransform = root.transform;

        var placements = new List<WillowCreekLayout.Placement>();
        var unresolved = new List<string>();

        foreach (string containerName in new[] { AuthoredName, CliffsName })
        {
            Transform container = rootTransform.Find(containerName);
            if (container == null)
            {
                LogPrinter.LogWarning($"[WillowCreek] '{containerName}' 이 없습니다. 건너뜁니다.");
                continue;
            }

            foreach (Transform child in container)
            {
                GameObject source = Resolve(child.name, index);
                if (source == null) { unresolved.Add(child.name); continue; }

                placements.Add(new WillowCreekLayout.Placement
                {
                    Source = source,
                    LocalPosition = rootTransform.InverseTransformPoint(child.position),
                    LocalEuler = (Quaternion.Inverse(rootTransform.rotation) * child.rotation).eulerAngles,
                    LocalScale = child.lossyScale,
                    MaterialOverrides = MaterialsIfDifferent(child, source),
                });
            }
        }

        // 지형
        Terrain terrain = rootTransform.GetComponentInChildren<Terrain>(true);
        TerrainData terrainData = terrain != null ? terrain.terrainData : null;
        Vector3 terrainLocal = terrain != null
            ? rootTransform.InverseTransformPoint(terrain.transform.position)
            : Vector3.zero;
        Material terrainMaterial = terrain != null ? terrain.materialTemplate : null;
        if (terrain == null)
            LogPrinter.LogWarning($"[WillowCreek] '{TerrainName}' 의 Terrain 을 찾지 못했습니다.");

        // 수면
        Mesh waterMesh = null;
        Material waterMaterial = null;
        Vector3 waterPos = Vector3.zero, waterEuler = Vector3.zero, waterScale = Vector3.one;
        Transform water = rootTransform.Find(WaterName);
        if (water != null)
        {
            var mf = water.GetComponentInChildren<MeshFilter>(true);
            var mr = water.GetComponentInChildren<MeshRenderer>(true);
            if (mf != null) waterMesh = mf.sharedMesh;
            if (mr != null) waterMaterial = mr.sharedMaterial;
            waterPos = rootTransform.InverseTransformPoint(water.position);
            waterEuler = (Quaternion.Inverse(rootTransform.rotation) * water.rotation).eulerAngles;
            waterScale = water.lossyScale;
        }

        WillowCreekLayout asset = AssetDatabase.LoadAssetAtPath<WillowCreekLayout>(OutputPath);
        bool created = asset == null;
        if (created) asset = ScriptableObject.CreateInstance<WillowCreekLayout>();

        asset.Fill(terrainData, terrainLocal, terrainMaterial, placements.ToArray(),
            waterMesh, waterMaterial, waterPos, waterEuler, waterScale);

        if (created) AssetDatabase.CreateAsset(asset, OutputPath);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var report = new System.Text.StringBuilder();
        report.AppendLine($"[WillowCreek] 배치 {placements.Count}개를 {OutputPath} 에 {(created ? "새로 만들었습니다" : "덮어썼습니다")}.");
        report.AppendLine($"  지형: {(terrainData != null ? AssetDatabase.GetAssetPath(terrainData) : "없음")}");
        report.AppendLine($"  수면: {(waterMesh != null ? waterMesh.name : "없음")} / {(waterMaterial != null ? waterMaterial.name : "없음")}");
        if (unresolved.Count > 0)
            report.AppendLine($"  ★ 원본을 못 찾은 것 {unresolved.Count}개: {string.Join(", ", unresolved.ToArray())}");
        LogPrinter.Log(LogTag.WillowCreek, report.ToString());

        Selection.activeObject = asset;
    }

    /// <summary>
    /// <c>ThirdParty</c>·<c>ThirdPartyUsed</c> 안의 프리팹과 모델을 이름으로 색인합니다.
    /// 프리팹을 먼저 넣어 같은 이름이면 프리팹이 이깁니다 — 프리팹 쪽에 LODGroup 과
    /// 재질이 이미 붙어 있어 fbx 를 직접 세우는 것보다 원본에 가깝습니다.
    /// LOD 전용 메쉬는 원본 프리팹에 딸려 오므로 색인에서 뺍니다.
    /// </summary>
    private static Dictionary<string, string> BuildNameIndex()
    {
        var index = new Dictionary<string, string>();
        foreach (string filter in new[] { "t:Prefab", "t:Model" })
        {
            foreach (string guid in AssetDatabase.FindAssets(filter, SearchRoots))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/LODS/")) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                if (!index.ContainsKey(name)) index[name] = path;
            }
        }
        return index;
    }

    private static GameObject Resolve(string sceneName, Dictionary<string, string> index)
    {
        string baseName = sceneName;
        int paren = baseName.IndexOf(" (");
        if (paren > 0) baseName = baseName.Substring(0, paren);

        if (LocalOverrides.TryGetValue(baseName, out string localPath))
        {
            var local = AssetDatabase.LoadAssetAtPath<GameObject>(localPath);
            if (local != null) return local;
            LogPrinter.LogWarning($"[WillowCreek] {localPath} 가 아직 없습니다. 개울 파티클 프리팹을 먼저 만드십시오.");
            return null;
        }

        if (NameAliases.TryGetValue(baseName, out string alias)) baseName = alias;

        if (index.TryGetValue(baseName, out string path))
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);

        // 파티클은 씬 쪽 이름에 FX_ 가 빠져 있습니다.
        if (index.TryGetValue("FX_" + baseName, out string fxPath))
            return AssetDatabase.LoadAssetAtPath<GameObject>(fxPath);

        return null;
    }

    /// <summary>
    /// 원본 프리팹과 재질이 다를 때만 기록합니다. 전부 기록해도 동작은 같지만, 표가
    /// 커지고 "여기는 원본과 다르다"는 정보가 묻힙니다.
    /// </summary>
    private static Material[] MaterialsIfDifferent(Transform sceneObject, GameObject source)
    {
        var sceneRenderer = sceneObject.GetComponentInChildren<MeshRenderer>(true);
        var sourceRenderer = source.GetComponentInChildren<MeshRenderer>(true);
        if (sceneRenderer == null) return null;
        if (sourceRenderer == null) return sceneRenderer.sharedMaterials;

        Material[] scene = sceneRenderer.sharedMaterials;
        Material[] original = sourceRenderer.sharedMaterials;
        if (scene.Length != original.Length) return scene;

        for (int i = 0; i < scene.Length; i++)
            if (scene[i] != original[i]) return scene;

        return null;
    }
}
