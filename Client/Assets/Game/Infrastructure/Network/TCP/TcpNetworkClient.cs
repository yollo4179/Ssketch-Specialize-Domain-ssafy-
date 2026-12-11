using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;

/// <summary>
/// 전송 방식과 무관한 메시지 파이프라인입니다.
/// framing, 직렬화, registry 검사, main-thread dispatch와 debug 기록을 한곳에서 처리합니다.
/// TCP/UDP 공개 클라이언트는 이 객체를 합성해 각자의 API와 수명주기 정책을 노출합니다.
/// </summary>
internal sealed class NetworkMessagePipeline : INetworkClient
{
    /// <summary>2001 전용 큐 Pump 호출 전체의 실행 구간을 나타내는 상태입니다.</summary>
    private static readonly ProfilerMarker PlayerInputPumpProfilerMarker =
        new ProfilerMarker("Network.PlayerInputBatch.Pump");
    /// <summary>2001 전용 큐에서 수신 이벤트를 꺼내는 구간을 나타내는 상태입니다.</summary>
    private static readonly ProfilerMarker PlayerInputDequeueProfilerMarker =
        new ProfilerMarker("Network.PlayerInputBatch.Dequeue");
    /// <summary>2001 패킷 본문을 입력 batch 객체로 역직렬화하는 구간을 나타내는 상태입니다.</summary>
    private static readonly ProfilerMarker PlayerInputDeserializeProfilerMarker =
        new ProfilerMarker("Network.PlayerInputBatch.Deserialize");
    /// <summary>2001 wire/debug 진단을 기록하는 구간을 나타내는 상태입니다.</summary>
    private static readonly ProfilerMarker PlayerInputDiagnosticsProfilerMarker =
        new ProfilerMarker("Network.PlayerInputBatch.Diagnostics");
    /// <summary>2001 구독자 발행과 그 아래 입력 삽입 처리를 포함하는 구간을 나타내는 상태입니다.</summary>
    private static readonly ProfilerMarker PlayerInputPublishProfilerMarker =
        new ProfilerMarker("Network.PlayerInputBatch.Publish");

    private readonly INetworkTransport _transport;
    private readonly IPacketEncoder _encoder;
    private readonly IPacketDecoder _decoder;
    private readonly IMessageSerializer _serializer;
    private readonly IMessageRegistry _registry;
    private readonly MessageDispatcher _dispatcher;
    private readonly IMessagePublisher _publisher;
    private readonly MainThreadMessageQueue _queue;
    /// <summary>
    /// 2001 게스트 입력만 보관해 권위 FixedUpdate의 Resolve 직전에 전달하는 전용 큐입니다.
    /// 일반 UDP Pump와 같은 이벤트를 공유하지 않아 pre-tick에서 월드 메시지를 실행하지 않습니다.
    /// </summary>
    private readonly MainThreadMessageQueue _playerInputQueue = new(1024);
    private readonly NetworkRequestManager _requests;
    private readonly NetworkDebugStream _debug;
    private readonly NetworkDebugTransport _debugTransport;
    private readonly NetworkMessageTransport _messageTransport;

    /// <summary>이번 연결에서 등록되지 않은 패킷 번호를 몇 번 받았는지입니다(§7).</summary>
    private int _unknownPacketCount;

    /// <summary>이 횟수를 넘기면 프로토콜 불일치로 연결을 끊습니다. 연결마다 초기화됩니다.</summary>
    private const int MaximumUnknownPacketsPerConnection = 64;

    private readonly ConnectionStateMachine _states = new();
    private readonly object _decoderGate = new();
    private Action<byte[]> _bytesReceivedHandler;
    private Action<NetworkError> _closedHandler;
    private long _generation;
    private int _sequence;
    private bool _disposed;
    private UdpSnapshotPumpDiagnostics _udpSnapshotPumpDiagnostics;

