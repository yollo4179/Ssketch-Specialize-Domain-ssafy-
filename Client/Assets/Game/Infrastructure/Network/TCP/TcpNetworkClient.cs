using System;
using System.Diagnostics;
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
    private readonly NetworkDebugStream _debug;
    private readonly HeartbeatOptions _heartbeat;

    /// <summary>heartbeat 판정에 쓰는 실제 시간입니다. <c>Time.timeScale</c>과 무관해야 합니다.</summary>
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private double _nextPingSeconds;
    private bool _isPingInFlight;

    /// <summary>백그라운드 연속에서 세우고 <see cref="Pump"/>(메인 스레드)가 읽어 연결을 끊습니다.</summary>
    private volatile bool _heartbeatFailed;
    private NetworkError _heartbeatError;

    /// <summary>이번 연결에서 등록되지 않은 패킷 번호를 몇 번 받았는지입니다(§7).</summary>
    private int _unknownPacketCount;

    /// <summary>이 횟수를 넘기면 프로토콜 불일치로 연결을 끊습니다. 연결마다 초기화됩니다.</summary>
    private const int MaximumUnknownPacketsPerConnection = 64;

    private readonly ConnectionStateMachine _states = new();
    private readonly object _decoderGate = new();
    private int _sequence;
    private bool _disposed;

    internal TcpNetworkClient(INetworkTransport transport, IPacketEncoder encoder,
        IPacketDecoder decoder, IMessageSerializer serializer, IMessageRegistry registry,
        MessageDispatcher dispatcher, MainThreadMessageQueue queue,
        NetworkRequestManager requests, NetworkDebugStream debug,
        HeartbeatOptions heartbeat = null)
    {
        _heartbeat = heartbeat ?? HeartbeatOptions.Disabled;
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _encoder = encoder ?? throw new ArgumentNullException(nameof(encoder));
        _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _publisher = dispatcher;
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));
        _requests = requests ?? throw new ArgumentNullException(nameof(requests));
        _debug = debug ?? throw new ArgumentNullException(nameof(debug));
        _transport.BytesReceived += OnBytesReceived;
        _transport.Closed += OnTransportClosed;
        // 상태 전이 통지는 큐를 거쳐 Pump(메인 스레드)에서 발행한다. 전이한 스레드에서 바로
        // 부르면 ConnectAsync를 백그라운드에서 호출한 경우 핸들러가 백그라운드에서 실행되어,
        // 거기서 Unity API를 만지는 순간 터진다(TCPNetworkStructure.md §10.2).
        // State 속성 자체는 즉시 갱신되므로 ConnectAsync 직후 State를 읽는 코드는 무영향이다.
        _states.Changed += state => _queue.EnqueueControl(new StateChangedEvent(state));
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
        _unknownPacketCount = 0;
        try
        {
            await _transport.ConnectAsync(endpoint.Host, endpoint.Port,
                endpoint.ConnectTimeout, cancellationToken);
            ResetHeartbeat();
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
            _queue.EnqueueControl(new FaultedEvent(error));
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
        => SendPacketAsync(message, NextSequence(), cancellationToken);

    public async Task<TResponse> RequestAsync<TRequest, TResponse>(TRequest request,
        TimeSpan timeout, CancellationToken cancellationToken = default)
        where TRequest : class, INetworkMessage where TResponse : class, INetworkMessage
    {
        EnsureConnected();

        // 서버는 응답 헤더에 요청의 sequence를 그대로 돌려주므로 이 값이 곧 요청 식별자다.
        uint sequence = NextSequence();
        Task<INetworkMessage> pending =
            _requests.Register(sequence, typeof(TResponse), timeout, cancellationToken);
        try
        {
            await SendPacketAsync(request, sequence, cancellationToken);
            return (TResponse)await pending;
        }
        catch (Exception exception)
        {
            _requests.Fail(sequence, exception);
            throw;
        }
    }

    public void Pump(int maxMessagesPerFrame = 200)
    {
        if (maxMessagesPerFrame < 1) throw new ArgumentOutOfRangeException(nameof(maxMessagesPerFrame));

        TickHeartbeat();

        for (int i = 0; i < maxMessagesPerFrame && _queue.TryDequeue(out InboundEvent item); i++)
        {
            if (item is TransportClosedEvent closed) { HandleClosed(closed.Error); continue; }
            if (item is StateChangedEvent stateChanged) { RaiseStateChanged(stateChanged.State); continue; }
            if (item is FaultedEvent faulted) { RaiseFaulted(faulted.Error); continue; }
            if (!(item is MessageReceivedEvent received)) continue;
            try
            {
                PacketEnvelope packet = received.Packet;
                NetworkWireLog.DumpHeader("recv", packet);

                // 서버가 새 패킷을 추가해도 세션을 끊지 않는다. 프레임은 이미 size만큼
                // 소비했으므로 건너뛰어도 스트림 동기는 유지된다.
                if (!_registry.IsRegistered(packet.PacketId))
                {
                    _unknownPacketCount++;
                    if (_unknownPacketCount > MaximumUnknownPacketsPerConnection)
                        throw new ProtocolViolationException(
                            $"Received {_unknownPacketCount} unregistered packets on this connection " +
                            $"(last id {(ushort)packet.PacketId}). Treating it as a protocol mismatch.");

                    _debug.Add(NetworkDebugDirection.Receive, packet.PacketId, packet.Sequence,
                        packet.Payload, null, NetworkDebugRecordStatus.Received,
                        "등록되지 않은 PacketId라 DTO 역직렬화를 건너뛰었습니다.", received.ReceivedAt);
                    UnityEngine.Debug.LogWarning(
                        $"[Network] Unhandled packet id {(ushort)packet.PacketId} " +
                        $"({packet.Payload.Length} byte payload). Skipped.");
                    continue;
                }

                INetworkMessage message;
                try
                {
                    message = _serializer.Deserialize(packet.PacketId, packet.Payload);
                }
                catch (Exception exception)
                {
                    _debug.Add(NetworkDebugDirection.Receive, packet.PacketId, packet.Sequence,
                        packet.Payload, null, NetworkDebugRecordStatus.DeserializationFailed,
                        exception.Message, received.ReceivedAt);
                    throw;
                }

                _debug.Add(NetworkDebugDirection.Receive, packet.PacketId, packet.Sequence,
                    packet.Payload, message, NetworkDebugRecordStatus.Received,
                    timestamp: received.ReceivedAt);

                // sequence가 0이면 Broad 알림, 아니면 요청에 대한 응답이다.
                // 대기 중인 요청이 없는 응답(타임아웃 이후 도착했거나 SendAsync로 보낸
                // 요청의 응답)은 버리지 않고 구독자에게 전달한다 — 버리면
                // SendAsync + Messages.Subscribe<T> 조합이 아무 신호 없이 죽는다.
                if (packet.Sequence != 0 &&
                    _requests.TryComplete(packet.Sequence, message, out Exception error))
                {
                    if (error != null) throw error;
                }
                else
                {
                    // 문서(§9.1)는 "모르는/이미 완료된 요청 ID 응답은 경고 후 폐기"라고 적었지만,
                    // 폐기하면 SendAsync + Messages.Subscribe<T> 조합이 아무 신호 없이 죽는다.
                    // 그래서 폐기 대신 발행하되, 짝을 잃은 응답이라는 사실은 경고로 남긴다.
                    if (packet.Sequence != 0)
                        UnityEngine.Debug.LogWarning(
                            $"[Network] {message.GetType().Name} arrived with sequence " +
                            $"{packet.Sequence} but no request was waiting for it. " +
                            "Publishing to subscribers instead of dropping it.");

                    _publisher.Publish(message);
                }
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

    private async ValueTask SendPacketAsync<TMessage>(TMessage message, uint sequence,
        CancellationToken cancellationToken) where TMessage : class, INetworkMessage
    {
        EnsureConnected();
        PacketId packetId;
        byte[] payload = null;
        byte[] frame;
        try
        {
            packetId = _registry.GetId(message.GetType());
            payload = _serializer.Serialize(message);
            frame = _encoder.Encode(new PacketEnvelope(packetId, payload, sequence));
        }
        catch (Exception exception)
        {
            PacketId failedId;
            try { failedId = _registry.GetId(message.GetType()); }
            catch { failedId = default; }
            _debug.Add(NetworkDebugDirection.Send, failedId, sequence, payload, message,
                NetworkDebugRecordStatus.SerializationFailed, exception.Message);
            throw;
        }
        PacketEnvelope packet = new(packetId, payload, sequence);
        NetworkDebugRecord record = _debug.Add(NetworkDebugDirection.Send, packet.PacketId,
            sequence, payload, message, NetworkDebugRecordStatus.SendPending);
        NetworkWireLog.DumpHeader("send", packet);
        NetworkWireLog.Dump("send", frame);
        try
        {
            await _transport.SendAsync(frame, cancellationToken);
            if (record != null) _debug.UpdateStatus(record.RecordId, NetworkDebugRecordStatus.Sent);
        }
        catch (Exception exception)
        {
            if (record != null) _debug.UpdateStatus(record.RecordId,
                NetworkDebugRecordStatus.SendFailed, exception.Message);
            throw;
        }
    }

    /// <summary>
    /// 요청용 <c>sequence</c>를 발급합니다. 서버가 Broad 알림에 0을 쓰므로 0은 건너뜁니다
    /// (<c>CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md</c> 1절).
    /// </summary>
    private uint NextSequence()
    {
        uint sequence;
        do { sequence = unchecked((uint)Interlocked.Increment(ref _sequence)); }
        while (sequence == 0);
        return sequence;
    }

    private void OnBytesReceived(byte[] bytes)
    {
        try
        {
            NetworkWireLog.Dump("recv", bytes);
            lock (_decoderGate)
            {
                _decoder.Append(bytes);
                while (_decoder.TryRead(out PacketEnvelope packet))
                {
                    if (!_queue.TryEnqueue(new MessageReceivedEvent(packet, DateTimeOffset.Now)))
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

        // 이미 Pump 안이지만 순서를 지키려고 같은 큐를 통과시킨다.
        _queue.EnqueueControl(new FaultedEvent(error));
        _states.TransitionTo(NetworkConnectionState.Disconnected);
    }

    /// <summary>구독자 예외가 Pump 전체를 무너뜨리지 않게 격리합니다. 이 예외를 그대로 두면
    /// Pump의 catch가 "프로토콜 위반"으로 오인해 멀쩡한 연결을 끊습니다.</summary>
    private void RaiseStateChanged(NetworkConnectionState state)
    {
        try { StateChanged?.Invoke(state); }
        catch (Exception exception) { UnityEngine.Debug.LogException(exception); }
    }

    private void RaiseFaulted(NetworkError error)
    {
        try { Faulted?.Invoke(error); }
        catch (Exception exception) { UnityEngine.Debug.LogException(exception); }
    }

    // -- Heartbeat (TCPNetworkStructure.md §11.1) --------------------------

    private void ResetHeartbeat()
    {
        _nextPingSeconds = _clock.Elapsed.TotalSeconds + _heartbeat.Interval.TotalSeconds;
        _isPingInFlight = false;
        _heartbeatFailed = false;
        _heartbeatError = null;
    }

    /// <summary>프레임마다 한 번 호출됩니다. 보낼 때가 되면 Ping을 띄우고, 백그라운드에서
    /// 실패로 표시된 경우 <b>여기서(메인 스레드에서)</b> 연결을 끊습니다.</summary>
    private void TickHeartbeat()
    {
        if (!_heartbeat.IsEnabled) return;

        if (_heartbeatFailed)
        {
            NetworkError error = _heartbeatError ?? new NetworkError(
                NetworkErrorKind.HeartbeatTimeout, "Heartbeat failed.");
            _heartbeatFailed = false;
            _heartbeatError = null;
            HandleClosed(error);
            return;
        }

        if (State != NetworkConnectionState.Connected || _isPingInFlight || _disposed) return;
        if (_clock.Elapsed.TotalSeconds < _nextPingSeconds) return;

        _isPingInFlight = true;

        // Task.Run으로 시작한다. Pump는 메인 스레드에서 불리므로 여기서 그냥 await하면
        // 연속이 Unity SynchronizationContext에 실려, 프레임이 멈춘 동안 heartbeat도 멎는다.
        _ = Task.Run(SendHeartbeatAsync);
    }

    private async Task SendHeartbeatAsync()
    {
        try
        {
            await RequestAsync<Ping, Pong>(new Ping(), _heartbeat.Timeout);
            _nextPingSeconds = _clock.Elapsed.TotalSeconds + _heartbeat.Interval.TotalSeconds;
        }
        catch (Exception exception)
        {
            // 이미 끊긴 뒤의 실패라면 알릴 것이 없다(사용자가 끊은 경우 등).
            if (State != NetworkConnectionState.Connected) return;

            _heartbeatError = new NetworkError(NetworkErrorKind.HeartbeatTimeout,
                $"Heartbeat timed out after {_heartbeat.Timeout.TotalSeconds:0.#}s. " +
                "The server stopped responding.", exception);

            // volatile 쓰기가 마지막이어야 Pump가 error를 먼저 본다.
            _heartbeatFailed = true;
        }
        finally
        {
            _isPingInFlight = false;
        }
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
