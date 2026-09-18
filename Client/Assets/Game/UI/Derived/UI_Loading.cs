using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_Loading : UISystem
{
    private const string BackgroundResource = "Art/UI/Extra/loading-background";
    private const string PaintResource = "Art/UI/Extra/loading-paint";
    private const string BrushResource = "Art/UI/Extra/loading-brush";

    [SerializeField] private Sprite _dayBackdrop;
    [SerializeField] private Sprite _nightBackdrop;
    [SerializeField] private Sprite _progressBoardSprite;

    private static readonly Vector2 ArtworkSize = new Vector2(720f, 960f);
    // loading-background 원본(1086x1448)에서 종이가 차지하는 약 x=152~934,
    // y=249~952 영역을 720x960 표시 크기로 환산한 값입니다.
    private static readonly Vector2 PaperCenter = new Vector2(0f, 82f);
    private static readonly Vector2 PaperSize = new Vector2(519f, 466f);
    private static readonly Vector2 PaintSize = new Vector2(349.5f, PaperSize.y);
    private const float ArtworkScale = 1.3f;
    private const float BrushVerticalAmplitude = 64f;
    private const float BrushVerticalSpeed = 5f;

    private RectTransform _paintMask;
    private RectTransform _brush;
    private TextMeshProUGUI _progressLabel;
    private float _progress;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        DisableLegacyChildren();
        BuildPresentation();
        SetProgress(0f);
    }

    private void Update()
    {
        if (_brush == null)
        {
            return;
        }

        float bob = Mathf.Sin(Time.unscaledTime * BrushVerticalSpeed);
        _brush.anchoredPosition = new Vector2(
            Mathf.Lerp(-PaintSize.x * 0.5f, PaintSize.x * 0.5f, _progress),
            PaperCenter.y + bob * BrushVerticalAmplitude);
        _brush.localRotation = Quaternion.Euler(0f, 0f, -12f + bob * 8f);
    }

    public void SetProgress(float progress)
    {
        _progress = Mathf.Clamp01(progress);
        if (_paintMask == null)
        {
            return;
        }

        _paintMask.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Horizontal,
            PaintSize.x * _progress);
        if (_progressLabel != null)
        {
            _progressLabel.text = $"로딩 중... {_progress * 100f:0}%";
        }
    }

    private void BuildPresentation()
    {
        Texture2D backgroundTexture = LoadTexture(BackgroundResource);
        Texture2D paintTexture = LoadTexture(PaintResource);
        Texture2D brushTexture = LoadTexture(BrushResource);

        Sprite backdropSprite;
        bool useNightBackdrop;
        if (_dayBackdrop == null)
        {
            backdropSprite = _nightBackdrop;
            useNightBackdrop = true;
        }
        else if (_nightBackdrop == null)
        {
            backdropSprite = _dayBackdrop;
            useNightBackdrop = false;
        }
        else
        {
            useNightBackdrop = UnityEngine.Random.value < 0.5f;
            backdropSprite = useNightBackdrop ? _nightBackdrop : _dayBackdrop;
        }
        if (backdropSprite == null)
        {
            throw new InvalidOperationException(
                "로딩 화면에 메인 화면 배경 스프라이트가 연결되지 않았습니다.");
        }

        Image backdrop = CreateRect(
            "MainPageBackdrop", transform, Vector2.zero, new Vector2(1920f, 1080f))
            .gameObject.AddComponent<Image>();
        backdrop.sprite = backdropSprite;
        backdrop.type = Image.Type.Simple;
        backdrop.preserveAspect = false;
        backdrop.raycastTarget = false;
        AspectRatioFitter fitter = backdrop.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = backdropSprite.rect.width / backdropSprite.rect.height;

        Image veil = CreateRect("BackdropVeil", transform, Vector2.zero, Vector2.zero)
            .gameObject.AddComponent<Image>();
        Stretch(veil.rectTransform);
        veil.color = new Color(0.72f, 0.72f, 0.72f, 0.3f);
        veil.raycastTarget = false;

        RectTransform artwork = CreateRect("LoadingArtwork", transform, Vector2.zero, ArtworkSize);
        artwork.localScale = Vector3.one * ArtworkScale;
        RawImage background = artwork.gameObject.AddComponent<RawImage>();
        background.texture = backgroundTexture;
        background.raycastTarget = false;

        _paintMask = CreateRect(
            "PaintReveal",
            artwork,
            PaperCenter + new Vector2(-PaintSize.x * 0.5f, 0f),
            new Vector2(0f, PaintSize.y));
        _paintMask.pivot = new Vector2(0f, 0.5f);
        _paintMask.gameObject.AddComponent<RectMask2D>();

        RectTransform paintRect = CreateRect(
            "LoadingPaint",
            _paintMask,
            Vector2.zero,
            PaintSize);
        paintRect.anchorMin = paintRect.anchorMax = new Vector2(0f, 0.5f);
        paintRect.pivot = new Vector2(0f, 0.5f);
        RawImage paint = paintRect.gameObject.AddComponent<RawImage>();
        paint.texture = paintTexture;
        paint.raycastTarget = false;

        _brush = CreateRect("LoadingBrush", artwork, PaperCenter, new Vector2(92f, 92f));
        _brush.pivot = new Vector2(0.18f, 0.18f);
        RawImage brush = _brush.gameObject.AddComponent<RawImage>();
        brush.texture = brushTexture;
        brush.color = new Color32(105, 63, 38, 255);
        brush.raycastTarget = false;

        BuildProgressBoard(useNightBackdrop);
    }

    private void BuildProgressBoard(bool useNightBackdrop)
    {
        if (_progressBoardSprite == null)
        {
            throw new InvalidOperationException(
                "로딩 상태를 표시할 메인 화면 나무 판자 스프라이트가 연결되지 않았습니다.");
        }

        RectTransform boardRect = CreateRect(
            "LoadingProgressBoard", transform, new Vector2(0f, -400f), new Vector2(560f, 187f));
        Image board = boardRect.gameObject.AddComponent<Image>();
        board.sprite = _progressBoardSprite;
        board.type = Image.Type.Simple;
        board.preserveAspect = true;
        board.color = useNightBackdrop
            ? new Color32(167, 163, 180, 255)
            : Color.white;
        board.raycastTarget = false;

        RectTransform labelRect = CreateRect(
            "LoadingProgressLabel", boardRect, new Vector2(0f, 4f), new Vector2(430f, 74f));
        _progressLabel = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
        UIFonts.TryApplyDefault(_progressLabel);
        _progressLabel.alignment = TextAlignmentOptions.Center;
        _progressLabel.fontSize = 42f;
        _progressLabel.fontStyle = FontStyles.Bold;
        _progressLabel.color = new Color32(55, 30, 17, 255);
        _progressLabel.raycastTarget = false;
    }

    private void DisableLegacyChildren()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            transform.GetChild(i).gameObject.SetActive(false);
        }
    }

    private static Texture2D LoadTexture(string resourcePath)
    {
        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture == null)
        {
            throw new InvalidOperationException(
                $"로딩 화면 텍스처를 찾을 수 없습니다: {resourcePath}");
        }

        return texture;
    }

    private static RectTransform CreateRect(
        string name,
        Transform parent,
        Vector2 position,
        Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform))
            .GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

}
