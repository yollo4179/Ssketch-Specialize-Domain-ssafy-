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

    /// <summary>보이지 않는 기절 게이지입니다. 디버그 표시와 테스트에서 읽습니다.</summary>
    public StunGauge StunGauge => _stunGauge;
    public float StunRemaining => _stunRemaining;

    /// <summary>
    /// 조작을 못 받는 상태가 앞으로 얼마나 남았는지입니다. <b>스냅샷에 실어 보낼 때</b>
    /// <see cref="StunRemaining"/> 대신 이것을 씁니다.
    /// </summary>
    /// <remarks>
    /// 날아가는 동안에는 기절이 <b>아직 시작되지 않아</b> <see cref="StunRemaining"/> 가
    /// 0 입니다(<see cref="ApplyMotorBlast"/> 가 착지 시점으로 미룹니다). 그 0 을 그대로
    /// 실어 보내면 받는 쪽에서 <c>stunUntilTick = 지금 + 1틱</c> 이 되어, <b>다음 프레임에</b>
    /// 기절이 풀렸다가 다음 스냅샷에 다시 걸립니다 — 로켓에 날아가는 내내 기절이
    /// 깜빡이던 원인입니다.
    ///
    /// 착지할 때 걸 예정인 시간을 대신 알려 주면, 받는 쪽은 스냅샷마다 같은 길이로
    /// 갱신되어 <b>공중에서 줄지 않고</b> 유지됩니다.
    /// </remarks>
    public float IncapacitatedRemaining =>
        _awaitingLanding ? Mathf.Max(_stunRemaining, _pendingLandingStun) : _stunRemaining;
    public float LastLandingStun { get; private set; }
    public StunKind CurrentStunKind { get; private set; }

    /// <summary>블라스트 충격 등록부터 착지까지 true — 이 구간엔 회전 제약을 풀어서
    /// 넉백 토크가 실제로 몸을 굴립니다.</summary>
    public bool IsPhysicsTumbling { get; private set; }

    private float _stunRemaining;

    /// <summary>기절까지의 누적 피격량입니다. 자세한 규칙은 <see cref="StunGauge"/>에
    /// 있습니다.</summary>
    private readonly StunGauge _stunGauge = new StunGauge();

    /// <summary>직전 프레임에 기절 중이었는지 — 기절이 "풀린 순간"을 잡기 위한 값입니다.</summary>
    private bool _wasStunned;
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

    /// <summary>
    /// 이 속도 아래로 떨어지면 "밀려나는 것이 끝났다"고 봅니다(m/s).
    /// </summary>
    /// <remarks>
    /// 완전히 0 이 될 때까지 기다리지 않습니다. 감쇠가 마지막 한 조각을 없애는 시간까지
    /// 세면 기절 시작이 눈에 보이게 늦어집니다 — 걷는 속도보다 느려지면 멈춘 것으로 칩니다.
    /// </remarks>
    private const float SlideRestSpeed = 0.8f;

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

        // 착지만으로는 부족합니다. 땅에 닿은 뒤에도 남은 외력이 몇 초 더 밀어내는데,
        // 그때 기절을 시작하면 <b>미끄러지는 도중에 풀립니다.</b> 폭심 넉백은 약 11.7m/s
        // 이고 감쇠가 4m/s² 이라 미끄러짐이 2.9초까지 가는데, 기절은 1.5초입니다.
        bool sliding = _motor.ExternalSpeed > SlideRestSpeed;
        bool landed = _leftGroundSinceBlast && grounded && !sliding;

        // 폭발이 약해 아예 뜨지 않았거나(유예 안에 지면을 못 벗어남),
        // 어딘가에 걸려 영영 착지하지 못하는 경우를 위한 안전망입니다.
        bool neverTookOff =
            !_leftGroundSinceBlast && !sliding && elapsed > LandingGraceSeconds;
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

        UpdateStunGauge();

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

    /// <summary>
    /// 기절 게이지를 갱신합니다. 기절 중에는 멈추고, 깨어난 순간 절반으로 되돌린 뒤,
    /// 그 다음부터 시간에 따라 줄어듭니다.
    /// </summary>
    private void UpdateStunGauge()
    {
        bool stunned = IsStunned;

        if (stunned)
        {
            _wasStunned = true;
            return;
        }

        if (_wasStunned)
        {
            // 0이 아니라 절반에서 다시 시작합니다 — 0으로 돌리면 깨어난 사람을 다시
            // 눕히는 데 처음과 같은 노력이 들어 한 번 도망치면 사실상 무적이 됩니다.
            _stunGauge.OnStunEnded();
            _wasStunned = false;
            return;
        }

        _stunGauge.Decay(Time.deltaTime);
    }

    /// <summary>
    /// 공격을 한 대 맞았습니다. 게이지가 가득 차는 순간에만 실제로 기절합니다
    /// (기획서 §4.1 "일정 횟수 이상 공격에 성공할 경우").
    /// </summary>
    /// <param name="impact">이번 타격의 누적량. 100이면 한 방에 기절합니다.</param>
    /// <param name="duration">가득 찼을 때 걸릴 기절 시간(초).</param>
    /// <returns>이번 타격으로 기절했으면 true입니다.</returns>
    public bool ApplyStunImpact(float impact, float duration, StunKind kind = StunKind.Generic)
    {
        if (!_stunGauge.AddImpact(impact))
        {
            return false;
        }

        ApplyStun(duration, kind);
        return true;
    }

    /// <summary>기절 게이지를 완전히 비웁니다. 라운드 전환 등에서 씁니다.</summary>
    public void ClearStunGauge()
    {
        _stunGauge.Clear();
        _wasStunned = false;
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

    /// <summary>
    /// 물리 Host가 스냅샷으로 확정한 남은 기절 시간을 그대로 반영합니다.
    /// </summary>
    /// <remarks>
    /// <see cref="ApplyStun"/>은 로컬 피격처럼 기절 시간을 늘리는 명령이고, 이 메서드는
    /// 권위 상태와 맞추는 동기화입니다. 따라서 더 짧은 값과 0도 적용해야 기절 종료가
    /// 늦어지거나 영구적으로 남지 않습니다.
    /// </remarks>
    public void SynchronizeAuthoritativeStun(float remainingSeconds)
    {
        remainingSeconds = Mathf.Max(0f, remainingSeconds);

        // <b>날아가는 동안에는 권위 값을 쓰지 않습니다.</b>
        // <see cref="ApplyMotorBlast"/> 가 기절 시작을 <b>착지 시점</b>으로 미뤄
        // 두었는데, 호스트가 내려보내는 남은 시간은 <b>폭발 시점</b>부터 세고
        // 있어 둘이 서로 다릅니다. 스냅샷마다 그 값을 덮어쓰면 예측이 켠 기절을
        // 권위가 껐다가 다시 켜기를 반복해, 착지할 때까지 기절이 <b>깜빡입니다</b>
        // (게스트가 로켓에 날아갈 때 보이던 증상).
        //
        // 그동안 조작은 이미 <see cref="IsIncapacitated"/> 가 막고 있으므로 잃는
        // 것이 없고, 권위가 정한 <b>길이</b>는 아래처럼 보관해 두었다가
        // <see cref="UpdateLandingStun"/> 이 착지할 때 그대로 겁니다.
        if (_awaitingLanding)
        {
            _pendingLandingStun = Mathf.Max(_pendingLandingStun, remainingSeconds);
            return;
        }

        bool started = _stunRemaining <= 0f && remainingSeconds > 0f;
        _stunRemaining = remainingSeconds;

        if (!started) return;

        CurrentStunKind = StunKind.Generic;
        _justAppliedStun = true;
        _lastAppliedStunDuration = remainingSeconds;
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
