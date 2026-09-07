using System;

/// <summary>7020/7021에서 공유하는 권위 오브젝트 생성 record입니다.</summary>
public sealed class AuthorityObjectSpawnRecord
{
    public AuthorityObjectSpawnRecord(
        ushort entityIdentifier,
        uint prefabDefinitionIdentifier,
        uint spawnRevision,
        float positionX,
        float positionY,
        float positionZ,
        float rotationX,
        float rotationY,
        float rotationZ,
        float rotationW,
        ushort ownerEntityIdentifier)
    {
        EntityIdentifier = entityIdentifier;
        PrefabDefinitionIdentifier = prefabDefinitionIdentifier;
        SpawnRevision = spawnRevision;
        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        RotationX = rotationX;
        RotationY = rotationY;
        RotationZ = rotationZ;
        RotationW = rotationW;
        OwnerEntityIdentifier = ownerEntityIdentifier;
    }

    public ushort EntityIdentifier { get; }
    public uint PrefabDefinitionIdentifier { get; }
    public uint SpawnRevision { get; }
    public float PositionX { get; }
    public float PositionY { get; }
    public float PositionZ { get; }
    public float RotationX { get; }
    public float RotationY { get; }
    public float RotationZ { get; }
    public float RotationW { get; }
    public ushort OwnerEntityIdentifier { get; }
}

public sealed class AuthorityObjectDespawnRecord
{
    public AuthorityObjectDespawnRecord(
        ushort entityIdentifier,
        uint stateRevision,
        ushort reason,
        uint hostTick)
    {
        EntityIdentifier = entityIdentifier;
        StateRevision = stateRevision;
        Reason = reason;
        HostTick = hostTick;
    }

    public ushort EntityIdentifier { get; }
    public uint StateRevision { get; }
    public ushort Reason { get; }
    public uint HostTick { get; }
}

public sealed class AuthorityStateEffectRecord
{
    public AuthorityStateEffectRecord(
        uint effectInstanceIdentifier,
        ushort targetEntityIdentifier,
        ushort definitionIdentifier,
        uint startTick,
        uint endTick,
        ushort sourceEntityIdentifier)
    {
        EffectInstanceIdentifier = effectInstanceIdentifier;
        TargetEntityIdentifier = targetEntityIdentifier;
        DefinitionIdentifier = definitionIdentifier;
        StartTick = startTick;
        EndTick = endTick;
        SourceEntityIdentifier = sourceEntityIdentifier;
    }

    public uint EffectInstanceIdentifier { get; }
    public ushort TargetEntityIdentifier { get; }
    public ushort DefinitionIdentifier { get; }
    public uint StartTick { get; }
    public uint EndTick { get; }
    public ushort SourceEntityIdentifier { get; }
}

public sealed class AuthorityStateEffectRemovalRecord
{
    public AuthorityStateEffectRemovalRecord(
        uint effectInstanceIdentifier,
        ushort targetEntityIdentifier,
        uint endTick,
        ushort reason)
    {
        EffectInstanceIdentifier = effectInstanceIdentifier;
        TargetEntityIdentifier = targetEntityIdentifier;
        EndTick = endTick;
        Reason = reason;
    }

    public uint EffectInstanceIdentifier { get; }
    public ushort TargetEntityIdentifier { get; }
    public uint EndTick { get; }
    public ushort Reason { get; }
}

public enum AuthorityGamePhase : byte
{
    Loading = 0,
    BaselineReady = 1,
    Countdown = 2,
    Playing = 3,
    Result = 4,
    Teardown = 5,
}

public sealed class AuthorityGameLifecycleRecord
{
    public AuthorityGameLifecycleRecord(
        uint lifecycleRevision,
        AuthorityGamePhase phase,
        uint effectiveTick,
        uint randomSeed)
    {
        LifecycleRevision = lifecycleRevision;
        Phase = phase;
        EffectiveTick = effectiveTick;
        RandomSeed = randomSeed;
    }

    public uint LifecycleRevision { get; }
    public AuthorityGamePhase Phase { get; }
    public uint EffectiveTick { get; }
    public uint RandomSeed { get; }
}

public sealed class AuthorityGameReadyRecord
{
    public AuthorityGameReadyRecord(
        ushort actorEntityIdentifier,
        uint lifecycleRevision,
        uint baselineRevision,
        bool isReady)
    {
        ActorEntityIdentifier = actorEntityIdentifier;
        LifecycleRevision = lifecycleRevision;
        BaselineRevision = baselineRevision;
        IsReady = isReady;
    }

