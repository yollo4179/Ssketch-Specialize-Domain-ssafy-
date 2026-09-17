using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Authors the main village using the waiting forest's actual assets and palette.</summary>
public static class MainMapNatureBuilder
{
    private const string Folder = "Assets/Game/Features/Environment/Prefabs/MainVillageNature";
    private static MapLayoutConfig layout;
    private static List<Vector3[]> paths;
    private static readonly List<Vector3> treePositions = new List<Vector3>();
    private static System.Random random;
    private static TerrainData builtTerrain;
    private static float Next(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    [MenuItem("Tools/Main Map/Build Waiting Forest Style")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game/Features/Environment/Prefabs", "MainVillageNature");
        layout = AssetDatabase.LoadAssetAtPath<MapLayoutConfig>("Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        paths = VillagePaths.Build(layout);
        random = new System.Random(91426);
        treePositions.Clear();
        var reference = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Features/Environment/Prefabs/CreekWaitingRoom/PF_CreekWaitingRoom.prefab");
        var root = new GameObject("PF_MainVillageNature");
        try
        {
            Terrain source = reference.GetComponentInChildren<Terrain>();
            Terrain terrain = BuildTerrain(root, source);
            var trees = new List<Transform>(); var rocks = new List<Transform>();
            var plants = new List<Transform>();
            foreach (Transform t in reference.transform.Find("Authored_Trees_Rocks_and_Riverbanks"))
            {
                // Keep authored leaf colours and scales, not modified catalog tints.
                if (t.name.StartsWith("SM_Tree_") && !t.name.Contains("Giant")) trees.Add(t);
                else if (t.name.StartsWith("SM_Rock_") && !t.name.Contains("Small")) rocks.Add(t);
                else if (t.name.StartsWith("SM_Plant_") && !t.name.Contains("Lilly") && !t.name.Contains("Reeds")) plants.Add(t);
            }
            Transform forest = Group(root, "Birch_Willow_and_Pine_Groves");
            for (int i = 0, attempts = 0; i < 118 && attempts < 8000; attempts++)
            {
                Vector3 p = Point(19, 58);
                if (Protected(p, 3.5f) || treePositions.Exists(v => Vector3.Distance(v, p) < 4.8f)) continue;
                Place(trees[random.Next(trees.Count)], forest, p, Next(.8f, 1.17f));
                treePositions.Add(p); i++;
            }
            Transform stones = Group(root, "Natural_Rock_Groups");
            for (int i = 0, attempts = 0; i < 30 && attempts < 2000; attempts++)
            {
                Vector3 p = Point(17, 57);
                if (Protected(p, 4f)) continue;
                Place(rocks[random.Next(rocks.Count)], stones, p, Next(.7f, 1.2f)); i++;
            }
            Transform undergrowth = Group(root, "Flower_and_Fern_Patches");
            for (int i = 0, attempts = 0; i < 540 && attempts < 8000; attempts++)
            {
                Vector3 p = Point(12, 58);
                if (Protected(p, 1f)) continue;
                // Patchy cover leaves readable clearings rather than an even grass carpet.
                if (Mathf.PerlinNoise(p.x * .1f + 9, p.z * .1f + 24) < .43f) continue;
                GameObject plant = Place(plants[random.Next(plants.Count)], undergrowth, p, Next(.65f, 1.15f));
                foreach (Collider c in plant.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                i++;
            }
            BuildMountains(root, reference);
            MainMapDetailBuilder.ExportUsedAssets();
            MainMapDetailBuilder.BuildDetails(root);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/PF_MainVillageNature.prefab");
            var config = new SerializedObject(layout);
            config.FindProperty("_environmentPrefab").objectReferenceValue = saved;
            config.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            LogPrinter.Log(LogTag.MainMapNature, "[MainMapNature] Authored waiting-style terrain, groves, rock groups and mountain enclosure.");
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static Terrain BuildTerrain(GameObject root, Terrain source)
    {
        string path = Folder + "/VillageTerrain.asset";
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
        if (data == null) { data = new TerrainData(); AssetDatabase.CreateAsset(data, path); }
        data.heightmapResolution = 257;
        data.size = new Vector3(250, 12, 250);
        data.terrainLayers = source.terrainData.terrainLayers;
        var heights = new float[257, 257];
        for (int z = 0; z < 257; z++) for (int x = 0; x < 257; x++)
            heights[z, x] = Height(new Vector3(x * 250f / 256 - 125, 0, z * 250f / 256 - 125)) / 12f;
        data.SetHeights(0, 0, heights);
        builtTerrain = data;
        data.alphamapResolution = 256;
        int layers = data.terrainLayers.Length;
        var paint = new float[256, 256, layers];
        for (int z = 0; z < 256; z++) for (int x = 0; x < 256; x++)
        {
            Vector3 p = new Vector3(x * 250f / 255 - 125, 0, z * 250f / 255 - 125);
            float noise = Mathf.PerlinNoise(p.x * .09f + 18, p.z * .09f + 12);
            bool pathArea = VillagePaths.IsNearPath(paths, p, 0f) || p.magnitude < 8f;
            float sand = pathArea ? .83f : Mathf.Clamp01((.53f - noise) * 2.2f) * .6f;
            float flowers = pathArea ? 0 : Mathf.Clamp01((noise - .54f) * 2f) * .65f;
            paint[z, x, 0] = 1 - sand - flowers;
            paint[z, x, 2] = sand;
            paint[z, x, 4] = flowers;
        }
        data.SetAlphamaps(0, 0, paint);
        EditorUtility.SetDirty(data);
        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "Sculpted_Meadow_and_Soft_Paths";
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = new Vector3(-125, .008f, -125);
        var terrain = go.GetComponent<Terrain>();
        terrain.materialTemplate = source.materialTemplate;
        terrain.heightmapPixelError = 3;
        return terrain;
    }

    private static float Height(Vector3 p)
    {
        if (Protected(p, 5f)) return 0;
        float distance = p.magnitude;
        float fade = Mathf.SmoothStep(0, 1, Mathf.Clamp01((distance - 13) / 9));
        // Low relief between gameplay corridors. Keep all bases, stations and paths level.
        float h = Mathf.PerlinNoise(p.x * .035f + 17, p.z * .035f + 41) * 1.8f;
        float edge = Mathf.Clamp01((distance - 57) / 12);
        return (h * fade + edge * 1.2f) * ClearanceBlend(p);
    }

    private static float ClearanceBlend(Vector3 p)
    {
        float factor = 1;
        foreach (float a in layout.HouseAnglesDeg)
            factor = Mathf.Min(factor, Mathf.SmoothStep(0, 1, (Vector3.Distance(p, MapLayoutConfig.PositionOnRing(layout.HouseRingRadius, a)) - 13f) / 6f));
        if (VillagePaths.IsNearPath(paths, p, 8f)) factor *= .2f;
        return factor;
    }

    private static bool Protected(Vector3 p, float margin)
    {
        if (p.magnitude < layout.VillageCoreRadius + margin || VillagePaths.IsNearPath(paths, p, margin)) return true;
        foreach (float a in layout.HouseAnglesDeg)
            if (Vector3.Distance(p, MapLayoutConfig.PositionOnRing(layout.HouseRingRadius, a)) < 12.5f + margin) return true;
        foreach (var prop in layout.PlacedProps)
            if (Vector3.Distance(p, MapLayoutConfig.PositionOnRing(prop.Radius, prop.AngleDeg)) < prop.Clearance + margin + 2) return true;
        return false;
    }

    private static Vector3 Point(float min, float max)
    {
        float angle = Next(0, Mathf.PI * 2), radius = Mathf.Sqrt(Next(min * min, max * max));
        return new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
    }

    private static Transform Group(GameObject root, string name)
    {
        var g = new GameObject(name); g.transform.SetParent(root.transform, false); return g.transform;
    }

    private static GameObject Place(Transform source, Transform parent, Vector3 position, float scale)
    {
        var g = Object.Instantiate(source.gameObject, parent);
        g.name = source.name;
        position.y = builtTerrain.GetInterpolatedHeight((position.x + 125) / 250f, (position.z + 125) / 250f) + .008f;
        g.transform.localPosition = position;
        g.transform.localRotation = Quaternion.Euler(0, Next(0, 360), 0);
        g.transform.localScale = source.localScale * scale;
        return g;
    }

    private static void BuildMountains(GameObject root, GameObject reference)
    {
        Transform group = Group(root, "Lavender_Stone_Mountain_Enclosure");
        Transform mountains = reference.transform.Find("Asset_Mountain_Enclosure");
        var templates = new List<Transform>();
        foreach (Transform t in mountains) if (t.GetComponentInChildren<MeshFilter>() != null && t.name.StartsWith("CreekCliff_")) templates.Add(t);
        if (templates.Count == 0) throw new System.InvalidOperationException("Waiting mountain references missing.");
        for (int i = 0; i < 18; i++)
        {
            var source = templates[i % templates.Count];
            var g = Object.Instantiate(source.gameObject, group);
            g.transform.localRotation = Quaternion.identity;
            Bounds b = g.GetComponentInChildren<Renderer>().bounds;
            foreach (var r in g.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            float scale = 62f / Mathf.Max(b.size.x, b.size.z);
            g.transform.localScale *= scale;
            g.transform.localPosition = MapLayoutConfig.PositionOnRing(89f, i * 20f) + Vector3.down * 2f;
            g.transform.localRotation = Quaternion.Euler(0, i * 20f + 37f, 0);
        }
    }
}
