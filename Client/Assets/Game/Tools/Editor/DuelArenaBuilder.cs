using UnityEditor;
using UnityEngine;

/// <summary>대기방 원본을 보존하고, 장외 결투용 26m 지형을 별도 에셋으로 굽습니다.</summary>
public static class DuelArenaBuilder
{
    private const string Folder = "Assets/Game/Features/DuelArena/Prefabs";
    private const string Source = "Assets/Game/Features/Environment/Prefabs/CreekWaitingRoom/PF_CreekWaitingRoom.prefab";
    private const string Config = "Assets/Game/Features/DuelArena/Config/DuelArenaConfig.asset";
    private const float Scale = 0.65f;

    [MenuItem("Tools/Duel Arena/Build Compact Arena")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var config = AssetDatabase.LoadAssetAtPath<DuelArenaConfig>(Config);
        if (source == null || config == null) throw new System.InvalidOperationException("Arena source/config missing.");
        var root = (GameObject)PrefabUtility.InstantiatePrefab(source);
        try
        {
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "PF_DuelArena";
            var terrain = root.GetComponentInChildren<Terrain>();
            if (terrain == null) throw new System.InvalidOperationException("Source terrain missing.");
            string dataPath = Folder + "/DuelArenaTerrain.asset";
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
            if (data == null)
            {
                data = Object.Instantiate(terrain.terrainData);
                AssetDatabase.CreateAsset(data, dataPath);
            }
            else EditorUtility.CopySerialized(terrain.terrainData, data);
            Vector3 size = data.size;
            data.size = size * Scale;
            terrain.terrainData = data;
            terrain.GetComponent<TerrainCollider>().terrainData = data;
            // Terrain ignores Transform scale: resize its own data and offset explicitly.
            foreach (Transform child in root.transform)
            {
                Vector3 p = child.localPosition;
                child.localPosition = p * Scale;
                if (child != terrain.transform)
                    child.localScale *= Scale;
            }
            foreach (string name in new[] { "Asset_Mountain_Enclosure", "Summit_Invisible_Barrier", "ContinuousFloorSupport" })
            {
                Transform barrier = root.transform.Find(name);
                if (barrier != null) barrier.gameObject.SetActive(false);
            }
            Transform props = root.transform.Find("Authored_Trees_Rocks_and_Riverbanks");
            int removed = 0;
            if (props != null)
            {
                for (int i = props.childCount - 1; i >= 0; i--)
                {
                    Transform prop = props.GetChild(i);
                    bool solid = prop.GetComponentsInChildren<Collider>(true).Length > 0;
                    Bounds bounds = new Bounds(prop.position, Vector3.zero);
                    foreach (Renderer renderer in prop.GetComponentsInChildren<Renderer>(true)) bounds.Encapsulate(renderer.bounds);
                    float nearX = Mathf.Max(0f, Mathf.Abs(bounds.center.x) - bounds.extents.x);
                    float nearZ = Mathf.Max(0f, Mathf.Abs(bounds.center.z) - bounds.extents.z);
                    bool central = new Vector2(nearX, nearZ).magnitude < 5f;
                    bool edge = Mathf.Abs(bounds.center.x) + bounds.extents.x > 9.5f
                        || Mathf.Abs(bounds.center.z) + bounds.extents.z > 9.5f;
                    // Clear the weapon area and the outer 3.5m push-out zone of solid cover.
                    if (solid && (central || edge))
                    {
                        Object.DestroyImmediate(prop.gameObject);
                        removed++;
                    }
                }
            }
            EditorUtility.SetDirty(data);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/PF_DuelArena.prefab");
            if (prefab == null) throw new System.InvalidOperationException("Arena prefab save failed.");
            var settings = new SerializedObject(config);
            settings.FindProperty("_environmentPrefab").objectReferenceValue = prefab;
            settings.FindProperty("_arenaRadius").floatValue = 13f;
            settings.FindProperty("_spawnRingRadius").floatValue = 7.5f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            UpdateTeleportHeights(terrain, config.OriginY);
            AssetDatabase.SaveAssets();
            LogPrinter.Log(LogTag.DuelArena, $"[DuelArena] Built 26x26m arena; removed {removed} solid props. Spawn ring 7.5m; no weapons added.");
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void UpdateTeleportHeights(Terrain terrain, float originY)
    {
        var network = AssetDatabase.LoadAssetAtPath<TeleportNetworkConfig>(
            "Assets/Game/Features/Teleport/Config/TeleportNetworkConfig.asset");
        if (network == null) throw new System.InvalidOperationException("Teleport network missing.");
        var waypoints = network.Waypoints;
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i].Id != "duelarena") continue;
            Vector3 arrival = waypoints[i].ArrivalPosition;
            Vector3 pad = waypoints[i].PadAnchor;
            arrival.y = GroundHeight(terrain, arrival) + originY + 0.2f;
            pad.y = GroundHeight(terrain, pad) + originY;
            waypoints[i].ArrivalPosition = arrival;
            waypoints[i].PadAnchor = pad;
        }
        network.Fill(waypoints, network.Routes);
        EditorUtility.SetDirty(network);
    }

    private static float GroundHeight(Terrain terrain, Vector3 point)
    {
        Vector3 local = point - terrain.transform.position;
        Vector3 size = terrain.terrainData.size;
        return terrain.transform.position.y + terrain.terrainData.GetInterpolatedHeight(local.x / size.x, local.z / size.z);
    }
}
