using System;
using System.Collections.Generic;

/*
 * 통신 설계 표준안(호스트 권위 v3) 패킷 본문 코덱입니다.
 *
 * 모든 코덱이 공통으로 지키는 것:
 *   - 길이가 정확히 일치해야 한다. 남거나 모자라면 프로토콜 위반이다.
 *   - float은 유한해야 한다. NaN/Inf는 Transform을 되돌릴 수 없게 오염시킨다.
 *   - 모르는 flag 비트와 모르는 enum은 버리되 연결은 끊지 않는다. 서버나 호스트가 새
 *     상태를 먼저 추가해도 클라이언트 세션이 죽지 않게 하기 위한 것이다.
 *   - 모든 정수와 float은 Little Endian이다.
 *
 * 표준안 §"수신 길이, prefix/tail 길이, count, float/enum, endpoint/session/epoch를
 * 검증한 뒤 상태를 변경한다"에서 이 파일이 책임지는 것은 앞의 네 가지다. epoch와
 * session은 값의 의미를 아는 기능 서비스가 본다.
 */

internal static class HostAuthorityCodecUtility
{
    internal static HostWorldContext ReadWorldContext(ref PacketReader reader) =>
        new HostWorldContext(reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32());

    internal static void WriteWorldContext(PacketWriter writer, in HostWorldContext world)
    {
        writer.WriteUInt32(world.RoomIdentifier);
        writer.WriteUInt32(world.WorldEpoch);
        writer.WriteUInt32(world.AuthorityEpoch);
    }

    /// <summary>계약에 없는 비트를 버립니다.</summary>
    internal static HostCharacterFlags ReadCharacterFlags(ref PacketReader reader) =>
        (HostCharacterFlags)reader.ReadUInt16() & HostCharacterFlags.Known;

    internal static HostBodyFlags ReadBodyFlags(ref PacketReader reader) =>
        (HostBodyFlags)reader.ReadUInt16() & HostBodyFlags.Known;

    internal static HeldInputButtons ReadHeldButtons(ref PacketReader reader) =>
        (HeldInputButtons)reader.ReadUInt16() & HeldInputButtons.Known;

    internal static PressedInputButtons ReadPressedButtons(ref PacketReader reader) =>
        (PressedInputButtons)reader.ReadUInt16() & PressedInputButtons.Known;

    /// <summary>
    /// 모르는 조작 모드는 <see cref="HostMovementMode.Normal"/>로 강등합니다.
    /// </summary>
    /// <remarks>
    /// 예외를 던지지 않는 이유: movementMode는 표현을 고르는 값이지 실행을 지시하는
    /// 값이 아닙니다. 모르는 모드를 만나 세션을 끊는 것보다 평소처럼 그리는 편이 낫습니다.
    /// </remarks>
    internal static HostMovementMode ReadMovementMode(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        return value <= (byte)HostMovementMode.Spectator
            ? (HostMovementMode)value
            : HostMovementMode.Normal;
    }

    internal static void WriteGameLifecycle(
        PacketWriter writer, in AuthorityGameLifecycleRecord record)
    {
        if ((byte)record.Phase > (byte)AuthorityGamePhase.Teardown)
            throw new ArgumentOutOfRangeException(nameof(record), "알 수 없는 게임 단계입니다.");

        writer.WriteUInt32(record.LifecycleRevision);
        writer.WriteUInt8((byte)record.Phase);
        writer.WriteUInt32(record.EffectiveTick);
        writer.WriteUInt32(record.RandomSeed);
    }

    internal static AuthorityGameLifecycleRecord ReadGameLifecycle(ref PacketReader reader)
    {
        uint lifecycleRevision = reader.ReadUInt32();
        byte phase = reader.ReadUInt8();
        if (phase > (byte)AuthorityGamePhase.Teardown)
            throw new ProtocolViolationException($"알 수 없는 AuthorityGamePhase입니다: {phase}.");

        return new AuthorityGameLifecycleRecord(
            lifecycleRevision,
            (AuthorityGamePhase)phase,
            reader.ReadUInt32(),
            reader.ReadUInt32());
    }
}

// ---------------------------------------------------------------- 2000 입력 batch

public sealed class PlayerInputBatchRequestCodec : IPayloadCodec<PlayerInputBatchRequest>
{
    public byte[] Encode(PlayerInputBatchRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        int count = message.Commands.Count;

        // 0개는 보낼 이유가 없고(호스트가 할 일이 없다), 8개 초과는 표준안 위반입니다.
        // 유실 대비 재전송이 8개를 넘어야 할 만큼 밀렸다면 그건 재전송으로 해결할 문제가
        // 아니라 resync로 넘어가야 하는 상황입니다.
        if (count < 1 || count > HostAuthorityProtocol.MaximumCommandsPerBatch)
            throw new ProtocolViolationException(
                $"Input batch carries {count} command(s); the contract allows 1..{HostAuthorityProtocol.MaximumCommandsPerBatch}.");

        PacketWriter writer = new PacketWriter(
            HostAuthorityProtocol.InputBatchPrefixBodySize +
            HostAuthorityProtocol.InputCommandSize * count);

        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.ActorEntityIdentifier);
        writer.WriteUInt8((byte)count);

        for (int i = 0; i < count; i++)
        {
            PlayerInputCommand command = message.Commands[i];
            writer.WriteUInt32(command.InputTick);
            writer.WriteInt8(command.MoveX);
            writer.WriteInt8(command.MoveZ);
            writer.WriteUInt16(command.AimYaw);
            writer.WriteInt16(command.AimPitch);
            writer.WriteUInt16((ushort)command.HeldButtons);
            writer.WriteUInt16((ushort)command.PressedButtons);
            writer.WriteUInt32(command.ShotIdentifier);
            writer.WriteUInt32(command.ViewTick);
        }

        return writer.ToArray();
    }

    public PlayerInputBatchRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint actorEntityIdentifier = reader.ReadUInt32();
        int count = reader.ReadUInt8();

        if (count < 1 || count > HostAuthorityProtocol.MaximumCommandsPerBatch)
            throw new ProtocolViolationException(
                $"Input batch declares {count} command(s); the contract allows 1..{HostAuthorityProtocol.MaximumCommandsPerBatch}.");

        // count를 믿고 읽다가 중간에 터지면 몇 번째에서 모자랐는지만 남습니다. 먼저
        // 대조하면 선언한 개수와 실제 바이트가 함께 로그에 남습니다.
        int expected = HostAuthorityProtocol.InputCommandSize * count;
        if (reader.Remaining != expected)
            throw new ProtocolViolationException(
                $"Input batch declares {count} command(s) requiring {expected} byte(s) " +
                $"but {reader.Remaining} byte(s) remain.");

        PlayerInputCommand[] commands = new PlayerInputCommand[count];
        for (int i = 0; i < count; i++)
        {
            uint inputTick = reader.ReadUInt32();
            sbyte moveX = reader.ReadInt8();
            sbyte moveZ = reader.ReadInt8();
            ushort aimYaw = reader.ReadUInt16();
            short aimPitch = reader.ReadInt16();
            HeldInputButtons held = HostAuthorityCodecUtility.ReadHeldButtons(ref reader);
            PressedInputButtons pressed = HostAuthorityCodecUtility.ReadPressedButtons(ref reader);
            uint shotIdentifier = reader.ReadUInt32();
            uint viewTick = reader.ReadUInt32();

            commands[i] = new PlayerInputCommand(
                inputTick, moveX, moveZ, aimYaw, aimPitch, held, pressed, shotIdentifier, viewTick);
        }

        reader.EnsureFullyConsumed(nameof(PlayerInputBatchRequest));
        return new PlayerInputBatchRequest(world, actorEntityIdentifier, commands);
    }
}

/// <summary>2001는 2000과 본문이 같고 방향과 메시지 타입만 다릅니다.</summary>
public sealed class PlayerInputBatchNotificationCodec
    : IPayloadCodec<PlayerInputBatchNotification>
{
    private readonly PlayerInputBatchRequestCodec _wire = new PlayerInputBatchRequestCodec();

    public byte[] Encode(PlayerInputBatchNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        return _wire.Encode(new PlayerInputBatchRequest(
            message.World, message.ActorEntityIdentifier, message.Commands));
    }

    public PlayerInputBatchNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PlayerInputBatchRequest decoded = _wire.Decode(payload);
        return new PlayerInputBatchNotification(
            decoded.World, decoded.ActorEntityIdentifier, decoded.Commands);
    }
}

