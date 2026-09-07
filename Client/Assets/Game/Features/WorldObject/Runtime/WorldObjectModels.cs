/*
 * 공용 오브젝트 기능의 도메인 타입입니다.
 *
 * wire DTO(WorldObjectRecord)를 게임 코드에 그대로 노출하지 않기 위한 경계입니다.
 * 다만 WorldObjectKind / WorldObjectFlags / WorldObjectCommand는 다시 선언하지 않고
 * 그대로 재사용합니다 — RoomModels가 RoomState / PacketResultCode를 그대로 쓰는 것과
 * 같은 판단입니다. 값 계약이 1:1로 같은데 이름만 바꾼 enum을 하나 더 두면 매핑 코드만
 * 늘고 어긋날 자리가 생깁니다.
 */

/// <summary>공용 오브젝트 하나의 현재 상태입니다.</summary>
public sealed class WorldObjectState
{
    public WorldObjectState(
        ushort entityIdentifier,
        WorldObjectKind kind,
        ushort ownerEntityIdentifier,
        ushort holderEntityIdentifier,
        byte locationSlot,
        WorldObjectFlags flags)
    {
        EntityIdentifier = entityIdentifier;
        Kind = kind;
        OwnerEntityIdentifier = ownerEntityIdentifier;
        HolderEntityIdentifier = holderEntityIdentifier;
        LocationSlot = locationSlot;
        Flags = flags;
    }

    public ushort EntityIdentifier { get; }
    public WorldObjectKind Kind { get; }

    /// <summary>점수가 귀속되는 주인의 EntityId입니다. 0이면 주인이 없습니다.</summary>
    public ushort OwnerEntityIdentifier { get; }

    /// <summary>지금 들고 있는 캐릭터의 EntityId입니다. 0이면 아무도 들고 있지 않습니다.</summary>
    public ushort HolderEntityIdentifier { get; }

    /// <summary>놓여 있는 자리입니다. 그림이면 집이 선 링의 인덱스입니다.</summary>
    public byte LocationSlot { get; }

    public WorldObjectFlags Flags { get; }

    public bool IsHeld => HolderEntityIdentifier != 0;
    public bool HasOwner => OwnerEntityIdentifier != 0;
    public bool IsPlaced => LocationSlot != WorldObjectProtocol.NoLocationSlot;
    public bool IsStolen => (Flags & WorldObjectFlags.Stolen) != 0;

    /// <summary>이 오브젝트를 화면에 만들 수 있는 종류인지입니다.</summary>
    public bool IsRenderable => Kind != WorldObjectKind.None;

    internal static WorldObjectState FromRecord(WorldObjectRecord record) =>
        new WorldObjectState(
            record.EntityIdentifier, record.Kind,
            record.OwnerEntityIdentifier, record.HolderEntityIdentifier,
            record.LocationSlot, record.Flags);
}

/// <summary>
/// 서버가 확정한 오브젝트 상태 변화 한 건입니다.
/// </summary>
/// <remarks>
/// 변화 종류를 <c>HolderChanged</c> / <c>OwnerChanged</c>처럼 타입으로 나누지 않고
/// 이전·현재 값을 함께 줍니다. 소비자가 실제로 알고 싶은 것은 "무엇이 달라졌는가"인데,
/// 그건 두 값을 비교하면 나오고 미리 분류해 두면 조합(주인과 소지자가 동시에 바뀌는
/// 도둑질 같은 경우)을 표현하지 못합니다.
/// </remarks>
public sealed class WorldObjectChange
{
    public WorldObjectChange(WorldObjectState previous, WorldObjectState current)
    {
        Previous = previous;
        Current = current;
    }

    /// <summary>변화 이전 상태입니다. 이번에 처음 알게 된 오브젝트면 null입니다.</summary>
    public WorldObjectState Previous { get; }

    public WorldObjectState Current { get; }

    public bool IsNew => Previous == null;

    public bool HolderChanged =>
        Previous == null || Previous.HolderEntityIdentifier != Current.HolderEntityIdentifier;

    public bool OwnerChanged =>
        Previous == null || Previous.OwnerEntityIdentifier != Current.OwnerEntityIdentifier;

    public bool LocationChanged =>
        Previous == null || Previous.LocationSlot != Current.LocationSlot;

    /// <summary>이번 변화로 도난 상태가 되었으면 true입니다.</summary>
    public bool BecameStolen => Current.IsStolen && (Previous == null || !Previous.IsStolen);
}

/// <summary>오브젝트 명령 한 건의 결과입니다.</summary>
public sealed class WorldObjectCommandResult
{
    public WorldObjectCommandResult(PacketResultCode result) => Result = result;
    public PacketResultCode Result { get; }
    public bool IsSuccess => Result == PacketResultCode.Success;
}
