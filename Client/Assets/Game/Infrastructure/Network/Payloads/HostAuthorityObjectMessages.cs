using System;
using System.Collections.Generic;

// 서버 Pack(1) HostAuthorityPacket.h의 2404~2409 payload 계약입니다.
// TCP 헤더는 전송 계층이 붙이므로 여기에는 포함하지 않습니다.

public enum HostObjectAction : byte
{
    PickupWeapon = 0, EquipWeapon = 1, UnequipWeapon = 2, DropWeapon = 3,
    BeginCarryPainting = 4, CancelCarryPainting = 5,
    PickupDroppedPainting = 6, DropPainting = 7, PlacePainting = 8
}

public enum HostObjectResultCode : ushort
{
    Success = 0, Pending = 1, Rejected = 2, RevisionMismatch = 3,
    SlotOccupied = 4, InvalidState = 5, Cancelled = 6, Expired = 7
}

public enum HostObjectMode : byte
{
    WorldDynamic = 0, WorldStatic = 1, OwnedHidden = 2,
    Equipped = 3, Carried = 4, Placed = 5
}

public enum HostObjectChangeKind : ushort
{
    ObjectState = 1, EquipmentState = 2, InventoryState = 3
}

public static class HostAuthorityObjectProtocol
{
    public const int SpawnSize = 52;
    public const int DespawnSize = 24;
    public const int InteractionRequestSize = 53;
    public const int HostInteractionNotificationSize = 65;
    public const int InteractionResultSize = 42;
    public const int CommitPrefixSize = 36;
    public const int ChangeHeaderSize = 8;
    public const int ObjectStateSize = 86;
    public const int EquipmentStateSize = 16;
    public const int InventoryStateSize = 16;
}

public sealed class HostObjectSpawnRequest : INetworkMessage
{
    public HostObjectSpawnRequest(HostWorldContext world, uint entityIdentifier, uint prefabDefinitionIdentifier,
        uint spawnRevision, float positionX, float positionY, float positionZ, float rotationX,
        float rotationY, float rotationZ, float rotationW, uint ownerEntityIdentifier)
    { World = world; EntityIdentifier = entityIdentifier; PrefabDefinitionIdentifier = prefabDefinitionIdentifier; SpawnRevision = spawnRevision; PositionX = positionX; PositionY = positionY; PositionZ = positionZ; RotationX = rotationX; RotationY = rotationY; RotationZ = rotationZ; RotationW = rotationW; OwnerEntityIdentifier = ownerEntityIdentifier; }
    public HostWorldContext World { get; } public uint EntityIdentifier { get; } public uint PrefabDefinitionIdentifier { get; } public uint SpawnRevision { get; }
    public float PositionX { get; } public float PositionY { get; } public float PositionZ { get; } public float RotationX { get; } public float RotationY { get; } public float RotationZ { get; } public float RotationW { get; } public uint OwnerEntityIdentifier { get; }
}
public sealed class ObjectSpawnNotification : INetworkMessage
{
    public ObjectSpawnNotification(HostObjectSpawnRequest spawn) => Spawn = spawn ?? throw new ArgumentNullException(nameof(spawn));
    public HostObjectSpawnRequest Spawn { get; }
}

public sealed class ObjectInteractionRequest : INetworkMessage
{
    public ObjectInteractionRequest(HostWorldContext world, ulong requestIdentifier, uint inputTick,
        HostObjectAction action, uint objectEntityIdentifier, uint expectedObjectRevision,
        uint expectedEquipmentRevision, uint targetEntityIdentifier, uint placementSlotIdentifier,
        ulong attemptIdentifier)
    {
        World = world; RequestIdentifier = requestIdentifier; InputTick = inputTick; Action = action;
        ObjectEntityIdentifier = objectEntityIdentifier; ExpectedObjectRevision = expectedObjectRevision;
        ExpectedEquipmentRevision = expectedEquipmentRevision; TargetEntityIdentifier = targetEntityIdentifier;
        PlacementSlotIdentifier = placementSlotIdentifier; AttemptIdentifier = attemptIdentifier;
    }
    public HostWorldContext World { get; } public ulong RequestIdentifier { get; } public uint InputTick { get; }
    public HostObjectAction Action { get; } public uint ObjectEntityIdentifier { get; }
    public uint ExpectedObjectRevision { get; } public uint ExpectedEquipmentRevision { get; }
    public uint TargetEntityIdentifier { get; } public uint PlacementSlotIdentifier { get; }
    public ulong AttemptIdentifier { get; }
}

