using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 월드 Object 하나와 공용 호스트 권위 네트워크 서비스를 연결합니다.
/// 서비스 인스턴스를 만들지 않고 <see cref="IHostAuthorityObjectService"/> 참조만 갖습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class HostAuthorityObjectReplica : MonoBehaviour
{
    private IHostAuthorityObjectService _objectService;
    private IHostAuthoritySession _session;
    private Func<uint, ushort, Transform> _resolveAttachment;
    private Rigidbody _body;
    private uint _entityIdentifier;
    private uint _revision;
    private bool _configured;
    private bool _nightEnded;
    private Task<ObjectInteractionResponse> _pendingInteraction;

    public uint EntityIdentifier => _entityIdentifier;
    public uint Revision => _revision;
    public bool IsConfigured => _configured;
    public bool IsInteractionPending => _pendingInteraction != null && !_pendingInteraction.IsCompleted;
    public uint HolderEntityIdentifier => _lastState != null
        ? _lastState.HolderEntityIdentifier
        : 0;
    public bool IsHeld => _lastState != null &&
        (_lastState.Mode == HostObjectMode.Equipped ||
         _lastState.Mode == HostObjectMode.Carried);
    public bool IsHeldByLocalPlayer => _configured && !_nightEnded && _session != null && IsHeld &&
        _lastState.HolderEntityIdentifier == _session.SelfEntityIdentifier;

    /// <summary>2409로 확정된 이 Object의 최신 상태입니다.</summary>
    public event Action<HostObjectStateRecord> StateApplied;

    private HostObjectStateRecord _lastState;

    /// <summary>
    /// 스폰/복원 경로가 서버에서 확정한 EntityId와 공용 서비스를 주입합니다.
    /// <paramref name="resolveAttachment"/>는 holder와 attachment ID에 맞는 손 소켓을 찾아야 합니다.
    /// </summary>
    public void Configure(uint entityIdentifier, IHostAuthorityObjectService objectService,
        IHostAuthoritySession session, Func<uint, ushort, Transform> resolveAttachment = null,
        uint initialRevision = 0)
    {
        if (entityIdentifier == 0) throw new ArgumentOutOfRangeException(nameof(entityIdentifier));
        if (objectService == null) throw new ArgumentNullException(nameof(objectService));
        if (session == null) throw new ArgumentNullException(nameof(session));

        Unsubscribe();
        _entityIdentifier = entityIdentifier;
        _revision = initialRevision;
        _lastState = null;
        _nightEnded = false;
        _objectService = objectService;
        _session = session;
        _resolveAttachment = resolveAttachment;
        _body = GetComponent<Rigidbody>();
        _objectService.StateCommitted += OnStateCommitted;
        _configured = true;
    }

    public Task<ObjectInteractionResponse> RequestPickupAsync(TimeSpan timeout,
        CancellationToken cancellationToken = default) =>
        RequestAsync(HostObjectAction.PickupWeapon, 0, 0, timeout, cancellationToken);

    public Task<ObjectInteractionResponse> RequestDropAsync(TimeSpan timeout,
        CancellationToken cancellationToken = default) =>
        RequestAsync(HostObjectAction.DropWeapon, 0, 0, timeout, cancellationToken);

    public Task<ObjectInteractionResponse> RequestAsync(HostObjectAction action,
        uint targetEntityIdentifier, uint placementSlotIdentifier, TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        if (!_configured) throw new InvalidOperationException("네트워크 Object가 아직 Configure되지 않았습니다.");
        if (!_session.HasWorld) throw new InvalidOperationException("HostAuthority WorldContext가 없습니다.");
        if (IsInteractionPending) return _pendingInteraction;

        _pendingInteraction = SendRequestAsync(action, targetEntityIdentifier,
            placementSlotIdentifier, timeout, cancellationToken);
        return _pendingInteraction;
    }

    private async Task<ObjectInteractionResponse> SendRequestAsync(HostObjectAction action,
        uint targetEntityIdentifier, uint placementSlotIdentifier, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ulong requestIdentifier = unchecked((ulong)DateTime.UtcNow.Ticks);
        ObjectInteractionRequest request = new ObjectInteractionRequest(
            _session.World, requestIdentifier, _session.EstimatedHostTick, action,
            _entityIdentifier, _revision, 0, targetEntityIdentifier, placementSlotIdentifier,
            requestIdentifier);
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][Replica 요청] name={name} entity={_entityIdentifier} " +
            $"revision={_revision} action={action}");
        try
        {
            return await _objectService.RequestAsync(request, timeout, cancellationToken);
        }
        finally
        {
            _pendingInteraction = null;
        }
    }

    /// <summary>밤 종료 후 늦게 도착한 장착 확정이 아이템을 되살리지 않도록 합니다.</summary>
    public void StopForNightEnd()
    {
        _nightEnded = true;
    }

    /// <summary>지급 장착 요청이 진행 중이면 확정을 기다린 뒤 종료 드롭을 보냅니다.</summary>
    public async Task RequestNightEndDropAsync(TimeSpan timeout)
    {
        var pending = _pendingInteraction;
        if (pending != null)
        {
            try { await pending; }
            catch (Exception) { /* 종료 해제는 장착 요청 실패와 무관하게 진행합니다. */ }
        }
        if (_configured && _session.HasWorld) await RequestDropAsync(timeout);
    }

    private void OnDestroy()
    {
        _configured = false;
        Unsubscribe();
    }

    private void OnStateCommitted(ObjectStateCommitNotification notification)
    {
        if (!_configured || notification == null) return;
        for (int i = 0; i < notification.Commit.Changes.Count; i++)
        {
            HostObjectChangeRecord change = notification.Commit.Changes[i];
            if (change.Kind != HostObjectChangeKind.ObjectState) continue;
            HostObjectStateRecord state = HostAuthorityObjectCodec.ReadObjectState(change);
            if (state.ObjectEntityIdentifier != _entityIdentifier || state.ObjectRevision < _revision) continue;
            if (_nightEnded)
            {
                _revision = state.ObjectRevision;
                _lastState = state;
                continue;
            }
            Apply(state);
        }
    }

    private void Apply(HostObjectStateRecord state)
    {
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][Replica 적용] name={name} entity={state.ObjectEntityIdentifier} " +
            $"revision={state.ObjectRevision} mode={state.Mode} holder={state.HolderEntityIdentifier} " +
            $"attachment={state.AttachmentIdentifier}");
        _revision = state.ObjectRevision;
        _lastState = state;
        bool held = state.Mode == HostObjectMode.Equipped || state.Mode == HostObjectMode.Carried;
        Transform attachment = held && state.HolderEntityIdentifier != 0 && _resolveAttachment != null
            ? _resolveAttachment(state.HolderEntityIdentifier, state.AttachmentIdentifier) : null;

        if (attachment != null)
        {
            transform.SetParent(attachment, false);
            ApplyHeldRootPose();
        }
        else if (!held)
        {
            transform.SetParent(null, true);
            transform.SetPositionAndRotation(
                new Vector3(state.PositionX, state.PositionY, state.PositionZ),
                new Quaternion(state.RotationX, state.RotationY, state.RotationZ, state.RotationW));
        }

        if (_body == null) _body = GetComponent<Rigidbody>();
        if (_body == null)
        {
            StateApplied?.Invoke(state);
            return;
        }

        _body.isKinematic = held;
        _body.detectCollisions = !held;
        if (!held)
        {
            _body.linearVelocity = new Vector3(state.LinearVelocityX, state.LinearVelocityY, state.LinearVelocityZ);
            _body.angularVelocity = new Vector3(state.AngularVelocityX, state.AngularVelocityY, state.AngularVelocityZ);
        }
        StateApplied?.Invoke(state);
    }

    private void LateUpdate()
    {
        if (!_configured || _nightEnded || _lastState == null || _resolveAttachment == null) return;

        bool held = _lastState.Mode == HostObjectMode.Equipped || _lastState.Mode == HostObjectMode.Carried;
        if (!held || _lastState.HolderEntityIdentifier == 0)
            return;

        Transform attachment = _resolveAttachment(_lastState.HolderEntityIdentifier,
            _lastState.AttachmentIdentifier);
        if (attachment == null || transform.parent == attachment) return;

        transform.SetParent(attachment, false);
        ApplyHeldRootPose();
    }

    private void ApplyHeldRootPose()
    {
        CatalogWeapon weapon = GetComponent<CatalogWeapon>();
        if (weapon != null && weapon.TryGetHeldRootPose(out Vector3 position, out Quaternion rotation))
        {
            transform.localPosition = position;
            transform.localRotation = rotation;
        }
        else
        {
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }
    }

    private void Unsubscribe()
    {
        if (_objectService != null) _objectService.StateCommitted -= OnStateCommitted;
        _objectService = null;
        _configured = false;
    }
}
