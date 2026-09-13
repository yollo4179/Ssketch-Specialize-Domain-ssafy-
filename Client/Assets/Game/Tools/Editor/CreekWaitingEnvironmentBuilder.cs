using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>개울 숲 대기방의 식생과 실제 산맥 경계를 프리팹에 저장한다.</summary>
public static class CreekWaitingEnvironmentBuilder
{
    private const string Folder = "Assets/Game/Features/Environment/Prefabs/CreekWaitingRoom";
    private const string Path = Folder + "/PF_CreekWaitingRoom.prefab";

    [MenuItem("Tools/Waiting Yard/Build Creek Waiting Environment")]
    public static void Repair()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode before repairing the prefab.");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Game/Features/Environment/Prefabs", "CreekWaitingRoom");
        var layout = AssetDatabase.LoadAssetAtPath<WillowCreekLayout>(
            "Assets/Game/Features/Environment/Config/WillowCreekLayout.asset");
        if (GameObject.Find("WillowCreekForest") != null)
            throw new System.InvalidOperationException("A live forest already exists; do not replace scene content.");
        var layoutCopy = Object.Instantiate(layout);
        var copySettings = new SerializedObject(layoutCopy);
        copySettings.FindProperty("_environmentPrefab").objectReferenceValue = null;
        copySettings.ApplyModifiedPropertiesWithoutUndo();
        GameObject root = WillowCreekBootstrap.EnsureBuilt(layoutCopy, Vector3.zero, 0f);
        try
        {
            StabilizeVegetation(root);
            BuildMountains(root);
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/WaitingDaySky.mat");
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                sky.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.5f));
                sky.SetColor("_GroundColor", new Color(0.45f, 0.48f, 0.45f));
                sky.SetFloat("_Exposure", 1.2f);
                AssetDatabase.CreateAsset(sky, Folder + "/WaitingDaySky.mat");
            }
            var zone = root.GetComponent<LocalDaylightZone>();
            if (zone == null) zone = root.AddComponent<LocalDaylightZone>();
            var serialized = new SerializedObject(zone);
            serialized.FindProperty("_skybox").objectReferenceValue = sky;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AddFallRecovery(root);
            root.name = "PF_CreekWaitingRoom";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, Path);
            if (saved == null) throw new System.InvalidOperationException("Could not save waiting environment.");
            var settings = new SerializedObject(layout);
            settings.FindProperty("_environmentPrefab").objectReferenceValue = saved;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(layout);
        }
        finally { Object.DestroyImmediate(root); Object.DestroyImmediate(layoutCopy); }
        AssetDatabase.SaveAssets();
        Debug.Log("[CreekWaitingEnvironmentBuilder] Saved vegetation, continuous mountain collision and local daylight.");
    }

    public static void AddFallRecovery(GameObject root)
    {
        const string configPath = "Assets/Game/Features/Environment/Config/CreekFallRecovery.asset";
        var config = AssetDatabase.LoadAssetAtPath<FallRecoveryConfig>(configPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<FallRecoveryConfig>();
            AssetDatabase.CreateAsset(config, configPath);
        }
        var recovery = root.GetComponent<FallRecoveryZone>();
        if (recovery == null) recovery = root.AddComponent<FallRecoveryZone>();
        recovery.Configure(config);
    }

    private static void StabilizeVegetation(GameObject root)
    {
        var replacements = new Dictionary<Material, Material>();
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                Material original = materials[i];
                if (original == null || !original.HasProperty("_Big_Wind_Amount")) continue;
                if (!replacements.TryGetValue(original, out Material stable))
                {
                    string path = Folder + "/Stable_" + original.name + ".mat";
                    stable = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (stable == null)
                    {
                        stable = new Material(original);
                        AssetDatabase.CreateAsset(stable, path);
                    }
                    stable.SetFloat("_Big_Wind_Amount", 0f);
                    stable.SetFloat("_Small_Wind_Amount", 0f);
                    // Alpha-to-coverage without MSAA produces broken thin leaf silhouettes.
                    if (stable.HasProperty("_AlphaToMask")) stable.SetFloat("_AlphaToMask", 0f);
                    EditorUtility.SetDirty(stable);
                    replacements.Add(original, stable);
                }
                materials[i] = stable;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = materials;
        }
        foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>(true))
        {
            LOD[] lods = group.GetLODs();
            if (lods.Length == 0) continue;
            // Retain detailed silhouettes at village distances, avoiding mismatched leaf cards.
            lods[0].screenRelativeTransitionHeight = 0.025f;
            for (int i = 1; i < lods.Length; i++)
                lods[i].screenRelativeTransitionHeight = 0.01f / i;
            group.SetLODs(lods);
            group.RecalculateBounds();
        }
    }

    private static void BuildMountains(GameObject root)
    {
        Transform old = root.transform.Find("Outer_Rock_Enclosure");
        if (old != null) old.gameObject.SetActive(false);
        Transform existing = root.transform.Find("Continuous_Mountain_Enclosure");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        const int segments = 128;
        float[] radii = { 17.5f, 19f, 21f, 26f, 36f };
        float[] heights = { -5f, 3f, 9f, 13f, -5f };
        var grid = new Vector3[5, segments];
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            direction /= Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            float variation = Mathf.Sin(angle * 9f) * 2f + Mathf.Cos(angle * 5f) * 1.5f;
            for (int ring = 0; ring < 5; ring++)
                grid[ring, i] = new Vector3(direction.x * radii[ring],
                    heights[ring] + (ring == 2 || ring == 3 ? variation : 0f), direction.y * radii[ring]);
        }
        for (int ring = 0; ring < 4; ring++)
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                AddTriangle(vertices, triangles, grid[ring, i], grid[ring, next], grid[ring + 1, i]);
                AddTriangle(vertices, triangles, grid[ring, next], grid[ring + 1, next], grid[ring + 1, i]);
            }
        string meshPath = Folder + "/ContinuousMountains.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, meshPath); }
        mesh.Clear();
        mesh.name = "ContinuousMountains";
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        string materialPath = Folder + "/MountainStone.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(0.38f, 0.43f, 0.31f));
            material.SetFloat("_Smoothness", 0f);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        var mountain = new GameObject("Continuous_Mountain_Enclosure");
        mountain.transform.SetParent(root.transform, false);
        mountain.AddComponent<MeshFilter>().sharedMesh = mesh;
        mountain.AddComponent<MeshRenderer>().sharedMaterial = material;
        mountain.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    private static void AddTriangle(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
    {
        int start = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
    }
}