public sealed class HostObjectInteractionNotification : INetworkMessage
{
    public HostObjectInteractionNotification(ObjectInteractionRequest request,
        uint actorEntityIdentifier, ulong ingressOrder)
    {
        Request = request ?? throw new ArgumentNullException(nameof(request));
        ActorEntityIdentifier = actorEntityIdentifier; IngressOrder = ingressOrder;
    }
    public ObjectInteractionRequest Request { get; }
    public uint ActorEntityIdentifier { get; } public ulong IngressOrder { get; }
}

public sealed class HostObjectInteractionResultRequest : INetworkMessage
{
    public HostObjectInteractionResultRequest(HostWorldContext world, ulong requestIdentifier,
        uint actorEntityIdentifier, HostObjectResultCode result, uint committedSequence,
        ulong attemptIdentifier, uint hostTick)
    {
        World = world; RequestIdentifier = requestIdentifier; ActorEntityIdentifier = actorEntityIdentifier;
        Result = result; CommittedSequence = committedSequence; AttemptIdentifier = attemptIdentifier; HostTick = hostTick;
    }
    public HostWorldContext World { get; } public ulong RequestIdentifier { get; }
    public uint ActorEntityIdentifier { get; } public HostObjectResultCode Result { get; }
    public uint CommittedSequence { get; } public ulong AttemptIdentifier { get; } public uint HostTick { get; }
}

public sealed class ObjectInteractionResponse : INetworkMessage
{
    public ObjectInteractionResponse(HostObjectInteractionResultRequest result) =>
        Result = result ?? throw new ArgumentNullException(nameof(result));
    public HostObjectInteractionResultRequest Result { get; }
}

public sealed class HostObjectStateCommitRequest : INetworkMessage
{
    public HostObjectStateCommitRequest(HostWorldContext world, uint commitSequence, uint hostTick,
        uint actorEntityIdentifier, ulong requestIdentifier, IReadOnlyList<HostObjectChangeRecord> changes)
    {
        World = world; CommitSequence = commitSequence; HostTick = hostTick;
        ActorEntityIdentifier = actorEntityIdentifier; RequestIdentifier = requestIdentifier;
        Changes = changes ?? throw new ArgumentNullException(nameof(changes));
    }
    public HostWorldContext World { get; } public uint CommitSequence { get; } public uint HostTick { get; }
    public uint ActorEntityIdentifier { get; } public ulong RequestIdentifier { get; }
    public IReadOnlyList<HostObjectChangeRecord> Changes { get; }
}

public sealed class ObjectStateCommitNotification : INetworkMessage
{
    public ObjectStateCommitNotification(HostObjectStateCommitRequest commit) =>
        Commit = commit ?? throw new ArgumentNullException(nameof(commit));
    public HostObjectStateCommitRequest Commit { get; }
}

public sealed class HostObjectChangeRecord
{
    public HostObjectChangeRecord(HostObjectChangeKind kind, uint audienceEntityIdentifier, byte[] payload)
    { Kind = kind; AudienceEntityIdentifier = audienceEntityIdentifier; Payload = payload ?? Array.Empty<byte>(); }
    public HostObjectChangeKind Kind { get; } public uint AudienceEntityIdentifier { get; } public byte[] Payload { get; }
}

