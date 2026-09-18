using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Reusable scenic groups built from the installed Synty Nature prop collection.</summary>
public static class MainMapDetailBuilder
{
    private const string MapPath = "Assets/Game/Features/Environment/Prefabs/MainVillageNature/PF_MainVillageNature.prefab";
    private const string Vendor = "Assets/ThirdPartyUsed/Synty/PolygonNature/Prefabs/";
    private static readonly string[] Assets = {
        "Props/SM_Prop_Fence_01", "Props/SM_Prop_Fence_02", "Props/SM_Prop_RoadSign_01",
        "Props/SM_Prop_CampFire_01", "Props/SM_Prop_Chest_Wood_01",
        "Props/SM_Prop_Pillar_Arch_Moss_01", "Props/SM_Prop_Pillar_Broken_Moss_01",
        "Props/SM_Prop_Pillar_Moss_01", "Props/SM_Prop_StoneWall_03",
        "Trees/SM_Tree_Log_01", "Trees/SM_Tree_Log_02", "Trees/SM_Tree_Stump_01"
    };
    private static Terrain terrain;
    private static Transform root;

    [MenuItem("Tools/Main Map/Add Synty Scenic Details")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");
        ExportUsedAssets();
        GameObject map = PrefabUtility.LoadPrefabContents(MapPath);
        try { BuildDetails(map); PrefabUtility.SaveAsPrefabAsset(map, MapPath); AssetDatabase.SaveAssets(); }
        finally { PrefabUtility.UnloadPrefabContents(map); }
    }

