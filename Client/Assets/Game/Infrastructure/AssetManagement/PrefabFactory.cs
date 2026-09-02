using System;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class PrefabFactory
{
    private readonly AssetManager _assetManager;

    public PrefabFactory(AssetManager assetManager)
    {
        _assetManager = assetManager
            ?? throw new ArgumentNullException(nameof(assetManager));
    }

    /// <summary>인스턴스가 아니라 <b>원본</b> 프리팹이 필요할 때 씁니다. 런타임에 붙이는
    /// 컴포넌트가 "재생할 이펙트"를 참조로 들고 있어야 하는 경우가 있는데(StunReaction),
    /// 그때 미리 하나 만들어 두는 건 낭비이고 꺼둔 인스턴스가 씬에 남습니다.</summary>
    public bool TryGetPrefab(ePrefabId id, out GameObject prefab)
    {
        return _assetManager.TryGetPrefab(id, out prefab);
    }

    public GameObject Create(
        ePrefabId id,
        Transform parent = null,
        bool worldPositionStays = false)
    {
        GameObject prefab = _assetManager.GetPrefab(id);
        GameObject instance = Object.Instantiate(prefab, parent, worldPositionStays);
        instance.name = prefab.name;
        return instance;
    }

    public GameObject Create(
        ePrefabId id,
        Vector3 position,
        Quaternion rotation,
        Transform parent = null)
    {
        GameObject prefab = _assetManager.GetPrefab(id);
        GameObject instance = Object.Instantiate(
            prefab,
            position,
            rotation,
            parent);
        instance.name = prefab.name;
        return instance;
    }
}
