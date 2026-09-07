using System;
using System.Collections.Generic;

/// <summary>
/// 패키지의 WorldContext를 현재 저장소 식별자 규격에 맞춘 값입니다. RoomId는 기존 TCP
/// 계약과 같은 ulong이고 EntityId는 각 record에서 ushort를 사용합니다.
/// </summary>
public readonly struct HostAuthorityWorldContext : IEquatable<HostAuthorityWorldContext>
{
    public HostAuthorityWorldContext(
        ulong roomIdentifier,
        uint worldEpoch,
        uint authorityEpoch)
    {
        RoomIdentifier = roomIdentifier;
        WorldEpoch = worldEpoch;
        AuthorityEpoch = authorityEpoch;
    }

    public ulong RoomIdentifier { get; }
    public uint WorldEpoch { get; }
    public uint AuthorityEpoch { get; }

    public bool Equals(HostAuthorityWorldContext other) =>
        RoomIdentifier == other.RoomIdentifier
        && WorldEpoch == other.WorldEpoch
        && AuthorityEpoch == other.AuthorityEpoch;

    public override bool Equals(object obj) =>
        obj is HostAuthorityWorldContext other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = RoomIdentifier.GetHashCode();
            hash = (hash * 397) ^ (int)WorldEpoch;
            hash = (hash * 397) ^ (int)AuthorityEpoch;
            return hash;
        }
    }

    public static bool operator ==(
        HostAuthorityWorldContext left,
        HostAuthorityWorldContext right) => left.Equals(right);

    public static bool operator !=(
        HostAuthorityWorldContext left,
        HostAuthorityWorldContext right) => !left.Equals(right);
}

/// <summary>Unity 타입을 포함하지 않는 22-byte 입력 명령 record입니다.</summary>
public sealed class HostInputCommandRecord
{
    public HostInputCommandRecord(
        uint inputTick,
        sbyte moveX,
        sbyte moveZ,
        ushort aimYaw,
        short aimPitch,
        ushort heldButtons,
        ushort pressedButtons,
        uint shotIdentifier,
        uint viewTick)
    {
        InputTick = inputTick;
        MoveX = moveX;
        MoveZ = moveZ;
        AimYaw = aimYaw;
        AimPitch = aimPitch;
        HeldButtons = heldButtons;
        PressedButtons = pressedButtons;
        ShotIdentifier = shotIdentifier;
        ViewTick = viewTick;
    }

    public uint InputTick { get; }
    public sbyte MoveX { get; }
    public sbyte MoveZ { get; }
    public ushort AimYaw { get; }
    public short AimPitch { get; }
    public ushort HeldButtons { get; }
    public ushort PressedButtons { get; }
    public uint ShotIdentifier { get; }
    public uint ViewTick { get; }
}

public sealed class PlayerInputBatchRequest : INetworkMessage
{
    public PlayerInputBatchRequest(
        HostAuthorityWorldContext context,
        ushort actorEntityIdentifier,
        IReadOnlyList<HostInputCommandRecord> commands)
    {
        Context = context;
        ActorEntityIdentifier = actorEntityIdentifier;
        Commands = commands ?? throw new ArgumentNullException(nameof(commands));
    }

    public HostAuthorityWorldContext Context { get; }
    public ushort ActorEntityIdentifier { get; }
    public IReadOnlyList<HostInputCommandRecord> Commands { get; }
}

/// <summary>Relay가 Session 소유자를 검증한 뒤 host에게 전달하는 입력 batch입니다.</summary>
public sealed class PlayerInputBatchNotification : INetworkMessage
{
    public PlayerInputBatchNotification(
        HostAuthorityWorldContext context,
        ushort actorEntityIdentifier,
        IReadOnlyList<HostInputCommandRecord> commands)
    {
        Context = context;
        ActorEntityIdentifier = actorEntityIdentifier;
        Commands = commands ?? throw new ArgumentNullException(nameof(commands));
    }

    public HostAuthorityWorldContext Context { get; }
    public ushort ActorEntityIdentifier { get; }
    public IReadOnlyList<HostInputCommandRecord> Commands { get; }
}

