public static class ChatProtocolLimits
{
    public const int MaximumMessageBytes = 512;
    public const int MaximumMessageCharacters = 160;
}

public sealed class ChatRequest : INetworkMessage
{
    public ChatRequest(string content, ChatChannel channel = ChatChannel.Room)
    { Content = content ?? string.Empty; Channel = channel; }
    public ChatChannel Channel { get; }
    public string Content { get; }
}

public sealed class ChatNotification : INetworkMessage
{
    public ChatNotification(ulong senderPlayerId, ChatChannel channel, string content)
    { SenderPlayerId = senderPlayerId; Channel = channel; Content = content ?? string.Empty; }
    public ulong SenderPlayerId { get; }
    public ChatChannel Channel { get; }
    public string Content { get; }
}
