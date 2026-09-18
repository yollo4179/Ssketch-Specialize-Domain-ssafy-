using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 호스트에게만 전달되는 2405를 무기 상태 확정(2406/2408)으로 바꿉니다.
/// 서버는 이 판단을 하지 않고 현재 호스트·WorldContext·순서만 검증합니다.
/// </summary>
public sealed class HostAuthorityWeaponObjectController : IDisposable
{
    public readonly struct Registration
    {
        internal Registration(HostAuthorityObjectReplica replica, Component component,
            uint definitionIdentifier, byte kind, ushort attachmentIdentifier)
        {
            Replica = replica;
            Component = component;
            DefinitionIdentifier = definitionIdentifier;
            Kind = kind;
            AttachmentIdentifier = attachmentIdentifier;
        }

        public HostAuthorityObjectReplica Replica { get; }
        public Component Component { get; }
        public uint DefinitionIdentifier { get; }
        public byte Kind { get; }
        public ushort AttachmentIdentifier { get; }
    }

    private sealed class Weapon
    {
        public HostAuthorityObjectReplica Replica;
        public uint DefinitionIdentifier;
        public byte Kind;
        public ushort AttachmentIdentifier;
        public Component Component;
    }

    private readonly IHostAuthorityObjectService _objects;
    private readonly IHostAuthoritySession _session;
    private readonly Dictionary<uint, Weapon> _weapons = new();
    private readonly HashSet<uint> _processingObjectEntities = new();
    private readonly Dictionary<uint, uint> _expiredWeapons = new();
    private uint _commitSequence;
    private bool _disposed;

    public HostAuthorityWeaponObjectController(IHostAuthorityObjectService objects,
        IHostAuthoritySession session)
    {
        _objects = objects ?? throw new ArgumentNullException(nameof(objects));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _objects.HostInteractionReceived += OnInteraction;
    }

