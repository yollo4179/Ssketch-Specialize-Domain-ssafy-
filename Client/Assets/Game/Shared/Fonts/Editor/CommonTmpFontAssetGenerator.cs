using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

[InitializeOnLoad]
public static class CommonTmpFontAssetGenerator
{
    private const string SourceFontPath =
        "Assets/Game/Shared/Fonts/Resources/Fonts/StartFont.ttf";

    private const string FontAssetPath =
        "Assets/Game/Shared/Fonts/Resources/Fonts/StartFont SDF.asset";

    private const string GeneratedMarker = "common-start-font-v2";

    private const string InitialCharacters =
        "시작하기설정나가기ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    static CommonTmpFontAssetGenerator()
    {
        EditorApplication.delayCall += EnsureFontAsset;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem("Tools/UI/Regenerate Common TMP Font")]
    public static void RegenerateFontAsset()
    {
        GenerateFontAsset(true);
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            EnsureFontAsset();
        }
    }

    private static void EnsureFontAsset()
    {
        GenerateFontAsset(false);
    }

    private static void GenerateFontAsset(bool force)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        AssetImporter currentImporter = AssetImporter.GetAtPath(FontAssetPath);
        if (!force
            && currentImporter != null
            && currentImporter.userData == GeneratedMarker)
        {
            return;
        }

        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
        if (sourceFont == null)
        {
            LogPrinter.LogError($"Common source font was not found: {SourceFontPath}");
            return;
        }

        AssetDatabase.DeleteAsset(FontAssetPath);

        TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
            sourceFont,
            90,
            9,
            GlyphRenderMode.SDFAA,
            1024,
            1024,
            AtlasPopulationMode.Dynamic,
            true);

        if (fontAsset == null)
        {
            LogPrinter.LogError("Failed to generate the common StartFont TMP Font Asset.");
            return;
        }

        fontAsset.name = "StartFont SDF";

        if (!fontAsset.TryAddCharacters(InitialCharacters, out string missingCharacters))
        {
            LogPrinter.LogWarning(
                $"Some initial common-font characters are missing: {missingCharacters}");
        }

        Material material = fontAsset.material;
        Texture2D[] atlasTextures = fontAsset.atlasTextures;

        AssetDatabase.CreateAsset(fontAsset, FontAssetPath);

        if (material != null)
        {
            material.name = "StartFont SDF Material";
            AssetDatabase.AddObjectToAsset(material, fontAsset);
        }

        for (int i = 0; i < atlasTextures.Length; i++)
        {
            Texture2D atlasTexture = atlasTextures[i];
            if (atlasTexture == null)
            {
                continue;
            }

            atlasTexture.name = i == 0
                ? "StartFont SDF Atlas"
                : $"StartFont SDF Atlas {i}";

            AssetDatabase.AddObjectToAsset(atlasTexture, fontAsset);
        }

        EditorUtility.SetDirty(fontAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(FontAssetPath, ImportAssetOptions.ForceUpdate);

        AssetImporter generatedImporter = AssetImporter.GetAtPath(FontAssetPath);
        if (generatedImporter != null)
        {
            generatedImporter.userData = GeneratedMarker;
            generatedImporter.SaveAndReimport();
        }

        LogPrinter.Log(LogTag.Fonts, $"Generated common TMP Font Asset: {FontAssetPath}");
    }
}
