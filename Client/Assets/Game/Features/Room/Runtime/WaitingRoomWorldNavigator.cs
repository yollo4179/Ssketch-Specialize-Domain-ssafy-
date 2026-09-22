using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 대기방 발판 위에서 카메라를 수평으로 바라보고, 로컬 플레이어가 발판에 들어오면
/// 원본 크기를 유지한 채 알파만 부드럽게 숨기는 월드 공간 안내판입니다.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class WaitingRoomWorldNavigator : MonoBehaviour
{
    private const string VisualName = "WorldNavigatorVisual";
    private const string ReadyTexturePath = "Art/UI/World/UI_World_Ready_Zone";
    private const string CharacterChangeTexturePath =
        "Art/UI/World/UI_World_Character_Change";
    private const string GlowShaderPath = "Shaders/WaitingRoomWorldNavigatorGlow";
    private const float CenterHeight = 6.26f;
    private const float WorldScale = .0025f;
    private const float FadeOutDuration = .4f;
    private const float FadeInDuration = .4f;
    private static readonly Vector2 TextureSize = new(1245f, 1086f);
    private static readonly Color ReadyGlowColor = new(3f, 1.55f, .2f, 1f);
    private static readonly Color CharacterChangeGlowColor = new(1.45f, .4f, 2.8f, 1f);

    private RectTransform _visual;
    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private RawImage _image;
    private Camera _camera;
    private Func<bool> _shouldHide;
    private string _resourcePath;
    private Material _glowMaterial;

    public CanvasGroup CanvasGroup => _canvasGroup;
    public RawImage Image => _image;

    public static WaitingRoomWorldNavigator AttachToReadyPad(ReadyPad pad)
    {
        if (pad == null) throw new ArgumentNullException(nameof(pad));
        return Attach(
            pad.gameObject,
            ReadyTexturePath,
            ReadyGlowColor,
            () => pad.ContainsLocalPlayer);
    }

    public static WaitingRoomWorldNavigator AttachToSkinChangePad(SkinChangePad pad)
    {
        if (pad == null) throw new ArgumentNullException(nameof(pad));
        return Attach(
            pad.gameObject,
            CharacterChangeTexturePath,
            CharacterChangeGlowColor,
            () => pad.ContainsLocalPlayer);
    }

    private static WaitingRoomWorldNavigator Attach(
        GameObject pad,
        string resourcePath,
        Color glowColor,
        Func<bool> shouldHide)
    {
        WaitingRoomWorldNavigator navigator = pad.GetComponent<WaitingRoomWorldNavigator>();
        if (navigator == null) navigator = pad.AddComponent<WaitingRoomWorldNavigator>();
        navigator.Configure(resourcePath, glowColor, shouldHide);
        return navigator;
    }

    private void Configure(string resourcePath, Color glowColor, Func<bool> shouldHide)
    {
        _resourcePath = resourcePath;
        _shouldHide = shouldHide ?? throw new ArgumentNullException(nameof(shouldHide));
        EnsureVisual();
        ApplyTexture();
        ApplyGlowMaterial(glowColor);
        enabled = true;
    }

    private void EnsureVisual()
    {
        if (_visual != null && _canvas != null && _canvasGroup != null && _image != null)
            return;

        Transform existing = transform.Find(VisualName);
        GameObject visualObject = existing != null && existing.GetComponent<Canvas>() != null
            ? existing.gameObject
            : new GameObject(
                VisualName,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasGroup),
                typeof(CanvasRenderer),
                typeof(RawImage));
        visualObject.layer = gameObject.layer;
        visualObject.transform.SetParent(transform, false);

        _visual = visualObject.GetComponent<RectTransform>();
        _visual.sizeDelta = TextureSize;
        _visual.localScale = Vector3.one * WorldScale;

        _canvas = visualObject.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.WorldSpace;
        _canvas.overrideSorting = true;
        _canvas.sortingOrder = 100;

        _canvasGroup = visualObject.GetComponent<CanvasGroup>();
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;

        _image = visualObject.GetComponent<RawImage>();
        _image.color = Color.white;
        _image.raycastTarget = false;
        _image.uvRect = new Rect(0f, 0f, 1f, 1f);
    }

    private void ApplyTexture()
    {
        Texture2D texture = Resources.Load<Texture2D>(_resourcePath);
        if (texture != null)
        {
            _image.texture = texture;
            return;
        }

        LogPrinter.LogWarning(
            $"[WorldNavigator] 월드 UI 텍스처를 찾지 못했습니다: Resources/{_resourcePath}",
            this);
    }

    private void ApplyGlowMaterial(Color glowColor)
    {
        Shader shader = Resources.Load<Shader>(GlowShaderPath);
        if (shader == null)
        {
            LogPrinter.LogWarning(
                $"[WorldNavigator] 글로우 셰이더를 찾지 못했습니다: Resources/{GlowShaderPath}",
                this);
            return;
        }

        if (_glowMaterial == null || _glowMaterial.shader != shader)
        {
            ReleaseGlowMaterial();
            _glowMaterial = new Material(shader)
            {
                name = $"World Navigator Glow ({gameObject.name})",
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        _glowMaterial.SetColor("_GlowColor", glowColor);
        _image.material = _glowMaterial;
    }

    private void LateUpdate()
    {
        if (_visual == null || _canvasGroup == null) return;

        if (_camera == null || !_camera.isActiveAndEnabled)
            _camera = Camera.main;

        _visual.position = transform.position + Vector3.up * CenterHeight;
        if (_camera != null)
        {
            _canvas.worldCamera = _camera;
            FaceCameraHorizontally(_camera.transform.position);
        }

        bool shouldHide = _shouldHide != null && _shouldHide();
        UpdateFade(shouldHide, Time.unscaledDeltaTime);
    }

    private void UpdateFade(bool shouldHide, float unscaledDeltaTime)
    {
        float targetAlpha = shouldHide ? 0f : 1f;
        float duration = shouldHide ? FadeOutDuration : FadeInDuration;
        _canvasGroup.alpha = Mathf.MoveTowards(
            _canvasGroup.alpha,
            targetAlpha,
            unscaledDeltaTime / duration);
    }

    private void FaceCameraHorizontally(Vector3 cameraPosition)
    {
        // Canvas의 앞면이 카메라와 같은 방향을 보도록 카메라 -> 안내판 방향을 사용합니다.
        // 높이 차이는 제거해 Pitch와 Roll이 생기지 않게 합니다.
        Vector3 flatForward = _visual.position - cameraPosition;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude <= .0001f) return;

        _visual.rotation = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
    }

    private void OnDestroy()
    {
        ReleaseGlowMaterial();
    }

    private void ReleaseGlowMaterial()
    {
        if (_glowMaterial == null) return;

        if (Application.isPlaying) Destroy(_glowMaterial);
        else DestroyImmediate(_glowMaterial);
        _glowMaterial = null;
    }
}
