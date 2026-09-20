#if UNITY_EDITOR
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>기존 평가 카드의 참조와 GUID를 보존하며 목재/화구 스타일을 굽습니다.</summary>
public static class MorningReviewArtBuilder
{
    public const string PrefabPath = "Assets/Game/UI/Prefabs/UI_MorningReview.prefab";
    private const string FontPath = "Assets/Game/Shared/Fonts/Resources/Fonts/HeritageCare SDF.asset";
    private const string EvaluateTextureFolder = "Assets/Resources/Art/UI/Extra/evaluate/";
    private static readonly Color Ink = InGameHudArtBuilder.Hex("443525");
    private static readonly Color Muted = InGameHudArtBuilder.Hex("78664e");
    private static readonly Color Accent = InGameHudArtBuilder.Hex("c4312a");

    [MenuItem("Tools/SSketch/Evaluation/Apply Woodland Review Style")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("평가 프리팹 편집 전 Play Mode를 종료해 주세요.");
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            root.SetActive(false);
            var view = new SerializedObject(root.GetComponent<UI_MorningReview>());
            view.FindProperty("_presentationFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            view.ApplyModifiedPropertiesWithoutUndo();
            var panel = root.transform.Find("Panel") as RectTransform;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(720, 900);
            var panelImage = panel.GetComponent<Image>();
            panelImage.sprite = null;
            panelImage.color = Color.clear;
            panelImage.raycastTarget = true;
            root.transform.Find("Dim").GetComponent<Image>().color = new Color(.06f, .07f, .06f, .72f);

            // 이 도구의 장식만 갱신하고 기존 입력 부품과 참조는 유지한다. 실제 그림은
            // 배경보다 먼저 그려서 evaluate-background의 투명한 구멍 안에서만 보이게 한다.
            var old = panel.Find("ReviewDecor");
            if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var decor = InGameHudArtBuilder.Rect("ReviewDecor", panel, 0, 0, 720, 900);
            var artworkMat = InGameHudArtBuilder.Rect("ArtworkMat", decor, 77, 297, 252, 319);
            var formPaper = InGameHudArtBuilder.Rect("FormPaper", decor, 329, 297, 256, 326);
            artworkMat.gameObject.SetActive(false);
            formPaper.gameObject.SetActive(false);

            var title = Find<TextMeshProUGUI>(root, "TitleLabel");
            Position(title.rectTransform, panel, 90, 268, 493, 31);
            TextStyle(title, 22, Ink, TextAlignmentOptions.Center);
            title.enableAutoSizing = true; title.fontSizeMin = 16; title.fontSizeMax = 22;
            var progress = Find<TextMeshProUGUI>(root, "ProgressLabel");
            Position(progress.rectTransform, panel, 94, 565, 214, 20);
            TextStyle(progress, 14, Ink, TextAlignmentOptions.Center);
            var anonymity = Find<TextMeshProUGUI>(root, "AnonymityLabel");
            anonymity.gameObject.SetActive(false);

            // 별도 경계 안에서만 FitInParent: 가로로 긴 그림도 입력 영역을 침범하지 않는다.
            var bounds = panel.Find("PreviewBounds") as RectTransform;
            if (!bounds) bounds = InGameHudArtBuilder.Rect("PreviewBounds", panel, 94, 315, 214, 250);
            Position(bounds, panel, 94, 315, 214, 250);
            bounds.SetAsFirstSibling();
            var painting = Find<RawImage>(root, "PaintingImage");
            painting.transform.SetParent(bounds, false);
            painting.raycastTarget = false;
            var fitter = painting.GetComponent<AspectRatioFitter>();
            if (!fitter) fitter = painting.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 820f / 1060f;

            decor.SetSiblingIndex(1);
            var background = EvaluatePic("EvaluateBackground", decor, "evaluate-background", 0, 0, 720, 900);
            background.preserveAspect = true;
            background.raycastTarget = false;
            Label("ScoreCaption", decor, "내가 주는 점수", 351, 320, 189, 25, 19);
            Pic("ScoreStar", decor, "icon-star", 351, 355, 27, 27).color = Accent;
            Label("ScoreMaximum", decor, "/ " + UI_MorningReview.MaximumScore, 504, 354, 59, 36, 19, Muted,
                TextAlignmentOptions.MidlineRight);
            Label("ScoreMin", decor, "0점", 351, 443, 50, 20, 14, Muted);
            Label("ScoreMax", decor, UI_MorningReview.MaximumScore + "점", 513, 443, 50, 20, 14, Muted,
                TextAlignmentOptions.MidlineRight);
            Label("CommentCaption", decor, "한 줄 감상", 351, 463, 189, 21, 19);
            Label("CommentCountLabel", decor, "0 / 60", 482, 554, 81, 18, 14, Muted,
                TextAlignmentOptions.MidlineRight);
            var help = Label("ReviewHelp", decor, "다른 그림은 전시장에서 선택해 주세요.", 351, 610, 212, 16, 12,
                Muted, TextAlignmentOptions.Center);
            help.gameObject.SetActive(false);
            Label("CloseHint", decor, "ESC 닫기", 101, 589, 200, 16, 13, Muted, TextAlignmentOptions.Center);

            var score = Find<TextMeshProUGUI>(root, "ScoreLabel");
            Position(score.rectTransform, panel, 382, 347, 119, 47);
            TextStyle(score, 33, Accent);
            var slider = Find<Slider>(root, "ScoreSlider");
            slider.maxValue = UI_MorningReview.MaximumScore;
            Position(slider.GetComponent<RectTransform>(), panel, 351, 394, 212, 48);
            // 얇은 선/손잡이뿐 아니라 48px 트랙 전체에서 클릭과 드래그를 받는다.
            var hitArea = slider.GetComponent<Image>();
            if (!hitArea) hitArea = slider.gameObject.AddComponent<Image>();
            hitArea.sprite = null; hitArea.color = Color.clear; hitArea.raycastTarget = true;
            var sliderBg = slider.transform.Find("Background").GetComponent<Image>();
            StyleEvaluateImage(sliderBg, "evaluate-slider-background", Color.white);
            Stretch(sliderBg.rectTransform, 0, 0, 0, 0);
            var fill = slider.fillRect.GetComponent<Image>();
            StyleEvaluateImage(fill, "evaluate-slider-progress", Color.white);
            var fillArea = slider.fillRect.parent as RectTransform;
            Stretch(fillArea, 12, 0, 12, 0);
            var handleArea = slider.handleRect.parent as RectTransform;
            Stretch(handleArea, 12, 0, 12, 0);
            var handle = slider.handleRect.GetComponent<Image>();
            StyleEvaluateImage(handle, "evaluate-slider-button", Color.white, true);
            slider.handleRect.sizeDelta = new Vector2(44, 44);
            slider.targetGraphic = handle;

            var input = Find<TMP_InputField>(root, "CommentInput");
            Position(input.GetComponent<RectTransform>(), panel, 351, 486, 212, 67);
            StyleEvaluateImage(input.GetComponent<Image>(), "evaluate-input", Color.white, true);
            Stretch(input.textViewport, 14, 9, 14, 9);
            input.characterLimit = 60;
            // 한줄평을 화면에서 줄바꿈 표시한다. Enter는 기존처럼 입력을 확정한다.
            input.lineType = TMP_InputField.LineType.MultiLineSubmit;
            input.richText = false;
            TextStyle(input.textComponent, 17, Ink, TextAlignmentOptions.TopLeft);
            input.textComponent.richText = false;
            var placeholder = input.placeholder as TMP_Text;
            TextStyle(placeholder, 15, Muted, TextAlignmentOptions.TopLeft);
            placeholder.text = "어떤 부분이 마음에 들었나요?";
            input.pointSize = 17;
            input.caretColor = Ink; input.customCaretColor = true;
            input.selectionColor = new Color(.74f,.48f,.27f,.3f);
            var button = Find<Button>(root, "SubmitButton");
            Position(button.GetComponent<RectTransform>(), panel, 351, 572, 212, 34);
            StyleImage(button.GetComponent<Image>(), "button-primary", Color.white, true);
            var colors = button.colors;
            colors.highlightedColor = new Color(1f,.92f,.75f); colors.pressedColor = new Color(.78f,.68f,.54f);
            colors.selectedColor = colors.highlightedColor; colors.disabledColor = new Color(.6f,.6f,.6f,.6f);
            button.colors = colors;
            TextStyle(Find<TextMeshProUGUI>(root, "SubmitLabel"), 19, InGameHudArtBuilder.Hex("fff4dc"), TextAlignmentOptions.Center);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = LayerMask.NameToLayer("UI");
            root.SetActive(true);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    internal static T Find<T>(GameObject root, string name) where T : Component =>
        root.GetComponentsInChildren<T>(true).Single(t => t.name == name);
    private static void Position(RectTransform rect, Transform parent, float x, float y, float w, float h)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x,-y); rect.sizeDelta = new Vector2(w,h);
    }
    private static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left,bottom); rect.offsetMax = new Vector2(-right,-top);
    }
    private static void StyleImage(Image image, string sprite, Color color, bool raycast = false)
    {
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(InGameHudArtBuilder.TextureFolder + sprite + ".png");
        if (!image.sprite) throw new InvalidOperationException("평가 화면 스프라이트가 없습니다: " + sprite);
        image.type = image.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color; image.raycastTarget = raycast;
    }
    private static void StyleEvaluateImage(Image image, string sprite, Color color, bool raycast = false)
    {
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(EvaluateTextureFolder + sprite + ".png");
        if (!image.sprite) throw new InvalidOperationException("평가 전용 스프라이트가 없습니다: " + sprite);
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
        image.color = color;
        image.raycastTarget = raycast;
    }
    private static Image EvaluatePic(string name, Transform parent, string sprite, float x, float y, float w, float h)
    {
        var rect = InGameHudArtBuilder.Rect(name, parent, x, y, w, h);
        var image = rect.gameObject.AddComponent<Image>();
        StyleEvaluateImage(image, sprite, Color.white);
        return image;
    }
    private static Image Pic(string name, Transform parent, string sprite, float x, float y, float w, float h) =>
        InGameHudArtBuilder.Pic(name, parent, sprite, x,y,w,h);
    private static TMP_Text Label(string name, Transform parent, string text, float x, float y, float w, float h,
        float size, Color? color = null, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        var label = InGameHudArtBuilder.Label(name,parent,text,x,y,w,h,size);
        TextStyle(label,size,color ?? Ink,alignment); return label;
    }
    private static void TextStyle(TMP_Text label, float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        UIFonts.TryApplyDefault(label);
        label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        label.fontSharedMaterial = label.font.material;
        label.fontStyle = size >= 27 ? FontStyles.Bold : FontStyles.Normal;
        label.fontSize = size; label.color = color; label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.Normal; label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false; label.enableAutoSizing = false;
    }
}
#endif
