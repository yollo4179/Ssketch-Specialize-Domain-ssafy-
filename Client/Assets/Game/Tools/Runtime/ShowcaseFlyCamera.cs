using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 쇼케이스 씬에서 Play를 눌렀을 때 자유롭게 날아다니며 에셋을 보기 위한 카메라다.
/// GameInstance·AppServices에 의존하지 않으므로 빈 씬에서도 그냥 동작한다.
///
/// 이 프로젝트는 Active Input Handling이 New Input System 전용(activeInputHandler: 1)이라
/// 레거시 <c>Input.GetAxis</c>는 예외를 던진다. 그래서 InputSystem API만 쓴다.
/// </summary>
[DisallowMultipleComponent]
public sealed class ShowcaseFlyCamera : MonoBehaviour
{
    [Header("이동")]
    [Tooltip("기본 이동 속도(m/s)입니다.")]
    [SerializeField] private float _moveSpeed = 12f;

    [Tooltip("Shift를 누르고 있을 때 곱해지는 배수입니다.")]
    [SerializeField] private float _sprintMultiplier = 4f;

    [Header("시점")]
    [Tooltip("마우스 감도입니다. 오른쪽 버튼을 누르고 있는 동안만 회전합니다.")]
    [SerializeField] private float _lookSensitivity = 0.12f;

    [Tooltip("위아래로 꺾을 수 있는 최대 각도입니다.")]
    [SerializeField, Range(60f, 89f)] private float _maximumPitch = 88f;

    private float _yaw;
    private float _pitch;

    private void Start()
    {
        Vector3 angles = transform.eulerAngles;
        _yaw = angles.y;
        // eulerAngles는 0~360이라 그대로 쓰면 아래를 보던 카메라가 위로 튄다.
        _pitch = angles.x > 180f ? angles.x - 360f : angles.x;
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        // 에디터가 포커스를 잃었거나 장치가 없으면 아무것도 하지 않는다.
        if (keyboard == null)
            return;

        HandleLook(mouse);
        HandleMove(keyboard);
    }

    private void HandleLook(Mouse mouse)
    {
        if (mouse == null)
            return;

        bool looking = mouse.rightButton.isPressed;
        Cursor.lockState = looking ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !looking;

        if (!looking)
            return;

        Vector2 delta = mouse.delta.ReadValue();
        _yaw += delta.x * _lookSensitivity;
        _pitch -= delta.y * _lookSensitivity;
        _pitch = Mathf.Clamp(_pitch, -_maximumPitch, _maximumPitch);
        transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
    }

    private void HandleMove(Keyboard keyboard)
    {
        Vector3 direction = Vector3.zero;
        if (keyboard.wKey.isPressed) direction += Vector3.forward;
        if (keyboard.sKey.isPressed) direction += Vector3.back;
        if (keyboard.aKey.isPressed) direction += Vector3.left;
        if (keyboard.dKey.isPressed) direction += Vector3.right;
        if (keyboard.eKey.isPressed) direction += Vector3.up;
        if (keyboard.qKey.isPressed) direction += Vector3.down;

        if (direction == Vector3.zero)
            return;

        float speed = _moveSpeed;
        if (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
            speed *= _sprintMultiplier;

        // 대각선이 빨라지지 않도록 정규화한다.
        transform.Translate(
            direction.normalized * (speed * Time.deltaTime), Space.Self);
    }
}