    internal NetworkMessagePipeline(INetworkTransport transport, IPacketEncoder encoder,
        IPacketDecoder decoder, IMessageSerializer serializer, IMessageRegistry registry,
        MessageDispatcher dispatcher, MainThreadMessageQueue queue,
        NetworkRequestManager requests, NetworkDebugStream debug,
        NetworkDebugTransport debugTransport = NetworkDebugTransport.Tcp,
        NetworkMessageTransport messageTransport = NetworkMessageTransport.Tcp)
    {
        _debugTransport = debugTransport;
        if (messageTransport != NetworkMessageTransport.Tcp &&
            messageTransport != NetworkMessageTransport.Udp)
            throw new ArgumentOutOfRangeException(nameof(messageTransport),
                "A client must use exactly one transport.");
        _messageTransport = messageTransport;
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
        // 상태 전이 통지는 큐를 거쳐 Pump(메인 스레드)에서 발행한다. 전이한 스레드에서 바로
        // 부르면 ConnectAsync를 백그라운드에서 호출한 경우 핸들러가 백그라운드에서 실행되어,
        // 거기서 Unity API를 만지는 순간 터진다(TCPNetworkStructure.md §10.2).
        // State 속성 자체는 즉시 갱신되므로 ConnectAsync 직후 State를 읽는 코드는 무영향이다.
        _states.Changed += state =>
            _queue.EnqueueControl(new StateChangedEvent(Volatile.Read(ref _generation), state));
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
        long generation = Interlocked.Increment(ref _generation);
        AttachTransportCallbacks(generation);
        _states.TransitionTo(NetworkConnectionState.Connecting);
        _decoder.Reset();
        _queue.Clear();
        _playerInputQueue.Clear();
        _unknownPacketCount = 0;
        _udpSnapshotPumpDiagnostics = null;
        try
        {
            await _transport.ConnectAsync(endpoint.Host, endpoint.Port,
                endpoint.ConnectTimeout, cancellationToken);
            _states.TransitionTo(NetworkConnectionState.Connected);
        }
        catch (OperationCanceledException)
        {
            DetachTransportCallbacks();
            _states.TransitionTo(NetworkConnectionState.Disconnected);
            throw;
        }
        catch (Exception exception)
        {
            NetworkError error = NormalizeConnectError(exception);
            _states.TransitionTo(NetworkConnectionState.Faulted);
            _queue.EnqueueControl(new FaultedEvent(generation, error));
            _states.TransitionTo(NetworkConnectionState.Disconnected);
            DetachTransportCallbacks();
            throw exception is NetworkException ? exception : new NetworkException(error);
        }
    }

    public async Task DisconnectAsync(DisconnectReason reason = DisconnectReason.UserRequested)
    {
        // 원격 종료를 먼저 Pump하면 논리 상태는 Disconnected가 되지만 transport의
        // TcpClient 정리가 아직 수행되지 않았을 수 있습니다. 이 상태에서 조기 반환하면
        // 다음 Connect가 "Transport is already active"로 실패합니다. 논리 상태와 무관하게
        // transport 정리는 항상 끝냅니다.
        if (State != NetworkConnectionState.Disconnected &&
            State != NetworkConnectionState.Disconnecting)
            _states.TransitionTo(NetworkConnectionState.Disconnecting);
        _requests.FailAll(new NetworkDisconnectedException($"Connection closed: {reason}."));
        await _transport.DisconnectAsync(reason);
        DetachTransportCallbacks();
        _decoder.Reset();
        _queue.Clear();
        _playerInputQueue.Clear();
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

        // sequence는 로컬 진단용이다. 실제 4-byte TCP wire에는 기록되지 않는다.
        uint sequence = NextSequence();
        Task<INetworkMessage> pending =
            _requests.Register(typeof(TResponse), timeout, cancellationToken);
        try
        {
            await SendPacketAsync(request, sequence, cancellationToken);
            return (TResponse)await pending;
        }
        catch (Exception exception)
        {
            _requests.Fail(typeof(TResponse), exception);
            throw;
        }
    }

