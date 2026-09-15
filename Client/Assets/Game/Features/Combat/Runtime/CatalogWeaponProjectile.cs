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

    private WeaponDefinition _weapon;
    private Transform _owner;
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
        _exploded = false;
        _hostJudgesActors = hostJudgesActors;

        transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));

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

        float step = _weapon.ProjectileSpeed * Time.deltaTime;

        if (Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, step,
                ~0, QueryTriggerInteraction.Ignore)
            && !IsOwner(hit.collider))
        {
            Explode(hit.point, hit.normal);
            return;
        }

        transform.position += transform.forward * step;
        _travelled += step;

        // 모델만 돌립니다. 루트를 돌리면 진행 방향(transform.forward)이 함께 돌아가
        // 탄이 제멋대로 휘어집니다.
        if (_model != null)
        {
            _model.transform.Rotate(_tumbleAxis, TumbleDegreesPerSecond * Time.deltaTime,
                Space.Self);
        }

        if (_travelled >= _weapon.Range)
        {
            // 아무것도 못 맞혔어도 터뜨립니다 — 사거리 끝에서 조용히 사라지면 플레이어가
            // "발사가 안 됐나?" 하고 헷갈립니다.
            Explode(transform.position, -transform.forward);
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
