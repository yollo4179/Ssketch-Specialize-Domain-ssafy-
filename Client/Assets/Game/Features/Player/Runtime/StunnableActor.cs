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

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _defaultConstraints = _body.constraints;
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
