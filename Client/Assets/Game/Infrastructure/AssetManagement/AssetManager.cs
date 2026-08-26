using System;
using UnityEngine;

public sealed class AssetManager : IDisposable
{
    private PrefabCatalog _prefabCatalog;

    public AssetManager(PrefabCatalog prefabCatalog)
    {
        _prefabCatalog = prefabCatalog != null
            ? prefabCatalog
            : throw new ArgumentNullException(nameof(prefabCatalog));

        _prefabCatalog.Initialize();
    }

    public GameObject GetPrefab(ePrefabId id)
    {
        ThrowIfDisposed();
        return _prefabCatalog.Get(id);
    }

    public bool TryGetPrefab(ePrefabId id, out GameObject prefab)
    {
        ThrowIfDisposed();
        return _prefabCatalog.TryGet(id, out prefab);
    }

    public void Dispose()
    {
        _prefabCatalog = null;
    }

    private void ThrowIfDisposed()
    {
        if (_prefabCatalog == null)
        {
            throw new ObjectDisposedException(nameof(AssetManager));
        }
    }
}
