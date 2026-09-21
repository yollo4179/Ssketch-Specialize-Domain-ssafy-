using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 그리기 도구 프리팹을 기존 UIRoot의 FixedRoot에 연결하고 CanvasPainter 상태를 표시한다.
/// 오른쪽 패널은 실제 그림 면의 오른쪽 여백에 맞춰 균일 축소하며, 상태 자체는 CanvasPainter가 계속 소유한다.
/// </summary>
[RequireComponent(typeof(CanvasPainter))]
public sealed class DrawingHud : MonoBehaviour
{
    private const string PrefabResourcePath = "Drawing/PF_InGameDrawingPanel";

    /// <summary>화면 슬롯 순서(빨·주·노·초 / 파·보·흰·검)가 가리키는 DrawingConfig 팔레트 인덱스.
    /// 네트워크와 숫자키(1=검정)는 인덱스를 그대로 쓰므로 화면 순서만 여기서 바꾼다.</summary>
    private static readonly int[] SlotPaletteIndices = { 1, 2, 3, 4, 5, 6, 7, 0 };

    private const float PanelGap = 18f;
    private const float PanelMargin = 18f;
    private const float VerticalMargin = 24f;
    private const float MinPanelScale = 0.5f;
    private const float MaxPanelScale = 1f;
    private const float SelectedSwatchScale = 1.08f;
    private const float BrushCursorMinSize = 96f;
    private const float BrushCursorMaxSize = 96f;
    private const float EraserCursorSize = 96f;

    private CanvasPainter _painter;
    private GameObject _hud;
    private GameObject _fallbackCanvasRoot;
    private Canvas _canvas;
    private RectTransform _rootRect;
    private RectTransform _panelRect;
    private RectTransform _previewRect;
    private RawImage _previewImage;
    private Slider _widthSlider;
    private Button _undoButton;
    private Graphic[] _undoContents;
    private TextMeshProUGUI _topicLabel;
    private TextMeshProUGUI _widthPercent;
    private GameObject _brushTypeTag;
    private TextMeshProUGUI _brushTypeLabel;
    private RectTransform _cursor;
    private Image _cursorImage;
    private Sprite _brushCursorSprite;
    private Sprite _eraserCursorSprite;
    private RectTransform[] _swatches;
    private GameObject[] _swatchSelections;
    private ToolView _brushView;
    private ToolView _eraserView;
    private bool _syncingSlider;
    private bool _systemCursorHidden;

    /// <summary>붓·지우개 버튼 하나의 선택 표시 묶음입니다.</summary>
    private struct ToolView
    {
        public GameObject BaseNormal;
        public GameObject BaseSelected;
        public GameObject Ring;

        public void SetSelected(bool selected)
        {
            BaseNormal.SetActive(!selected);
            BaseSelected.SetActive(selected);
            Ring.SetActive(selected);
        }
    }

    private void Awake() => _painter = GetComponent<CanvasPainter>();

    public void Show()
    {
        if (_hud == null) BuildHud();
        if (_hud == null) return;
        _hud.SetActive(true);
        RenderState();
        FitCanvasPreview();
        FitPanel();
    }

    public void Hide()
    {
        if (_hud != null) _hud.SetActive(false);
        RestoreSystemCursor();
    }

    /// <summary>
    /// 월드 캔버스와 같은 화면 위치에 그림 원본 텍스처를 UI로 표시한다. RawImage는 조명을
    /// 받지 않으며 raycast를 막지 않으므로 기존 월드 평면 기반 그리기 입력은 그대로 유지된다.
    /// </summary>
    private void BuildCanvasPreview()
    {
        GameObject preview = new GameObject("CanvasPreview", typeof(RectTransform), typeof(RawImage));
        preview.transform.SetParent(_rootRect, false);
        preview.transform.SetAsFirstSibling();
        preview.layer = _hud.layer;

        _previewRect = preview.GetComponent<RectTransform>();
        _previewRect.anchorMin = new Vector2(0.5f, 0.5f);
        _previewRect.anchorMax = new Vector2(0.5f, 0.5f);
        _previewRect.pivot = new Vector2(0.5f, 0.5f);

        _previewImage = preview.GetComponent<RawImage>();
        _previewImage.raycastTarget = false;
        _previewImage.color = Color.white;
        _previewImage.texture = _painter != null ? _painter.PreviewTexture : null;
    }