public sealed class HostObjectStateRecord
{
    public HostObjectStateRecord(uint objectEntityIdentifier, uint objectRevision, uint definitionIdentifier,
        byte objectKind, HostObjectMode mode, uint holderEntityIdentifier, ushort attachmentIdentifier,
        ushort roundIndex, uint paintingIdentifier, uint canvasIdentifier, uint canvasRevision,
        float positionX, float positionY, float positionZ, float rotationX, float rotationY, float rotationZ,
        float rotationW, float linearVelocityX, float linearVelocityY, float linearVelocityZ,
        float angularVelocityX, float angularVelocityY, float angularVelocityZ)
    {
        ObjectEntityIdentifier = objectEntityIdentifier; ObjectRevision = objectRevision; DefinitionIdentifier = definitionIdentifier;
        ObjectKind = objectKind; Mode = mode; HolderEntityIdentifier = holderEntityIdentifier; AttachmentIdentifier = attachmentIdentifier;
        RoundIndex = roundIndex; PaintingIdentifier = paintingIdentifier; CanvasIdentifier = canvasIdentifier; CanvasRevision = canvasRevision;
        PositionX = positionX; PositionY = positionY; PositionZ = positionZ; RotationX = rotationX; RotationY = rotationY;
        RotationZ = rotationZ; RotationW = rotationW; LinearVelocityX = linearVelocityX; LinearVelocityY = linearVelocityY;
        LinearVelocityZ = linearVelocityZ; AngularVelocityX = angularVelocityX; AngularVelocityY = angularVelocityY; AngularVelocityZ = angularVelocityZ;
    }
    public uint ObjectEntityIdentifier { get; } public uint ObjectRevision { get; } public uint DefinitionIdentifier { get; }
    public byte ObjectKind { get; } public HostObjectMode Mode { get; } public uint HolderEntityIdentifier { get; }
    public ushort AttachmentIdentifier { get; } public ushort RoundIndex { get; } public uint PaintingIdentifier { get; }
    public uint CanvasIdentifier { get; } public uint CanvasRevision { get; }
    public float PositionX { get; } public float PositionY { get; } public float PositionZ { get; }
    public float RotationX { get; } public float RotationY { get; } public float RotationZ { get; } public float RotationW { get; }
    public float LinearVelocityX { get; } public float LinearVelocityY { get; } public float LinearVelocityZ { get; }
    public float AngularVelocityX { get; } public float AngularVelocityY { get; } public float AngularVelocityZ { get; }
}

public readonly struct HostEquipmentStateRecord
{
    public HostEquipmentStateRecord(uint actorEntityIdentifier, uint equipmentRevision,
        uint equippedObjectEntityIdentifier, uint carriedPaintingEntityIdentifier)
    { ActorEntityIdentifier = actorEntityIdentifier; EquipmentRevision = equipmentRevision; EquippedObjectEntityIdentifier = equippedObjectEntityIdentifier; CarriedPaintingEntityIdentifier = carriedPaintingEntityIdentifier; }
    public uint ActorEntityIdentifier { get; } public uint EquipmentRevision { get; }
    public uint EquippedObjectEntityIdentifier { get; } public uint CarriedPaintingEntityIdentifier { get; }
}

public readonly struct HostInventoryStateRecord
{
    public HostInventoryStateRecord(uint actorEntityIdentifier, uint inventoryRevision,
        uint ownedWeaponEntityIdentifier, uint cooldownUntilTick)
    { ActorEntityIdentifier = actorEntityIdentifier; InventoryRevision = inventoryRevision; OwnedWeaponEntityIdentifier = ownedWeaponEntityIdentifier; CooldownUntilTick = cooldownUntilTick; }
    public uint ActorEntityIdentifier { get; } public uint InventoryRevision { get; }
    public uint OwnedWeaponEntityIdentifier { get; } public uint CooldownUntilTick { get; }
}

