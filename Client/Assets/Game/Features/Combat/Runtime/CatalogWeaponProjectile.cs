using UnityEngine;

/// <summary>
/// <see cref="CatalogWeapon"/>이 쏜 투사체입니다. 직선으로 날아가다 무언가에 닿거나
/// 사거리를 다 쓰면 터집니다.
///
/// <see cref="RocketProjectile"/>과 따로 두는 이유: 로켓은 Pool·전용 트레일·핵 연출과
/// 얽혀 있는 <b>한 종</b> 전용 코드입니다. 이쪽은 카탈로그의 어떤 정의든 받아 움직이는
/// 범용 투사체라, 하나로 합치면 양쪽 다 읽기 어려워집니다.
///
/// 이동을 Rigidbody가 아니라 Raycast로 하는 이유: 탄속이 빠르면(24 m/s) 물리 스텝 사이에
/// 대상을 통과해 버립니다. 매 프레임 이동할 거리만큼 앞을 쏴 보고 맞으면 그 지점에서
/// 멈춥니다.
/// </summary>
public sealed class CatalogWeaponProjectile : MonoBehaviour
{
    /// <summary>날아가는 동안 도는 속도(도/초)입니다. 굴러가듯 돌아야 던진 것으로
    /// 읽힙니다 — 가만히 있는 모델은 공중에 멈춘 소품처럼 보입니다.</summary>
    private const float TumbleDegreesPerSecond = 540f;

    /// <summary>
    /// 아무것도 못 맞혔을 때 스스로 사라지기까지의 시간(초)입니다.
    /// </summary>
    /// <remarks>
    /// 예전에는 <b>사거리만큼 날아가면</b> 터뜨렸습니다. 직선으로만 날 때는 그래도 됐지만,
    /// 중력을 받게 되자 위로 던진 수류탄이 올라가는 도중에 사거리를 다 써서 <b>공중에서
    /// 터졌습니다</b>. 던진 것은 땅에 닿아야 터져야 하므로, 거리가 아니라 시간을 안전장치로
    /// 둡니다 — 중력이 있는 한 언제든 결국 땅에 닿습니다.
    /// </remarks>
    private const float MaxFlightSeconds = 12f;

    private WeaponDefinition _weapon;
    private Transform _owner;
    private Vector3 _velocity;
    private float _flightSeconds;
    private float _travelled;
    private GameObject _trailEffect;
    private GameObject _model;
    private Vector3 _tumbleAxis;
    private bool _exploded;
    private bool _hostJudgesActors;

    /// <summary>
    /// 발사 직후 한 번 호출합니다. owner는 자기가 쏜 탄에 자기가 맞지 않도록 걸러내는 데 씁니다.
    /// </summary>
    /// <param name="hostJudgesActors">
    /// 접속 중이면 <c>true</c>입니다. 기절·넉백은 호스트가 정하므로 이 탄은 날아가고
    /// 터지는 모습, 그리고 <b>내 화면의</b> 섬광·연막만 담당합니다. 이것을 넘기지 않으면
    /// 호스트 판정과 겹쳐 같은 폭발이 두 번 적용됩니다.
    /// </param>
    public void Launch(WeaponDefinition weapon, Transform owner, Vector3 origin, Vector3 direction,
        bool hostJudgesActors = false)
    {
        _weapon = weapon;
        _owner = owner;
        _travelled = 0f;
        _flightSeconds = 0f;
        _exploded = false;
        _hostJudgesActors = hostJudgesActors;

        Vector3 aim = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        _velocity = aim * Mathf.Max(0.01f, weapon.ProjectileSpeed);

        transform.SetPositionAndRotation(origin, Quaternion.LookRotation(aim));

        // 투사체 이펙트는 날아가는 내내 붙어 있어야 하므로 Play가 아니라 Spawn으로 만들고
        // 자식으로 답니다. 폭발할 때 같이 없앱니다.
        _trailEffect = CatalogWeaponFx.Spawn(weapon.ProjectileEffect, origin, transform.rotation);
        if (_trailEffect != null)
        {
            _trailEffect.transform.SetParent(transform, true);
        }

        BuildModel();
    }

