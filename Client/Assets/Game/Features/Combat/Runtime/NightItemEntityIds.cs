/// <summary>밤 지급용 5라운드 × 6인 슬롯입니다. 그림 할당기는 이 구간을 건너뜁니다.</summary>
public static class NightItemEntityIds
{
    public const uint FirstOffset = 512;
    public const int MaximumPlayers = 6;
    public const int MaximumRounds = 5;
    public const uint ReservedCount = MaximumPlayers * MaximumRounds;

    public static bool TryGet(uint dynamicBase, byte round, int playerSlot, out uint entity)
    {
        entity = 0;
        if (round < 1 || round > MaximumRounds || playerSlot < 0 || playerSlot >= MaximumPlayers ||
            dynamicBase < EntityIdRange.WorldObjectBegin ||
            dynamicBase > EntityIdRange.WorldObjectEnd - FirstOffset - ReservedCount + 1)
            return false;
        entity = dynamicBase + FirstOffset + (uint)(round - 1) * MaximumPlayers + (uint)playerSlot;
        return true;
    }

    public static bool IsReserved(uint dynamicBase, uint entity) =>
        TryGet(dynamicBase, 1, 0, out uint first) && entity >= first && entity - first < ReservedCount;
}