internal static class HostAuthorityObjectCodec
{
    internal static void WriteSpawn(PacketWriter writer, HostObjectSpawnRequest message)
    {
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt16(checked((ushort)message.EntityIdentifier));
        writer.WriteUInt32(message.PrefabDefinitionIdentifier); writer.WriteUInt32(message.SpawnRevision);
        writer.WriteSingle(message.PositionX); writer.WriteSingle(message.PositionY); writer.WriteSingle(message.PositionZ);
        writer.WriteSingle(message.RotationX); writer.WriteSingle(message.RotationY); writer.WriteSingle(message.RotationZ); writer.WriteSingle(message.RotationW);
        writer.WriteUInt16(checked((ushort)message.OwnerEntityIdentifier));
    }
    internal static HostObjectSpawnRequest ReadSpawn(ref PacketReader reader)
    {
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint entity = reader.ReadUInt16(); uint prefab = reader.ReadUInt32(); uint revision = reader.ReadUInt32();
        return new HostObjectSpawnRequest(world, entity, prefab, revision,
            reader.ReadFiniteSingle("positionX"), reader.ReadFiniteSingle("positionY"), reader.ReadFiniteSingle("positionZ"),
            reader.ReadFiniteSingle("rotationX"), reader.ReadFiniteSingle("rotationY"), reader.ReadFiniteSingle("rotationZ"), reader.ReadFiniteSingle("rotationW"), reader.ReadUInt16());
    }
    internal static void WriteInteraction(PacketWriter writer, ObjectInteractionRequest message)
    {
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt64(message.RequestIdentifier); writer.WriteUInt32(message.InputTick);
        writer.WriteUInt8((byte)message.Action); writer.WriteUInt32(message.ObjectEntityIdentifier);
        writer.WriteUInt32(message.ExpectedObjectRevision); writer.WriteUInt32(message.ExpectedEquipmentRevision);
        writer.WriteUInt32(message.TargetEntityIdentifier); writer.WriteUInt32(message.PlacementSlotIdentifier);
        writer.WriteUInt64(message.AttemptIdentifier);
    }

    internal static ObjectInteractionRequest ReadInteraction(ref PacketReader reader)
    {
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        ulong requestIdentifier = reader.ReadUInt64(); uint inputTick = reader.ReadUInt32();
        byte action = reader.ReadUInt8();
        if (action > (byte)HostObjectAction.PlacePainting)
            throw new ProtocolViolationException($"Unknown HostObjectAction: {action}.");
        return new ObjectInteractionRequest(world, requestIdentifier, inputTick, (HostObjectAction)action,
            reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(),
            reader.ReadUInt32(), reader.ReadUInt64());
    }

    internal static void WriteResult(PacketWriter writer, HostObjectInteractionResultRequest message)
    {
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt64(message.RequestIdentifier); writer.WriteUInt32(message.ActorEntityIdentifier);
        writer.WriteUInt16((ushort)message.Result); writer.WriteUInt32(message.CommittedSequence);
        writer.WriteUInt64(message.AttemptIdentifier); writer.WriteUInt32(message.HostTick);
    }

    internal static HostObjectInteractionResultRequest ReadResult(ref PacketReader reader)
    {
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        ulong requestIdentifier = reader.ReadUInt64(); uint actor = reader.ReadUInt32();
        ushort result = reader.ReadUInt16();
        if (result > (ushort)HostObjectResultCode.Expired)
            throw new ProtocolViolationException($"Unknown HostObjectResultCode: {result}.");
        return new HostObjectInteractionResultRequest(world, requestIdentifier, actor,
            (HostObjectResultCode)result, reader.ReadUInt32(), reader.ReadUInt64(), reader.ReadUInt32());
    }

    internal static int GetCommitPayloadBytes(IReadOnlyList<HostObjectChangeRecord> changes)
    {
        int bytes = 0;
        for (int i = 0; i < changes.Count; i++)
        {
            HostObjectChangeRecord change = changes[i] ?? throw new ProtocolViolationException("Null object change.");
            if (change.Payload.Length > ushort.MaxValue)
                throw new ProtocolViolationException("Object change payload exceeds uint16.");
            checked { bytes += HostAuthorityObjectProtocol.ChangeHeaderSize + change.Payload.Length; }
        }
        if (changes.Count > ushort.MaxValue || bytes > ushort.MaxValue)
            throw new ProtocolViolationException("Object commit exceeds protocol limits.");
        return bytes;
    }

    internal static void WriteCommit(PacketWriter writer, HostObjectStateCommitRequest message)
    {
        int payloadBytes = GetCommitPayloadBytes(message.Changes);
        HostAuthorityCodecUtility.WriteWorldContext(writer, message.World);
        writer.WriteUInt32(message.CommitSequence); writer.WriteUInt32(message.HostTick);
        writer.WriteUInt32(message.ActorEntityIdentifier); writer.WriteUInt64(message.RequestIdentifier);
        writer.WriteUInt16((ushort)message.Changes.Count); writer.WriteUInt16((ushort)payloadBytes);
        for (int i = 0; i < message.Changes.Count; i++)
        {
            HostObjectChangeRecord change = message.Changes[i];
            writer.WriteUInt16((ushort)change.Kind); writer.WriteUInt16((ushort)change.Payload.Length);
            writer.WriteUInt32(change.AudienceEntityIdentifier); writer.WriteRaw(change.Payload);
        }
    }