    public void Pump(int maxMessagesPerFrame = 200)
    {
        if (maxMessagesPerFrame < 1) throw new ArgumentOutOfRangeException(nameof(maxMessagesPerFrame));

        bool observeSnapshotPump =
            Debug.isDebugBuild && _messageTransport == NetworkMessageTransport.Udp;
        float pumpedAtSeconds = observeSnapshotPump ? Time.unscaledTime : 0f;
        DateTimeOffset pumpedAt = observeSnapshotPump ? DateTimeOffset.Now : default;
        int pumpedAtFrame = observeSnapshotPump ? Time.frameCount : 0;
        int queueDepthAtStart = observeSnapshotPump
            ? _queue.Count + _playerInputQueue.Count
            : 0;
        int snapshotPacketsThisPump = 0;
        if (observeSnapshotPump && _udpSnapshotPumpDiagnostics == null)
        {
            _udpSnapshotPumpDiagnostics =
                new UdpSnapshotPumpDiagnostics(pumpedAtSeconds, pumpedAtFrame);
        }

        // Update Pump도 전용 입력 큐를 먼저 비웁니다. 호스트 pre-tick이 비활성인 로비나
        // 게스트에서도 메시지가 영구 대기하지 않으며, 한 이벤트를 두 경로가 중복 처리하지 않습니다.
        PumpPlayerInputBatchesCore(
            maxMessagesPerFrame,
            out int inputEventsDequeued);

        int remainingBudget = Math.Max(0, maxMessagesPerFrame - inputEventsDequeued);
        for (int i = 0; i < remainingBudget && _queue.TryDequeue(out InboundEvent item); i++)
        {
            if (item.Generation != Volatile.Read(ref _generation)) continue;
            if (item is TransportClosedEvent closed) { HandleClosed(closed.Error); continue; }
            if (item is StateChangedEvent stateChanged) { RaiseStateChanged(stateChanged.State); continue; }
            if (item is FaultedEvent faulted) { RaiseFaulted(faulted.Error); continue; }
            if (!(item is MessageReceivedEvent received)) continue;
            try
            {
                DispatchReceivedMessage(
                    received,
                    observeSnapshotPump,
                    pumpedAt,
                    pumpedAtSeconds,
                    ref snapshotPacketsThisPump);
            }
            catch (Exception exception)
            {
                HandleInboundException(exception);
            }
        }

        if (observeSnapshotPump)
        {
            _udpSnapshotPumpDiagnostics.ObservePump(
                snapshotPacketsThisPump,
                queueDepthAtStart,
                Time.unscaledDeltaTime * 1000f);
            if (_udpSnapshotPumpDiagnostics.TryFlush(
                    pumpedAtSeconds,
                    pumpedAtFrame,
                    out UdpSnapshotPumpMetrics metrics))
            {
                LogPrinter.LogNoStacktrace(
                    LogTag.RubberBanding,
                    metrics.ToLogLine(
                        pumpedAtSeconds,
                        pumpedAtFrame,
                        Application.isFocused));
            }
        }
    }

    public PlayerInputBatchPumpResult PumpPlayerInputBatches(int maxBatchesPerTick = 64)
    {
        if (maxBatchesPerTick < 1)
            throw new ArgumentOutOfRangeException(nameof(maxBatchesPerTick));

        // 2001은 UDP 전용입니다. TCP 파이프라인에서는 항상 빈 결과를 반환합니다.
        if (_messageTransport != NetworkMessageTransport.Udp)
            return default;

        return PumpPlayerInputBatchesCore(maxBatchesPerTick, out _);
    }

