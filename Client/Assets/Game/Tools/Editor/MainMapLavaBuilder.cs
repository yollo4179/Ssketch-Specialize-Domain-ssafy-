using UnityEditor;
using UnityEngine;

/// <summary>
/// A lava sea below and beyond the mountains, and the recovery zone that pulls anyone who
/// reaches it back to the village centre — stunned.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why.</b> The main map had no fall handling at all: a player who slipped past the mountain
/// ring simply fell forever, with nothing to land on and no way back. The waiting room has had a
/// <see cref="FallRecoveryZone"/> since it was built; the village never got one.
/// </para>
/// <para>
/// <b>Lava rather than an invisible wall.</b> A wall says "you may not go there" and invites
/// players to test it. Visible lava says "going there costs you", which reads at a glance and
/// needs no message on screen.
/// </para>
/// <para>
/// <b>The surface is the trigger.</b> The recovery volume's ceiling sits just above the lava, so
/// touching lava and falling past it are the same event — one code path, already running inside
/// the movement tick where host and prediction agree (<c>CharacterMotor</c>). No extra collider
/// and nothing for the network to disagree about.
/// </para>
/// </remarks>
public static class MainMapLavaBuilder
{
    private const string Folder = "Assets/Game/Features/Environment/Prefabs/MainVillageNature/Wetlands";
    private const string ConfigFolder = "Assets/Game/Features/Environment/Config";
    private const string GroupName = "Lava_Sea";

    /// <summary>용암 수면의 높이입니다. 지형은 0~12이므로 한참 아래입니다.</summary>
    private const float LavaHeight = -9f;

    /// <summary>용암 판의 한 변(m). 지형 250m 보다 넉넉히 커서 시야 끝까지 붉습니다.</summary>
    private const float LavaSpan = 900f;

    /// <summary>복귀 영역 천장입니다. 수면보다 살짝 위라 발이 닿는 순간 걸립니다.</summary>
    private const float RecoveryCeiling = LavaHeight + 1.5f;

    /// <summary>떨어진 사람이 기절해 있는 시간(초).</summary>
    private const float StunSeconds = 10f;

    [MenuItem("Tools/Main Map/Build Lava Boundary")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");

        var layout = AssetDatabase.LoadAssetAtPath<MapLayoutConfig>(
            "Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        string path = AssetDatabase.GetAssetPath(layout.EnvironmentPrefab);
        GameObject map = PrefabUtility.LoadPrefabContents(path);
        try
        {
            FallRecoveryConfig config = EnsureConfig();
            BuildLava(map, config);
            PrefabUtility.SaveAsPrefabAsset(map, path);
            AssetDatabase.SaveAssets();
        }
        finally { PrefabUtility.UnloadPrefabContents(map); }
    }

    private static void BuildLava(GameObject map, FallRecoveryConfig config)
    {
        Transform old = map.transform.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(map.transform, false);

        var surface = GameObject.CreatePrimitive(PrimitiveType.Plane);
        surface.name = "LavaSurface";
        surface.transform.SetParent(group, false);
        // Unity's plane is 10m across, so a tenth of the span gives the size we want.
        surface.transform.localScale = new Vector3(LavaSpan / 10f, 1f, LavaSpan / 10f);
        surface.transform.localPosition = new Vector3(0f, LavaHeight, 0f);

        // No collider: the recovery volume catches the player first, and a solid lava floor would
        // let someone stand on it and walk around under the map.
        Object.DestroyImmediate(surface.GetComponent<Collider>());
        surface.GetComponent<Renderer>().sharedMaterial = EnsureLavaMaterial();

        // A dim red light keeps the lava from looking like flat paint at night, when the palette
        // drops the directional light almost to nothing.
        var glowHost = new GameObject("LavaGlow");
        glowHost.transform.SetParent(group, false);
        glowHost.transform.localPosition = new Vector3(0f, LavaHeight + 22f, 0f);
        Light glow = glowHost.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.33f, 0.12f);
        glow.intensity = 2.4f;
        glow.range = 190f;
        glow.shadows = LightShadows.None;

        FallRecoveryZone zone = map.GetComponent<FallRecoveryZone>();
        if (zone == null) zone = map.AddComponent<FallRecoveryZone>();
        zone.Configure(config);

        Debug.Log($"[LavaBoundary] Lava sea at y={LavaHeight} spanning {LavaSpan}m; "
            + $"recovery ceiling y={RecoveryCeiling}, stun {StunSeconds}s, return to village centre.");
    }

