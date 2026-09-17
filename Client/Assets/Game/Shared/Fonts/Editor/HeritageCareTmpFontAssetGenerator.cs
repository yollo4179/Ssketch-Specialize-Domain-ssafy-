using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

[InitializeOnLoad]
public static class HeritageCareTmpFontAssetGenerator
{
    private const string Folder = "Assets/Game/Shared/Fonts/Resources/Fonts/";
    private const string Marker = "heritage-care-v1";
    private const string InitialCharacters =
        "설정게임화면보이는방식을정합니다조작키와마우스버튼원대로바꿉니다소리음량음성대화장치를조절합니다플레이감채팅표시손봅니다변경됨적용뒤로기본값전체출력입력장치마이크음소거백그라운드수직동기화그래픽품질해상도모드테두리없는창낮음보통높음켬끔감도시야각비속어필터이동행동카메라앞뒤왼오른쪽달리기점프공격사용상호작용집기그리기보강밀기던지기재장전장착아이템버리기맨손전환꺼내기일인칭삼인칭프리룩조준취소저장하지않고나가기이대로이전돌아갑니다없음입중잠금미니항목선택" +
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 !?.,:/-+×()[]↑↓←→%";

    static HeritageCareTmpFontAssetGenerator()
    {
        EditorApplication.delayCall += EnsureFontAsset;
    }

    [MenuItem("Tools/UI/Regenerate Heritage Care TMP Font")]
    public static void RegenerateFontAsset() => Generate(true);

    public static void EnsureFontAsset() => Generate(false);

    private static void Generate(bool force)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        TMP_FontAsset regular = BuildOne("HeritageCare-Regular.ttf", "HeritageCare SDF", force);
        TMP_FontAsset bold = BuildOne("HeritageCare-Bold.ttf", "HeritageCare Bold SDF", force);
        if (regular == null || bold == null)
            return;

        TMP_FontWeightPair[] weights = regular.fontWeightTable;
        weights[7].regularTypeface = bold;
        EditorUtility.SetDirty(regular);
        AssetDatabase.SaveAssets();
    }

    private static TMP_FontAsset BuildOne(string sourceName, string assetName, bool force)
    {
        string sourcePath = Folder + sourceName;
        string assetPath = Folder + assetName + ".asset";
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        AssetImporter importer = AssetImporter.GetAtPath(assetPath);
        if (existing != null && !force)
            return existing;
        if (existing != null && importer != null && importer.userData != Marker)
        {
            LogPrinter.LogWarning($"문화재돌봄체 에셋이 자동 생성본이 아니므로 덮어쓰지 않습니다: {assetPath}");
            return existing;
        }

        Font source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
        if (source == null)
        {
            LogPrinter.LogError($"문화재돌봄체 원본을 찾지 못했습니다: {sourcePath}");
            return null;
        }

        TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(
            source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic, true);
        if (font == null)
            return null;
        font.name = assetName;
        font.isMultiAtlasTexturesEnabled = true;
        font.TryAddCharacters(InitialCharacters, out string missing);
        if (!string.IsNullOrEmpty(missing))
            LogPrinter.LogWarning($"문화재돌봄체 초기 글리프 누락: {missing}");

        Material material = font.material;
        Texture2D[] atlases = font.atlasTextures;
        if (existing != null)
            AssetDatabase.DeleteAsset(assetPath);
        AssetDatabase.CreateAsset(font, assetPath);
        if (material != null)
        {
            material.name = assetName + " Material";
            AssetDatabase.AddObjectToAsset(material, font);
        }
        for (int i = 0; i < atlases.Length; i++)
        {
            Texture2D atlas = atlases[i];
            if (atlas == null) continue;
            atlas.name = assetName + " Atlas " + i;
            AssetDatabase.AddObjectToAsset(atlas, font);
        }
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        importer = AssetImporter.GetAtPath(assetPath);
        if (importer != null)
        {
            importer.userData = Marker;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
    }
}