// ---------------------------------------------------------------- 2003 월드 스냅샷

public sealed class WorldSnapshotNotificationCodec : IPayloadCodec<WorldSnapshotNotification>
{
    public byte[] Encode(WorldSnapshotNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        int characterCount = message.Characters.Count;
        int bodyCount = message.Bodies.Count;

        if (characterCount > byte.MaxValue || bodyCount > byte.MaxValue)
            throw new ProtocolViolationException(
                "Snapshot record counts are uint8 on the wire and cannot exceed 255.");

        if (message.PartCount < 1 || message.PartCount > HostAuthorityProtocol.MaximumSnapshotParts)
            throw new ProtocolViolationException(
                $"Snapshot partCount is {message.PartCount}; the contract allows 1..{HostAuthorityProtocol.MaximumSnapshotParts}.");

        if (message.PartIndex >= message.PartCount)
            throw new ProtocolViolationException(
                $"Snapshot partIndex {message.PartIndex} is outside partCount {message.PartCount}.");

        int size = HostAuthorityProtocol.WorldSnapshotPrefixBodySize +
            HostAuthorityProtocol.CharacterStateRecordSize * characterCount +
            HostAuthorityProtocol.BodyStateRecordSize * bodyCount;

        PacketWriter writer = new PacketWriter(size);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.SnapshotIdentifier);
        writer.WriteUInt32(message.HostTick);
        writer.WriteUInt32(message.EventWatermark);
        writer.WriteUInt8(message.PartIndex);
        writer.WriteUInt8(message.PartCount);
        writer.WriteUInt8((byte)characterCount);
        writer.WriteUInt8((byte)bodyCount);

        for (int i = 0; i < characterCount; i++)
        {
            HostCharacterStateRecord record = message.Characters[i];
            if (record == null)
                throw new ArgumentException($"Character record {i} is null.", nameof(message));

            writer.WriteUInt32(record.EntityIdentifier);
            writer.WriteUInt32(record.StateRevision);
            writer.WriteUInt32(record.LastResolvedInputTick);
            writer.WriteSingle(record.PositionX);
            writer.WriteSingle(record.PositionY);
            writer.WriteSingle(record.PositionZ);
            writer.WriteSingle(record.Yaw);
            writer.WriteSingle(record.MotorVelocityX);
            writer.WriteSingle(record.MotorVelocityY);
            writer.WriteSingle(record.MotorVelocityZ);
            writer.WriteSingle(record.ExternalVelocityX);
            writer.WriteSingle(record.ExternalVelocityY);
            writer.WriteSingle(record.ExternalVelocityZ);
            writer.WriteUInt16((ushort)record.Flags);
            writer.WriteUInt8((byte)record.MovementMode);
            writer.WriteUInt16(record.MoveSpeedRateBasisPoints);
            writer.WriteUInt32(record.StunUntilTick);
            writer.WriteUInt32(record.NextJumpTick);
            writer.WriteUInt32(record.JumpBufferUntilTick);
            writer.WriteUInt32(record.CoyoteUntilTick);
            writer.WriteUInt16(record.ActionIdentifier);
            writer.WriteUInt32(record.ActionSequence);
            writer.WriteUInt32(record.ActionStartTick);
            writer.WriteUInt32(record.LastEffectIdentifier);
            writer.WriteUInt32(record.CarriedPaintingEntityIdentifier);
        }

        for (int i = 0; i < bodyCount; i++)
        {
            HostBodyStateRecord record = message.Bodies[i];
            if (record == null)
                throw new ArgumentException($"Body record {i} is null.", nameof(message));

            writer.WriteUInt32(record.EntityIdentifier);
            writer.WriteUInt32(record.StateRevision);
            writer.WriteSingle(record.PositionX);
            writer.WriteSingle(record.PositionY);
            writer.WriteSingle(record.PositionZ);
            writer.WriteSingle(record.RotationX);
            writer.WriteSingle(record.RotationY);
            writer.WriteSingle(record.RotationZ);
            writer.WriteSingle(record.RotationW);
            writer.WriteSingle(record.LinearVelocityX);
            writer.WriteSingle(record.LinearVelocityY);
            writer.WriteSingle(record.LinearVelocityZ);
            writer.WriteSingle(record.AngularVelocityX);
            writer.WriteSingle(record.AngularVelocityY);
            writer.WriteSingle(record.AngularVelocityZ);
            writer.WriteUInt16((ushort)record.Flags);
        }

        return writer.ToArray();
    }

    public WorldSnapshotNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint snapshotIdentifier = reader.ReadUInt32();
        uint hostTick = reader.ReadUInt32();
        uint eventWatermark = reader.ReadUInt32();
        byte partIndex = reader.ReadUInt8();
        byte partCount = reader.ReadUInt8();
        int characterCount = reader.ReadUInt8();
        int bodyCount = reader.ReadUInt8();

        if (partCount < 1 || partCount > HostAuthorityProtocol.MaximumSnapshotParts)
            throw new ProtocolViolationException(
                $"Snapshot declares partCount {partCount}; the contract allows 1..{HostAuthorityProtocol.MaximumSnapshotParts}.");

        if (partIndex >= partCount)
            throw new ProtocolViolationException(
                $"Snapshot declares partIndex {partIndex} outside partCount {partCount}.");

        if (characterCount > HostAuthorityProtocol.MaximumCharactersPerDatagram)
            throw new ProtocolViolationException(
                $"Snapshot declares {characterCount} character(s), above the datagram limit of " +
                $"{HostAuthorityProtocol.MaximumCharactersPerDatagram}.");

        if (bodyCount > HostAuthorityProtocol.MaximumBodiesPerDatagram)
            throw new ProtocolViolationException(
                $"Snapshot declares {bodyCount} body(ies), above the datagram limit of " +
                $"{HostAuthorityProtocol.MaximumBodiesPerDatagram}.");

        int expected =
            HostAuthorityProtocol.CharacterStateRecordSize * characterCount +
            HostAuthorityProtocol.BodyStateRecordSize * bodyCount;
        if (reader.Remaining != expected)
            throw new ProtocolViolationException(
                $"Snapshot declares {characterCount} character(s) and {bodyCount} body(ies) " +
                $"requiring {expected} byte(s) but {reader.Remaining} byte(s) remain.");

        HostCharacterStateRecord[] characters = new HostCharacterStateRecord[characterCount];
        for (int i = 0; i < characterCount; i++)
        {
            uint entityIdentifier = reader.ReadUInt32();
            uint stateRevision = reader.ReadUInt32();
            uint lastResolvedInputTick = reader.ReadUInt32();
            float positionX = reader.ReadFiniteSingle("PositionX");
            float positionY = reader.ReadFiniteSingle("PositionY");
            float positionZ = reader.ReadFiniteSingle("PositionZ");
            float yaw = reader.ReadFiniteSingle("Yaw");
            float motorX = reader.ReadFiniteSingle("MotorVelocityX");
            float motorY = reader.ReadFiniteSingle("MotorVelocityY");
            float motorZ = reader.ReadFiniteSingle("MotorVelocityZ");
            float externalX = reader.ReadFiniteSingle("ExternalVelocityX");
            float externalY = reader.ReadFiniteSingle("ExternalVelocityY");
            float externalZ = reader.ReadFiniteSingle("ExternalVelocityZ");
            HostCharacterFlags flags = HostAuthorityCodecUtility.ReadCharacterFlags(ref reader);
            HostMovementMode movementMode = HostAuthorityCodecUtility.ReadMovementMode(ref reader);
            ushort moveSpeedRate = reader.ReadUInt16();
            uint stunUntilTick = reader.ReadUInt32();
            uint nextJumpTick = reader.ReadUInt32();
            uint jumpBufferUntilTick = reader.ReadUInt32();
            uint coyoteUntilTick = reader.ReadUInt32();
            ushort actionIdentifier = reader.ReadUInt16();
            uint actionSequence = reader.ReadUInt32();
            uint actionStartTick = reader.ReadUInt32();
            uint lastEffectIdentifier = reader.ReadUInt32();
            uint carriedPainting = reader.ReadUInt32();

            characters[i] = new HostCharacterStateRecord(
                entityIdentifier, stateRevision, lastResolvedInputTick,
                positionX, positionY, positionZ, yaw,
                motorX, motorY, motorZ,
                externalX, externalY, externalZ,
                flags, movementMode, moveSpeedRate,
                stunUntilTick, nextJumpTick, jumpBufferUntilTick, coyoteUntilTick,
                actionIdentifier, actionSequence, actionStartTick,
                lastEffectIdentifier, carriedPainting);
        }

        HostBodyStateRecord[] bodies = new HostBodyStateRecord[bodyCount];
        for (int i = 0; i < bodyCount; i++)
        {
            uint entityIdentifier = reader.ReadUInt32();
            uint stateRevision = reader.ReadUInt32();
            float positionX = reader.ReadFiniteSingle("PositionX");
            float positionY = reader.ReadFiniteSingle("PositionY");
            float positionZ = reader.ReadFiniteSingle("PositionZ");
            float rotationX = reader.ReadFiniteSingle("RotationX");
            float rotationY = reader.ReadFiniteSingle("RotationY");
            float rotationZ = reader.ReadFiniteSingle("RotationZ");
            float rotationW = reader.ReadFiniteSingle("RotationW");
            float linearX = reader.ReadFiniteSingle("LinearVelocityX");
            float linearY = reader.ReadFiniteSingle("LinearVelocityY");
            float linearZ = reader.ReadFiniteSingle("LinearVelocityZ");
            float angularX = reader.ReadFiniteSingle("AngularVelocityX");
            float angularY = reader.ReadFiniteSingle("AngularVelocityY");
            float angularZ = reader.ReadFiniteSingle("AngularVelocityZ");
            HostBodyFlags flags = HostAuthorityCodecUtility.ReadBodyFlags(ref reader);

            bodies[i] = new HostBodyStateRecord(
                entityIdentifier, stateRevision,
                positionX, positionY, positionZ,
                rotationX, rotationY, rotationZ, rotationW,
                linearX, linearY, linearZ,
                angularX, angularY, angularZ,
                flags);
        }

        reader.EnsureFullyConsumed(nameof(WorldSnapshotNotification));
        return new WorldSnapshotNotification(
            world, snapshotIdentifier, hostTick, eventWatermark, partIndex, partCount,
            characters, bodies);
    }
}

