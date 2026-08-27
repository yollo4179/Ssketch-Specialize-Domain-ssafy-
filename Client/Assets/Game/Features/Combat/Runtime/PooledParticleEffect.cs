using UnityEngine;

/// <summary>
/// Hovl Studio 같은 완성형 파티클 이펙트 프리팹(자체적으로 스케일/색을 애니메이션하는
/// <see cref="FxPart"/>와 달리, ParticleSystem 여러 개로 이미 완성된 비주얼)을 Pool에서
/// 대여해 재생하고, 정해진 시간 뒤 자동으로 반환하는 얇은 래퍼입니다.
/// </summary>
public sealed class PooledParticleEffect : MonoBehaviour
{
    private float _lifetime;
    private float _elapsed;
    private bool _active;
    private PoolScope _poolScope;
    private PoolableObject _poolable;
    private ParticleSystem[] _systems;

    /// <summary>Pool에서 대여해 위치/회전을 잡고 재생을 시작합니다. lifetime 뒤 자동으로
    /// PoolScope.Return합니다. scale은 원본 프리팹 크기의 배수(기본 1) — 로켓 폭발과 핵
    /// 폭발처럼 같은 이펙트를 규모만 다르게 쓸 때를 위한 것입니다.</summary>
    public static void Spawn(
        PoolScope poolScope, ePrefabId id, Vector3 position, Quaternion rotation, float lifetime,
        float scale = 1f)
    {
        if (poolScope == null)
        {
            return;
        }

        PoolableObject pooled = poolScope.Rent(id);
        pooled.transform.SetPositionAndRotation(position, rotation);
        pooled.transform.localScale = Vector3.one * scale;

        PooledParticleEffect effect = pooled.GetComponent<PooledParticleEffect>();
        if (effect == null)
        {
            effect = pooled.gameObject.AddComponent<PooledParticleEffect>();
        }

        effect.Begin(poolScope, pooled, lifetime);
    }

    private void Begin(PoolScope poolScope, PoolableObject poolable, float lifetime)
    {
        _poolScope = poolScope;
        _poolable = poolable;
        _lifetime = lifetime;
        _elapsed = 0f;
        _active = true;

        if (_systems == null)
        {
            _systems = GetComponentsInChildren<ParticleSystem>(true);
        }

        foreach (ParticleSystem ps in _systems)
        {
            ps.Clear(true);
            ps.Play(true);
        }
    }

    private void Update()
    {
        if (!_active)
        {
            return;
        }

        _elapsed += Time.deltaTime;
        if (_elapsed < _lifetime)
        {
            return;
        }

        _active = false;
        _poolScope.Return(_poolable);
    }
}
