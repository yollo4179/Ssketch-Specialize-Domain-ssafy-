using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 네트워크 통신 기능을 제공합니다.
/// </summary>
public sealed class TcpNetworkClient : INetworkClient
{
    private readonly INetworkTransport _transport;
    private readonly IPacketEncoder _encoder;
    private readonly IPacketDecoder _decoder;
    private readonly IMessageSerializer _serializer;
    private readonly IMessageRegistry _registry;
    private readonly MessageDispatcher _dispatcher;
    private readonly IMessagePublisher _publisher;
    private readonly MainThreadMessageQueue _queue;
    private readonly NetworkRequestManager _requests;
    private readonly ConnectionStateMachine _states = new();
    private readonly object _decoderGate = new();
    private int _sequence;
    private bool _disposed;

    internal TcpNetworkClient(INetworkTransport transport, IPacketEncoder encoder,
        IPacketDecoder decoder, IMessageSerializer serializer, IMessageRegistry registry,
        MessageDispatcher dispatcher, MainThreadMessageQueue queue,
        NetworkRequestManager requests)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));
        _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _publisher = dispatcher;
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));
        _requests = requests ?? throw new ArgumentNullException(nameof(requests));
        _transport.BytesReceived += OnBytesReceived;
        _transport.Closed += OnTransportClosed;
        _states.Changed += state => StateChanged?.Invoke(state);
    }

    public NetworkConnectionState State => _states.State;
    public IMessageDispatcher Messages => _dispatcher;
    public event Action<NetworkConnectionState> StateChanged;
    public event Action<NetworkError> Faulted;

    public async Task ConnectAsync(NetworkEndpoint endpoint, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (endpoint == null) throw new ArgumentNullException(nameof(endpoint));
        if (State != NetworkConnectionState.Disconnected)
            throw new InvalidOperationException($"Cannot connect while state is {State}.");
        _states.TransitionTo(NetworkConnectionState.Connecting);
        _decoder.Reset();
        _queue.Clear();
        try
        {
            await _transport.ConnectAsync(endpoint.Host, endpoint.Port,
                endpoint.ConnectTimeout, cancellationToken);
            _states.TransitionTo(NetworkConnectionState.Connected);
        }
        catch (OperationCanceledException)
        {
            _states.TransitionTo(NetworkConnectionState.Disconnected);
            throw;
        }
        catch (Exception exception)
        {
            NetworkError error = NormalizeConnectError(exception);
            _states.TransitionTo(NetworkConnectionState.Faulted);
            Faulted?.Invoke(error);
            _states.TransitionTo(NetworkConnectionState.Disconnected);
            throw exception is NetworkException ? exception : new NetworkException(error);
        }
    }

    public async Task DisconnectAsync(DisconnectReason reason = DisconnectReason.UserRequested)
    {
        if (State == NetworkConnectionState.Disconnected) return;
        if (State != NetworkConnectionState.Disconnecting)
            _states.TransitionTo(NetworkConnectionState.Disconnecting);
        _requests.FailAll(new NetworkDisconnectedException($"Connection closed: {reason}."));
        await _transport.DisconnectAsync(reason);
        _decoder.Reset();
        _queue.Clear();
        if (State == NetworkConnectionState.Disconnecting)
            _states.TransitionTo(NetworkConnectionState.Disconnected);
    }

    public ValueTask SendAsync<TMessage>(TMessage message,
        CancellationToken cancellationToken = default) where TMessage : class, INetworkMessage
        => SendPacketAsync(message, PacketFlags.None, 0, cancellationToken);

    public async Task<TResponse> RequestAsync<TRequest, TResponse>(TRequest request,
        TimeSpan timeout, CancellationToken cancellationToken = default)
        where TRequest : class, INetworkMessage where TResponse : class, INetworkMessage
    {
        EnsureConnected();
        NetworkRequestManager.PendingRegistration pending =
            _requests.Register(typeof(TResponse), timeout, cancellationToken);
        try
        {
            await SendPacketAsync(request, PacketFlags.None, pending.Id, cancellationToken);
            return (TResponse)await pending.Task;
        }
        catch (Exception exception)
        {
            _requests.Fail(pending.Id, exception);
            throw;
        }
    }

    public void Pump(int maxMessagesPerFrame = 200)
    {
        if (maxMessagesPerFrame < 1) throw new ArgumentOutOfRangeException(nameof(maxMessagesPerFrame));
        for (int i = 0; i < maxMessagesPerFrame && _queue.TryDequeue(out InboundEvent item); i++)
        {
            if (item is TransportClosedEvent closed) { HandleClosed(closed.Error); continue; }
            if (!(item is MessageReceivedEvent received)) continue;
            try
            {
                INetworkMessage message = _serializer.Deserialize(received.Packet.MessageId, received.Packet.Payload);
                if ((received.Packet.Flags & PacketFlags.Response) != 0)
                {
                    if (received.Packet.RequestId == 0)
                        throw new ProtocolViolationException("Response packet has request id 0.");
                    if (!_requests.TryComplete(received.Packet.RequestId, message, out Exception error))
                        continue; // late or already-cancelled response
                    if (error != null) throw error;
                }
                else _publisher.Publish(message);
            }
            catch (Exception exception)
            {
                HandleClosed(exception is NetworkException networkException
                    ? networkException.Error
                    : new NetworkError(NetworkErrorKind.ProtocolViolation, exception.Message, exception));
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _transport.BytesReceived -= OnBytesReceived;
        _transport.Closed -= OnTransportClosed;
        await DisconnectAsync(DisconnectReason.ApplicationQuit);
        await _transport.DisposeAsync();
    }

    private async ValueTask SendPacketAsync<TMessage>(TMessage message, PacketFlags flags,
        uint requestId, CancellationToken cancellationToken) where TMessage : class, INetworkMessage
    {
        EnsureConnected();
        byte[] payload = _serializer.Serialize(message);
        uint sequence = unchecked((uint)Interlocked.Increment(ref _sequence));
        PacketEnvelope packet = new(flags, _registry.GetId(message.GetType()), payload, requestId, sequence);
        await _transport.SendAsync(_encoder.Encode(packet), cancellationToken);
    }

    private void OnBytesReceived(byte[] bytes)
    {
        try
        {
            lock (_decoderGate)
            {
                _decoder.Append(bytes);
                while (_decoder.TryRead(out PacketEnvelope packet))
                {
                    if (!_queue.TryEnqueue(new MessageReceivedEvent(packet)))
                        throw new ProtocolViolationException("Main-thread network queue overflow.");
                }
            }
        }
        catch (Exception exception)
        {
            NetworkError error = exception is NetworkException networkException
                ? networkException.Error
                : new NetworkError(NetworkErrorKind.ProtocolViolation, exception.Message, exception);
            _queue.TryEnqueue(new TransportClosedEvent(error));
            _ = _transport.DisconnectAsync(DisconnectReason.ProtocolViolation);
        }
    }

    private void OnTransportClosed(NetworkError error) => _queue.TryEnqueue(new TransportClosedEvent(error));

    private void HandleClosed(NetworkError error)
    {
        if (State == NetworkConnectionState.Disconnected || State == NetworkConnectionState.Disconnecting) return;
        _requests.FailAll(new NetworkDisconnectedException(error.Message));
        _states.TransitionTo(NetworkConnectionState.Faulted);
        Faulted?.Invoke(error);
        _states.TransitionTo(NetworkConnectionState.Disconnected);
    }

    private void EnsureConnected()
    {
        ThrowIfDisposed();
        if (State != NetworkConnectionState.Connected || !_transport.IsConnected)
            throw new NetworkDisconnectedException("Network client is not connected.");
    }
    private void ThrowIfDisposed() { if (_disposed) throw new ObjectDisposedException(nameof(TcpNetworkClient)); }
    private static NetworkError NormalizeConnectError(Exception exception)
    {
        if (exception is NetworkException networkException) return networkException.Error;
        if (exception is SocketException socket && socket.SocketErrorCode == SocketError.ConnectionRefused)
            return new NetworkError(NetworkErrorKind.ConnectionRefused, "Connection was refused.", exception);
        if (exception is SocketException)
            return new NetworkError(NetworkErrorKind.DnsFailure, "Unable to resolve or connect to host.", exception);
        return new NetworkError(NetworkErrorKind.ReceiveFailure, "Connection failed.", exception);
    }
}
