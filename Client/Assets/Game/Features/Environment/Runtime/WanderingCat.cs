using UnityEngine;

/// <summary>
/// Suriyun Pspsps Cat 팩(치비 고양이 리그)을 맵 위에서 자유롭게 배회하는 생물로 씁니다.
/// 고래(<see cref="WanderingWhale"/>)와 달리 날지 않고 지면을 걷습니다 — 일반 중력 +
/// 지면 감지로 물리적으로 걷게 하고, 이동 방향으로 몸을 돌립니다.
///
/// 원본 Animator("Pspsps Animations Check")는 정수 파라미터 "animation" 하나로 상태를
/// 고릅니다: 44=Quadruped_Idle, 48=Quadruped_Walk. 이 프리팹엔 원래 컨트롤러가 안 물려
/// 있어서 Awake에서 직접 연결합니다.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class WanderingCat : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float _moveSpeed = 1.8f;
    // 지면 마찰(기본 물리 머티리얼 dynamicFriction 0.6)이 스텝당 대략 μ*g*dt(~0.12m/s)만큼
    // 속도를 깎아낸다 — 가속도가 이보다 뚜렷이 커야 실제로 앞으로 나간다(WanderDummyAI가
    // 쓰는 11 정도와 비슷하게 맞춤). 6 근처였을 땐 가속만큼 마찰이 거의 그대로 상쇄해
    // 제자리에서 거의 안 움직이는 버그가 있었다.
    [SerializeField] private float _acceleration = 12f;
    [SerializeField] private float _turnSpeed = 5f;
    [SerializeField] private float _roamRadius = 8f;
    [SerializeField] private float _groundCheckDistance = 1.1f;

    [Header("Behaviour")]
    [SerializeField] private Vector2 _directionChangeInterval = new Vector2(2.5f, 6f);

    private static readonly int AnimationParam = Animator.StringToHash("animation");
    private const int AnimIdle = 44;
    private const int AnimWalk = 48;

    private Rigidbody _body;
    private Animator _animator;
    private Vector3 _homePosition;
    private Vector3 _moveDirection;
    private float _nextDirectionTime;
    private int _currentAnim = -1;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 0.5f, 0f);
        capsule.radius = 0.35f;
        capsule.height = 1.0f;

        // 원본 Chibi_Cat_XX 프리팹엔 애니메이터 컨트롤러가 연결되어 있지 않다 — 런타임에
        // AssetDatabase로 채우면 빌드에서 빠지므로, 대신 프리팹 자산 자체에 한 번
        // 연결해둔다(에디터 툴 스크립트, WhaleBootstrap 등록 직전에 실행).
        _animator = GetComponentInChildren<Animator>();
        if (_animator != null)
        {
            // applyRootMotion이 true인 채로 두면(원본 프리팹 기본값) 재생 중인 클립의
            // 루트 모션이 매 프레임 Transform을 덮어써서, Rigidbody로 아무리 속도를
            // 줘도 애니메이터가 그 자리로 되돌려버린다 — 실제로 걷지 않고 제자리에서
            // 미끄러지듯 멈추는 버그였다. OfflinePlayerController와 같은 이유로 끈다.
            _animator.applyRootMotion = false;
        }

        _homePosition = transform.position;
        PickNewDirection();
    }

    /// <summary>WhaleBootstrap과 같은 이유로 개체마다 다른 배회 반경을 주기 위한 진입점.</summary>
    public void Configure(float roamRadius)
    {
        _roamRadius = roamRadius;
    }

    private void FixedUpdate()
    {
        Vector3 fromHome = transform.position - _homePosition;
        fromHome.y = 0f;

        bool obstacleAhead = Physics.Raycast(
            transform.position + Vector3.up * 0.3f, _moveDirection, 0.8f, ~0, QueryTriggerInteraction.Ignore);

        if (Time.time >= _nextDirectionTime || obstacleAhead || fromHome.magnitude > _roamRadius)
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

        _body.linearVelocity = new Vector3(nextHorizontal.x, velocity.y, nextHorizontal.z);

        if (_moveDirection.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(_moveDirection, Vector3.up);
            _body.MoveRotation(Quaternion.Slerp(
                _body.rotation, targetRotation, _turnSpeed * Time.fixedDeltaTime));
        }

        UpdateAnimation(nextHorizontal.magnitude > 0.3f && IsGrounded());
    }

    private bool IsGrounded()
    {
        // transform.position이 지면과 거의 같은 높이(y≈0)라 원점에서 바로 아래로 쏘면
        // 표면 경계에 걸쳐 뜨는 경우가 있었다(실측: 걷는 중에도 false) — 살짝 위에서
        // 쏴서 여유를 둔다.
        return Physics.Raycast(
            transform.position + Vector3.up * 0.5f, Vector3.down,
            _groundCheckDistance + 0.5f, ~0, QueryTriggerInteraction.Ignore);
    }

    private void UpdateAnimation(bool moving)
    {
        if (_animator == null)
        {
            return;
        }

        int target = moving ? AnimWalk : AnimIdle;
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
