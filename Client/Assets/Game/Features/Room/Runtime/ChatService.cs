using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public interface IChatService : IDisposable
{
    event Action<RoomChatMessage> MessageReceived;
    Task SendRoomMessageAsync(string content, CancellationToken cancellationToken = default);
}

public sealed class RoomChatMessage
{
    public RoomChatMessage(ulong senderPlayerId, string content)
    { SenderPlayerId = senderPlayerId; Content = content ?? string.Empty; }
    public ulong SenderPlayerId { get; }
    public string Content { get; }
}

public sealed class ChatService : IChatService
{
    private readonly INetworkClient _network;
    private readonly IDisposable _subscription;
    private bool _disposed;

    public ChatService(INetworkClient network)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _subscription = network.Messages.Subscribe<ChatNotification>(OnNotification);
    }

    public event Action<RoomChatMessage> MessageReceived;

    private static void ValidateRoomMessage(string content)
    {
        if (string.IsNullOrEmpty(content) || content.Length > ChatProtocolLimits.MaximumMessageCharacters)
            throw new ArgumentException("Message must contain 1 to 160 characters.", nameof(content));
        bool visible = false;
        for (int i = 0; i < content.Length; i++)
        {
            char character = content[i];
            if (character < ' ' && character != '\t')
                throw new ArgumentException("Message contains an unsupported control character.", nameof(content));
            if (character != ' ' && character != '\t') visible = true;
        }
        if (!visible) throw new ArgumentException("Message must contain a visible character.", nameof(content));
        if (Encoding.UTF8.GetByteCount(content) > ChatProtocolLimits.MaximumMessageBytes)
            throw new ArgumentException("Message exceeds 512 UTF-8 bytes.", nameof(content));
    }

    public async Task SendRoomMessageAsync(string content, CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ChatService));
        ValidateRoomMessage(content);
        await _network.SendAsync(new ChatRequest(content, ChatChannel.Room), cancellationToken);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _subscription.Dispose();
        MessageReceived = null;
    }

    private void OnNotification(ChatNotification notification)
    {
        if (_disposed || notification.Channel != ChatChannel.Room) return;
        MessageReceived?.Invoke(new RoomChatMessage(notification.SenderPlayerId, notification.Content));
    }
}