    public static void BuildDetails(GameObject map)
    {
        terrain = map.GetComponentInChildren<Terrain>();
        var old = map.transform.Find("Synty_Village_Details");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        root = new GameObject("Synty_Village_Details").transform;
        root.SetParent(map.transform, false);
        var layout = AssetDatabase.LoadAssetAtPath<MapLayoutConfig>("Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        var paths = VillagePaths.Build(layout);
        // Four garden edges sit beside houses, leaving the double doors and patio open.
        for (int i = 0; i < 4; i++)
        {
            float a = layout.HouseAnglesDeg[i];
            Vector3 home = MapLayoutConfig.PositionOnRing(layout.HouseRingRadius, a);
            Quaternion rotation = Quaternion.LookRotation(home.normalized);
            Transform garden = Group("HouseGarden_" + i);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int n = 0; n < 3; n++)
                    Put(0, garden, home + rotation * new Vector3(side * 8.3f, 0, -1f + n * 2.5f), a, .82f);
                Put(8, garden, home + rotation * new Vector3(side * 7.2f, 0, 5.2f), a + 90, 1f);
                Put(11, garden, home + rotation * new Vector3(side * 7f, 0, .6f), a, .75f);
            }
            Put(4, garden, home + rotation * new Vector3(6.8f, 0, 2.7f), a + 90, .8f);
            Vector3 sign = paths[i][12];
            Vector3 tangent = (paths[i][13] - paths[i][11]).normalized;
            sign += Vector3.Cross(tangent, Vector3.up) * 4.8f;
            Put(2, Group("PathSign_" + i), sign, a + 90, .85f);
        }
        // Distinct destinations in each quadrant, with modest footprints and no path obstruction.
        for (int q = 0; q < 4; q++)
        {
            Vector3 center = FindClearing(map, paths, layout, q);
            Transform group = Group(q % 2 == 0 ? "WoodlandRest_" + q : "MossyRuins_" + q);
            float yaw = q * 90f;
            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            if (q % 2 == 0)
            {
                Put(3, group, center, yaw, 1.05f);
                Put(9, group, center + turn * new Vector3(-2.1f, 0, 0), yaw, 1f);
                Put(10, group, center + turn * new Vector3(2.1f, 0, 0), yaw + 180, .9f);
                Put(11, group, center + turn * new Vector3(0, 0, 2.2f), yaw, .8f);
                Put(4, group, center + turn * new Vector3(-2.6f, 0, 2.1f), yaw + 15, .8f);
                Put(1, group, center + turn * new Vector3(0, 0, 3.6f), yaw, 1f);
            }
            else
            {
                Put(5, group, center, yaw, 1.35f);
                Put(7, group, center + turn * new Vector3(-2.3f, 0, .7f), yaw, 1f);
                Put(6, group, center + turn * new Vector3(2.2f, 0, .4f), yaw + 32, 1.2f);
                Put(8, group, center + turn * new Vector3(-2.2f, 0, 2.4f), yaw - 15, 1f);
                Put(8, group, center + turn * new Vector3(-.8f, 0, 2.7f), yaw + 15, .8f);
                Put(11, group, center + turn * new Vector3(2.3f, 0, 2.8f), yaw, .85f);
            }
        }
        AddChaseCover(map);
    }

    [MenuItem("Tools/Main Map/Add Chase Cover")]
    public static void ApplyChaseCover()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");
        var map = PrefabUtility.LoadPrefabContents(MapPath);
        try { AddChaseCover(map); PrefabUtility.SaveAsPrefabAsset(map, MapPath); AssetDatabase.SaveAssets(); }
        finally { PrefabUtility.UnloadPrefabContents(map); }
    }

    private static void AddChaseCover(GameObject map)
    {
        terrain = map.GetComponentInChildren<Terrain>();
        root = map.transform.Find("Synty_Village_Details");
        var previous = root.Find("ChaseCover");
        if (previous != null) Object.DestroyImmediate(previous.gameObject);
        Transform covers = Group("ChaseCover");
        // Offset opaque screens break sight without closing the clearing into a dead end.
        for (int q = 0; q < 4; q++)
        {
            Transform scene = root.Find(q % 2 == 0 ? "WoodlandRest_" + q : "MossyRuins_" + q);
            Vector3 center = scene.GetChild(0).localPosition; center.y = 0;
            SmoothEscapeGround(center);
            // Reserve both escape flanks, including the real extent of the old rock scatter.
            foreach (string name in new[] { "Birch_Willow_and_Pine_Groves", "Natural_Rock_Groups" })
            {
                var remove = new List<GameObject>();
                foreach (Transform t in map.transform.Find(name))
                {
                    Vector3 point = t.localPosition; point.y = 0;
                    bool overlap = Vector3.Distance(center, point) < 7.8f;
                    if (name.StartsWith("Natural")) foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                    {
                        Vector3 test = map.transform.TransformPoint(center); test.y = r.bounds.center.y;
                        overlap |= r.bounds.SqrDistance(test) < 7.8f * 7.8f;
                    }
                    if (overlap) remove.Add(t.gameObject);
                }
                foreach (var obj in remove) Object.DestroyImmediate(obj);
            }
            Quaternion turn = Quaternion.Euler(0, q * 90, 0);
            for (int side = -1; side <= 1; side += 2)
            for (int segment = -1; segment <= 1; segment++)
            {
                Vector3 offset = new Vector3(segment * 1.8f + side * .9f, 0, side * 3.35f);
                CoverWall(covers, center + turn * offset, q * 90, "Clearing_" + q + "_Screen_" + side);
            }
        }
        var layout = AssetDatabase.LoadAssetAtPath<MapLayoutConfig>("Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        for (int i = 0; i < 4; i++)
        {
            float a = layout.HouseAnglesDeg[i];
            Vector3 home = MapLayoutConfig.PositionOnRing(layout.HouseRingRadius, a);
            Quaternion turn = Quaternion.LookRotation(home);
            for (int side = -1; side <= 1; side += 2)
            for (int segment = 0; segment < 2; segment++)
                CoverWall(covers, home + turn * new Vector3(side * 8.3f, 0, .2f + segment * 1.8f), a, "House_" + i + "_SideCover");
        }
        foreach (string name in new[] { "Birch_Willow_and_Pine_Groves", "Natural_Rock_Groups", "Flower_and_Fern_Patches" })
            foreach (Transform t in map.transform.Find(name))
            {
                Vector3 p = t.localPosition;
                p.y = terrain.terrainData.GetInterpolatedHeight((p.x + 125) / 250f, (p.z + 125) / 250f) + .008f;
                t.localPosition = p;
            }
    }

    private static void SmoothEscapeGround(Vector3 center)
    {
        var data = terrain.terrainData;
        int resolution = data.heightmapResolution;
        float[,] heights = data.GetHeights(0, 0, resolution, resolution);
        float level = data.GetInterpolatedHeight((center.x + 125) / 250f, (center.z + 125) / 250f) / data.size.y;
        for (int z = 0; z < resolution; z++) for (int x = 0; x < resolution; x++)
        {
            Vector3 p = new Vector3(x * data.size.x / (resolution - 1) - 125, 0, z * data.size.z / (resolution - 1) - 125);
            float distance = Vector3.Distance(p, center);
            if (distance >= 12) continue;
            float blend = Mathf.SmoothStep(0, 1, Mathf.Clamp01((distance - 8) / 4));
            heights[z, x] = Mathf.Lerp(level, heights[z, x], blend);
        }
        data.SetHeights(0, 0, heights); EditorUtility.SetDirty(data);
    }

    private static void CoverWall(Transform parent, Vector3 p, float yaw, string label)
    {
        Put(8, parent, p, yaw, 1.45f);
        Transform wall = parent.GetChild(parent.childCount - 1);
        wall.name = label;
        // A 2.3m opaque wall hides the character; original low walls only decorate ankles.
        Vector3 scale = wall.localScale; scale.y *= 1.5f; wall.localScale = scale;
    }

    private static Vector3 FindClearing(GameObject map, List<Vector3[]> paths, MapLayoutConfig layout, int quadrant)
    {
        float best = -1; Vector3 chosen = Vector3.zero;
        for (int angle = 22; angle <= 68; angle += 4)
        for (int radius = 19; radius <= 47; radius += 2)
        {
            Vector3 p = MapLayoutConfig.PositionOnRing(radius, quadrant * 90 + angle);
            if (VillagePaths.IsNearPath(paths, p, 5.5f)) continue;
            float score = 100;
            foreach (var prop in layout.PlacedProps)
                score = Mathf.Min(score, Vector3.Distance(p, MapLayoutConfig.PositionOnRing(prop.Radius, prop.AngleDeg)) - prop.Clearance);
            foreach (string name in new[] { "Birch_Willow_and_Pine_Groves", "Natural_Rock_Groups" })
            {
                Transform objects = map.transform.Find(name);
                foreach (Transform t in objects)
                {
                    Vector3 point = t.localPosition; point.y = 0;
                    float distance = Vector3.Distance(p, point) - 1.5f;
                    if (name.StartsWith("Natural"))
                    {
                        foreach (Renderer renderer in t.GetComponentsInChildren<Renderer>())
                        {
                            Vector3 test = map.transform.TransformPoint(p);
                            test.y = renderer.bounds.center.y;
                            distance = Mathf.Min(distance, Mathf.Sqrt(renderer.bounds.SqrDistance(test)));
                        }
                    }
                    score = Mathf.Min(score, distance);
                }
            }
            if (score > best) { best = score; chosen = p; }
        }
        if (best < 0) throw new System.InvalidOperationException("No scenic clearing in quadrant " + quadrant);
        // Make a small designed clearing where the old random scatter is too dense.
        // Only generated nature groups are touched; gameplay and manually placed landmarks remain.
        foreach (string name in new[] { "Birch_Willow_and_Pine_Groves", "Natural_Rock_Groups", "Flower_and_Fern_Patches" })
        {
            Transform objects = map.transform.Find(name);
            var remove = new List<GameObject>();
            foreach (Transform t in objects)
            {
                Vector3 point = t.localPosition; point.y = 0;
                bool overlaps = Vector3.Distance(chosen, point) < (name.StartsWith("Birch") ? 5.5f : 4.5f);
                if (name.StartsWith("Natural")) foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                {
                    Vector3 test = map.transform.TransformPoint(chosen); test.y = r.bounds.center.y;
                    overlaps |= r.bounds.SqrDistance(test) < 4.5f * 4.5f;
                }
                if (overlaps) remove.Add(t.gameObject);
            }
            foreach (GameObject g in remove) Object.DestroyImmediate(g);
        }
        return chosen;
    }

    private static Transform Group(string name)
    {
        var g = new GameObject(name); g.transform.SetParent(root, false); return g.transform;
    }

    /// <summary>
    /// Assets that may be nudged out of alignment: rocks, walls, logs, stumps and pillars.
    /// </summary>
    /// <remarks>
    /// Fences, signs, campfires and chests are left exact. A fence row bent by a few degrees
    /// reads as broken rather than natural, and a leaning signpost looks like a bug.
    /// </remarks>
    private static readonly int[] Natural = { 5, 6, 7, 8, 9, 10, 11 };

    private static void Put(int asset, Transform parent, Vector3 p, float yaw, float scale)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Vendor + Assets[asset] + ".prefab");
        if (prefab == null) throw new System.InvalidOperationException("Missing scenic asset " + Assets[asset]);
        var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);

        // Identical copies on a grid are what makes a hand-placed map look machine-made: the eye
        // catches the repeat long before it reads the shapes. Nudging rotation, size and tilt
        // per instance breaks that without moving anything, so layout and clearances hold.
        // The jitter is hashed from the position, so a rebuild reproduces the same village.
        if (System.Array.IndexOf(Natural, asset) >= 0)
        {
            float hash = Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f);
            float spin = hash % 1f, size = (hash * 7.13f) % 1f, tilt = (hash * 31.7f) % 1f;
            yaw += (spin - .5f) * 30f;
            scale *= .9f + size * .22f;
            g.transform.localRotation = Quaternion.Euler((tilt - .5f) * 5f, yaw, (spin - .5f) * 4f);
        }
        else g.transform.localRotation = Quaternion.Euler(0, yaw, 0);

        g.transform.localPosition = p;
        g.transform.localScale = Vector3.one * scale;
        // Seat each prop on the real terrain, accounting for vendor pivots.
        Bounds b = g.GetComponentInChildren<Renderer>().bounds;
        foreach (var r in g.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        float y = terrain.terrainData.GetInterpolatedHeight((p.x + 125) / 250f, (p.z + 125) / 250f) + .008f;
        g.transform.position += Vector3.up * (root.TransformPoint(new Vector3(p.x, y, p.z)).y - b.min.y);
        foreach (var f in g.GetComponentsInChildren<MeshFilter>())
            if (f.GetComponent<Collider>() == null && f.sharedMesh != null)
                f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
    }

    public static void ExportUsedAssets()
    {
        var roots = new List<string>();
        foreach (string name in Assets)
        {
            string path = Vendor + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) path = path.Replace("ThirdPartyUsed/", "ThirdParty/");
            roots.Add(path);
        }
        foreach (string dep in AssetDatabase.GetDependencies(roots.ToArray(), true))
        {
            if (!dep.StartsWith("Assets/ThirdParty/Synty/")) continue;
            string destination = dep.Replace("Assets/ThirdParty/", "Assets/ThirdPartyUsed/");
            EnsureFolder(System.IO.Path.GetDirectoryName(destination).Replace('\\', '/'));
            string error = AssetDatabase.MoveAsset(dep, destination);
            if (!string.IsNullOrEmpty(error)) throw new System.InvalidOperationException(error);
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/'); EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
