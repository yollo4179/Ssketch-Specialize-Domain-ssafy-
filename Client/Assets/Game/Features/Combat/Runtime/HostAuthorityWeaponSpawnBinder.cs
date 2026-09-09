using System;
using UnityEngine;

/// <summary>권총/방망이의 2400·2401 스폰 확정과 Replica 연결을 담당합니다.</summary>
public sealed class HostAuthorityWeaponSpawnBinder : MonoBehaviour
{
    private AppServices _services;
    private Func<uint, Transform> _resolveCharacter;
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
    }

    private void Update()
    {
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
        Debug.Log($"[HostObject] 스폰 확정: definition={spawn.PrefabDefinitionIdentifier}, entity={spawn.EntityIdentifier}");
        // 게스트도 2708 연출에서 weaponEntityId를 실제 컴포넌트로 찾아야 하므로
        // 동일한 레지스트리를 가집니다. 2405 자체는 서버가 호스트에게만 보냅니다.
        _services.HostWeaponObjects.Register(replica, weapon,
            spawn.PrefabDefinitionIdentifier, weaponKind, attachmentIdentifier);
    }

    private Transform ResolveWeaponAttachment(uint holderEntityIdentifier, ushort attachmentIdentifier)
    {
        Transform character = _resolveCharacter?.Invoke(holderEntityIdentifier);
        return attachmentIdentifier switch
        {
            1 => HeldItemUtility.GetOrCreateNetworkGunPoint(character),
            2 => HeldItemUtility.GetOrCreateNetworkMeleeSocket(character),
            _ => null
        };
    }

    private static PickupStunWeapon FindClub()
    {
        foreach (PickupStunWeapon weapon in FindObjectsByType<PickupStunWeapon>(FindObjectsSortMode.None))
            if (weapon.ItemPrefabId == ePrefabId.PICKUP_CLUB) return weapon;
        return null;
    }
}