/// <summary>2002은 2003와 본문이 같고, Unity 호스트가 송신한다는 역할만 다릅니다.</summary>
public sealed class HostWorldSnapshotRequestCodec : IPayloadCodec<HostWorldSnapshotRequest>
{
    private readonly WorldSnapshotNotificationCodec _wire = new WorldSnapshotNotificationCodec();

    public byte[] Encode(HostWorldSnapshotRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        return _wire.Encode(new WorldSnapshotNotification(
            message.World,
            message.SnapshotIdentifier,
            message.HostTick,
            message.EventWatermark,
            message.PartIndex,
            message.PartCount,
            message.Characters,
            message.Bodies));
    }

    public HostWorldSnapshotRequest Decode(ReadOnlyMemory<byte> payload)
    {
        WorldSnapshotNotification decoded = _wire.Decode(payload);
        return new HostWorldSnapshotRequest(
            decoded.World,
            decoded.SnapshotIdentifier,
            decoded.HostTick,
            decoded.EventWatermark,
            decoded.PartIndex,
            decoded.PartCount,
            decoded.Characters,
            decoded.Bodies);
    }
}

// ---------------------------------------------------------------- 2505~2508 시계

public sealed class HostClockProbeRequestCodec : IPayloadCodec<HostClockProbeRequest>
{
    public byte[] Encode(HostClockProbeRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(HostAuthorityProtocol.ClockProbeBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.ProbeIdentifier);
        writer.WriteUInt32(message.ActorEntityIdentifier);
        writer.WriteUInt64(message.ClientSendMicroseconds);
        return writer.ToArray();
    }

    public HostClockProbeRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint probeIdentifier = reader.ReadUInt32();
        uint actorEntityIdentifier = reader.ReadUInt32();
        ulong clientSendMicroseconds = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(HostClockProbeRequest));

        return new HostClockProbeRequest(
            world, probeIdentifier, actorEntityIdentifier, clientSendMicroseconds);
    }
}

public sealed class HostClockProbeNotificationCodec : IPayloadCodec<HostClockProbeNotification>
{
    public byte[] Encode(HostClockProbeNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(HostAuthorityProtocol.ClockProbeBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.ProbeIdentifier);
        writer.WriteUInt32(message.ActorEntityIdentifier);
        writer.WriteUInt64(message.ClientSendMicroseconds);
        return writer.ToArray();
    }

    public HostClockProbeNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint probeIdentifier = reader.ReadUInt32();
        uint actorEntityIdentifier = reader.ReadUInt32();
        ulong clientSendMicroseconds = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(HostClockProbeNotification));

        return new HostClockProbeNotification(
            world, probeIdentifier, actorEntityIdentifier, clientSendMicroseconds);
    }
}

public sealed class HostClockReplyRequestCodec : IPayloadCodec<HostClockReplyRequest>
{
    public byte[] Encode(HostClockReplyRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(HostAuthorityProtocol.ClockReplyBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.ProbeIdentifier);
        writer.WriteUInt32(message.ActorEntityIdentifier);
        writer.WriteUInt64(message.ClientSendMicroseconds);
        writer.WriteUInt64(message.HostReceiveMicroseconds);
        writer.WriteUInt64(message.HostSendMicroseconds);
        writer.WriteUInt32(message.HostTick);
        writer.WriteUInt64(message.HostTickEndMicroseconds);
        return writer.ToArray();
    }

    public HostClockReplyRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint probeIdentifier = reader.ReadUInt32();
        uint actorEntityIdentifier = reader.ReadUInt32();
        ulong clientSendMicroseconds = reader.ReadUInt64();
        ulong hostReceiveMicroseconds = reader.ReadUInt64();
        ulong hostSendMicroseconds = reader.ReadUInt64();
        uint hostTick = reader.ReadUInt32();
        ulong hostTickEndMicroseconds = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(HostClockReplyRequest));

        return new HostClockReplyRequest(
            world, probeIdentifier, actorEntityIdentifier,
            clientSendMicroseconds, hostReceiveMicroseconds, hostSendMicroseconds,
            hostTick, hostTickEndMicroseconds);
    }
}

public sealed class HostClockProbeResponseCodec : IPayloadCodec<HostClockProbeResponse>
{
    public byte[] Encode(HostClockProbeResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(HostAuthorityProtocol.ClockReplyBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.ProbeIdentifier);
        writer.WriteUInt32(message.ActorEntityIdentifier);
        writer.WriteUInt64(message.ClientSendMicroseconds);
        writer.WriteUInt64(message.HostReceiveMicroseconds);
        writer.WriteUInt64(message.HostSendMicroseconds);
        writer.WriteUInt32(message.HostTick);
        writer.WriteUInt64(message.HostTickEndMicroseconds);
        return writer.ToArray();
    }

    public HostClockProbeResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint probeIdentifier = reader.ReadUInt32();
        uint actorEntityIdentifier = reader.ReadUInt32();
        ulong clientSendMicroseconds = reader.ReadUInt64();
        ulong hostReceiveMicroseconds = reader.ReadUInt64();
        ulong hostSendMicroseconds = reader.ReadUInt64();
        uint hostTick = reader.ReadUInt32();
        ulong hostTickEndMicroseconds = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(HostClockProbeResponse));

        return new HostClockProbeResponse(
            world, probeIdentifier, actorEntityIdentifier,
            clientSendMicroseconds, hostReceiveMicroseconds, hostSendMicroseconds,
            hostTick, hostTickEndMicroseconds);
    }
}

// ---------------------------------------------------------------- 2602~2605 인게임 생명주기

public sealed class HostGameLifecycleRequestCodec : IPayloadCodec<HostGameLifecycleRequest>
{
    public byte[] Encode(HostGameLifecycleRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(HostAuthorityProtocol.GameLifecycleBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        HostAuthorityCodecUtility.WriteGameLifecycle(writer, message.Record);
        return writer.ToArray();
    }

    public HostGameLifecycleRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        AuthorityGameLifecycleRecord record =
            HostAuthorityCodecUtility.ReadGameLifecycle(ref reader);
        reader.EnsureFullyConsumed(nameof(HostGameLifecycleRequest));
        return new HostGameLifecycleRequest(world, record);
    }
}