    /// <summary>
    /// 날아가는 것을 눈에 보이게 합니다.
    /// </summary>
    /// <remarks>
    /// 이 클래스는 원래 <c>ProjectileEffect</c>(파티클)만 달았습니다. 그 칸이 비어 있는
    /// 무기는 <b>아무것도 보이지 않은 채</b> 날아가서, 던졌는지조차 알 수 없었습니다 —
    /// 수류탄 계열이 전부 그랬습니다.
    ///
    /// 그래서 이펙트가 없으면 무기가 들고 있던 모델을 그대로 씁니다. 손에 든 것과 같은
    /// 물건이 날아가므로 따로 설명이 필요 없고, 카탈로그에 이미 있는 값이라 새로 만들
    /// 에셋도 없습니다. 전용 투사체 연출이 준비되면 <c>ProjectileEffect</c> 칸을 채우면
    /// 되고, 이 코드는 건드리지 않습니다.
    /// </remarks>
    private void BuildModel()
    {
        if (_weapon.Model == null) return;

        _model = CatalogWeaponFx.Spawn(_weapon.Model, transform.position, transform.rotation,
            _weapon.ModelScale);
        if (_model == null) return;

        _model.transform.SetParent(transform, true);

        // 축을 조금씩 다르게 줘서 여러 개가 동시에 날아갈 때 똑같이 도는 것처럼 보이지
        // 않게 합니다.
        _tumbleAxis = Random.onUnitSphere;
    }

    private void Update()
    {
        if (_weapon == null || _exploded)
        {
            return;
        }

        float delta = Time.deltaTime;

        // 중력을 먼저 더하고 그 속도로 한 걸음 나아갑니다. 던진 것이 포물선을 그리려면
        // 진행 방향이 매 프레임 아래로 꺾여야 합니다.
        _velocity += Physics.gravity * (_weapon.ProjectileGravityScale * delta);

        float step = _velocity.magnitude * delta;
        if (step <= 0.0001f) return;

        Vector3 heading = _velocity / _velocity.magnitude;

        if (Physics.Raycast(transform.position, heading, out RaycastHit hit, step,
                ~0, QueryTriggerInteraction.Ignore)
            && !IsOwner(hit.collider))
        {
            Explode(hit.point, hit.normal);
            return;
        }

        transform.position += heading * step;
        transform.forward = heading;
        _travelled += step;
        _flightSeconds += delta;

        // 모델만 돌립니다. 루트를 돌리면 진행 방향(transform.forward)이 함께 돌아가
        // 탄이 제멋대로 휘어집니다.
        if (_model != null)
        {
            _model.transform.Rotate(_tumbleAxis, TumbleDegreesPerSecond * delta, Space.Self);
        }

        if (_flightSeconds >= MaxFlightSeconds)
        {
            // 여기까지 왔다는 것은 맵 밖으로 나갔다는 뜻입니다. 조용히 사라지지 않고
            // 터뜨려서, 무엇이 일어났는지 보이게 합니다.
            Explode(transform.position, -heading);
        }
    }

    private bool IsOwner(Collider collider)
    {
        return _owner != null && collider.transform.IsChildOf(_owner);
    }

    private void Explode(Vector3 point, Vector3 normal)
    {
        _exploded = true;

        // 터질 때의 이펙트는 카탈로그의 ImpactEffect 하나로 붙습니다. 섬광탄 전용 연출이
        // 준비되면 그 칸에 프리팹을 넣기만 하면 되고, 이 코드는 건드리지 않습니다.
        CatalogWeaponFx.Play(_weapon.ImpactEffect, point, Quaternion.LookRotation(normal));
        CatalogWeaponDamage.ApplyBlast(_weapon, point, _owner, _hostJudgesActors);

        if (_trailEffect != null)
        {
            Destroy(_trailEffect);
        }

        Destroy(gameObject);
    }
}
