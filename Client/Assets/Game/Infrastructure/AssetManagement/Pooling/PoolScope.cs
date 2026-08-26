using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class PoolScope : IDisposable
{
    private readonly PoolManager _poolManager;
    private readonly PrefabFactory _prefabFactory;
    private readonly Dictionary<ePrefabId, ObjectPool> _pools = new();
    private readonly Transform _root;

    private bool _disposed;

    internal PoolScope(
        PoolManager poolManager,
        PrefabFactory prefabFactory,
        Transform parent,
        eSceneId sceneId)
    {
        _poolManager = poolManager
            ?? throw new ArgumentNullException(nameof(poolManager));
        _prefabFactory = prefabFactory
            ?? throw new ArgumentNullException(nameof(prefabFactory));

        eSceneId = sceneId;

        var rootObject = new GameObject($"PoolScope_{sceneId}");
        _root = rootObject.transform;
        _root.SetParent(parent, false);
    }

    public eSceneId eSceneId { get; }
    public int PoolCount => _pools.Count;
    /// <summary>앱 종료/Play 모드 종료 시 GameInstance(DontDestroyOnLoad)와 씬 EntryPoint의
    /// OnDestroy 순서가 보장되지 않아, PoolManager.Dispose가 먼저 이 Scope를 정리했을 수
    /// 있습니다. 이 경우 호출자는 Return을 건너뛰어야 합니다 — 이미 이 Scope의 Dispose가
    /// 인스턴스를 정리하는 중입니다.</summary>
    public bool IsDisposed => _disposed;
    /**********************************풀 등록 + 동적 배열 할당******/
    public void Register(
        ePrefabId prefabId,
        int initialCount,
        int expandCount = 1)
    {
        Register(
            new[]
            {
                new PoolRegistrationInfo(
                    prefabId,
                    initialCount,
                    expandCount)
            });
    }

    public void Register(
        ePrefabId prefabId,
        int initialCount,
        int expandCount,
        int maxRetainedCount)
    {
        Register(
            new[]
            {
                new PoolRegistrationInfo(
                    prefabId,
                    initialCount,
                    expandCount,
                    maxRetainedCount)
            });
    }
    // /**********************************풀을 한번에 등록하고 싶으면 리스트로 전달하시오******/
    public void Register(IReadOnlyList<PoolRegistrationInfo> registrations)
    {
        ThrowIfDisposed();

        if (registrations == null)
        {
            throw new ArgumentNullException(nameof(registrations));
        }

        var registeredIds = new HashSet<ePrefabId>();

        for (int index = 0; index < registrations.Count; index++)
        {
            PoolRegistrationInfo registration = registrations[index];

            if (registration == null)
            {
                throw new InvalidOperationException(
                    $"{eSceneId} Scope의 {index}번 Pool 등록 정보가 비어 있습니다.");
            }

            if (registration.ePrefabId == ePrefabId.NONE)
            {
                throw new InvalidOperationException(
                    $"{eSceneId} Scope의 {index}번 Pool에 PrefabId가 지정되지 않았습니다.");
            }

            if (registration.InitialCount < 0
                || registration.ExpandCount <= 0
                || registration.MaxRetainedCount < 0
                || (registration.MaxRetainedCount > 0
                    && (registration.InitialCount > registration.MaxRetainedCount
                        || registration.ExpandCount > registration.MaxRetainedCount)))
            {
                throw new InvalidOperationException(
                    $"{eSceneId} Scope의 {registration.ePrefabId} Pool 개수 설정이 올바르지 않습니다.");
            }

            if (_pools.ContainsKey(registration.ePrefabId)
                || !registeredIds.Add(registration.ePrefabId))
            {
                throw new InvalidOperationException(
                    $"{eSceneId} Scope에 {registration.ePrefabId} Pool이 중복 등록되었습니다.");
            }
        }

        for (int index = 0; index < registrations.Count; index++)
        {
            PoolRegistrationInfo registration = registrations[index];

            _pools.Add(
                registration.ePrefabId,
                new ObjectPool(
                    registration.ePrefabId,
                    _prefabFactory,
                    _root,
                    registration.InitialCount,
                    registration.ExpandCount,
                    registration.MaxRetainedCount));
        }
    }
    /**********************************풀 등록 + 동적 배열 할당******/


    public PoolableObject Rent(ePrefabId id, Transform parent = null)
    {
        ThrowIfDisposed();
        return GetRegisteredPool(id).Rent(parent);
    }

    public void Resize(ePrefabId id, int targetCount)
    {
        ThrowIfDisposed();
        GetRegisteredPool(id).Resize(targetCount);
    }

    public bool Return(GameObject instance)
    {
        if (instance == null)
        {
            return false;
        }

        return Return(instance.GetComponent<PoolableObject>());
    }

    public bool Return(PoolableObject instance)
    {
        ThrowIfDisposed();

        if (instance == null
            || instance.ePrefabId == ePrefabId.NONE
            || !_pools.TryGetValue(instance.ePrefabId, out ObjectPool pool)
            || !ReferenceEquals(instance.Owner, pool))
        {
            return false;
        }

        return pool.Return(instance);
    }

    public bool TryGetPoolInfo(
        ePrefabId id,
        out PoolInfo poolInfo)
    {
        ThrowIfDisposed();

        if (!_pools.TryGetValue(id, out ObjectPool pool))
        {
            poolInfo = default;
            return false;
        }

        poolInfo = CreatePoolInfo(pool);
        return true;
    }

    public IReadOnlyList<PoolInfo> GetAllPoolInfo()
    {
        ThrowIfDisposed();

        var poolInfoList = new List<PoolInfo>(_pools.Count);
        foreach (ObjectPool pool in _pools.Values)
        {
            poolInfoList.Add(CreatePoolInfo(pool));
        }

        return poolInfoList;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        foreach (ObjectPool pool in _pools.Values)
        {
            pool.Dispose();
        }

        _pools.Clear();

        if (_root != null)
        {
            Object.Destroy(_root.gameObject);
        }

        _poolManager.ReleaseScope(this);
    }

    private ObjectPool GetRegisteredPool(ePrefabId id)
    {
        if (_pools.TryGetValue(id, out ObjectPool pool))
        {
            return pool;
        }

        throw new KeyNotFoundException(
            $"{eSceneId} Scope에 {id} Pool이 등록되지 않았습니다.");
    }

    private static PoolInfo CreatePoolInfo(ObjectPool pool)
    {
        return new PoolInfo(
            pool.ePrefabId,
            pool.TotalCount,
            pool.RentedCount,
            pool.AvailableCount,
            pool.MaxRetainedCount);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(PoolScope));
        }
    }
}