public sealed class GameLifecycleNotificationCodec : IPayloadCodec<GameLifecycleNotification>
{
    public byte[] Encode(GameLifecycleNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(HostAuthorityProtocol.GameLifecycleBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        HostAuthorityCodecUtility.WriteGameLifecycle(writer, message.Record);
        return writer.ToArray();
    }

    public GameLifecycleNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        AuthorityGameLifecycleRecord record =
            HostAuthorityCodecUtility.ReadGameLifecycle(ref reader);
        reader.EnsureFullyConsumed(nameof(GameLifecycleNotification));
        return new GameLifecycleNotification(world, record);
    }
}

public sealed class GameLifecycleReadyRequestCodec : IPayloadCodec<GameLifecycleReadyRequest>
{
    public byte[] Encode(GameLifecycleReadyRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer =
            new PacketWriter(HostAuthorityProtocol.GameLifecycleReadyRequestBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.LifecycleRevision);
        writer.WriteUInt32(message.BaselineRevision);
        writer.WriteBoolean(message.IsReady);
        return writer.ToArray();
    }

    public GameLifecycleReadyRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint lifecycleRevision = reader.ReadUInt32();
        uint baselineRevision = reader.ReadUInt32();
        bool isReady = reader.ReadBoolean();
        reader.EnsureFullyConsumed(nameof(GameLifecycleReadyRequest));
        return new GameLifecycleReadyRequest(
            world, lifecycleRevision, baselineRevision, isReady);
    }
}

public sealed class GameLifecycleReadyNotificationCodec
    : IPayloadCodec<GameLifecycleReadyNotification>
{
    public byte[] Encode(GameLifecycleReadyNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        if (message.ActorEntityIdentifier == 0)
            throw new ArgumentOutOfRangeException(
                nameof(message), "ActorEntityIdentifier 0은 예약 값입니다.");

        PacketWriter writer =
            new PacketWriter(HostAuthorityProtocol.GameLifecycleReadyNotificationBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt16(message.ActorEntityIdentifier);
        writer.WriteUInt32(message.LifecycleRevision);
        writer.WriteUInt32(message.BaselineRevision);
        writer.WriteBoolean(message.IsReady);
        return writer.ToArray();
    }

    public GameLifecycleReadyNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        ushort actorEntityIdentifier = reader.ReadUInt16();
        if (actorEntityIdentifier == 0)
            throw new ProtocolViolationException("Lifecycle ready actor 0은 유효하지 않습니다.");

        uint lifecycleRevision = reader.ReadUInt32();
        uint baselineRevision = reader.ReadUInt32();
        bool isReady = reader.ReadBoolean();
        reader.EnsureFullyConsumed(nameof(GameLifecycleReadyNotification));
        return new GameLifecycleReadyNotification(
            world, actorEntityIdentifier, lifecycleRevision, baselineRevision, isReady);
    }
}

// ---------------------------------------------------------------- 2502~2601 권위 제어/생명주기

public sealed class AuthorityContextNotificationCodec : IPayloadCodec<AuthorityContextNotification>
{
    public byte[] Encode(AuthorityContextNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(HostAuthorityProtocol.AuthorityContextBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.HostPlayerIdentifier);
        writer.WriteUInt32(message.SelfEntityIdentifier);
        writer.WriteUInt16(message.SimulationHz);
        writer.WriteUInt16(message.InputSendHz);
        writer.WriteUInt16(message.SnapshotHz);
        writer.WriteUInt32(message.DynamicEntityBase);
        writer.WriteUInt64(message.ContentHash);
        writer.WriteUInt8(message.MaximumPlayers);
        return writer.ToArray();
    }

    public AuthorityContextNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint hostPlayerIdentifier = reader.ReadUInt32();
        uint selfEntityIdentifier = reader.ReadUInt32();
        ushort simulationHz = reader.ReadUInt16();
        ushort inputSendHz = reader.ReadUInt16();
        ushort snapshotHz = reader.ReadUInt16();
        uint dynamicEntityBase = reader.ReadUInt32();
        ulong contentHash = reader.ReadUInt64();
        byte maximumPlayers = reader.ReadUInt8();
        reader.EnsureFullyConsumed(nameof(AuthorityContextNotification));

        // Hz가 0이면 뒤에서 1/Hz를 계산하는 모든 코드가 0으로 나눕니다. 값의 타당성은
        // 서비스가 보지만 "계산 자체가 불가능한" 0은 wire 경계에서 막습니다.
        if (simulationHz == 0 || inputSendHz == 0 || snapshotHz == 0)
            throw new ProtocolViolationException(
                $"Authority context declares zero Hz (simulation {simulationHz}, " +
                $"input {inputSendHz}, snapshot {snapshotHz}).");

        return new AuthorityContextNotification(
            world, hostPlayerIdentifier, selfEntityIdentifier,
            simulationHz, inputSendHz, snapshotHz,
            dynamicEntityBase, contentHash, maximumPlayers);
    }
}

public sealed class SimulationReadyRequestCodec : IPayloadCodec<SimulationReadyRequest>
{
    public byte[] Encode(SimulationReadyRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(HostAuthorityProtocol.SimulationReadyBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt64(message.ContentHash);
        return writer.ToArray();
    }

    public SimulationReadyRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        ulong contentHash = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(SimulationReadyRequest));
        return new SimulationReadyRequest(world, contentHash);
    }
}

public sealed class SimulationStartedNotificationCodec : IPayloadCodec<SimulationStartedNotification>
{
    public byte[] Encode(SimulationStartedNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(HostAuthorityProtocol.SimulationStartedBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.StartHostTick);
        writer.WriteUInt32(message.RandomSeed);
        return writer.ToArray();
    }

    public SimulationStartedNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint startHostTick = reader.ReadUInt32();
        uint randomSeed = reader.ReadUInt32();
        reader.EnsureFullyConsumed(nameof(SimulationStartedNotification));
        return new SimulationStartedNotification(world, startHostTick, randomSeed);
    }
}

public sealed class SimulationEndedNotificationCodec : IPayloadCodec<SimulationEndedNotification>
{
    public byte[] Encode(SimulationEndedNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(HostAuthorityProtocol.SimulationEndedBodySize);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt16((ushort)message.Reason);
        return writer.ToArray();
    }

    public SimulationEndedNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        ushort reason = reader.ReadUInt16();
        reader.EnsureFullyConsumed(nameof(SimulationEndedNotification));

        // 모르는 종료 사유는 Unknown으로 강등합니다. "왜 끝났는지 모른다"가 "끝나지
        // 않았다"보다 안전합니다 — 세션은 어차피 끝내야 합니다.
        SimulationEndReason parsed = reason <= (ushort)SimulationEndReason.NormalEnd
            ? (SimulationEndReason)reason
            : SimulationEndReason.Unknown;

        return new SimulationEndedNotification(world, parsed);
    }
}

// ---------------------------------------------------------------- 2710 월드 트랜잭션

public sealed class WorldTransactionNotificationCodec : IPayloadCodec<WorldTransactionNotification>
{
    public byte[] Encode(WorldTransactionNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        int count = message.Changes.Count;
        if (count > ushort.MaxValue)
            throw new ProtocolViolationException(
                "Transaction changeCount is uint16 on the wire and cannot exceed 65535.");

        int size = HostAuthorityProtocol.WorldTransactionPrefixBodySize;
        for (int i = 0; i < count; i++)
        {
            WorldChangeRecord change = message.Changes[i];
            if (change == null)
                throw new ArgumentException($"Change record {i} is null.", nameof(message));
            if (change.Payload.Length > ushort.MaxValue)
                throw new ProtocolViolationException(
                    $"Change record {i} is {change.Payload.Length} bytes; payloadBytes is uint16.");
            size += HostAuthorityProtocol.ChangeHeaderSize + change.Payload.Length;
        }

        PacketWriter writer = new PacketWriter(size);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.EventSequence);
        writer.WriteUInt32(message.HostTick);
        writer.WriteUInt32(message.ActorEntityIdentifier);
        writer.WriteUInt64(message.RequestIdentifier);
        writer.WriteUInt16((ushort)count);

