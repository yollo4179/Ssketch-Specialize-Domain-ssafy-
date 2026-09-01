using System;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 연결된 UDP 소켓을 통해 메시지를 송수신하는 클라이언트 계약입니다.
/// Connect는 원격 피어를 고정할 뿐, TCP와 같은 handshake나 전달 보장을 의미하지 않습니다.
/// </summary>
public interface IUdpNetworkClient : IAsyncDisposable
{
    NetworkConnectionState State { get; }
    IMessageDispatcher Messages { get; }
    event Action<NetworkConnectionState> StateChanged;
    event Action<NetworkError> Faulted;

    Task ConnectAsync(NetworkEndpoint endpoint,
        CancellationToken cancellationToken = default);
    Task DisconnectAsync(
        DisconnectReason reason = DisconnectReason.UserRequested);
    ValueTask SendAsync<TMessage>(TMessage message,
        CancellationToken cancellationToken = default)
        where TMessage : class, INetworkMessage;
    void Pump(int maxMessagesPerFrame = 200);
}
