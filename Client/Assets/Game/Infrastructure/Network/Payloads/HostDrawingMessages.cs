using System;
using System.Collections.Generic;

// Explicit LE codecs below follow the v4.1 manifest. Drawing uses 2100~2105,
// host control uses 2500~2504 and 2600~2601, while common world commands use 2707~2712.
public static class HostDrawingProtocol
{
    // 2500은 Drawing 전용이 아니라 서버 HostAuthority 계약 전체를 협상합니다.
    //
    // 그래서 값을 직접 적지 않고 <see cref="HostAuthorityProtocol"/>를 따릅니다. 예전에는
    // 같은 숫자를 두 곳에 손으로 적어 넣었는데, 계약이 바뀔 때 한쪽만 고쳐지면
    // 2500 협상이 조용히 실패하고, 그 결과는 "준비는 다 됐는데 게임만 안 시작되는"
    // InvalidState로 나타납니다 — 원인을 찾기 어려운 증상입니다.
    public const ushort Version = HostAuthorityProtocol.ProtocolVersion;
    public const ushort Schema = HostAuthorityProtocol.SchemaVersion;
    public const ulong SchemaHash = HostAuthorityProtocol.SchemaHash;
    /// <summary>
    /// 이 패킷이 8바이트 헤더를 쓰는지 4바이트를 쓰는지 정합니다.
    ///
    /// <b>2100~2105는 뺐습니다.</b> 그 범위를 8바이트로 잡은 것은 폐기된 리스
    /// 프로토콜의 규칙인데, 정본인 서버 <c>DrawPacket.h</c>는 4바이트 헤더를 씁니다
    /// (<c>C2SDrawClearRequestPacket</c> = 12 = 헤더 4 + PlayerId 8). 8바이트로
    /// 프레이밍하면 서버가 4바이트만큼 밀려 읽어 붓질이 조용히 버려집니다.
    /// </summary>
    public static int HeaderSize(PacketId id) =>
        ((ushort)id >= 2404 && (ushort)id <= 2409) ||
        ((ushort)id >= 2500 && (ushort)id <= 2504) ||
        ((ushort)id >= 2600 && (ushort)id <= 2601) ||
        ((ushort)id >= 2707 && (ushort)id <= 2712) ? 8 : 4;
}

public abstract class CanvasCommandMessage : INetworkMessage
{
    public HostWorldContext World;
    public ulong RequestId, LeaseId;
    public uint CanvasId, Revision, EditorId;
    public CanvasOperationData Operation;
}
public sealed class CanvasCommandRequest : CanvasCommandMessage { }
public sealed class CanvasCommandNotification : CanvasCommandMessage { }
public sealed class HostCanvasCommitRequest : CanvasCommandMessage { }
public sealed class CanvasCommitNotification : CanvasCommandMessage { }
public abstract class CanvasResultMessage : INetworkMessage
{
    public HostWorldContext World;
    public uint EditorId, CanvasId, Revision;
    public ulong RequestId;
    public DrawingError Result;
}
public sealed class CanvasCommandResponse : CanvasResultMessage { }
public sealed class HostCanvasResultRequest : CanvasResultMessage { }

public abstract class DrawingWorldCommand : INetworkMessage
{
    public HostWorldContext World;
    public ulong RequestId, IngressOrder;
    public uint InputTick, ActorId;
    public ushort Kind;
    public byte[] Payload = Array.Empty<byte>();
}
public sealed class WorldCommandRequest : DrawingWorldCommand { }
public sealed class WorldCommandNotification : DrawingWorldCommand { }
public sealed class DrawingWorldChange
{
    public ushort Kind;
    public uint Audience;
    public byte[] Payload = Array.Empty<byte>();
}
public abstract class DrawingWorldTransaction : INetworkMessage
{
    public HostWorldContext World;
    public uint EventSequence, HostTick, ActorId;
    public ulong RequestId;
    public DrawingWorldChange[] Changes = Array.Empty<DrawingWorldChange>();
}
public sealed class HostWorldTransactionRequest : DrawingWorldTransaction { }
public abstract class DrawingWorldResult : INetworkMessage
{
    public HostWorldContext World;
    public uint ActorId, EventSequence;
    public ulong RequestId;
    public DrawingError Result;
}
public sealed class WorldCommandResponse : DrawingWorldResult { }
public sealed class HostCommandResultRequest : DrawingWorldResult { }
public sealed class ProtocolCapabilityRequest : INetworkMessage { }
public sealed class ProtocolCapabilityResponse : INetworkMessage
{
    public DrawingError Result;
    public ushort Version, Schema;
    public ulong Hash;
}