    private void BuildHud()
    {
        GameObject prefab = Resources.Load<GameObject>(PrefabResourcePath);
        if (prefab == null)
        {
            Debug.LogError("[DrawingHud] Resources에서 그림 도구 프리팹을 찾지 못했습니다: " +
                PrefabResourcePath, this);
            enabled = false;
            return;
        }

        Transform parent = ResolveUiParent();
        _hud = Instantiate(prefab, parent, false);
        _hud.name = "DrawingHud";
        _rootRect = _hud.GetComponent<RectTransform>();
        Stretch(_rootRect);
        _canvas = _hud.GetComponentInParent<Canvas>();

        BuildCanvasPreview();

        _panelRect = Find<RectTransform>("RightPanel");
        _topicLabel = Find<TextMeshProUGUI>("TopicLabel");
        _widthPercent = Find<TextMeshProUGUI>("WidthPercentLabel");
        _widthSlider = Find<Slider>("WidthSlider");
        _undoButton = Find<Button>("UndoButton");
        _undoContents = new Graphic[] { Find<Image>("UndoIcon"), Find<TextMeshProUGUI>("UndoLabel") };
        _brushTypeTag = FindTransform("BrushTypeTag").gameObject;
        _brushTypeLabel = Find<TextMeshProUGUI>("BrushTypeLabel");
        _cursor = Find<RectTransform>("BrushCursor");
        _cursorImage = Find<Image>("BrushCursor");
        _brushCursorSprite = Find<Image>("BrushIcon").sprite;
        _eraserCursorSprite = Find<Image>("EraserIcon").sprite;
        Outline cursorOutline = _cursor.GetComponent<Outline>();
        if (cursorOutline != null) cursorOutline.enabled = false;

        _swatches = new RectTransform[SlotPaletteIndices.Length];
        _swatchSelections = new GameObject[SlotPaletteIndices.Length];
        for (int slot = 0; slot < _swatches.Length; slot++)
        {
            int paletteIndex = SlotPaletteIndices[slot];
            _swatches[slot] = Find<RectTransform>("Swatch_" + slot);
            _swatches[slot].GetComponent<Button>().onClick.AddListener(() => _painter.SelectColor(paletteIndex));
            _swatchSelections[slot] = FindTransform("SwatchSelected_" + slot).gameObject;
        }

        _brushView = FindToolView("Brush");
        _eraserView = FindToolView("Eraser");
        Find<Button>("BrushButton").onClick.AddListener(OnBrushClicked);
        Find<Button>("EraserButton").onClick.AddListener(OnEraserClicked);
        _undoButton.onClick.AddListener(_painter.UndoLastStroke);
        _widthSlider.onValueChanged.AddListener(SetWidth);
        ApplyFonts();
        _hud.SetActive(false);
    }

    private ToolView FindToolView(string prefix) => new ToolView
    {
        BaseNormal = FindTransform(prefix + "BaseNormal").gameObject,
        BaseSelected = FindTransform(prefix + "BaseSelected").gameObject,
        Ring = FindTransform(prefix + "Selected").gameObject,
    };

    private Transform ResolveUiParent()
    {
        UIRoot uiRoot = FindFirstObjectByType<UIRoot>();
        if (uiRoot != null && uiRoot.FixedRoot != null) return uiRoot.FixedRoot;

        _fallbackCanvasRoot = new GameObject("DrawingHudFallbackCanvas", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        if (gameObject.scene.IsValid())
            SceneManager.MoveGameObjectToScene(_fallbackCanvasRoot, gameObject.scene);
        Canvas canvas = _fallbackCanvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = _fallbackCanvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0) _fallbackCanvasRoot.layer = uiLayer;
        return _fallbackCanvasRoot.transform;
    }

    private void Update()
    {
        if (_painter == null) return;
        if (!_painter.IsEditing)
        {
            Hide();
            return;
        }

        if (_hud == null) Show();
        if (_hud == null) return;
        if (!_hud.activeSelf) _hud.SetActive(true);
        RenderState();
        RenderCursor();
    }

