using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 마우스 입력을 <see cref="PaintingSurface"/>의 벡터 스트로크로 옮기는 도구 층입니다.
/// 완전판 §2.1의 드로잉 도구 사양을 구현합니다 — 브러쉬 3종, 스크롤 굵기 조절(스트로크
/// 단위 고정), 고정 팔레트, 지우개, 소유권 분리 Undo.
///
/// 예전 구현은 붓질 경로마다 구체 GameObject를 찍었고, 그래서 그림이 "오브젝트 더미"로만
/// 존재해 동기화·Undo·재접속 복구가 전부 불가능했습니다. 지금은 이 클래스가 데이터만
/// 만들고, 실제로 보이는 그림은 PaintingSurface가 그 데이터를 다시 그린 결과입니다.
///
/// 조준은 <b>자유 커서</b>입니다(완전판 §2.1 "이젤 상호작용 → 전용 모드 전환"). 낮 이젤과
/// 밤 보강 모두 <see cref="BeginEditing"/>/<see cref="EndEditing"/>이 같은 커서·HUD·카메라
/// 수명을 관리합니다.
/// </summary>
public sealed class CanvasPainter : MonoBehaviour
{
    [SerializeField] private Transform _canvas;

    /// <summary>낮 이젤과 밤 보강이 함께 쓰는 단일 편집 세션 상태입니다.</summary>
    public bool IsEditing { get; private set; }

    private DrawingConfig _config;
    private PaintingEasel _easel;
    private PaintingSurface _surface;
    private Transform _editingViewTarget;
    private bool _previousSuppressCursorLock;
    private bool _previousSuppressViewToggle;

    /// <summary>캔버스를 떼어낸 뒤 다시 세울 자리입니다. <see cref="FinishPainting"/> 참고.</summary>
    private Transform _canvasPivot;
    public NetworkCanvasBinding NetworkBinding { get; private set; }
    private DrawingService _networkService;
    private ulong _networkOwnerPlayerId;

    // -- 도구 UI 창구 ------------------------------------------------------
    //
    // DrawingHud 가 팔레트와 붓 상태를 그리려면 이 값들이 필요합니다. 상태 자체는
    // 예전부터 여기 private 으로 있었고, 읽고 쓰는 창구만 냅니다 — 상태를 HUD 로
    // 옮기면 키보드 단축키(숫자·B·X·Ctrl+Z)와 UI 가 서로 다른 값을 보게 됩니다.

    /// <summary>팔레트 색 목록입니다. 설정(<see cref="DrawingConfig"/>)이 주인입니다.</summary>
    public IReadOnlyList<Color> PaletteColors
    {
        get
        {
            if (_config == null) return System.Array.Empty<Color>();
            if (_paletteCache == null || _paletteCache.Length != _config.PaletteCount)
            {
                _paletteCache = new Color[_config.PaletteCount];
                for (int i = 0; i < _paletteCache.Length; i++) _paletteCache[i] = _config.GetPaletteColor(i);
            }

            return _paletteCache;
        }
    }

    /// <summary>지금 고른 팔레트 칸입니다.</summary>
    /// <remarks>
    /// 프로토타입의 HUD 는 RGB 슬라이더로 <b>임의의 색</b>을 만들 수 있었고 그래서 색 자체를
    /// 들고 있었습니다. 지금은 못 씁니다 — 네트워크가 색을 팔레트 <b>인덱스(byte)</b>로만
    /// 보내기 때문입니다(<c>NetworkCanvasBinding.Begin</c> 의 <c>Palette</c>, 복원은
    /// <c>ColorIndex = stroke.Palette</c>). 자유 색은 그린 사람에게만 보이고 남에게는
    /// 엉뚱한 색으로 갑니다. 그래서 인덱스만 씁니다.
    /// </remarks>
    public int SelectedColorIndex => _selectedColorIndex;

    /// <summary>지금 붓에 묻은 색입니다.</summary>
    public Color CurrentColor =>
        _config != null ? _config.GetPaletteColor(_selectedColorIndex) : Color.black;

    /// <summary>팔레트 칸을 눌렀을 때 호출합니다. 숫자키와 같은 일을 합니다.</summary>
    public void SelectColor(int index)
    {
        if (_config == null || _config.PaletteCount == 0) return;

        _selectedColorIndex = Mathf.Clamp(index, 0, _config.PaletteCount - 1);
        _isEraserActive = false;
    }

