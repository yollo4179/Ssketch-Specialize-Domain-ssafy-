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

    /// <summary>폭발 등 외력으로 받은 수평 속도입니다. 매 프레임 감쇠합니다.</summary>
    private Vector3 _externalVelocity;

    /// <summary>직전 프레임에 입력으로 실제 이동한 수평 속도입니다. 넉백을 받을 때
    /// 관성으로 이어붙이는 데 씁니다.</summary>
    private Vector3 _lastMoveVelocity;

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
        _externalVelocity = Vector3.zero;
        _lastMoveVelocity = Vector3.zero;
    }

    /// <summary>
    /// 폭발이나 피격 같은 외력을 속도 변화로 받습니다.
    ///
    /// CharacterController는 Rigidbody 힘(AddForce)을 받지 못하므로 넉백을 이 경로로
    /// 표현합니다. 수평 성분은 감쇠되는 외력 속도로 쌓고, 수직 성분은 기존 낙하 속도에
    /// 직접 더해 중력이 자연스럽게 포물선을 그리게 합니다.
    /// </summary>
    public void ApplyImpulse(Vector3 velocityChange)
    {
        ThrowIfNotConfigured();

        // 폭발 직전까지 달리던 속도를 먼저 이어붙입니다. 이 프로젝트의 이동은 입력
        // 기반이라 관성이 없어서, 기절로 입력이 끊기는 순간 달리던 속도가 사라집니다.
        // 그러면 앞으로 달리다 왼쪽에서 맞아도 "앞+오른쪽"이 아니라 오른쪽으로만
        // 날아가 부자연스럽습니다.
        //
        // 이미 넉백 중이면 입력이 막혀 _lastMoveVelocity가 0이므로 중복으로 더해지지
        // 않습니다.
        _externalVelocity += _lastMoveVelocity * _config.KnockbackMomentumRetention;

        _externalVelocity += Vector3.ProjectOnPlane(velocityChange, Vector3.up);
        _verticalVelocity += velocityChange.y;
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

        // 넉백을 받을 때 이어붙일 수 있도록 이번 프레임의 입력 이동 속도를 기억합니다.
        _lastMoveVelocity = direction * speed;

        // 외력 속도를 더해 넉백을 반영하고, 매 프레임 감쇠시킵니다.
        _controller.Move((direction * speed + _externalVelocity) * deltaTime);

        if (_externalVelocity.sqrMagnitude > 0f)
        {
            _externalVelocity = Vector3.MoveTowards(
                _externalVelocity, Vector3.zero, _config.KnockbackDamping * deltaTime);
        }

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
