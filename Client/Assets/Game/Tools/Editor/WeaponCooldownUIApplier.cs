#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

public static class WeaponCooldownUIApplier
{
    private const string TextureFolder = "Assets/Game/UI/InGame/Textures/WeaponCooldown";
    private const string PrefabPath = "Assets/Game/UI/Prefabs/UI_WeaponCooldown.prefab";
    private const string AtlasFolder = "Assets/Game/UI/Atlases";
    private const string AtlasPath = AtlasFolder + "/WeaponCooldownUI.spriteatlas";
    private const string MaterialFolder = "Assets/Game/UI/InGame/Materials";
    private const string MaterialPath = MaterialFolder + "/WeaponUIBlackToAlpha.mat";

    private static readonly string[] SingleSpriteNames =
    {
        "weapon_ui_board",
        "weapon_ui_icon_bat",
        "weapon_ui_icon_pistol",
        "weapon_ui_icon_rocket_launcher",
        "weapon_ui_icon_stun_gun",
        "weapon_ui_icon_flashbang",
        "weapon_ui_icon_smoke_grenade",
        "weapon_ui_icon_electric_shocker",
        "weapon_ui_icon_fist",
        "weapon_ui_name_bat",
        "weapon_ui_name_pistol",
        "weapon_ui_name_rocket_launcher",
        "weapon_ui_name_stun_gun",
        "weapon_ui_name_flashbang",
        "weapon_ui_name_smoke_grenade",
        "weapon_ui_name_electric_shocker",
        "weapon_ui_name_fist",
        "weapon_ui_cooldown_label",
        "weapon_ui_seconds_unit",
        "weapon_ui_timer_icon",
    };

    private static readonly (string DisplayName, string AssetSuffix)[] WeaponVisuals =
    {
        ("야구방망이", "bat"),
        ("권총", "pistol"),
        ("로켓런처", "rocket_launcher"),
        ("스턴건", "stun_gun"),
        ("섬광탄", "flashbang"),
        ("연막탄", "smoke_grenade"),
        ("전기 충격기", "electric_shocker"),
        ("주먹", "fist"),
    };

    [MenuItem("Tools/UI/Apply Weapon Cooldown Image UI")]
    public static void Apply()
    {
        EnsureFolder("Assets/Game/UI/InGame", "Textures");
        EnsureFolder("Assets/Game/UI/InGame/Textures", "WeaponCooldown");
        EnsureFolder("Assets/Game/UI", "Atlases");
        EnsureFolder("Assets/Game/UI/InGame", "Materials");

        ConfigureTextureImporters();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Material blackToAlpha = CreateOrUpdateBlackToAlphaMaterial();
        CreateOrUpdateAtlas();
        CreatePrefab(blackToAlpha);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[WeaponCooldownUI] 제공 이미지 기반 UI 적용 완료");
    }

    public static void ApplyBatch()
    {
        try
        {
            Apply();
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static void ConfigureTextureImporters()
    {
        foreach (string name in SingleSpriteNames)
        {
            ConfigureSingle(TextureFolder + "/" + name + ".png");
        }

        ConfigureSheet(
            TextureFolder + "/weapon_ui_digits_0_5.png",
            new[]
            {
                Slice("weapon_ui_digit_0", 53, 317),
                Slice("weapon_ui_digit_1", 425, 262),
                Slice("weapon_ui_digit_2", 734, 306),
                Slice("weapon_ui_digit_3", 1089, 297),
                Slice("weapon_ui_digit_4", 1432, 345),
                Slice("weapon_ui_digit_5", 1818, 303),
            });

        ConfigureSheet(
            TextureFolder + "/weapon_ui_digits_6_9_dot.png",
            new[]
            {
                Slice("weapon_ui_digit_6", 114, 366),
                Slice("weapon_ui_digit_7", 530, 365),
                Slice("weapon_ui_digit_8", 937, 388),
                Slice("weapon_ui_digit_9", 1377, 365),
                Slice("weapon_ui_decimal_point", 1849, 202),
            });

        ConfigureSlash();
    }

    private static void ConfigureSlash()
    {
        string path = TextureFolder + "/weapon_ui_slash.png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            throw new InvalidOperationException("슬래시 이미지를 찾을 수 없습니다: " + path);
        }

        ConfigureCommon(importer);
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritesheet = new[]
        {
            new SpriteMetaData
            {
                name = "weapon_ui_slash",
                rect = new Rect(326, 120, 630, 990),
                alignment = (int)SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
            },
        };
        importer.SaveAndReimport();
    }

    private static SpriteMetaData Slice(string name, int x, int width)
    {
        return new SpriteMetaData
        {
            name = name,
            rect = new Rect(x, 0, width, 724),
            alignment = (int)SpriteAlignment.Center,
            pivot = new Vector2(0.5f, 0.5f),
        };
    }

    private static void ConfigureSingle(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            throw new InvalidOperationException("이미지를 찾을 수 없습니다: " + path);
        }

        ConfigureCommon(importer);
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.SaveAndReimport();
    }

