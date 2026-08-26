using System;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerCameraController : MonoBehaviour
{
    [SerializeField] private Camera _camera;
    [SerializeField] private Transform _target;
    [SerializeField] private LocalFirstPersonVisibility _visibility;
    [SerializeField] private eCameraViewMode _initialMode = eCameraViewMode.ThirdPerson;
    [SerializeField] private float _lookSensitivity = 0.12f;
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

    public eCameraViewMode CurrentMode => _currentStrategy?.Mode ?? _initialMode;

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
        LockCursor();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (keyboard != null)
        {
            if (keyboard.f1Key.wasPressedThisFrame)
            {
                SwitchMode(eCameraViewMode.FirstPerson);
            }

            if (keyboard.f2Key.wasPressedThisFrame)
            {
                SwitchMode(eCameraViewMode.ThirdPerson);
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                UnlockCursor();
            }
        }

        if (mouse != null
            && mouse.leftButton.wasPressedThisFrame
            && Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }

        if (mouse == null || Cursor.lockState != CursorLockMode.Locked)
        {
            return;
        }

        Vector2 lookDelta = mouse.delta.ReadValue() * _lookSensitivity;
        _yaw += lookDelta.x;
        _pitch = Mathf.Clamp(
            _pitch - lookDelta.y,
            _minimumPitch,
            _maximumPitch);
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