    internal static HostObjectStateCommitRequest ReadCommit(ref PacketReader reader)
    {
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint sequence = reader.ReadUInt32(); uint hostTick = reader.ReadUInt32(); uint actor = reader.ReadUInt32();
        ulong requestIdentifier = reader.ReadUInt64(); int count = reader.ReadUInt16(); int payloadBytes = reader.ReadUInt16();
        if (reader.Remaining != payloadBytes)
            throw new ProtocolViolationException("Object commit payloadBytes does not match remaining bytes.");
        List<HostObjectChangeRecord> changes = new List<HostObjectChangeRecord>(count);
        for (int i = 0; i < count; i++)
        {
            if (reader.Remaining < HostAuthorityObjectProtocol.ChangeHeaderSize)
                throw new ProtocolViolationException("Truncated object change header.");
            ushort kind = reader.ReadUInt16(); int size = reader.ReadUInt16(); uint audience = reader.ReadUInt32();
            if (size > reader.Remaining) throw new ProtocolViolationException("Truncated object change payload.");
            byte[] payload = reader.ReadBytes(size);
            changes.Add(new HostObjectChangeRecord((HostObjectChangeKind)kind, audience, payload));
        }
        reader.EnsureFullyConsumed(nameof(HostObjectStateCommitRequest));
        return new HostObjectStateCommitRequest(world, sequence, hostTick, actor, requestIdentifier, changes);
    }

    public static HostObjectStateRecord ReadObjectState(HostObjectChangeRecord change)
    {
        if (change == null || change.Kind != HostObjectChangeKind.ObjectState ||
            change.Payload.Length != HostAuthorityObjectProtocol.ObjectStateSize)
            throw new ProtocolViolationException("Invalid ObjectState record.");
        PacketReader reader = new PacketReader(change.Payload);
        uint objectId = reader.ReadUInt32(); uint revision = reader.ReadUInt32(); uint definition = reader.ReadUInt32();
        byte kind = reader.ReadUInt8(); byte mode = reader.ReadUInt8();
        if (mode > (byte)HostObjectMode.Placed) throw new ProtocolViolationException($"Unknown HostObjectMode: {mode}.");
        HostObjectStateRecord state = new HostObjectStateRecord(objectId, revision, definition, kind, (HostObjectMode)mode,
            reader.ReadUInt32(), reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(),
            reader.ReadFiniteSingle("positionX"), reader.ReadFiniteSingle("positionY"), reader.ReadFiniteSingle("positionZ"),
            reader.ReadFiniteSingle("rotationX"), reader.ReadFiniteSingle("rotationY"), reader.ReadFiniteSingle("rotationZ"), reader.ReadFiniteSingle("rotationW"),
            reader.ReadFiniteSingle("linearVelocityX"), reader.ReadFiniteSingle("linearVelocityY"), reader.ReadFiniteSingle("linearVelocityZ"),
            reader.ReadFiniteSingle("angularVelocityX"), reader.ReadFiniteSingle("angularVelocityY"), reader.ReadFiniteSingle("angularVelocityZ"));
        reader.EnsureFullyConsumed(nameof(HostObjectStateRecord));
        return state;
    }

