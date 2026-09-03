using System;
using UnityEngine;

/// <summary>
/// 로컬 캐릭터의 상태를 읽어 <see cref="IPlayerMovementService"/>에 올립니다.
/// </summary>
/// <remarks>
/// <b>이동을 계산하지 않습니다.</b> <see cref="CharacterMotor"/>와 상태 머신이 이미 움직인
/// 결과를 읽기만 합니다. Jira가 클라이언트 몫으로 준 것도 "실제 Transform/Controller에서
/// Position, Yaw, Velocity 추출"이지 이동 로직이 아닙니다.
///
/// 그래서 기존 Player 모듈의 어떤 파일도 고치지 않습니다. 이 컴포넌트를 떼면 게임은
/// 그대로 돌아가고 상태만 나가지 않습니다.
///
/// <c>Update</c>가 아니라 <c>LateUpdate</c>에서 읽습니다 — 이동과 회전이 모두 끝난 뒤의
/// 값이어야 원격에서 한 프레임 뒤처지지 않습니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class LocalCharacterStateReporter : MonoBehaviour
{
    /// <summary>수직 속도가 이 값을 넘으면 상승, 음수 쪽으로 넘으면 낙하로 봅니다.</summary>
    private const float VerticalMotionThreshold = 0.2f;

    private IPlayerMovementService _movement;
    private CharacterController _controller;
    private Transform _visualRoot;
    private PlayerMovementConfig _movementConfig;
    private PlayerInputReader _inputReader;

    private CharacterActionState _actionState;
    private ushort _actionSequence;
    private uint _actionStartTick;
    private Vector3 _previousPosition;
    private bool _hasPreviousPosition;

    /// <summary>
    /// 조립합니다. <paramref name="inputReader"/>는 없어도 됩니다 — 없으면 달리기 여부를
    /// 속력에서 추정합니다.
    /// </summary>
    public void Configure(
        IPlayerMovementService movement,
        CharacterController controller,
        Transform visualRoot,
        PlayerMovementConfig movementConfig,
        PlayerInputReader inputReader = null)
    {
        _movement = movement ?? throw new ArgumentNullException(nameof(movement));
        _controller = controller ? controller : throw new ArgumentNullException(nameof(controller));
        _visualRoot = visualRoot ? visualRoot : throw new ArgumentNullException(nameof(visualRoot));
        _movementConfig = movementConfig
            ? movementConfig
            : throw new ArgumentNullException(nameof(movementConfig));
        _inputReader = inputReader;
        _previousPosition = transform.position;
        _hasPreviousPosition = true;
    }

    /// <summary>
    /// 순간 동작을 시작합니다. 같은 동작을 다시 부르면 순번이 올라가 원격에서 다시 재생됩니다.
    /// </summary>
    /// <remarks>
    /// 상호작용은 <b>서버가 확정한 뒤</b> 부르십시오. 요청 시점에 부르면 거절당한 동작이
    /// 남의 화면에서 재생됩니다.
    /// </remarks>
    public void PlayAction(CharacterActionState action)
    {
        if (_movement == null) return;

        _actionState = action;
        _actionSequence = unchecked((ushort)(_actionSequence + 1));

        // 0은 "아직 없음"이라 건너뜁니다 — 원격이 첫 동작을 놓치지 않게 합니다.
        if (_actionSequence == 0) _actionSequence = 1;

        _actionStartTick = _movement.ClientTick;
    }

    /// <summary>동작을 끝냅니다. 순번은 올리지 않습니다.</summary>
    public void ClearAction() => _actionState = CharacterActionState.None;

    private void LateUpdate()
    {
        if (_movement == null || _controller == null) return;

        Vector3 position = transform.position;
        Vector3 velocity = MeasureVelocity(position, Time.deltaTime);

        _movement.PublishLocalState(new CharacterState(
            position,
            _visualRoot.eulerAngles.y,
            velocity,
            ResolveFlags(),
            _actionState,
            _actionSequence,
            _actionStartTick));
    }

    /// <summary>
    /// 이번 프레임에 실제로 이동한 거리를 속도로 환산합니다.
    /// </summary>
    /// <remarks>
    /// <see cref="CharacterMotor"/>는 수평 이동과 중력을 각각 <c>Move</c>로 적용합니다.
    /// 이때 <see cref="CharacterController.velocity"/>만 읽으면 마지막 수직 이동 기준으로
    /// 수평 속도가 사라질 수 있어, 원격 캐릭터는 위치만 움직이고 Idle 애니메이션에
    /// 머뭅니다. Transform 차이는 두 Move와 충돌 결과가 모두 반영된 최종 속도입니다.
    /// </remarks>
    private Vector3 MeasureVelocity(Vector3 position, float deltaTime)
    {
        if (!_hasPreviousPosition || deltaTime <= Mathf.Epsilon)
        {
            _previousPosition = position;
            _hasPreviousPosition = true;
            return Vector3.zero;
        }

        Vector3 velocity = (position - _previousPosition) / deltaTime;
        _previousPosition = position;
        return velocity;
    }

    private CharacterStateFlags ResolveFlags()
    {
        CharacterStateFlags flags = CharacterStateFlags.None;

        bool grounded = _controller.isGrounded;
        if (grounded) flags |= CharacterStateFlags.Grounded;

        // 공중에서만 상승/낙하를 구분합니다. 접지 상태에서는 CharacterController가 바닥에
        // 붙이려고 작은 음수 속도를 계속 넣으므로, 그걸 낙하로 보면 서 있는 동안 계속
        // Fall 애니메이션이 됩니다.
        if (!grounded)
        {
            float verticalSpeed = _controller.velocity.y;
            if (verticalSpeed > VerticalMotionThreshold) flags |= CharacterStateFlags.Jumping;
            else if (verticalSpeed < -VerticalMotionThreshold) flags |= CharacterStateFlags.Falling;
        }

        if (IsSprinting()) flags |= CharacterStateFlags.Sprinting;

        return flags;
    }

    /// <summary>
    /// 입력을 읽을 수 있으면 로컬 Animator와 같은 근거를 씁니다. 없으면 수평 속력으로
    /// 추정합니다 — 벽에 막혀 속력이 0이면 달리기로 보이지 않지만, 그 순간 원격에서도
    /// 이동이 없으므로 표시상 차이가 없습니다.
    /// </summary>
    private bool IsSprinting()
    {
        if (_inputReader != null)
        {
            // OfflinePlayerController와 PlayerInteractor도 매 프레임 각자 읽습니다.
            // ReadFrame은 현재 입력 상태를 조회할 뿐이라 여러 번 불러도 안전합니다.
            PlayerInputFrame frame = _inputReader.ReadFrame();
            return frame.GetState(ePlayerInputAction.Run) != eKeyState.None;
        }

        Vector3 velocity = _controller.velocity;
        float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        float threshold = (_movementConfig.WalkSpeed + _movementConfig.RunSpeed) * 0.5f;
        return horizontalSpeed > threshold;
    }
}
