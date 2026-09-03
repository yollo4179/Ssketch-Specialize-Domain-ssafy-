using System;
using System.Collections.Generic;

/*
 * 3003 / 3004 본문 코덱입니다. 명세 §4, §5의 offset 표를 그대로 옮겼습니다.
 *
 * 두 코덱이 공통으로 지키는 것:
 *   - 길이가 정확히 일치해야 한다. 남거나 모자라면 프로토콜 위반이다.
 *   - float은 유한해야 한다. NaN/Inf는 Transform을 되돌릴 수 없게 오염시킨다.
 *   - 모르는 flag 비트와 모르는 ActionState는 버리되 연결은 끊지 않는다.
 *     서버가 새 상태를 먼저 추가해도 클라이언트 세션이 죽지 않게 하기 위한 것이다.
 *
 * 모든 정수와 float은 Little Endian입니다.
 */

internal static class CharacterStateCodecUtility
{
    /// <summary>
    /// 계약에 없는 비트를 버립니다. 서버가 5번 비트를 먼저 쓰기 시작해도 클라이언트는
    /// 아는 비트만 보고 계속 동작합니다.
    /// </summary>
    internal static CharacterStateFlags ReadFlags(ref PacketReader reader) =>
        (CharacterStateFlags)reader.ReadUInt16() & CharacterStateFlags.Known;

    /// <summary>
    /// 모르는 Action은 <see cref="CharacterActionState.None"/>으로 강등합니다.
    ///
    /// 예외를 던지지 않는 이유: ActionState는 연출값이라 모른다고 세션을 끊을 이유가
    /// 없습니다. 모르는 동작은 재생하지 않으면 그만입니다.
    /// </summary>
    internal static CharacterActionState ReadActionState(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        return value <= (byte)CharacterActionState.Emote
            ? (CharacterActionState)value
            : CharacterActionState.None;
    }
}

// ---------------------------------------------------------------- 3003

public sealed class UpdateCharacterStateRequestCodec : IPayloadCodec<UpdateCharacterStateRequest>
{
    public byte[] Encode(UpdateCharacterStateRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(CharacterStateProtocol.UpdateBodySize);
        writer.WriteUInt16(message.EntityIdentifier);
        writer.WriteUInt32(message.ClientTick);
        writer.WriteSingle(message.PositionX);
        writer.WriteSingle(message.PositionY);
        writer.WriteSingle(message.PositionZ);
        writer.WriteSingle(message.Yaw);
        writer.WriteSingle(message.VelocityX);
        writer.WriteSingle(message.VelocityY);
        writer.WriteSingle(message.VelocityZ);
        writer.WriteUInt16((ushort)message.Flags);
        writer.WriteUInt8((byte)message.ActionState);
        writer.WriteUInt16(message.ActionSequence);
        writer.WriteUInt32(message.ActionStartTick);
        return writer.ToArray();
    }

    public UpdateCharacterStateRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ushort entityIdentifier = reader.ReadUInt16();
        uint clientTick = reader.ReadUInt32();
        float positionX = reader.ReadFiniteSingle("PositionX");
        float positionY = reader.ReadFiniteSingle("PositionY");
        float positionZ = reader.ReadFiniteSingle("PositionZ");
        float yaw = reader.ReadFiniteSingle("Yaw");
        float velocityX = reader.ReadFiniteSingle("VelocityX");
        float velocityY = reader.ReadFiniteSingle("VelocityY");
        float velocityZ = reader.ReadFiniteSingle("VelocityZ");
        CharacterStateFlags flags = CharacterStateCodecUtility.ReadFlags(ref reader);
        CharacterActionState actionState = CharacterStateCodecUtility.ReadActionState(ref reader);
        ushort actionSequence = reader.ReadUInt16();
        uint actionStartTick = reader.ReadUInt32();
        reader.EnsureFullyConsumed(nameof(UpdateCharacterStateRequest));

        return new UpdateCharacterStateRequest(
            entityIdentifier, clientTick,
            positionX, positionY, positionZ, yaw,
            velocityX, velocityY, velocityZ,
            flags, actionState, actionSequence, actionStartTick);
    }
}