    public static HostObjectChangeRecord CreateObjectState(HostObjectStateRecord state, uint audienceEntityIdentifier = 0)
    {
        PacketWriter writer = new PacketWriter(HostAuthorityObjectProtocol.ObjectStateSize);
        writer.WriteUInt32(state.ObjectEntityIdentifier); writer.WriteUInt32(state.ObjectRevision); writer.WriteUInt32(state.DefinitionIdentifier);
        writer.WriteUInt8(state.ObjectKind); writer.WriteUInt8((byte)state.Mode); writer.WriteUInt32(state.HolderEntityIdentifier);
        writer.WriteUInt16(state.AttachmentIdentifier); writer.WriteUInt16(state.RoundIndex); writer.WriteUInt32(state.PaintingIdentifier);
        writer.WriteUInt32(state.CanvasIdentifier); writer.WriteUInt32(state.CanvasRevision);
        writer.WriteSingle(state.PositionX); writer.WriteSingle(state.PositionY); writer.WriteSingle(state.PositionZ);
        writer.WriteSingle(state.RotationX); writer.WriteSingle(state.RotationY); writer.WriteSingle(state.RotationZ); writer.WriteSingle(state.RotationW);
        writer.WriteSingle(state.LinearVelocityX); writer.WriteSingle(state.LinearVelocityY); writer.WriteSingle(state.LinearVelocityZ);
        writer.WriteSingle(state.AngularVelocityX); writer.WriteSingle(state.AngularVelocityY); writer.WriteSingle(state.AngularVelocityZ);
        return new HostObjectChangeRecord(HostObjectChangeKind.ObjectState, audienceEntityIdentifier, writer.ToArray());
    }

    public static HostObjectChangeRecord CreateEquipmentState(in HostEquipmentStateRecord state, uint audienceEntityIdentifier = 0)
    {
        PacketWriter writer = new PacketWriter(HostAuthorityObjectProtocol.EquipmentStateSize);
        writer.WriteUInt32(state.ActorEntityIdentifier); writer.WriteUInt32(state.EquipmentRevision);
        writer.WriteUInt32(state.EquippedObjectEntityIdentifier); writer.WriteUInt32(state.CarriedPaintingEntityIdentifier);
        return new HostObjectChangeRecord(HostObjectChangeKind.EquipmentState, audienceEntityIdentifier, writer.ToArray());
    }

    public static HostObjectChangeRecord CreateInventoryState(in HostInventoryStateRecord state)
    {
        PacketWriter writer = new PacketWriter(HostAuthorityObjectProtocol.InventoryStateSize);
        writer.WriteUInt32(state.ActorEntityIdentifier); writer.WriteUInt32(state.InventoryRevision);
        writer.WriteUInt32(state.OwnedWeaponEntityIdentifier); writer.WriteUInt32(state.CooldownUntilTick);
        // InventoryState는 소유자 전용 레코드이므로 actor Entity를 audience로 사용합니다.
        return new HostObjectChangeRecord(HostObjectChangeKind.InventoryState,
            state.ActorEntityIdentifier, writer.ToArray());
    }
}

public sealed class HostObjectSpawnRequestCodec : IPayloadCodec<HostObjectSpawnRequest>
{
    public byte[] Encode(HostObjectSpawnRequest message) { if (message == null) throw new ArgumentNullException(nameof(message)); PacketWriter writer = new PacketWriter(HostAuthorityObjectProtocol.SpawnSize); HostAuthorityObjectCodec.WriteSpawn(writer, message); return writer.ToArray(); }
    public HostObjectSpawnRequest Decode(ReadOnlyMemory<byte> payload) { PacketReader reader = new PacketReader(payload.Span); HostObjectSpawnRequest spawn = HostAuthorityObjectCodec.ReadSpawn(ref reader); reader.EnsureFullyConsumed(nameof(HostObjectSpawnRequest)); return spawn; }
}
public sealed class ObjectSpawnNotificationCodec : IPayloadCodec<ObjectSpawnNotification>
{
    public byte[] Encode(ObjectSpawnNotification message) { if (message == null) throw new ArgumentNullException(nameof(message)); return new HostObjectSpawnRequestCodec().Encode(message.Spawn); }
    public ObjectSpawnNotification Decode(ReadOnlyMemory<byte> payload) => new ObjectSpawnNotification(new HostObjectSpawnRequestCodec().Decode(payload));
}

public sealed class ObjectInteractionRequestCodec : IPayloadCodec<ObjectInteractionRequest>
{
    public byte[] Encode(ObjectInteractionRequest message) { if (message == null) throw new ArgumentNullException(nameof(message)); PacketWriter writer = new PacketWriter(HostAuthorityObjectProtocol.InteractionRequestSize); HostAuthorityObjectCodec.WriteInteraction(writer, message); return writer.ToArray(); }
    public ObjectInteractionRequest Decode(ReadOnlyMemory<byte> payload) { PacketReader reader = new PacketReader(payload.Span); ObjectInteractionRequest result = HostAuthorityObjectCodec.ReadInteraction(ref reader); reader.EnsureFullyConsumed(nameof(ObjectInteractionRequest)); return result; }
}

