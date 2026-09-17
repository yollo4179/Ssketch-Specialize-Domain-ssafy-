using UnityEditor;
using UnityEngine;

/// <summary>Bakes the main map's shared expanded cabin; the reference cabin stays intact.</summary>
public static class MainHouseBuilder
{
    private const string Source = "Assets/Game/Features/Drawing/Prefabs/PF_CottageCabin_Big.prefab";
    private const string Folder = "Assets/Game/Features/Drawing/Prefabs/MainHouse";
    public const string Destination = Folder + "/PF_MainHouse.prefab";
    private static readonly Vector3 Expansion = new Vector3(1.35f, 1f, 1.25f);

    [MenuItem("Tools/Main Map/Build Expanded House")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
            throw new System.InvalidOperationException("Stop Play Mode before rebuilding the house.");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Game/Features/Drawing/Prefabs", "MainHouse");
        GameObject root = PrefabUtility.LoadPrefabContents(Source);
        try
        {
            root.name = "PF_MainHouse";
            Transform shell = root.transform.Find("HouseMesh");
            shell.localPosition = Vector3.Scale(shell.localPosition, Expansion);
            foreach (Transform child in shell.GetComponentsInChildren<Transform>())
            {
                if (child != shell) child.localPosition = Vector3.Scale(child.localPosition, Expansion);
                MeshFilter filter = child.GetComponent<MeshFilter>();
                if (filter == null) continue;
                Mesh original = filter.sharedMesh;
                if (child.name == "Body")
                    original = AssetDatabase.LoadAssetAtPath<Mesh>(
                        "Assets/Game/Features/Environment/Prefabs/WillowVillage/Cabin_Body_WideEntrance.asset");
                string meshPath = Folder + "/" + (child.name == "Body" ? "Body" : child.parent.name) + ".asset";
                Mesh baked = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (baked == null)
                {
                    baked = new Mesh();
                    AssetDatabase.CreateAsset(baked, meshPath);
                }
                baked.Clear();
                baked.name = "MainHouse_" + child.name;
                Vector3[] vertices = original.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    // Original double doors stop 0.1m short of the centre post on each side.
                    // The post was removed for access: extend the leaves to meet instead.
                    if (child.name == "DoorLeaf")
                        vertices[i].x = Mathf.Sign(vertices[i].x) * (Mathf.Abs(vertices[i].x) - .1f) / .9f;
                    vertices[i] = Vector3.Scale(vertices[i], Expansion);
                }
                baked.vertices = vertices;
                baked.uv = original.uv;
                baked.subMeshCount = original.subMeshCount;
                for (int i = 0; i < original.subMeshCount; i++)
                {
                    int[] triangles = original.GetTriangles(i);
                    if (child.name != "Body") { baked.SetTriangles(triangles, i); continue; }
                    var kept = new System.Collections.Generic.List<int>();
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                        float top = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                        Vector3 center = (a + b + c) / 3f;
                        // Remove the raised deck, its supports, stairs and perimeter railing.
                        // The house walls start at y=1.2; a new ground slab replaces the old floor.
                        // Expanded front/rear wall faces are at z=+/-5m. The old 4.85/-4.95
                        // cutoff also deleted their lower triangles, leaving diagonal holes
                        // below windows. Keep both wall faces inside the shell envelope.
                        if (top <= 1.3f || (top < 3f &&
                            (Mathf.Abs(center.x) > 5.65f || Mathf.Abs(center.z) > 5.08f))) continue;
                        kept.Add(triangles[t]); kept.Add(triangles[t + 1]); kept.Add(triangles[t + 2]);
                    }
                    baked.SetTriangles(kept, i);
                }
                // The source has paired interior/exterior faces. Recalculating averages
                // opposite normals to zero, so retain the authored normals after stretching.
                Vector3[] normals = original.normals;
                for (int i = 0; i < normals.Length; i++)
                    normals[i] = new Vector3(normals[i].x / Expansion.x, normals[i].y,
                        normals[i].z / Expansion.z).normalized;
                baked.normals = normals;
                baked.tangents = original.tangents;
                baked.RecalculateBounds();
                // Split leaf assets retain unused building vertices. Their bounds must
                // use referenced vertices, otherwise a door collider encloses the house.
                if (child.name == "DoorLeaf")
                {
                    int[] indices = baked.triangles;
                    Bounds leafBounds = new Bounds(vertices[indices[0]], Vector3.zero);
                    foreach (int index in indices) leafBounds.Encapsulate(vertices[index]);
                    baked.bounds = leafBounds;
                }
                EditorUtility.SetDirty(baked);
                filter.sharedMesh = baked;
                MeshCollider collision = child.GetComponent<MeshCollider>();
                if (collision != null) collision.sharedMesh = baked;
                if (child.name == "DoorLeaf")
                {
                    BoxCollider panel = child.gameObject.AddComponent<BoxCollider>();
                    panel.center = baked.bounds.center;
                    panel.size = baked.bounds.size;
                    var hinge = new SerializedObject(child.parent.GetComponent<HouseDoor>());
                    hinge.FindProperty("_manualInteraction").boolValue = true;
                    hinge.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            Transform furniture = root.transform.Find("Interior/Furniture");
            foreach (Transform item in furniture)
                item.localPosition = Vector3.Scale(item.localPosition, Expansion);
            Transform lamp = root.transform.Find("Interior/InteriorLight");
            lamp.GetComponent<Light>().range *= 1.25f;

            Material wood = shell.Find("Body").GetComponent<Renderer>().sharedMaterials[1];
            Material trim = shell.Find("Body").GetComponent<Renderer>().sharedMaterials[0];
            Material roof = MakeMaterial("SageRoof", trim, new Color(.24f, .34f, .31f));
            Material plaster = MakeMaterial("WarmTimber", wood, new Color(.89f, .84f, .72f));
            Material stone = MakeMaterial("Limestone", wood, new Color(.64f, .65f, .61f));
            // Keep dark structural timber. Only upward roof triangles get the sage finish.
            Mesh body = shell.Find("Body").GetComponent<MeshFilter>().sharedMesh;
            int originalSubmeshes = body.subMeshCount;
            var roofTriangles = new System.Collections.Generic.List<int>();
            for (int sub = 0; sub < originalSubmeshes; sub++)
            {
                var kept = new System.Collections.Generic.List<int>();
                int[] triangles = body.GetTriangles(sub);
                Vector3[] v = body.vertices;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = v[triangles[i]], b = v[triangles[i + 1]], c = v[triangles[i + 2]];
                    Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                    var target = Mathf.Min(a.y, Mathf.Min(b.y, c.y)) >= 4.4f && n.y > .2f ? roofTriangles : kept;
                    target.Add(triangles[i]); target.Add(triangles[i + 1]); target.Add(triangles[i + 2]);
                }
                body.SetTriangles(kept, sub);
            }
            body.subMeshCount++;
            body.SetTriangles(roofTriangles, originalSubmeshes);
            body.RecalculateBounds();
            Renderer renderer = shell.Find("Body").GetComponent<Renderer>();
            var materials = new System.Collections.Generic.List<Material>(renderer.sharedMaterials);
            materials[1] = plaster;
            materials[2] = plaster;
            materials.Add(roof);
            renderer.sharedMaterials = materials.ToArray();
            EditorUtility.SetDirty(body);

            Transform porch = new GameObject("PorchDetails").transform;
            porch.SetParent(root.transform, false);
            // Ground-level covered entrance with an unobstructed double-door approach.
            Box(porch, "Canopy", new Vector3(0, 3.9f, -4.8f), new Vector3(5.2f, .18f, 2.7f), roof);
            Box(porch, "FrontBeam", new Vector3(0, 3.72f, -6.05f), new Vector3(5.3f, .22f, .22f), trim);
            foreach (float x in new[] { -2.35f, 2.35f })
            {
                Box(porch, "PorchPost", new Vector3(x, 2.45f, -5.95f), new Vector3(.18f, 2.5f, .18f), wood);
                Box(porch, "PostFoot", new Vector3(x, 1.35f, -5.95f), new Vector3(.28f, .3f, .28f), trim);
                Transform brace = Box(porch, "DiagonalBrace", new Vector3(x - Mathf.Sign(x) * .26f, 3.43f, -5.95f), new Vector3(.14f, .8f, .14f), wood);
                brace.localRotation = Quaternion.Euler(0, 0, -Mathf.Sign(x) * 42);
            }
            foreach (float x in new[] { -3.55f, 3.55f })
            {
                Box(porch, "WindowFlowerBox", new Vector3(x, 2.08f, -3.7f), new Vector3(1.9f, .28f, .43f), wood);
                Box(porch, "FlowerBoxRim", new Vector3(x, 2.23f, -3.75f), new Vector3(2f, .1f, .48f), trim);
                for (int i = 0; i < 3; i++)
                    Plant(porch, new Vector3(x + (i - 1) * .55f, 2.26f, -3.75f), .42f);
            }
            // Reuse the provided furniture for the covered terrace seating corner.
            Transform chair = furniture.Find("Chair_Wood");
            foreach (float x in new[] { -4.7f, -3.5f })
            {
                GameObject seat = Object.Instantiate(chair.gameObject, porch);
                seat.name = "TerraceChair";
                seat.transform.localPosition = new Vector3(x, 1.2f, -4.85f);
                seat.transform.localRotation = Quaternion.identity;
            }
            shell.localPosition += Vector3.down * 1.2f;
            root.transform.Find("Interior").localPosition += Vector3.down * 1.2f;
            porch.localPosition += Vector3.down * 1.2f;
            Transform masonry = new GameObject("GroundLevelMasonry").transform;
            masonry.SetParent(root.transform, false);
            Box(masonry, "FoundationFloor", new Vector3(0, -.06f, 1.1f), new Vector3(10.8f, .2f, 9.5f), stone);
            Box(masonry, "EntrancePatio", new Vector3(0, -.045f, -5.3f), new Vector3(11.5f, .1f, 3.5f), stone);
            // Pale corner stones and a continuous plinth make the facade read as a home.
            foreach (float x in new[] { -5.18f, 5.18f })
                Box(masonry, "FacadeCorner", new Vector3(x, 1.5f, -3.57f), new Vector3(.26f, 3f, .16f), plaster);
            foreach (float x in new[] { -3.35f, 3.35f })
                Box(masonry, "FacadePlinth", new Vector3(x, .18f, -3.57f), new Vector3(3.7f, .32f, .18f), stone);
            RepairFoundation(root);
            ConfigurePaintingDisplay(root);
            var house = new SerializedObject(root.GetComponent<House>());
            house.FindProperty("_flagPoleLocal").vector3Value = new Vector3(0, 6.7f, 4.3f);
            house.FindProperty("_deliveryZoneCenter").vector3Value = new Vector3(0, 1.4f, -5.8f);
            house.ApplyModifiedPropertiesWithoutUndo();
            GameObject doorControl = new GameObject("DoorLockAnchor");
            doorControl.transform.SetParent(root.transform, false);
            doorControl.transform.localPosition = new Vector3(0, 0, -3.52f);
            SphereCollider interaction = doorControl.AddComponent<SphereCollider>();
            interaction.isTrigger = true;
            interaction.center = Vector3.up;
            interaction.radius = 1.2f;
            doorControl.AddComponent<DoorLock>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Destination);
            var catalog = new SerializedObject(AssetDatabase.LoadAssetAtPath<PrefabCatalog>(
                "Assets/Game/Infrastructure/AssetManagement/Catalogs/PrefabCatalog.asset"));
            SerializedProperty entries = catalog.FindProperty("_entries");
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("_id").intValue == (int)ePrefabId.COTTAGE_CABIN_BIG)
                    entry.FindPropertyRelative("_prefab").objectReferenceValue = prefab;
            }
            catalog.ApplyModifiedPropertiesWithoutUndo();
            var layout = new SerializedObject(AssetDatabase.LoadAssetAtPath<MapLayoutConfig>(
                "Assets/Game/Features/Map/Config/MapLayoutConfig.asset"));
            layout.FindProperty("_grassField").FindPropertyRelative("HouseClearance").floatValue = 12f;
            layout.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            LogPrinter.Log(LogTag.MainHouse, "[MainHouse] Expanded shared cabin baked and assigned to main-map house catalog (641).");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    /// <summary>Six inward-facing wall anchors, clear of furniture and decorative art.</summary>
    public static void ConfigurePaintingDisplay(GameObject root)
    {
        Transform group = root.transform.Find("PaintingWallSlots");
        if (group == null)
        {
            group = new GameObject("PaintingWallSlots").transform;
            group.SetParent(root.transform, false);
        }
        // Keep centers reachable at 1.9m. These strips sit BETWEEN windows, not
        // above them (high mounts exceed the existing 2.5m touch-up range).
        string[] names = { "EntryLeft", "BedSide", "EntryRight", "SofaSide", "AboveBooks", "DiningWall" };
        for (int i = group.childCount - 1; i >= 0; i--)
            if (System.Array.IndexOf(names, group.GetChild(i).name) < 0)
                Object.DestroyImmediate(group.GetChild(i).gameObject);
        Vector3[] positions = {
            new Vector3(-2.1f, 1.9f, -3.48f), new Vector3(5f, 1.9f, 3f),
            new Vector3(2.1f, 1.9f, -3.48f), new Vector3(-5f, 1.9f, 3.3f),
            new Vector3(2.15f, 1.9f, 5.65f), new Vector3(5f, 1.9f, -1.05f)
        };
        float[] yaw = { 0f, 270f, 0f, 90f, 180f, 270f };
        HousePaintingDisplay display = root.GetComponent<HousePaintingDisplay>();
        if (display == null) display = root.AddComponent<HousePaintingDisplay>();
        var serialized = new SerializedObject(display);
        SerializedProperty slots = serialized.FindProperty("_slots");
        slots.arraySize = names.Length;
        for (int i = 0; i < names.Length; i++)
        {
            Transform slot = group.Find(names[i]);
            if (slot == null) { slot = new GameObject(names[i]).transform; slot.SetParent(group, false); }
            slot.localPosition = positions[i];
            slot.localRotation = Quaternion.Euler(0f, yaw[i], 0f);
            slots.GetArrayElementAtIndex(i).objectReferenceValue = slot;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Closes wall/floor seams without changing doors or the occupied interior.</summary>
    public static void RepairFoundation(GameObject root)
    {
        Transform masonry = root.transform.Find("GroundLevelMasonry");
        if (masonry == null) throw new System.InvalidOperationException("House foundation missing.");
        Transform floor = masonry.Find("FoundationFloor");
        // Wall planes are x=+/-5.4, z=-3.8875/6.1125 in house space.
        // Overlap beneath all four walls; the old rear floor ended at z=5.85.
        floor.localPosition = new Vector3(0f, -.07f, 1.1125f);
        floor.localScale = new Vector3(11.05f, .26f, 10.3f);
        Transform patio = masonry.Find("EntrancePatio");
        // Terrain starts at y=.008: the previous patio top (.005) was buried in grass.
        patio.localPosition = new Vector3(0f, -.07f, -5.3f);
        patio.localScale = new Vector3(11.5f, .26f, 3.5f);
        // Raising the slab also requires seating the rug on top. Its original upper
        // surface is y=.06, exactly coplanar with this floor (camera-dependent flicker).
        Transform carpet = root.transform.Find("Interior/Furniture/Carpet");
        if (carpet != null)
        {
            float bottom = float.PositiveInfinity;
            foreach (Renderer renderer in carpet.GetComponentsInChildren<Renderer>())
                bottom = Mathf.Min(bottom, renderer.bounds.min.y);
            if (!float.IsPositiveInfinity(bottom))
                carpet.position += Vector3.up * (floor.GetComponent<Renderer>().bounds.max.y + .005f - bottom);
        }
        Transform old = masonry.Find("FoundationSkirt");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Transform skirt = new GameObject("FoundationSkirt").transform;
        skirt.SetParent(masonry, false);
        Material stone = floor.GetComponent<Renderer>().sharedMaterial;
        Box(skirt, "RearFooting", new Vector3(0f, -.14f, 6.08f), new Vector3(11.05f, .56f, .32f), stone);
        foreach (float side in new[] { -1f, 1f })
        {
            Box(skirt, "SideFooting", new Vector3(side * 5.36f, -.14f, 1.1125f), new Vector3(.32f, .56f, 10.3f), stone);
            // Split the front skirt at the double doorway, preserving the level threshold.
            Box(skirt, "FrontFooting", new Vector3(side * 3.5f, -.14f, -3.86f), new Vector3(4.05f, .56f, .32f), stone);
        }
    }

    private static Material MakeMaterial(string name, Material source, Color color)
    {
        string path = Folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(source); AssetDatabase.CreateAsset(material, path); }
        material.color = color;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Transform Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = size;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        return obj.transform;
    }

    private static void Plant(Transform parent, Vector3 position, float scale)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/ThirdPartyUsed/Synty/PolygonNature/Prefabs/Plants/SM_Plant_PurpleFlower_01.prefab");
        GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
        obj.transform.localPosition = position;
        obj.transform.localScale = Vector3.one * scale;
    }
}