    public ushort ActorEntityIdentifier { get; }
    public uint LifecycleRevision { get; }
    public uint BaselineRevision { get; }
    public bool IsReady { get; }
}

public sealed class HostObjectSpawnRequest : INetworkMessage
{
    public HostObjectSpawnRequest(
        HostAuthorityWorldContext context,
        AuthorityObjectSpawnRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityObjectSpawnRecord Record { get; }
}

public sealed class ObjectSpawnNotification : INetworkMessage
{
    public ObjectSpawnNotification(
        HostAuthorityWorldContext context,
        AuthorityObjectSpawnRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityObjectSpawnRecord Record { get; }
}

public sealed class HostObjectDespawnRequest : INetworkMessage
{
    public HostObjectDespawnRequest(
        HostAuthorityWorldContext context,
        AuthorityObjectDespawnRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityObjectDespawnRecord Record { get; }
}

public sealed class ObjectDespawnNotification : INetworkMessage
{
    public ObjectDespawnNotification(
        HostAuthorityWorldContext context,
        AuthorityObjectDespawnRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityObjectDespawnRecord Record { get; }
}

public sealed class HostStateEffectApplyRequest : INetworkMessage
{
    public HostStateEffectApplyRequest(
        HostAuthorityWorldContext context,
        AuthorityStateEffectRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityStateEffectRecord Record { get; }
}

public sealed class StateEffectAppliedNotification : INetworkMessage
{
    public StateEffectAppliedNotification(
        HostAuthorityWorldContext context,
        AuthorityStateEffectRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityStateEffectRecord Record { get; }
}

public sealed class HostStateEffectRemoveRequest : INetworkMessage
{
    public HostStateEffectRemoveRequest(
        HostAuthorityWorldContext context,
        AuthorityStateEffectRemovalRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityStateEffectRemovalRecord Record { get; }
}

public sealed class StateEffectRemovedNotification : INetworkMessage
{
    public StateEffectRemovedNotification(
        HostAuthorityWorldContext context,
        AuthorityStateEffectRemovalRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityStateEffectRemovalRecord Record { get; }
}

public sealed class HostGameLifecycleRequest : INetworkMessage
{
    public HostGameLifecycleRequest(
        HostAuthorityWorldContext context,
        AuthorityGameLifecycleRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityGameLifecycleRecord Record { get; }
}

public sealed class GameLifecycleNotification : INetworkMessage
{
    public GameLifecycleNotification(
        HostAuthorityWorldContext context,
        AuthorityGameLifecycleRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityGameLifecycleRecord Record { get; }
}

public sealed class GameLifecycleReadyRequest : INetworkMessage
{
    public GameLifecycleReadyRequest(
        HostAuthorityWorldContext context,
        uint lifecycleRevision,
        uint baselineRevision,
        bool isReady)
    {
        Context = context;
        LifecycleRevision = lifecycleRevision;
        BaselineRevision = baselineRevision;
        IsReady = isReady;
    }

    public HostAuthorityWorldContext Context { get; }
    public uint LifecycleRevision { get; }
    public uint BaselineRevision { get; }
    public bool IsReady { get; }
}

public sealed class GameLifecycleReadyNotification : INetworkMessage
{
    public GameLifecycleReadyNotification(
        HostAuthorityWorldContext context,
        AuthorityGameReadyRecord record)
    {
        Context = context;
        Record = record ?? throw new ArgumentNullException(nameof(record));
    }

    public HostAuthorityWorldContext Context { get; }
    public AuthorityGameReadyRecord Record { get; }
}

internal static class HostAuthorityCommonCodecUtility
{
    internal const int ObjectSpawnRecordSize = 40;
    internal const int ObjectDespawnRecordSize = 12;
    internal const int StateEffectRecordSize = 18;
    internal const int StateEffectRemovalRecordSize = 12;
    internal const int LifecycleRecordSize = 13;
    internal const int ReadyRequestSize = 9;
    internal const int ReadyNotificationSize = 11;

