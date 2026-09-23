using System;
using UnityEngine;

/// <summary>
/// 실제 Unity 캐릭터를 <see cref="HostWorldSimulation"/> actor 계약에 연결합니다.
/// 입력 수집과 네트워크는 모르며, 확정된 tick 입력만 모터에 전달합니다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterMotor))]
public sealed class HostAuthoritativeCharacter : MonoBehaviour, IHostAuthoritativeActor
{
    [SerializeField] private uint _entityIdentifier;

    private CharacterMotor _motor;
    private PlayerAnimatorDriver _animator;
    private StunnableActor _stunnable;
    private bool _configured;

    public uint EntityIdentifier => _entityIdentifier;
    public uint StateRevision { get; private set; }
    public HostResolvedInput LastResolvedInput { get; private set; }
    public bool IsIncapacitated => _stunnable != null && _stunnable.IsIncapacitated;

    /// <summary>모터가 확정한 몸의 yaw(도)입니다. 공격 방향은 카메라가 아니라 이 값을
    /// 기준으로 삼습니다(S15P21D204-425).</summary>
    public float VisualYaw => _motor != null ? _motor.VisualYaw : transform.eulerAngles.y;
    /// <summary>
    /// 스냅샷에 실을 "조작 못 받는 남은 시간"입니다. 날아가는 중이면 착지할 때 걸
    /// 예정인 시간을 알려 줍니다 — <see cref="StunnableActor.IncapacitatedRemaining"/>
    /// 주석을 보십시오.
    /// </summary>
    public float StunRemaining =>
        _stunnable != null ? _stunnable.IncapacitatedRemaining : 0f;

    /// <summary>Fire/상호작용처럼 모터 밖의 호스트 규칙이 같은 tick 입력을 소비할 경계입니다.</summary>
    public event Action<HostAuthoritativeCharacter, HostResolvedInput> InputResolved;

    public void Configure(
        uint entityIdentifier,
        CharacterMotor motor,
        PlayerAnimatorDriver animator = null)
    {
        if (entityIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(entityIdentifier));

        _entityIdentifier = entityIdentifier;
        _motor = motor ? motor : throw new ArgumentNullException(nameof(motor));
        if (!_motor.IsConfigured)
            throw new InvalidOperationException("Host actor를 등록하기 전에 CharacterMotor를 설정해야 합니다.");
        _animator = animator;
        _stunnable = GetComponent<StunnableActor>();
        StateRevision = 0;
        LastResolvedInput = default;
        _configured = true;
    }

    public void Simulate(in HostResolvedInput input, float fixedDeltaTime)
    {
        ThrowIfNotConfigured();
        HostInputCommand command = input.Command;
        bool wasGrounded = _motor.IsGrounded;

        bool incapacitated = IsIncapacitated;
        uint recoveryVersion = _motor.RecoveryVersion;
        _motor.SimulateAuthoritative(
            incapacitated ? Vector2.zero : command.Move,
            command.AimYawDegrees,
            !incapacitated && command.IsSprinting,
            !incapacitated && command.JumpPressed,
            fixedDeltaTime,
            !incapacitated && command.IsAiming);

        if (_motor.RecoveryVersion != recoveryVersion)
        {
            HasPendingTeleport = true;
            AdvanceStateRevision();
        }

        if (_animator != null)
        {
            _animator.SetStunned(incapacitated);
            _animator.SetMovement(
                incapacitated ? Vector2.zero : command.Move,
                !incapacitated && command.IsSprinting);
            if (command.JumpPressed && wasGrounded)
                _animator.TriggerJump();
            else if (!wasGrounded && _motor.IsGrounded)
                _animator.TriggerGrounded();
        }

        LastResolvedInput = input;
        InputResolved?.Invoke(this, input);
    }

    public CharacterMotorState CaptureMotorState()
    {
        ThrowIfNotConfigured();
        return _motor.CaptureState();
    }

    /// <summary>
    /// 다음 snapshot 한 번이 <c>Teleport</c>로 표시돼야 하는지입니다.
    ///
    /// 표시하지 않으면 받는 쪽이 이 이동을 <b>정상 이동으로 착각</b>합니다. 로컬은 보정
    /// offset을 걸어 캐릭터를 원래 자리로 끌고 가려 하고, 원격은 옛 위치와 새 위치를
    /// 보간해 지도를 가로질러 미끄러집니다.
    /// </summary>
    public bool HasPendingTeleport { get; private set; }

    /// <summary>
    /// 이 액터를 지정한 자리로 옮깁니다. <b>호스트에서만</b> 부릅니다 — 권위 위치를
    /// 직접 바꾸는 조작입니다.
    ///
    /// 속도를 모두 0으로 지웁니다. 남겨 두면 도착하자마자 직전 뜀박질 속도로 미끄러지고,
    /// 외력(넉백)이 남아 있으면 집 밖으로 밀려납니다.
    /// </summary>
    public void TeleportTo(Vector3 position, float yawDegrees)
    {
        ThrowIfNotConfigured();

        CharacterMotorState before = _motor.CaptureState();
        _motor.RestoreState(new CharacterMotorState(
            position,
            yawDegrees,
            Vector3.zero,
            Vector3.zero,
            isGrounded: true,
            isCarrying: before.IsCarrying));

        HasPendingTeleport = true;
        AdvanceStateRevision();
    }

    /// <summary>
    /// teleport 표시를 <b>실제로 전송되는 snapshot에서만</b> 소비합니다.
    ///
    /// 호스트는 tick마다 snapshot을 만들지만 stride마다 하나씩만 보냅니다. 만들 때마다
    /// 지우면 보내지 않는 frame에서 표시가 사라져, 정작 전송되는 snapshot은 순간이동을
    /// 알리지 못합니다.
    /// </summary>
    public bool ConsumePendingTeleport()
    {
        if (!HasPendingTeleport) return false;
        HasPendingTeleport = false;
        return true;
    }

    /// <summary>운반·기절·teleport처럼 구조적 상태가 바뀌었음을 snapshot에 표시합니다.</summary>
    public uint AdvanceStateRevision()
    {
        StateRevision = unchecked(StateRevision + 1u);
        if (StateRevision == 0) StateRevision = 1;
        return StateRevision;
    }

    private void ThrowIfNotConfigured()
    {
        if (!_configured || _motor == null)
            throw new InvalidOperationException("HostAuthoritativeCharacter가 설정되지 않았습니다.");
    }
}