    /// <summary>
    /// 복귀 설정입니다. 대기실 것(<c>CreekFallRecovery</c>)과 따로 두어야 합니다 — 그쪽은
    /// 기절 0초이고, 돌려보내는 자리도 다릅니다.
    /// </summary>
    private static FallRecoveryConfig EnsureConfig()
    {
        string path = ConfigFolder + "/MainMapFallRecovery.asset";
        var config = AssetDatabase.LoadAssetAtPath<FallRecoveryConfig>(path);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<FallRecoveryConfig>();
            AssetDatabase.CreateAsset(config, path);
        }

        var so = new SerializedObject(config);
        // The volume reaches far past the lava plane so that someone who clears it sideways still
        // falls into the same net rather than out of the world.
        so.FindProperty("_recoveryBounds").boundsValue = new Bounds(
            new Vector3(0f, RecoveryCeiling - 200f, 0f),
            new Vector3(LavaSpan * 1.4f, 400f, LavaSpan * 1.4f));
        // The plaza centre: flat, away from the creek, and where a returning player can see the
        // village and get their bearings.
        so.FindProperty("_returnLocalPosition").vector3Value = new Vector3(0f, 1.2f, 0f);
        so.FindProperty("_stunSecondsOnRecovery").floatValue = StunSeconds;
        so.FindProperty("_presentationFallDepth").floatValue = 50f;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(config);
        return config;
    }

    private static Material EnsureLavaMaterial()
    {
        string path = Folder + "/Boundary_Lava.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        Texture2D crust = EnsureCrustTexture();
        material.SetTexture("_BaseMap", crust);
        material.SetTexture("_EmissionMap", crust);
        // 900m 판을 한 장으로 덮으면 무늬가 안 보입니다. 45m 마다 반복시킵니다.
        material.SetTextureScale("_BaseMap", new Vector2(20f, 20f));
        material.SetTextureScale("_EmissionMap", new Vector2(20f, 20f));

        material.SetColor("_BaseColor", new Color(0.55f, 0.08f, 0.03f));
        material.SetFloat("_Smoothness", 0.35f);
        material.SetFloat("_Metallic", 0f);

        // Emission carries the look — lit only by the sun this reads as brown mud, and at night
        // it would vanish. But it has to stay <b>below 1</b>: at 2.6 the whole sea blew out to a
        // flat orange that looked like desert sand, and with the bloom threshold now at 1.0 a
        // surface that large would smear glow across the entire screen.
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        material.SetColor("_EmissionColor", new Color(1.35f, 0.25f, 0.04f));
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>
    /// 식은 껍질과 그 사이로 빛나는 균열 무늬입니다.
    /// </summary>
    /// <remarks>
    /// 단색 판은 용암이 아니라 <b>주황색 색종이</b>로 보입니다. 팩에 용암 텍스처가 없어서
    /// 노이즈로 직접 굽습니다 — 어두운 껍질을 깔고, 노이즈가 갈라지는 경계에만 밝은 선을
    /// 남기면 굳은 표면에 불이 비치는 모양이 됩니다.
    ///
    /// 베이스와 이미션에 같은 장을 씁니다. 껍질은 어두우니 거의 안 빛나고 균열만 타오르는
    /// 효과가 공짜로 나옵니다.
    /// </remarks>
    private static Texture2D EnsureCrustTexture()
    {
        string path = Folder + "/Boundary_Lava_Crust.png";
        const int Size = 256;

        var texture = new Texture2D(Size, Size, TextureFormat.RGB24, true);
        var pixels = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            // 두 옥타브를 겹쳐 덩어리 크기를 섞습니다.
            float coarse = Mathf.PerlinNoise(x * .028f, y * .028f);
            float fine = Mathf.PerlinNoise(x * .085f + 31f, y * .085f + 17f);
            float cell = coarse * .7f + fine * .3f;

            // 0.5 근처(=노이즈가 갈라지는 자리)만 밝게 남깁니다.
            float crack = 1f - Mathf.Clamp01(Mathf.Abs(cell - .5f) * 7f);
            crack = Mathf.Pow(crack, 1.6f);

            Color dark = new Color(.16f, .045f, .03f);
            Color glow = new Color(1f, .42f, .08f);
            pixels[y * Size + x] = Color.Lerp(dark, glow, crack);
        }
        texture.SetPixels(pixels);
        texture.Apply();

        System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.sRGBTexture = true;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