    internal static void WriteSpawn(PacketWriter writer, AuthorityObjectSpawnRecord record)
    {
        if (record == null) throw new ArgumentNullException(nameof(record));
        if (record.EntityIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(record), "EntityIdentifier 0은 예약 값입니다.");
        EnsureFinite(
            record.PositionX, record.PositionY, record.PositionZ,
            record.RotationX, record.RotationY, record.RotationZ, record.RotationW);
        float rotationMagnitude =
            record.RotationX * record.RotationX
            + record.RotationY * record.RotationY
            + record.RotationZ * record.RotationZ
            + record.RotationW * record.RotationW;
        if (rotationMagnitude < 0.98f || rotationMagnitude > 1.02f)
            throw new ArgumentOutOfRangeException(nameof(record), "Rotation quaternion은 정규화되어야 합니다.");

        writer.WriteUInt16(record.EntityIdentifier);
        writer.WriteUInt32(record.PrefabDefinitionIdentifier);
        writer.WriteUInt32(record.SpawnRevision);
        writer.WriteSingle(record.PositionX);
        writer.WriteSingle(record.PositionY);
        writer.WriteSingle(record.PositionZ);
        writer.WriteSingle(record.RotationX);
        writer.WriteSingle(record.RotationY);
        writer.WriteSingle(record.RotationZ);
        writer.WriteSingle(record.RotationW);
        writer.WriteUInt16(record.OwnerEntityIdentifier);
    }

    internal static AuthorityObjectSpawnRecord ReadSpawn(ref PacketReader reader)
    {
        ushort entity = ReadEntity(ref reader, "spawn entity");
        uint prefab = reader.ReadUInt32();
        uint revision = reader.ReadUInt32();
        float px = reader.ReadFiniteSingle("spawn.positionX");
        float py = reader.ReadFiniteSingle("spawn.positionY");
        float pz = reader.ReadFiniteSingle("spawn.positionZ");
        float rx = reader.ReadFiniteSingle("spawn.rotationX");
        float ry = reader.ReadFiniteSingle("spawn.rotationY");
        float rz = reader.ReadFiniteSingle("spawn.rotationZ");
        float rw = reader.ReadFiniteSingle("spawn.rotationW");
        ushort owner = reader.ReadUInt16();
        float magnitude = rx * rx + ry * ry + rz * rz + rw * rw;
        if (magnitude < 0.98f || magnitude > 1.02f)
            throw new ProtocolViolationException("Spawn rotation quaternion이 정규화되지 않았습니다.");
        return new AuthorityObjectSpawnRecord(
            entity, prefab, revision, px, py, pz, rx, ry, rz, rw, owner);
    }

    internal static void WriteDespawn(PacketWriter writer, AuthorityObjectDespawnRecord record)
    {
        if (record == null) throw new ArgumentNullException(nameof(record));
        if (record.EntityIdentifier == 0) throw new ArgumentOutOfRangeException(nameof(record));
        writer.WriteUInt16(record.EntityIdentifier);
        writer.WriteUInt32(record.StateRevision);
        writer.WriteUInt16(record.Reason);
        writer.WriteUInt32(record.HostTick);
    }

    internal static AuthorityObjectDespawnRecord ReadDespawn(ref PacketReader reader) =>
        new AuthorityObjectDespawnRecord(
            ReadEntity(ref reader, "despawn entity"),
            reader.ReadUInt32(),
            reader.ReadUInt16(),
            reader.ReadUInt32());

    internal static void WriteEffect(PacketWriter writer, AuthorityStateEffectRecord record)
    {
        if (record == null) throw new ArgumentNullException(nameof(record));
        if (record.EffectInstanceIdentifier == 0
            || record.TargetEntityIdentifier == 0
            || record.DefinitionIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(record));
        writer.WriteUInt32(record.EffectInstanceIdentifier);
        writer.WriteUInt16(record.TargetEntityIdentifier);
        writer.WriteUInt16(record.DefinitionIdentifier);
        writer.WriteUInt32(record.StartTick);
        writer.WriteUInt32(record.EndTick);
        writer.WriteUInt16(record.SourceEntityIdentifier);
    }

    internal static AuthorityStateEffectRecord ReadEffect(ref PacketReader reader)
    {
        uint instance = reader.ReadUInt32();
        ushort target = ReadEntity(ref reader, "effect target");
        ushort definition = reader.ReadUInt16();
        uint start = reader.ReadUInt32();
        uint end = reader.ReadUInt32();
        ushort source = reader.ReadUInt16();
        if (instance == 0 || definition == 0)
            throw new ProtocolViolationException("Effect instance/definition 0은 유효하지 않습니다.");
        return new AuthorityStateEffectRecord(instance, target, definition, start, end, source);
    }