    /// <summary>지우개 모드입니다. X 키와 같은 값을 봅니다.</summary>
    public bool EraserActive
    {
        get => _isEraserActive;
        set => _isEraserActive = value;
    }

    /// <summary>지금 붓 종류입니다(일반·스프레이·스테디 펜).</summary>
    public eBrushType Brush => _brush;

    /// <summary>현재 캔버스에서 이 플레이어가 되돌릴 수 있는 확정 스트로크가 있는지 반환합니다.</summary>
    public bool CanUndo => NetworkBinding != null
        ? NetworkBinding.CanUndo
        : _surface != null && _surface.CanUndoLastStrokeBy(ArtistLabel);

    /// <summary>굵기 슬라이더가 표시하고 변경하는 0~1 값입니다.</summary>
    public float StrokeWidthNormalized
    {
        get
        {
            if (_config == null || Mathf.Approximately(_config.MinStrokeWidth, _config.MaxStrokeWidth))
                return 0f;

            return Mathf.InverseLerp(_config.MinStrokeWidth, _config.MaxStrokeWidth, _pendingWidth);
        }
        set
        {
            if (_config == null) return;
            _pendingWidth = Mathf.Lerp(_config.MinStrokeWidth, _config.MaxStrokeWidth, Mathf.Clamp01(value));
        }
    }

    /// <summary>붓을 다음 종류로 넘깁니다. B 키와 같은 일을 합니다.</summary>
    public void CycleBrush() => _brush = (eBrushType)(((int)_brush + 1) % 3);

    /// <summary>도구 패널에서 붓을 직접 선택합니다. 붓을 고르면 지우개 모드는 해제됩니다.</summary>
    public void SelectBrush(eBrushType brush)
    {
        _brush = brush;
        _isEraserActive = false;
    }

    /// <summary>내가 그린 마지막 스트로크를 무릅니다. Ctrl+Z 와 같은 일을 합니다.</summary>
    /// <remarks>
    /// 프로토타입 HUD 에는 "전체 지우기" 버튼이 있었지만 여기서는 무르기로 대신합니다 —
    /// 지금 프로토콜에 캔버스를 통째로 비우는 연산이 없고, 남의 스트로크까지 지우는 것은
    /// 사보타주 규칙과도 어긋납니다.
    /// </remarks>
    public void UndoLastStroke()
    {
        if (NetworkBinding != null) NetworkBinding.Undo();
        else if (_surface != null) _surface.UndoLastStrokeBy(ArtistLabel);
    }

    /// <summary>붓 커서를 그릴 화면 좌표입니다. 캔버스를 겨누고 있지 않으면 false.</summary>
    public bool TryGetBrushScreenPoint(out Vector2 screenPoint)
    {
        screenPoint = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        return _surface != null && TryGetCursorUv(out _);
    }

    /// <summary>
    /// 현재 캔버스의 조명 적용 전 그림입니다. 드로잉 HUD와 평가 화면은 이 텍스처를 직접
    /// 표시해 월드 조명과 포스트 프로세싱에 의해 색이 달라지지 않게 합니다.
    /// </summary>
    public Texture2D PreviewTexture
    {
        get
        {
            EnsureSurface();
            return _surface != null ? _surface.Texture : null;
        }
    }

    /// <summary>그림 면이 지금 화면에서 차지하는 픽셀 영역입니다. HUD가 그림 면을 피해 자리를 잡을 때 씁니다.</summary>
    public bool TryGetSurfaceScreenRect(out Rect screenRect)
    {
        screenRect = default;
        Camera activeCamera = Camera.main;
        if (_surface == null || activeCamera == null) return false;

        // PaintingSurface 로컬 (-0.5~0.5)이 UV 0~1과 같습니다(TryGetUv 참고).
        Transform surfaceTransform = _surface.transform;
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        for (int corner = 0; corner < 4; corner++)
        {
            Vector3 local = new Vector3(corner % 2 == 0 ? -0.5f : 0.5f, corner < 2 ? -0.5f : 0.5f, 0f);
            Vector3 screen = activeCamera.WorldToScreenPoint(surfaceTransform.TransformPoint(local));
            if (screen.z <= 0f) return false;
            min = Vector2.Min(min, screen);
            max = Vector2.Max(max, screen);
        }

        screenRect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return true;
    }

    private Color[] _paletteCache;

