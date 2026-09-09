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

// ------------------------------------------------------------------ 2707/2708 공격 확정 (v4.1)

public enum HostAttackOutcome : byte
{
    Rejected = 0,
    Miss = 1,
    World = 2,
    Entity = 3
}

public static class HostAuthorityAttackProtocol
{
    public const int CommitPrefixSize = 36;
    public const int ChangeHeaderSize = 8;
    public const int AttackResultSize = 72;
}

/// <summary>v4.1의 고정 72바이트 AttackResultRecord입니다.</summary>
public readonly struct HostAttackResultRecord
{
    public HostAttackResultRecord(
        uint actorEntityIdentifier, uint shotIdentifier, uint inputTick,
        uint weaponEntityIdentifier, uint weaponDefinitionIdentifier,
        HostAttackMode attackMode, HostAttackOutcome outcome, HostObjectResultCode result,
        uint targetEntityIdentifier, float originX, float originY, float originZ,
        float endPointX, float endPointY, float endPointZ,
        float hitNormalX, float hitNormalY, float hitNormalZ,
        ushort surfaceIdentifier, ushort effectDefinitionIdentifier, uint effectSeed)
    {
        ActorEntityIdentifier = actorEntityIdentifier;
        ShotIdentifier = shotIdentifier;
        InputTick = inputTick;
        WeaponEntityIdentifier = weaponEntityIdentifier;
        WeaponDefinitionIdentifier = weaponDefinitionIdentifier;
        AttackMode = attackMode;
        Outcome = outcome;
        Result = result;
        TargetEntityIdentifier = targetEntityIdentifier;
        OriginX = originX; OriginY = originY; OriginZ = originZ;
        EndPointX = endPointX; EndPointY = endPointY; EndPointZ = endPointZ;
        HitNormalX = hitNormalX; HitNormalY = hitNormalY; HitNormalZ = hitNormalZ;
        SurfaceIdentifier = surfaceIdentifier;
        EffectDefinitionIdentifier = effectDefinitionIdentifier;
        EffectSeed = effectSeed;
    }

    public uint ActorEntityIdentifier { get; }
    public uint ShotIdentifier { get; }
    public uint InputTick { get; }
    public uint WeaponEntityIdentifier { get; }
    public uint WeaponDefinitionIdentifier { get; }
    public HostAttackMode AttackMode { get; }
    public HostAttackOutcome Outcome { get; }
    public HostObjectResultCode Result { get; }
    public uint TargetEntityIdentifier { get; }
    public float OriginX { get; } public float OriginY { get; } public float OriginZ { get; }
    public float EndPointX { get; } public float EndPointY { get; } public float EndPointZ { get; }
    public float HitNormalX { get; } public float HitNormalY { get; } public float HitNormalZ { get; }
    public ushort SurfaceIdentifier { get; }
    public ushort EffectDefinitionIdentifier { get; }
    public uint EffectSeed { get; }
}

public sealed class C2HAttackResultRequest : INetworkMessage
{
    public C2HAttackResultRequest(HostWorldContext world, uint commitSequence, uint hostTick,
        uint actorEntityIdentifier, HostAttackResultRecord result, uint audienceEntityIdentifier = 0)
    {
        World = world;
        CommitSequence = commitSequence;
        HostTick = hostTick;
        ActorEntityIdentifier = actorEntityIdentifier;
        Result = result;
        AudienceEntityIdentifier = audienceEntityIdentifier;
    }

    public HostWorldContext World { get; }
    public uint CommitSequence { get; }
    public uint HostTick { get; }
    public uint ActorEntityIdentifier { get; }
    public ulong RequestIdentifier => 0;
    public HostAttackResultRecord Result { get; }
    public uint AudienceEntityIdentifier { get; }
}

public sealed class AttackResultNotification : INetworkMessage
{
    public AttackResultNotification(HostWorldContext world, uint commitSequence, uint hostTick,
        uint actorEntityIdentifier, HostAttackResultRecord? result)
    {
        World = world;
        CommitSequence = commitSequence;
        HostTick = hostTick;
        ActorEntityIdentifier = actorEntityIdentifier;
        Result = result;
    }

    public HostWorldContext World { get; }
    public uint CommitSequence { get; }
    public uint HostTick { get; }
    public uint ActorEntityIdentifier { get; }
    public HostAttackResultRecord? Result { get; }
}

internal static class HostAuthorityAttackCodec
{
    public static void WriteResult(PacketWriter writer, in HostAttackResultRecord result)
    {
        writer.WriteUInt32(result.ActorEntityIdentifier);
        writer.WriteUInt32(result.ShotIdentifier);
        writer.WriteUInt32(result.InputTick);
        writer.WriteUInt32(result.WeaponEntityIdentifier);
        writer.WriteUInt32(result.WeaponDefinitionIdentifier);
        writer.WriteUInt8((byte)result.AttackMode);
        writer.WriteUInt8((byte)result.Outcome);
        writer.WriteUInt16((ushort)result.Result);
        writer.WriteUInt32(result.TargetEntityIdentifier);
        writer.WriteSingle(result.OriginX); writer.WriteSingle(result.OriginY); writer.WriteSingle(result.OriginZ);
        writer.WriteSingle(result.EndPointX); writer.WriteSingle(result.EndPointY); writer.WriteSingle(result.EndPointZ);
        writer.WriteSingle(result.HitNormalX); writer.WriteSingle(result.HitNormalY); writer.WriteSingle(result.HitNormalZ);
        writer.WriteUInt16(result.SurfaceIdentifier);
        writer.WriteUInt16(result.EffectDefinitionIdentifier);
        writer.WriteUInt32(result.EffectSeed);
    }

