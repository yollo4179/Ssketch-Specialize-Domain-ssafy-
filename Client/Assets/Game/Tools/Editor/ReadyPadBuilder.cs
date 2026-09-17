using UnityEditor;
using UnityEngine;

/// <summary>기존 광산 승강장 외형을 재사용해 대기방용 Ready Pad 프리팹을 만듭니다.</summary>
public static class ReadyPadBuilder
{
    private const string SourcePath =
        "Assets/Game/Features/WaitingYard/Prefabs/PF_TeleportPad.prefab";
    private const string FeatureFolder = "Assets/Game/Features/Room";
    private const string PrefabFolder = FeatureFolder + "/Prefabs";
    private const string MaterialFolder = FeatureFolder + "/Materials";
    private const string PrefabPath = PrefabFolder + "/PF_ReadyPad.prefab";
    private const string MaterialPath = MaterialFolder + "/M_ReadyPad_Status.mat";

    [MenuItem("Tools/Waiting Room/Build Ready Pad")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
            throw new System.InvalidOperationException("Stop Play Mode before building Ready Pad.");

        EnsureFolder(FeatureFolder, "Prefabs");
        EnsureFolder(FeatureFolder, "Materials");

        GameObject root = PrefabUtility.LoadPrefabContents(SourcePath);
        try
        {
            root.name = "PF_ReadyPad";
            TeleportPad teleport = root.GetComponent<TeleportPad>();
            if (teleport != null) Object.DestroyImmediate(teleport);

            ReadyPad readyPad = root.GetComponent<ReadyPad>();
            if (readyPad == null) readyPad = root.AddComponent<ReadyPad>();

            BoxCollider zone = root.GetComponent<BoxCollider>();
            if (zone == null) zone = root.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, .9f, 0f);
            zone.size = new Vector3(2.5f, 1.8f, 2.5f);

            Rigidbody body = root.GetComponent<Rigidbody>();
            if (body == null) body = root.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;

            Transform oldBeacon = root.transform.Find("ReadyStatusBeacon");
            if (oldBeacon != null) Object.DestroyImmediate(oldBeacon.gameObject);
            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "ReadyStatusBeacon";
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.localPosition = new Vector3(0f, .075f, 0f);
            beacon.transform.localScale = new Vector3(.9f, .015f, .9f);
            Object.DestroyImmediate(beacon.GetComponent<Collider>());
            Renderer beaconRenderer = beacon.GetComponent<Renderer>();
            beaconRenderer.sharedMaterial = EnsureStatusMaterial();

            SerializedObject serialized = new SerializedObject(readyPad);
            SerializedProperty renderers = serialized.FindProperty("_statusRenderers");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = beaconRenderer;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (saved == null) throw new System.InvalidOperationException("Could not save Ready Pad prefab.");
            RegisterInCatalog(saved);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        LogPrinter.Log(LogTag.ReadyPadBuilder, $"[ReadyPadBuilder] Saved {PrefabPath} and registered READY_PAD.");
    }

    private static Material EnsureStatusMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null) return material;

        material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            name = "M_ReadyPad_Status",
        };
        material.SetColor("_BaseColor", new Color(.95f, .55f, .12f, 1f));
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        material.SetColor("_EmissionColor", new Color(1.2f, .45f, .08f, 1f));
        material.SetFloat("_Smoothness", .35f);
        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }

    private static void RegisterInCatalog(GameObject prefab)
    {
        string[] guids = AssetDatabase.FindAssets("t:PrefabCatalog");
        if (guids.Length == 0) throw new System.InvalidOperationException("PrefabCatalog not found.");
        PrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(
            AssetDatabase.GUIDToAssetPath(guids[0]));
        SerializedObject serialized = new SerializedObject(catalog);
        SerializedProperty entries = serialized.FindProperty("_entries");
        SerializedProperty slot = null;
        for (int i = 0; i < entries.arraySize; i++)
        {
            SerializedProperty candidate = entries.GetArrayElementAtIndex(i);
            if (candidate.FindPropertyRelative("_id").intValue != (int)ePrefabId.READY_PAD) continue;
            slot = candidate;
            break;
        }

        if (slot == null)
        {
            entries.InsertArrayElementAtIndex(entries.arraySize);
            slot = entries.GetArrayElementAtIndex(entries.arraySize - 1);
            slot.FindPropertyRelative("_id").intValue = (int)ePrefabId.READY_PAD;
            slot.FindPropertyRelative("_resourcesPath").stringValue = string.Empty;
        }

        slot.FindPropertyRelative("_prefab").objectReferenceValue = prefab;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, child);
    }
}