    /// <summary>
    /// 이 캔버스를 서버 그리기(2100~2105)에 잇습니다. 그림은 <b>주인의 PlayerId</b> 로
    /// 식별합니다 — 예전의 이젤 순번(canvasId)이 아닙니다.
    /// </summary>
    public void BindNetwork(DrawingService service, ulong ownerPlayerId)
    {
        _networkService = service;
        _networkOwnerPlayerId = ownerPlayerId;
        EnsureSurface();
        if (_surface == null || service == null || ownerPlayerId == 0) return;

        NetworkBinding = _surface.gameObject.AddComponent<NetworkCanvasBinding>();
        NetworkBinding.Configure(service, _surface, ownerPlayerId);
    }

    /// <summary>
    /// 이젤에서 분리된 실제 캔버스와 함께 이동한 네트워크 바인딩을 이어받습니다.
    /// 바인딩은 PaintingSurface에 붙어 있으므로 캔버스를 복제하거나 다시 구독할 필요가
    /// 없습니다. 소유권만 새 CanvasPainter로 넘깁니다.
    /// </summary>
    private void AdoptNetworkBinding(NetworkCanvasBinding binding)
    {
        NetworkBinding = binding;
        if (binding == null) return;

        _networkService = binding.Service;
        _networkOwnerPlayerId = binding.OwnerPlayerId;
    }

    private int _selectedColorIndex;
    private eBrushType _brush = eBrushType.Normal;
    private bool _isEraserActive;
    private float _pendingWidth;

    private bool _isStrokeActive;
    private Vector2 _steadyPenUv;

    /// <summary>지금 이 캔버스에 붓질하는 사람입니다. 스트로크 소유권(= Undo 권한)과
    /// 사보타주 판정이 이 값으로 갈립니다.</summary>
    private static string ArtistLabel => MatchIdentity.LocalLabel;

