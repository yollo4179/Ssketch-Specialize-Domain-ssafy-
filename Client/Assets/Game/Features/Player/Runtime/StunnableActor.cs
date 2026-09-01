using UnityEngine;

/// <summary>
/// 기절 타이머 + 블라스트(폭발) 넘어짐 추적을 갖는 컴포넌트입니다. 아직 무기/폭발
/// 시스템이 이식되지 않았지만, PlayerInteractor의 도둑질 중단 판정(CheckCarryDisruption)이
/// IsStunned/IsPhysicsTumbling을 참조하므로 먼저 이식합니다. RegisterBlastImpact 계열은
/// 나중에 무기 이식 시 실제로 호출되기 시작합니다.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class StunnableActor : MonoBehaviour
{
    public enum StunKind
    {
        Generic,
        Electric
    }

    [SerializeField] private float _maxLandingStun = 2f;
    [SerializeField] private float _stunSecondsPerMeter = 0.8f;
    [SerializeField] private float _minimumFallHeight = 0.5f;
    [SerializeField] private float _groundCheckDistance = 1.12f;

    public bool IsStunned => _stunRemaining > 0f;
    public float StunRemaining => _stunRemaining;
    public float LastLandingStun { get; private set; }
    public StunKind CurrentStunKind { get; private set; }

    /// <summary>블라스트 충격 등록부터 착지까지 true — 이 구간엔 회전 제약을 풀어서
    /// 넉백 토크가 실제로 몸을 굴립니다.</summary>
    public bool IsPhysicsTumbling { get; private set; }

    private float _stunRemaining;
    private bool _blastFallArmed;
    private bool _becameAirborne;
    private float _peakHeight;
    private float _blastStartedAt;
    private bool _justLandedFromBlast;
    private bool _justAppliedStun;
    private float _lastAppliedStunDuration;
    private RigidbodyConstraints _defaultConstraints;
    private Rigidbody _body;

    /// <summary>CharacterController로 움직이는 액터(플레이어)면 여기에 들어옵니다.
    /// 그 경우 Rigidbody 힘이 통하지 않으므로 넉백을 모터로 전달합니다.</summary>
    private CharacterMotor _motor;

    /// <summary>착지 시 시작할 기절 시간입니다.</summary>
    private float _pendingLandingStun;
    private bool _awaitingLanding;
    private bool _leftGroundSinceBlast;
    private float _blastArmedAt;

    /// <summary>이 시간 안에 지면을 벗어나지 못하면 뜨지 않은 것으로 보고 바로 기절합니다.</summary>
    private const float LandingGraceSeconds = 0.25f;

    /// <summary>어딘가에 끼어 착지하지 못할 때를 위한 안전망입니다.</summary>
    private const float LandingTimeoutSeconds = 6f;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _defaultConstraints = _body.constraints;
        _motor = GetComponent<CharacterMotor>();
    }

    /// <summary>Rigidbody가 아니라 CharacterMotor로 움직이는 액터인지입니다.
    /// 폭발 처리는 이 값을 보고 넉백 전달 경로를 고릅니다.</summary>
    public bool UsesMotorKnockback => _motor != null;

    /// <summary>폭발 임펄스를 속도로 바꿀 때 나누는 질량입니다. attachedRigidbody로는
    /// 찾을 수 없는 액터라도 컴포넌트로는 Rigidbody를 갖고 있으므로 그 값을 씁니다.</summary>
    public float BlastMass => _body != null ? _body.mass : 1f;

    /// <summary>CharacterController 구동 액터에게 폭발을 적용합니다.
    ///
    /// 기절은 즉시 걸지 않고 <b>착지할 때</b> 시작합니다 - 즉시 걸면 날아가는 도중에
    /// 시간이 흘러 착지 전에 풀려 버립니다. 날아가는 동안에는 조작만 막히고(입력 무시),
    /// 땅에 닿는 순간부터 기절 시간이 카운트됩니다.</summary>
    public void ApplyMotorBlast(Vector3 velocityChange, float stunSeconds)
    {
        if (_motor != null)
        {
            _motor.ApplyImpulse(velocityChange);
        }

        _pendingLandingStun = Mathf.Max(_pendingLandingStun, stunSeconds);
        _awaitingLanding = true;
        _leftGroundSinceBlast = false;
        _blastArmedAt = Time.time;
    }

    /// <summary>날아가는 중(착지 대기)인지입니다. 이 동안에는 기절 타이머가 아직 시작되지
    /// 않았지만 조작은 막혀야 합니다.</summary>
    public bool IsAwaitingLanding => _awaitingLanding;

    /// <summary>기절했거나 날아가는 중이라 조작을 받을 수 없는 상태입니다.</summary>
    public bool IsIncapacitated => IsStunned || _awaitingLanding;

    /// <summary>착지를 기다렸다가 그 시점에 기절을 시작합니다.</summary>
    private void UpdateLandingStun()
    {
        if (!_awaitingLanding || _motor == null)
        {
            return;
        }

        bool grounded = _motor.IsGrounded;
        float elapsed = Time.time - _blastArmedAt;

        if (!grounded)
        {
            _leftGroundSinceBlast = true;
        }

        bool landed = _leftGroundSinceBlast && grounded;

        // 폭발이 약해 아예 뜨지 않았거나(유예 안에 지면을 못 벗어남),
        // 어딘가에 걸려 영영 착지하지 못하는 경우를 위한 안전망입니다.
        bool neverTookOff = !_leftGroundSinceBlast && elapsed > LandingGraceSeconds;
        bool timedOut = elapsed > LandingTimeoutSeconds;

        if (!landed && !neverTookOff && !timedOut)
        {
            return;
        }

        _awaitingLanding = false;
        _leftGroundSinceBlast = false;
        ApplyStun(_pendingLandingStun);
        _pendingLandingStun = 0f;
    }

    public bool ConsumeJustLandedFromBlast()
    {
        bool value = _justLandedFromBlast;
        _justLandedFromBlast = false;
        return value;
    }

    public bool ConsumeJustAppliedStun(out float appliedDuration)
    {
        appliedDuration = _lastAppliedStunDuration;
        bool value = _justAppliedStun;
        _justAppliedStun = false;
        return value;
    }

    private void Update()
    {
        UpdateLandingStun();

        if (_stunRemaining > 0f)
        {
            _stunRemaining = Mathf.Max(0f, _stunRemaining - Time.deltaTime);
        }

        if (!_blastFallArmed)
        {
            return;
        }

        _peakHeight = Mathf.Max(_peakHeight, transform.position.y);
        bool grounded = IsGrounded();

        if (!grounded)
        {
            _becameAirborne = true;
        }

        if (_becameAirborne && grounded && Time.time - _blastStartedAt > 0.15f)
        {
            float fallHeight = Mathf.Max(0f, _peakHeight - transform.position.y);
            float landingStun = fallHeight >= _minimumFallHeight
                ? Mathf.Min(_maxLandingStun, fallHeight * _stunSecondsPerMeter)
                : 0f;
            LastLandingStun = landingStun;

            RestoreRotationConstraints();
            _justLandedFromBlast = true;

            if (landingStun > 0f)
            {
                ApplyStun(landingStun);
            }

            _blastFallArmed = false;
        }
        else if (!_becameAirborne && Time.time - _blastStartedAt > 0.25f)
        {
            RestoreRotationConstraints();
            _blastFallArmed = false;
        }
        else if (Time.time - _blastStartedAt > 10f)
        {
            RestoreRotationConstraints();
            _blastFallArmed = false;
        }
    }

    public void RegisterBlastImpact()
    {
        _blastFallArmed = true;
        _becameAirborne = false;
        _peakHeight = transform.position.y;
        _blastStartedAt = Time.time;

        if (_body != null)
        {
            _body.constraints = _defaultConstraints & ~RigidbodyConstraints.FreezeRotation;
            IsPhysicsTumbling = true;
        }
    }

    private void RestoreRotationConstraints()
    {
        if (_body == null)
        {
            return;
        }

        _body.constraints = _defaultConstraints;
        IsPhysicsTumbling = false;
    }

    /// <summary>PlayerInteractor가 무언가를 잡을 때 호출 — 잡는 순간 마침 블라스트로
    /// 공중에 떠 있었다면, 놓인/내려진 뒤 착지 판정이 잘못 발동하는 것을 막습니다.</summary>
    public void CancelBlastTracking()
    {
        _blastFallArmed = false;
        RestoreRotationConstraints();
    }

    public void ApplyStun(float duration, StunKind kind = StunKind.Generic)
    {
        duration = Mathf.Max(0f, duration);

        if (duration >= _stunRemaining)
        {
            CurrentStunKind = kind;
            _justAppliedStun = true;
            _lastAppliedStunDuration = duration;
        }

        _stunRemaining = Mathf.Max(_stunRemaining, duration);

        if (_body != null && !_body.isKinematic && duration >= 0.1f)
        {
            Vector3 velocity = _body.linearVelocity;
            _body.linearVelocity = new Vector3(
                velocity.x * 0.35f,
                velocity.y,
                velocity.z * 0.35f);
        }
    }

    private bool IsGrounded()
    {
        return Physics.Raycast(
            transform.position,
            Vector3.down,
            _groundCheckDistance,
            ~0,
            QueryTriggerInteraction.Ignore);
    }
}