    internal static void WriteEffectRemoval(
        PacketWriter writer,
        AuthorityStateEffectRemovalRecord record)
    {
        if (record == null) throw new ArgumentNullException(nameof(record));
        if (record.EffectInstanceIdentifier == 0 || record.TargetEntityIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(record));
        writer.WriteUInt32(record.EffectInstanceIdentifier);
        writer.WriteUInt16(record.TargetEntityIdentifier);
        writer.WriteUInt32(record.EndTick);
        writer.WriteUInt16(record.Reason);
    }

    internal static AuthorityStateEffectRemovalRecord ReadEffectRemoval(ref PacketReader reader)
    {
        uint instance = reader.ReadUInt32();
        ushort target = ReadEntity(ref reader, "effect removal target");
        uint endTick = reader.ReadUInt32();
        ushort reason = reader.ReadUInt16();
        if (instance == 0)
            throw new ProtocolViolationException("Effect instance 0은 유효하지 않습니다.");
        return new AuthorityStateEffectRemovalRecord(instance, target, endTick, reason);
    }

    internal static void WriteLifecycle(PacketWriter writer, AuthorityGameLifecycleRecord record)
    {
        if (record == null) throw new ArgumentNullException(nameof(record));
        ValidatePhase(record.Phase);
        writer.WriteUInt32(record.LifecycleRevision);
        writer.WriteUInt8((byte)record.Phase);
        writer.WriteUInt32(record.EffectiveTick);
        writer.WriteUInt32(record.RandomSeed);
    }

    internal static AuthorityGameLifecycleRecord ReadLifecycle(ref PacketReader reader)
    {
        uint revision = reader.ReadUInt32();
        byte phaseValue = reader.ReadUInt8();
        if (phaseValue > (byte)AuthorityGamePhase.Teardown)
            throw new ProtocolViolationException($"알 수 없는 AuthorityGamePhase입니다: {phaseValue}.");
        return new AuthorityGameLifecycleRecord(
            revision,
            (AuthorityGamePhase)phaseValue,
            reader.ReadUInt32(),
            reader.ReadUInt32());
    }

    internal static void WriteReadyRequest(
        PacketWriter writer,
        uint lifecycleRevision,
        uint baselineRevision,
        bool isReady)
    {
        writer.WriteUInt32(lifecycleRevision);
        writer.WriteUInt32(baselineRevision);
        writer.WriteBoolean(isReady);
    }

    internal static void ReadReadyRequest(
        ref PacketReader reader,
        out uint lifecycleRevision,
        out uint baselineRevision,
        out bool isReady)
    {
        lifecycleRevision = reader.ReadUInt32();
        baselineRevision = reader.ReadUInt32();
        isReady = reader.ReadBoolean();
    }

    internal static void WriteReadyNotification(
        PacketWriter writer,
        AuthorityGameReadyRecord record)
    {
        if (record == null) throw new ArgumentNullException(nameof(record));
        if (record.ActorEntityIdentifier == 0) throw new ArgumentOutOfRangeException(nameof(record));
        writer.WriteUInt16(record.ActorEntityIdentifier);
        WriteReadyRequest(
            writer, record.LifecycleRevision, record.BaselineRevision, record.IsReady);
    }

    internal static AuthorityGameReadyRecord ReadReadyNotification(ref PacketReader reader)
    {
        ushort actor = ReadEntity(ref reader, "ready actor");
        ReadReadyRequest(
            ref reader, out uint lifecycleRevision, out uint baselineRevision, out bool ready);
        return new AuthorityGameReadyRecord(actor, lifecycleRevision, baselineRevision, ready);
    }

    private static ushort ReadEntity(ref PacketReader reader, string fieldName)
    {
        ushort value = reader.ReadUInt16();
        if (value == 0)
            throw new ProtocolViolationException($"{fieldName} 0은 유효하지 않습니다.");
        return value;
    }

    private static void ValidatePhase(AuthorityGamePhase phase)
    {
        if ((byte)phase > (byte)AuthorityGamePhase.Teardown)
            throw new ArgumentOutOfRangeException(nameof(phase));
    }

    private static void EnsureFinite(params float[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (float.IsNaN(values[i]) || float.IsInfinity(values[i]))
                throw new ArgumentOutOfRangeException(nameof(values), "Transform float는 유한해야 합니다.");
        }
    }
}

public sealed class HostObjectSpawnRequestCodec : IPayloadCodec<HostObjectSpawnRequest>
{
    public byte[] Encode(HostObjectSpawnRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.ContextSize
            + HostAuthorityCommonCodecUtility.ObjectSpawnRecordSize);
        HostAuthorityMovementCodecUtility.WriteContext(writer, message.Context);
        HostAuthorityCommonCodecUtility.WriteSpawn(writer, message.Record);
        return writer.ToArray();
    }

