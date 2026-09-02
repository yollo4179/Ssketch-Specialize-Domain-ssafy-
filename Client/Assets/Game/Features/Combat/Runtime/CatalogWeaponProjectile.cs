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
    private WeaponDefinition _weapon;
    private Transform _owner;
    private float _travelled;
    private GameObject _trailEffect;
    private bool _exploded;

    /// <summary>발사 직후 한 번 호출합니다. owner는 자기가 쏜 탄에 자기가 맞지 않도록
    /// 걸러내는 데 씁니다.</summary>
    public void Launch(WeaponDefinition weapon, Transform owner, Vector3 origin, Vector3 direction)
    {
        _weapon = weapon;
        _owner = owner;
        _travelled = 0f;
        _exploded = false;

        transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));

        // 투사체 이펙트는 날아가는 내내 붙어 있어야 하므로 Play가 아니라 Spawn으로 만들고
        // 자식으로 답니다. 폭발할 때 같이 없앱니다.
        _trailEffect = CatalogWeaponFx.Spawn(weapon.ProjectileEffect, origin, transform.rotation);
        if (_trailEffect != null)
        {
            _trailEffect.transform.SetParent(transform, true);
        }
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

        CatalogWeaponFx.Play(_weapon.ImpactEffect, point, Quaternion.LookRotation(normal));
        CatalogWeaponDamage.ApplyBlast(_weapon, point, _owner);

        if (_trailEffect != null)
        {
            Destroy(_trailEffect);
        }

        Destroy(gameObject);
    }
}
