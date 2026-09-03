using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public sealed class PlayerCameraController : MonoBehaviour
{
    [SerializeField] private Camera _camera;
    [SerializeField] private Transform _target;
    [SerializeField] private LocalFirstPersonVisibility _visibility;
    [SerializeField] private eCameraViewMode _initialMode = eCameraViewMode.ThirdPerson;

    /// <summary>1인칭/3인칭 전환 키입니다. 코드 수정 없이 바꿀 수 있도록 노출합니다.
    /// F1/F2는 시점을 직접 지정하고, ViewToggle 키는 둘을 번갈아 전환합니다.</summary>
    [SerializeField] private Key _firstPersonKey = Key.F1;
    [SerializeField] private Key _thirdPersonKey = Key.F2;
    [SerializeField] private Key _viewToggleKey = Key.V;
    [Tooltip("누르고 있는 동안 캐릭터는 그대로 두고 화면만 돌립니다(프리룩). 떼면 시점이 "
        + "원래 자리로 돌아옵니다.")]
    [SerializeField] private eFreeLookButton _freeLookButton = eFreeLookButton.Middle;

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

    private CameraStrategyContext _context;
    private ICameraViewStrategy _firstPersonStrategy;
    private ICameraViewStrategy _thirdPersonStrategy;
    private ICameraViewStrategy _currentStrategy;
    private float _yaw;
    private float _pitch = 12f;
    private bool _isInitialized;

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

    /// <summary>전체 화면 UI(아침 평가 등)가 마우스를 써야 하는 동안 켭니다. 평소에는 좌클릭이
    /// 커서를 다시 잠그기 때문에, 이 게이트가 없으면 UI 버튼을 누르는 순간 커서가 사라집니다.
    /// OfflinePlayerController.SuppressBasicAttack과 같은 성격의 정적 게이트입니다.</summary>
    public static bool SuppressCursorLock { get; set; }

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

    private void InitializeStrategies()
    {
        if (_isInitialized)
        {
            return;
        }

        ValidateConfiguration();

        _context = new CameraStrategyContext(
            _camera.transform,
            _target,
            _visibility);

        _firstPersonStrategy = new FirstPersonCameraStrategy(
            _firstPersonOffset);
        _thirdPersonStrategy = new ThirdPersonCameraStrategy(
            _thirdPersonDistance,
            _thirdPersonPivotOffset,
            _thirdPersonCollisionRadius,
            _collisionMask);

        _yaw = _target.eulerAngles.y;
        _isInitialized = true;
        SwitchMode(_initialMode);
    }

    private void OnEnable()
    {
        if (SuppressCursorLock)
            UnlockCursor();
        else
            LockCursor();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (keyboard != null)
        {
            // PLAYER_CAMERA_RULES.md 기준대로 F1=1인칭 / F2=3인칭 직접 지정을 유지하고,
            // 나중에 추가된 단일 토글(기본 V)도 함께 남겨 둡니다.
            if (keyboard[_firstPersonKey].wasPressedThisFrame)
            {
                SwitchMode(eCameraViewMode.FirstPerson);
            }
            else if (keyboard[_thirdPersonKey].wasPressedThisFrame)
            {
                SwitchMode(eCameraViewMode.ThirdPerson);
            }
            else if (keyboard[_viewToggleKey].wasPressedThisFrame)
            {
                SwitchMode(CurrentMode == eCameraViewMode.FirstPerson
                    ? eCameraViewMode.ThirdPerson
                    : eCameraViewMode.FirstPerson);
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                UnlockCursor();
            }
        }

        if (SuppressCursorLock)
        {
            // UI가 마우스를 쓰는 동안에는 커서를 풀어두고 시점 회전도 멈춘다.
            if (Cursor.lockState != CursorLockMode.None)
            {
                UnlockCursor();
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

        UpdateFreeLook(mouse);

        Vector2 lookDelta = mouse.delta.ReadValue() * _lookSensitivity;
        _yaw += lookDelta.x;
        _pitch = Mathf.Clamp(
            _pitch - lookDelta.y,
            _minimumPitch,
            _maximumPitch);

        ReturnFromFreeLook();
    }

    private ButtonControl FreeLookControl(Mouse mouse)
    {
        switch (_freeLookButton)
        {
            case eFreeLookButton.Left: return mouse.leftButton;
            case eFreeLookButton.Right: return mouse.rightButton;
            default: return mouse.middleButton;
        }
    }

    private void UpdateFreeLook(Mouse mouse)
    {
        ButtonControl button = FreeLookControl(mouse);

        if (button.wasPressedThisFrame)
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
        else if (button.wasReleasedThisFrame && _isFreeLookHeld)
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
            return;
        }

        Quaternion lookRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        _currentStrategy?.Tick(_context, lookRotation, Time.deltaTime);
    }

    private void OnDisable()
    {
        _currentStrategy?.Exit(_context);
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