/// <summary>Unity 타입을 포함하지 않는 host character snapshot record입니다.</summary>
public sealed class HostCharacterStateRecord
{
    public HostCharacterStateRecord(
        ushort entityIdentifier,
        uint stateRevision,
        uint lastResolvedInputTick,
        float positionX,
        float positionY,
        float positionZ,
        float visualYaw,
        float motorVelocityX,
        float motorVelocityY,
        float motorVelocityZ,
        float externalVelocityX,
        float externalVelocityY,
        float externalVelocityZ,
        byte flags)
    {
        EntityIdentifier = entityIdentifier;
        StateRevision = stateRevision;
        LastResolvedInputTick = lastResolvedInputTick;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        VisualYaw = visualYaw;
        MotorVelocityX = motorVelocityX;
        MotorVelocityY = motorVelocityY;
        MotorVelocityZ = motorVelocityZ;
        ExternalVelocityX = externalVelocityX;
        ExternalVelocityY = externalVelocityY;
        ExternalVelocityZ = externalVelocityZ;
        Flags = flags;
    }

    public ushort EntityIdentifier { get; }
    public uint StateRevision { get; }
    public uint LastResolvedInputTick { get; }
    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }
    public float VisualYaw { get; }
    public float MotorVelocityX { get; }
    public float MotorVelocityY { get; }
    public float MotorVelocityZ { get; }
    public float ExternalVelocityX { get; }
    public float ExternalVelocityY { get; }
    public float ExternalVelocityZ { get; }
    public byte Flags { get; }

    public bool IsGrounded => (Flags & HostAuthorityMovementProtocol.GroundedFlag) != 0;
    public bool IsCarrying => (Flags & HostAuthorityMovementProtocol.CarryingFlag) != 0;
}

public sealed class HostWorldSnapshotRequest : INetworkMessage
{
    public HostWorldSnapshotRequest(
        HostAuthorityWorldContext context,
        uint snapshotIdentifier,
        uint hostTick,
        byte partIndex,
        byte partCount,
        IReadOnlyList<HostCharacterStateRecord> characters)
    {
        Context = context;
        SnapshotIdentifier = snapshotIdentifier;
        HostTick = hostTick;
        PartIndex = partIndex;
        PartCount = partCount;
        Characters = characters ?? throw new ArgumentNullException(nameof(characters));
    }

    public HostAuthorityWorldContext Context { get; }
    public uint SnapshotIdentifier { get; }
    public uint HostTick { get; }
    public byte PartIndex { get; }
    public byte PartCount { get; }
    public IReadOnlyList<HostCharacterStateRecord> Characters { get; }
}

public sealed class WorldSnapshotNotification : INetworkMessage
{
    public WorldSnapshotNotification(
        HostAuthorityWorldContext context,
        uint snapshotIdentifier,
        uint hostTick,
        byte partIndex,
        byte partCount,
        IReadOnlyList<HostCharacterStateRecord> characters)
    {
        Context = context;
        SnapshotIdentifier = snapshotIdentifier;
        HostTick = hostTick;
        PartIndex = partIndex;
        PartCount = partCount;
        Characters = characters ?? throw new ArgumentNullException(nameof(characters));
    }

    public HostAuthorityWorldContext Context { get; }
    public uint SnapshotIdentifier { get; }
    public uint HostTick { get; }
    public byte PartIndex { get; }
    public byte PartCount { get; }
    public IReadOnlyList<HostCharacterStateRecord> Characters { get; }
}

public static class HostAuthorityMovementProtocol
{
    public const int ContextSize = 16;
    public const int InputCommandSize = 22;
    public const int InputBatchPrefixSize = ContextSize + 2 + 1;
    public const int SnapshotPrefixSize = ContextSize + 4 + 4 + 1 + 1 + 1;
    public const int CharacterStateRecordSize = 51;
    public const int MaximumInputCommandsPerBatch = 8;
    public const int MaximumSnapshotParts = 32;
    public const byte GroundedFlag = 1 << 0;
    public const byte CarryingFlag = 1 << 1;
    public const byte KnownStateFlags = GroundedFlag | CarryingFlag;
    public const ushort KnownHeldButtons = (1 << 0) | (1 << 1);
    public const ushort KnownPressedButtons = (1 << 0) | (1 << 1);
    public const ushort FirePressedButton = 1 << 1;

