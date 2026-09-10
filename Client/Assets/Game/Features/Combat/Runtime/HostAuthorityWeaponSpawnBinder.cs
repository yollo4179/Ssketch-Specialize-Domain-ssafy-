using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>권총/방망이의 2400·2401 스폰 확정과 Replica 연결을 담당합니다.</summary>
public sealed class HostAuthorityWeaponSpawnBinder : MonoBehaviour
{
    private AppServices _services;
    private Func<uint, Transform> _resolveCharacter;
    private readonly HashSet<HostAuthorityObjectReplica> _observedReplicas = new();
    private readonly Dictionary<uint, uint> _holderByObject = new();
    private readonly HashSet<uint> _remoteHoldersScratch = new();
    private bool _spawnRequested;

    public void Configure(AppServices services, Func<uint, Transform> resolveCharacter)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _resolveCharacter = resolveCharacter ?? throw new ArgumentNullException(nameof(resolveCharacter));
        _services.HostObjects.ObjectSpawned += OnSpawned;
        Debug.Log($"[HostObject][Binder] 준비 완료 player={_services.UserSession.PlayerId} " +
            $"host={_services.HostSession.HostPlayerIdentifier} simulating={_services.HostSession.IsSimulating}");
    }

    private void OnDestroy()
    {
        if (_services != null) _services.HostObjects.ObjectSpawned -= OnSpawned;
        foreach (HostAuthorityObjectReplica replica in _observedReplicas)
        {
            if (replica != null) replica.StateApplied -= OnWeaponStateApplied;
        }
        _observedReplicas.Clear();
        _holderByObject.Clear();
        _remoteHoldersScratch.Clear();
    }

    private void Update()
    {
        // ObjectState가 캐릭터 스폰보다 먼저 도착할 수 있으므로 원격 장착 모드는 캐릭터가
        // 생길 때까지 재적용합니다. 같은 item이면 Selector가 즉시 반환하므로 상태 전환이나
        // Animator Controller 재바인딩이 매 프레임 발생하지 않습니다.
        RefreshAllRemoteEquipmentModes();

        if (_spawnRequested || _services == null || !_services.HostSession.IsSimulating ||
            _services.UserSession.PlayerId != _services.HostSession.HostPlayerIdentifier) return;
        _spawnRequested = true;
        Debug.Log("[HostObject] 호스트 무기 스폰 요청을 전송합니다.");
        SendSpawn(FindFirstObjectByType<HitscanGun>(), (uint)ePrefabId.PICKUP_PISTOL, 1);
        PickupStunWeapon[] weapons = FindObjectsByType<PickupStunWeapon>(FindObjectsSortMode.None);
        foreach (PickupStunWeapon weapon in weapons)
            if (weapon.ItemPrefabId == ePrefabId.PICKUP_CLUB)
                SendSpawn(weapon, (uint)ePrefabId.PICKUP_CLUB, 2);
    }

    private async void SendSpawn(Component weapon, uint definition, uint offset)
    {
        if (weapon == null) return;
        uint entity = _services.HostSession.DynamicEntityBase + offset;
        Transform t = weapon.transform;
        try { await _services.HostObjects.SendHostSpawnAsync(new HostObjectSpawnRequest(_services.HostSession.World,
            entity, definition, 1, t.position.x, t.position.y, t.position.z,
            t.rotation.x, t.rotation.y, t.rotation.z, t.rotation.w, 0)); }
        catch (Exception exception) { Debug.LogException(exception); }
        Debug.Log($"[HostObject][2400 전송] definition={definition} entity={entity}");
    }

    private void OnSpawned(ObjectSpawnNotification notification)
    {
        HostObjectSpawnRequest spawn = notification.Spawn;
        Debug.Log($"[HostObject][2401 수신] definition={spawn.PrefabDefinitionIdentifier} " +
            $"entity={spawn.EntityIdentifier}");
        Component weapon = spawn.PrefabDefinitionIdentifier == (uint)ePrefabId.PICKUP_PISTOL
            ? FindFirstObjectByType<HitscanGun>()
            : spawn.PrefabDefinitionIdentifier == (uint)ePrefabId.PICKUP_CLUB
                ? FindClub() : null;
        if (weapon == null) return;
        HostAuthorityObjectReplica replica = weapon.GetComponent<HostAuthorityObjectReplica>();
        if (replica == null) replica = weapon.gameObject.AddComponent<HostAuthorityObjectReplica>();
        bool isPistol = spawn.PrefabDefinitionIdentifier == (uint)ePrefabId.PICKUP_PISTOL;
        byte weaponKind = isPistol ? (byte)1 : (byte)2;
        ushort attachmentIdentifier = isPistol ? (ushort)1 : (ushort)2;
        replica.Configure(spawn.EntityIdentifier, _services.HostObjects, _services.HostSession,
            ResolveWeaponAttachment, spawn.SpawnRevision);
        if (_observedReplicas.Add(replica))
            replica.StateApplied += OnWeaponStateApplied;
        Debug.Log($"[HostObject] 스폰 확정: definition={spawn.PrefabDefinitionIdentifier}, entity={spawn.EntityIdentifier}");
        // 게스트도 2708 연출에서 weaponEntityId를 실제 컴포넌트로 찾아야 하므로
        // 동일한 레지스트리를 가집니다. 2405 자체는 서버가 호스트에게만 보냅니다.
        _services.HostWeaponObjects.Register(replica, weapon,
            spawn.PrefabDefinitionIdentifier, weaponKind, attachmentIdentifier);
    }

    private Transform ResolveWeaponAttachment(uint holderEntityIdentifier, ushort attachmentIdentifier)
    {
        Transform character = _resolveCharacter?.Invoke(holderEntityIdentifier);
        bool isLocalHolder = _services != null &&
            holderEntityIdentifier == _services.HostSession.SelfEntityIdentifier;
        return attachmentIdentifier switch
        {
            1 => isLocalHolder
                ? ResolveLocalGunSocket(character)
                : HeldItemUtility.GetOrCreateNetworkGunPoint(character),
            2 => isLocalHolder
                ? ResolveLocalMeleeSocket(character)
                : HeldItemUtility.GetOrCreateNetworkMeleeSocket(character),
            _ => null
        };
    }

    /// <summary>
    /// 로컬 권총은 Replica와 HitscanGun이 동일한 WeaponSocket을 최종 부모로 사용합니다.
    /// Replica가 GunPoint에 직접 붙이면 HitscanGun이 그 점을 소켓으로 오인해 회전을
    /// identity로 덮기 때문에 한 단계 아래의 실제 소켓을 반환해야 합니다.
    /// </summary>
    private static Transform ResolveLocalGunSocket(Transform character)
    {
        if (character == null) return null;
        Transform socket = HeldItemUtility.GetOrCreateWeaponSocket(character);
        HeldItemUtility.SyncWeaponSocketToCameraMode(character, socket, useHandGunPoint: true);
        return socket;
    }

    /// <summary>
    /// 로컬 방망이도 Replica와 PickupStunWeapon이 같은 소켓을 사용하게 해 본/VisualRoot
    /// 사이에서 매 프레임 부모가 바뀌는 것을 막습니다.
    /// </summary>
    private static Transform ResolveLocalMeleeSocket(Transform character)
    {
        if (character == null) return null;
        Transform socket = HeldItemUtility.GetOrCreateMeleeSocket(character);
        HeldItemUtility.SyncMeleeSocketToCameraMode(character, socket);
        return socket;
    }

    private void OnWeaponStateApplied(HostObjectStateRecord state)
    {
        _holderByObject.TryGetValue(state.ObjectEntityIdentifier, out uint previousHolder);
        bool held = state.Mode == HostObjectMode.Equipped || state.Mode == HostObjectMode.Carried;
        uint currentHolder = held ? state.HolderEntityIdentifier : 0u;

        if (currentHolder == 0u)
            _holderByObject.Remove(state.ObjectEntityIdentifier);
        else
            _holderByObject[state.ObjectEntityIdentifier] = currentHolder;

        if (previousHolder != 0u && previousHolder != currentHolder)
            RefreshRemoteEquipmentMode(previousHolder);
        if (currentHolder != 0u)
            RefreshRemoteEquipmentMode(currentHolder);
    }

    private void RefreshAllRemoteEquipmentModes()
    {
        if (_services == null) return;

        _remoteHoldersScratch.Clear();
        foreach (uint holder in _holderByObject.Values)
        {
            if (holder != 0u && holder != _services.HostSession.SelfEntityIdentifier)
                _remoteHoldersScratch.Add(holder);
        }

        foreach (uint holder in _remoteHoldersScratch)
            RefreshRemoteEquipmentMode(holder);
    }

    private void RefreshRemoteEquipmentMode(uint holderEntityIdentifier)
    {
        if (_services == null || holderEntityIdentifier == 0u ||
            holderEntityIdentifier == _services.HostSession.SelfEntityIdentifier)
        {
            return;
        }

        ePrefabId equippedItem = ePrefabId.NONE;
        foreach (KeyValuePair<uint, uint> pair in _holderByObject)
        {
            if (pair.Value != holderEntityIdentifier ||
                !_services.HostWeaponObjects.TryGet(pair.Key, out var weapon))
            {
                continue;
            }

            equippedItem = (ePrefabId)weapon.DefinitionIdentifier;
            break;
        }

        Transform character = _resolveCharacter?.Invoke(holderEntityIdentifier);
        CharacterModeSelector selector =
            character != null ? character.GetComponent<CharacterModeSelector>() : null;
        selector?.ApplyEquippedItem(equippedItem);
    }

    private static PickupStunWeapon FindClub()
    {
        foreach (PickupStunWeapon weapon in FindObjectsByType<PickupStunWeapon>(FindObjectsSortMode.None))
            if (weapon.ItemPrefabId == ePrefabId.PICKUP_CLUB) return weapon;
        return null;
    }
}