    public HostObjectSpawnRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityWorldContext context = HostAuthorityMovementCodecUtility.ReadContext(ref reader);
        AuthorityObjectSpawnRecord record = HostAuthorityCommonCodecUtility.ReadSpawn(ref reader);
        reader.EnsureFullyConsumed(nameof(HostObjectSpawnRequest));
        return new HostObjectSpawnRequest(context, record);
    }
}

public sealed class ObjectSpawnNotificationCodec : IPayloadCodec<ObjectSpawnNotification>
{
    public byte[] Encode(ObjectSpawnNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        return new HostObjectSpawnRequestCodec().Encode(
            new HostObjectSpawnRequest(message.Context, message.Record));
    }

    public ObjectSpawnNotification Decode(ReadOnlyMemory<byte> payload)
    {
        HostObjectSpawnRequest decoded = new HostObjectSpawnRequestCodec().Decode(payload);
        return new ObjectSpawnNotification(decoded.Context, decoded.Record);
    }
}

public sealed class HostObjectDespawnRequestCodec : IPayloadCodec<HostObjectDespawnRequest>
{
    public byte[] Encode(HostObjectDespawnRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.ContextSize
            + HostAuthorityCommonCodecUtility.ObjectDespawnRecordSize);
        HostAuthorityMovementCodecUtility.WriteContext(writer, message.Context);
        HostAuthorityCommonCodecUtility.WriteDespawn(writer, message.Record);
        return writer.ToArray();
    }

    public HostObjectDespawnRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityWorldContext context = HostAuthorityMovementCodecUtility.ReadContext(ref reader);
        AuthorityObjectDespawnRecord record = HostAuthorityCommonCodecUtility.ReadDespawn(ref reader);
        reader.EnsureFullyConsumed(nameof(HostObjectDespawnRequest));
        return new HostObjectDespawnRequest(context, record);
    }
}

public sealed class ObjectDespawnNotificationCodec : IPayloadCodec<ObjectDespawnNotification>
{
    public byte[] Encode(ObjectDespawnNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        return new HostObjectDespawnRequestCodec().Encode(
            new HostObjectDespawnRequest(message.Context, message.Record));
    }

    public ObjectDespawnNotification Decode(ReadOnlyMemory<byte> payload)
    {
        HostObjectDespawnRequest decoded = new HostObjectDespawnRequestCodec().Decode(payload);
        return new ObjectDespawnNotification(decoded.Context, decoded.Record);
    }
}

public sealed class HostStateEffectApplyRequestCodec : IPayloadCodec<HostStateEffectApplyRequest>
{
    public byte[] Encode(HostStateEffectApplyRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.ContextSize
            + HostAuthorityCommonCodecUtility.StateEffectRecordSize);
        HostAuthorityMovementCodecUtility.WriteContext(writer, message.Context);
        HostAuthorityCommonCodecUtility.WriteEffect(writer, message.Record);
        return writer.ToArray();
    }

    public HostStateEffectApplyRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityWorldContext context = HostAuthorityMovementCodecUtility.ReadContext(ref reader);
        AuthorityStateEffectRecord record = HostAuthorityCommonCodecUtility.ReadEffect(ref reader);
        reader.EnsureFullyConsumed(nameof(HostStateEffectApplyRequest));
        return new HostStateEffectApplyRequest(context, record);
    }
}

public sealed class StateEffectAppliedNotificationCodec
    : IPayloadCodec<StateEffectAppliedNotification>
{
    public byte[] Encode(StateEffectAppliedNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        return new HostStateEffectApplyRequestCodec().Encode(
            new HostStateEffectApplyRequest(message.Context, message.Record));
    }

    public StateEffectAppliedNotification Decode(ReadOnlyMemory<byte> payload)
    {
        HostStateEffectApplyRequest decoded = new HostStateEffectApplyRequestCodec().Decode(payload);
        return new StateEffectAppliedNotification(decoded.Context, decoded.Record);
    }
}

public sealed class HostStateEffectRemoveRequestCodec : IPayloadCodec<HostStateEffectRemoveRequest>
{
    public byte[] Encode(HostStateEffectRemoveRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.ContextSize
            + HostAuthorityCommonCodecUtility.StateEffectRemovalRecordSize);
        HostAuthorityMovementCodecUtility.WriteContext(writer, message.Context);
        HostAuthorityCommonCodecUtility.WriteEffectRemoval(writer, message.Record);
        return writer.ToArray();
    }