public static class DrawingWire
{
    public static void WriteWorld(PacketWriter w, HostWorldContext v)
    { w.WriteUInt32(v.RoomIdentifier); w.WriteUInt32(v.WorldEpoch); w.WriteUInt32(v.AuthorityEpoch); }
    public static HostWorldContext ReadWorld(ref PacketReader r) =>
        new HostWorldContext(r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt32());
    public static byte[] ReadBytes(ref PacketReader r, int size)
    {
        if (size > r.Remaining) throw new ProtocolViolationException("Truncated drawing payload.");
        var bytes = new byte[size];
        for (int i = 0; i < size; i++) bytes[i] = r.ReadUInt8();
        return bytes;
    }
    public static byte[] EncodeOperation(CanvasOperationData op)
    {
        if (op == null || op.StrokeId == 0) throw new ProtocolViolationException("Missing stroke identity.");
        var w = new PacketWriter(); w.WriteUInt32(op.StrokeId);
        switch (op.Kind)
        {
            case CanvasOperation.Begin:
                if (op.Brush > 3 || !(op.Width > 0 && op.Width <= 1) || op.Points.Length != 1)
                    throw new ProtocolViolationException("Invalid stroke begin.");
                w.WriteUInt8(op.Brush); w.WriteUInt8(op.Palette); w.WriteSingle(op.Width);
                WritePoint(w, op.Points[0]); w.WriteUInt32(op.SpraySeed); break;
            case CanvasOperation.Points:
                if (op.Points.Length < 1 || op.Points.Length > 64 || op.PointIndex < 1)
                    throw new ProtocolViolationException("Invalid stroke batch.");
                w.WriteUInt32(op.PointIndex); w.WriteUInt16((ushort)op.Points.Length);
                foreach (var p in op.Points) WritePoint(w, p); break;
            case CanvasOperation.End:
                if (op.FinalPointCount < 1) throw new ProtocolViolationException("Empty stroke end.");
                w.WriteUInt32(op.FinalPointCount); break;
            case CanvasOperation.Undo: break;
            default: throw new ProtocolViolationException("Unknown canvas operation.");
        }
        return w.ToArray();
    }
    private static void WritePoint(PacketWriter w, CanvasPoint p)
    {
        if (!(p.U >= 0 && p.U <= 1 && p.V >= 0 && p.V <= 1))
            throw new ProtocolViolationException("Point outside canvas.");
        w.WriteSingle(p.U); w.WriteSingle(p.V); w.WriteUInt16(p.Pressure);
    }
    private static CanvasPoint ReadPoint(ref PacketReader r) => new CanvasPoint(r.ReadSingle(), r.ReadSingle(), r.ReadUInt16());
    public static CanvasOperationData DecodeOperation(CanvasOperation kind, byte[] bytes)
    {
        var r = new PacketReader(bytes); var op = new CanvasOperationData { Kind = kind, StrokeId = r.ReadUInt32() };
        switch (kind)
        {
            case CanvasOperation.Begin:
                op.Brush = r.ReadUInt8(); op.Palette = r.ReadUInt8(); op.Width = r.ReadSingle();
                op.Points = new[] { ReadPoint(ref r) }; op.SpraySeed = r.ReadUInt32(); break;
            case CanvasOperation.Points:
                op.PointIndex = r.ReadUInt32(); int count = r.ReadUInt16();
                if (count < 1 || count > 64 || r.Remaining != count * 10) throw new ProtocolViolationException("Invalid point count.");
                op.Points = new CanvasPoint[count];
                for (int i = 0; i < count; i++) op.Points[i] = ReadPoint(ref r); break;
            case CanvasOperation.End: op.FinalPointCount = r.ReadUInt32(); break;
            case CanvasOperation.Undo: break;
            default: throw new ProtocolViolationException("Unknown canvas operation.");
        }
        r.EnsureFullyConsumed("Canvas operation"); EncodeOperation(op); return op;
    }
}

