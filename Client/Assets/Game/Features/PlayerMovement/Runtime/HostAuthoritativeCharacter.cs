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
    public float StunRemaining => _stunnable != null ? _stunnable.StunRemaining : 0f;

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
        _motor.SimulateAuthoritative(
            incapacitated ? Vector2.zero : command.Move,
            command.AimYawDegrees,
            !incapacitated && command.IsSprinting,
            !incapacitated && command.JumpPressed,
            fixedDeltaTime,
            !incapacitated && command.IsAiming);

        if (_animator != null)
        {
            _animator.SetMovement(command.Move, command.IsSprinting);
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