        for (int i = 0; i < count; i++)
        {
            WorldChangeRecord change = message.Changes[i];
            writer.WriteUInt16((ushort)change.Kind);
            writer.WriteUInt16((ushort)change.Payload.Length);
            writer.WriteUInt32(change.AudienceEntityIdentifier);
            writer.WriteRaw(change.Payload);
        }

        return writer.ToArray();
    }

    public WorldTransactionNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint eventSequence = reader.ReadUInt32();
        uint hostTick = reader.ReadUInt32();
        uint actorEntityIdentifier = reader.ReadUInt32();
        ulong requestIdentifier = reader.ReadUInt64();
        int count = reader.ReadUInt16();

        // changeCount는 uint16이라 선언만으로 64K개의 배열을 잡게 만들 수 있습니다.
        // 남은 바이트로 가능한 최대 개수를 먼저 계산해 그 이상은 읽기 전에 거부합니다.
        int maximumPossible = reader.Remaining / HostAuthorityProtocol.ChangeHeaderSize;
        if (count > maximumPossible)
            throw new ProtocolViolationException(
                $"Transaction declares {count} change(s) but only {maximumPossible} " +
                $"header(s) fit in the remaining {reader.Remaining} byte(s).");

        WorldChangeRecord[] changes = new WorldChangeRecord[count];
        for (int i = 0; i < count; i++)
        {
            ushort kind = reader.ReadUInt16();
            int payloadBytes = reader.ReadUInt16();
            uint audienceEntityIdentifier = reader.ReadUInt32();

            if (payloadBytes > reader.Remaining)
                throw new ProtocolViolationException(
                    $"Change {i} declares {payloadBytes} payload byte(s) but only " +
                    $"{reader.Remaining} byte(s) remain.");

            // 모르는 kind도 여기서는 그대로 담습니다. 길이를 알기 때문에 건너뛸 수 있고,
            // 버릴지 말지는 그 종류의 의미를 아는 기능 서비스가 정합니다.
            changes[i] = new WorldChangeRecord(
                (WorldChangeKind)kind, audienceEntityIdentifier, reader.ReadBytes(payloadBytes));
        }

        reader.EnsureFullyConsumed(nameof(WorldTransactionNotification));
        return new WorldTransactionNotification(
            world, eventSequence, hostTick, actorEntityIdentifier, requestIdentifier, changes);
    }
}

// ---------------------------------------------------------------- 변경 레코드 본문

/// <summary>
/// 이동·공격이 소비하는 변경 레코드의 본문 구조입니다 (표준안 <c>changes</c> 표).
/// </summary>
public readonly struct MotionEffectChange
{
    public MotionEffectChange(
        uint effectIdentifier, uint targetEntityIdentifier, uint appliedTick,
        float deltaVelocityX, float deltaVelocityY, float deltaVelocityZ,
        uint stunUntilTick, uint stateRevision)
    {
        EffectIdentifier = effectIdentifier;
        TargetEntityIdentifier = targetEntityIdentifier;
        AppliedTick = appliedTick;
        DeltaVelocityX = deltaVelocityX;
        DeltaVelocityY = deltaVelocityY;
        DeltaVelocityZ = deltaVelocityZ;
        StunUntilTick = stunUntilTick;
        StateRevision = stateRevision;
    }

    /// <summary>호스트가 발급한 전역 증가 effect ID입니다.</summary>
    public uint EffectIdentifier { get; }

    public uint TargetEntityIdentifier { get; }

    /// <summary>end-of-tick 적용 시각입니다.</summary>
    public uint AppliedTick { get; }

    /// <summary>
    /// externalVelocity 증가분입니다.
    /// </summary>
    /// <remarks>
    /// <b>이미 스냅샷에 반영된 값이면 더하지 않습니다.</b> 스냅샷의
    /// <c>lastEffectId</c>가 이 <see cref="EffectIdentifier"/> 이상이면 그 넉백은 이미
    /// 위치에 들어 있습니다. 이걸 놓치면 맞을 때마다 넉백이 두 배가 됩니다.
    /// </remarks>
    public float DeltaVelocityX { get; }
    public float DeltaVelocityY { get; }
    public float DeltaVelocityZ { get; }

    /// <summary>기절 종료 tick입니다. 없으면 0입니다.</summary>
    public uint StunUntilTick { get; }

    public uint StateRevision { get; }

    public const int Size = 32;
}

/// <summary>발사 한 건의 확정 결과입니다 (표준안 <c>ShotChange</c>, 49 bytes).</summary>
public readonly struct ShotChange
{
    public ShotChange(
        uint actorEntityIdentifier, uint shotIdentifier, uint inputTick,
        uint weaponDefinitionIdentifier, HostAttackMode attackMode, uint projectileEntityIdentifier,
        float originX, float originY, float originZ,
        float endPointX, float endPointY, float endPointZ,
        uint hitEntityIdentifier)
    {
        ActorEntityIdentifier = actorEntityIdentifier;
        ShotIdentifier = shotIdentifier;
        InputTick = inputTick;
        WeaponDefinitionIdentifier = weaponDefinitionIdentifier;
        AttackMode = attackMode;
        ProjectileEntityIdentifier = projectileEntityIdentifier;
        OriginX = originX;
        OriginY = originY;
        OriginZ = originZ;
        EndPointX = endPointX;
        EndPointY = endPointY;
        EndPointZ = endPointZ;
        HitEntityIdentifier = hitEntityIdentifier;
    }

    public uint ActorEntityIdentifier { get; }

    /// <summary>원 입력의 shotId입니다. 로컬 예측 연출과 짝을 맞추는 유일한 근거입니다.</summary>
    public uint ShotIdentifier { get; }

    public uint InputTick { get; }
    public uint WeaponDefinitionIdentifier { get; }
    public HostAttackMode AttackMode { get; }

    /// <summary>hitscan/melee는 0입니다.</summary>
    public uint ProjectileEntityIdentifier { get; }

    public float OriginX { get; }
    public float OriginY { get; }
    public float OriginZ { get; }

    /// <summary>확정된 조준/접촉점입니다. 권위 물리에 다시 넣는 값이 아니라 연출용입니다.</summary>
    public float EndPointX { get; }
    public float EndPointY { get; }
    public float EndPointZ { get; }

    /// <summary>맞은 대상입니다. 없으면 0입니다.</summary>
    public uint HitEntityIdentifier { get; }

    public const int Size = 49;
}

/// <summary>시각/조작 상태 효과입니다 (표준안 <c>StatusEffectChange</c>, 23 bytes).</summary>
public readonly struct StatusEffectChange
{
    public StatusEffectChange(
        uint targetEntityIdentifier, uint revision, uint effectInstanceIdentifier,
        ushort definitionIdentifier, uint startTick, uint endTick, bool isActive)
    {
        TargetEntityIdentifier = targetEntityIdentifier;
        Revision = revision;
        EffectInstanceIdentifier = effectInstanceIdentifier;
        DefinitionIdentifier = definitionIdentifier;
        StartTick = startTick;
        EndTick = endTick;
        IsActive = isActive;
    }

    public uint TargetEntityIdentifier { get; }
    public uint Revision { get; }

    /// <summary>같은 효과의 수명을 잇는 ID입니다. 적용과 해제가 이 값으로 짝지어집니다.</summary>
    public uint EffectInstanceIdentifier { get; }

    /// <summary>공유 StatusDefinition ID입니다(기절/시야 효과 등).</summary>
    public ushort DefinitionIdentifier { get; }

    public uint StartTick { get; }

    /// <summary>종료 tick입니다. 지속형은 0입니다.</summary>
    public uint EndTick { get; }

    /// <summary>true면 적용, false면 해제입니다.</summary>
    public bool IsActive { get; }

    public const int Size = 23;
}

