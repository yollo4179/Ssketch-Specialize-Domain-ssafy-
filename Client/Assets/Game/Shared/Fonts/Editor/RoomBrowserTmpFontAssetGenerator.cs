using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

[InitializeOnLoad]
public static class RoomBrowserTmpFontAssetGenerator
{
    private const string SourceFontPath =
        "Assets/Game/Shared/Fonts/Resources/Fonts/KCC-Ganpan.ttf";

    private const string FontAssetPath =
        "Assets/Game/Shared/Fonts/Resources/Fonts/KCC-Ganpan SDF.asset";

    private const string GeneratedMarker = "room-browser-kcc-ganpan-v1";

    private const string InitialCharacters =
        "게임호스트방만들기이름라운드선택공개여부비밀번호비공개시활성화온라인플레이목록코드제목인원상태대기중뒤로가기확인취소입력하세요영문숫자현재참가가능한없습니다해당찾지못했습니다ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789/";

    static RoomBrowserTmpFontAssetGenerator()
    {
        EditorApplication.delayCall += EnsureFontAsset;
    }

    [MenuItem("Tools/UI/Regenerate Room Browser TMP Font")]
    public static void RegenerateFontAsset() => GenerateFontAsset(true);

    public static void EnsureFontAsset() => GenerateFontAsset(false);

    private static void GenerateFontAsset(bool force)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        AssetImporter currentImporter = AssetImporter.GetAtPath(FontAssetPath);
        if (!force && currentImporter != null && currentImporter.userData == GeneratedMarker)
            return;

        Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
        if (sourceFont == null)
        {
            LogPrinter.LogError($"Room browser source font was not found: {SourceFontPath}");
            return;
        }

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
            LogPrinter.LogError("Failed to generate the KCC-Ganpan TMP Font Asset.");
            return;
        }

        fontAsset.name = "KCC-Ganpan SDF";
        fontAsset.isMultiAtlasTexturesEnabled = true;
        fontAsset.TryAddCharacters(InitialCharacters, out string missingCharacters);
        if (!string.IsNullOrEmpty(missingCharacters))
            LogPrinter.LogWarning($"KCC-Ganpan initial characters missing: {missingCharacters}");

        Material material = fontAsset.material;
        Texture2D[] atlasTextures = fontAsset.atlasTextures;

        AssetDatabase.CreateAsset(fontAsset, FontAssetPath);

        if (material != null)
        {
            material.name = "KCC-Ganpan SDF Material";
            AssetDatabase.AddObjectToAsset(material, fontAsset);
        }

        for (int i = 0; i < atlasTextures.Length; i++)
        {
            Texture2D atlas = atlasTextures[i];
            if (atlas == null)
                continue;

            atlas.name = i == 0 ? "KCC-Ganpan SDF Atlas" : $"KCC-Ganpan SDF Atlas {i}";
            AssetDatabase.AddObjectToAsset(atlas, fontAsset);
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

        LogPrinter.Log(LogTag.Fonts, $"Generated room browser TMP Font Asset: {FontAssetPath}");
    }
}
