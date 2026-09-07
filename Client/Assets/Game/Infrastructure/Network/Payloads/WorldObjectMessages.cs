using System;
using System.Collections.Generic;

/*
 * 공용 오브젝트 wire 계약(3200~3203)입니다.
 *
 * 그림처럼 여러 사람이 함께 보고 만지는 오브젝트의 소유권과 위치를 다룹니다.
 * 공유 상태를 바꾸므로 전부 TCP입니다 — 유실되면 사람마다 다른 것을 보게 됩니다.
 *
 * 오브젝트는 캐릭터와 같은 EntityId 공간을 쓰되 1000번대 이상을 씁니다. 그래서
 * "누가 무엇을 들고 있다"를 EntityId 하나로 가리킬 수 있습니다.
 *
 * 이 패킷들은 아직 서버에 없는 클라이언트 쪽 제안입니다.
 */

/// <summary>오브젝트의 종류입니다.</summary>
public enum WorldObjectKind : byte
{
    None = 0,

    /// <summary>플레이어가 그린 그림입니다.</summary>
    Painting = 1
}

/// <summary>오브젝트에 내리는 명령입니다.</summary>
/// <remarks>
/// <see cref="CharacterActionState"/>와 섞지 않습니다. 그쪽은 UDP로 흐르는 <b>연출</b>
/// 어휘이고, 이쪽은 서버가 승인·거절하는 <b>명령</b> 어휘입니다. 하나로 합치면
/// "재생할 애니메이션"과 "하려는 행동"이 뒤섞입니다.
/// </remarks>
public enum WorldObjectCommand : byte
{
    None = 0,

    /// <summary>집어 듭니다. 남의 것이면 서버가 도둑질로 판정할 수 있습니다.</summary>
    PickUp = 1,

    /// <summary>내려놓습니다.</summary>
    Drop = 2,

    /// <summary>지정한 자리(그림이면 집)에 겁니다.</summary>
    Place = 3
}

/// <summary>오브젝트의 지속 상태 bit flags입니다.</summary>
[Flags]
public enum WorldObjectFlags : ushort
{
    None = 0,

    /// <summary>주인이 아닌 사람이 가져간 상태입니다.</summary>
    Stolen = 1 << 0,

    /// <summary>계약이 정의한 비트 전부입니다. 나머지는 수신 시 버립니다.</summary>
    Known = Stolen
}

/// <summary>공용 오브젝트 규격 상수입니다.</summary>
public static class WorldObjectProtocol
{
    /// <summary>오브젝트 한 건의 크기입니다.</summary>
    public const int RecordSize = 10;

    /// <summary>어느 자리에도 놓여 있지 않음을 뜻합니다.</summary>
    public const byte NoLocationSlot = 0xFF;

    /// <summary>
    /// 한 snapshot에 담을 수 있는 record 수의 구조적 상한입니다.
    /// </summary>
    /// <remarks>
    /// 방 정원처럼 게임 규칙에서 오는 값이 아니라 <c>uint8</c> count 필드가 정하는
    /// 한계입니다. "이 방에 오브젝트가 몇 개여야 하는가"는 방 상태를 아는 기능 서비스가
    /// 봅니다 — 코덱에 게임 규칙을 박으면 규칙이 바뀔 때 정상 패킷을 거부하게 됩니다.
    /// </remarks>
    public const int MaximumRecordsPerSnapshot = 255;
}

/// <summary>오브젝트 한 건의 상태입니다.</summary>
public sealed class WorldObjectRecord
{
    public WorldObjectRecord(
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

    /// <summary>오브젝트 자신의 EntityId입니다(1000 이상).</summary>
    public ushort EntityIdentifier { get; }

    public WorldObjectKind Kind { get; }

    /// <summary>점수가 귀속되는 주인의 EntityId입니다. 0이면 주인이 없습니다.</summary>
    public ushort OwnerEntityIdentifier { get; }

    /// <summary>지금 들고 있는 캐릭터의 EntityId입니다. 0이면 아무도 들고 있지 않습니다.</summary>
    public ushort HolderEntityIdentifier { get; }

    /// <summary>
    /// 들려 있지 않을 때 놓여 있는 자리입니다. 그림이면 집이 서 있는 링의 인덱스이며,
    /// <see cref="WorldObjectProtocol.NoLocationSlot"/>이면 어디에도 없습니다.
    /// </summary>
    /// <remarks>
    /// 집은 <c>MapLayoutConfig</c>로 모든 클라이언트가 같은 자리에 만들므로 EntityId를
    /// 주지 않고 인덱스로 가리킵니다. 오브젝트 종류가 늘어 자리 개념이 달라지면 이
    /// 필드의 뜻을 종류별로 나눠야 합니다.
    /// </remarks>
    public byte LocationSlot { get; }

    public WorldObjectFlags Flags { get; }

    public bool IsHeld => HolderEntityIdentifier != 0;
    public bool HasOwner => OwnerEntityIdentifier != 0;
    public bool IsPlaced => LocationSlot != WorldObjectProtocol.NoLocationSlot;
}

// ---------------------------------------------------------------- C2S (3200)

/// <summary>오브젝트에 명령을 요청합니다. 승인 여부는 서버가 정합니다.</summary>
public sealed class WorldObjectCommandRequest : INetworkMessage
{
    public WorldObjectCommandRequest(
        ushort entityIdentifier, WorldObjectCommand command, byte locationSlot)
    {
        EntityIdentifier = entityIdentifier;
        Command = command;
        LocationSlot = locationSlot;
    }

