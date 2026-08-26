using System;
using UnityEngine;

[Serializable]
public sealed class PoolRegistrationInfo
{
    [SerializeField] private ePrefabId _prefabId = ePrefabId.NONE;
    [SerializeField, Min(0)] private int _initialCount;
    [SerializeField, Min(1)] private int _expandCount = 1;
    [SerializeField, Min(0)]
    [Tooltip("0이면 Initial Count와 Expand Count에 맞춰 자동으로 결정됩니다.")]
    private int _maxRetainedCount;

    public PoolRegistrationInfo()
    {
    }

    public PoolRegistrationInfo(
        ePrefabId prefabId,
        int initialCount,
        int expandCount = 1)
        : this(
            prefabId,
            initialCount,
            expandCount,
            0)
    {
    }

    public PoolRegistrationInfo(
        ePrefabId prefabId,
        int initialCount,
        int expandCount,
        int maxRetainedCount)
    {
        _prefabId = prefabId;
        _initialCount = initialCount;
        _expandCount = expandCount;
        _maxRetainedCount = maxRetainedCount;
    }

    public ePrefabId ePrefabId => _prefabId;
    public int InitialCount => _initialCount;
    public int ExpandCount => _expandCount;
    public int MaxRetainedCount => _maxRetainedCount;
}