    public static readonly int MaximumCharactersPerPart =
        (UdpPacketHeader.RecommendedMaxPayloadSize - SnapshotPrefixSize)
        / CharacterStateRecordSize;
}

internal static class HostAuthorityMovementCodecUtility
{
    internal static void WriteContext(PacketWriter writer, HostAuthorityWorldContext context)
    {
        if (context.RoomIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(context), "RoomIdentifier 0은 예약 값입니다.");
        writer.WriteUInt64(context.RoomIdentifier);
        writer.WriteUInt32(context.WorldEpoch);
        writer.WriteUInt32(context.AuthorityEpoch);
    }

    internal static HostAuthorityWorldContext ReadContext(ref PacketReader reader)
    {
        ulong roomIdentifier = reader.ReadUInt64();
        uint worldEpoch = reader.ReadUInt32();
        uint authorityEpoch = reader.ReadUInt32();
        if (roomIdentifier == 0)
            throw new ProtocolViolationException("HostAuthority RoomIdentifier 0은 유효하지 않습니다.");
        return new HostAuthorityWorldContext(roomIdentifier, worldEpoch, authorityEpoch);
    }

    internal static void ValidateInputCommand(HostInputCommandRecord command)
    {
        if (command == null) throw new ArgumentNullException(nameof(command));
        if (command.MoveX == sbyte.MinValue || command.MoveZ == sbyte.MinValue)
            throw new ArgumentOutOfRangeException(nameof(command), "Move axis는 -127..127이어야 합니다.");
        if (command.AimPitch < -9000 || command.AimPitch > 9000)
            throw new ArgumentOutOfRangeException(nameof(command), "AimPitch는 -9000..9000이어야 합니다.");
        if ((command.HeldButtons & ~HostAuthorityMovementProtocol.KnownHeldButtons) != 0
            || (command.PressedButtons & ~HostAuthorityMovementProtocol.KnownPressedButtons) != 0)
            throw new ArgumentOutOfRangeException(nameof(command), "알 수 없는 입력 button bit입니다.");

        bool fire = (command.PressedButtons & HostAuthorityMovementProtocol.FirePressedButton) != 0;
        if (fire != (command.ShotIdentifier != 0))
            throw new ArgumentException("Fire edge와 ShotIdentifier는 함께 있어야 합니다.", nameof(command));
    }

    internal static void WriteInputCommand(PacketWriter writer, HostInputCommandRecord command)
    {
        ValidateInputCommand(command);
        writer.WriteUInt32(command.InputTick);
        writer.WriteInt8(command.MoveX);
        writer.WriteInt8(command.MoveZ);
        writer.WriteUInt16(command.AimYaw);
        writer.WriteInt16(command.AimPitch);
        writer.WriteUInt16(command.HeldButtons);
        writer.WriteUInt16(command.PressedButtons);
        writer.WriteUInt32(command.ShotIdentifier);
        writer.WriteUInt32(command.ViewTick);
    }

    internal static HostInputCommandRecord ReadInputCommand(ref PacketReader reader)
    {
        HostInputCommandRecord command = new HostInputCommandRecord(
            reader.ReadUInt32(),
            reader.ReadInt8(),
            reader.ReadInt8(),
            reader.ReadUInt16(),
            reader.ReadInt16(),
            reader.ReadUInt16(),
            reader.ReadUInt16(),
            reader.ReadUInt32(),
            reader.ReadUInt32());
        try
        {
            ValidateInputCommand(command);
        }
        catch (ArgumentException exception)
        {
            throw new ProtocolViolationException("유효하지 않은 host input command입니다.", exception);
        }
        return command;
    }

