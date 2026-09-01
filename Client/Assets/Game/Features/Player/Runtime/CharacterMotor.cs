using System;
using UnityEngine;

public sealed class CharacterMotor : MonoBehaviour
{
    private CharacterController _controller;
    private Transform _visualRoot;
    private Transform _cameraTransform;

    /// <summary>프리룩(휠클릭) 중인지 묻습니다. 카메라 컨트롤러는 카메라에 붙어 있으므로
    /// 이미 들고 있는 카메라 트랜스폼에서 가져옵니다.
    ///
    /// <b>Configure 시점에 캐싱하면 안 됩니다.</b> InGameEntryPoint가 모터를 설정한 <b>뒤에</b>
    /// 카메라 컨트롤러를 붙이기 때문에, 그때는 아직 없어서 null이 잡힙니다 — 실제로 프리룩이
    /// 통째로 동작하지 않았습니다. 처음 쓸 때 찾습니다.</summary>
    private PlayerCameraController _cameraController;
    private bool _cameraControllerResolved;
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
        _cameraController = null;
        _cameraControllerResolved = false;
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

        // 프리룩(휠클릭) 중에는 화면만 돌고 캐릭터는 그대로 있어야 합니다. 그래서 이동
        // 기준축도 카메라가 아니라 <b>캐릭터가 보는 방향</b>으로 바꿉니다 — 안 그러면
        // 화면을 돌리는 동안 W가 가리키는 방향이 같이 돌아가 조작이 뒤틀립니다.
        bool freeLook = ResolveCameraController() != null && _cameraController.IsFreeLookActive;
        Transform basis = freeLook ? _visualRoot : _cameraTransform;

        Vector3 cameraForward = Vector3.ProjectOnPlane(
            basis.forward,
            Vector3.up).normalized;
        Vector3 cameraRight = Vector3.ProjectOnPlane(
            basis.right,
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
        // 프리룩 중에는 방향을 아예 건드리지 않습니다.
        if (freeLook)
        {
            return;
        }

        // 캐릭터가 바라볼 방향입니다.
        //
        // 1인칭은 <b>항상</b> 카메라를 봅니다 — 시점이 곧 캐릭터의 시선입니다.
        // 3인칭은 설정에 따릅니다:
        //   끔(기본) = 이동하는 쪽을 본다. D를 누르면 화면은 그대로고 캐릭터만 오른쪽으로
        //              돌아 걸어갑니다.
        //   켬       = 이동과 무관하게 늘 카메라 쪽을 본다(슈터식). 조준선과 자세가 안
        //              어긋나는 대신, 옆으로 걸으면 게걸음이 됩니다.
        bool firstPerson = ResolveCameraController() != null
            && _cameraController.CurrentMode == eCameraViewMode.FirstPerson;
        Vector3 facing = (firstPerson || _config.FaceCameraDirection)
            ? cameraForward
            : direction;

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

    private PlayerCameraController ResolveCameraController()
    {
        if (!_cameraControllerResolved)
        {
            _cameraController = _cameraTransform.GetComponent<PlayerCameraController>();
            _cameraControllerResolved = _cameraController != null;
        }

        return _cameraController;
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
