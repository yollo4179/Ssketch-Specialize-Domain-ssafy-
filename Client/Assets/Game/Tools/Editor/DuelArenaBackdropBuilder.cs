using UnityEditor;
using UnityEngine;

/// <summary>Bakes the duel-only sky and non-colliding distant silhouettes.</summary>
public static class DuelArenaBackdropBuilder
{
    private const string Folder = "Assets/Game/Features/DuelArena/Prefabs";
    [MenuItem("Tools/Duel Arena/Build Ominous Backdrop")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");
        string path = Folder + "/PF_DuelArena.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Configure(root, AssetDatabase.LoadAssetAtPath<DuelArenaConfig>(
                "Assets/Game/Features/DuelArena/Config/DuelArenaConfig.asset"));
            PrefabUtility.SaveAsPrefabAsset(root, path);
            AssetDatabase.SaveAssets();
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    public static void Configure(GameObject root, DuelArenaConfig config)
    {
        Material sky = Material("OminousSky", "Game/DuelArena/OminousSky", Color.white);
        Material stone = Material("ObsidianSilhouette", "Universal Render Pipeline/Lit", new Color(.055f,.045f,.065f));
        Material ember = Material("EmberSeams", "Universal Render Pipeline/Lit", new Color(.5f,.035f,.012f));
        ember.EnableKeyword("_EMISSION");
        ember.SetColor("_EmissionColor", new Color(1.8f,.055f,.008f));
        EditorUtility.SetDirty(ember);
        var zone = root.GetComponent<LocalDaylightZone>();
        if (zone == null) zone = root.AddComponent<LocalDaylightZone>();
        var local = new SerializedObject(zone);
        local.FindProperty("_skybox").objectReferenceValue = sky;
        local.FindProperty("_sunColor").colorValue = new Color(.88f,.43f,.36f);
        local.FindProperty("_sunIntensity").floatValue = .8f;
        local.FindProperty("_ambientColor").colorValue = new Color(.30f,.29f,.37f);
        local.FindProperty("_hourOfDay").floatValue = 15f;
        local.FindProperty("_fogEnabled").boolValue = true;
        local.FindProperty("_fogColor").colorValue = new Color(.13f,.065f,.095f);
        local.FindProperty("_fogDensity").floatValue = .011f;
        local.ApplyModifiedPropertiesWithoutUndo();
        var settings = new SerializedObject(config);
        settings.FindProperty("_moodSkybox").objectReferenceValue = sky;
        settings.FindProperty("_moodAmbient").colorValue = new Color(.30f,.29f,.37f);
        settings.FindProperty("_moodFogColor").colorValue = new Color(.13f,.065f,.095f);
        settings.FindProperty("_moodFogDensity").floatValue = .011f;
        settings.FindProperty("_moodSunColor").colorValue = new Color(.88f,.43f,.36f);
        settings.FindProperty("_moodSunIntensity").floatValue = .8f;
        settings.ApplyModifiedPropertiesWithoutUndo();

        Mesh mesh = SpireMesh();
        Transform old = root.transform.Find("OminousBackdrop");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Transform backdrop = new GameObject("OminousBackdrop").transform;
        backdrop.SetParent(root.transform, false);
        // Beyond the 13m arena and elevated spectator decks; decoration has no physics.
        for (int i = 0; i < 14; i++)
        {
            float angle = i * Mathf.PI * 2f / 14f + .12f;
            float radius = 38f + (i % 3) * 5f;
            float height = 23f + (i * 7 % 13);
            var spire = new GameObject("BrokenObelisk_" + i);
            spire.transform.SetParent(backdrop, false);
            spire.transform.localPosition = new Vector3(Mathf.Sin(angle)*radius,-17f,Mathf.Cos(angle)*radius);
            spire.transform.localRotation = Quaternion.Euler(0f, i * 47f, (i % 3 - 1) * 7f);
            spire.transform.localScale = new Vector3(3.5f+i%3, height, 3.5f+i%3);
            spire.AddComponent<MeshFilter>().sharedMesh = mesh;
            spire.AddComponent<MeshRenderer>().sharedMaterial = stone;
            if (i % 2 != 0) continue;
            // Sparse ember fissures facing the arena; no lights or colliders per pillar.
            for (int k = 0; k < 3; k++)
            {
                GameObject seam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seam.name = "EmberFissure_" + i + "_" + k;
                Object.DestroyImmediate(seam.GetComponent<Collider>());
                seam.transform.SetParent(backdrop, false);
                Vector3 outward = new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                seam.transform.localPosition = outward * (radius - 2.8f) + Vector3.up * (-5f+k*2.8f);
                seam.transform.localRotation = Quaternion.LookRotation(-outward) * Quaternion.Euler(0,0,k%2==0?18f:-20f);
                seam.transform.localScale = new Vector3(.10f,2.1f,.08f);
                seam.GetComponent<Renderer>().sharedMaterial = ember;
            }
        }
    }

    private static Material Material(string name, string shader, Color color)
    {
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            var found = Shader.Find(shader);
            if (found == null) throw new System.InvalidOperationException("Missing shader: " + shader);
            material = new Material(found);
            AssetDatabase.CreateAsset(material, path);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Mesh SpireMesh()
    {
        string path = Folder + "/BrokenObelisk.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        mesh = new Mesh { name = "BrokenObelisk" };
        var vertices = new System.Collections.Generic.List<Vector3>();
        var triangles = new System.Collections.Generic.List<int>();
        for (int i = 0; i < 7; i++)
        {
            float a=i*Mathf.PI*2/7f, b=(i+1)*Mathf.PI*2/7f;
            Vector3 bottomA=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
            Vector3 bottomB=new Vector3(Mathf.Sin(b),0,Mathf.Cos(b));
            Vector3 upperA=bottomA*.52f+new Vector3(.18f,.76f,0);
            Vector3 upperB=bottomB*.52f+new Vector3(.18f,.76f,0);
            foreach(Vector3 v in new[]{bottomA,upperA,upperB,bottomA,upperB,bottomB,
                upperA,new Vector3(-.1f,1,.08f),upperB})
            { triangles.Add(vertices.Count); vertices.Add(v); }
        }
        triangles.Reverse(); // Outward-facing surfaces.
        mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,path);
        return mesh;
    }
}
