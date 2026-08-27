using System;
using System.Threading;
using System.Threading.Tasks;

public interface INetworkClient : IAsyncDisposable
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
    Task<TResponse> RequestAsync<TRequest, TResponse>(TRequest request,
        TimeSpan timeout, CancellationToken cancellationToken = default)
        where TRequest : class, INetworkMessage
        where TResponse : class, INetworkMessage;
    void Pump(int maxMessagesPerFrame = 200);
}
