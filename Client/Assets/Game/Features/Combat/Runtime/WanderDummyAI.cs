using UnityEngine;

/// <summary>
/// 정찰 반경 안을 목적 없이 배회하다가, 무기에 맞으면 <see cref="StunnableActor"/>를 통해
/// 몸을 물리(기절/블라스트 넘어짐)에 완전히 맡기는 훈련용 더미입니다(원본
/// specialized_project의 WanderDummyAI 이식). HitscanGun.ApplyHit/RocketProjectile.ApplyBlast는
/// 이미 대상의 StunnableActor를 찾아 기절/블라스트를 거는 코드가 있었지만, 실제로 그 반응을
/// 볼 수 있는 대상이 씬에 하나도 없었다 — 이 컴포넌트와 붙어 있는 프리팹이 그 대상입니다.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider), typeof(StunnableActor))]
public sealed class WanderDummyAI : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float _moveSpeed = 4.2f;
    [SerializeField] private float _acceleration = 11f;
    [SerializeField] private float _turnSpeed = 8f;
    [SerializeField] private float _roamRadius = 8f;

    [Header("Behaviour")]
    [SerializeField] private Vector2 _directionChangeInterval = new Vector2(1.2f, 3.2f);
    [SerializeField] private Vector2 _jumpInterval = new Vector2(2.5f, 5.5f);
    [SerializeField] private float _jumpForce = 5.2f;
    [SerializeField] private float _groundCheckDistance = 1.1f;
    [SerializeField] private float _obstacleCheckDistance = 1.2f;
    [SerializeField] private float _recoveryAfterPhysics = 1.1f;

    [Header("Animation (선택)")]
    [Tooltip("플레이어와 같은 모델/컨트롤러를 쓸 때만 채운다. 비워두면 애니메이션 없이 물리로만 움직인다.")]
    [SerializeField] private PlayerAnimationConfig _animationConfig;

    private StunnableActor _stunnable;
    private Rigidbody _body;
    private PlayerAnimatorDriver _animatorDriver;
    private Vector3 _homePosition;
    private Vector3 _moveDirection;
    private float _nextDirectionTime;
    private float _nextJumpTime;
    private float _recoveryTimer;
    private bool _wasKinematic;

    private void Awake()
    {
        _stunnable = GetComponent<StunnableActor>();
        _body = GetComponent<Rigidbody>();
        _homePosition = transform.position;
        PickNewDirection();
        ScheduleJump();

        Animator animator = GetComponentInChildren<Animator>();
        if (animator != null && _animationConfig != null)
        {
            _animatorDriver = gameObject.AddComponent<PlayerAnimatorDriver>();
            _animatorDriver.Configure(animator, _animationConfig);
        }
    }

    private void FixedUpdate()
    {
        // 넘어짐 판정이 기절 판정보다 먼저다. 둘 다 참일 때 기절 쪽이 이기면, 넉백으로
        // 얻은 속도를 같은 스텝에 0으로 당겨 버려서 <b>맞아도 안 밀려나</b> 보인다.
        // 실제로 근접·사격 무기의 넉백이 화면에 전혀 나타나지 않던 원인이 이 순서였다.
        if (_stunnable != null && _stunnable.IsPhysicsTumbling)
        {
            // 블라스트가 몸 전체를 소유하는 구간 — 여기서 배회 로직이 속도/회전을
            // 계속 덮어쓰면 넉백 임펄스/토크와 매 스텝 충돌한다.
            UpdateAnimation(0f);
            return;
        }

        if (_stunnable != null && _stunnable.IsStunned)
        {
            Vector3 stunnedVelocity = _body.linearVelocity;
            Vector3 stunnedHorizontal = Vector3.MoveTowards(
                new Vector3(stunnedVelocity.x, 0f, stunnedVelocity.z),
                Vector3.zero,
                _acceleration * Time.fixedDeltaTime);
            _body.linearVelocity = new Vector3(
                stunnedHorizontal.x, stunnedVelocity.y, stunnedHorizontal.z);
            UpdateAnimation(0f);
            return;
        }

        if (_body.isKinematic)
        {
            _wasKinematic = true;
            return;
        }

        if (_wasKinematic)
        {
            _wasKinematic = false;
            _recoveryTimer = _recoveryAfterPhysics;
            _homePosition = transform.position;
            PickNewDirection();
        }

        if (_recoveryTimer > 0f)
        {
            _recoveryTimer -= Time.fixedDeltaTime;
            return;
        }

        Vector3 fromHome = transform.position - _homePosition;
        fromHome.y = 0f;

        bool obstacleAhead = Physics.Raycast(
            transform.position + Vector3.up * 0.45f,
            _moveDirection,
            _obstacleCheckDistance,
            ~0,
            QueryTriggerInteraction.Ignore);

        if (Time.time >= _nextDirectionTime || obstacleAhead || fromHome.magnitude > _roamRadius)
        {
            if (fromHome.magnitude > _roamRadius)
            {
                _moveDirection = (-fromHome).normalized;
                _nextDirectionTime = Time.time + Random.Range(1.3f, 2.4f);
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
        UpdateAnimation(nextHorizontal.magnitude / Mathf.Max(0.01f, _moveSpeed));

        if (_moveDirection.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(_moveDirection, Vector3.up);
            _body.MoveRotation(Quaternion.Slerp(
                _body.rotation, targetRotation, _turnSpeed * Time.fixedDeltaTime));
        }

        if (Time.time >= _nextJumpTime && IsGrounded())
        {
            _body.AddForce(Vector3.up * _jumpForce, ForceMode.VelocityChange);
            if (_animatorDriver != null)
            {
                _animatorDriver.TriggerJump();
            }
            ScheduleJump();
        }
    }

    private bool IsGrounded()
    {
        return Physics.Raycast(
            transform.position, Vector3.down, _groundCheckDistance, ~0, QueryTriggerInteraction.Ignore);
    }

    /// <summary>몸은 항상 이동 방향을 보도록 회전하므로(MoveRotation), 로컬 전방 성분만
    /// 채워도 걷는 것처럼 보인다 — PlayerAnimatorDriver.SetMovement는 값을 그대로
    /// Animator 파라미터(Horizontal/Vertical/Speed)에 실어 보낼 뿐이라 재사용 가능하다.</summary>
    private void UpdateAnimation(float normalizedSpeed)
    {
        if (_animatorDriver == null)
        {
            return;
        }

        _animatorDriver.SetMovement(new Vector2(0f, Mathf.Clamp01(normalizedSpeed)), false);
    }

    private void PickNewDirection()
    {
        Vector2 randomDirection = Random.insideUnitCircle.normalized;
        _moveDirection = new Vector3(randomDirection.x, 0f, randomDirection.y);
        _nextDirectionTime = Time.time + Random.Range(
            _directionChangeInterval.x, _directionChangeInterval.y);
    }

    private void ScheduleJump()
    {
        _nextJumpTime = Time.time + Random.Range(_jumpInterval.x, _jumpInterval.y);
    }
}
