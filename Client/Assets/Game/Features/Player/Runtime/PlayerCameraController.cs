using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerCameraController : MonoBehaviour
{
    [SerializeField] private Camera _camera;
    [SerializeField] private Transform _target;
    [SerializeField] private LocalFirstPersonVisibility _visibility;
    [SerializeField] private eCameraViewMode _initialMode = eCameraViewMode.ThirdPerson;

    [Tooltip("프리룩을 뗀 뒤 시점이 캐릭터 뒤로 돌아오는 데 걸리는 시간(초)입니다. "
        + "0이면 즉시 돌아와 화면이 튑니다.")]
    [SerializeField, Min(0f)] private float _freeLookReturnSeconds = 0.18f;

    [Tooltip("마우스 이동량에 곱해지는 시점 회전 감도입니다. 낮출수록 화면이 천천히 돕니다. "
        + "이 컴포넌트는 InGameEntryPoint가 런타임에 붙이므로, 씬에서 값을 바꿔도 "
        + "다음 실행에 반영되지 않습니다 — <b>여기 기본값</b>이 실제로 쓰이는 값입니다.")]
    [SerializeField] private float _lookSensitivity = 0.06f;
    [SerializeField] private float _minimumPitch = -55f;
    [SerializeField] private float _maximumPitch = 75f;
    [SerializeField] private Vector3 _firstPersonOffset = new Vector3(0f, 0.05f, 0.08f);
    [SerializeField] private float _thirdPersonDistance = 4.5f;
    [SerializeField] private Vector3 _thirdPersonPivotOffset = new Vector3(0.45f, 0.25f, 0f);
    [SerializeField] private float _thirdPersonCollisionRadius = 0.2f;
    [SerializeField] private LayerMask _collisionMask = ~0;

    [Header("커서 해제 중 시점 회전")]
    [Tooltip("UI 때문에 커서 잠금을 막는 장면에서도 커서 상태와 관계없이 마우스로 카메라를 회전합니다.")]
    [SerializeField] private bool _allowLookWhileCursorFree;

    [Header("견착 조준 (우클릭 홀드)")]
    [Tooltip("조준 중 카메라가 캐릭터에서 떨어지는 거리(m)입니다. 평시 3인칭보다 짧아야 "
        + "어깨 너머로 보는 견착처럼 보입니다.")]
    [SerializeField, Min(0.1f)] private float _aimDistance = 1.8f;

    [Tooltip("조준 중 카메라가 캐릭터 기준으로 비껴나는 양입니다. x가 클수록 오른쪽 어깨 "
        + "바깥에서, y가 클수록 위에서 내려다봅니다.")]
    [SerializeField] private Vector3 _aimPivotOffset = new Vector3(0.55f, 0.2f, 0f);

    [Tooltip("조준 중 시야각(FOV)입니다. 평시보다 좁을수록 화면이 확대돼 먼 목표를 "
        + "맞히기 쉬워지지만, 주변 시야는 그만큼 좁아집니다.")]
    [SerializeField, Range(20f, 90f)] private float _aimFieldOfView = 48f;

    [Tooltip("평시 FOV와 조준 FOV 사이를 오가는 속도입니다. 0이면 즉시 바뀌어 화면이 튑니다.")]
    [SerializeField, Min(0f)] private float _aimZoomSpeed = 12f;

    private CameraStrategyContext _context;
    private ICameraViewStrategy _firstPersonStrategy;
    private ICameraViewStrategy _thirdPersonStrategy;
    private ICameraViewStrategy _aimStrategy;
    private ICameraViewStrategy _currentStrategy;
    private HostAuthorityLocalCharacter _localAuthorityCharacter;
    private float _yaw;
    private float _pitch = 12f;
    private bool _isInitialized;

    // 그림 편집 중에는 평시 시점 전략보다 캔버스 구도가 우선합니다. 별도 카메라를
    // 만들지 않고 현재 카메라를 고정하므로 포스트 프로세싱과 사용자 FOV 설정도 유지됩니다.
    private Transform _fixedViewTarget;

    private const float FixedViewPadding = 1.18f;
    private const float DrawingCandidateRefreshSeconds = 0.35f;
    private const float DrawingOcclusionLingerSeconds = 0.12f;
    private const float DrawingMinimumOverlapRatio = 0.015f;
    private const float DrawingMinimumOverlapPixels = 36f;
    private const float DrawingRearFadeDepth = 0.75f;
    private const float DrawingRearFadeHalfWidth = 0.6f;
    private const float DrawingRearFadeHalfHeight = 1f;

    private readonly Dictionary<CharacterRig, CharacterDitherFade> _drawingFades =
        new Dictionary<CharacterRig, CharacterDitherFade>();
    private readonly Dictionary<CharacterRig, float> _drawingLastOccludedAt =
        new Dictionary<CharacterRig, float>();
    private readonly List<CharacterRig> _drawingStaleRigs = new List<CharacterRig>();
    private float _nextDrawingCandidateRefreshAt;

    /// <summary>
    /// <see cref="_context"/>가 지금 붙들고 있는 대상입니다.
    /// </summary>
    /// <remarks>
    /// 카메라는 씬에 미리 놓인 오브젝트를 재사용하지만 플레이어는 판마다 새로 만들어집니다.
    /// 컨텍스트를 한 번만 만들면 지난 판에 파괴된 Transform 을 계속 가리켜,
    /// <see cref="LateUpdate"/>가 매 프레임 MissingReferenceException 을 던지고 그 뒤
    /// 로직이 전부 멈춥니다. 대상이 바뀌었는지는 이 값으로 판단합니다.
    /// </remarks>
    private Transform _boundTarget;

    /// <summary>조준을 시작하기 전 카메라의 시야각입니다. 조준을 풀 때 여기로 돌아옵니다.
    /// 인스펙터 값이 아니라 <b>실제 카메라에서 읽은 값</b>을 쓰는 이유: 다른 기능이 FOV를
    /// 손대고 있어도 그 값을 존중해야 하고, 하드코딩하면 조준을 풀 때마다 화면이 튑니다.</summary>
    private float _defaultFieldOfView = 60f;

    // 프리룩: 버튼을 누른 순간의 시점을 기억해 두었다가 뗄 때 그리로 돌아갑니다.
    // 평소 시점 yaw와 캐릭터가 보는 방향은 같으므로(CharacterMotor가 카메라를 따라감),
    // 이 값을 되돌리면 <b>캐릭터를 참조하지 않고도</b> 원래 자리로 정확히 복귀합니다.
    private bool _isFreeLookHeld;
    private float _freeLookReturnYaw;
    private float _freeLookReturnRemaining;

    /// <summary>프리룩 중이거나 복귀 중이면 true입니다. 이 동안 <see cref="CharacterMotor"/>는
    /// 캐릭터를 돌리지 않고, 이동도 캐릭터가 보는 방향 기준으로 합니다.</summary>
    public bool IsFreeLookActive => _isFreeLookHeld || _freeLookReturnRemaining > 0f;

    public eCameraViewMode CurrentMode => _currentStrategy?.Mode ?? _initialMode;

    /// <summary>지금 조준 중입니다 — 조준선을 띄우고, 원거리 무기를 쏠 수 있으며,
    /// 캐릭터가 카메라 방향을 봅니다.
    ///
    /// 1인칭이 포함되는 것은 예외가 아니라 규칙입니다. 1인칭에서는 카메라가 곧 눈이라
    /// 화면 중앙이 언제나 조준선이므로 <b>항상 조준 상태</b>로 봅니다.
    ///
    /// 아직 조립이 끝나지 않았으면 true입니다. 시점 전략이 없는 상태에서 false를 돌려주면,
    /// 카메라 참조가 빠져 초기화에 실패한 씬에서 무기가 <b>영영</b> 발사되지 않습니다 —
    /// 조준이라는 개념이 성립하지 않을 때는 막지 않는다는 원칙을
    /// <see cref="PlayerActionGate.IsAiming"/>과 맞춥니다.</summary>
    public bool IsAiming =>
        !_isInitialized
        || CurrentMode == eCameraViewMode.FirstPerson
        || CurrentMode == eCameraViewMode.Aim;

    /// <summary>지금 화면을 그리고 있는 로컬 플레이어의 카메라 제어기입니다.
    ///
    /// 조준선(UI)과 무기(Combat)가 카메라 상태를 물어야 하는데, 양쪽 다
    /// <see cref="PlayerCameraController"/>를 참조로 들고 있지 않습니다. 계층을 뒤지는
    /// 방식(<c>Camera.main.GetComponent</c>)은 매 프레임 비용이 들고 1인칭에서 카메라 아래
    /// 계층이 바뀌면 놓치므로, <see cref="HeldItemUtility"/>가 든 아이템을 등록하는 것과
    /// 같은 방식으로 자기 자신을 등록합니다.
    ///
    /// 로컬 플레이어가 하나뿐인 것을 전제로 static입니다 — 카메라도 화면당 하나입니다.</summary>
    public static PlayerCameraController Local { get; private set; }

    /// <summary>전체 화면 UI(아침 평가 등)가 마우스를 써야 하는 동안 켭니다. 평소에는 좌클릭이
    /// 커서를 다시 잠그기 때문에, 이 게이트가 없으면 UI 버튼을 누르는 순간 커서가 사라집니다.
    /// OfflinePlayerController.SuppressBasicAttack과 같은 성격의 정적 게이트입니다.</summary>
    public static bool SuppressCursorLock { get; set; }

    private static int _cursorRestoredFrame = -1;

    /// <summary>UI 종료 후 커서를 복귀하고 같은 프레임의 ESC 재처리를 막습니다.</summary>
    public static void RestoreGameplayCursor()
    {
        SuppressCursorLock = false;
        _cursorRestoredFrame = Time.frameCount;
        LockCursor();
    }

    /// <summary>커서 잠금 상태와 별개로 단일 시점 전환 입력을 막습니다.</summary>
    public static bool SuppressViewToggle { get; set; }

    /// <summary>
    /// 캐릭터가 순간이동한 직후 부릅니다. 다음 프레임에 카메라가 <b>보간 없이</b> 제자리를
    /// 잡습니다 (S15P21D204-422 귀가).
    ///
    /// 부르지 않으면 3인칭 카메라가 옛 자리에서 새 자리까지 SmoothDamp로 날아갑니다.
    /// 마을을 가로지르는 그 몇 프레임 동안 지형과 남의 집을 통과해 보이고, 도착 직후에도
    /// 관성이 남아 흔들립니다.
    ///
    /// 세 전략 모두에 걸어 둡니다. 지금 어떤 시점인지와 무관하게, 순간이동 뒤 처음
    /// 들어가는 전략이 제자리에서 시작해야 하기 때문입니다.
    /// </summary>
    public void SnapToTarget()
    {
        _firstPersonStrategy?.Snap();
        _thirdPersonStrategy?.Snap();
        _aimStrategy?.Snap();
    }

    /// <summary>캔버스 정면 전체가 화면에 들어오도록 현재 플레이어 카메라를 고정합니다.</summary>
    public void BeginFixedView(Transform target)
    {
        if (target == null || _camera == null)
        {
            return;
        }

        _fixedViewTarget = target;
        RefreshDrawingFadeCandidates();
        ApplyFixedView();
        UpdateDrawingOcclusionFades();
    }

    /// <summary>요청한 캔버스가 소유한 고정 시점만 해제하고 평시 추적으로 복귀합니다.</summary>
    public void EndFixedView(Transform target)
    {
        if (_fixedViewTarget == null || _fixedViewTarget != target)
        {
            return;
        }

        _fixedViewTarget = null;
        SetAllDrawingFades(false);
        SnapToTarget();
    }

    private void Awake()
    {
        if (_camera != null && _target != null && _visibility != null)
        {
            InitializeStrategies();
        }
    }

    private void Start()
    {
        InitializeStrategies();
    }

    public void Configure(
        Camera playerCamera,
        Transform target,
        LocalFirstPersonVisibility visibility)
    {
        _camera = playerCamera;
        _target = target;
        _visibility = visibility;
        InitializeStrategies();
    }

    /// <summary>설정 창의 감도와 평시 시야각을 즉시 반영합니다. 조준 시야각은 유지합니다.</summary>
    public void ApplyUserSettings(float lookSensitivity, float baseFieldOfView)
    {
        _lookSensitivity = Mathf.Clamp(lookSensitivity, 0.02f, 0.14f);
        _defaultFieldOfView = Mathf.Clamp(baseFieldOfView, 60f, 110f);
        if (_camera != null && CurrentMode != eCameraViewMode.Aim)
            _camera.fieldOfView = _defaultFieldOfView;
    }

    /// <summary>UI 커서의 표시·잠금 상태와 관계없이 카메라 회전을 허용합니다.</summary>
    public void SetLookWhileCursorFree(bool enabled)
    {
        _allowLookWhileCursorFree = enabled;
    }

    private void InitializeStrategies()
    {
        // 대상이 그대로면 할 일이 없습니다. 바뀌었으면 초기화가 끝난 뒤라도 다시 묶어야
        // 합니다 — 예전에는 여기서 곧바로 반환해, 두 번째 판의 Configure 가 아무 일도
        // 하지 못하고 카메라가 파괴된 첫 판의 플레이어를 계속 따라갔습니다.
        if (_isInitialized && ReferenceEquals(_boundTarget, _target))
        {
            return;
        }

        ValidateConfiguration();

        if (!_isInitialized)
        {
            _firstPersonStrategy = new FirstPersonCameraStrategy(
                _firstPersonOffset);
            _thirdPersonStrategy = new ThirdPersonCameraStrategy(
                _thirdPersonDistance,
                _thirdPersonPivotOffset,
                _thirdPersonCollisionRadius,
                _collisionMask);
            _aimStrategy = new AimCameraStrategy(
                _aimDistance,
                _aimPivotOffset,
                _thirdPersonCollisionRadius,
                _collisionMask);

            _defaultFieldOfView = _camera.fieldOfView;
        }

        // 컨텍스트는 Transform 참조를 들고 있어 새 대상마다 다시 만들어야 합니다.
        _context = new CameraStrategyContext(
            _camera.transform,
            _target,
            _visibility);
        _boundTarget = _target;
        _localAuthorityCharacter = null;
        _yaw = _target.eulerAngles.y;

        if (!_isInitialized)
        {
            _isInitialized = true;
            SwitchMode(_initialMode);
            return;
        }

        // 이미 돌고 있던 전략에게 새 컨텍스트를 알려 주고, 보간 없이 제자리를 잡습니다.
        // 그냥 두면 지난 판 위치에서 새 스폰까지 카메라가 맵을 가로질러 날아갑니다.
        _currentStrategy?.Enter(_context);
        SnapToTarget();
    }

    private void OnEnable()
    {
        Local = this;

        if (SuppressCursorLock)
            UnlockCursor();
        else
            LockCursor();
    }

    private void Update()
    {
        // The shared ESC dispatcher owns this frame while the in-game menu is installed.
        // 페이즈 전환 컷신도 같은 자리에서 막습니다 — 컷신 카메라가 하늘을 보는 동안
        // 뒤에서 플레이어 카메라가 따라 돌면, 컷신이 끝나는 순간 엉뚱한 방향이 드러납니다.
        if (PlayerActionGate.IsInputSuspended ||
            (InGameMenuController.OwnsEscape &&
             Keyboard.current?.escapeKey.wasPressedThisFrame == true))
        {
            if (PlayerActionGate.IsInputSuspended && _isFreeLookHeld)
            {
                _isFreeLookHeld = false;
                _freeLookReturnRemaining = _freeLookReturnSeconds;
            }
            UpdateAim();
            return;
        }
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (keyboard != null)
        {
            // PLAYER_CAMERA_RULES.md 기준대로 F1=1인칭 / F2=3인칭 직접 지정을 유지하고,
            // 나중에 추가된 단일 토글(기본 V)도 함께 남겨 둡니다.
            if (PlayerInputReader.Local?.WasPressedThisFrame("ViewFirstPerson") == true)
            {
                SwitchMode(eCameraViewMode.FirstPerson);
            }
            else if (PlayerInputReader.Local?.WasPressedThisFrame("ViewThirdPerson") == true)
            {
                SwitchMode(eCameraViewMode.ThirdPerson);
            }
            // WaitingRoom은 V를 마이크 토글로 사용하므로 단일 시점 토글만 막고,
            // F1/F2 직접 지정은 유지합니다.
            else if (!SuppressCursorLock && !SuppressViewToggle &&
                     PlayerInputReader.Local?.WasPressedThisFrame("ViewToggle") == true)
            {
                SwitchMode(CurrentMode == eCameraViewMode.FirstPerson
                    ? eCameraViewMode.ThirdPerson
                    : eCameraViewMode.FirstPerson);
            }

            if (keyboard.escapeKey.wasPressedThisFrame &&
                _cursorRestoredFrame != Time.frameCount)
            {
                UnlockCursor();
            }
        }

        // 커서 잠금 해제나 UI 차단으로 아래에서 일찍 빠져나가기 <b>전에</b> 부릅니다.
        // 조준 중에 Escape를 누르거나 평가 UI가 열리면, 여기서 조준이 풀리지 않는 한
        // 견착 시점에 그대로 갇힙니다.
        UpdateAim();

        if (SuppressCursorLock)
        {
            // UI 조작을 위해 커서는 기존처럼 계속 표시하고 잠그지 않는다.
            if (Cursor.lockState != CursorLockMode.None)
            {
                UnlockCursor();
            }

            // 대기방처럼 명시적으로 허용한 장면은 커서 상태나 버튼 입력으로
            // 시점 회전을 제한하지 않고 매 프레임 마우스 델타를 반영한다.
            if (_allowLookWhileCursorFree && !PlayerActionGate.IsUIBlocking && mouse != null)
            {
                ApplyMouseLook(mouse);
            }

            return;
        }

        if (mouse != null
            && mouse.leftButton.wasPressedThisFrame
            && !PlayerActionGate.IsPointerOverUI
            && Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }

        if (mouse == null || Cursor.lockState != CursorLockMode.Locked)
        {
            return;
        }

        ApplyMouseLook(mouse);
    }

    private void ApplyMouseLook(Mouse mouse)
    {
        UpdateFreeLook();

        Vector2 lookDelta = mouse.delta.ReadValue() * _lookSensitivity;
        _yaw += lookDelta.x;
        _pitch = Mathf.Clamp(
            _pitch - lookDelta.y,
            _minimumPitch,
            _maximumPitch);

        ReturnFromFreeLook();
    }

    /// <summary>
    /// 우클릭을 누르고 있는 동안 견착 조준으로, 떼면 평시 3인칭으로 되돌립니다.
    ///
    /// 1인칭에는 관여하지 않습니다 — 1인칭은 그 자체로 조준 상태라(<see cref="IsAiming"/>)
    /// 우클릭으로 더 들어갈 곳이 없고, 여기서 시점을 바꾸면 F1으로 고른 1인칭이
    /// 우클릭 한 번에 3인칭으로 튕겨 나갑니다.
    /// </summary>
    private void UpdateAim()
    {
        // 초기화 전에는 SwitchMode가 시점을 바꾸는 대신 <b>초기 시점</b>을 덮어씁니다.
        // 그대로 두면 아직 조립 중인 플레이어가 견착으로 시작해 버립니다.
        if (!_isInitialized)
        {
            return;
        }

        if (CanAimNow())
        {
            if (CurrentMode == eCameraViewMode.ThirdPerson)
            {
                SwitchMode(eCameraViewMode.Aim);
            }

            return;
        }

        if (CurrentMode == eCameraViewMode.Aim)
        {
            SwitchMode(eCameraViewMode.ThirdPerson);
        }
    }

    /// <summary>조준으로 들어가거나 조준을 유지할 수 있는 조건입니다. 하나라도 어긋나면
    /// <see cref="UpdateAim"/>이 평시 3인칭으로 되돌립니다.</summary>
    private bool CanAimNow()
    {
        if (PlayerInputReader.Local?.IsPressed("Aim") != true)
        {
            return false;
        }

        // 전체 화면 UI가 마우스를 쓰는 동안에는 조준하지 않습니다.
        //
        // 여기서 Cursor.lockState는 보지 않습니다. 에디터에서는 Game 뷰 포커스에 따라
        // 커서 잠금이 수시로 풀려서, 조건에 넣으면 우클릭을 누르고 있어도 조준이 툭툭
        // 끊깁니다 — UI_Crosshair가 같은 이유로 커서 잠금을 조건에서 뺐습니다.
        // UI가 마우스를 쓰는지는 SuppressCursorLock과 아래 CanUseHeldItem이 이미 답합니다.
        if (SuppressCursorLock)
        {
            return false;
        }

        // 근접무기와 맨손은 조준하지 않습니다 — 근접은 조준 없이 바로 휘두릅니다.
        return HeldItemUtility.IsRangedEquipped && PlayerActionGate.CanUseHeldItem;
    }

    private void UpdateFreeLook()
    {
        if (PlayerInputReader.Local?.WasPressedThisFrame("FreeLook") == true)
        {
            // 복귀 중에 다시 누르면, 돌아가려던 목적지를 그대로 유지합니다 —
            // 여기서 현재 yaw로 덮으면 반쯤 돌아간 자리가 새 기준이 되어 시점이 흘러갑니다.
            if (_freeLookReturnRemaining <= 0f)
            {
                _freeLookReturnYaw = _yaw;
            }
            _freeLookReturnRemaining = 0f;
            _isFreeLookHeld = true;
        }
        else if (PlayerInputReader.Local?.WasReleasedThisFrame("FreeLook") == true && _isFreeLookHeld)
        {
            _isFreeLookHeld = false;
            _freeLookReturnRemaining = _freeLookReturnSeconds;
        }
    }

    private void ReturnFromFreeLook()
    {
        if (_isFreeLookHeld || _freeLookReturnRemaining <= 0f)
        {
            return;
        }

        _freeLookReturnRemaining = Mathf.Max(0f, _freeLookReturnRemaining - Time.deltaTime);
        if (_freeLookReturnSeconds <= 0f || _freeLookReturnRemaining <= 0f)
        {
            _yaw = _freeLookReturnYaw;
            return;
        }

        // 남은 시간에 비례해 좁혀 갑니다. 각도는 최단 경로로 — 그냥 빼면 359도를 돌아갑니다.
        float blend = Time.deltaTime / _freeLookReturnRemaining;
        _yaw = Mathf.LerpAngle(_yaw, _freeLookReturnYaw, Mathf.Clamp01(blend));
    }

    private void LateUpdate()
    {
        if (!_isInitialized)
        {
            TickDrawingFades();
            return;
        }

        if (_fixedViewTarget != null)
        {
            ApplyFixedView();
            if (Time.unscaledTime >= _nextDrawingCandidateRefreshAt)
            {
                RefreshDrawingFadeCandidates();
            }
            UpdateDrawingOcclusionFades();
            TickDrawingFades();
            return;
        }

        TickDrawingFades();

        // 판이 끝나 플레이어가 파괴된 뒤 다음 Configure 가 오기 전까지의 몇 프레임을
        // 막습니다. 위 재바인딩이 정상 경로이고 이것은 안전망입니다 — 한 프레임이라도
        // 걸리면 예외가 나고 그 뒤 LateUpdate 가 통째로 멈춥니다.
        if (_target == null || _visibility == null)
        {
            return;
        }

        Quaternion lookRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        _context.SetPresentationOffset(ResolvePresentationOffset());
        _currentStrategy?.Tick(_context, lookRotation, Time.deltaTime);
        ApplyFieldOfView(Time.deltaTime);
    }

    private Vector3 ResolvePresentationOffset()
    {
        if (_localAuthorityCharacter == null && _target != null)
            _localAuthorityCharacter = _target.GetComponentInParent<HostAuthorityLocalCharacter>();

        return _localAuthorityCharacter != null
            ? _localAuthorityCharacter.GetPresentationOffset()
            : Vector3.zero;
    }

    private void ApplyFixedView()
    {
        if (_camera == null || _fixedViewTarget == null)
        {
            return;
        }

        Transform cameraTransform = _camera.transform;
        Vector3 surfaceCenter = _fixedViewTarget.position;
        Vector3 surfaceNormal = _fixedViewTarget.forward;

        float verticalFov = Mathf.Max(1f, _camera.fieldOfView) * Mathf.Deg2Rad;
        float screenAspect = Screen.height > 0
            ? Mathf.Max(0.01f, Screen.width / (float)Screen.height)
            : Mathf.Max(0.01f, _camera.aspect);
        float horizontalFov = 2f * Mathf.Atan(Mathf.Tan(verticalFov * 0.5f) * screenAspect);

        Vector3 scale = _fixedViewTarget.lossyScale;
        float halfWidth = Mathf.Abs(scale.x) * 0.5f;
        float halfHeight = Mathf.Abs(scale.y) * 0.5f;
        float verticalDistance = halfHeight / Mathf.Tan(verticalFov * 0.5f);
        float horizontalDistance = halfWidth / Mathf.Tan(horizontalFov * 0.5f);
        float distance = Mathf.Max(verticalDistance, horizontalDistance) * FixedViewPadding;
        distance = Mathf.Max(distance, _camera.nearClipPlane + 0.1f);

        cameraTransform.SetPositionAndRotation(
            surfaceCenter + surfaceNormal * distance,
            Quaternion.LookRotation(-surfaceNormal, _fixedViewTarget.up));
    }

    private void RefreshDrawingFadeCandidates()
    {
        _nextDrawingCandidateRefreshAt = Time.unscaledTime + DrawingCandidateRefreshSeconds;
        CharacterRig[] rigs = FindObjectsByType<CharacterRig>(FindObjectsSortMode.None);
        var liveRigs = new HashSet<CharacterRig>();

        for (int i = 0; i < rigs.Length; i++)
        {
            CharacterRig rig = rigs[i];
            if (rig == null || rig.VisualRoot == null || !rig.gameObject.activeInHierarchy)
            {
                continue;
            }

            liveRigs.Add(rig);
            if (_drawingFades.TryGetValue(rig, out CharacterDitherFade existing))
            {
                if (existing.VisualRoot == rig.VisualRoot) continue;
                existing.Dispose();
            }

            _drawingFades[rig] = new CharacterDitherFade(rig.VisualRoot);
        }

        _drawingStaleRigs.Clear();
        foreach (KeyValuePair<CharacterRig, CharacterDitherFade> pair in _drawingFades)
        {
            if (pair.Key == null || !liveRigs.Contains(pair.Key))
                _drawingStaleRigs.Add(pair.Key);
        }

        for (int i = 0; i < _drawingStaleRigs.Count; i++)
        {
            CharacterRig rig = _drawingStaleRigs[i];
            if (_drawingFades.TryGetValue(rig, out CharacterDitherFade fade)) fade.Dispose();
            _drawingFades.Remove(rig);
            _drawingLastOccludedAt.Remove(rig);
        }
    }

    private void UpdateDrawingOcclusionFades()
    {
        if (!TryGetCanvasScreenRect(out Rect canvasRect, out float canvasDepth))
        {
            SetAllDrawingFades(false);
            return;
        }

        float now = Time.unscaledTime;
        foreach (KeyValuePair<CharacterRig, CharacterDitherFade> pair in _drawingFades)
        {
            CharacterRig rig = pair.Key;
            CharacterDitherFade fade = pair.Value;
            Bounds worldBounds = default;
            bool hasWorldBounds = rig != null && fade.TryGetWorldBounds(out worldBounds);
            bool insideRearFadeZone = hasWorldBounds && IntersectsRearFadeZone(worldBounds);
            bool blocksCanvas = hasWorldBounds
                && fade.TryGetScreenBounds(_camera, out Rect characterRect, out float characterDepth)
                && characterDepth < canvasDepth - 0.02f
                && HasMeaningfulScreenOverlap(canvasRect, characterRect);
            bool occluding = insideRearFadeZone || blocksCanvas;

            if (occluding) _drawingLastOccludedAt[rig] = now;
            bool withinLinger = _drawingLastOccludedAt.TryGetValue(rig, out float lastSeen)
                && now - lastSeen <= DrawingOcclusionLingerSeconds;
            fade.SetFaded(occluding || withinLinger);
        }
    }

    /// <summary>
    /// 카메라 바로 뒤에서 외형이 카메라 평면을 뚫고 들어오기 전에 미리 페이드합니다.
    /// 카메라 로컬 축으로 판정하므로 시점 방향이 바뀌어도 구역은 항상 시야 반대편만 향합니다.
    /// </summary>
    private bool IntersectsRearFadeZone(Bounds worldBounds)
    {
        if (_camera == null) return false;

        Transform cameraTransform = _camera.transform;
        Vector3 center = worldBounds.center;
        Vector3 extents = worldBounds.extents;
        Vector3 localMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 localMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            Vector3 corner = center + Vector3.Scale(extents, new Vector3(x, y, z));
            Vector3 local = cameraTransform.InverseTransformPoint(corner);
            localMin = Vector3.Min(localMin, local);
            localMax = Vector3.Max(localMax, local);
        }

        return localMax.x >= -DrawingRearFadeHalfWidth
            && localMin.x <= DrawingRearFadeHalfWidth
            && localMax.y >= -DrawingRearFadeHalfHeight
            && localMin.y <= DrawingRearFadeHalfHeight
            && localMax.z >= -DrawingRearFadeDepth
            && localMin.z <= 0f;
    }

    private bool TryGetCanvasScreenRect(out Rect screenRect, out float depth)
    {
        screenRect = default;
        depth = 0f;
        if (_camera == null || _fixedViewTarget == null)
        {
            return false;
        }

        Vector3[] corners =
        {
            _fixedViewTarget.TransformPoint(new Vector3(-0.5f, -0.5f, 0f)),
            _fixedViewTarget.TransformPoint(new Vector3(0.5f, -0.5f, 0f)),
            _fixedViewTarget.TransformPoint(new Vector3(-0.5f, 0.5f, 0f)),
            _fixedViewTarget.TransformPoint(new Vector3(0.5f, 0.5f, 0f)),
        };

        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 point = _camera.WorldToScreenPoint(corners[i]);
            if (point.z <= _camera.nearClipPlane) return false;
            minX = Mathf.Min(minX, point.x);
            minY = Mathf.Min(minY, point.y);
            maxX = Mathf.Max(maxX, point.x);
            maxY = Mathf.Max(maxY, point.y);
        }

        Vector3 center = _camera.WorldToScreenPoint(_fixedViewTarget.position);
        if (center.z <= _camera.nearClipPlane || maxX <= minX || maxY <= minY) return false;

        depth = center.z;
        screenRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
        return true;
    }

    private static bool HasMeaningfulScreenOverlap(Rect canvas, Rect character)
    {
        float width = Mathf.Min(canvas.xMax, character.xMax) - Mathf.Max(canvas.xMin, character.xMin);
        float height = Mathf.Min(canvas.yMax, character.yMax) - Mathf.Max(canvas.yMin, character.yMin);
        if (width <= 0f || height <= 0f) return false;

        float overlapArea = width * height;
        float referenceArea = Mathf.Min(canvas.width * canvas.height, character.width * character.height);
        return overlapArea >= DrawingMinimumOverlapPixels
            && overlapArea >= referenceArea * DrawingMinimumOverlapRatio;
    }

    private void SetAllDrawingFades(bool enabled, bool immediate = false)
    {
        foreach (CharacterDitherFade fade in _drawingFades.Values)
            fade.SetFaded(enabled, immediate);
        if (!enabled) _drawingLastOccludedAt.Clear();
    }

    private void TickDrawingFades()
    {
        foreach (CharacterDitherFade fade in _drawingFades.Values)
            fade.Tick(Time.unscaledDeltaTime);
    }

    private void DisposeDrawingFades()
    {
        foreach (CharacterDitherFade fade in _drawingFades.Values) fade.Dispose();
        _drawingFades.Clear();
        _drawingLastOccludedAt.Clear();
        _drawingStaleRigs.Clear();
    }

    /// <summary>조준 여부에 따라 시야각을 목표값 쪽으로 한 프레임 섞습니다.
    ///
    /// 전략이 아니라 여기서 하는 이유: 조준을 <b>풀 때도</b> 부드럽게 돌아와야 하는데,
    /// 전략의 <c>Exit</c>는 한 번만 불려서 되돌아오는 과정을 그릴 수 없습니다. 양쪽 시점을
    /// 모두 보는 이곳에서 목표값만 바꾸면 들어갈 때와 나올 때가 같은 코드로 처리됩니다.</summary>
    private void ApplyFieldOfView(float deltaTime)
    {
        if (_camera == null)
        {
            return;
        }

        float target = CurrentMode == eCameraViewMode.Aim
            ? _aimFieldOfView
            : _defaultFieldOfView;

        _camera.fieldOfView = _aimZoomSpeed <= 0f
            ? target
            : Mathf.Lerp(
                _camera.fieldOfView,
                target,
                Mathf.Clamp01(_aimZoomSpeed * deltaTime));
    }

    private void OnDisable()
    {
        SetAllDrawingFades(false, immediate: true);
        DisposeDrawingFades();
        _fixedViewTarget = null;
        _currentStrategy?.Exit(_context);

        // 조준 중에 씬을 벗어나면 확대된 화면이 그대로 남습니다. 다음 씬이 같은 카메라를
        // 쓰면 이유 없이 좁은 시야로 시작하므로 여기서 되돌립니다.
        if (_camera != null && _isInitialized)
        {
            _camera.fieldOfView = _defaultFieldOfView;
        }

        if (ReferenceEquals(Local, this))
        {
            Local = null;
        }

        UnlockCursor();
    }

    public void SwitchMode(eCameraViewMode mode)
    {
        if (!_isInitialized)
        {
            _initialMode = mode;
            return;
        }

        ICameraViewStrategy nextStrategy = mode switch
        {
            eCameraViewMode.FirstPerson => _firstPersonStrategy,
            eCameraViewMode.ThirdPerson => _thirdPersonStrategy,
            eCameraViewMode.Aim => _aimStrategy,
            _ => throw new ArgumentOutOfRangeException(
                nameof(mode), mode, "지원하지 않는 카메라 시점입니다.")
        };

        if (_currentStrategy == nextStrategy)
        {
            return;
        }

        _currentStrategy?.Exit(_context);
        _currentStrategy = nextStrategy;
        _currentStrategy.Enter(_context);
    }

    private void ValidateConfiguration()
    {
        if (_camera == null)
        {
            throw new InvalidOperationException("플레이어 카메라가 연결되지 않았습니다.");
        }

        if (_target == null)
        {
            throw new InvalidOperationException("카메라가 추적할 대상이 연결되지 않았습니다.");
        }

        if (_visibility == null)
        {
            throw new InvalidOperationException("1인칭 모델 표시 제어기가 연결되지 않았습니다.");
        }
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private static void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
