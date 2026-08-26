using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

internal sealed class ObjectPool : IDisposable
{
    private readonly ePrefabId _prefabId;
    private readonly PrefabFactory _prefabFactory;
    private readonly Transform _root;
    private readonly int _expandCount;
    private readonly bool _usesAutomaticMaxRetainedCount;
    private int _maxRetainedCount;
    private readonly Queue<PoolableObject> _available;
    private readonly HashSet<PoolableObject> _instances;

    private bool _disposed;

    public ObjectPool(
        ePrefabId prefabId,
        PrefabFactory prefabFactory,
        Transform parent,
        int initialCount,
        int expandCount,
        int maxRetainedCount)
    {
        if (prefabId == ePrefabId.NONE)
        {
            throw new ArgumentException(
                "ePrefabId.NONE으로 Pool을 만들 수 없습니다.",
                nameof(prefabId));
        }

        if (initialCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(initialCount));
        }

        bool usesAutomaticMaxRetainedCount = maxRetainedCount == 0;
        int resolvedMaxRetainedCount = usesAutomaticMaxRetainedCount
            ? Math.Max(1, Math.Max(initialCount, expandCount))
            : maxRetainedCount;

        if (resolvedMaxRetainedCount <= 0
            || initialCount > resolvedMaxRetainedCount)
        {
            throw new ArgumentOutOfRangeException(nameof(maxRetainedCount));
        }

        if (expandCount <= 0 || expandCount > resolvedMaxRetainedCount)
        {
            throw new ArgumentOutOfRangeException(nameof(expandCount));
        }
        //원본 (프리팹 아이디)
        _prefabId = prefabId;
        // 공장 (프로토 타입 패턴 적용- 복제를 생성합니다.)
        _prefabFactory = prefabFactory
            ?? throw new ArgumentNullException(nameof(prefabFactory));
        _expandCount = expandCount;
        _usesAutomaticMaxRetainedCount = usesAutomaticMaxRetainedCount;
        _maxRetainedCount = resolvedMaxRetainedCount;
        //렌트 가능한 오브젝트를 담는 큐와 전체 인스턴스를 담는 해시셋을 초기화합니다.
        _available = new Queue<PoolableObject>(initialCount);
        _instances = new HashSet<PoolableObject>(initialCount);

        var rootObject = new GameObject($"Pool_{prefabId}");
        _root = rootObject.transform;
        _root.SetParent(parent, false);

        Resize(initialCount);
    }

    public ePrefabId ePrefabId => _prefabId;
    internal int TotalCount => _instances.Count;
    internal int AvailableCount => _available.Count;
    internal int RentedCount => TotalCount - AvailableCount;
    internal int MaxRetainedCount => _maxRetainedCount;
    //parent는 World Space에서 렌트된 오브젝트의 부모가 될 Transform입니다.( 어떤 모델의 특정뼈 (무기가 될수 도 있고,
    public PoolableObject Rent(Transform parent)
    {
        ThrowIfDisposed();

        PoolableObject instance = TakeAvailableInstance();
        if (instance == null)
        {
            Expand(_expandCount);
            instance = TakeAvailableInstance();
        }

        Transform instanceTransform = instance.transform;
        instanceTransform.SetParent(parent, false);
        ResetLocalTransform(instanceTransform);
        instance.gameObject.SetActive(true);
        instance.NotifyRent();
        return instance;
    }

    public bool Return(PoolableObject instance)
    {
        ThrowIfDisposed();

        if (instance == null
            || !ReferenceEquals(instance.Owner, this)
            || !instance.IsRented)
        {
            return false;
        }

        instance.NotifyReturn();

        if (_available.Count >= _maxRetainedCount)
        {
            _instances.Remove(instance);
            Object.Destroy(instance.gameObject);
            return true;
        }

        Store(instance);
        return true;
    }

    public void Resize(int targetCount)
    {
        ThrowIfDisposed();

        int minimumCount = RentedCount;
        if (targetCount < minimumCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetCount),
                targetCount,
                $"현재 {_prefabId} Pool은 대여 중인 {minimumCount}개보다 "
                + "작게 줄일 수 없습니다.");
        }

        int maximumCount = RentedCount + _maxRetainedCount;
        if (!_usesAutomaticMaxRetainedCount && targetCount > maximumCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetCount),
                targetCount,
                $"현재 {_prefabId} Pool은 최대 {maximumCount}개까지 "
                + "크기를 조절할 수 있습니다.");
        }

        if (_usesAutomaticMaxRetainedCount)
        {
            _maxRetainedCount = Math.Max(
                1,
                Math.Max(_expandCount, targetCount));
        }

        while (TotalCount < targetCount)
        {
            PoolableObject instance = CreateInstance();
            Store(instance);
        }

        while (TotalCount > targetCount && _available.Count > 0)
        {
            PoolableObject instance = _available.Dequeue();
            if (instance == null)
            {
                _instances.Remove(instance);
                continue;
            }

            _instances.Remove(instance);
            Object.Destroy(instance.gameObject);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        foreach (PoolableObject instance in _instances)
        {
            if (instance != null)
            {
                Object.Destroy(instance.gameObject);
            }
        }

        _instances.Clear();
        _available.Clear();

        if (_root != null)
        {
            Object.Destroy(_root.gameObject);
        }
    }

    private PoolableObject CreateInstance()
    {
        GameObject gameObject = _prefabFactory.Create(_prefabId, _root);
        PoolableObject instance = gameObject.GetComponent<PoolableObject>();
        if (instance == null)
        {
            instance = gameObject.AddComponent<PoolableObject>();
        }

        instance.Bind(this, _prefabId);
        _instances.Add(instance);
        return instance;
    }

    private void Expand(int count)
    {
        for (int index = 0; index < count; index++)
        {
            PoolableObject instance = CreateInstance();
            Store(instance);
        }

        if (_usesAutomaticMaxRetainedCount)
        {
            _maxRetainedCount = Math.Max(
                _maxRetainedCount,
                TotalCount);
        }
    }

    private PoolableObject TakeAvailableInstance()
    {
        while (_available.Count > 0)
        {
            PoolableObject instance = _available.Dequeue();
            if (instance != null)
            {
                return instance;
            }
        }

        return null;
    }

    private void Store(PoolableObject instance)
    {
        Transform instanceTransform = instance.transform;
        instanceTransform.SetParent(_root, false);
        ResetLocalTransform(instanceTransform);
        instance.gameObject.SetActive(false);
        _available.Enqueue(instance);
    }

    private static void ResetLocalTransform(Transform target)
    {
        target.localPosition = Vector3.zero;
        target.localRotation = Quaternion.identity;
        target.localScale = Vector3.one;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException($"ObjectPool<{_prefabId}>");
        }
    }
}