/// <summary>Entity 생성입니다 (표준안 <c>SpawnChange</c>, 48 bytes).</summary>
public readonly struct SpawnChange
{
    public SpawnChange(
        uint entityIdentifier, HostEntityKind entityKind, uint definitionIdentifier,
        uint stateRevision,
        float positionX, float positionY, float positionZ,
        float rotationX, float rotationY, float rotationZ, float rotationW,
        uint parentEntityIdentifier, ushort attachmentIdentifier)
    {
        EntityIdentifier = entityIdentifier;
        EntityKind = entityKind;
        DefinitionIdentifier = definitionIdentifier;
        StateRevision = stateRevision;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        RotationX = rotationX;
        RotationY = rotationY;
        RotationZ = rotationZ;
        RotationW = rotationW;
        ParentEntityIdentifier = parentEntityIdentifier;
        AttachmentIdentifier = attachmentIdentifier;
    }

    public uint EntityIdentifier { get; }
    public HostEntityKind EntityKind { get; }
    public uint DefinitionIdentifier { get; }
    public uint StateRevision { get; }
    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }
    public float RotationX { get; }
    public float RotationY { get; }
    public float RotationZ { get; }
    public float RotationW { get; }

    /// <summary>부착 부모입니다. 없으면 0입니다.</summary>
    public uint ParentEntityIdentifier { get; }

    /// <summary>부착 지점입니다. 없으면 0입니다.</summary>
    public ushort AttachmentIdentifier { get; }

    public const int Size = 48;
}

/// <summary>Entity 삭제입니다 (표준안 <c>DespawnChange</c>, 10 bytes).</summary>
public readonly struct DespawnChange
{
    public DespawnChange(uint entityIdentifier, uint stateRevision, ushort reason)
    {
        EntityIdentifier = entityIdentifier;
        StateRevision = stateRevision;
        Reason = reason;
    }

    public uint EntityIdentifier { get; }
    public uint StateRevision { get; }

    /// <summary>게임 규칙별 삭제 이유입니다.</summary>
    public ushort Reason { get; }

    public const int Size = 10;
}

/// <summary>투사체 생성 정보입니다 (표준안 <c>ProjectileChange</c>, 32 bytes).</summary>
public readonly struct ProjectileChange
{
    public ProjectileChange(
        uint entityIdentifier, uint actorEntityIdentifier, uint shotIdentifier,
        uint spawnTick, uint expireTick,
        float initialVelocityX, float initialVelocityY, float initialVelocityZ)
    {
        EntityIdentifier = entityIdentifier;
        ActorEntityIdentifier = actorEntityIdentifier;
        ShotIdentifier = shotIdentifier;
        SpawnTick = spawnTick;
        ExpireTick = expireTick;
        InitialVelocityX = initialVelocityX;
        InitialVelocityY = initialVelocityY;
        InitialVelocityZ = initialVelocityZ;
    }

    public uint EntityIdentifier { get; }
    public uint ActorEntityIdentifier { get; }

    /// <summary>예측 발사와 짝을 맞추는 식별자입니다.</summary>
    public uint ShotIdentifier { get; }

    public uint SpawnTick { get; }
    public uint ExpireTick { get; }
    public float InitialVelocityX { get; }
    public float InitialVelocityY { get; }
    public float InitialVelocityZ { get; }

    public const int Size = 32;
}

/// <summary>
/// 라운드·페이즈 전환입니다 (표준안 <c>PhaseChange</c>, kind 10, 10 bytes).
/// </summary>
/// <remarks>
/// 페이즈 타이머와 라운드 번호의 <b>유일한 권위</b>입니다. 클라이언트는 자기 시계로
/// 페이즈를 넘기지 않습니다 — 넷이 각자 넘기면 라운드가 어긋나고, 그림이 폐기되는
/// 시점이 사람마다 달라집니다.
///
/// <see cref="PhaseEndTick"/>은 초가 아니라 호스트 tick입니다. RTT만큼 밀린 수신 시각을
/// 기준으로 남은 시간을 다시 재면 라운드마다 오차가 누적되므로, 표준안은 절대 tick으로
/// 싣고 받는 쪽이 자기 추정 tick과 비교하게 합니다.
/// </remarks>
public readonly struct PhaseChange
{
    public PhaseChange(
        DrawingSessionPhase phase, byte roundIndex, uint phaseEndTick, uint ruleRevision)
    {
        Phase = phase;
        RoundIndex = roundIndex;
        PhaseEndTick = phaseEndTick;
        RuleRevision = ruleRevision;
    }

    public DrawingSessionPhase Phase { get; }

    /// <summary>0부터 셉니다. 화면에 보이는 "Round 1"은 이 값 + 1입니다.</summary>
    public byte RoundIndex { get; }

    /// <summary>이 페이즈가 끝나는 호스트 tick입니다. 0이면 시한이 없습니다.</summary>
    public uint PhaseEndTick { get; }

    /// <summary>적용 게임 설정 revision입니다. 라운드 주제를 넷이 같게 뽑는 씨앗으로도
    /// 씁니다 — 주제용 필드를 새로 파지 않기 위한 선택입니다.</summary>
    public uint RuleRevision { get; }

    public const int Size = 10;
}

/// <summary>
/// 그림 한 점의 라운드 평가 결과입니다 (kind 17, 12 bytes). <b>표준안에 없는 새 종류입니다.</b>
/// </summary>
/// <remarks>
/// <para>
/// 잠정 적용 (안건 9 미결). 표준안은 페이즈(kind 10)와 그림 상태(kind 4, <c>EvaluationLocked</c>
/// 포함)까지만 정의하고 <b>점수를 싣는 자리가 없습니다.</b> 그 공백을 메우는 최소 설계입니다.
/// </para>
/// <para>
/// <b>점수를 가져갈 사람을 여기 담지 않는 것은 의도입니다.</b> 표준안
/// <c>PaintingChange</c>(kind 4)가 <c>lastSecuredHouseId</c>로 이미 싣고 있어, 여기서
/// 한 번 더 보내면 두 레코드가 어긋날 때 어느 쪽이 맞는지 판단할 근거가 없어집니다.
/// </para>
/// <para>
/// 평균을 반올림해 보내지 않고 <see cref="ScoreTotal"/>과 <see cref="ReviewerCount"/>를
/// 따로 싣습니다. 이유가 셋입니다 — 호스트와 클라이언트가 반올림을 다르게 해서 점수가
/// 어긋날 여지를 없애고, 화면에 "3명 평가 · 평균 7.3"처럼 근거를 보여줄 수 있고,
/// 팀 결정 d4("제출하지 않을시 평균값에서 제외")가 <c>reviewerCount</c> 한 필드로
/// 그대로 표현됩니다.
/// </para>
/// </remarks>
public readonly struct ReviewChange
{
    public ReviewChange(
        uint paintingIdentifier, byte roundIndex, byte reviewerCount,
        ushort scoreTotal, uint revision)
    {
        PaintingIdentifier = paintingIdentifier;
        RoundIndex = roundIndex;
        ReviewerCount = reviewerCount;
        ScoreTotal = scoreTotal;
        Revision = revision;
    }

    /// <summary>표준안 <c>PaintingChange.paintingId</c>와 같은 논리 그림 ID입니다.</summary>
    public uint PaintingIdentifier { get; }

    public byte RoundIndex { get; }

    /// <summary>실제로 제출한 사람 수입니다. 평균의 분모이고, 0이면 아무도 평가하지
    /// 않았다는 뜻입니다.</summary>
    public byte ReviewerCount { get; }

    /// <summary>제출된 0~10점의 합입니다. 4인 전원이 만점을 줘도 40이라 u16으로 충분합니다.</summary>
    public ushort ScoreTotal { get; }

    /// <summary>같은 그림의 평가 결과가 갱신될 때 오릅니다. 재전송을 걸러내는 근거입니다.</summary>
    public uint Revision { get; }

    public const int Size = 12;
}

/// <summary>
/// 그림 한 점에 점수를 제출하는 명령 본문입니다 (명령 kind 17, 6 bytes).
/// </summary>
/// <remarks>
/// 잠정 적용 (안건 9 미결). <c>WorldCommandRequest</c>(7011) 봉투가 <c>requestId</c>를
/// 이미 싣기 때문에 재전송 안전은 여기서 다시 설계하지 않습니다 — 같은 <c>requestId</c>로
/// 두 번 도착하면 호스트가 한 번만 반영합니다.
///
/// <see cref="RoundIndex"/>를 함께 보내는 이유는 <b>늦게 도착한 제출이 다음 라운드에
/// 반영되는 것을 막기 위해서</b>입니다. 평가 시간이 끝나는 순간 누른 표는 호스트에
/// 도착했을 때 이미 다음 라운드일 수 있습니다.
/// </remarks>
public readonly struct SubmitReviewCommand
{
    public SubmitReviewCommand(uint paintingIdentifier, byte roundIndex, byte score)
    {
        PaintingIdentifier = paintingIdentifier;
        RoundIndex = roundIndex;
        Score = score;
    }

    public uint PaintingIdentifier { get; }
    public byte RoundIndex { get; }

    /// <summary>0~10입니다. 범위를 벗어난 값은 호스트가 거부합니다.</summary>
    public byte Score { get; }

    public const int Size = 6;

    /// <summary>완전판 §3의 평가 점수 상한입니다.</summary>
    public const byte MaximumScore = 10;
}

