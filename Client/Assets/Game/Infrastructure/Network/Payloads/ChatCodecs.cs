using System;

public sealed class ChatRequestCodec : IPayloadCodec<ChatRequest>
{
    public byte[] Encode(ChatRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        byte[] content = PacketWriter.Utf8Bytes(message.Content,
            ChatProtocolLimits.MaximumMessageBytes, nameof(message.Content));
        PacketWriter writer = new PacketWriter(3 + content.Length);
        writer.WriteUInt8((byte)message.Channel);
        writer.WriteUInt16((ushort)content.Length);
        writer.WriteRaw(content);
        return writer.ToArray();
    }

    public ChatRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ChatChannel channel = ReadChannel(ref reader);
        string content = reader.ReadUtf8(reader.ReadUInt16());
        reader.EnsureFullyConsumed(nameof(ChatRequest));
        return new ChatRequest(content, channel);
    }

    internal static ChatChannel ReadChannel(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        if (value > (byte)ChatChannel.System)
            throw new ProtocolViolationException($"Unknown ChatChannel: {value}.");
        return (ChatChannel)value;
    }
}

public sealed class ChatNotificationCodec : IPayloadCodec<ChatNotification>
{
    public byte[] Encode(ChatNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        byte[] content = PacketWriter.Utf8Bytes(message.Content,
            ChatProtocolLimits.MaximumMessageBytes, nameof(message.Content));
        PacketWriter writer = new PacketWriter(11 + content.Length);
        writer.WriteUInt64(message.SenderPlayerId);
        writer.WriteUInt8((byte)message.Channel);
        writer.WriteUInt16((ushort)content.Length);
        writer.WriteRaw(content);
        return writer.ToArray();
    }

    public ChatNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong sender = reader.ReadUInt64();
        ChatChannel channel = ChatRequestCodec.ReadChannel(ref reader);
        string content = reader.ReadUtf8(reader.ReadUInt16());
        reader.EnsureFullyConsumed(nameof(ChatNotification));
        return new ChatNotification(sender, channel, content);
    }
}