    public HostStateEffectRemoveRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityWorldContext context = HostAuthorityMovementCodecUtility.ReadContext(ref reader);
        AuthorityStateEffectRemovalRecord record =
            HostAuthorityCommonCodecUtility.ReadEffectRemoval(ref reader);
        reader.EnsureFullyConsumed(nameof(HostStateEffectRemoveRequest));
        return new HostStateEffectRemoveRequest(context, record);
    }
}

public sealed class StateEffectRemovedNotificationCodec
    : IPayloadCodec<StateEffectRemovedNotification>
{
    public byte[] Encode(StateEffectRemovedNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        return new HostStateEffectRemoveRequestCodec().Encode(
            new HostStateEffectRemoveRequest(message.Context, message.Record));
    }

    public StateEffectRemovedNotification Decode(ReadOnlyMemory<byte> payload)
    {
        HostStateEffectRemoveRequest decoded = new HostStateEffectRemoveRequestCodec().Decode(payload);
        return new StateEffectRemovedNotification(decoded.Context, decoded.Record);
    }
}

public sealed class HostGameLifecycleRequestCodec : IPayloadCodec<HostGameLifecycleRequest>
{
    public byte[] Encode(HostGameLifecycleRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.ContextSize
            + HostAuthorityCommonCodecUtility.LifecycleRecordSize);
        HostAuthorityMovementCodecUtility.WriteContext(writer, message.Context);
        HostAuthorityCommonCodecUtility.WriteLifecycle(writer, message.Record);
        return writer.ToArray();
    }

    public HostGameLifecycleRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityWorldContext context = HostAuthorityMovementCodecUtility.ReadContext(ref reader);
        AuthorityGameLifecycleRecord record = HostAuthorityCommonCodecUtility.ReadLifecycle(ref reader);
        reader.EnsureFullyConsumed(nameof(HostGameLifecycleRequest));
        return new HostGameLifecycleRequest(context, record);
    }
}

public sealed class GameLifecycleNotificationCodec : IPayloadCodec<GameLifecycleNotification>
{
    public byte[] Encode(GameLifecycleNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        return new HostGameLifecycleRequestCodec().Encode(
            new HostGameLifecycleRequest(message.Context, message.Record));
    }

    public GameLifecycleNotification Decode(ReadOnlyMemory<byte> payload)
    {
        HostGameLifecycleRequest decoded = new HostGameLifecycleRequestCodec().Decode(payload);
        return new GameLifecycleNotification(decoded.Context, decoded.Record);
    }
}

public sealed class GameLifecycleReadyRequestCodec : IPayloadCodec<GameLifecycleReadyRequest>
{
    public byte[] Encode(GameLifecycleReadyRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.ContextSize
            + HostAuthorityCommonCodecUtility.ReadyRequestSize);
        HostAuthorityMovementCodecUtility.WriteContext(writer, message.Context);
        HostAuthorityCommonCodecUtility.WriteReadyRequest(
            writer, message.LifecycleRevision, message.BaselineRevision, message.IsReady);
        return writer.ToArray();
    }

    public GameLifecycleReadyRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityWorldContext context = HostAuthorityMovementCodecUtility.ReadContext(ref reader);
        HostAuthorityCommonCodecUtility.ReadReadyRequest(
            ref reader, out uint lifecycle, out uint baseline, out bool ready);
        reader.EnsureFullyConsumed(nameof(GameLifecycleReadyRequest));
        return new GameLifecycleReadyRequest(context, lifecycle, baseline, ready);
    }
}

public sealed class GameLifecycleReadyNotificationCodec
    : IPayloadCodec<GameLifecycleReadyNotification>
{
    public byte[] Encode(GameLifecycleReadyNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(
            HostAuthorityMovementProtocol.ContextSize
            + HostAuthorityCommonCodecUtility.ReadyNotificationSize);
        HostAuthorityMovementCodecUtility.WriteContext(writer, message.Context);
        HostAuthorityCommonCodecUtility.WriteReadyNotification(writer, message.Record);
        return writer.ToArray();
    }

    public GameLifecycleReadyNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostAuthorityWorldContext context = HostAuthorityMovementCodecUtility.ReadContext(ref reader);
        AuthorityGameReadyRecord record =
            HostAuthorityCommonCodecUtility.ReadReadyNotification(ref reader);
        reader.EnsureFullyConsumed(nameof(GameLifecycleReadyNotification));
        return new GameLifecycleReadyNotification(context, record);
    }
}