    public static HostAttackResultRecord ReadResult(ref PacketReader reader)
    {
        return new HostAttackResultRecord(
            reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(),
            reader.ReadUInt32(), (HostAttackMode)reader.ReadUInt8(),
            (HostAttackOutcome)reader.ReadUInt8(), (HostObjectResultCode)reader.ReadUInt16(),
            reader.ReadUInt32(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
            reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
            reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
            reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt32());
    }

    public static void WritePrefix(PacketWriter writer, HostWorldContext world, uint sequence,
        uint hostTick, uint actor, ushort count, ushort payloadBytes)
    {
        HostAuthorityCodecUtility.WriteWorldContext(writer, world);
        writer.WriteUInt32(sequence);
        writer.WriteUInt32(hostTick);
        writer.WriteUInt32(actor);
        writer.WriteUInt64(0);
        writer.WriteUInt16(count);
        writer.WriteUInt16(payloadBytes);
    }
}

public sealed class C2HAttackResultRequestCodec : IPayloadCodec<C2HAttackResultRequest>
{
    public byte[] Encode(C2HAttackResultRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        const ushort payloadBytes = HostAuthorityAttackProtocol.ChangeHeaderSize +
            HostAuthorityAttackProtocol.AttackResultSize;
        PacketWriter writer = new PacketWriter(HostAuthorityAttackProtocol.CommitPrefixSize + payloadBytes);
        HostAuthorityAttackCodec.WritePrefix(writer, message.World, message.CommitSequence,
            message.HostTick, message.ActorEntityIdentifier, 1, payloadBytes);
        writer.WriteUInt16(1); // AttackResult
        writer.WriteUInt16(HostAuthorityAttackProtocol.AttackResultSize);
        writer.WriteUInt32(message.AudienceEntityIdentifier);
        HostAttackResultRecord result = message.Result;
        HostAuthorityAttackCodec.WriteResult(writer, result);
        return writer.ToArray();
    }

    public C2HAttackResultRequest Decode(ReadOnlyMemory<byte> payload)
    {
        AttackResultNotification notification = new AttackResultNotificationCodec().Decode(payload);
        if (!notification.Result.HasValue)
            throw new ProtocolViolationException("2707에는 AttackResult 한 건이 필요합니다.");
        return new C2HAttackResultRequest(notification.World, notification.CommitSequence,
            notification.HostTick, notification.ActorEntityIdentifier, notification.Result.Value);
    }
}

public sealed class AttackResultNotificationCodec : IPayloadCodec<AttackResultNotification>
{
    public byte[] Encode(AttackResultNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        if (!message.Result.HasValue)
        {
            PacketWriter empty = new PacketWriter(HostAuthorityAttackProtocol.CommitPrefixSize);
            HostAuthorityAttackCodec.WritePrefix(empty, message.World, message.CommitSequence,
                message.HostTick, message.ActorEntityIdentifier, 0, 0);
            return empty.ToArray();
        }
        return new C2HAttackResultRequestCodec().Encode(new C2HAttackResultRequest(
            message.World, message.CommitSequence, message.HostTick,
            message.ActorEntityIdentifier, message.Result.Value));
    }

    public AttackResultNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
        uint sequence = reader.ReadUInt32();
        uint hostTick = reader.ReadUInt32();
        uint actor = reader.ReadUInt32();
        ulong request = reader.ReadUInt64();
        int count = reader.ReadUInt16();
        int payloadBytes = reader.ReadUInt16();
        if (request != 0 || payloadBytes != reader.Remaining || count < 0 || count > 1)
            throw new ProtocolViolationException("2708 공격 확정 prefix가 잘못되었습니다.");
        if (count == 0)
        {
            reader.EnsureFullyConsumed(nameof(AttackResultNotification));
            return new AttackResultNotification(world, sequence, hostTick, actor, null);
        }
        ushort kind = reader.ReadUInt16();
        int recordBytes = reader.ReadUInt16();
        reader.ReadUInt32(); // audience는 서버가 수신자별 필터링한 뒤 전달합니다.
        if (kind != 1 || recordBytes != HostAuthorityAttackProtocol.AttackResultSize)
            throw new ProtocolViolationException("2708 AttackResult 레코드가 잘못되었습니다.");
        HostAttackResultRecord result = HostAuthorityAttackCodec.ReadResult(ref reader);
        reader.EnsureFullyConsumed(nameof(AttackResultNotification));
        return new AttackResultNotification(world, sequence, hostTick, actor, result);
    }
}
