using System;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// TCP 모듈과 동일한 codec, registry, dispatcher, main-thread pump를 사용하는 UDP 클라이언트입니다.
/// UDP에는 전달·순서·중복 방지 보장이 없습니다.
/// </summary>
public sealed class UdpNetworkClient : IUdpNetworkClient
{
    private readonly NetworkMessagePipeline _pipeline;

    internal UdpNetworkClient(NetworkMessagePipeline pipeline) =>
        _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));

    public NetworkConnectionState State => _pipeline.State;
    public IMessageDispatcher Messages => _pipeline.Messages;
    public event Action<NetworkConnectionState> StateChanged
    {
        add => _pipeline.StateChanged += value;
        remove => _pipeline.StateChanged -= value;
    }
    public event Action<NetworkError> Faulted
    {
        add => _pipeline.Faulted += value;
        remove => _pipeline.Faulted -= value;
    }

    public Task ConnectAsync(NetworkEndpoint endpoint, CancellationToken cancellationToken = default) =>
        _pipeline.ConnectAsync(endpoint, cancellationToken);

    public Task DisconnectAsync(DisconnectReason reason = DisconnectReason.UserRequested) =>
        _pipeline.DisconnectAsync(reason);

    public ValueTask SendAsync<TMessage>(TMessage message,
        CancellationToken cancellationToken = default) where TMessage : class, INetworkMessage =>
        _pipeline.SendAsync(message, cancellationToken);

    public PlayerInputBatchPumpResult PumpPlayerInputBatches(int maxBatchesPerTick = 64) =>
        _pipeline.PumpPlayerInputBatches(maxBatchesPerTick);

    public void Pump(int maxMessagesPerFrame = 200) => _pipeline.Pump(maxMessagesPerFrame);
    public ValueTask DisposeAsync() => _pipeline.DisposeAsync();
}
