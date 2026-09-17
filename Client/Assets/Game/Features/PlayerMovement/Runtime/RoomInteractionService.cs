using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>서버가 확정한 상호작용 한 건입니다.</summary>
public sealed class RoomInteraction
{
    public RoomInteraction(
        ushort actorEntityIdentifier,
        ulong actorPlayerIdentifier,
        InteractionTargetKind targetKind,
        ulong targetIdentifier,
        CharacterActionState action,
        bool isLocalActor,
        bool isLocalTarget)
    {
        ActorEntityIdentifier = actorEntityIdentifier;
        ActorPlayerIdentifier = actorPlayerIdentifier;
        TargetKind = targetKind;
        TargetIdentifier = targetIdentifier;
        Action = action;
        IsLocalActor = isLocalActor;
        IsLocalTarget = isLocalTarget;
    }

    public ushort ActorEntityIdentifier { get; }

    /// <summary>EntityId를 PlayerId로 풀어 둔 값입니다. 모르면 0입니다.</summary>
    public ulong ActorPlayerIdentifier { get; }

    public InteractionTargetKind TargetKind { get; }
    public ulong TargetIdentifier { get; }
    public CharacterActionState Action { get; }

    /// <summary>내가 한 동작이면 true입니다.</summary>
    public bool IsLocalActor { get; }

    /// <summary>내가 대상이면 true입니다. 반응 연출을 띄울 근거입니다.</summary>
    public bool IsLocalTarget { get; }
}

public sealed class InteractionResult
{
    public InteractionResult(PacketResultCode result) => Result = result;
    public PacketResultCode Result { get; }
    public bool IsSuccess => Result == PacketResultCode.Success;
}

/// <summary>
/// 대기실 상호작용의 요청과 확정을 게임 코드에 도메인 용어로 제공합니다.
/// </summary>
/// <remarks>
/// <b>정책 A</b>를 씁니다(<c>GameEventWithNetwork.md</c> §5.1). Response는 승인·거절만
/// 나르고, 실제 상태와 연출은 방 전체가 함께 받는 Notification에서만 시작합니다.
/// 요청자도 Notification을 받아 같은 경로를 타므로, 내 화면과 남의 화면에서 동작이
/// 어긋날 자리가 없습니다. 대신 내 이모트가 왕복 지연만큼 늦게 시작합니다 — 대기실
/// 인사 수준에서는 일관성 쪽이 값어치가 큽니다.
///
/// 근접 탐색은 여기 없습니다. 그것은 화면과 물리를 아는 쪽의 일이라
/// <see cref="RoomInteractionTargeting"/>으로 분리했습니다.
/// </remarks>
public interface IRoomInteractionService : IDisposable
{
    /// <summary>서버가 확정한 상호작용입니다. 요청자 자신도 여기서 받습니다.</summary>
    event Action<RoomInteraction> Confirmed;

    Task<InteractionResult> RequestAsync(
        InteractionTargetKind targetKind,
        ulong targetIdentifier,
        CharacterActionState action,
        TimeSpan timeout,
        CancellationToken cancellationToken = default);
}

public sealed class RoomInteractionService : IRoomInteractionService
{
    private readonly INetworkClient _network;
    private readonly IEntityIdRegistry _entities;
    private readonly IRoomService _room;
    private readonly UserSessionManager _session;
    private readonly CompositeSubscription _subscriptions = new();
    private readonly SemaphoreSlim _commands = new SemaphoreSlim(1, 1);
    private bool _disposed;

    public RoomInteractionService(
        INetworkClient network,
        IEntityIdRegistry entities,
        IRoomService room,
        UserSessionManager session)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _session = session ?? throw new ArgumentNullException(nameof(session));

        _subscriptions.Add(
            _network.Messages.Subscribe<CharacterInteractionNotification>(OnConfirmed));
    }

    public event Action<RoomInteraction> Confirmed;

    public async Task<InteractionResult> RequestAsync(
        InteractionTargetKind targetKind,
        ulong targetIdentifier,
        CharacterActionState action,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(RoomInteractionService));
        if (action == CharacterActionState.None)
            throw new ArgumentOutOfRangeException(nameof(action), "None은 요청할 수 없습니다.");
        if (_room.Current == null)
            return new InteractionResult(PacketResultCode.NotInRoom);

        // 연타로 요청이 겹치지 않게 합니다. RoomService의 명령 직렬화와 같은 이유입니다.
        await _commands.WaitAsync(cancellationToken);
        try
        {
            CharacterInteractionResponse response =
                await _network.RequestAsync<CharacterInteractionRequest, CharacterInteractionResponse>(
                    new CharacterInteractionRequest(targetKind, targetIdentifier, action),
                    timeout, cancellationToken);

            // 성공해도 여기서 상태를 바꾸지 않습니다 — Notification이 바꿉니다.
            return new InteractionResult(response.Result);
        }
        finally
        {
            _commands.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _subscriptions.Dispose();
        _commands.Dispose();
    }

    private void OnConfirmed(CharacterInteractionNotification notification)
    {
        if (_disposed || _room.Current == null) return;

        // 행위자가 이 방 사람인지 확인합니다. 이전 방의 늦은 알림일 수 있습니다.
        if (!_entities.TryGetPlayerIdentifier(
                notification.ActorEntityIdentifier, out ulong actorPlayerIdentifier))
            return;

        bool isLocalActor = _session.IsMe(actorPlayerIdentifier);
        bool isLocalTarget = notification.TargetKind == InteractionTargetKind.Player &&
            _session.IsMe(notification.TargetIdentifier);

        RoomInteraction interaction = new RoomInteraction(
            notification.ActorEntityIdentifier,
            actorPlayerIdentifier,
            notification.TargetKind,
            notification.TargetIdentifier,
            notification.Action,
            isLocalActor,
            isLocalTarget);

        Action<RoomInteraction> handlers = Confirmed;
        if (handlers == null) return;

        foreach (Action<RoomInteraction> handler in handlers.GetInvocationList())
        {
            try { handler(interaction); }
            catch (Exception exception) { LogPrinter.LogException(exception); }
        }
    }
}
