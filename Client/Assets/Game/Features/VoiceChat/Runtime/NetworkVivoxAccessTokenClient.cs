using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

public sealed class VivoxTokenRequestException : Exception
{
    public VivoxTokenRequestException(PacketResultCode result)
        : base($"C++ 서버가 Vivox 토큰 요청을 거부했습니다: {result}") => Result = result;

    public PacketResultCode Result { get; }
}

/// <summary>0x0805/0x0806 패킷과 requestId를 이용해 동시에 발생한 Vivox 토큰 요청을 매칭합니다.</summary>
public sealed class NetworkVivoxAccessTokenClient : IVivoxAccessTokenClient
{
    private readonly INetworkClient _network;
    private readonly TimeSpan _timeout;
    private readonly IDisposable _subscription;
    private readonly object _gate = new object();
    private readonly Dictionary<uint, PendingRequest> _pending = new Dictionary<uint, PendingRequest>();
    private int _nextRequestId;
    private bool _disposed;

    public NetworkVivoxAccessTokenClient(INetworkClient network, TimeSpan timeout)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        _timeout = timeout;
        _subscription = network.Messages.Subscribe<VoiceTokenResponse>(OnResponse);
        _network.StateChanged += OnNetworkStateChanged;
    }

    public async Task<string> RequestTokenAsync(
        VivoxAccessTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        ThrowIfDisposed();

        uint requestId = NextRequestId();
        var pending = new PendingRequest(request.Action);
        lock (_gate)
        {
            ThrowIfDisposed();
            _pending.Add(requestId, pending);
        }
        pending.Start(_timeout, cancellationToken,
            () => Cancel(requestId, cancellationToken.IsCancellationRequested));

        var message = new VoiceTokenRequest(
            requestId,
            request.Action,
            checked((uint)request.RequestedLifetimeSeconds),
            request.Issuer,
            request.TargetUserUri,
            request.ChannelUri,
            request.FromUserUri,
            request.Realm);

        try
        {
            await _network.SendAsync(message, cancellationToken);
            return await pending.Task;
        }
        catch (Exception exception)
        {
            Fail(requestId, exception);
            throw;
        }
    }

    public void Dispose()
    {
        PendingRequest[] pending;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            pending = new List<PendingRequest>(_pending.Values).ToArray();
            _pending.Clear();
        }

        _network.StateChanged -= OnNetworkStateChanged;
        _subscription.Dispose();
        var exception = new ObjectDisposedException(nameof(NetworkVivoxAccessTokenClient));
        for (int i = 0; i < pending.Length; i++) pending[i].Fail(exception);
    }

    private void OnResponse(VoiceTokenResponse response)
    {
        PendingRequest pending;
        lock (_gate)
        {
            if (_disposed || !_pending.TryGetValue(response.RequestId, out pending)) return;
            _pending.Remove(response.RequestId);
        }

        if (pending.Action != response.Action)
        {
            pending.Fail(new ProtocolViolationException(
                $"Voice token response action mismatch for request {response.RequestId}."));
            return;
        }
        if (!response.IsSuccess)
        {
            pending.Fail(new VivoxTokenRequestException(response.Result));
            return;
        }
        if (response.ExpiresAtUnixSeconds == 0)
        {
            pending.Fail(new ProtocolViolationException(
                $"Voice token response {response.RequestId} has no expiration."));
            return;
        }

        pending.Complete(response.Token);
    }

    private void OnNetworkStateChanged(NetworkConnectionState state)
    {
        if (state == NetworkConnectionState.Disconnected || state == NetworkConnectionState.Faulted)
            FailAll(new NetworkDisconnectedException("Vivox 토큰 요청 중 게임 서버 연결이 종료됐습니다."));
    }

    private uint NextRequestId()
    {
        uint value;
        do { value = unchecked((uint)Interlocked.Increment(ref _nextRequestId)); }
        while (value == 0);
        return value;
    }

    private void Cancel(uint requestId, bool cancelled)
    {
        PendingRequest pending = Remove(requestId);
        if (pending == null) return;
        if (cancelled) pending.Cancel();
        else pending.Fail(new NetworkException(new NetworkError(
            NetworkErrorKind.RequestTimeout,
            $"Vivox token request {requestId} timed out.")));
    }

    private void Fail(uint requestId, Exception exception)
    {
        PendingRequest pending = Remove(requestId);
        pending?.Fail(exception);
    }

    private void FailAll(Exception exception)
    {
        PendingRequest[] pending;
        lock (_gate)
        {
            pending = new List<PendingRequest>(_pending.Values).ToArray();
            _pending.Clear();
        }
        for (int i = 0; i < pending.Length; i++) pending[i].Fail(exception);
    }

    private PendingRequest Remove(uint requestId)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(requestId, out PendingRequest pending)) return null;
            _pending.Remove(requestId);
            return pending;
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(NetworkVivoxAccessTokenClient));
    }

    private sealed class PendingRequest
    {
        private readonly TaskCompletionSource<string> _source =
            new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        private CancellationTokenSource _timeout;
        private CancellationTokenSource _linked;
        private CancellationTokenRegistration _registration;

        public PendingRequest(VoiceTokenAction action) => Action = action;
        public VoiceTokenAction Action { get; }
        public Task<string> Task => _source.Task;

        public void Start(TimeSpan timeout, CancellationToken token, Action expire)
        {
            _timeout = new CancellationTokenSource(timeout);
            _linked = CancellationTokenSource.CreateLinkedTokenSource(_timeout.Token, token);
            _registration = _linked.Token.Register(expire);
        }

        public void Complete(string token) { Cleanup(); _source.TrySetResult(token); }
        public void Fail(Exception exception) { Cleanup(); _source.TrySetException(exception); }
        public void Cancel() { Cleanup(); _source.TrySetCanceled(); }

        private void Cleanup()
        {
            _registration.Dispose();
            _linked?.Dispose();
            _timeout?.Dispose();
        }
    }
}
