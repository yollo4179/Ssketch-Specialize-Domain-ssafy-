using System;
using System.Buffers.Binary;

public sealed class ExamplePayloadCodec : IPayloadCodec<ExamplePayload>
{
    public const int PayloadSize = 12;

    public byte[] Encode(ExamplePayload message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        byte[] payload = new byte[PayloadSize];
        BinaryPrimitives.WriteInt32BigEndian(payload.AsSpan(0, 4), message.UserId);
        BinaryPrimitives.WriteInt64BigEndian(payload.AsSpan(4, 8),
            BitConverter.DoubleToInt64Bits(message.Pos));
        return payload;
    }

    public ExamplePayload Decode(ReadOnlyMemory<byte> payload)
    {
        if (payload.Length != PayloadSize)
            throw new ProtocolViolationException(
                $"ExamplePayload must be exactly {PayloadSize} bytes, but was {payload.Length}.");

        ReadOnlySpan<byte> bytes = payload.Span;
        int userId = BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(0, 4));
        long posBits = BinaryPrimitives.ReadInt64BigEndian(bytes.Slice(4, 8));
        return new ExamplePayload(userId, BitConverter.Int64BitsToDouble(posBits));
    }
}
