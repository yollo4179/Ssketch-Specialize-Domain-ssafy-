using System;
using UnityEngine;

public sealed class CharacterMotor : MonoBehaviour
{
    private CharacterController _controller;
    private Transform _visualRoot;
    private Transform _cameraTransform;
    private PlayerMovementConfig _config;
    private float _verticalVelocity;
    private bool _isCarrying;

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
        _isCarrying = false;
    }

    /// <summary>
    /// 무거운 물체를 든 상태인지 알려 이동속도 배율 적용 여부를 결정합니다.
    /// CharacterMotor는 그것이 그림인지 상자인지 모르며 들었는지 여부만 사용합니다.
    /// 그림 소지 판정은 PlayerInteractor가 매 프레임 전달합니다.
    /// </summary>
    public void SetCarrying(bool isCarrying)
    {
        _isCarrying = isCarrying;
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

        // 그림을 든 동안 감속합니다(기획서 2.2.1). 지상/공중 모두 MoveHorizontal을
        // 거치므로 여기 한 곳에서 곱하면 점프 중에도 동일하게 적용됩니다.
        if (_isCarrying)
        {
            speed *= _config.CarrySpeedMultiplier;
        }

        _controller.Move(direction * speed * deltaTime);

        // 캐릭터가 바라볼 방향입니다. 카메라 정렬 모드에서는 이동 여부와 무관하게 항상
        // 카메라 방향을 봅니다 — 무기는 화면 중앙으로 발사되므로(WeaponAiming) 몸도
        // 같은 곳을 봐야 3인칭에서 조준과 자세가 어긋나지 않습니다.
        Vector3 facing = _config.FaceCameraDirection ? cameraForward : direction;

        if (facing.sqrMagnitude <= _config.MovementThreshold)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(
            facing,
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