    public ushort EntityIdentifier { get; }
    public WorldObjectCommand Command { get; }

    /// <summary>
    /// <see cref="WorldObjectCommand.Place"/>일 때 어느 자리에 놓을지입니다.
    /// 나머지 명령에서는 <see cref="WorldObjectProtocol.NoLocationSlot"/>을 보냅니다.
    /// </summary>
    public byte LocationSlot { get; }
}

// ---------------------------------------------------------------- S2C (3201)

/// <summary>요청의 승인·거절만 담습니다.</summary>
/// <remarks>
/// 상태는 여기서 바꾸지 않습니다(정책 A). 승인됐더라도 실제 반영은 방 전체가 함께 받는
/// <see cref="WorldObjectChangedNotification"/>에서 시작합니다.
/// </remarks>
public sealed class WorldObjectCommandResponse : INetworkMessage
{
    public WorldObjectCommandResponse(
        PacketResultCode result, ushort entityIdentifier, WorldObjectCommand command)
    {
        Result = result;
        EntityIdentifier = entityIdentifier;
        Command = command;
    }

    public PacketResultCode Result { get; }

    /// <summary>어떤 요청에 대한 응답인지 확인하기 위해 되돌려 주는 값입니다.</summary>
    public ushort EntityIdentifier { get; }

    public WorldObjectCommand Command { get; }
}

// ---------------------------------------------------------------- Broad (3202)

/// <summary>오브젝트 한 건의 상태가 서버에서 확정되어 바뀌었음을 알립니다.</summary>
public sealed class WorldObjectChangedNotification : INetworkMessage
{
    public WorldObjectChangedNotification(WorldObjectRecord record) =>
        Record = record ?? throw new ArgumentNullException(nameof(record));

    public WorldObjectRecord Record { get; }
}

// ---------------------------------------------------------------- Broad (3203)

/// <summary>
/// 방 안 오브젝트 전체 목록입니다. 입장하거나 씬에 진입한 클라이언트가 현재 상태를
/// 한 번에 맞추는 용도입니다.
/// </summary>
public sealed class WorldObjectSnapshotNotification : INetworkMessage
{
    public WorldObjectSnapshotNotification(IReadOnlyList<WorldObjectRecord> objects) =>
        Objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public IReadOnlyList<WorldObjectRecord> Objects { get; }
}

// ---------------------------------------------------------------- 코덱

internal static class WorldObjectCodecUtility
{
    internal static void Write(PacketWriter writer, WorldObjectRecord record)
    {
        writer.WriteUInt16(record.EntityIdentifier);
        writer.WriteUInt8((byte)record.Kind);
        writer.WriteUInt16(record.OwnerEntityIdentifier);
        writer.WriteUInt16(record.HolderEntityIdentifier);
        writer.WriteUInt8(record.LocationSlot);
        writer.WriteUInt16((ushort)record.Flags);
    }

    internal static WorldObjectRecord Read(ref PacketReader reader)
    {
        ushort entityIdentifier = reader.ReadUInt16();
        WorldObjectKind kind = ReadKind(ref reader);
        ushort ownerEntityIdentifier = reader.ReadUInt16();
        ushort holderEntityIdentifier = reader.ReadUInt16();
        byte locationSlot = reader.ReadUInt8();
        WorldObjectFlags flags = (WorldObjectFlags)reader.ReadUInt16() & WorldObjectFlags.Known;

        return new WorldObjectRecord(entityIdentifier, kind,
            ownerEntityIdentifier, holderEntityIdentifier, locationSlot, flags);
    }

    /// <summary>
    /// 모르는 종류는 <see cref="WorldObjectKind.None"/>으로 강등합니다.
    /// </summary>
    /// <remarks>
    /// 서버가 새 오브젝트 종류를 먼저 추가해도 세션을 끊지 않기 위한 것입니다.
    /// 종류를 모르면 화면에 만들지 못할 뿐이고, 그 판단은 기능 서비스가 합니다.
    /// </remarks>
    internal static WorldObjectKind ReadKind(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        return value <= (byte)WorldObjectKind.Painting
            ? (WorldObjectKind)value
            : WorldObjectKind.None;
    }