public sealed class HostObjectInteractionNotificationCodec : IPayloadCodec<HostObjectInteractionNotification>
{
    public byte[] Encode(HostObjectInteractionNotification message) { if (message == null) throw new ArgumentNullException(nameof(message)); PacketWriter writer = new PacketWriter(HostAuthorityObjectProtocol.HostInteractionNotificationSize); HostAuthorityObjectCodec.WriteInteraction(writer, message.Request); writer.WriteUInt32(message.ActorEntityIdentifier); writer.WriteUInt64(message.IngressOrder); return writer.ToArray(); }
    public HostObjectInteractionNotification Decode(ReadOnlyMemory<byte> payload) { PacketReader reader = new PacketReader(payload.Span); ObjectInteractionRequest request = HostAuthorityObjectCodec.ReadInteraction(ref reader); uint actor = reader.ReadUInt32(); ulong order = reader.ReadUInt64(); reader.EnsureFullyConsumed(nameof(HostObjectInteractionNotification)); return new HostObjectInteractionNotification(request, actor, order); }
}

public sealed class HostObjectInteractionResultRequestCodec : IPayloadCodec<HostObjectInteractionResultRequest>
{
    public byte[] Encode(HostObjectInteractionResultRequest message) { if (message == null) throw new ArgumentNullException(nameof(message)); PacketWriter writer = new PacketWriter(HostAuthorityObjectProtocol.InteractionResultSize); HostAuthorityObjectCodec.WriteResult(writer, message); return writer.ToArray(); }
    public HostObjectInteractionResultRequest Decode(ReadOnlyMemory<byte> payload) { PacketReader reader = new PacketReader(payload.Span); HostObjectInteractionResultRequest result = HostAuthorityObjectCodec.ReadResult(ref reader); reader.EnsureFullyConsumed(nameof(HostObjectInteractionResultRequest)); return result; }
}

public sealed class ObjectInteractionResponseCodec : IPayloadCodec<ObjectInteractionResponse>
{
    public byte[] Encode(ObjectInteractionResponse message) { if (message == null) throw new ArgumentNullException(nameof(message)); PacketWriter writer = new PacketWriter(HostAuthorityObjectProtocol.InteractionResultSize); HostAuthorityObjectCodec.WriteResult(writer, message.Result); return writer.ToArray(); }
    public ObjectInteractionResponse Decode(ReadOnlyMemory<byte> payload) { PacketReader reader = new PacketReader(payload.Span); HostObjectInteractionResultRequest result = HostAuthorityObjectCodec.ReadResult(ref reader); reader.EnsureFullyConsumed(nameof(ObjectInteractionResponse)); return new ObjectInteractionResponse(result); }
}

public sealed class HostObjectStateCommitRequestCodec : IPayloadCodec<HostObjectStateCommitRequest>
{
    public byte[] Encode(HostObjectStateCommitRequest message) { if (message == null) throw new ArgumentNullException(nameof(message)); PacketWriter writer = new PacketWriter(HostAuthorityObjectProtocol.CommitPrefixSize + HostAuthorityObjectCodec.GetCommitPayloadBytes(message.Changes)); HostAuthorityObjectCodec.WriteCommit(writer, message); return writer.ToArray(); }
    public HostObjectStateCommitRequest Decode(ReadOnlyMemory<byte> payload) { PacketReader reader = new PacketReader(payload.Span); return HostAuthorityObjectCodec.ReadCommit(ref reader); }
}

public sealed class ObjectStateCommitNotificationCodec : IPayloadCodec<ObjectStateCommitNotification>
{
    public byte[] Encode(ObjectStateCommitNotification message) { if (message == null) throw new ArgumentNullException(nameof(message)); HostObjectStateCommitRequestCodec codec = new HostObjectStateCommitRequestCodec(); return codec.Encode(message.Commit); }
    public ObjectStateCommitNotification Decode(ReadOnlyMemory<byte> payload) { HostObjectStateCommitRequestCodec codec = new HostObjectStateCommitRequestCodec(); return new ObjectStateCommitNotification(codec.Decode(payload)); }
}
