using UnityEngine;

/// <summary>
/// Suriyun Whale 팩(원본은 물속을 헤엄치는 돌고래/고래 리그)을 맵 위 하늘을 떠다니며
/// 자유롭게 배회하는 생물로 씁니다 — 이 맵엔 물이 없어서 지면 위 4~6m 높이에서 완만하게
/// 위아래로 흔들리며(sin 파형) 떠다니게 하고, 이동 방향으로 몸을 돌립니다.
///
/// 원본 Animator("Animation_check_Dolphin")는 정수 파라미터 "animation" 하나로 상태를
/// 고릅니다: 1=Idle, 6=Speed(이동). 실제 이동 중일 때만 6으로 바꾸고, 멈추면 1로 되돌려
/// 애니메이션이 자연스럽게 이어지도록 합니다.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class WanderingWhale : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float _moveSpeed = 2.2f;
    [SerializeField] private float _acceleration = 3f;
    [SerializeField] private float _turnSpeed = 2.5f;
    [SerializeField] private float _roamRadius = 10f;

    [Header("Hover")]
    [Tooltip("지면 위 순항 높이(m)입니다. WhaleBootstrap이 MapLayoutConfig 값으로 덮어씁니다.")]
    [SerializeField] private float _hoverHeight = 2.5f;
    [SerializeField] private float _bobAmplitude = 1f;
    [SerializeField] private float _bobSpeed = 0.5f;
    [SerializeField] private float _hoverCorrection = 3f;

    [Header("Behaviour")]
    [SerializeField] private Vector2 _directionChangeInterval = new Vector2(3f, 7f);

    private static readonly int AnimationParam = Animator.StringToHash("animation");
    private const int AnimIdle = 1;
    private const int AnimSpeed = 6;

    private Rigidbody _body;
    private Animator _animator;
    private StunnableActor _stunnable;
    private CarryableObject _carryable;
    private bool _wasCarried;
    private Vector3 _homePosition;
    private Vector3 _moveDirection;
    private float _nextDirectionTime;
    private float _bobPhase;
    private int _currentAnim = -1;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _body.useGravity = false;
        _body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 0.8f, 0f);
        capsule.radius = 0.7f;
        capsule.height = 1.8f;

        _animator = GetComponentInChildren<Animator>();
        _homePosition = transform.position;
        _bobPhase = Random.Range(0f, Mathf.PI * 2f);
        PickNewDirection();
    }

    /// <summary>순항 높이로 되돌리는 수직 속도입니다. 기절 중에도 같은 식을 써야 고도를
    /// 잃지 않습니다.</summary>
    private float HoverVerticalVelocity()
    {
        float targetY = _homePosition.y + _hoverHeight + Mathf.Sin(_bobPhase) * _bobAmplitude;
        return (targetY - transform.position.y) * _hoverCorrection;
    }

    /// <summary>WhaleBootstrap이 개체마다 다른 배회 반경과 순항 높이를 주기 위해 호출 —
    /// 생략하면 인스펙터 기본값을 그대로 쓴다. 높이는 MapLayoutConfig가 들고 있다(맵의
    /// 다른 치수와 같은 곳에서 조정해야 서로 어긋나지 않는다).</summary>
    public void Configure(float roamRadius, float hoverHeight)
    {
        _roamRadius = roamRadius;
        _hoverHeight = hoverHeight;
    }

    /// <summary>WanderingCat과 같은 이유로 Awake가 아니라 Start에서 찾는다.</summary>
    private void Start()
    {
        _stunnable = GetComponent<StunnableActor>();
        _carryable = GetComponent<CarryableObject>();
    }

    private void FixedUpdate()
    {
        // 들려 있는 동안은 PlayerInteractor가 MovePosition/MoveRotation으로 몸을
        // 직접 옮깁니다. 여기서 속도와 회전을 계속 덮어쓰면 손에서 버둥거리며 어긋납니다.
        if (_carryable != null && _carryable.IsHeld)
        {
            _wasCarried = true;
            UpdateAnimation(false);
            return;
        }

        if (_wasCarried)
        {
            // 놓인 자리를 새 근거지로 삼습니다. 안 그러면 멀리 데려다 놓아도 원래
            // 스폰 지점으로 곧장 돌아가서, 옮긴 것이 의미가 없어집니다.
            _wasCarried = false;
            _homePosition = new Vector3(transform.position.x, _homePosition.y, transform.position.z);
            PickNewDirection();
        }

        // 맞았을 때: 고래는 <b>공중에 있어서</b> 더미·고양이와 처리가 다르다. 물리에 몸을
        // 통째로 넘기면(RegisterBlastImpact) 착지로 끝나는 추적이 영영 안 끝나므로
        // CatalogWeaponDamage가 나는 대상에는 그걸 걸지 않는다. 대신 여기서 <b>가로 방향
        // 조종만 멈춰</b> 넉백에 밀려나게 두고, 높이 유지는 계속한다 — 안 그러면 맞는
        // 순간 고도를 잃고 지면으로 가라앉는다.
        if (_stunnable != null && _stunnable.IsStunned)
        {
            Vector3 stunned = _body.linearVelocity;
            Vector3 stunnedHorizontal = Vector3.MoveTowards(
                new Vector3(stunned.x, 0f, stunned.z), Vector3.zero,
                _acceleration * Time.fixedDeltaTime);

            _bobPhase += _bobSpeed * Time.fixedDeltaTime;
            _body.linearVelocity = new Vector3(
                stunnedHorizontal.x, HoverVerticalVelocity(), stunnedHorizontal.z);

            UpdateAnimation(false);
            return;
        }

        Vector3 fromHome = transform.position - _homePosition;
        fromHome.y = 0f;

        if (Time.time >= _nextDirectionTime || fromHome.magnitude > _roamRadius)
        {
            if (fromHome.magnitude > _roamRadius)
            {
                _moveDirection = (-fromHome).normalized;
                _nextDirectionTime = Time.time + Random.Range(1.5f, 3f);
            }
            else
            {
                PickNewDirection();
            }
        }

        Vector3 velocity = _body.linearVelocity;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        Vector3 targetHorizontal = _moveDirection * _moveSpeed;
        Vector3 nextHorizontal = Vector3.MoveTowards(
            horizontal, targetHorizontal, _acceleration * Time.fixedDeltaTime);

        _bobPhase += _bobSpeed * Time.fixedDeltaTime;
        _body.linearVelocity = new Vector3(
            nextHorizontal.x, HoverVerticalVelocity(), nextHorizontal.z);

        if (_moveDirection.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(_moveDirection, Vector3.up);
            _body.MoveRotation(Quaternion.Slerp(
                _body.rotation, targetRotation, _turnSpeed * Time.fixedDeltaTime));
        }

        UpdateAnimation(nextHorizontal.magnitude > 0.3f);
    }

    private void UpdateAnimation(bool moving)
    {
        if (_animator == null)
        {
            return;
        }

        int target = moving ? AnimSpeed : AnimIdle;
        if (target == _currentAnim)
        {
            return;
        }

        _animator.SetInteger(AnimationParam, target);
        _currentAnim = target;
    }

    private void PickNewDirection()
    {
        Vector2 randomDirection = Random.insideUnitCircle.normalized;
        _moveDirection = new Vector3(randomDirection.x, 0f, randomDirection.y);
        _nextDirectionTime = Time.time + Random.Range(
            _directionChangeInterval.x, _directionChangeInterval.y);
    }
}