    internal static void WriteInputBatch(
        PacketWriter writer,
        HostAuthorityWorldContext context,
        ushort actorEntityIdentifier,
        IReadOnlyList<HostInputCommandRecord> commands)
    {
        if (actorEntityIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(actorEntityIdentifier));
        if (commands == null) throw new ArgumentNullException(nameof(commands));
        if (commands.Count < 1
            || commands.Count > HostAuthorityMovementProtocol.MaximumInputCommandsPerBatch)
            throw new ArgumentOutOfRangeException(nameof(commands));

        WriteContext(writer, context);
        writer.WriteUInt16(actorEntityIdentifier);
        writer.WriteUInt8((byte)commands.Count);
        for (int i = 0; i < commands.Count; i++)
            WriteInputCommand(writer, commands[i]);
    }

    internal static void ReadInputBatch(
        ref PacketReader reader,
        out HostAuthorityWorldContext context,
        out ushort actorEntityIdentifier,
        out IReadOnlyList<HostInputCommandRecord> commands)
    {
        context = ReadContext(ref reader);
        actorEntityIdentifier = reader.ReadUInt16();
        if (actorEntityIdentifier == 0)
            throw new ProtocolViolationException("Actor EntityIdentifier 0은 유효하지 않습니다.");
        byte count = reader.ReadUInt8();
        if (count < 1 || count > HostAuthorityMovementProtocol.MaximumInputCommandsPerBatch)
            throw new ProtocolViolationException($"Input command count가 유효하지 않습니다: {count}.");

        HostInputCommandRecord[] records = new HostInputCommandRecord[count];
        for (int i = 0; i < records.Length; i++)
            records[i] = ReadInputCommand(ref reader);
        commands = records;
    }

    internal static void WriteCharacter(PacketWriter writer, HostCharacterStateRecord character)
    {
        if (character == null) throw new ArgumentNullException(nameof(character));
        if (character.EntityIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(character));
        if ((character.Flags & ~HostAuthorityMovementProtocol.KnownStateFlags) != 0)
            throw new ArgumentOutOfRangeException(nameof(character), "알 수 없는 character state flag입니다.");
        EnsureFinite(character);

        writer.WriteUInt16(character.EntityIdentifier);
        writer.WriteUInt32(character.StateRevision);
        writer.WriteUInt32(character.LastResolvedInputTick);
        writer.WriteSingle(character.PositionX);
        writer.WriteSingle(character.PositionY);
        writer.WriteSingle(character.PositionZ);
        writer.WriteSingle(character.VisualYaw);
        writer.WriteSingle(character.MotorVelocityX);
        writer.WriteSingle(character.MotorVelocityY);
        writer.WriteSingle(character.MotorVelocityZ);
        writer.WriteSingle(character.ExternalVelocityX);
        writer.WriteSingle(character.ExternalVelocityY);
        writer.WriteSingle(character.ExternalVelocityZ);
        writer.WriteUInt8(character.Flags);
    }

    internal static HostCharacterStateRecord ReadCharacter(ref PacketReader reader)
    {
        ushort entityIdentifier = reader.ReadUInt16();
        if (entityIdentifier == 0)
            throw new ProtocolViolationException("Character EntityIdentifier 0은 유효하지 않습니다.");
        uint stateRevision = reader.ReadUInt32();
        uint lastResolvedInputTick = reader.ReadUInt32();
        float positionX = reader.ReadFiniteSingle(nameof(HostCharacterStateRecord.PositionX));
        float positionY = reader.ReadFiniteSingle(nameof(HostCharacterStateRecord.PositionY));
        float positionZ = reader.ReadFiniteSingle(nameof(HostCharacterStateRecord.PositionZ));
        float visualYaw = reader.ReadFiniteSingle(nameof(HostCharacterStateRecord.VisualYaw));
        float motorVelocityX = reader.ReadFiniteSingle(nameof(HostCharacterStateRecord.MotorVelocityX));
        float motorVelocityY = reader.ReadFiniteSingle(nameof(HostCharacterStateRecord.MotorVelocityY));
        float motorVelocityZ = reader.ReadFiniteSingle(nameof(HostCharacterStateRecord.MotorVelocityZ));
        float externalVelocityX = reader.ReadFiniteSingle(nameof(HostCharacterStateRecord.ExternalVelocityX));
        float externalVelocityY = reader.ReadFiniteSingle(nameof(HostCharacterStateRecord.ExternalVelocityY));
        float externalVelocityZ = reader.ReadFiniteSingle(nameof(HostCharacterStateRecord.ExternalVelocityZ));
        byte flags = reader.ReadUInt8();
        if ((flags & ~HostAuthorityMovementProtocol.KnownStateFlags) != 0)
            throw new ProtocolViolationException($"알 수 없는 character state flag입니다: {flags}.");

        return new HostCharacterStateRecord(
            entityIdentifier,
            stateRevision,
            lastResolvedInputTick,
            positionX,
            positionY,
            positionZ,
            visualYaw,
            motorVelocityX,
            motorVelocityY,
            motorVelocityZ,
            externalVelocityX,
            externalVelocityY,
            externalVelocityZ,
            flags);
    }

