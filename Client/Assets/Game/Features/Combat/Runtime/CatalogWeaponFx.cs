using UnityEngine;

/// <summary>
/// <see cref="WeaponCatalog"/>가 참조하는 Epic Toon FX 프리팹을 한 번 재생하고 스스로
/// 정리합니다.
///
/// 왜 Pool을 안 쓰는가: Pool.md는 "총알/투사체/이펙트"를 Pool 대상으로 지목하지만, 그건
/// <b>같은 이펙트가 반복해서</b> 나갈 때의 이야기입니다. 무기 20종 × (머즐/투사체/임팩트)는
/// 서로 다른 프리팹 60개고, 각각에 Pool을 등록하면 등록 비용이 실제 재사용 이득을 넘습니다.
/// 고빈도로 나가는 기존 이펙트(FX_HOVL_MUZZLE 등)는 지금처럼 Pool을 그대로 씁니다.
///
/// 수명은 파티클 시스템에서 직접 읽습니다 — 상수로 박으면 긴 이펙트는 중간에 잘리고 짧은
/// 이펙트는 빈 오브젝트로 남습니다.
/// </summary>
public static class CatalogWeaponFx
{
    /// <summary>파티클 길이를 못 읽었을 때 쓰는 수명(초)입니다.</summary>
    private const float FallbackLifetime = 2f;

    /// <summary>이펙트가 영원히 남지 않도록 하는 상한(초)입니다. 루프 파티클이 섞여 있으면
    /// duration이 무한에 가깝게 나오는데, 무기 이펙트는 한 번 터지고 끝나야 합니다.</summary>
    private const float MaximumLifetime = 6f;

    /// <summary>이펙트를 재생합니다. prefab이 비어 있으면(팀원 저장소에 팩이 없을 때)
    /// 조용히 넘어갑니다 — 이펙트가 없다고 무기가 안 되면 안 됩니다.</summary>
    public static void Play(GameObject prefab, Vector3 position, Quaternion rotation, float scale = 1f)
    {
        GameObject instance = Spawn(prefab, position, rotation, scale);
        if (instance == null)
        {
            return;
        }

        Object.Destroy(instance, LifetimeOf(instance));
    }

    /// <summary>이펙트를 만들되 파괴하지 않고 돌려줍니다. 투사체처럼 <b>날아가는 동안</b>
    /// 계속 붙어 있어야 하는 경우에 씁니다 — 파괴 시점은 부르는 쪽이 정합니다.</summary>
    public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation,
        float scale = 1f)
    {
        if (prefab == null)
        {
            return null;
        }

        GameObject instance = Object.Instantiate(prefab, position, rotation);
        instance.transform.localScale = prefab.transform.localScale * Mathf.Max(0.01f, scale);

        // 이펙트 프리팹에 콜라이더가 들어 있으면 플레이어를 밀거나 레이캐스트에 걸립니다.
        // 팩 프리팹을 신뢰하지 않고 여기서 확실히 끕니다.
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        return instance;
    }

    /// <summary>파티클이 다 재생되기까지 걸리는 시간입니다.</summary>
    public static float LifetimeOf(GameObject instance)
    {
        if (instance == null)
        {
            return FallbackLifetime;
        }

        float longest = 0f;
        foreach (ParticleSystem system in instance.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = system.main;
            float candidate = main.duration + main.startLifetime.constantMax;
            if (candidate > longest)
            {
                longest = candidate;
            }
        }

        if (longest <= 0f)
        {
            return FallbackLifetime;
        }

        return Mathf.Min(longest, MaximumLifetime);
    }
}