    // 고정 시점 카메라는 LateUpdate에서 자리를 잡으므로 그 뒤의 그림 면 위치로 맞춘다.
    private void LateUpdate()
    {
        if (_hud == null || !_hud.activeSelf) return;
        FitCanvasPreview();
        FitPanel();
    }

    /// <summary>고정 시점 카메라가 이동한 뒤 월드 그림 면의 화면 사각형에 UI 미리보기를 맞춘다.</summary>
    private void FitCanvasPreview()
    {
        if (_previewRect == null || _previewImage == null || _rootRect == null || _painter == null)
            return;

        Texture texture = _painter.PreviewTexture;
        if (texture == null || !_painter.TryGetSurfaceScreenRect(out Rect surface) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rootRect, surface.min, UiCamera, out Vector2 localMin) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rootRect, surface.max, UiCamera, out Vector2 localMax))
        {
            _previewRect.gameObject.SetActive(false);
            return;
        }

        _previewImage.texture = texture;
        _previewRect.anchoredPosition = (localMin + localMax) * 0.5f;
        _previewRect.sizeDelta = new Vector2(
            Mathf.Abs(localMax.x - localMin.x),
            Mathf.Abs(localMax.y - localMin.y));
        _previewRect.gameObject.SetActive(true);
    }

    public bool ContainsScreenPoint(Vector2 point)
    {
        if (!isActiveAndEnabled || _painter == null || !_painter.IsEditing || _hud == null)
            return false;
        return RectTransformUtility.RectangleContainsScreenPoint(_panelRect, point, UiCamera);
    }

    private Camera UiCamera => _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay
        ? _canvas.worldCamera : null;

    /// <summary>
    /// 패널을 그림 면 오른쪽 끝과 화면 오른쪽 끝 사이에 들어가도록 균일 축소한다.
    /// 그림 면이 화면 밖에 걸쳐 있으면(시점 전환 중) 이전 배율을 유지한다.
    /// </summary>
    private void FitPanel()
    {
        if (_panelRect == null || _rootRect == null) return;
        if (!_painter.TryGetSurfaceScreenRect(out Rect surface)) return;
        if (surface.xMin < 0f || surface.xMax > Screen.width || surface.width <= 0f) return;

        Vector2 surfaceRight = new Vector2(surface.xMax, surface.center.y);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rootRect, surfaceRight, UiCamera, out Vector2 local)) return;

        Rect root = _rootRect.rect;
        Vector2 size = _panelRect.sizeDelta;
        float availableWidth = root.xMax - PanelMargin - (local.x + PanelGap);
        float availableHeight = root.height - VerticalMargin * 2f;
        float scale = Mathf.Min(availableWidth / size.x, availableHeight / size.y);
        scale = Mathf.Clamp(scale, MinPanelScale, MaxPanelScale);
        _panelRect.localScale = new Vector3(scale, scale, 1f);
        _panelRect.anchoredPosition = new Vector2(-PanelMargin, 0f);
    }

    private void RenderState()
    {
        PhaseController phase = PhaseController.Current;
        _topicLabel.text = phase != null && !string.IsNullOrEmpty(phase.CurrentPrompt)
            ? phase.CurrentPrompt : "오늘의 그림";

        float width = _painter.StrokeWidthNormalized;
        _syncingSlider = true;
        _widthSlider.SetValueWithoutNotify(width);
        _syncingSlider = false;
        _widthPercent.text = Mathf.RoundToInt(width * 100f) + "%";

        for (int slot = 0; slot < _swatches.Length; slot++)
        {
            bool selected = !_painter.EraserActive && _painter.SelectedColorIndex == SlotPaletteIndices[slot];
            _swatchSelections[slot].SetActive(selected);
            float scale = selected ? SelectedSwatchScale : 1f;
            _swatches[slot].localScale = new Vector3(scale, scale, 1f);
        }

        _brushView.SetSelected(!_painter.EraserActive);
        _eraserView.SetSelected(_painter.EraserActive);
        RenderBrushType();

        bool canUndo = _painter.CanUndo;
        _undoButton.interactable = canUndo;
        foreach (Graphic graphic in _undoContents)
        {
            Color color = graphic.color;
            color.a = canUndo ? 1f : 0.45f;
            graphic.color = color;
        }
    }

    /// <summary>기본 붓이 아닐 때만 붓 아래 꼬리표로 종류를 보여 준다(B 키 순환과 같은 상태).</summary>
    private void RenderBrushType()
    {
        string label;
        switch (_painter.Brush)
        {
            case eBrushType.Spray: label = "스프레이"; break;
            case eBrushType.SteadyPen: label = "스테디 펜"; break;
            default: label = null; break;
        }

        bool visible = label != null && !_painter.EraserActive;
        _brushTypeTag.SetActive(visible);
        if (visible) _brushTypeLabel.text = label;
    }

    private void RenderCursor()
    {
        if (_cursor == null || _cursorImage == null || _rootRect == null) return;
        bool visible = _painter.TryGetBrushScreenPoint(out Vector2 screenPoint) &&
            !ContainsScreenPoint(screenPoint);
        _cursor.gameObject.SetActive(visible);
        if (!visible)
        {
            RestoreSystemCursor();
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rootRect, screenPoint, UiCamera, out Vector2 localPoint))
        {
            _cursor.gameObject.SetActive(false);
            RestoreSystemCursor();
            return;
        }

        SetSystemCursorHidden(true);
        bool eraser = _painter.EraserActive;
        _cursor.anchoredPosition = localPoint;
        _cursor.pivot = eraser ? new Vector2(0.3f, 0.32f) : new Vector2(0.78f, 0.8f);
        _cursor.localScale = eraser ? new Vector3(1f, -1f, 1f) : new Vector3(-1f, 1f, 1f);

        float size = eraser
            ? EraserCursorSize
            : Mathf.Lerp(BrushCursorMinSize, BrushCursorMaxSize, _painter.StrokeWidthNormalized);
        _cursor.sizeDelta = new Vector2(size, size);
        _cursorImage.sprite = eraser ? _eraserCursorSprite : _brushCursorSprite;
        _cursorImage.preserveAspect = true;
        _cursorImage.color = Color.white;
    }

    /// <summary>그림 면 위에서는 UI 붓만 보이고, 도구 패널과 바깥에서는 OS 커서를 다시 보인다.</summary>
    private void SetSystemCursorHidden(bool hidden)
    {
        if (hidden)
        {
            Cursor.visible = false;
            _systemCursorHidden = true;
        }
        else
        {
            RestoreSystemCursor();
        }
    }

    private void RestoreSystemCursor()
    {
        if (!_systemCursorHidden) return;
        Cursor.visible = true;
        _systemCursorHidden = false;
    }

    /// <summary>지우개 중이면 붓으로 돌아가고, 이미 붓이면 다음 붓 종류로 넘긴다(B 키와 같음).</summary>
    private void OnBrushClicked()
    {
        if (_painter.EraserActive) _painter.EraserActive = false;
        else _painter.CycleBrush();
    }

    private void OnEraserClicked() => _painter.EraserActive = true;

    private void SetWidth(float value)
    {
        if (!_syncingSlider) _painter.StrokeWidthNormalized = value;
    }

    private void ApplyFonts()
    {
        foreach (TextMeshProUGUI label in _hud.GetComponentsInChildren<TextMeshProUGUI>(true))
            RoomBrowserFonts.TryApply(label);
    }

    private T Find<T>(string objectName) where T : Component
    {
        Transform target = FindTransform(objectName);
        T component = target.GetComponent<T>();
        if (component == null)
            throw new MissingComponentException(objectName + "에 " + typeof(T).Name + " 컴포넌트가 없습니다.");
        return component;
    }

    private Transform FindTransform(string objectName)
    {
        foreach (Transform child in _hud.GetComponentsInChildren<Transform>(true))
            if (child.name == objectName) return child;
        throw new MissingReferenceException("그림 도구 프리팹 자식을 찾지 못했습니다: " + objectName);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void OnDestroy()
    {
        RestoreSystemCursor();
        if (_hud != null)
        {
            if (Application.isPlaying) Destroy(_hud);
            else DestroyImmediate(_hud);
        }
        if (_fallbackCanvasRoot != null)
        {
            if (Application.isPlaying) Destroy(_fallbackCanvasRoot);
            else DestroyImmediate(_fallbackCanvasRoot);
        }
    }
}
