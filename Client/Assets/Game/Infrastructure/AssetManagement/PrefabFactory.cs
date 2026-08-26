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