/// <summary>
/// 변경 레코드 본문을 읽고 씁니다.
/// </summary>
/// <remarks>
/// 트랜잭션 코덱과 분리한 이유는 종류마다 소비자가 다르기 때문입니다. 이동·공격은
/// MotionEffect/Shot/StatusEffect/Spawn/Despawn/Projectile만 보고, 그림·아이템 담당은
/// 자기 종류만 봅니다. 한 파일이 모든 종류를 알 필요가 없습니다.
///
/// <c>TryRead*</c>는 길이가 맞지 않으면 예외 대신 false를 돌려줍니다. 트랜잭션 하나에
/// 여러 변경이 실리므로, 모르는 상대가 보낸 레코드 하나 때문에 나머지 확정 사실까지
/// 통째로 버리는 것은 손해가 더 큽니다.
/// </remarks>
public static class WorldChangePayloads
{
    public static bool TryReadMotionEffect(WorldChangeRecord record, out MotionEffectChange change)
    {
        change = default;
        if (record == null || record.Kind != WorldChangeKind.MotionEffect) return false;
        if (record.Payload.Length != MotionEffectChange.Size) return false;

        try
        {
            PacketReader reader = new PacketReader(record.Payload);
            change = new MotionEffectChange(
                reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(),
                reader.ReadFiniteSingle("DeltaVelocityX"),
                reader.ReadFiniteSingle("DeltaVelocityY"),
                reader.ReadFiniteSingle("DeltaVelocityZ"),
                reader.ReadUInt32(), reader.ReadUInt32());
            return true;
        }
        catch (ProtocolViolationException)
        {
            return false;
        }
    }

    public static byte[] WriteMotionEffect(in MotionEffectChange change)
    {
        PacketWriter writer = new PacketWriter(MotionEffectChange.Size);
        writer.WriteUInt32(change.EffectIdentifier);
        writer.WriteUInt32(change.TargetEntityIdentifier);
        writer.WriteUInt32(change.AppliedTick);
        writer.WriteSingle(change.DeltaVelocityX);
        writer.WriteSingle(change.DeltaVelocityY);
        writer.WriteSingle(change.DeltaVelocityZ);
        writer.WriteUInt32(change.StunUntilTick);
        writer.WriteUInt32(change.StateRevision);
        return writer.ToArray();
    }

    public static bool TryReadShot(WorldChangeRecord record, out ShotChange change)
    {
        change = default;
        if (record == null || record.Kind != WorldChangeKind.Shot) return false;
        if (record.Payload.Length != ShotChange.Size) return false;

        try
        {
            PacketReader reader = new PacketReader(record.Payload);
            uint actorEntityIdentifier = reader.ReadUInt32();
            uint shotIdentifier = reader.ReadUInt32();
            uint inputTick = reader.ReadUInt32();
            uint weaponDefinitionIdentifier = reader.ReadUInt32();
            byte attackMode = reader.ReadUInt8();

            // 모르는 발사 방식은 근접으로 강등합니다 — 투사체를 만들지 않고 소리만
            // 나가는 쪽이, 무엇인지 모르는 것을 화면에 띄우는 것보다 안전합니다.
            HostAttackMode parsedMode = attackMode <= (byte)HostAttackMode.Projectile
                ? (HostAttackMode)attackMode
                : HostAttackMode.Melee;

            change = new ShotChange(
                actorEntityIdentifier, shotIdentifier, inputTick, weaponDefinitionIdentifier,
                parsedMode, reader.ReadUInt32(),
                reader.ReadFiniteSingle("OriginX"),
                reader.ReadFiniteSingle("OriginY"),
                reader.ReadFiniteSingle("OriginZ"),
                reader.ReadFiniteSingle("EndPointX"),
                reader.ReadFiniteSingle("EndPointY"),
                reader.ReadFiniteSingle("EndPointZ"),
                reader.ReadUInt32());
            return true;
        }
        catch (ProtocolViolationException)
        {
            return false;
        }
    }

    public static byte[] WriteShot(in ShotChange change)
    {
        PacketWriter writer = new PacketWriter(ShotChange.Size);
        writer.WriteUInt32(change.ActorEntityIdentifier);
        writer.WriteUInt32(change.ShotIdentifier);
        writer.WriteUInt32(change.InputTick);
        writer.WriteUInt32(change.WeaponDefinitionIdentifier);
        writer.WriteUInt8((byte)change.AttackMode);
        writer.WriteUInt32(change.ProjectileEntityIdentifier);
        writer.WriteSingle(change.OriginX);
        writer.WriteSingle(change.OriginY);
        writer.WriteSingle(change.OriginZ);
        writer.WriteSingle(change.EndPointX);
        writer.WriteSingle(change.EndPointY);
        writer.WriteSingle(change.EndPointZ);
        writer.WriteUInt32(change.HitEntityIdentifier);
        return writer.ToArray();
    }

    public static bool TryReadStatusEffect(WorldChangeRecord record, out StatusEffectChange change)
    {
        change = default;
        if (record == null || record.Kind != WorldChangeKind.StatusEffect) return false;
        if (record.Payload.Length != StatusEffectChange.Size) return false;

        try
        {
            PacketReader reader = new PacketReader(record.Payload);
            change = new StatusEffectChange(
                reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(),
                reader.ReadUInt16(), reader.ReadUInt32(), reader.ReadUInt32(),
                reader.ReadBoolean());
            return true;
        }
        catch (ProtocolViolationException)
        {
            return false;
        }
    }

    public static byte[] WriteStatusEffect(in StatusEffectChange change)
    {
        PacketWriter writer = new PacketWriter(StatusEffectChange.Size);
        writer.WriteUInt32(change.TargetEntityIdentifier);
        writer.WriteUInt32(change.Revision);
        writer.WriteUInt32(change.EffectInstanceIdentifier);
        writer.WriteUInt16(change.DefinitionIdentifier);
        writer.WriteUInt32(change.StartTick);
        writer.WriteUInt32(change.EndTick);
        writer.WriteBoolean(change.IsActive);
        return writer.ToArray();
    }

    public static bool TryReadSpawn(WorldChangeRecord record, out SpawnChange change)
    {
        change = default;
        if (record == null || record.Kind != WorldChangeKind.Spawn) return false;
        if (record.Payload.Length != SpawnChange.Size) return false;

        try
        {
            PacketReader reader = new PacketReader(record.Payload);
            uint entityIdentifier = reader.ReadUInt32();
            ushort entityKind = reader.ReadUInt16();
            HostEntityKind parsedKind = entityKind <= (ushort)HostEntityKind.Effect
                ? (HostEntityKind)entityKind
                : HostEntityKind.None;

            change = new SpawnChange(
                entityIdentifier, parsedKind, reader.ReadUInt32(), reader.ReadUInt32(),
                reader.ReadFiniteSingle("PositionX"),
                reader.ReadFiniteSingle("PositionY"),
                reader.ReadFiniteSingle("PositionZ"),
                reader.ReadFiniteSingle("RotationX"),
                reader.ReadFiniteSingle("RotationY"),
                reader.ReadFiniteSingle("RotationZ"),
                reader.ReadFiniteSingle("RotationW"),
                reader.ReadUInt32(), reader.ReadUInt16());
            return true;
        }
        catch (ProtocolViolationException)
        {
            return false;
        }
    }

    public static byte[] WriteSpawn(in SpawnChange change)
    {
        PacketWriter writer = new PacketWriter(SpawnChange.Size);
        writer.WriteUInt32(change.EntityIdentifier);
        writer.WriteUInt16((ushort)change.EntityKind);
        writer.WriteUInt32(change.DefinitionIdentifier);
        writer.WriteUInt32(change.StateRevision);
        writer.WriteSingle(change.PositionX);
        writer.WriteSingle(change.PositionY);
        writer.WriteSingle(change.PositionZ);
        writer.WriteSingle(change.RotationX);
        writer.WriteSingle(change.RotationY);
        writer.WriteSingle(change.RotationZ);
        writer.WriteSingle(change.RotationW);
        writer.WriteUInt32(change.ParentEntityIdentifier);
        writer.WriteUInt16(change.AttachmentIdentifier);
        return writer.ToArray();
    }