    private PlayerInputBatchPumpResult PumpPlayerInputBatchesCore(
        int maxBatches,
        out int dequeuedEvents)
    {
        using ProfilerMarker.AutoScope pumpScope = PlayerInputPumpProfilerMarker.Auto();
        long pumpStartedTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        dequeuedEvents = 0;
        int processedBatches = 0;
        double maximumQueueWaitMilliseconds = 0d;

        while (dequeuedEvents < maxBatches)
        {
            InboundEvent item;
            using (PlayerInputDequeueProfilerMarker.Auto())
            {
                if (!_playerInputQueue.TryDequeue(out item)) break;
            }

            dequeuedEvents++;
            if (item.Generation != Volatile.Read(ref _generation)) continue;
            if (!(item is MessageReceivedEvent received)) continue;

            maximumQueueWaitMilliseconds = Math.Max(
                maximumQueueWaitMilliseconds,
                ElapsedMilliseconds(received.ReceivedTimestamp));
            try
            {
                int ignoredSnapshotCount = 0;
                DispatchReceivedMessage(
                    received,
                    observeSnapshotPump: false,
                    default,
                    0f,
                    ref ignoredSnapshotCount);
                processedBatches++;
            }
            catch (Exception exception)
            {
                HandleInboundException(exception);
            }
        }

        double oldestRemainingQueueWaitMilliseconds = 0d;
        if (_playerInputQueue.TryPeek(out InboundEvent oldest) &&
            oldest is MessageReceivedEvent oldestReceived)
        {
            oldestRemainingQueueWaitMilliseconds =
                ElapsedMilliseconds(oldestReceived.ReceivedTimestamp);
        }

        double pumpElapsedMilliseconds =
            ElapsedMilliseconds(pumpStartedTimestamp);
        int remainingBatches = _playerInputQueue.Count;
        bool budgetExhausted =
            dequeuedEvents >= maxBatches && remainingBatches > 0;

        return new PlayerInputBatchPumpResult(
            processedBatches,
            remainingBatches,
            maximumQueueWaitMilliseconds,
            oldestRemainingQueueWaitMilliseconds,
            pumpElapsedMilliseconds,
            budgetExhausted);
    }

    private void DispatchReceivedMessage(
        MessageReceivedEvent received,
        bool observeSnapshotPump,
        DateTimeOffset pumpedAt,
        float pumpedAtSeconds,
        ref int snapshotPacketsThisPump)
    {
        PacketEnvelope packet = received.Packet;
        bool isPlayerInputBatch =
            packet.PacketId == PacketId.PlayerInputBatchNotification;
        if (isPlayerInputBatch)
        {
            using (PlayerInputDiagnosticsProfilerMarker.Auto())
                NetworkWireLog.DumpHeader("recv", packet);
        }
        else
        {
            NetworkWireLog.DumpHeader("recv", packet);
        }

        if (observeSnapshotPump &&
            packet.PacketId == PacketId.WorldSnapshotNotification)
        {
            _udpSnapshotPumpDiagnostics.ObserveSnapshot(
                received.ReceivedAt,
                pumpedAt,
                pumpedAtSeconds);
            snapshotPacketsThisPump++;
        }

        // 서버가 새 패킷을 추가해도 세션을 끊지 않는다. 프레임은 이미 size만큼
        // 소비했으므로 건너뛰어도 스트림 동기는 유지된다.
        if (!_registry.IsRegistered(packet.PacketId))
        {
            _unknownPacketCount++;
            if (_unknownPacketCount > MaximumUnknownPacketsPerConnection)
                throw new ProtocolViolationException(
                    $"Received {_unknownPacketCount} unregistered packets on this connection " +
                    $"(last id {(ushort)packet.PacketId}). Treating it as a protocol mismatch.");

            _debug.Add(NetworkDebugDirection.Receive, _debugTransport, packet.PacketId, packet.Sequence,
                packet.Payload, null, NetworkDebugRecordStatus.Received,
                "등록되지 않은 PacketId라 DTO 역직렬화를 건너뛰었습니다.", received.ReceivedAt);
            LogPrinter.LogWarning(
                $"[Network] Unhandled packet id {(ushort)packet.PacketId} " +
                $"({packet.Payload.Length} byte payload). Skipped.");
            return;
        }

        if (!_registry.IsAllowed(packet.PacketId, _messageTransport))
            throw new ProtocolViolationException(
                $"Packet {packet.PacketId} is not allowed over {_messageTransport}.");

        INetworkMessage message;
        try
        {
            if (isPlayerInputBatch)
            {
                using (PlayerInputDeserializeProfilerMarker.Auto())
                    message = _serializer.Deserialize(packet.PacketId, packet.Payload);
            }
            else
            {
                message = _serializer.Deserialize(packet.PacketId, packet.Payload);
            }
        }
        catch (Exception exception)
        {
            if (isPlayerInputBatch)
                InputPathTrace.Batch("decodeFailed", packet.Sequence, default, 0);
            _debug.Add(NetworkDebugDirection.Receive, _debugTransport, packet.PacketId, packet.Sequence,
                packet.Payload, null, NetworkDebugRecordStatus.DeserializationFailed,
                exception.Message, received.ReceivedAt);
            throw;
        }

        if (message is PlayerInputBatchNotification inputBatch)
        {
            inputBatch.MarkInboundTiming(
                received.ReceivedTimestamp,
                System.Diagnostics.Stopwatch.GetTimestamp());
            InputPathTrace.Batch(
                "decoded", packet.Sequence, inputBatch.World, inputBatch.ActorEntityIdentifier, inputBatch.Commands);
        }

        if (isPlayerInputBatch)
        {
            using (PlayerInputDiagnosticsProfilerMarker.Auto())
            {
                _debug.Add(NetworkDebugDirection.Receive, _debugTransport, packet.PacketId, packet.Sequence,
                    packet.Payload, message, NetworkDebugRecordStatus.Received,
                    timestamp: received.ReceivedAt);
            }
        }
        else
        {
            _debug.Add(NetworkDebugDirection.Receive, _debugTransport, packet.PacketId, packet.Sequence,
                packet.Payload, message, NetworkDebugRecordStatus.Received,
                timestamp: received.ReceivedAt);
        }

        // 4-byte TCP 헤더에는 sequence가 없으므로 DTO 타입으로 대기 요청을 찾는다.
        // 대기 요청이 없으면 서버 push 또는 SendAsync 응답으로 보고 구독자에게 전달한다.
        if (!_requests.TryComplete(message))
        {
            if (isPlayerInputBatch)
            {
                // Publish는 Bridge의 검증·SubmitInput·진단을 포함하는 상위 구간을 나타내는 상태입니다.
                using (PlayerInputPublishProfilerMarker.Auto())
                    _publisher.Publish(message);
            }
            else
            {
                _publisher.Publish(message);
            }
        }
    }

