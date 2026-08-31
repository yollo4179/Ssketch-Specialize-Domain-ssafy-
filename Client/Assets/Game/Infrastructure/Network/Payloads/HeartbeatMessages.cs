using System;

/*
 * 연결 유지 확인용 패킷입니다(PACKET_SPEC.md §4, 연결 관리 대역 1~99).
 *
 * 둘 다 payload가 없습니다. 살아 있는지만 확인하면 되고, 필드를 늘리면 서버와 합의할 것이
 * 늘어납니다. RTT 측정이 필요해지면 그때 별도 패킷으로 추가합니다.
 *
 * Ping은 일반 요청과 같이 1 이상의 sequence로 나가고, 서버는 Pong에 같은 sequence를 실어
 * 돌려줍니다. 그래야 클라이언트의 RequestAsync가 응답을 짝지어 timeout까지 처리할 수 있습니다.
 */

/// <summary>C2S. 서버가 살아 있는지 확인합니다.</summary>
public sealed class Ping : INetworkMessage
{
}

/// <summary>S2C. <see cref="Ping"/>에 대한 응답이며 같은 sequence를 돌려줍니다.</summary>
public sealed class Pong : INetworkMessage
{
}

public sealed class PingCodec : IPayloadCodec<Ping>
{
    public byte[] Encode(Ping message) => Array.Empty<byte>();

    public Ping Decode(ReadOnlyMemory<byte> payload)
    {
        new PacketReader(payload.Span).EnsureFullyConsumed(nameof(Ping));
        return new Ping();
    }
}

public sealed class PongCodec : IPayloadCodec<Pong>
{
    public byte[] Encode(Pong message) => Array.Empty<byte>();

    public Pong Decode(ReadOnlyMemory<byte> payload)
    {
        new PacketReader(payload.Span).EnsureFullyConsumed(nameof(Pong));
        return new Pong();
    }
}
