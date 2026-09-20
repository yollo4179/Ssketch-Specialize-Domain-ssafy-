using System;
using System.Collections.Generic;

// Explicit LE codecs below follow the v4.1 manifest. Host control uses 2500~2504,
// 2509~2510 and 2600~2601, while common world commands use 2707~2712.
//
// 그리기(2100~2105)는 더 이상 여기 있지 않습니다. 서버가 그 번호를 C2S 중계로 구현했고
// 클라이언트를 거기 맞추면서 `Payloads/DrawingMessages.cs` 로 옮겼습니다. 헤더도 이쪽의
// 8바이트가 아니라 4바이트입니다.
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
    // 2100~2105는 서버 DrawPacket 계약이라 4바이트 헤더입니다. 여기 목록에 넣으면
    // 프리픽스가 4바이트 밀려 PointCount 자리에 엉뚱한 값이 읽힙니다.
    public static int HeaderSize(PacketId id) =>
        ((ushort)id >= 2404 && (ushort)id <= 2409) ||
        ((ushort)id >= 2500 && (ushort)id <= 2504) ||
        ((ushort)id >= 2509 && (ushort)id <= 2510) ||
        ((ushort)id >= 2600 && (ushort)id <= 2601) ||
        ((ushort)id >= 2707 && (ushort)id <= 2712) ? 8 : 4;
}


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
