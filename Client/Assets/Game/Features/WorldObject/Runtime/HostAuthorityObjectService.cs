using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 서버 2404~2409 계약의 오브젝트 권위 경계입니다.
/// 일반 참가자는 요청만 보내며, 호스트 게임 코드가 2405를 판정한 뒤 2406/2408을 보냅니다.
/// </summary>
/// <remarks>
/// Transform을 이 서비스가 직접 바꾸지 않습니다. 2409의 확정 레코드를 구독하는
/// 무기·그림 표시 계층이 위치/손 부착을 적용해야, 요청자와 관전자 모두 같은 결과를 봅니다.
/// </remarks>
public interface IHostAuthorityObjectService : IDisposable
{
    event Action<HostObjectInteractionNotification> HostInteractionReceived;
    event Action<ObjectStateCommitNotification> StateCommitted;
    event Action<ObjectSpawnNotification> ObjectSpawned;

    Task<ObjectInteractionResponse> RequestAsync(ObjectInteractionRequest request,
        TimeSpan timeout, CancellationToken cancellationToken = default);
    ValueTask SendHostResultAsync(HostObjectInteractionResultRequest result,
        CancellationToken cancellationToken = default);
    ValueTask SendHostCommitAsync(HostObjectStateCommitRequest commit,
        CancellationToken cancellationToken = default);
    ValueTask SendHostSpawnAsync(HostObjectSpawnRequest spawn,
        CancellationToken cancellationToken = default);
}

public sealed class HostAuthorityObjectService : IHostAuthorityObjectService
{
    private readonly INetworkClient _network;
    private readonly IHostAuthoritySession _session;
    private readonly CompositeSubscription _subscriptions = new();
    private readonly object _pendingGate = new();
    private readonly Dictionary<ulong, TaskCompletionSource<ObjectInteractionResponse>> _pending = new();
    private bool _disposed;
    private readonly Dictionary<uint, ObjectSpawnNotification> _spawns = new();
    private readonly Dictionary<uint, ObjectStateCommitNotification> _states = new();

