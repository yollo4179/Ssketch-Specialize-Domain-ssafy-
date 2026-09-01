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
    private readonly Dictionary<Type, PendingRequest> _pending = new();

    /// <summary>
    /// 서버의 4-byte TCP 헤더에는 요청 식별자가 없으므로 예상 응답 DTO 타입을 키로 등록합니다.
    /// 같은 응답 타입을 기다리는 요청은 한 번에 하나만 허용합니다.
    /// </summary>
    public Task<INetworkMessage> Register(Type responseType,
        TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (responseType == null) throw new ArgumentNullException(nameof(responseType));
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));

        PendingRequest pending = new PendingRequest(responseType);
        lock (_gate)
        {
            if (_pending.ContainsKey(responseType))
                throw new InvalidOperationException(
                    $"A request waiting for {responseType.Name} is already pending. " +
                    "The 4-byte TCP header cannot correlate concurrent responses of the same type.");
            _pending.Add(responseType, pending);
        }
        pending.Start(timeout, cancellationToken,
            () => Cancel(responseType, cancellationToken.IsCancellationRequested));
        return pending.Task;
    }

    public bool TryComplete(INetworkMessage response)
    {
        if (response == null) throw new ArgumentNullException(nameof(response));
        Type responseType = response.GetType();
        PendingRequest pending;
        lock (_gate)
        {
            if (!_pending.TryGetValue(responseType, out pending)) return false;
            _pending.Remove(responseType);
        }
        pending.Complete(response);
        return true;
    }

    public void Fail(Type responseType, Exception exception)
    {
        PendingRequest pending;
        lock (_gate)
        {
            if (!_pending.TryGetValue(responseType, out pending)) return;
            _pending.Remove(responseType);
        }
        pending.Fail(exception);
    }

    public void FailAll(Exception exception)
    {
        PendingRequest[] values;
        lock (_gate) { values = new List<PendingRequest>(_pending.Values).ToArray(); _pending.Clear(); }
        foreach (PendingRequest pending in values) pending.Fail(exception);
    }

    private void Cancel(Type responseType, bool cancelled)
    {
        PendingRequest pending;
        lock (_gate)
        {
            if (!_pending.TryGetValue(responseType, out pending)) return;
            _pending.Remove(responseType);
        }
        if (cancelled) pending.Cancel();
        else pending.Fail(new NetworkException(new NetworkError(NetworkErrorKind.RequestTimeout,
            $"Request waiting for {responseType.Name} timed out.")));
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