// ---------------------------------------------------------------- 3004

public sealed class RoomCharacterSnapshotNotificationCodec
    : IPayloadCodec<RoomCharacterSnapshotNotification>
{
    public byte[] Encode(RoomCharacterSnapshotNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        int count = message.Characters.Count;
        if (count > CharacterStateProtocol.MaximumRecordsPerDatagram)
            throw new ProtocolViolationException(
                $"Snapshot carries {count} records but only " +
                $"{CharacterStateProtocol.MaximumRecordsPerDatagram} fit in one datagram.");

        PacketWriter writer = new PacketWriter(
            CharacterStateProtocol.SnapshotHeaderSize +
            CharacterStateProtocol.SnapshotRecordSize * count);
        writer.WriteUInt32(message.ServerTick);
        writer.WriteUInt8((byte)count);

        for (int i = 0; i < count; i++)
        {
            CharacterSnapshotRecord record = message.Characters[i];
            if (record == null)
                throw new ArgumentException($"Snapshot record {i} is null.", nameof(message));

            writer.WriteUInt16(record.EntityIdentifier);
            writer.WriteSingle(record.PositionX);
            writer.WriteSingle(record.PositionY);
            writer.WriteSingle(record.PositionZ);
            writer.WriteSingle(record.Yaw);
            writer.WriteSingle(record.VelocityX);
            writer.WriteSingle(record.VelocityY);
            writer.WriteSingle(record.VelocityZ);
            writer.WriteUInt16((ushort)record.Flags);
            writer.WriteUInt8((byte)record.ActionState);
            writer.WriteUInt16(record.ActionSequence);
            writer.WriteUInt32(record.ActionStartTick);
        }

        return writer.ToArray();
    }

    public RoomCharacterSnapshotNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        uint serverTick = reader.ReadUInt32();
        int count = reader.ReadUInt8();

        if (count > CharacterStateProtocol.MaximumRecordsPerDatagram)
            throw new ProtocolViolationException(
                $"Snapshot declares {count} records, above the datagram limit of " +
                $"{CharacterStateProtocol.MaximumRecordsPerDatagram}.");

        // 길이를 먼저 대조합니다. count를 믿고 읽다가 중간에 터지면 몇 번째 record에서
        // 모자랐는지만 남지만, 여기서 막으면 선언한 개수와 실제 바이트가 함께 남습니다.
        int expected = CharacterStateProtocol.SnapshotRecordSize * count;
        if (reader.Remaining != expected)
            throw new ProtocolViolationException(
                $"Snapshot declares {count} record(s) requiring {expected} byte(s) " +
                $"but {reader.Remaining} byte(s) remain.");

        CharacterSnapshotRecord[] characters = new CharacterSnapshotRecord[count];
        for (int i = 0; i < count; i++)
        {
            ushort entityIdentifier = reader.ReadUInt16();
            float positionX = reader.ReadFiniteSingle("PositionX");
            float positionY = reader.ReadFiniteSingle("PositionY");
            float positionZ = reader.ReadFiniteSingle("PositionZ");
            float yaw = reader.ReadFiniteSingle("Yaw");
            float velocityX = reader.ReadFiniteSingle("VelocityX");
            float velocityY = reader.ReadFiniteSingle("VelocityY");
            float velocityZ = reader.ReadFiniteSingle("VelocityZ");
            CharacterStateFlags flags = CharacterStateCodecUtility.ReadFlags(ref reader);
            CharacterActionState actionState = CharacterStateCodecUtility.ReadActionState(ref reader);
            ushort actionSequence = reader.ReadUInt16();
            uint actionStartTick = reader.ReadUInt32();

            characters[i] = new CharacterSnapshotRecord(
                entityIdentifier,
                positionX, positionY, positionZ, yaw,
                velocityX, velocityY, velocityZ,
                flags, actionState, actionSequence, actionStartTick);
        }

        reader.EnsureFullyConsumed(nameof(RoomCharacterSnapshotNotification));
        return new RoomCharacterSnapshotNotification(serverTick, characters);
    }
}
