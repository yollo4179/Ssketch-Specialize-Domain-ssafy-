using System;

/*
 * 서버 주도 TCP heartbeat 패킷입니다. 두 패킷은 payload가 없고,
 * 4-byte TCP header에 sequence 필드가 없으므로 PacketEnvelope.Sequence는 사용하지 않습니다.
 */

/// <summary>S2C. 서버가 TCP 연결의 생존을 확인하기 위해 보냅니다.</summary>
public sealed class HeartbeatRequest : INetworkMessage
{
}

/// <summary>C2S. <see cref="HeartbeatRequest"/>를 수신한 즉시 보내는 빈 payload 응답입니다.</summary>
public sealed class HeartbeatResponse : INetworkMessage
{
}

public sealed class HeartbeatRequestCodec : IPayloadCodec<HeartbeatRequest>
{
    public byte[] Encode(HeartbeatRequest message) => Array.Empty<byte>();

    public HeartbeatRequest Decode(ReadOnlyMemory<byte> payload)
    {
        new PacketReader(payload.Span).EnsureFullyConsumed(nameof(HeartbeatRequest));
        return new HeartbeatRequest();
    }
}

public sealed class HeartbeatResponseCodec : IPayloadCodec<HeartbeatResponse>
{
    public byte[] Encode(HeartbeatResponse message) => Array.Empty<byte>();

    public HeartbeatResponse Decode(ReadOnlyMemory<byte> payload)
    {
        new PacketReader(payload.Span).EnsureFullyConsumed(nameof(HeartbeatResponse));
        return new HeartbeatResponse();
    }
}