    private void Awake()
    {
        // PF_PaintingStation에는 같은 오브젝트에 CanvasPainter가 두 개 붙어 있다(기존 프리팹
        // 실수). 붓질이 스탬프였을 때는 같은 자리에 두 번 찍혀 티가 나지 않았지만, 스트로크가
        // 된 지금은 클릭 한 번이 두 개의 스트로크로 쪼개져 Undo와 소유권이 어긋난다.
        // GetComponent가 돌려주는 첫 번째 것만 남기고 나머지는 스스로 꺼진다 — 바깥에서
        // Configure를 받는 것도 GetComponent가 고른 그 첫 번째다.
        // (프리팹 자체의 중복 컴포넌트 제거는 에디터에서 따로 정리해야 한다.)
        if (GetComponent<CanvasPainter>() != this)
        {
            enabled = false;
            return;
        }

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

    /// <summary>DrawingSliceBootstrap이 스테이션을 세운 직후 호출합니다. 설정이 들어와야
    /// 그리기 면을 만들 수 있으므로 여기서 캔버스를 준비합니다.</summary>
    public void Configure(DrawingConfig config)
    {
        // 팔레트·붓 커서 UI. 프리팹마다 달 필요가 없도록 여기서 붙입니다.
        if (GetComponent<DrawingHud>() == null) gameObject.AddComponent<DrawingHud>();

        _config = config;
        _pendingWidth = config != null ? config.DefaultStrokeWidth : 0.03f;
        EnsureSurface();
    }

    /// <summary>Painting 오브젝트처럼 이젤 계층이 아닌 곳에 붙일 때 캔버스를 직접
    /// 지정합니다. AddComponent 직후의 Awake는 CanvasPivot을 못 찾으므로 필요합니다.</summary>
    public void SetCanvas(Transform canvas)
    {
        _canvas = canvas;
        _surface = null;
        EnsureSurface();
    }

    /// <summary>
    /// 낮·밤 공통 그림 편집 세션을 시작합니다. 붓질, HUD, 자유 커서와 캔버스 고정 시점을
    /// 한곳에서 열어 두 진입 경로가 같은 조작을 사용하게 합니다.
    /// </summary>
    public bool BeginEditing()
    {
        if (IsEditing)
        {
            return true;
        }

        EnsureSurface();
        if (_surface == null || _config == null)
        {
            return false;
        }

        if (GetComponent<DrawingHud>() == null)
        {
            gameObject.AddComponent<DrawingHud>();
        }

        IsEditing = true;
        _editingViewTarget = _surface.transform;
        _previousSuppressCursorLock = PlayerCameraController.SuppressCursorLock;
        _previousSuppressViewToggle = PlayerCameraController.SuppressViewToggle;
        PaintingEasel.SetAnyPaintingActive(true);
        PlayerCameraController.SuppressCursorLock = true;
        PlayerCameraController.SuppressViewToggle = true;
        PlayerCameraController.Local?.BeginFixedView(_editingViewTarget);
        GetComponent<DrawingHud>()?.Show();
        return true;
    }

    /// <summary>진행 중인 스트로크를 닫고 공통 편집 UI와 고정 시점을 함께 종료합니다.</summary>
    public void EndEditing()
    {
        if (!IsEditing)
        {
            return;
        }

        EndStrokeIfActive();
        IsEditing = false;
        GetComponent<DrawingHud>()?.Hide();
        PlayerCameraController.Local?.EndFixedView(_editingViewTarget);
        _editingViewTarget = null;
        if (_previousSuppressCursorLock)
        {
            // 다른 UI가 먼저 커서를 풀어 둔 상태에서 편집을 시작했다면 그 소유권을
            // 빼앗지 않습니다. 해당 UI가 닫힐 때 자기 커서 상태를 복구합니다.
            PlayerCameraController.SuppressCursorLock = true;
        }
        else
        {
            // 그리기 HUD를 닫으면 시스템 커서가 다시 표시되므로, 일반 게임플레이로
            // 돌아가는 경로에서는 잠금과 숨김을 함께 즉시 복구합니다.
            PlayerCameraController.RestoreGameplayCursor();
        }
        PlayerCameraController.SuppressViewToggle = _previousSuppressViewToggle;
        PaintingEasel.SetAnyPaintingActive(false);
    }

    /// <summary>
    /// 그리기 면을 확보합니다. 두 가지 경로가 있습니다.
    /// - 이젤: 빈 캔버스라 설정을 받아 면을 새로 만듭니다.
    /// - 밤 보강: 이미 그려진 그림이라 캔버스에 면이 붙어 있습니다. 그 면을 그대로 쓰고
    ///   설정도 거기서 받아옵니다(이 경로에는 Configure를 불러 줄 부트스트랩이 없습니다).
    /// </summary>
    private void EnsureSurface()
    {
        if (_surface != null || _canvas == null)
        {
            return;
        }

        _surface = _canvas.GetComponentInChildren<PaintingSurface>(true);

        if (_surface != null)
        {
            _config = _config ?? _surface.Config;
            if (_pendingWidth <= 0f && _config != null) _pendingWidth = _config.DefaultStrokeWidth;
            return;
        }

        if (_config != null) _surface = PaintingSurface.Ensure(_canvas, _config);
    }

    private void Update()
    {
        if (_canvas == null)
        {
            return;
        }

        EnsureSurface();

        if (_surface == null || _config == null)
        {
            return;
        }

        if (!IsEditing)
        {
            EndStrokeIfActive();
            return;
        }

        HandleToolInput();
        HandlePaintInput();
    }

    // -- 도구 조작 --------------------------------------------------------

    private void HandleToolInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            HandleColorSelection(keyboard);

            // 브러쉬 순환: 일반 붓 → 스프레이 → 스테디 펜.
            if (keyboard.bKey.wasPressedThisFrame)
            {
                _brush = (eBrushType)(((int)_brush + 1) % 3);
            }

            if (keyboard.xKey.wasPressedThisFrame)
            {
                _isEraserActive = !_isEraserActive;
            }

            bool ctrlHeld = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            if (ctrlHeld && keyboard.zKey.wasPressedThisFrame)
            {
                // 완전판 §2.1: 내가 그린 스트로크만, 사보타주는 제외.
                if (NetworkBinding != null) NetworkBinding.Undo();
                else _surface.UndoLastStrokeBy(ArtistLabel);
            }
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        // 완전판 §2.1: 드래그 중 스크롤로 증감하되, 이미 그린 선에는 반영되지 않는다 —
        // 진행 중인 스트로크는 시작 시점의 굵기를 그대로 유지하고, 여기서 바뀐 값은
        // 다음 스트로크부터 적용된다.
        float scroll = mouse.scroll.ReadValue().y;
        if (!Mathf.Approximately(scroll, 0f))
        {
            float steps = Mathf.Sign(scroll) * Mathf.Max(1f, Mathf.Abs(scroll) / 120f);
            _pendingWidth = _config.ClampWidth(_pendingWidth + steps * _config.WidthScrollStep);
        }
    }

    private void HandleColorSelection(Keyboard keyboard)
    {
        Key[] digitKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
            Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8,
        };

