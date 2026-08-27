using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 클라이언트 측 비동기 요청과 그에 대한 서버 응답 매핑을 관리합니다.
/// </summary>
internal sealed class NetworkRequestManager
{
    private readonly object _gate = new();
    private readonly Dictionary<uint, PendingRequest> _pending = new();
    private uint _nextId;

    public PendingRegistration Register(Type responseType, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (responseType == null) throw new ArgumentNullException(nameof(responseType));
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        PendingRequest pending = new PendingRequest(responseType);
        uint id;
        lock (_gate)
        {
            do { id = unchecked(++_nextId); } while (id == 0 || _pending.ContainsKey(id));
            _pending.Add(id, pending);
        }
        pending.Start(timeout, cancellationToken, () => Cancel(id, cancellationToken.IsCancellationRequested));
        return new PendingRegistration(id, pending.Task);
    }

    public bool TryComplete(uint requestId, INetworkMessage response, out Exception protocolError)
    {
        protocolError = null;
        PendingRequest pending;
        lock (_gate)
        {
            if (!_pending.TryGetValue(requestId, out pending)) return false;
            _pending.Remove(requestId);
        }
        if (!pending.ResponseType.IsInstanceOfType(response))
        {
            protocolError = new ProtocolViolationException($"Unexpected response type for request {requestId}.");
            pending.Fail(protocolError);
        }
        else pending.Complete(response);
        return true;
    }

    public void Fail(uint requestId, Exception exception)
    {
        PendingRequest pending;
        lock (_gate)
        {
            if (!_pending.TryGetValue(requestId, out pending)) return;
            _pending.Remove(requestId);
        }
        pending.Fail(exception);
    }

    public void FailAll(Exception exception)
    {
        PendingRequest[] values;
        lock (_gate) { values = new List<PendingRequest>(_pending.Values).ToArray(); _pending.Clear(); }
        foreach (PendingRequest pending in values) pending.Fail(exception);
    }

    private void Cancel(uint id, bool cancelled)
    {
        PendingRequest pending;
        lock (_gate)
        {
            if (!_pending.TryGetValue(id, out pending)) return;
            _pending.Remove(id);
        }
        if (cancelled) pending.Cancel();
        else pending.Fail(new NetworkException(new NetworkError(NetworkErrorKind.RequestTimeout, $"Request {id} timed out.")));
    }

    internal readonly struct PendingRegistration
    {
        public PendingRegistration(uint id, Task<INetworkMessage> task) { Id = id; Task = task; }
        public uint Id { get; }
        public Task<INetworkMessage> Task { get; }
    }

    private sealed class PendingRequest
    {
        private readonly TaskCompletionSource<INetworkMessage> _source =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private CancellationTokenSource _timeout;
        private CancellationTokenSource _linked;
        private CancellationTokenRegistration _registration;
        public PendingRequest(Type responseType) => ResponseType = responseType;
        public Type ResponseType { get; }
        public Task<INetworkMessage> Task => _source.Task;
        public void Start(TimeSpan timeout, CancellationToken token, Action expire)
        {
            _timeout = new CancellationTokenSource(timeout);
            _linked = CancellationTokenSource.CreateLinkedTokenSource(_timeout.Token, token);
            _registration = _linked.Token.Register(expire);
        }
        public void Complete(INetworkMessage value) { Cleanup(); _source.TrySetResult(value); }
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