    private void HandleInboundException(Exception exception)
    {
        HandleClosed(exception is NetworkException networkException
            ? networkException.Error
            : new NetworkError(NetworkErrorKind.ProtocolViolation, exception.Message, exception));
    }

    private static double ElapsedMilliseconds(long startedTimestamp)
    {
        if (startedTimestamp <= 0) return 0d;
        long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - startedTimestamp;
        return elapsed * 1000d / System.Diagnostics.Stopwatch.Frequency;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        DetachTransportCallbacks();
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
            if (!_registry.IsAllowed(message.GetType(), _messageTransport))
                throw new ProtocolViolationException(
                    $"Message {message.GetType().Name} is not allowed over {_messageTransport}.");
            payload = _serializer.Serialize(message);
            frame = _encoder.Encode(new PacketEnvelope(packetId, payload, sequence));
        }
        catch (Exception exception)
        {
            PacketId failedId;
            try { failedId = _registry.GetId(message.GetType()); }
            catch { failedId = default; }
            _debug.Add(NetworkDebugDirection.Send, _debugTransport, failedId, sequence, payload, message,
                NetworkDebugRecordStatus.SerializationFailed, exception.Message);
            throw;
        }
        PacketEnvelope packet = new(packetId, payload, sequence);
        NetworkDebugRecord record = _debug.Add(NetworkDebugDirection.Send, _debugTransport, packet.PacketId,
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

    private void OnBytesReceived(long generation, byte[] bytes)
    {
        if (generation != Volatile.Read(ref _generation)) return;
        try
        {
            NetworkWireLog.Dump("recv", bytes);
            lock (_decoderGate)
            {
                // generation 확인 뒤 lock을 기다리는 동안 재연결될 수 있다. 오래된 바이트를
                // 새 연결의 decoder에 섞지 않도록 append 직전에 다시 확인한다.
                if (generation != Volatile.Read(ref _generation)) return;
                _decoder.Append(bytes);
                while (_decoder.TryRead(out PacketEnvelope packet))
                {
                    if (_messageTransport == NetworkMessageTransport.Tcp &&
                        packet.PacketId == PacketId.HeartbeatRequest)
                    {
                        HandleHeartbeatRequest(generation, packet, DateTimeOffset.Now);
                        continue;
                    }

                    DateTimeOffset receivedAt = DateTimeOffset.Now;
                    long receivedTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
                    MainThreadMessageQueue targetQueue =
                        _messageTransport == NetworkMessageTransport.Udp &&
                        packet.PacketId == PacketId.PlayerInputBatchNotification
                            ? _playerInputQueue
                            : _queue;

                    // 2001만 전용 큐로 분리하는 과정입니다. 소켓 스레드에서는 역직렬화나
                    // 게임 로직을 실행하지 않고, 권위 pre-tick이 같은 이벤트를 가져갑니다.
                    if (!targetQueue.TryEnqueue(new MessageReceivedEvent(
                            generation,
                            packet,
                            receivedAt,
                            receivedTimestamp)))
                        throw new ProtocolViolationException("Main-thread network queue overflow.");
                }
            }
        }
        catch (Exception exception)
        {
            // 오래된 callback의 실패가 새 transport 연결을 끊어서는 안 된다.
            if (generation != Volatile.Read(ref _generation)) return;
            NetworkError error = exception is NetworkException networkException
                ? networkException.Error
                : new NetworkError(NetworkErrorKind.ProtocolViolation, exception.Message, exception);
            // 데이터 큐가 가득 찬 바로 그 상황에도 종료 통지는 반드시 살아남아야 한다.
            _queue.EnqueueControl(new TransportClosedEvent(generation, error));
            _ = _transport.DisconnectAsync(DisconnectReason.ProtocolViolation);
        }
    }

    /// <summary>
    /// Handles heartbeat as transport control traffic. Keeping this on the receive path means a
    /// paused Unity main thread and a full gameplay queue cannot delay or discard the response.
    /// </summary>
    private void HandleHeartbeatRequest(long generation, PacketEnvelope packet, DateTimeOffset receivedAt)
    {
        if (packet.Payload.Length != 0)
            throw new ProtocolViolationException("HeartbeatRequest payload must be empty.");
        if (!_registry.IsRegistered(packet.PacketId) ||
            !_registry.IsAllowed(packet.PacketId, NetworkMessageTransport.Tcp))
            throw new ProtocolViolationException("HeartbeatRequest is not registered for TCP.");

        INetworkMessage request = _serializer.Deserialize(packet.PacketId, packet.Payload);
        _debug.Add(NetworkDebugDirection.Receive, _debugTransport, packet.PacketId, 0u,
            packet.Payload, request, NetworkDebugRecordStatus.Received, timestamp: receivedAt);
        _ = SendHeartbeatResponseAsync(generation);
    }

    private async Task SendHeartbeatResponseAsync(long generation)
    {
        HeartbeatResponse response = new HeartbeatResponse();
        byte[] payload = null;
        NetworkDebugRecord record = null;
        try
        {
            if (generation != Volatile.Read(ref _generation) ||
                !_transport.IsConnected || _disposed)
                return;

            payload = _serializer.Serialize(response);
            PacketEnvelope packet = new PacketEnvelope(PacketId.HeartbeatResponse, payload, 0u);
            byte[] frame = _encoder.Encode(packet);
            record = _debug.Add(NetworkDebugDirection.Send, _debugTransport, packet.PacketId,
                0u, payload, response, NetworkDebugRecordStatus.SendPending);
            NetworkWireLog.DumpHeader("send", packet);
            NetworkWireLog.Dump("send", frame);

            await _transport.SendAsync(frame, CancellationToken.None);
            if (record != null)
                _debug.UpdateStatus(record.RecordId, NetworkDebugRecordStatus.Sent);
        }
        catch (Exception exception)
        {
            if (record != null)
                _debug.UpdateStatus(record.RecordId,
                    NetworkDebugRecordStatus.SendFailed, exception.Message);
            if (generation != Volatile.Read(ref _generation) ||
                !_transport.IsConnected || _disposed)
                return;

            NetworkError error = exception is NetworkException networkException
                ? networkException.Error
                : new NetworkError(NetworkErrorKind.SendFailure,
                    "Failed to send HeartbeatResponse.", exception);
            _queue.EnqueueControl(new TransportClosedEvent(generation, error));
            _ = _transport.DisconnectAsync(DisconnectReason.ProtocolViolation);
        }
    }

    private void OnTransportClosed(long generation, NetworkError error)
    {
        if (generation == Volatile.Read(ref _generation))
            _queue.EnqueueControl(new TransportClosedEvent(generation, error));
    }

    private void AttachTransportCallbacks(long generation)
    {
        DetachTransportCallbacks();
        _bytesReceivedHandler = bytes => OnBytesReceived(generation, bytes);
        _closedHandler = error => OnTransportClosed(generation, error);
        _transport.BytesReceived += _bytesReceivedHandler;
        _transport.Closed += _closedHandler;
    }

    private void DetachTransportCallbacks()
    {
        Action<byte[]> bytesHandler = _bytesReceivedHandler;
        Action<NetworkError> closedHandler = _closedHandler;
        if (bytesHandler != null) _transport.BytesReceived -= bytesHandler;
        if (closedHandler != null) _transport.Closed -= closedHandler;
        _bytesReceivedHandler = null;
        _closedHandler = null;
    }

    private void HandleClosed(NetworkError error)
    {
        if (State == NetworkConnectionState.Disconnected || State == NetworkConnectionState.Disconnecting) return;
        _requests.FailAll(new NetworkDisconnectedException(error.Message));
        _states.TransitionTo(NetworkConnectionState.Faulted);

        // 이미 Pump 안이지만 순서를 지키려고 같은 큐를 통과시킨다.
        _queue.EnqueueControl(new FaultedEvent(Volatile.Read(ref _generation), error));
        _states.TransitionTo(NetworkConnectionState.Disconnected);
    }

    /// <summary>구독자 예외가 Pump 전체를 무너뜨리지 않게 격리합니다. 이 예외를 그대로 두면
    /// Pump의 catch가 "프로토콜 위반"으로 오인해 멀쩡한 연결을 끊습니다.</summary>
    private void RaiseStateChanged(NetworkConnectionState state)
    {
        try { StateChanged?.Invoke(state); }
        catch (Exception exception) { LogPrinter.LogException(exception); }
    }

    private void RaiseFaulted(NetworkError error)
    {
        try { Faulted?.Invoke(error); }
        catch (Exception exception) { LogPrinter.LogException(exception); }
    }

    private void EnsureConnected()
    {
        ThrowIfDisposed();
        if (State != NetworkConnectionState.Connected || !_transport.IsConnected)
            throw new NetworkDisconnectedException("Network client is not connected.");
    }
    private void ThrowIfDisposed() { if (_disposed) throw new ObjectDisposedException(nameof(NetworkMessagePipeline)); }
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

/// <summary>
/// TCP 연결의 수명주기, 요청/응답 및 heartbeat API를 소유하는 클라이언트입니다.
/// wire 처리 자체는 <see cref="NetworkMessagePipeline"/>에 위임합니다.
/// </summary>
public sealed class TcpNetworkClient : INetworkClient
{
    private readonly INetworkClient _pipeline;

    internal TcpNetworkClient(NetworkMessagePipeline pipeline) =>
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

    public Task ConnectAsync(NetworkEndpoint endpoint,
        CancellationToken cancellationToken = default) =>
        _pipeline.ConnectAsync(endpoint, cancellationToken);

    public Task DisconnectAsync(DisconnectReason reason = DisconnectReason.UserRequested) =>
        _pipeline.DisconnectAsync(reason);

    public ValueTask SendAsync<TMessage>(TMessage message,
        CancellationToken cancellationToken = default)
        where TMessage : class, INetworkMessage =>
        _pipeline.SendAsync(message, cancellationToken);

    public Task<TResponse> RequestAsync<TRequest, TResponse>(TRequest request,
        TimeSpan timeout, CancellationToken cancellationToken = default)
        where TRequest : class, INetworkMessage
        where TResponse : class, INetworkMessage =>
        _pipeline.RequestAsync<TRequest, TResponse>(request, timeout, cancellationToken);

    public void Pump(int maxMessagesPerFrame = 200) => _pipeline.Pump(maxMessagesPerFrame);
    public ValueTask DisposeAsync() => _pipeline.DisposeAsync();
}
