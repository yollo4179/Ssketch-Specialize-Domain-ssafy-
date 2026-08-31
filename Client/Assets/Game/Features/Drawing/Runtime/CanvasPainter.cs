using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 실제 마우스 드로잉 동작입니다. PaintingEasel이 IsPainting을 true로 만든 동안, 숫자키
/// 1~5로 팔레트 색을 고르고 마우스 왼쪽 버튼을 누른 채로 캔버스를 가로지르면 이동 경로를
/// 따라 일정 간격(strokeSpacing)으로 작은 구체를 찍어 하나의 선처럼 보이게 합니다.
///
/// 화면 중앙을 조준점으로 사용합니다(이 프로젝트에는 아직 무기 조준 시스템이 없어
/// Screen 중앙을 직접 씁니다). 팔레트 UI는 이번 슬라이스에서는 만들지 않았습니다 —
/// UIManager 계열 위젯이 생기면 그때 붙입니다.
/// </summary>
public sealed class CanvasPainter : MonoBehaviour
{
    [SerializeField] private Transform _canvas;
    [SerializeField] private float _canvasHalfExtent = 0.48f;

    [SerializeField]
    private Color[] _paletteColors =
    {
        new Color(0.82f, 0.18f, 0.16f),
        new Color(0.95f, 0.82f, 0.28f),
        new Color(0.3f, 0.5f, 0.85f),
        new Color(0.36f, 0.6f, 0.32f),
        new Color(0.95f, 0.95f, 0.92f),
    };

    [SerializeField] private float _stampSize = 0.06f;
    [SerializeField] private float _stampSurfaceOffset = 0.01f;
    [SerializeField] private float _strokeSpacing = 0.025f;

    private static readonly Dictionary<Color, Material> StampMaterialCache = new Dictionary<Color, Material>();

    /// <summary>이젤이 아닌 곳(밤 보강 중인 Painting)에서 붓질을 켤 때 사용합니다.
    /// 이젤 위에서는 PaintingEasel.IsPainting이 그대로 쓰입니다.</summary>
    public bool ExternalPaintingActive { get; set; }

    private PaintingEasel _easel;
    private int _selectedColorIndex;
    private bool _hasStrokeAnchor;
    private Vector3 _lastStrokeLocalPos;

    private void Awake()
    {
        _easel = GetComponent<PaintingEasel>();

        if (_canvas == null)
        {
            Transform pivot = transform.Find("CanvasPivot");
            if (pivot != null)
            {
                _canvas = pivot.Find("Canvas");
            }
        }
    }

    /// <summary>Painting 오브젝트처럼 이젤 계층이 아닌 곳에 붙일 때 캔버스를 직접
    /// 지정합니다. AddComponent 직후의 Awake는 CanvasPivot을 못 찾으므로 필요합니다.</summary>
    public void SetCanvas(Transform canvas)
    {
        _canvas = canvas;
    }

    private void Update()
    {
        if (_canvas == null)
        {
            return;
        }

        bool isActive = (_easel != null && _easel.IsPainting) || ExternalPaintingActive;
        if (!isActive)
        {
            _hasStrokeAnchor = false;
            return;
        }

        HandleColorSelection();

        if (Mouse.current == null)
        {
            return;
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            _hasStrokeAnchor = false;
        }

        if (Mouse.current.leftButton.isPressed)
        {
            if (TryGetCanvasHit(out Vector3 localHit))
            {
                if (!_hasStrokeAnchor)
                {
                    SpawnStampAtLocal(localHit);
                }
                else
                {
                    StampAlongPath(_lastStrokeLocalPos, localHit);
                }

                _lastStrokeLocalPos = localHit;
                _hasStrokeAnchor = true;
            }
            else
            {
                _hasStrokeAnchor = false;
            }
        }
    }

    private void HandleColorSelection()
    {
        if (Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.digit1Key.wasPressedThisFrame) _selectedColorIndex = 0;
        else if (Keyboard.current.digit2Key.wasPressedThisFrame) _selectedColorIndex = 1;
        else if (Keyboard.current.digit3Key.wasPressedThisFrame) _selectedColorIndex = 2;
        else if (Keyboard.current.digit4Key.wasPressedThisFrame) _selectedColorIndex = 3;
        else if (Keyboard.current.digit5Key.wasPressedThisFrame) _selectedColorIndex = 4;

        _selectedColorIndex = Mathf.Clamp(_selectedColorIndex, 0, _paletteColors.Length - 1);
    }

    private bool TryGetCanvasHit(out Vector3 localHit)
    {
        localHit = Vector3.zero;

        Camera activeCamera = Camera.main;
        if (activeCamera == null)
        {
            return false;
        }

        Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Ray ray = activeCamera.ScreenPointToRay(screenCenter);

        Plane canvasPlane = new Plane(_canvas.forward, _canvas.position);
        if (!canvasPlane.Raycast(ray, out float distance) || distance < 0f)
        {
            return false;
        }

        Vector3 worldHit = ray.GetPoint(distance);
        Vector3 local = _canvas.InverseTransformPoint(worldHit);

        if (Mathf.Abs(local.x) > _canvasHalfExtent || Mathf.Abs(local.y) > _canvasHalfExtent)
        {
            return false;
        }

        localHit = local;
        return true;
    }

