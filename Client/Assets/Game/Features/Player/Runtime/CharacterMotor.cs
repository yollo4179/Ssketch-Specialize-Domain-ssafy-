using System;
using UnityEngine;

public sealed class CharacterMotor : MonoBehaviour
{
    private CharacterController _controller;
    private Transform _visualRoot;
    private Transform _cameraTransform;
    private PlayerMovementConfig _config;
    private float _verticalVelocity;

    public bool IsGrounded => _controller != null && _controller.isGrounded;

    /// <summary>
    /// 충돌체, 화면에 보이는 모델, 카메라 기준축과 이동 설정을 연결합니다.
    /// CharacterMotor는 입력 장치를 모르며 전달받은 이동 벡터만 처리합니다.
    /// </summary>
    public void Configure(
        CharacterController controller,
        Transform visualRoot,
        Transform cameraTransform,
        PlayerMovementConfig config)
    {
        _controller = controller
            ? controller
            : throw new ArgumentNullException(nameof(controller));
        _visualRoot = visualRoot
            ? visualRoot
            : throw new ArgumentNullException(nameof(visualRoot));
        _cameraTransform = cameraTransform
            ? cameraTransform
            : throw new ArgumentNullException(nameof(cameraTransform));
        _config = config
            ? config
            : throw new ArgumentNullException(nameof(config));
        _verticalVelocity = 0f;
    }

    public void MoveHorizontal(
        Vector2 input,
        bool isRunning,
        float deltaTime)
    {
        ThrowIfNotConfigured();

        Vector3 cameraForward = Vector3.ProjectOnPlane(
            _cameraTransform.forward,
            Vector3.up).normalized;
        Vector3 cameraRight = Vector3.ProjectOnPlane(
            _cameraTransform.right,
            Vector3.up).normalized;
        Vector3 direction = cameraForward * input.y + cameraRight * input.x;
        float speed = isRunning ? _config.RunSpeed : _config.WalkSpeed;
        _controller.Move(direction * speed * deltaTime);

        if (direction.sqrMagnitude <= _config.MovementThreshold)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(
            direction,
            Vector3.up);
        _visualRoot.rotation = Quaternion.Slerp(
            _visualRoot.rotation,
            targetRotation,
            _config.RotationSpeed * deltaTime);
    }

    public void BeginJump()
    {
        ThrowIfNotConfigured();
        _verticalVelocity = Mathf.Sqrt(
            _config.JumpHeight * -2f * _config.Gravity);
    }

    public void MoveVertical(float deltaTime)
    {
        ThrowIfNotConfigured();

        if (_controller.isGrounded && _verticalVelocity < 0f)
        {
            _verticalVelocity = _config.GroundedVelocity;
        }

        _verticalVelocity += _config.Gravity * deltaTime;
        _controller.Move(Vector3.up * _verticalVelocity * deltaTime);
    }

    private void ThrowIfNotConfigured()
    {
        if (_controller == null || _visualRoot == null
            || _cameraTransform == null || _config == null)
        {
            throw new InvalidOperationException(
                "CharacterMotor가 설정되지 않았습니다.");
        }
    }
}
