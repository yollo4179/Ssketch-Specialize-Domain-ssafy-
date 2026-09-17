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
            BuildContinuousFloor(root);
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
        LogPrinter.Log(LogTag.CreekWaitingEnvironmentBuilder, "[CreekWaitingEnvironmentBuilder] Saved vegetation, continuous mountain collision and local daylight.");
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

    [MenuItem("Tools/Waiting Yard/Repair Floor Only")]
    public static void RepairFloor()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");
        var root = PrefabUtility.LoadPrefabContents(Path);
        try
        {
            BuildContinuousFloor(root);
            PrefabUtility.SaveAsPrefabAsset(root, Path);
            AssetDatabase.SaveAssets();
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void BuildContinuousFloor(GameObject root)
    {
        var existing = root.transform.Find("ContinuousFloorSupport");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        var terrain = root.GetComponentInChildren<Terrain>();
        if (terrain == null) throw new System.InvalidOperationException("Waiting terrain is missing.");
        var data = terrain.terrainData;
        Vector3 origin = terrain.transform.localPosition;
        var group = new GameObject("ContinuousFloorSupport");
        group.transform.SetParent(root.transform, false);
        const int count = 129;
        const float half = 32f, step = .5f;
        var vertices = new Vector3[count * count];
        var uv = new Vector2[vertices.Length];
        var triangles = new List<int>();
        float minimum = float.MaxValue;
        for (int z = 0; z < count; z++)
        for (int x = 0; x < count; x++)
        {
            float px = -half + x * step, pz = -half + z * step;
            float y = origin.y + data.GetInterpolatedHeight(
                Mathf.Clamp01((px - origin.x) / data.size.x),
                Mathf.Clamp01((pz - origin.z) / data.size.z));
            minimum = Mathf.Min(minimum, y);
            int index = z * count + x;
            vertices[index] = new Vector3(px, y - .025f, pz);
            uv[index] = new Vector2(px / 8f, pz / 8f);
            if (x == count - 1 || z == count - 1) continue;
            // Overlap the terrain edge by half a metre; leave the creek interior intact.
            if (px >= origin.x + .5f && px + step <= origin.x + data.size.x - .5f &&
                pz >= origin.z + .5f && pz + step <= origin.z + data.size.z - .5f) continue;
            triangles.Add(index); triangles.Add(index + count); triangles.Add(index + 1);
            triangles.Add(index + 1); triangles.Add(index + count); triangles.Add(index + count + 1);
        }
        string meshPath = Folder + "/ContinuousFloorSkirt.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, meshPath); }
        mesh.Clear(); mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh);
        group.AddComponent<MeshFilter>().sharedMesh = mesh;
        group.AddComponent<MeshCollider>().sharedMesh = mesh;
        string materialPath = Folder + "/ContinuousFloorSoil.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        if (data.terrainLayers.Length > 0)
            material.SetTexture("_BaseMap", data.terrainLayers[0].diffuseTexture);
        material.SetFloat("_Smoothness", 0f);
        EditorUtility.SetDirty(material);
        group.AddComponent<MeshRenderer>().sharedMaterial = material;
        var support = new GameObject("SealedUndergroundFloor");
        support.transform.SetParent(group.transform, false);
        support.transform.localPosition = new Vector3(0, minimum - 1.05f, 0);
        support.AddComponent<BoxCollider>().size = new Vector3(64, 2, 64);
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

    [MenuItem("Tools/Waiting Yard/Refine Mountains Only")]
    public static void RefineMountains()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");
        var root = PrefabUtility.LoadPrefabContents(Path);
        try
        {
            BuildMountains(root);
            PrefabUtility.SaveAsPrefabAsset(root, Path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }

    private static void BuildMountains(GameObject root)
    {
        foreach (string name in new[] { "Continuous_Mountain_Enclosure", "Asset_Mountain_Enclosure", "Summit_Invisible_Barrier" })
        {
            Transform previous = root.transform.Find(name);
            if (previous != null) Object.DestroyImmediate(previous.gameObject);
        }
        const string vendor = "Assets/ThirdPartyUsed/Synty/PolygonNature/Prefabs/";
        var mountainA = AssetDatabase.LoadAssetAtPath<GameObject>(vendor + "Terrain/SM_Terrain_Mountain_01.prefab");
        var mountainB = AssetDatabase.LoadAssetAtPath<GameObject>(vendor + "Terrain/SM_Terrain_Mountain_03.prefab");
        var boulder = AssetDatabase.LoadAssetAtPath<GameObject>(vendor + "Rocks/SM_Rock_Boulder_01.prefab");
        var cluster = AssetDatabase.LoadAssetAtPath<GameObject>(vendor + "Rocks/SM_Rock_Cluster_Large_01.prefab");
        var cliffMaterial = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Game/Features/Environment/Prefabs/WillowCreek/Reference_LavenderCliff.mat");
        if (mountainA == null || mountainB == null || boulder == null || cluster == null || cliffMaterial == null)
            throw new System.InvalidOperationException("The existing creek mountain/rock assets are required.");
        var group = new GameObject("Asset_Mountain_Enclosure");
        group.transform.SetParent(root.transform, false);
        for (int i = 0; i < 24; i++)
        {
            float angle = i * Mathf.PI * 2f / 24f;
            Vector3 direction = SquareDirection(angle);
            bool broad = i % 3 == 1;
            var mountain = (GameObject)PrefabUtility.InstantiatePrefab(broad ? mountainB : mountainA, group.transform);
            mountain.name = "CreekCliff_" + i.ToString("D2");
            mountain.transform.localPosition = direction * (32f + Mathf.Sin(angle * 5f) * 1.5f) + Vector3.down * 1.8f;
            mountain.transform.localRotation = Quaternion.Euler(0, i * 137.5f, 0);
            float scale = broad ? 0.66f : 0.46f + (i % 4) * 0.035f;
            mountain.transform.localScale = new Vector3(scale, scale * (0.95f + (i % 3) * 0.08f), scale);
            foreach (var renderer in mountain.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int j = 0; j < materials.Length; j++) materials[j] = cliffMaterial;
                renderer.sharedMaterials = materials;
            }
            EnsureMeshColliders(mountain);
        }
        for (int i = 0; i < 40; i++)
        {
            float angle = (i + 0.35f) * Mathf.PI * 2f / 40f;
            var source = i % 3 == 0 ? boulder : cluster;
            var rock = (GameObject)PrefabUtility.InstantiatePrefab(source, group.transform);
            rock.name = "CreekFoothill_" + i.ToString("D2");
            rock.transform.localPosition = SquareDirection(angle) * (22.5f + (i % 3) * 0.6f)
                + Vector3.down * 0.6f;
            rock.transform.localRotation = Quaternion.Euler(0, i * 73f, 0);
            rock.transform.localScale = Vector3.one * (i % 3 == 0 ? 2.8f : 1.65f);
            EnsureMeshColliders(rock);
        }

        // A closed invisible perimeter is buried in the overlapping asset ridge.
        // It extends above all summits so jumping across a low saddle is also blocked.
        var barrier = new GameObject("Summit_Invisible_Barrier");
        barrier.transform.SetParent(root.transform, false);
        const int segments = 64;
        for (int i = 0; i < segments; i++)
        {
            Vector3 a = SquareDirection(i * Mathf.PI * 2f / segments) * 30f;
            Vector3 b = SquareDirection((i + 1) * Mathf.PI * 2f / segments) * 30f;
            Vector3 tangent = b - a;
            var wall = new GameObject("RidgeGuard_" + i.ToString("D2"));
            wall.transform.SetParent(barrier.transform, false);
            wall.transform.localPosition = (a + b) * 0.5f + Vector3.up * 32.5f;
            wall.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(tangent, Vector3.up));
            wall.AddComponent<BoxCollider>().size = new Vector3(tangent.magnitude + 0.8f, 85f, 1.2f);
        }
    }

    private static Vector3 SquareDirection(float angle)
    {
        var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
        return direction / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.z));
    }

    private static void EnsureMeshColliders(GameObject root)
    {
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null) continue;
            filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }
    }
}
