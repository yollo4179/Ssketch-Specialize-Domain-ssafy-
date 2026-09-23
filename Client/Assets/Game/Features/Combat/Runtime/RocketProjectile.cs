using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// RPG(4등 아이템)가 발사하는 로켓입니다. 포물선 비행 후 충돌 시 폭발 반경 내 모든
/// Rigidbody에 형태 있는 넉백 임펄스 + 토크를 가하고 <see cref="ExplosionEffect"/>를
/// 생성합니다.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public sealed class RocketProjectile : MonoBehaviour
{
    [Tooltip("아무것도 맞히지 못했을 때 스스로 터지기까지의 시간(초)입니다. 사거리(80m)를 "
        + "탄속(22m/s)으로 나눈 3.6초보다 넉넉하게 둡니다 — 짧으면 사거리 끝에 닿기 전에 "
        + "허공에서 터지고, 너무 길면 맵 밖까지 날아간 로켓이 한참 살아 있습니다.")]
    [SerializeField] private float _maxLifetime = 5f;
    [SerializeField] private float _explosionRadius = 4.5f;
    [SerializeField] private float _explosionForce = 35f;
    [SerializeField] private float _upwardsModifier = 0.8f;
    [SerializeField] private float _falloffPower = 1.35f;
    [SerializeField] private float _explosionTorque = 9f;
    [SerializeField] private float _ownerCollisionGrace = 0.2f;

    [Tooltip("폭발에 휘말린 캐릭터가 기절하는 시간(초). 거리에 따라 falloff가 곱해집니다. "
        + "발사한 본인도 예외 없이 적용됩니다(완전판 4.2 로켓런처).")]
    [SerializeField, Min(0f)] private float _blastStunSeconds = 1.5f;

    [Tooltip("CharacterController로 움직이는 대상(플레이어)의 수직 넉백 배율입니다. "
        + "이 프로젝트의 중력이 -20으로 무거워서 폭발의 수직 성분이 거의 즉시 상쇄됩니다. "
        + "1이면 계산된 값 그대로, 클수록 높이 뜹니다.")]
    [SerializeField, Min(0f)] private float _motorBlastUpwardBoost = 2f;

    [Header("Flight")]
    [Tooltip("로켓이 받는 중력 배율입니다. 0이면 직선으로 날아갑니다.")]
    [SerializeField] private float _gravityScale;
    [SerializeField] private bool _alignToVelocity = true;
    [SerializeField] private TrailRenderer _smokeTrail;

    private Rigidbody _rb;
    private PoolableObject _poolable;
    private GameObject _owner;
    private PoolScope _poolScope;

    /// <summary>발사 직후 Discrete로 두는 물리 스텝 수입니다. Launch 주석 참고.</summary>
    private const int ContinuousDetectionDelaySteps = 2;

    private int _pendingContinuousSteps;
    private float _launchedAt;
    private float _timeRemaining;
    private bool _exploded;

    /// <summary>
    /// 사람에게 주는 넉백·기절을 <b>호스트가 대신 판정</b>하는지입니다.
    /// </summary>
    /// <remarks>
    /// 멀티플레이에서는 폭발이 두 번 적용되고 있었습니다. 로켓이 여기서 한 번 밀고,
    /// 호스트가 확정 판정으로 또 한 번 밀어서, 쏜 사람만 두 배로 날아갔습니다. 판정은
    /// 호스트 한 곳에서만 해야 모두가 같은 세기로 밀립니다.
    ///
    /// 물리 오브젝트(그림·상자 등)는 네트워크에 올라가지 않으므로 계속 여기서 밉니다.
    /// </remarks>
    private bool _hostJudgesActors;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.useGravity = false;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;

        if (_smokeTrail == null)
        {
            _smokeTrail = BuildSmokeTrail();
        }

        _poolable = GetComponent<PoolableObject>();
    }

    /// <summary>궤적이 안 보인다는 문제 — 원본은 프리팹에 미리 만들어둔
    /// TrailRenderer를 참조만 했지만, 여기서는 프리팹이 없으므로 없으면 직접 만든다.</summary>
    private TrailRenderer BuildSmokeTrail()
    {
        TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
        trail.time = 0.5f;
        trail.startWidth = 0.14f;
        trail.endWidth = 0.02f;
        trail.minVertexDistance = 0.05f;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Lit");
        Material material = new Material(shader);
        trail.material = material;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.95f, 0.9f, 0.8f), 0f),
                new GradientColorKey(new Color(0.6f, 0.6f, 0.62f), 1f),
            },
            new[]
            {
                new GradientAlphaKey(0.85f, 0f),
                new GradientAlphaKey(0f, 1f),
            });
        trail.colorGradient = gradient;

        return trail;
    }

    /// <summary>Pool에서 대여한 직후(또는 raw Instantiate 직후) 호출합니다. 재사용되는
    /// 인스턴스이므로 이전 발사에서 남은 상태(수명 타이머, 폭발 플래그, 트레일 궤적)를
    /// 전부 초기화합니다. poolScope를 넘기면 폭발 시 Destroy 대신 Return합니다.</summary>
    /// <param name="hostJudgesActors">
    /// 사람에게 주는 넉백·기절을 호스트가 판정하면 <c>true</c>입니다. 멀티플레이에서 쏜
    /// 로켓과, 남이 쏜 것을 내 화면에 그리기만 하는 로켓이 여기 해당합니다.
    /// </param>
    public void Launch(Vector3 direction, float speed, GameObject ownerObject,
        PoolScope poolScope = null, bool hostJudgesActors = false)
    {
        if (_rb == null)
        {
            _rb = GetComponent<Rigidbody>();
        }

        _hostJudgesActors = hostJudgesActors;
        _owner = ownerObject;
        _poolScope = poolScope;
        _launchedAt = Time.time;
        _timeRemaining = _maxLifetime;
        _exploded = false;
        _smokeTrail?.Clear();

        Vector3 launchDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
        transform.forward = launchDirection;

        // 풀에서 대여한 인스턴스는 ObjectPool.Rent가 위치 인자를 받지 않아 월드 원점에서
        // 활성화된 뒤 총구로 순간이동합니다. 이 텔레포트가 ContinuousDynamic CCD의 스윕
        // 시작점으로 잡히면 원점~총구 경로에 있는 콜라이더(바닥, 그림 스테이션 링, 낮밤
        // 콘솔 등)를 때려 발사 즉시 폭발합니다 - 간헐적으로 "투사체가 안 나가고 맵 중앙에서
        // 터지는" 현상의 정체입니다.
        //
        // ① 물리 포즈를 현재 Transform으로 강제 동기화해 원점 잔재를 지우고,
        // ② 첫 물리 스텝 동안만 Discrete로 두어 그 스윕 자체를 없앱니다.
        //    22m/s 로켓이 한 스텝(0.02초)에 0.44m 이동하므로 관통 위험은 없습니다.
        _rb.position = transform.position;
        _rb.rotation = transform.rotation;
        Physics.SyncTransforms();

        _rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        _pendingContinuousSteps = ContinuousDetectionDelaySteps;

        // 재사용 인스턴스에 남아 있던 회전을 지웁니다.
        _rb.angularVelocity = Vector3.zero;
        _rb.linearVelocity = launchDirection * speed;

        // 날아가는 소리는 총구 자리에서 한 번만 냅니다. 로켓을 따라다니게 하려면
        // 인스턴스마다 AudioSource 가 필요한데, 풀에서 돌려 쓰는 오브젝트라 소리가
        // 끝나기 전에 반납되면 그 자리에서 뚝 끊깁니다.
        WeaponAudio.PlayFlightWhoosh(transform.position);
    }

    private void Update()
    {
        _timeRemaining -= Time.deltaTime;
        if (_timeRemaining <= 0f)
        {
            Explode();
        }
    }

    private void FixedUpdate()
    {
        if (_exploded || _rb == null)
        {
            return;
        }

        // 발사 직후 한 스텝만 Discrete로 두었다가 되돌립니다(Launch 주석 참고).
        if (_pendingContinuousSteps > 0)
        {
            _pendingContinuousSteps--;
            if (_pendingContinuousSteps == 0)
            {
                _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
        }

        if (_gravityScale != 0f)
        {
            _rb.AddForce(Physics.gravity * _gravityScale, ForceMode.Acceleration);
        }

        if (!_alignToVelocity)
        {
            return;
        }

        Vector3 velocity = _rb.linearVelocity;
        if (velocity.sqrMagnitude > 0.01f)
        {
            _rb.MoveRotation(Quaternion.LookRotation(velocity, Vector3.up));
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        bool hitOwner = _owner != null && collision.transform.root.gameObject == _owner;
        if (hitOwner && Time.time - _launchedAt < _ownerCollisionGrace)
        {
            return;
        }

        Explode();
    }

    private void Explode()
    {
        if (_exploded)
        {
            return;
        }

        _exploded = true;

        Vector3 center = transform.position;
        Collider[] hits = Physics.OverlapSphere(center, _explosionRadius, ~0, QueryTriggerInteraction.Ignore);

        HashSet<Rigidbody> affectedBodies = new HashSet<Rigidbody>();
        HashSet<StunnableActor> affectedActors = new HashSet<StunnableActor>();

        foreach (Collider hit in hits)
        {
            Rigidbody body = hit.attachedRigidbody;

            // CharacterController는 PhysX에서 별도 액터라, 같은 오브젝트에 Rigidbody를
            // 붙여도 attachedRigidbody가 null입니다. 그래서 플레이어는 지금까지 이 줄에서
            // 조용히 걸러졌습니다 - 콜라이더에서 직접 판정기를 찾아야 폭발에 휘말립니다
            // (발사한 본인 포함, 완전판 4.2 로켓런처).
            if (body == null)
            {
                // 호스트가 판정하는 경기에서는 사람을 여기서 밀지 않습니다. 밀면 호스트가
                // 확정한 넉백과 겹쳐 쏜 사람만 두 배로 날아갑니다.
                if (_hostJudgesActors) continue;

                StunnableActor motorActor = hit.GetComponentInParent<StunnableActor>();
                if (motorActor != null
                    && motorActor.UsesMotorKnockback
                    && affectedActors.Add(motorActor))
                {
                    ApplyMotorBlast(motorActor, hit.bounds.center, center);
                }

                continue;
            }

            if (body == _rb)
            {
                continue;
            }

            if (!affectedBodies.Add(body))
            {
                continue;
            }

            ApplyBlast(body, center);
        }

        // 절차적 ExplosionEffect(프리미티브 화염구/파편/충격파 — 회색 구체로 보임)는 더 이상
        // 쓰지 않는다. 폭발 비주얼은 VFX Impact 에셋(코믹풍 BOOM 섬광 + 스파이크 링)만
        // 사용하고, 카메라 흔들림/폭발음은 ExplosionEffect가 내부에서 해주던 것을 여기서
        // 직접 재현한다.
        float coreScale = _explosionRadius / 1.6f;
        float ringScale = _explosionRadius / 1.1f;
        PooledParticleEffect.Spawn(
            _poolScope, ePrefabId.FX_VFXIMPACT_EXPLOSION_CORE, center, Quaternion.identity, 0.6f, coreScale);
        PooledParticleEffect.Spawn(
            _poolScope, ePrefabId.FX_VFXIMPACT_EXPLOSION_RING, center, Quaternion.identity, 0.6f, ringScale);
        CameraShake.ShakeAt(center, 0.85f);
        ExplosionAudio.Play(center, 0.85f);
        _smokeTrail?.Clear();
        ReleaseSelf();
    }

    /// <summary>Pool에서 대여된 인스턴스면 Return, 아니면(테스트 등으로 raw Instantiate된
    /// 경우) Destroy — Pool.md 5절: 대여한 오브젝트는 직접 파괴하지 않는다.</summary>
    private void ReleaseSelf()
    {
        if (_poolScope != null && _poolable != null)
        {
            _poolScope.Return(_poolable);
            return;
        }

        Destroy(gameObject);
    }

    /// <summary>CharacterController 구동 액터용 폭발 적용입니다. 위력 계산은 Rigidbody
    /// 경로와 같고, 임펄스를 질량으로 나눠 속도 변화로 바꿔 모터에 넘깁니다.</summary>
    private void ApplyMotorBlast(StunnableActor actor, Vector3 actorCenter, Vector3 center)
    {
        // 진행 방향은 transform.forward 입니다 — Launch 가 발사 방향으로 맞춰 두고,
        // 비행 중에는 속도 방향으로 계속 돌려 둡니다. 맞은 사람을 날아온 쪽의
        // 반대로 밀어내는 데 씁니다.
        if (!BlastImpulse.TryResolveVelocity(BlastShape, center, actorCenter, actor.BlastMass,
                out Vector3 velocityChange, out float falloff, transform.forward))
        {
            return;
        }

        actor.ApplyMotorBlast(velocityChange, _blastStunSeconds * falloff);
    }

    /// <summary>
    /// 이 로켓의 폭발 모양입니다. 호스트가 남에게 적용하는 폭발도 같은 모양을 쓰게 하려고
    /// 값이 아니라 <see cref="BlastProfile"/>로 한 번에 묶어 둡니다.
    /// </summary>
    private BlastProfile BlastShape => new BlastProfile
    {
        Radius = _explosionRadius,
        Force = _explosionForce,
        FalloffPower = _falloffPower,
        UpwardOffset = _upwardsModifier,
        UpwardBoost = _motorBlastUpwardBoost,
        MinimumFalloff = BlastProfile.DefaultMinimumFalloff,
        ImpactPushRatio = BlastProfile.DefaultImpactPushRatio,
    };

    private void ApplyBlast(Rigidbody body, Vector3 center)
    {
        // 집에 전시된 그림은 kinematic으로 고정되어 있어 아래 검사에서 그냥 걸러졌습니다.
        // 먼저 물리로 되돌려 폭발에 실제로 날아가게 합니다.
        Painting.KnockLoose(body);

        StunnableActor actor = body.GetComponent<StunnableActor>();

        // CharacterController로 움직이는 액터(플레이어)는 Rigidbody 힘을 받지 못해
        // 지금까지 폭발이 그대로 통과했습니다. 발사한 본인도 휘말려야 하므로
        // 전용 경로로 넉백과 기절을 전달합니다.
        //
        // 이 분기는 반드시 아래 isKinematic 검사보다 위에 있어야 합니다 - 플레이어의
        // Rigidbody는 CharacterController와 싸우지 않도록 kinematic으로 두기 때문에,
        // 순서가 뒤바뀌면 여기까지 도달하지 못합니다.
        if (actor != null && actor.UsesMotorKnockback)
        {
            ApplyMotorBlast(actor, body.worldCenterOfMass, center);
            return;
        }

        if (body.isKinematic)
        {
            return;
        }

        if (actor != null)
        {
            actor.RegisterBlastImpact();
        }

        // 물리 오브젝트는 수직 배율을 쓰지 않습니다 — 중력에 눌리는 쪽은 캐릭터 모터이고,
        // Rigidbody 는 임펄스를 그대로 받아 이미 충분히 날아갑니다.
        if (!BlastImpulse.TryResolveDirection(BlastShape, center, body.worldCenterOfMass,
                out Vector3 direction, out float falloff))
        {
            return;
        }

        body.AddForce(direction * (_explosionForce * falloff), ForceMode.Impulse);

        if (body.freezeRotation || _explosionTorque <= 0f)
        {
            return;
        }

        Vector3 torqueAxis = Vector3.Cross(direction, Random.onUnitSphere);
        if (torqueAxis.sqrMagnitude < 0.0001f)
        {
            torqueAxis = Vector3.up;
        }

        body.AddTorque(torqueAxis.normalized * (_explosionTorque * falloff * body.mass), ForceMode.Impulse);
    }
}