    public static bool TryReadDespawn(WorldChangeRecord record, out DespawnChange change)
    {
        change = default;
        if (record == null || record.Kind != WorldChangeKind.Despawn) return false;
        if (record.Payload.Length != DespawnChange.Size) return false;

        PacketReader reader = new PacketReader(record.Payload);
        change = new DespawnChange(reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt16());
        return true;
    }

    public static byte[] WriteDespawn(in DespawnChange change)
    {
        PacketWriter writer = new PacketWriter(DespawnChange.Size);
        writer.WriteUInt32(change.EntityIdentifier);
        writer.WriteUInt32(change.StateRevision);
        writer.WriteUInt16(change.Reason);
        return writer.ToArray();
    }

    public static bool TryReadProjectile(WorldChangeRecord record, out ProjectileChange change)
    {
        change = default;
        if (record == null || record.Kind != WorldChangeKind.Projectile) return false;
        if (record.Payload.Length != ProjectileChange.Size) return false;

        try
        {
            PacketReader reader = new PacketReader(record.Payload);
            change = new ProjectileChange(
                reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(),
                reader.ReadUInt32(), reader.ReadUInt32(),
                reader.ReadFiniteSingle("InitialVelocityX"),
                reader.ReadFiniteSingle("InitialVelocityY"),
                reader.ReadFiniteSingle("InitialVelocityZ"));
            return true;
        }
        catch (ProtocolViolationException)
        {
            return false;
        }
    }

    public static byte[] WriteProjectile(in ProjectileChange change)
    {
        PacketWriter writer = new PacketWriter(ProjectileChange.Size);
        writer.WriteUInt32(change.EntityIdentifier);
        writer.WriteUInt32(change.ActorEntityIdentifier);
        writer.WriteUInt32(change.ShotIdentifier);
        writer.WriteUInt32(change.SpawnTick);
        writer.WriteUInt32(change.ExpireTick);
        writer.WriteSingle(change.InitialVelocityX);
        writer.WriteSingle(change.InitialVelocityY);
        writer.WriteSingle(change.InitialVelocityZ);
        return writer.ToArray();
    }

    /// <summary>
    /// 페이즈 전환을 읽습니다.
    /// </summary>
    /// <remarks>
    /// 모르는 <c>phase</c> 값은 <b>false로 물러납니다</b> — 예외를 던지지도, 임의의
    /// 페이즈로 깎아내리지도 않습니다. 던지면 같은 트랜잭션에 실린 확정 사실까지 함께
    /// 사라지고, <see cref="DrawingSessionPhase.Waiting"/> 같은 값으로 깎으면 진행 중인
    /// 평가 화면이 닫혀 버립니다. 적용하지 않고 마지막으로 아는 페이즈를 유지하는 것이
    /// 둘 중 어느 쪽보다 안전합니다.
    /// </remarks>
    public static bool TryReadPhase(WorldChangeRecord record, out PhaseChange change)
    {
        change = default;
        if (record == null || record.Kind != WorldChangeKind.Phase) return false;
        if (record.Payload.Length != PhaseChange.Size) return false;

        try
        {
            PacketReader reader = new PacketReader(record.Payload);
            byte phase = reader.ReadUInt8();
            if (phase > (byte)DrawingSessionPhase.GameResult) return false;

            change = new PhaseChange(
                (DrawingSessionPhase)phase, reader.ReadUInt8(),
                reader.ReadUInt32(), reader.ReadUInt32());
            return true;
        }
        catch (ProtocolViolationException)
        {
            return false;
        }
    }

    public static byte[] WritePhase(in PhaseChange change)
    {
        PacketWriter writer = new PacketWriter(PhaseChange.Size);
        writer.WriteUInt8((byte)change.Phase);
        writer.WriteUInt8(change.RoundIndex);
        writer.WriteUInt32(change.PhaseEndTick);
        writer.WriteUInt32(change.RuleRevision);
        return writer.ToArray();
    }

    /// <summary>
    /// 평가 결과를 읽습니다.
    /// </summary>
    /// <remarks>
    /// 앞뒤가 맞지 않는 조합은 거부합니다 — 평가한 사람이 없는데 점수 합이 있거나,
    /// 제출 인원이 만점을 다 줘도 나올 수 없는 합계입니다. 이런 값을 그대로 받으면
    /// 평균이 10점을 넘거나 0으로 나누게 되고, 그 증상은 점수판에서야 드러나
    /// 원인을 찾기 어렵습니다.
    /// </remarks>
    public static bool TryReadReview(WorldChangeRecord record, out ReviewChange change)
    {
        change = default;
        if (record == null || record.Kind != WorldChangeKind.Review) return false;
        if (record.Payload.Length != ReviewChange.Size) return false;

        try
        {
            PacketReader reader = new PacketReader(record.Payload);
            uint paintingIdentifier = reader.ReadUInt32();
            byte roundIndex = reader.ReadUInt8();
            byte reviewerCount = reader.ReadUInt8();
            ushort scoreTotal = reader.ReadUInt16();

            if (paintingIdentifier == 0) return false;
            if (reviewerCount == 0 && scoreTotal != 0) return false;
            if (scoreTotal > reviewerCount * SubmitReviewCommand.MaximumScore) return false;

            change = new ReviewChange(
                paintingIdentifier, roundIndex, reviewerCount, scoreTotal, reader.ReadUInt32());
            return true;
        }
        catch (ProtocolViolationException)
        {
            return false;
        }
    }

    public static byte[] WriteReview(in ReviewChange change)
    {
        PacketWriter writer = new PacketWriter(ReviewChange.Size);
        writer.WriteUInt32(change.PaintingIdentifier);
        writer.WriteUInt8(change.RoundIndex);
        writer.WriteUInt8(change.ReviewerCount);
        writer.WriteUInt16(change.ScoreTotal);
        writer.WriteUInt32(change.Revision);
        return writer.ToArray();
    }

    /// <summary>평가 제출 명령 본문을 만듭니다. <c>WorldCommandRequest.Payload</c>에 실립니다.</summary>
    public static byte[] WriteSubmitReview(in SubmitReviewCommand command)
    {
        PacketWriter writer = new PacketWriter(SubmitReviewCommand.Size);
        writer.WriteUInt32(command.PaintingIdentifier);
        writer.WriteUInt8(command.RoundIndex);
        writer.WriteUInt8(command.Score);
        return writer.ToArray();
    }

    /// <summary>제출 명령을 읽습니다. 호스트 쪽과 테스트가 씁니다.</summary>
    public static bool TryReadSubmitReview(byte[] payload, out SubmitReviewCommand command)
    {
        command = default;
        if (payload == null || payload.Length != SubmitReviewCommand.Size) return false;

        try
        {
            PacketReader reader = new PacketReader(payload);
            uint paintingIdentifier = reader.ReadUInt32();
            byte roundIndex = reader.ReadUInt8();
            byte score = reader.ReadUInt8();

            if (paintingIdentifier == 0) return false;
            if (score > SubmitReviewCommand.MaximumScore) return false;

            command = new SubmitReviewCommand(paintingIdentifier, roundIndex, score);
            return true;
        }
        catch (ProtocolViolationException)
        {
            return false;
        }
    }

    /// <summary>변경 레코드 하나를 만듭니다. 테스트와 호스트 송신 경로가 씁니다.</summary>
    public static WorldChangeRecord Create(
        WorldChangeKind kind, byte[] payload, uint audienceEntityIdentifier = 0) =>
        new WorldChangeRecord(kind, audienceEntityIdentifier, payload);

    /// <summary>트랜잭션에서 내가 아는 종류만 골라 냅니다.</summary>
    public static IEnumerable<WorldChangeRecord> OfKind(
        WorldTransactionNotification transaction, WorldChangeKind kind)
    {
        if (transaction == null) yield break;

        for (int i = 0; i < transaction.Changes.Count; i++)
        {
            WorldChangeRecord change = transaction.Changes[i];
            if (change != null && change.Kind == kind) yield return change;
        }
    }
}