    public void Register(HostAuthorityObjectReplica replica, Component component,
        uint definitionIdentifier, byte kind, ushort attachmentIdentifier)
    {
        if (replica == null || !replica.IsConfigured) throw new ArgumentException("Configure된 Replica가 필요합니다.", nameof(replica));
        if (definitionIdentifier == 0) throw new ArgumentOutOfRangeException(nameof(definitionIdentifier));
        _weapons[replica.EntityIdentifier] = new Weapon
        {
            Replica = replica,
            DefinitionIdentifier = definitionIdentifier,
            Kind = kind,
            AttachmentIdentifier = attachmentIdentifier,
            Component = component
        };
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][호스트 등록] entity={replica.EntityIdentifier} " +
            $"definition={definitionIdentifier} kind={kind} attachment={attachmentIdentifier}");
    }

    public void Expire(uint entityIdentifier, uint assignedActor) => _expiredWeapons[entityIdentifier] = assignedActor;
    public void Unregister(uint entityIdentifier)
    {
        _weapons.Remove(entityIdentifier);
        _expiredWeapons.Remove(entityIdentifier);
    }

    public bool TryGet(uint entityIdentifier, out Registration registration)
    {
        if (_weapons.TryGetValue(entityIdentifier, out Weapon weapon))
        {
            registration = new Registration(weapon.Replica, weapon.Component,
                weapon.DefinitionIdentifier, weapon.Kind, weapon.AttachmentIdentifier);
            return true;
        }
        registration = default;
        return false;
    }

    public bool TryGetEquipped(uint actorEntityIdentifier, uint weaponEntityIdentifier,
        uint equipmentRevision, out Registration registration)
    {
        if (TryGet(weaponEntityIdentifier, out registration) &&
            registration.Replica.HolderEntityIdentifier == actorEntityIdentifier &&
            registration.Replica.Revision == equipmentRevision)
        {
            return true;
        }
        registration = default;
        return false;
    }

    /// <summary>2408과 2707이 공유하는 reliable commit 순번입니다.</summary>
    public uint NextCommitSequence() => NextSequence();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _objects.HostInteractionReceived -= OnInteraction;
        _weapons.Clear();
        _expiredWeapons.Clear();
        _processingObjectEntities.Clear();
    }

    private async void OnInteraction(HostObjectInteractionNotification notification)
    {
        if (_disposed || !_session.Accepts(notification.Request.World)) return;
        ObjectInteractionRequest request = notification.Request;
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][호스트 판정 시작] request={request.RequestIdentifier} " +
            $"actor={notification.ActorEntityIdentifier} object={request.ObjectEntityIdentifier} " +
            $"action={request.Action}");
        if (!_weapons.TryGetValue(request.ObjectEntityIdentifier, out Weapon weapon))
        {
            // 그림처럼 같은 2405 스트림을 사용하는 다른 오브젝트 컨트롤러가 판정합니다.
            // 여기서 먼저 거절 응답을 보내면 해당 컨트롤러의 2408 확정과 경합합니다.
            return;
        }

        // 같은 Object의 비동기 commit이 끝나기 전에 다음 요청이 들어오면 두 요청 모두
        // 이전 revision을 보고 승인할 수 있으므로 Object 단위로 판정을 직렬화합니다.
        if (!_processingObjectEntities.Add(request.ObjectEntityIdentifier))
        {
            LogPrinter.LogWarning($"[HostObject][호스트 판정 거절] 처리 중인 object={request.ObjectEntityIdentifier}");
            await SendResult(notification, HostObjectResultCode.Rejected, 0);
            return;
        }

        try
        {
            bool pickup = request.Action == HostObjectAction.PickupWeapon || request.Action == HostObjectAction.EquipWeapon;
            bool drop = request.Action == HostObjectAction.DropWeapon || request.Action == HostObjectAction.UnequipWeapon;
            bool expired = _expiredWeapons.TryGetValue(request.ObjectEntityIdentifier, out uint assignedActor);
            if (pickup && expired)
            {
                await SendResult(notification, HostObjectResultCode.InvalidState, 0);
                return;
            }
            if (!pickup && !drop)
            {
                await SendResult(notification, HostObjectResultCode.InvalidState, 0);
                return;
            }
            if (pickup && weapon.Replica.IsHeld)
            {
                await SendResult(notification, HostObjectResultCode.Rejected, 0);
                return;
            }
            if (drop && !(expired && assignedActor == notification.ActorEntityIdentifier) &&
                weapon.Replica.HolderEntityIdentifier != notification.ActorEntityIdentifier)
            {
                await SendResult(notification, HostObjectResultCode.Rejected, 0);
                return;
            }

            uint sequence = NextSequence();

            uint revision = weapon.Replica.Revision + 1;
            Transform transform = weapon.Replica.transform;
            uint actor = notification.ActorEntityIdentifier;
            HostObjectStateRecord objectState = pickup
                ? new HostObjectStateRecord(weapon.Replica.EntityIdentifier, revision, weapon.DefinitionIdentifier,
                    weapon.Kind, HostObjectMode.Equipped, actor, weapon.AttachmentIdentifier, 0, 0, 0, 0,
                    0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0)
                : new HostObjectStateRecord(weapon.Replica.EntityIdentifier, revision, weapon.DefinitionIdentifier,
                    // 서버 2408은 Equipped/Carried/WorldDynamic만 허용합니다.
                    // 만료 아이템의 숨김은 씬 Binder가 처리하고 네트워크에는 정상 Drop을 확정합니다.
                    weapon.Kind, HostObjectMode.WorldDynamic, 0, 0, 0, 0, 0, 0,
                    transform.position.x, transform.position.y, transform.position.z,
                    transform.rotation.x, transform.rotation.y, transform.rotation.z, transform.rotation.w,
                    0, 0, 0, 0, 0, 0);
            HostEquipmentStateRecord equipment = new HostEquipmentStateRecord(actor, revision,
                pickup ? weapon.Replica.EntityIdentifier : 0, 0);
            HostInventoryStateRecord inventory = new HostInventoryStateRecord(actor, revision,
                pickup ? weapon.Replica.EntityIdentifier : 0, 0);

            // v4.1에서는 먼저 상태 commit을 확정하고, 최종 결과가 그 sequence를 참조합니다.
            await _objects.SendHostCommitAsync(new HostObjectStateCommitRequest(request.World, sequence,
                _session.EstimatedHostTick, actor, request.RequestIdentifier,
                new[] { HostAuthorityObjectCodec.CreateObjectState(objectState),
                    HostAuthorityObjectCodec.CreateEquipmentState(equipment),
                    HostAuthorityObjectCodec.CreateInventoryState(inventory) }));
            LogPrinter.Log(LogTag.HostObject, $"[HostObject][2408 전송] request={request.RequestIdentifier} " +
                $"commit={sequence} object={weapon.Replica.EntityIdentifier} revision={revision}");
            await SendResult(notification, HostObjectResultCode.Success, sequence);
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
            await SendResult(notification, HostObjectResultCode.Rejected, 0);
        }
        finally
        {
            _processingObjectEntities.Remove(request.ObjectEntityIdentifier);
        }
    }

    private async System.Threading.Tasks.Task SendResult(HostObjectInteractionNotification notification,
        HostObjectResultCode result, uint sequence)
    {
        try
        {
            await _objects.SendHostResultAsync(new HostObjectInteractionResultRequest(notification.Request.World,
                notification.Request.RequestIdentifier, notification.ActorEntityIdentifier, result, sequence,
                notification.Request.AttemptIdentifier, _session.EstimatedHostTick));
            LogPrinter.Log(LogTag.HostObject, $"[HostObject][2406 전송] request={notification.Request.RequestIdentifier} " +
                $"result={result} commit={sequence}");
        }
        catch (Exception exception) { LogPrinter.LogException(exception); }
    }

    private uint NextSequence() => ++_commitSequence == 0 ? ++_commitSequence : _commitSequence;
}