    /// <summary>
    /// 모르는 명령은 거부합니다. 종류·연출값과 달리 명령은 <b>무엇을 할지</b>를 정하므로,
    /// 모르는 채로 넘어가면 서버와 클라이언트가 서로 다른 일을 했다고 믿게 됩니다.
    /// </summary>
    internal static WorldObjectCommand ReadCommand(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        if (value > (byte)WorldObjectCommand.Place)
            throw new ProtocolViolationException($"Unknown WorldObjectCommand: {value}.");
        return (WorldObjectCommand)value;
    }
}

public sealed class WorldObjectCommandRequestCodec : IPayloadCodec<WorldObjectCommandRequest>
{
    public byte[] Encode(WorldObjectCommandRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(4);
        writer.WriteUInt16(message.EntityIdentifier);
        writer.WriteUInt8((byte)message.Command);
        writer.WriteUInt8(message.LocationSlot);
        return writer.ToArray();
    }

    public WorldObjectCommandRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ushort entityIdentifier = reader.ReadUInt16();
        WorldObjectCommand command = WorldObjectCodecUtility.ReadCommand(ref reader);
        byte locationSlot = reader.ReadUInt8();
        reader.EnsureFullyConsumed(nameof(WorldObjectCommandRequest));
        return new WorldObjectCommandRequest(entityIdentifier, command, locationSlot);
    }
}

public sealed class WorldObjectCommandResponseCodec : IPayloadCodec<WorldObjectCommandResponse>
{
    public byte[] Encode(WorldObjectCommandResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(5);
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt16(message.EntityIdentifier);
        writer.WriteUInt8((byte)message.Command);
        return writer.ToArray();
    }

    public WorldObjectCommandResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        ushort entityIdentifier = reader.ReadUInt16();
        WorldObjectCommand command = WorldObjectCodecUtility.ReadCommand(ref reader);
        reader.EnsureFullyConsumed(nameof(WorldObjectCommandResponse));
        return new WorldObjectCommandResponse(result, entityIdentifier, command);
    }
}

public sealed class WorldObjectChangedNotificationCodec
    : IPayloadCodec<WorldObjectChangedNotification>
{
    public byte[] Encode(WorldObjectChangedNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(WorldObjectProtocol.RecordSize);
        WorldObjectCodecUtility.Write(writer, message.Record);
        return writer.ToArray();
    }

    public WorldObjectChangedNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        WorldObjectRecord record = WorldObjectCodecUtility.Read(ref reader);
        reader.EnsureFullyConsumed(nameof(WorldObjectChangedNotification));
        return new WorldObjectChangedNotification(record);
    }
}

public sealed class WorldObjectSnapshotNotificationCodec
    : IPayloadCodec<WorldObjectSnapshotNotification>
{
    public byte[] Encode(WorldObjectSnapshotNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        int count = message.Objects.Count;
        if (count > WorldObjectProtocol.MaximumRecordsPerSnapshot)
            throw new ProtocolViolationException(
                $"Snapshot carries {count} objects but the count field holds at most " +
                $"{WorldObjectProtocol.MaximumRecordsPerSnapshot}.");

        PacketWriter writer = new PacketWriter(1 + WorldObjectProtocol.RecordSize * count);
        writer.WriteUInt8((byte)count);
        for (int i = 0; i < count; i++)
        {
            WorldObjectRecord record = message.Objects[i];
            if (record == null)
                throw new ArgumentException($"Object record {i} is null.", nameof(message));
            WorldObjectCodecUtility.Write(writer, record);
        }

        return writer.ToArray();
    }

    public WorldObjectSnapshotNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        int count = reader.ReadUInt8();

        // count를 믿고 읽다가 중간에 터지면 몇 번째에서 모자랐는지만 남습니다.
        // 먼저 대조하면 선언한 개수와 실제 바이트가 함께 남습니다.
        int expected = WorldObjectProtocol.RecordSize * count;
        if (reader.Remaining != expected)
            throw new ProtocolViolationException(
                $"Snapshot declares {count} object(s) requiring {expected} byte(s) " +
                $"but {reader.Remaining} byte(s) remain.");

        WorldObjectRecord[] objects = new WorldObjectRecord[count];
        for (int i = 0; i < count; i++)
            objects[i] = WorldObjectCodecUtility.Read(ref reader);

        reader.EnsureFullyConsumed(nameof(WorldObjectSnapshotNotification));
        return new WorldObjectSnapshotNotification(objects);
    }
}
