using System;

public interface IPayloadCodec<TPayload> where TPayload : class, INetworkMessage
{
    byte[] Encode(TPayload payload);
    TPayload Decode(ReadOnlyMemory<byte> payload);
}