    public HostAuthorityObjectService(INetworkClient network, IHostAuthoritySession session)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _session.WorldChanged += OnWorldChanged;
        _subscriptions.Add(_network.Messages.Subscribe<HostObjectInteractionNotification>(OnHostInteraction));
        _subscriptions.Add(_network.Messages.Subscribe<ObjectStateCommitNotification>(OnStateCommit));
        _subscriptions.Add(_network.Messages.Subscribe<ObjectSpawnNotification>(OnObjectSpawn));
        _subscriptions.Add(_network.Messages.Subscribe<ObjectInteractionResponse>(OnInteractionResponse));
    }

    public event Action<HostObjectInteractionNotification> HostInteractionReceived;
    public event Action<ObjectStateCommitNotification> StateCommitted;
    public event Action<ObjectSpawnNotification> ObjectSpawned;

    public bool TryGetSpawn(uint entity, out ObjectSpawnNotification spawn) => _spawns.TryGetValue(entity, out spawn);

    public void ReplayState(uint entity)
    {
        if (_states.TryGetValue(entity, out var state)) StateCommitted?.Invoke(state);
    }

    private void OnWorldChanged(HostWorldContext _)
    {
        _spawns.Clear();
        _states.Clear();
    }

    public async Task<ObjectInteractionResponse> RequestAsync(ObjectInteractionRequest request,
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (!_session.Accepts(request.World))
            throw new InvalidOperationException("현재 HostAuthority WorldContext가 아닌 오브젝트 요청입니다.");
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][2404 전송] request={request.RequestIdentifier} " +
            $"object={request.ObjectEntityIdentifier} action={request.Action}");
        TaskCompletionSource<ObjectInteractionResponse> completion =
            new TaskCompletionSource<ObjectInteractionResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_pendingGate)
        {
            if (_pending.ContainsKey(request.RequestIdentifier))
                throw new InvalidOperationException($"Duplicate object request id: {request.RequestIdentifier}.");
            _pending.Add(request.RequestIdentifier, completion);
        }

        using CancellationTokenSource timeoutSource = new CancellationTokenSource(timeout);
        using CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, timeoutSource.Token);
        using CancellationTokenRegistration registration = linkedSource.Token.Register(() =>
            CancelPending(request.RequestIdentifier, cancellationToken.IsCancellationRequested,
                cancellationToken));
        try
        {
            await _network.SendAsync(request, cancellationToken);
            ObjectInteractionResponse response = await completion.Task;
            LogPrinter.Log(LogTag.HostObject, $"[HostObject][2407 수신] request={response.Result.RequestIdentifier} " +
                $"result={response.Result.Result} commit={response.Result.CommittedSequence}");
            return response;
        }
        catch
        {
            RemovePending(request.RequestIdentifier);
            throw;
        }
    }

    public ValueTask SendHostResultAsync(HostObjectInteractionResultRequest result,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (result == null) throw new ArgumentNullException(nameof(result));
        EnsureCurrentWorld(result.World);
        return _network.SendAsync(result, cancellationToken);
    }

    public ValueTask SendHostCommitAsync(HostObjectStateCommitRequest commit,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (commit == null) throw new ArgumentNullException(nameof(commit));
        EnsureCurrentWorld(commit.World);
        return _network.SendAsync(commit, cancellationToken);
    }

    public ValueTask SendHostSpawnAsync(HostObjectSpawnRequest spawn,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (spawn == null) throw new ArgumentNullException(nameof(spawn));
        EnsureCurrentWorld(spawn.World);
        return _network.SendAsync(spawn, cancellationToken);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _session.WorldChanged -= OnWorldChanged;
        _spawns.Clear();
        _states.Clear();
        _subscriptions.Dispose();
        FailAllPending(new ObjectDisposedException(nameof(HostAuthorityObjectService)));
    }

    private void OnHostInteraction(HostObjectInteractionNotification notification)
    {
        if (_disposed || notification == null || !_session.Accepts(notification.Request.World)) return;
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][2405 수신] request={notification.Request.RequestIdentifier} " +
            $"actor={notification.ActorEntityIdentifier} object={notification.Request.ObjectEntityIdentifier}");
        HostInteractionReceived?.Invoke(notification);
    }

    private void OnStateCommit(ObjectStateCommitNotification notification)
    {
        if (_disposed || notification == null || !_session.Accepts(notification.Commit.World)) return;
        var commit = notification.Commit;
        foreach (var change in commit.Changes)
        {
            if (change.Kind != HostObjectChangeKind.ObjectState) continue;
            var state = HostAuthorityObjectCodec.ReadObjectState(change);
            if (_states.TryGetValue(state.ObjectEntityIdentifier, out var previous) &&
                HostAuthorityObjectCodec.ReadObjectState(previous.Commit.Changes[0]).ObjectRevision > state.ObjectRevision)
                continue;
            _states[state.ObjectEntityIdentifier] = new ObjectStateCommitNotification(
                new HostObjectStateCommitRequest(commit.World, commit.CommitSequence, commit.HostTick,
                    commit.ActorEntityIdentifier, commit.RequestIdentifier, new[] { change }));
        }
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][2409 수신] request={notification.Commit.RequestIdentifier} " +
            $"commit={notification.Commit.CommitSequence} changes={notification.Commit.Changes.Count}");
        StateCommitted?.Invoke(notification);
    }

    private void OnObjectSpawn(ObjectSpawnNotification notification)
    {
        if (_disposed || notification == null || !_session.Accepts(notification.Spawn.World)) return;
        _spawns[notification.Spawn.EntityIdentifier] = notification;
        ObjectSpawned?.Invoke(notification);
    }

    private void OnInteractionResponse(ObjectInteractionResponse response)
    {
        if (_disposed || response == null) return;

        TaskCompletionSource<ObjectInteractionResponse> completion = null;
        lock (_pendingGate)
        {
            if (_pending.TryGetValue(response.Result.RequestIdentifier, out completion))
                _pending.Remove(response.Result.RequestIdentifier);
        }

        if (completion == null)
        {
            LogPrinter.LogWarning($"[HostObject][2407 미매칭] request={response.Result.RequestIdentifier}");
            return;
        }
        completion.TrySetResult(response);
    }

    private void CancelPending(ulong requestIdentifier, bool callerCancelled,
        CancellationToken cancellationToken)
    {
        TaskCompletionSource<ObjectInteractionResponse> completion = RemovePending(requestIdentifier);
        if (completion == null) return;

        if (callerCancelled) completion.TrySetCanceled();
        else completion.TrySetException(new TimeoutException(
            $"Object request {requestIdentifier} timed out."));
    }

    private TaskCompletionSource<ObjectInteractionResponse> RemovePending(ulong requestIdentifier)
    {
        lock (_pendingGate)
        {
            if (!_pending.TryGetValue(requestIdentifier, out TaskCompletionSource<ObjectInteractionResponse> completion))
                return null;
            _pending.Remove(requestIdentifier);
            return completion;
        }
    }

    private void FailAllPending(Exception exception)
    {
        TaskCompletionSource<ObjectInteractionResponse>[] pending;
        lock (_pendingGate)
        {
            pending = new TaskCompletionSource<ObjectInteractionResponse>[_pending.Count];
            _pending.Values.CopyTo(pending, 0);
            _pending.Clear();
        }
        for (int i = 0; i < pending.Length; i++) pending[i].TrySetException(exception);
    }

    private void EnsureCurrentWorld(in HostWorldContext world)
    {
        if (!_session.Accepts(world))
            throw new InvalidOperationException("현재 HostAuthority WorldContext가 아닌 호스트 오브젝트 결과입니다.");
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(HostAuthorityObjectService));
    }
}