    private void StampAlongPath(Vector3 fromLocal, Vector3 toLocal)
    {
        float distance = Vector3.Distance(fromLocal, toLocal);
        int steps = Mathf.Max(1, Mathf.CeilToInt(distance / _strokeSpacing));

        for (int i = 1; i <= steps; i++)
        {
            Vector3 localPoint = Vector3.Lerp(fromLocal, toLocal, (float)i / steps);
            SpawnStampAtLocal(localPoint);
        }
    }

    private void SpawnStampAtLocal(Vector3 localPoint)
    {
        Vector3 worldPoint = _canvas.TransformPoint(new Vector3(localPoint.x, localPoint.y, 0f));
        SpawnStamp(worldPoint + _canvas.forward * _stampSurfaceOffset);
    }

    private void SpawnStamp(Vector3 worldPosition)
    {
        GameObject stamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        stamp.name = "PaintStamp";

        Collider stampCollider = stamp.GetComponent<Collider>();
        if (stampCollider != null)
        {
            Destroy(stampCollider);
        }

        Renderer stampRenderer = stamp.GetComponent<Renderer>();
        stampRenderer.sharedMaterial = GetStampMaterial(_selectedColorIndex);
        stampRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        stampRenderer.receiveShadows = false;

        stamp.transform.SetParent(_canvas, true);
        stamp.transform.position = worldPosition;
        stamp.transform.rotation = _canvas.rotation;
        stamp.transform.localScale = Vector3.one * _stampSize;
    }

    private Material GetStampMaterial(int colorIndex)
    {
        Color color = _paletteColors[Mathf.Clamp(colorIndex, 0, _paletteColors.Length - 1)];

        if (StampMaterialCache.TryGetValue(color, out Material cached) && cached != null)
        {
            return cached;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material material = new Material(shader) { name = "PaintStamp_" + colorIndex };
        material.SetColor("_BaseColor", color);
        StampMaterialCache[color] = material;
        return material;
    }

    /// <summary>PaintingEasel.Interact()가 그리기를 끝낼 때 호출합니다. 현재
    /// CanvasFrame/Canvas를 Painting으로 떼어내고, 이 이젤에는 새 빈 캔버스를 세웁니다.</summary>
    public Painting FinishPainting(string ownerLabel)
    {
        if (_canvas == null)
        {
            return null;
        }

        Transform canvasPivot = _canvas.parent;
        Transform canvasFrame = canvasPivot != null ? canvasPivot.Find("CanvasFrame") : null;
        if (canvasPivot == null || canvasFrame == null)
        {
            return null;
        }

        Painting painting = Painting.CreateFromCanvas(canvasFrame, _canvas, ownerLabel);
        // CreateFromCanvas가 CanvasFrame도 함께 Painting 쪽으로 떼어가므로, 캔버스뿐 아니라
        // 프레임도 다시 세워주지 않으면 이 이젤은 한 번 쓰고 나면 액자 없이 텅 비어버리고
        // (CanvasPivot에 "CanvasFrame"이 없어져) 이후 FinishPainting 호출은 그 즉시
        // canvasFrame == null로 조용히 아무것도 만들지 않게 된다.
        RebuildBlankFrame(canvasPivot);
        _canvas = RebuildBlankCanvas(canvasPivot);
        return painting;
    }

    private static Transform RebuildBlankFrame(Transform canvasPivot)
    {
        GameObject frameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frameObject.name = "CanvasFrame";
        Destroy(frameObject.GetComponent<Collider>());

        frameObject.transform.SetParent(canvasPivot, false);
        frameObject.transform.localPosition = new Vector3(0f, 0.62f, 0f);
        frameObject.transform.localRotation = Quaternion.identity;
        frameObject.transform.localScale = new Vector3(0.92f, 1.16f, 0.05f);

        Renderer frameRenderer = frameObject.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material material = new Material(shader) { name = "Env_CanvasFrame_Runtime" };
        material.SetColor("_BaseColor", new Color(0.62f, 0.47f, 0.30f));
        frameRenderer.sharedMaterial = material;
        frameRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        frameRenderer.receiveShadows = false;

        return frameObject.transform;
    }

    private Transform RebuildBlankCanvas(Transform canvasPivot)
    {
        GameObject canvasObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        canvasObject.name = "Canvas";
        Destroy(canvasObject.GetComponent<Collider>());

        canvasObject.transform.SetParent(canvasPivot, false);
        canvasObject.transform.localPosition = new Vector3(0f, 0.62f, 0.03f);
        canvasObject.transform.localRotation = Quaternion.identity;
        canvasObject.transform.localScale = new Vector3(0.82f, 1.06f, 0.02f);

        Renderer canvasRenderer = canvasObject.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material material = new Material(shader) { name = "Env_Canvas_Runtime" };
        material.SetColor("_BaseColor", new Color(0.96f, 0.93f, 0.85f));
        canvasRenderer.sharedMaterial = material;
        canvasRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        canvasRenderer.receiveShadows = false;

        return canvasObject.transform;
    }
}