        int available = Mathf.Min(digitKeys.Length, _config.PaletteCount);
        for (int i = 0; i < available; i++)
        {
            if (keyboard[digitKeys[i]].wasPressedThisFrame)
            {
                _selectedColorIndex = i;

                // 색을 고르면 지우개는 해제한다 — 지우개인 줄 모르고 계속 지우는 사고 방지.
                _isEraserActive = false;
                break;
            }
        }
    }

    // -- 붓질 -------------------------------------------------------------

    private void HandlePaintInput()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        bool hasCursorUv = TryGetCursorUv(out Vector2 cursorUv);
        // IMGUI 이벤트 소비는 Update 이후이므로 팔레트 클릭이 붓질로 새지 않게 제외합니다.
        var hud = GetComponent<DrawingHud>();
        if (hud != null && hud.ContainsScreenPoint(mouse.position.ReadValue()))
        {
            EndStrokeIfActive();
            return;
        }

        if (mouse.leftButton.wasPressedThisFrame && hasCursorUv)
        {
            BeginStroke(cursorUv);
        }

        if (!mouse.leftButton.isPressed)
        {
            EndStrokeIfActive();
            return;
        }

        if (!_isStrokeActive || !hasCursorUv)
        {
            return;
        }

        Vector2 toolUv = ResolveToolUv(cursorUv);
        if (NetworkBinding != null)
        {
            NetworkBinding.Append(toolUv);
        }
        else
        {
            _surface.AppendPoint(toolUv);
        }
    }

    private void BeginStroke(Vector2 cursorUv)
    {
        if (NetworkBinding != null)
        {
            _isStrokeActive = NetworkBinding.Begin(_brush, _selectedColorIndex, _pendingWidth, _isEraserActive, cursorUv);
            _steadyPenUv = cursorUv;
            return;
        }
        // 남의 캔버스에 그리면 사보타주 붓질 — Undo 대상에서 빠진다(완전판 §2.1).
        string canvasOwner = ResolveCanvasOwner();
        bool isSabotage = canvasOwner != ArtistLabel;

        if (!_surface.BeginStroke(
                ArtistLabel, _brush, _selectedColorIndex, _pendingWidth, _isEraserActive, isSabotage))
        {
            return;
        }

        _isStrokeActive = true;

        // 스테디 펜은 시작점에서 출발해 커서를 천천히 따라온다.
        _steadyPenUv = cursorUv;
        _surface.AppendPoint(cursorUv);
    }

    /// <summary>이 캔버스의 주인입니다. 이젤 위면 이젤의 주인, 밤 보강처럼 이젤이 없으면
    /// 그림 자체의 주인입니다. 주인이 아닌 사람의 붓질은 사보타주로 기록됩니다.</summary>
    private string ResolveCanvasOwner()
    {
        if (_easel != null) return _easel.OwnerLabel;

        Painting painting = GetComponent<Painting>();
        return painting != null ? painting.OwnerLabel : ArtistLabel;
    }

    private void EndStrokeIfActive()
    {
        if (!_isStrokeActive)
        {
            return;
        }

        if (NetworkBinding != null)
        {
            NetworkBinding.End();
        }
        else
        {
            _surface.EndStroke();
        }
        _isStrokeActive = false;
    }

    /// <summary>브러쉬에 따라 실제로 물감이 찍힐 지점을 정합니다. 스테디 펜만 커서와
    /// 다른 지점을 씁니다 — 도구가 커서를 지연해 따라오면서 선이 매끄러워지고,
    /// 조작 실력과 그림 실력이 분리됩니다(완전판 §2.1).</summary>
    private Vector2 ResolveToolUv(Vector2 cursorUv)
    {
        if (_brush != eBrushType.SteadyPen)
        {
            return cursorUv;
        }

        _steadyPenUv = Vector2.Lerp(
            _steadyPenUv,
            cursorUv,
            Mathf.Clamp01(_config.SteadyPenFollowSpeed * Time.deltaTime));

        return _steadyPenUv;
    }

    private bool TryGetCursorUv(out Vector2 uv)
    {
        uv = Vector2.zero;

        Camera activeCamera = Camera.main;
        if (activeCamera == null || Mouse.current == null)
        {
            return false;
        }

        Ray ray = activeCamera.ScreenPointToRay(Mouse.current.position.ReadValue());

        Transform surfaceTransform = _surface.transform;
        Plane canvasPlane = new Plane(surfaceTransform.forward, surfaceTransform.position);
        if (!canvasPlane.Raycast(ray, out float distance) || distance < 0f)
        {
            return false;
        }

        return _surface.TryGetUv(ray.GetPoint(distance), out uv);
    }

    // -- 그림 떼어내기 ----------------------------------------------------

    /// <summary>PaintingEasel이 그리기를 끝낼 때 호출합니다. 현재 CanvasFrame/Canvas를
    /// Painting으로 떼어내고, 이 이젤에는 새 빈 캔버스를 세웁니다.</summary>
    public Painting FinishPainting(string ownerLabel)
    {
        if (_canvas == null)
        {
            return null;
        }

        EndStrokeIfActive();

        Transform canvasPivot = _canvas.parent;
        Transform canvasFrame = canvasPivot != null ? canvasPivot.Find("CanvasFrame") : null;
        if (canvasPivot == null || canvasFrame == null)
        {
            return null;
        }

        // NetworkCanvasBinding은 PaintingSurface의 자식 컴포넌트라 Canvas와 함께 이동합니다.
        // 복제본을 만들면 광장과 집에 같은 그림이 동시에 남고, 밤 붓질은 광장 원본에만
        // 반영됩니다. 실제 Frame/Canvas를 Painting으로 승격하고 바인딩 소유자만 넘깁니다.
        NetworkCanvasBinding transferredBinding = NetworkBinding;
        Painting painting = Painting.CreateFromCanvas(canvasFrame, _canvas, ownerLabel);
        if (painting != null && transferredBinding != null)
        {
            CanvasPainter paintingPainter = painting.GetComponent<CanvasPainter>();
            if (paintingPainter != null) paintingPainter.AdoptNetworkBinding(transferredBinding);
        }

        // CreateFromCanvas가 CanvasFrame도 함께 Painting 쪽으로 떼어가므로 이젤은 지금
        // 액자 없이 비어 있다. 다시 세우는 일은 <b>다음 낮이 시작할 때</b>
        // (PrepareBlankCanvas) 한다 — 여기서 바로 세우면 그림을 집으로 보낸 직후부터
        // 밤·아침 내내 이젤에 백지가 걸려 있어, 방금 그린 그림이 사라진 것처럼 보인다.
        //
        // 다시 세우는 자리를 기억해 둔다. _canvas 를 비우고 나면 부모를 찾을 길이 없다.
        _canvasPivot = canvasPivot;
        _canvas = null;
        _surface = null;
        NetworkBinding = null;

        return painting;
    }

    /// <summary>
    /// 다음 낮을 위해 빈 캔버스를 세웁니다. 이미 있으면 아무것도 하지 않습니다.
    /// </summary>
    /// <remarks>
    /// <see cref="FinishPainting"/>이 캔버스와 액자를 그림 쪽으로 넘기고 이젤을 비워 두므로,
    /// 새 낮이 시작할 때 이젤을 다시 쓸 수 있게 하려면 누군가는 이것을 불러야 합니다.
    /// <see cref="PhaseController"/>가 페이즈를 반영할 때 낮이면 이젤마다 부릅니다.
    /// </remarks>
    public void PrepareBlankCanvas(int roundNumber = 0)
    {
        if (_canvas != null) return;

        // 같은 DrawingService를 공유하는 여러 이젤이 차례로 호출해도 BeginRound가
        // 라운드당 한 번만 비웁니다. 그렇지 않으면 새 캔버스가 전 라운드 원장을 다시 그립니다.
        if (_networkService != null) _networkService.BeginRound(roundNumber);

        Transform pivot = _canvasPivot != null ? _canvasPivot : transform.Find("CanvasPivot");
        if (pivot == null) return;

        RebuildBlankFrame(pivot);
        _canvas = RebuildBlankCanvas(pivot);

        // 새 캔버스는 아직 그리기 면이 없다 — 다음 붓질 전에 다시 만들어 준다.
        _surface = null;
        EnsureSurface();

        // 이전 라운드의 바인딩은 실제 그림과 함께 집/평가 기둥으로 이동했습니다.
        // 새 캔버스에는 같은 DrawingService와 소유자 ID로 새 바인딩을 붙입니다.
        if (_networkService != null && _networkOwnerPlayerId != 0)
            BindNetwork(_networkService, _networkOwnerPlayerId);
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
        material.SetColor("_BaseColor", _config != null
            ? _config.CanvasBaseColor
            : new Color(0.96f, 0.93f, 0.85f));
        canvasRenderer.sharedMaterial = material;
        canvasRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        canvasRenderer.receiveShadows = false;

        return canvasObject.transform;
    }

    private void OnDisable()
    {
        EndEditing();
    }
}
