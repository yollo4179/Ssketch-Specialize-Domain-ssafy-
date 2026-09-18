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
    private bool _grantedOnly;
    private readonly Dictionary<uint, Component> _grantedWeapons = new();

    public void Configure(AppServices services, Func<uint, Transform> resolveCharacter, bool grantedOnly = false)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _resolveCharacter = resolveCharacter ?? throw new ArgumentNullException(nameof(resolveCharacter));
        _grantedOnly = grantedOnly;
        _services.HostObjects.ObjectSpawned += OnSpawned;
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][Binder] 준비 완료 player={_services.UserSession.PlayerId} " +
            $"host={_services.HostSession.HostPlayerIdentifier} simulating={_services.HostSession.IsSimulating}");
    }

    public void RegisterGrantedWeapon(uint entity, Component weapon) => _grantedWeapons[entity] = weapon;

    public void ForgetGrantedWeapon(uint entity, bool unregister = true)
    {
        if (_grantedWeapons.TryGetValue(entity, out var weapon) && weapon != null)
        {
            var replica = weapon.GetComponent<HostAuthorityObjectReplica>();
            if (replica != null && _observedReplicas.Remove(replica))
                replica.StateApplied -= OnWeaponStateApplied;
        }
        if (unregister) _grantedWeapons.Remove(entity);
        if (_holderByObject.TryGetValue(entity, out uint holder))
        {
            _holderByObject.Remove(entity);
            RefreshRemoteEquipmentMode(holder);
        }
        if (unregister) _services.HostWeaponObjects.Unregister(entity);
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

        if (_grantedOnly || _spawnRequested || _services == null || !_services.HostSession.IsSimulating ||
            _services.UserSession.PlayerId != _services.HostSession.HostPlayerIdentifier) return;
        _spawnRequested = true;
        LogPrinter.Log(LogTag.HostObject, "[HostObject] 호스트 무기 스폰 요청을 전송합니다.");
        uint offset = 1;
        foreach (WeaponEntry entry in CollectNetworkWeapons())
        {
            SendSpawn(entry.Component, (uint)entry.Definition, offset);
            offset++;
        }
    }

    /// <summary>네트워크에 올릴 무기 하나입니다.</summary>
    private readonly struct WeaponEntry
    {
        public WeaponEntry(Component component, ePrefabId definition)
        {
            Component = component;
            Definition = definition;
        }

        public Component Component { get; }
        public ePrefabId Definition { get; }
    }

    /// <summary>
    /// 맵에 깔린 무기 중 네트워크 식별자를 가진 것을 모읍니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 예전에는 권총 하나와 방망이 하나를 <b>이름으로 집어</b> 오프셋 1·2 를 손으로 매겼습니다.
    /// 그래서 무기를 늘리면 조용히 빠지거나 엔티티 번호가 겹쳤습니다.
    /// </para>
    /// <para>
    /// 순서를 정렬해 두는 이유는 호스트와 게스트가 <b>같은 순서</b>로 훑어야 하기 때문입니다.
    /// FindObjectsByType 의 순서는 보장되지 않으므로 식별자로 정렬합니다.
    /// </para>
    /// </remarks>
    private List<WeaponEntry> CollectNetworkWeapons()
    {
        List<WeaponEntry> found = new List<WeaponEntry>();

        HitscanGun gun = FindFirstObjectByType<HitscanGun>();
        if (gun != null) found.Add(new WeaponEntry(gun, ePrefabId.PICKUP_PISTOL));

        foreach (PickupStunWeapon melee in
            FindObjectsByType<PickupStunWeapon>(FindObjectsSortMode.None))
        {
            if (melee.ItemPrefabId == ePrefabId.PICKUP_CLUB)
                found.Add(new WeaponEntry(melee, ePrefabId.PICKUP_CLUB));
        }

        BazookaWeapon bazooka = FindFirstObjectByType<BazookaWeapon>();
        if (bazooka != null) found.Add(new WeaponEntry(bazooka, ePrefabId.PICKUP_BAZOOKA));

        foreach (CatalogWeapon catalog in
            FindObjectsByType<CatalogWeapon>(FindObjectsSortMode.None))
        {
            if (catalog.NetworkDefinitionId != ePrefabId.NONE)
                found.Add(new WeaponEntry(catalog, catalog.NetworkDefinitionId));
        }

        found.Sort((a, b) => ((uint)a.Definition).CompareTo((uint)b.Definition));
        return found;
    }

    private async void SendSpawn(Component weapon, uint definition, uint offset)
    {
        if (weapon == null) return;
        uint entity = _services.HostSession.DynamicEntityBase + offset;
        Transform t = weapon.transform;
        try { await _services.HostObjects.SendHostSpawnAsync(new HostObjectSpawnRequest(_services.HostSession.World,
            entity, definition, 1, t.position.x, t.position.y, t.position.z,
            t.rotation.x, t.rotation.y, t.rotation.z, t.rotation.w, 0)); }
        catch (Exception exception) { LogPrinter.LogException(exception); }
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][2400 전송] definition={definition} entity={entity}");
    }

    public void BindGrantedSpawn(ObjectSpawnNotification notification) => OnSpawned(notification);

    private void OnSpawned(ObjectSpawnNotification notification)
    {
        HostObjectSpawnRequest spawn = notification.Spawn;
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][2401 수신] definition={spawn.PrefabDefinitionIdentifier} " +
            $"entity={spawn.EntityIdentifier}");
        Component weapon = _grantedWeapons.TryGetValue(spawn.EntityIdentifier, out var granted)
            ? granted : (_grantedOnly ? null : FindWeaponByDefinition(spawn.PrefabDefinitionIdentifier));
        if (weapon == null) return;
        HostAuthorityObjectReplica replica = weapon.GetComponent<HostAuthorityObjectReplica>();
        if (replica == null) replica = weapon.gameObject.AddComponent<HostAuthorityObjectReplica>();

        // 부착 위치는 무기 종류가 아니라 <b>원거리인가</b>로 갈립니다 — 1 은 총 소켓,
        // 2 는 근접 소켓입니다(ResolveWeaponAttachment 참고). 예전에는 권총만 원거리라
        // "권총인가"로 물어도 같은 답이었지만, 무기가 늘면 달라집니다.
        bool isRanged = weapon is IRangedWeapon ranged && ranged.IsRanged;
        byte weaponKind = isRanged ? (byte)1 : (byte)2;
        ushort attachmentIdentifier = isRanged ? (ushort)1 : (ushort)2;
        replica.Configure(spawn.EntityIdentifier, _services.HostObjects, _services.HostSession,
            ResolveWeaponAttachment, spawn.SpawnRevision);
        if (_observedReplicas.Add(replica))
            replica.StateApplied += OnWeaponStateApplied;
        LogPrinter.Log(LogTag.HostObject, $"[HostObject] 스폰 확정: definition={spawn.PrefabDefinitionIdentifier}, entity={spawn.EntityIdentifier}");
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

    /// <summary>스폰 알림의 정의 번호로 맵의 무기를 되찾습니다. 호스트가 보낸 것과 같은
    /// 목록을 훑으므로 게스트도 같은 결과를 얻습니다.</summary>
    private Component FindWeaponByDefinition(uint definition)
    {
        foreach (WeaponEntry entry in CollectNetworkWeapons())
        {
            if ((uint)entry.Definition == definition) return entry.Component;
        }

        // 이 핸들러는 무기가 아닌 Object 스폰(그림·기둥 등)도 함께 받습니다. 못 찾는 것이
        // 정상이므로 경고하지 않습니다 — 경고하면 매 스폰마다 콘솔이 채워집니다.
        return null;
    }

    private static PickupStunWeapon FindClub()
    {
        foreach (PickupStunWeapon weapon in FindObjectsByType<PickupStunWeapon>(FindObjectsSortMode.None))
            if (weapon.ItemPrefabId == ePrefabId.PICKUP_CLUB) return weapon;
        return null;
    }
}