    internal static void WriteSnapshot(
        PacketWriter writer,
        HostAuthorityWorldContext context,
        uint snapshotIdentifier,
        uint hostTick,
        byte partIndex,
        byte partCount,
        IReadOnlyList<HostCharacterStateRecord> characters)
    {
        ValidateSnapshotPart(partIndex, partCount, characters);
        WriteContext(writer, context);
        writer.WriteUInt32(snapshotIdentifier);
        writer.WriteUInt32(hostTick);
        writer.WriteUInt8(partIndex);
        writer.WriteUInt8(partCount);
        writer.WriteUInt8((byte)characters.Count);
        for (int i = 0; i < characters.Count; i++)
            WriteCharacter(writer, characters[i]);
    }

    internal static void ReadSnapshot(
        ref PacketReader reader,
        out HostAuthorityWorldContext context,
        out uint snapshotIdentifier,
        out uint hostTick,
        out byte partIndex,
        out byte partCount,
        out IReadOnlyList<HostCharacterStateRecord> characters)
    {
        context = ReadContext(ref reader);
        snapshotIdentifier = reader.ReadUInt32();
        hostTick = reader.ReadUInt32();
        partIndex = reader.ReadUInt8();
        partCount = reader.ReadUInt8();
        byte count = reader.ReadUInt8();
        if (count > HostAuthorityMovementProtocol.MaximumCharactersPerPart)
            throw new ProtocolViolationException($"Snapshot character count가 MTU 상한을 넘습니다: {count}.");

        HostCharacterStateRecord[] records = new HostCharacterStateRecord[count];
        for (int i = 0; i < records.Length; i++)
            records[i] = ReadCharacter(ref reader);
        characters = records;

        try
        {
            ValidateSnapshotPart(partIndex, partCount, characters);
        }
        catch (ArgumentException exception)
        {
            throw new ProtocolViolationException("유효하지 않은 host snapshot part입니다.", exception);
        }
    }

    private static void ValidateSnapshotPart(
        byte partIndex,
        byte partCount,
        IReadOnlyList<HostCharacterStateRecord> characters)
    {
        if (characters == null) throw new ArgumentNullException(nameof(characters));
        if (partCount < 1 || partCount > HostAuthorityMovementProtocol.MaximumSnapshotParts)
            throw new ArgumentOutOfRangeException(nameof(partCount));
        if (partIndex >= partCount) throw new ArgumentOutOfRangeException(nameof(partIndex));
        if (characters.Count > HostAuthorityMovementProtocol.MaximumCharactersPerPart)
            throw new ArgumentOutOfRangeException(nameof(characters));
    }

    private static void EnsureFinite(HostCharacterStateRecord character)
    {
        float[] values =
        {
            character.PositionX, character.PositionY, character.PositionZ,
            character.VisualYaw,
            character.MotorVelocityX, character.MotorVelocityY, character.MotorVelocityZ,
            character.ExternalVelocityX, character.ExternalVelocityY, character.ExternalVelocityZ,
        };
        for (int i = 0; i < values.Length; i++)
        {
            if (float.IsNaN(values[i]) || float.IsInfinity(values[i]))
                throw new ArgumentOutOfRangeException(nameof(character), "상태 float는 유한해야 합니다.");
        }
    }
}

