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
    private static readonly Color Ink = InGameHudArtBuilder.Hex("443525");
    private static readonly Color Muted = InGameHudArtBuilder.Hex("78664e");
    private static readonly Color Accent = InGameHudArtBuilder.Hex("a5573d");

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
            panel.sizeDelta = new Vector2(1120, 760);
            StyleImage(panel.GetComponent<Image>(), "wood-frame", Color.white, true);
            root.transform.Find("Dim").GetComponent<Image>().color = new Color(.12f, .16f, .12f, .64f);

            // 이 도구의 장식만 갱신하고 기존 입력 부품과 참조는 유지한다.
            var old = panel.Find("ReviewDecor");
            if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var decor = InGameHudArtBuilder.Rect("ReviewDecor", panel, 0, 0, 1120, 760);
            decor.SetAsFirstSibling();
            Pic("ReviewPaper", decor, "paper-frame", 22, 22, 1076, 716);
            Label("ReviewEyebrow", decor, "아침의 전시회  /  오늘의 주제", 52, 35, 500, 30, 22);
            var underline = Pic("PaintUnderline", decor, "paint-orange", 52, 67, 150, 6);
            underline.preserveAspect = false; underline.color = new Color(1,1,1,.65f);
            Pic("ReviewBrush", decor, "icon-brush", 992, 40, 32, 32).color = Accent;
            Pic("ReviewPencil", decor, "icon-pen", 1030, 40, 32, 32).color = Muted;
            Pic("ArtworkMat", decor, "inset", 52, 176, 450, 548).color = InGameHudArtBuilder.Hex("ded2b4");
            Pic("FormPaper", decor, "paper-frame", 526, 176, 542, 548);
            Label("ScoreCaption", decor, "내가 주는 점수", 556, 194, 290, 36, 28);
            Pic("ScoreStar", decor, "icon-star", 556, 242, 32, 32).color = Accent;
            Label("ScoreMaximum", decor, "/ " + UI_MorningReview.MaximumScore, 756, 240, 110, 50, 27, Muted);
            Label("ScoreMin", decor, "0점", 556, 350, 75, 32, 20, Muted);
            Label("ScoreMax", decor, UI_MorningReview.MaximumScore + "점", 970, 350, 70, 32, 20, Muted, TextAlignmentOptions.MidlineRight);
            Label("CommentCaption", decor, "한 줄 감상", 556, 387, 310, 36, 28);
            Label("CommentCountLabel", decor, "0 / 60", 914, 547, 124, 26, 20, Muted, TextAlignmentOptions.MidlineRight);
            Label("ReviewHelp", decor, "다른 그림은 전시장에서 선택해 주세요.", 556, 678, 482, 30, 20, Muted);
            Label("CloseHint", decor, "ESC 닫기 · 등록 전 변경은 저장되지 않아요", 68, 684, 418, 28, 17, Muted, TextAlignmentOptions.Center);

            var title = Find<TextMeshProUGUI>(root, "TitleLabel");
            Position(title.rectTransform, panel, 52, 78, 1016, 82);
            TextStyle(title, 36, Ink); title.enableAutoSizing = true; title.fontSizeMin = 24; title.fontSizeMax = 36;
            var progress = Find<TextMeshProUGUI>(root, "ProgressLabel");
            Position(progress.rectTransform, panel, 70, 648, 414, 32);
            TextStyle(progress, 24, Ink, TextAlignmentOptions.Center);
            var anonymity = Find<TextMeshProUGUI>(root, "AnonymityLabel");
            Position(anonymity.rectTransform, panel, 556, 579, 482, 26);
            TextStyle(anonymity, 19, Muted);

            // 별도 경계 안에서만 FitInParent: 가로로 긴 그림도 입력 영역을 침범하지 않는다.
            var bounds = panel.Find("PreviewBounds") as RectTransform;
            if (!bounds) bounds = InGameHudArtBuilder.Rect("PreviewBounds", panel, 70, 194, 414, 448);
            Position(bounds, panel, 70, 194, 414, 448);
            var painting = Find<RawImage>(root, "PaintingImage");
            painting.transform.SetParent(bounds, false);
            painting.raycastTarget = false;
            var fitter = painting.GetComponent<AspectRatioFitter>();
            if (!fitter) fitter = painting.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 820f / 1060f;

            var score = Find<TextMeshProUGUI>(root, "ScoreLabel");
            Position(score.rectTransform, panel, 602, 234, 140, 58);
            TextStyle(score, 44, Accent);
            var slider = Find<Slider>(root, "ScoreSlider");
            slider.maxValue = UI_MorningReview.MaximumScore;
            Position(slider.GetComponent<RectTransform>(), panel, 556, 296, 482, 48);
            // 얇은 선/손잡이뿐 아니라 48px 트랙 전체에서 클릭과 드래그를 받는다.
            var hitArea = slider.GetComponent<Image>();
            if (!hitArea) hitArea = slider.gameObject.AddComponent<Image>();
            StyleImage(hitArea, "rounded-white", Color.clear, true);
            var sliderBg = slider.transform.Find("Background").GetComponent<Image>();
            StyleImage(sliderBg, "rounded-white", InGameHudArtBuilder.Hex("c8b997"));
            Stretch(sliderBg.rectTransform, 0, 19, 0, 19);
            var fill = slider.fillRect.GetComponent<Image>();
            StyleImage(fill, "rounded-white", Accent);
            var fillArea = slider.fillRect.parent as RectTransform;
            Stretch(fillArea, 14, 19, 14, 19);
            var handleArea = slider.handleRect.parent as RectTransform;
            Stretch(handleArea, 14, 8, 14, 8);
            var handle = slider.handleRect.GetComponent<Image>();
            StyleImage(handle, "paint-orange", Color.white, true);
            slider.handleRect.sizeDelta = new Vector2(32, 0);
            slider.targetGraphic = handle;

            var input = Find<TMP_InputField>(root, "CommentInput");
            Position(input.GetComponent<RectTransform>(), panel, 556, 433, 482, 112);
            StyleImage(input.GetComponent<Image>(), "inset", InGameHudArtBuilder.Hex("fff8e9"), true);
            Stretch(input.textViewport, 16, 10, 16, 10);
            input.characterLimit = 60;
            // 한줄평을 화면에서 줄바꿈 표시한다. Enter는 기존처럼 입력을 확정한다.
            input.lineType = TMP_InputField.LineType.MultiLineSubmit;
            input.richText = false;
            TextStyle(input.textComponent, 25, Ink, TextAlignmentOptions.TopLeft);
            input.textComponent.richText = false;
            var placeholder = input.placeholder as TMP_Text;
            TextStyle(placeholder, 25, Muted, TextAlignmentOptions.TopLeft);
            placeholder.text = "어떤 부분이 마음에 들었나요?";
            input.pointSize = 25;
            input.caretColor = Ink; input.customCaretColor = true;
            input.selectionColor = new Color(.74f,.48f,.27f,.3f);
            var button = Find<Button>(root, "SubmitButton");
            Position(button.GetComponent<RectTransform>(), panel, 556, 612, 482, 48);
            StyleImage(button.GetComponent<Image>(), "button-primary", Color.white, true);
            var colors = button.colors;
            colors.highlightedColor = new Color(1f,.92f,.75f); colors.pressedColor = new Color(.78f,.68f,.54f);
            colors.selectedColor = colors.highlightedColor; colors.disabledColor = new Color(.6f,.6f,.6f,.6f);
            button.colors = colors;
            TextStyle(Find<TextMeshProUGUI>(root, "SubmitLabel"), 27, InGameHudArtBuilder.Hex("fff4dc"), TextAlignmentOptions.Center);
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
