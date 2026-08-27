using System;

[Flags]
public enum PacketFlags : ushort
{
    None = 0,
    Response = 1 << 0,
    Error = 1 << 1,
    Compressed = 1 << 2,
}

public enum MessageId : uint
{
    C2S_ExamplePayload = 1,
}

public readonly struct PacketHeader
{
    public const uint ExpectedMagic = 0x4C495249;
    public const ushort CurrentVersion = 1;
    public const int Size = 24;

    public PacketHeader(PacketFlags flags, MessageId messageId,
        uint payloadLength, uint requestId, uint sequence)
    {
        Flags = flags;
        MessageId = messageId;
        PayloadLength = payloadLength;
        RequestId = requestId;
        Sequence = sequence;
    }

    public PacketFlags Flags { get; }
    public MessageId MessageId { get; }
    public uint PayloadLength { get; }
    public uint RequestId { get; }
    public uint Sequence { get; }
}

public sealed class PacketEnvelope
{
    public PacketEnvelope(PacketFlags flags, MessageId messageId,
        byte[] payload, uint requestId = 0, uint sequence = 0)
    {
        Flags = flags;
        MessageId = messageId;
        Payload = payload ?? Array.Empty<byte>();
        RequestId = requestId;
        Sequence = sequence;
    }

    public PacketFlags Flags { get; }
    public MessageId MessageId { get; }
    public byte[] Payload { get; }
    public uint RequestId { get; }
    public uint Sequence { get; }
}

public sealed class NetworkLimits
{
    public static readonly NetworkLimits Default = new NetworkLimits(1024 * 1024, 2 * 1024 * 1024);

    public NetworkLimits(int maxPayloadSize, int maxBufferedBytes)
    {
        if (maxPayloadSize < 0) throw new ArgumentOutOfRangeException(nameof(maxPayloadSize));
        if (maxBufferedBytes < PacketHeader.Size + maxPayloadSize)
            throw new ArgumentOutOfRangeException(nameof(maxBufferedBytes));
        MaxPayloadSize = maxPayloadSize;
        MaxBufferedBytes = maxBufferedBytes;
    }

    public int MaxPayloadSize { get; }
    public int MaxBufferedBytes { get; }
}
