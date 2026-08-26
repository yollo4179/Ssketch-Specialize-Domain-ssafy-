public readonly struct PoolInfo
{
    internal PoolInfo(
        ePrefabId prefabId,
        int totalCount,
        int rentedCount,
        int availableCount,
        int maxRetainedCount)
    {
        ePrefabId = prefabId;
        TotalCount = totalCount;
        RentedCount = rentedCount;
        AvailableCount = availableCount;
        MaxRetainedCount = maxRetainedCount;
    }

    public ePrefabId ePrefabId { get; }
    public int TotalCount { get; }
    public int RentedCount { get; }
    public int AvailableCount { get; }
    public int MaxRetainedCount { get; }
}