public sealed class CanvasCommandCodec<T> : IPayloadCodec<T> where T : CanvasCommandMessage, new()
{
    private static bool Commit => typeof(T) == typeof(HostCanvasCommitRequest) || typeof(T) == typeof(CanvasCommitNotification);
    private static bool Routed => typeof(T) == typeof(CanvasCommandNotification);
    public byte[] Encode(T m)
    {
        var tail = DrawingWire.EncodeOperation(m.Operation); var w = new PacketWriter();
        DrawingWire.WriteWorld(w, m.World); w.WriteUInt64(m.RequestId); w.WriteUInt64(m.LeaseId);
        if (Commit) w.WriteUInt32(m.EditorId);
        w.WriteUInt32(m.CanvasId); w.WriteUInt32(m.Revision);
        w.WriteUInt16((ushort)m.Operation.Kind); w.WriteUInt16((ushort)tail.Length);
        if (Routed) w.WriteUInt32(m.EditorId);
        w.WriteRaw(tail); return w.ToArray();
    }
    public T Decode(ReadOnlyMemory<byte> payload)
    {
        var r = new PacketReader(payload.Span);
        var m = new T { World = DrawingWire.ReadWorld(ref r), RequestId = r.ReadUInt64(), LeaseId = r.ReadUInt64() };
        if (Commit) m.EditorId = r.ReadUInt32();
        m.CanvasId = r.ReadUInt32(); m.Revision = r.ReadUInt32();
        var kind = (CanvasOperation)r.ReadUInt16(); int size = r.ReadUInt16();
        if (Routed) m.EditorId = r.ReadUInt32();
        m.Operation = DrawingWire.DecodeOperation(kind, DrawingWire.ReadBytes(ref r, size));
        r.EnsureFullyConsumed(typeof(T).Name); return m;
    }
}
public sealed class CanvasResultCodec<T> : IPayloadCodec<T> where T : CanvasResultMessage, new()
{
    public byte[] Encode(T m)
    {
        var w = new PacketWriter(); DrawingWire.WriteWorld(w, m.World); w.WriteUInt32(m.EditorId);
        w.WriteUInt64(m.RequestId); w.WriteUInt32(m.CanvasId); w.WriteUInt32(m.Revision);
        w.WriteUInt16((ushort)m.Result); return w.ToArray();
    }
    public T Decode(ReadOnlyMemory<byte> payload)
    {
        var r = new PacketReader(payload.Span);
        var m = new T { World = DrawingWire.ReadWorld(ref r), EditorId = r.ReadUInt32(), RequestId = r.ReadUInt64(),
            CanvasId = r.ReadUInt32(), Revision = r.ReadUInt32(), Result = (DrawingError)r.ReadUInt16() };
        r.EnsureFullyConsumed(typeof(T).Name); return m;
    }
}
public sealed class DrawingControlCodec<T> : IPayloadCodec<T> where T : class, INetworkMessage, new()
{
    public byte[] Encode(T message)
    {
        var w = new PacketWriter();
        switch (message)
        {
            case ProtocolCapabilityRequest _:
                w.WriteUInt16(HostDrawingProtocol.Version); w.WriteUInt16(HostDrawingProtocol.Schema); w.WriteUInt64(HostDrawingProtocol.SchemaHash); break;
            case ProtocolCapabilityResponse m:
                w.WriteUInt16((ushort)m.Result); w.WriteUInt16(m.Version); w.WriteUInt16(m.Schema); w.WriteUInt64(m.Hash); break;
            case DrawingWorldCommand m:
                DrawingWire.WriteWorld(w, m.World); w.WriteUInt64(m.RequestId); w.WriteUInt32(m.InputTick);
                w.WriteUInt16(m.Kind); w.WriteUInt16(checked((ushort)m.Payload.Length));
                if (m is WorldCommandNotification) { w.WriteUInt32(m.ActorId); w.WriteUInt64(m.IngressOrder); }
                w.WriteRaw(m.Payload); break;
            case DrawingWorldTransaction m:
                DrawingWire.WriteWorld(w, m.World); w.WriteUInt32(m.EventSequence); w.WriteUInt32(m.HostTick);
                w.WriteUInt32(m.ActorId); w.WriteUInt64(m.RequestId); w.WriteUInt16(checked((ushort)m.Changes.Length));
                foreach (var c in m.Changes) { w.WriteUInt16(c.Kind); w.WriteUInt16(checked((ushort)c.Payload.Length)); w.WriteUInt32(c.Audience); w.WriteRaw(c.Payload); } break;
            case DrawingWorldResult m:
                DrawingWire.WriteWorld(w, m.World); w.WriteUInt32(m.ActorId); w.WriteUInt64(m.RequestId);
                w.WriteUInt16((ushort)m.Result); w.WriteUInt32(m.EventSequence); break;
            default: throw new ProtocolViolationException("Unknown drawing control message.");
        }
        return w.ToArray();
    }
    public T Decode(ReadOnlyMemory<byte> payload)
    {
        var r = new PacketReader(payload.Span); var message = new T();
        switch (message)
        {
            case ProtocolCapabilityRequest _:
                if (r.ReadUInt16() != HostDrawingProtocol.Version || r.ReadUInt16() != HostDrawingProtocol.Schema || r.ReadUInt64() != HostDrawingProtocol.SchemaHash)
                    throw new ProtocolViolationException("Drawing schema mismatch."); break;
            case ProtocolCapabilityResponse m:
                m.Result = (DrawingError)r.ReadUInt16(); m.Version = r.ReadUInt16(); m.Schema = r.ReadUInt16(); m.Hash = r.ReadUInt64(); break;
            case DrawingWorldCommand m:
                m.World = DrawingWire.ReadWorld(ref r); m.RequestId = r.ReadUInt64(); m.InputTick = r.ReadUInt32();
                m.Kind = r.ReadUInt16(); int size = r.ReadUInt16();
                if (m is WorldCommandNotification) { m.ActorId = r.ReadUInt32(); m.IngressOrder = r.ReadUInt64(); }
                m.Payload = DrawingWire.ReadBytes(ref r, size); break;
            case DrawingWorldTransaction m:
                m.World = DrawingWire.ReadWorld(ref r); m.EventSequence = r.ReadUInt32(); m.HostTick = r.ReadUInt32();
                m.ActorId = r.ReadUInt32(); m.RequestId = r.ReadUInt64(); int count = r.ReadUInt16();
                if (count > 256 || count * 8 > r.Remaining) throw new ProtocolViolationException("Invalid change count.");
                m.Changes = new DrawingWorldChange[count];
                for (int i = 0; i < count; i++) { ushort kind = r.ReadUInt16(); int bytes = r.ReadUInt16(); uint audience = r.ReadUInt32();
                    m.Changes[i] = new DrawingWorldChange { Kind = kind, Audience = audience, Payload = DrawingWire.ReadBytes(ref r, bytes) }; } break;
            case DrawingWorldResult m:
                m.World = DrawingWire.ReadWorld(ref r); m.ActorId = r.ReadUInt32(); m.RequestId = r.ReadUInt64();
                m.Result = (DrawingError)r.ReadUInt16(); m.EventSequence = r.ReadUInt32(); break;
            default: throw new ProtocolViolationException("Unknown control message.");
        }
        r.EnsureFullyConsumed(typeof(T).Name); return message;
    }
}