public sealed class PlayerInputBatchRequestCodec : IPayloadCodec<PlayerInputBatchRequest>
{
    public byte[] Encode(PlayerInputBatchRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.InputBatchPrefixSize
            + message.Commands.Count * HostAuthorityMovementProtocol.InputCommandSize);
        HostAuthorityMovementCodecUtility.WriteInputBatch(
            writer, message.Context, message.ActorEntityIdentifier, message.Commands);
        return writer.ToArray();
    }

    public PlayerInputBatchRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityMovementCodecUtility.ReadInputBatch(
            ref reader, out HostAuthorityWorldContext context,
            out ushort actor, out IReadOnlyList<HostInputCommandRecord> commands);
        reader.EnsureFullyConsumed(nameof(PlayerInputBatchRequest));
        return new PlayerInputBatchRequest(context, actor, commands);
    }
}

public sealed class PlayerInputBatchNotificationCodec
    : IPayloadCodec<PlayerInputBatchNotification>
{
    public byte[] Encode(PlayerInputBatchNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.InputBatchPrefixSize
            + message.Commands.Count * HostAuthorityMovementProtocol.InputCommandSize);
        HostAuthorityMovementCodecUtility.WriteInputBatch(
            writer, message.Context, message.ActorEntityIdentifier, message.Commands);
        return writer.ToArray();
    }

    public PlayerInputBatchNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityMovementCodecUtility.ReadInputBatch(
            ref reader, out HostAuthorityWorldContext context,
            out ushort actor, out IReadOnlyList<HostInputCommandRecord> commands);
        reader.EnsureFullyConsumed(nameof(PlayerInputBatchNotification));
        return new PlayerInputBatchNotification(context, actor, commands);
    }
}

public sealed class HostWorldSnapshotRequestCodec : IPayloadCodec<HostWorldSnapshotRequest>
{
    public byte[] Encode(HostWorldSnapshotRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.SnapshotPrefixSize
            + message.Characters.Count * HostAuthorityMovementProtocol.CharacterStateRecordSize);
        HostAuthorityMovementCodecUtility.WriteSnapshot(
            writer, message.Context, message.SnapshotIdentifier, message.HostTick,
            message.PartIndex, message.PartCount, message.Characters);
        return writer.ToArray();
    }

    public HostWorldSnapshotRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityMovementCodecUtility.ReadSnapshot(
            ref reader, out HostAuthorityWorldContext context,
            out uint snapshot, out uint tick, out byte partIndex, out byte partCount,
            out IReadOnlyList<HostCharacterStateRecord> characters);
        reader.EnsureFullyConsumed(nameof(HostWorldSnapshotRequest));
        return new HostWorldSnapshotRequest(
            context, snapshot, tick, partIndex, partCount, characters);
    }
}

public sealed class WorldSnapshotNotificationCodec : IPayloadCodec<WorldSnapshotNotification>
{
    public byte[] Encode(WorldSnapshotNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.SnapshotPrefixSize
            + message.Characters.Count * HostAuthorityMovementProtocol.CharacterStateRecordSize);
        HostAuthorityMovementCodecUtility.WriteSnapshot(
            writer, message.Context, message.SnapshotIdentifier, message.HostTick,
            message.PartIndex, message.PartCount, message.Characters);
        return writer.ToArray();
    }

    public WorldSnapshotNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityMovementCodecUtility.ReadSnapshot(
            ref reader, out HostAuthorityWorldContext context,
            out uint snapshot, out uint tick, out byte partIndex, out byte partCount,
            out IReadOnlyList<HostCharacterStateRecord> characters);
        reader.EnsureFullyConsumed(nameof(WorldSnapshotNotification));
        return new WorldSnapshotNotification(
            context, snapshot, tick, partIndex, partCount, characters);
    }
}
