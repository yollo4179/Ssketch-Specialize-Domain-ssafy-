using System;
using System.Threading;
using System.Threading.Tasks;

internal interface INetworkTransport : IAsyncDisposable
{
    bool IsConnected { get; }
    event Action<byte[]> BytesReceived;
    event Action<NetworkError> Closed;
    Task ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken cancellationToken);
    ValueTask SendAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken);
    Task DisconnectAsync(DisconnectReason reason);
}
