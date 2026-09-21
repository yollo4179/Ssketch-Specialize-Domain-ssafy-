using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Adds flowing woodland creeks and distributed solid cover to a copy of the authored village.</summary>
public static class MainMapWetlandsBuilder
{
    private const string BaseFolder = "Assets/Game/Features/Environment/Prefabs/MainVillageNature";
    private const string Folder = BaseFolder + "/Wetlands";
    private const string Vendor = "Assets/ThirdPartyUsed/Synty/PolygonNature/Prefabs/";
    private const float WaterY = 0.52f;
    private static Terrain terrain;
    private static MapLayoutConfig layout;
    private static List<Vector3[]> paths;
    private static readonly List<Vector3> destinations = new List<Vector3>();
    private static readonly List<Vector3> streamPoints = new List<Vector3>();
    private static readonly List<float> streamWidths = new List<float>();
    private static readonly List<Bounds> occupied = new List<Bounds>();
    private static readonly List<Vector3[]> crossings = new List<Vector3[]>();
    private static System.Random random;
    private static float Next(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    [MenuItem("Tools/Main Map/Build Waterways and Dense Cover")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(BaseFolder, "Wetlands");
        layout = AssetDatabase.LoadAssetAtPath<MapLayoutConfig>("Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        paths = VillagePaths.Build(layout);
        random = new System.Random(916204);
        destinations.Clear(); streamPoints.Clear(); streamWidths.Clear(); occupied.Clear(); crossings.Clear();
        var map = PrefabUtility.LoadPrefabContents(BaseFolder + "/PF_MainVillageNature.prefab");
        try
        {
            map.name = "PF_MainVillageWetlands";
            terrain = map.GetComponentInChildren<Terrain>();
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(Folder + "/WetlandTerrain.asset");
            if (data == null)
            {
                data = Object.Instantiate(terrain.terrainData);
                AssetDatabase.CreateAsset(data, Folder + "/WetlandTerrain.asset");
            }
            else EditorUtility.CopySerialized(terrain.terrainData, data);
            terrain.terrainData = data;
            terrain.GetComponent<TerrainCollider>().terrainData = data;
            Transform details = map.transform.Find("Synty_Village_Details");
            foreach (Transform child in details)
                if (child.name.StartsWith("WoodlandRest") || child.name.StartsWith("MossyRuins"))
                {
                    Vector3 p = child.GetChild(0).localPosition; p.y = 0;
                    destinations.Add(p);
                }
            Transform waterways = Group(map.transform, "Flowing_Woodland_Creeks");
            BuildStreams(waterways);
            CarveAndPaint();
            // Only remove generated scatter that the new water would submerge.
            int cleared = 0;
            foreach (string name in new[] { "Birch_Willow_and_Pine_Groves", "Natural_Rock_Groups", "Flower_and_Fern_Patches" })
            {
                Transform group = map.transform.Find(name);
                for (int i = group.childCount - 1; i >= 0; i--)
                {
                    Transform child = group.GetChild(i);
                    Bounds b = BoundsOf(child.gameObject);
                    if (RiverDistance(child.localPosition) < Mathf.Min(4f, Mathf.Max(b.extents.x, b.extents.z)) + 1.3f
                        || (child.GetComponentsInChildren<Collider>().Length > 0 && NearCrossing(child.localPosition,
                            Mathf.Min(3f, Mathf.Max(b.extents.x, b.extents.z)) + .8f)))
                    { Object.DestroyImmediate(child.gameObject); cleared++; }
                }
            }
            foreach (Collider collider in map.GetComponentsInChildren<Collider>())
                if (!(collider is TerrainCollider) && !collider.isTrigger) occupied.Add(collider.bounds);
            Transform covers = Group(map.transform, "Distributed_Solid_Cover");
            int coverCount = BuildCover(covers);
            Transform banks = Group(map.transform, "Reeds_Ferns_and_River_Stones");
            int bankCount = BuildBanks(banks);
            // 관목·고사리도 사람이 지나가면 흔들려야 합니다. 풀보다 얕게, 더 느리게
            // 돌아옵니다 — 덤불이 풀처럼 넘어가면 부러진 것처럼 보입니다.
            (banks.GetComponent<GrassSway>() ?? banks.gameObject.AddComponent<GrassSway>())
                .Configure(1.7f, 24f, 1.8f);
            MainMapVillageDressingBuilder.BuildDetails(map);
            MainMapShorelineRepair.Repair(map);
            MainMapGroundPaletteBuilder.Paint(map);
            EditorUtility.SetDirty(data);
            var saved = PrefabUtility.SaveAsPrefabAsset(map, Folder + "/PF_MainVillageWetlands.prefab");
            if (saved == null) throw new System.InvalidOperationException("Wetland prefab save failed.");
            var settings = new SerializedObject(layout);
            settings.FindProperty("_environmentPrefab").objectReferenceValue = saved;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            LogPrinter.Log(LogTag.MainMapWetlands, $"[MainMapWetlands] Creeks={waterways.childCount}, solid cover={coverCount}, bank props={bankCount}, submerged scatter removed={cleared}.");
        }
        finally { PrefabUtility.UnloadPrefabContents(map); }
    }

    private static bool Protected(Vector3 p, float margin)
    {
        p.y = 0;
        if (p.magnitude < 12f + margin || VillagePaths.IsNearPath(paths, p, margin + 1f)) return true;
        foreach (float a in layout.HouseAnglesDeg)
            if (Vector3.Distance(p, MapLayoutConfig.PositionOnRing(layout.HouseRingRadius, a)) < 12.5f + margin) return true;
        foreach (var prop in layout.PlacedProps)
            if (Vector3.Distance(p, MapLayoutConfig.PositionOnRing(prop.Radius, prop.AngleDeg)) < prop.Clearance + margin + 2f) return true;
        foreach (Vector3 center in destinations)
            if (Vector3.Distance(p, center) < 8f + margin) return true;
        return false;
    }

    private static void BuildStreams(Transform parent)
    {
        Material source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Features/Environment/Prefabs/WillowCreek/Reference_PaleWater.mat");
        Material water = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/FlowingJadeWater.mat");
        if (water == null) { water = new Material(source); AssetDatabase.CreateAsset(water, Folder + "/FlowingJadeWater.mat"); }
        else EditorUtility.CopySerialized(source, water);
        // Reuse the installed animated Synty water shader and the existing creek palette.
        if (water.HasProperty("_Water_Speed")) water.SetFloat("_Water_Speed", 0.12f);
        if (water.HasProperty("_WaterSpeed")) water.SetFloat("_WaterSpeed", 0.12f);
        EditorUtility.SetDirty(water);
        for (int q = 0; q < 4; q++)
        {
            var points = RouteCreek(q); var widths = new List<float>();
            for (int i = 0; i < points.Count; i++) widths.Add(2.2f + Mathf.Sin(points[i].magnitude * .2f + q) * .55f);
            if (points.Count < 7) throw new System.InvalidOperationException("No usable creek route in quadrant " + q);
            foreach (int index in new[] { points.Count / 4, points.Count / 2, points.Count * 3 / 4 })
            {
                Vector3 tangent = (points[index + 1] - points[index - 1]).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, tangent);
                crossings.Add(new[] { points[index] - side * 7f, points[index] + side * 7f });
            }
            // Rounded ends read as spring pools; shallow beds remain freely traversable.
            for (int i = 0; i < points.Count; i++)
            { streamPoints.Add(points[i]); streamWidths.Add(widths[i]); }
            Mesh mesh = Ribbon(points, widths);
            string meshPath = Folder + "/Creek_" + q + ".asset";
            Mesh target = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (target == null) { target = new Mesh(); AssetDatabase.CreateAsset(target, meshPath); }
            target.Clear(); target.vertices = mesh.vertices; target.uv = mesh.uv; target.triangles = mesh.triangles;
            target.RecalculateNormals(); target.RecalculateBounds(); EditorUtility.SetDirty(target); Object.DestroyImmediate(mesh);
            var go = new GameObject("Creek_" + q); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = target;
            go.AddComponent<MeshRenderer>().sharedMaterial = water;
        }
    }

    // Search complete routes, not just the next bend: a landmark can require an earlier turn.
    private static List<Vector3> RouteCreek(int quadrant)
    {
        const int steps = 37, angles = 73;
        var costs = new float[steps, angles]; var previous = new int[steps, angles];
        int last = -1;
        for (int step = 0; step < steps; step++)
        {
            bool any = false; float radius = 63f - step * 1.2f;
            float wanted = 45f + Mathf.Sin(radius * .15f + quadrant * 1.7f) * 17f;
            for (int a = 0; a < angles; a++)
            {
                costs[step, a] = float.PositiveInfinity;
                Vector3 p = MapLayoutConfig.PositionOnRing(radius, quadrant * 90f + a + 9f);
                if (Protected(p, 3.3f)) continue;
                float local = Mathf.Pow(a + 9f - wanted, 2) * .01f;
                if (step == 0) { costs[step, a] = local; any = true; continue; }
                for (int b = Mathf.Max(0, a - 6); b <= Mathf.Min(angles - 1, a + 6); b++)
                {
                    Vector3 before = MapLayoutConfig.PositionOnRing(radius + 1.2f, quadrant * 90f + b + 9f);
                    if (Vector3.Distance(before, p) > 2.4f) continue;
                    float cost = costs[step - 1, b] + local + (a - b) * (a - b) * .25f;
                    if (cost < costs[step, a]) { costs[step, a] = cost; previous[step, a] = b; any = true; }
                }
            }
            if (!any) break;
            last = step;
        }
        var result = new List<Vector3>(); if (last < 0) return result;
        int chosen = 0;
        for (int a = 1; a < angles; a++) if (costs[last, a] < costs[last, chosen]) chosen = a;
        for (int step = last; step >= 0; step--)
        {
            result.Add(MapLayoutConfig.PositionOnRing(63f - step * 1.2f, quadrant * 90f + chosen + 9f));
            chosen = previous[step, chosen];
        }
        result.Reverse(); return result;
    }

    private static Mesh Ribbon(List<Vector3> points, List<float> widths)
    {
        var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 direction = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(0, i - 1)]).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            Vector3 a = points[i] - side * widths[i], b = points[i] + side * widths[i];
            a.y = b.y = WaterY;
            vertices.Add(a); vertices.Add(b); uv.Add(new Vector2(0, i * .3f)); uv.Add(new Vector2(1, i * .3f));
            if (i == 0) continue;
            int n = i * 2; triangles.Add(n - 2); triangles.Add(n); triangles.Add(n - 1);
            triangles.Add(n - 1); triangles.Add(n); triangles.Add(n + 1);
        }
        foreach (int end in new[] { 0, points.Count - 1 })
        {
            int start = vertices.Count; Vector3 center = points[end]; center.y = WaterY;
            vertices.Add(center); uv.Add(Vector2.one * .5f);
            for (int i = 0; i <= 24; i++)
            {
                float angle = -i * Mathf.PI * 2 / 24;
                vertices.Add(center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * widths[end]);
                uv.Add(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * .5f + Vector2.one * .5f);
                if (i > 0) { triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1); }
            }
        }
        var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }

    private static float RiverDistance(Vector3 p)
    {
        p.y = 0; float result = float.MaxValue;
        for (int i = 0; i < streamPoints.Count; i++) result = Mathf.Min(result, Vector3.Distance(p, streamPoints[i]) - streamWidths[i]);
        return result;
    }

    private static void CarveAndPaint()
    {
        TerrainData data = terrain.terrainData; int n = data.heightmapResolution;
        float[,] heights = data.GetHeights(0, 0, n, n);
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
        {
            Vector3 p = terrain.transform.localPosition + new Vector3(x * data.size.x / (n - 1), 0, z * data.size.z / (n - 1));
            float distance = RiverDistance(p);
            if (distance > 3f || Protected(p, .4f)) continue;
            float bed = .045f;
            float bank = Mathf.Max(.72f, heights[z, x] * data.size.y);
            float edge = Mathf.SmoothStep(0, 1, Mathf.Clamp01((distance + .25f) / 2f));
            float target = Mathf.Lerp(bed, bank, edge);
            float blend = Mathf.SmoothStep(0, 1, Mathf.Clamp01((3f - distance) / 1.2f));
            heights[z, x] = Mathf.Lerp(heights[z, x], target / data.size.y, blend);
        }
        data.SetHeights(0, 0, heights);
        int resolution = data.alphamapResolution; float[,,] paint = data.GetAlphamaps(0, 0, resolution, resolution);
        for (int z = 0; z < resolution; z++) for (int x = 0; x < resolution; x++)
        {
            Vector3 p = terrain.transform.localPosition + new Vector3(x * data.size.x / (resolution - 1), 0, z * data.size.z / (resolution - 1));
            float d = RiverDistance(p); if (d > 2f || Protected(p, .4f)) continue;
            float amount = Mathf.Clamp01((2f - d) / 2f) * .82f;
            for (int layer = 0; layer < data.alphamapLayers; layer++) paint[z, x, layer] *= 1f - amount;
            paint[z, x, Mathf.Min(2, data.alphamapLayers - 1)] += amount;
        }
        data.SetAlphamaps(0, 0, paint);
    }

    private static int BuildCover(Transform parent)
    {
        // Nine shapes instead of three. The previous list cycled four models with count % 4, so
        // every fourth cover was the same silhouette at the same interval — rotation and scale
        // jitter cannot hide that, because the eye reads the repeated outline, not the angle.
        // All of these are already exported to ThirdPartyUsed, so no new pack import is needed.
        string[] models = {
            "Rocks/SM_Rock_Boulder_01", "Rocks/SM_Rock_Rounded_01", "Rocks/SM_Rock_Cluster_Large_01",
            "Rocks/SM_Rock_Pile_02", "Rocks/SM_Rock_Pile_03", "Rocks/SM_Rock_Pile_04",
            "Rocks/SM_Rock_Pile_05", "Rocks/SM_Rock_Pile_Curved_02",
            "Props/SM_Prop_StoneWall_03", "Trees/SM_Tree_Log_01" };
        int count = 0;
        for (int attempt = 0; count < 84 && attempt < 12000; attempt++)
        {
            Vector3 p = MapLayoutConfig.PositionOnRing(Mathf.Sqrt(Next(16f * 16f, 59f * 59f)), Next(0, 360));
            if (Protected(p, 1.8f) || RiverDistance(p) < 3f || NearCrossing(p, 2.8f) || !Clear(p, 3f)) continue;
            // Random rather than round robin: an even spread of kinds is its own regularity.
            int kind = random.Next(models.Length);
            var go = Place(models[kind], parent, p, Next(0, 360), 1f);
            go.name = "Cover_" + count.ToString("00") + "_" + go.name;
            Bounds b = BoundsOf(go);
            float height = models[kind].Contains("Tree_Log") ? 1.35f : Next(1.9f, 2.6f);
            go.transform.localScale *= height / Mathf.Max(.1f, b.size.y);
            b = BoundsOf(go);
            // Avoid enormous horizontal logs: compact dimensions retain flanking routes.
            if (Mathf.Max(b.size.x, b.size.z) > 4.2f)
            {
                Vector3 s = go.transform.localScale; float shrink = 4.2f / Mathf.Max(b.size.x, b.size.z);
                s.x *= shrink; s.z *= shrink; go.transform.localScale = s;
            }
            Ground(go, p);
            b = BoundsOf(go);
            if (VillagePaths.IsNearPath(paths, b.center, Mathf.Max(b.extents.x, b.extents.z) + .5f))
            { Object.DestroyImmediate(go); continue; }
            foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                if (f.GetComponent<Collider>() == null) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            }
            b = BoundsOf(go); occupied.Add(b); count++;
        }
        return count;
    }

    private static int BuildBanks(Transform parent)
    {
        // Same reasoning as the cover list: more shapes, picked at random. SM_Rock_Small_01 alone
        // accounted for 105 of the 164 rocks on the map.
        // SM_Plant_Bush_01 and _02 are out: they are faceted lumps with no foliage — on screen
        // they read as blobs of clay rather than plants, and _02 sits on thin sticks so it looks
        // broken. The Bush_Leaves_* meshes are the leafy ones and carry the same silhouette the
        // rest of the village uses.
        string[] plants = {
            "Plants/SM_Plant_Reeds_01", "Plants/SM_Plant_Fern_Leaves_01", "Plants/SM_Plant_Fern_Leaves_02",
            "Plants/SM_Plant_Bush_Leaves_01", "Plants/SM_Plant_Bush_Leaves_02", "Plants/SM_Plant_Bush_Leaves_03",
            "Rocks/SM_Rock_Small_01", "Rocks/SM_Rock_Small_02" };
        int count = 0;
        for (int attempt = 0; count < 420 && attempt < 10000; attempt++)
        {
            Vector3 p;
            if (count < 260)
            {
                int index = random.Next(streamPoints.Count);
                p = streamPoints[index] + MapLayoutConfig.PositionOnRing(streamWidths[index] + Next(.7f, 3.2f), Next(0, 360));
            }
            else p = MapLayoutConfig.PositionOnRing(Next(17, 59), Next(0, 360));
            if (Protected(p, .6f) || RiverDistance(p) < .4f || !Clear(p, .45f)) continue;
            GameObject go = Place(plants[random.Next(plants.Length)], parent, p, Next(0, 360), Next(.7f, 1.25f));
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            count++;
        }
        return count;
    }

    private static bool Clear(Vector3 p, float radius)
    {
        foreach (Bounds bounds in occupied)
        {
            Vector3 test = p; test.y = bounds.center.y;
            if (bounds.SqrDistance(test) < radius * radius) return false;
        }
        return true;
    }

    private static bool NearCrossing(Vector3 p, float margin)
    {
        p.y = 0;
        foreach (Vector3[] crossing in crossings)
        {
            Vector3 line = crossing[1] - crossing[0];
            float t = Mathf.Clamp01(Vector3.Dot(p - crossing[0], line) / line.sqrMagnitude);
            if (Vector3.Distance(p, crossing[0] + line * t) < margin) return true;
        }
        return false;
    }

    private static GameObject Place(string path, Transform parent, Vector3 p, float yaw, float scale)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Vendor + path + ".prefab");
        if (source == null) throw new System.InvalidOperationException("Missing used asset " + path);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
        go.transform.localPosition = p; go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        go.transform.localScale = Vector3.one * scale;
        Ground(go, p); return go;
    }

    private static void Ground(GameObject go, Vector3 p)
    {
        Vector3 local = p - terrain.transform.localPosition; Vector3 size = terrain.terrainData.size;
        float y = terrain.transform.position.y + terrain.terrainData.GetInterpolatedHeight(local.x / size.x, local.z / size.z);
        go.transform.position += Vector3.up * (y - BoundsOf(go).min.y - .035f);
    }

    private static Bounds BoundsOf(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    private static Transform Group(Transform parent, string name)
    { var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform; }
}