    private static void ConfigureSheet(string path, SpriteMetaData[] sprites)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            throw new InvalidOperationException("숫자 이미지를 찾을 수 없습니다: " + path);
        }

        ConfigureCommon(importer);
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritesheet = sprites;
        importer.SaveAndReimport();
    }

    private static void ConfigureCommon(TextureImporter importer)
    {
        importer.textureType = TextureImporterType.Sprite;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.spritePixelsPerUnit = 200f;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 4096;
    }

    private static Material CreateOrUpdateBlackToAlphaMaterial()
    {
        Shader shader = Shader.Find("SSketch/UI/Black To Alpha");
        if (shader == null)
        {
            throw new InvalidOperationException("검정 배경 투명화 셰이더를 찾지 못했습니다.");
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "WeaponUIBlackToAlpha" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        else
        {
            material.shader = shader;
        }

        material.SetFloat("_BlackThreshold", 0.015f);
        material.SetFloat("_BlackSoftness", 0.04f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void CreateOrUpdateAtlas()
    {
        SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
        if (atlas == null)
        {
            atlas = new SpriteAtlas { name = "WeaponCooldownUI" };
            AssetDatabase.CreateAsset(atlas, AtlasPath);
        }

        UnityEngine.Object[] previous = atlas.GetPackables();
        if (previous.Length > 0)
        {
            atlas.Remove(previous);
        }

        UnityEngine.Object folder = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(TextureFolder);
        atlas.Add(new[] { folder });
        atlas.SetIncludeInBuild(true);
        atlas.SetPackingSettings(new SpriteAtlasPackingSettings
        {
            blockOffset = 1,
            padding = 4,
            enableRotation = false,
            enableTightPacking = false,
        });
        atlas.SetTextureSettings(new SpriteAtlasTextureSettings
        {
            readable = false,
            generateMipMaps = false,
            sRGB = true,
            filterMode = FilterMode.Bilinear,
        });
        atlas.SetPlatformSettings(new TextureImporterPlatformSettings
        {
            name = "DefaultTexturePlatform",
            overridden = true,
            maxTextureSize = 4096,
            format = TextureImporterFormat.RGBA32,
            textureCompression = TextureImporterCompression.Uncompressed,
        });
        EditorUtility.SetDirty(atlas);
    }

    private static void CreatePrefab(Material blackToAlpha)
    {
        GameObject root = CreateRectObject("UI_WeaponCooldown", null, new Vector2(1f, 0f),
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(6f, -50f), new Vector2(480f, 320f));
        try
        {
            UI_WeaponCooldown view = root.AddComponent<UI_WeaponCooldown>();
            GameObject body = CreateStretchObject("Body", root.transform);
            body.transform.localScale = new Vector3(1.08f, 1.08f, 1f);

            Image board = CreateImage("BoardImage", body.transform, Vector2.zero,
                new Vector2(480f, 320f), LoadSingle("weapon_ui_board"), null, true);
            board.transform.SetAsFirstSibling();

            Image barFill = CreateImage("CooldownBarFill", body.transform,
                new Vector2(-45f, -62f), new Vector2(229.74f, 18f),
                null, null, false);
            RectTransform barRect = (RectTransform)barFill.transform;
            barRect.pivot = new Vector2(0f, 0.5f);
            barFill.type = Image.Type.Simple;
            barFill.color = new Color(0.733f, 0.302f, 0.263f, 1f);

            Image icon = CreateImage("WeaponIconImage", body.transform,
                new Vector2(-137f, 4f), new Vector2(164f, 220f),
                LoadSingle("weapon_ui_icon_bat"), null, true);

            Image weaponName = CreateImage("WeaponNameImage", body.transform,
                new Vector2(63f, 40f), new Vector2(228f, 76f),
                LoadSingle("weapon_ui_name_bat"), blackToAlpha, true);

            GameObject timerGroup = CreateStretchObject("TimerGroup", body.transform);
            CreateImage("TimerIconImage", timerGroup.transform,
                new Vector2(-32f, -43f), new Vector2(36f, 36f),
                LoadSingle("weapon_ui_timer_icon"), blackToAlpha, true);
            CreateImage("CooldownLabelImage", timerGroup.transform,
                new Vector2(25f, -43f), new Vector2(76f, 38f),
                LoadSingle("weapon_ui_cooldown_label"), blackToAlpha, true);
            CreateImage("SecondsUnitImage", timerGroup.transform,
                new Vector2(157f, -43f), new Vector2(38f, 38f),
                LoadSingle("weapon_ui_seconds_unit"), blackToAlpha, true);

            GameObject numberGroup = CreateStretchObject("NumberGroup", body.transform);
            Image hundreds = CreateDigitImage("HundredsDigit", numberGroup.transform, 72f, blackToAlpha);
            Image tens = CreateDigitImage("TensDigit", numberGroup.transform, 90f, blackToAlpha);
            Image ones = CreateDigitImage("OnesDigit", numberGroup.transform, 108f, blackToAlpha);
            Image decimalPoint = CreateImage("DecimalPoint", numberGroup.transform,
                new Vector2(124f, -50f), new Vector2(12f, 18f),
                LoadSubSprite("weapon_ui_decimal_point"), blackToAlpha, true);
            Image tenths = CreateDigitImage("TenthsDigit", numberGroup.transform, 140f, blackToAlpha);
            Image ammoSlash = CreateImage("AmmoSlash", numberGroup.transform,
                new Vector2(128f, -43f), new Vector2(24f, 42f),
                LoadSubSprite("weapon_ui_slash"), blackToAlpha, true);
            Image totalHundreds = CreateDigitImage("TotalHundredsDigit", numberGroup.transform, 148f, blackToAlpha);
            Image totalTens = CreateDigitImage("TotalTensDigit", numberGroup.transform, 166f, blackToAlpha);
            Image totalOnes = CreateDigitImage("TotalOnesDigit", numberGroup.transform, 184f, blackToAlpha);

            SerializedObject serialized = new SerializedObject(view);
            SetReference(serialized, "_body", body);
            SetReference(serialized, "_weaponIconImage", icon);
            SetReference(serialized, "_weaponNameImage", weaponName);
            SetReference(serialized, "_cooldownBarFill", barFill);
            SetReference(serialized, "_timerGroup", timerGroup);
            SetReference(serialized, "_numberGroup", numberGroup);
            SetReference(serialized, "_hundredsDigit", hundreds);
            SetReference(serialized, "_tensDigit", tens);
            SetReference(serialized, "_onesDigit", ones);
            SetReference(serialized, "_decimalPoint", decimalPoint);
            SetReference(serialized, "_tenthsDigit", tenths);
            SetReference(serialized, "_ammoSlash", ammoSlash);
            SetReference(serialized, "_totalHundredsDigit", totalHundreds);
            SetReference(serialized, "_totalTensDigit", totalTens);
            SetReference(serialized, "_totalOnesDigit", totalOnes);

            SerializedProperty digits = serialized.FindProperty("_digitSprites");
            digits.arraySize = 10;
            for (int i = 0; i < 10; i++)
            {
                digits.GetArrayElementAtIndex(i).objectReferenceValue =
                    LoadSubSprite("weapon_ui_digit_" + i);
            }

            serialized.FindProperty("_decimalPointSprite").objectReferenceValue =
                LoadSubSprite("weapon_ui_decimal_point");

            SerializedProperty visuals = serialized.FindProperty("_weaponVisuals");
            visuals.arraySize = WeaponVisuals.Length;
            for (int i = 0; i < WeaponVisuals.Length; i++)
            {
                SerializedProperty entry = visuals.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("DisplayName").stringValue = WeaponVisuals[i].DisplayName;
                entry.FindPropertyRelative("Icon").objectReferenceValue =
                    LoadSingle("weapon_ui_icon_" + WeaponVisuals[i].AssetSuffix);
                entry.FindPropertyRelative("Name").objectReferenceValue =
                    LoadSingle("weapon_ui_name_" + WeaponVisuals[i].AssetSuffix);
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static Image CreateDigitImage(string name, Transform parent, float x, Material material)
    {
        return CreateImage(name, parent, new Vector2(x, -43f), new Vector2(27f, 42f),
            LoadSubSprite("weapon_ui_digit_0"), material, true);
    }

    private static Image CreateImage(string name, Transform parent, Vector2 position,
        Vector2 size, Sprite sprite, Material material, bool preserveAspect)
    {
        GameObject gameObject = CreateRectObject(name, parent, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);
        Image image = gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.material = material;
        image.preserveAspect = preserveAspect;
        image.raycastTarget = false;
        return image;
    }

    private static GameObject CreateStretchObject(string name, Transform parent)
    {
        return CreateRectObject(name, parent, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
    }

    private static GameObject CreateRectObject(string name, Transform parent,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        RectTransform rect = (RectTransform)gameObject.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return gameObject;
    }

    private static void SetReference(SerializedObject serialized, string name, UnityEngine.Object value)
    {
        SerializedProperty property = serialized.FindProperty(name);
        if (property == null)
        {
            throw new InvalidOperationException("직렬화 필드를 찾지 못했습니다: " + name);
        }

        property.objectReferenceValue = value;
    }

    private static Sprite LoadSingle(string fileName)
    {
        string path = TextureFolder + "/" + fileName + ".png";
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
        {
            throw new InvalidOperationException("스프라이트를 찾지 못했습니다: " + path);
        }

        return sprite;
    }

    private static Sprite LoadSubSprite(string spriteName)
    {
        string path;
        if (spriteName == "weapon_ui_slash")
        {
            path = TextureFolder + "/weapon_ui_slash.png";
        }
        else if (spriteName == "weapon_ui_decimal_point" ||
                      spriteName.EndsWith("_6", StringComparison.Ordinal) ||
                      spriteName.EndsWith("_7", StringComparison.Ordinal) ||
                      spriteName.EndsWith("_8", StringComparison.Ordinal) ||
                      spriteName.EndsWith("_9", StringComparison.Ordinal))
        {
            path = TextureFolder + "/weapon_ui_digits_6_9_dot.png";
        }
        else
        {
            path = TextureFolder + "/weapon_ui_digits_0_5.png";
        }

        Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<Sprite>()
            .FirstOrDefault(candidate => candidate.name == spriteName);
        if (sprite == null)
        {
            throw new InvalidOperationException("숫자 스프라이트를 찾지 못했습니다: " + spriteName);
        }

        return sprite;
    }

    [MenuItem("Tools/UI/Apply Weapon Ammo Slash")]
    public static void ApplyAmmoSlashOnly()
    {
        ConfigureSlash();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Material blackToAlpha = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (blackToAlpha == null)
        {
            blackToAlpha = CreateOrUpdateBlackToAlphaMaterial();
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            UI_WeaponCooldown view = root.GetComponent<UI_WeaponCooldown>();
            Transform numberGroup = root.transform.Find("Body/NumberGroup");
            if (view == null || numberGroup == null)
            {
                throw new InvalidOperationException("웨폰 UI 숫자 그룹을 찾지 못했습니다.");
            }

            Image ammoSlash = FindOrCreateImage(
                "AmmoSlash", numberGroup, new Vector2(128f, -43f), new Vector2(24f, 42f),
                LoadSubSprite("weapon_ui_slash"), blackToAlpha);
            Image totalHundreds = FindOrCreateDigit("TotalHundredsDigit", numberGroup, 148f, blackToAlpha);
            Image totalTens = FindOrCreateDigit("TotalTensDigit", numberGroup, 166f, blackToAlpha);
            Image totalOnes = FindOrCreateDigit("TotalOnesDigit", numberGroup, 184f, blackToAlpha);

            SerializedObject serialized = new SerializedObject(view);
            SetReference(serialized, "_ammoSlash", ammoSlash);
            SetReference(serialized, "_totalHundredsDigit", totalHundreds);
            SetReference(serialized, "_totalTensDigit", totalTens);
            SetReference(serialized, "_totalOnesDigit", totalOnes);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[WeaponCooldownUI] 현재 개수 / 총 개수 이미지 적용 완료");
    }

    private static Image FindOrCreateDigit(string name, Transform parent, float x, Material material)
    {
        return FindOrCreateImage(name, parent, new Vector2(x, -43f), new Vector2(27f, 42f),
            LoadSubSprite("weapon_ui_digit_0"), material);
    }

    private static Image FindOrCreateImage(string name, Transform parent, Vector2 position,
        Vector2 size, Sprite sprite, Material material)
    {
        Transform existing = parent.Find(name);
        Image image = existing != null ? existing.GetComponent<Image>() : null;
        if (image == null)
        {
            image = CreateImage(name, parent, position, size, sprite, material, true);
        }

        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = size;
        image.sprite = sprite;
        image.material = material;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}
#endif
