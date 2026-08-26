using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class PoolManager : IDisposable
{
    private readonly PrefabFactory _prefabFactory;
    private readonly Dictionary<eSceneId, PoolScope> _scopes = new();
    private readonly Transform _root;

    private bool _disposed;

    public PoolManager(PrefabFactory prefabFactory, Transform root = null)
    {
        _prefabFactory = prefabFactory
            ?? throw new ArgumentNullException(nameof(prefabFactory));

        if (root != null)
        {
            _root = root;
            return;
        }

        var rootObject = new GameObject("@GlobalPoolRoot");
        _root = rootObject.transform;
        Object.DontDestroyOnLoad(rootObject);
    }
    //PoolScope는 World별로 관리됩니다, SceneId마다  PoolScope를 생성하고 관리합니다.
    public PoolScope CreateScope(eSceneId sceneId)
    {
        ThrowIfDisposed();

        if (_scopes.ContainsKey(sceneId))
        {
            throw new InvalidOperationException(
                $"{sceneId} PoolScope가 이미 생성되어 있습니다.");
        }

        var scope = new PoolScope(
            this,
            _prefabFactory,
            _root,
            sceneId);
        _scopes.Add(sceneId, scope);
        return scope;
    }

    internal void ReleaseScope(PoolScope scope)
    {
        if (scope == null)
        {
            return;
        }

        if (_scopes.TryGetValue(scope.eSceneId, out PoolScope current)
            && ReferenceEquals(current, scope))
        {
            _scopes.Remove(scope.eSceneId);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        var scopes = new List<PoolScope>(_scopes.Values);
        for (int index = 0; index < scopes.Count; index++)
        {
            scopes[index].Dispose();
        }

        _scopes.Clear();

        if (_root != null)
        {
            Object.Destroy(_root.gameObject);
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(PoolManager));
        }
    }
}
