using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>서버 밤 배정을 플레이어별 무기 생성·호스트 장착 확정·종료 해제에 연결합니다.</summary>
public sealed class NightItemEquipmentBinder : MonoBehaviour
{
    private sealed class Entry
    {
        public NightItemGrantedNotification Grant;
        public Component Weapon;
        public uint Entity;
        public uint Actor;
        public uint Definition;
        public bool SpawnRequested;
        public bool SpawnConfirmed;
        public bool EquipRequested;
        public bool Retired;
        public int CreatedFrame;
        public int SpawnConfirmedFrame;
        public bool StateReplayed;
        public HostWorldContext World;
        public readonly List<Collider> PickupColliders = new();
    }

    private AppServices _services;
    private PoolScope _pool;
    private WeaponCatalog _catalog;
    private HostAuthorityWeaponSpawnBinder _spawnBinder;
    private Func<uint, Transform> _resolveCharacter;
    private readonly Dictionary<uint, Entry> _entries = new();
    private readonly Dictionary<ushort, int> _playerSlots = new();
    private bool _configured;

    public void Configure(AppServices services, PoolScope pool, WeaponCatalog catalog,
        HostAuthorityWeaponSpawnBinder spawnBinder, Func<uint, Transform> resolveCharacter)
    {
        _services = services;
        _pool = pool;
        _catalog = catalog;
        _spawnBinder = spawnBinder;
        _resolveCharacter = resolveCharacter;
        services.NightItems.Granted += OnGranted;
        services.GameLoop.Changed += OnLoopChanged;
        services.HostObjects.ObjectSpawned += OnSpawned;
        services.HostSession.WorldChanged += OnWorldChanged;
        _configured = true;
    }

    private bool IsNight => _services.GameLoop.HasState &&
        _services.GameLoop.Current.Status == GameLoopClientStatus.Running &&
        _services.GameLoop.Current.Phase == ServerGameLoopPhase.Night &&
        _services.GameLoop.Current.HasStartedPhase;

    private bool IsHost => _services.HostSession.IsSimulating &&
        _services.UserSession.PlayerId == _services.HostSession.HostPlayerIdentifier;

    private void OnGranted(NightItemGrantedNotification _) => SynchronizeGrants();

    private void SynchronizeGrants()
    {
        if (!IsNight || !_services.HostSession.HasWorld || _catalog == null) return;
        if (_playerSlots.Count == 0)
        {
            // 라운드 중 퇴장으로 번호가 바뀌지 않도록 최초 참가자 슬롯을 고정합니다.
            var actors = new List<ushort>(_services.EntityIds.EntityIdentifiers);
            actors.Sort();
            for (int i = 0; i < actors.Count; i++) _playerSlots.Add(actors[i], i);
        }
        foreach (var grant in _services.NightItems.Grants.Values)
        {
            if (!_services.EntityIds.TryGetEntityIdentifier(grant.PlayerIdentifier, out ushort actor) ||
                _resolveCharacter(actor) == null) continue;
            if (!_playerSlots.TryGetValue(actor, out int slot) ||
                !NightItemEntityIds.TryGet(_services.HostSession.DynamicEntityBase, grant.Round, slot, out uint entity))
            {
                LogPrinter.LogError("[밤 아이템] 지급 EntityId를 오브젝트 구간에 할당할 수 없습니다.");
                continue;
            }
            if (_entries.ContainsKey(entity)) continue;
            uint itemDefinition = ResolveImplementedItem(grant.ItemDefinitionId);
            // 수신 번호는 보존하고, 실제 생성할 카탈로그 슬롯만 교체합니다.
            var definition = _catalog.Get((int)itemDefinition - 1);
            if (definition == null)
            {
                LogPrinter.LogWarning($"[밤 아이템] 정의 {itemDefinition}가 카탈로그에 없습니다.");
                continue;
            }
            var weapon = CombatSliceBootstrap.CreateGrantedWeapon(_pool, _services.Prefabs,
                definition, _resolveCharacter(actor).position);
            uint networkDefinition = (uint)(definition.LegacyPickupId != ePrefabId.NONE
                ? definition.LegacyPickupId : definition.NetworkDefinitionId != ePrefabId.NONE
                    ? definition.NetworkDefinitionId : ePrefabId.PICKUP_CATALOG_WEAPON);
            var entry = new Entry { Grant = grant, Weapon = weapon, Entity = entity,
                Actor = actor, Definition = networkDefinition, CreatedFrame = Time.frameCount,
                World = _services.HostSession.World };
            _entries.Add(entity, entry);
            if (itemDefinition != grant.ItemDefinitionId)
                LogPrinter.LogWarning($"[밤 아이템] 기존 번호[{grant.ItemDefinitionId}]: 미구현 아이템, 다른 아이템[{itemDefinition}]으로 교체합니다");
            LogPrinter.Log(LogTag.NightItem,
                $"[밤 아이템][지급] loop={grant.GameLoopId} round={grant.Round} " +
                $"player={grant.PlayerIdentifier} local={grant.PlayerIdentifier == _services.UserSession.PlayerId} " +
                $"itemDefinition={itemDefinition} originalItemDefinition={grant.ItemDefinitionId} weapon={definition.DisplayName} " +
                $"actorEntity={actor} objectEntity={entity}");
            _spawnBinder.RegisterGrantedWeapon(entity, weapon);
            if (_services.HostObjects.TryGetSpawn(entity, out var spawn))
            {
                _spawnBinder.BindGrantedSpawn(spawn);
                entry.SpawnConfirmed = true;
                entry.SpawnConfirmedFrame = Time.frameCount;
                entry.SpawnRequested = true;
            }
            // Start/Update가 로컬 캐릭터와 Replica를 찾을 수 있도록 오브젝트는 활성화해 둡니다.
            // 장착 확정 전에는 모델·충돌을 노출하지 않습니다.
            foreach (var renderer in weapon.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
            foreach (var collider in weapon.GetComponentsInChildren<Collider>())
            {
                if (collider.enabled) entry.PickupColliders.Add(collider);
                collider.enabled = false;
            }
            if (weapon.TryGetComponent<Rigidbody>(out var body))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }
        }
    }

    /// <summary>카탈로그에서 구현된 아이템이 차지하는 앞쪽 칸 수입니다.</summary>
    /// <remarks>
    /// 카탈로그는 <b>구현된 것이 1번부터 연속으로</b> 오도록 정렬되어 있어, 구현 여부가
    /// 번호 하나로 갈립니다. 전기 충격기를 구현해 7번까지 늘렸습니다(2026-09-20). 다음 아이템도 같은 식입니다.
    /// 서버도 같은 범위(<c>MaximumNightItemDefinitionId</c>)에서만 뽑습니다.
    /// </remarks>
    public const uint ImplementedItemCount = 7;

    /// <summary>
    /// 미구현 아이템이 오면 구현된 범위로 접습니다.
    /// </summary>
    /// <remarks>
    /// <b>평소에는 아무 일도 하지 않습니다.</b> 서버가 이미 구현된 범위에서만 뽑기
    /// 때문이며, 이것은 서버·클라이언트의 카탈로그 인식이 어긋났을 때를 위한 안전장치입니다
    /// (서버만 갱신된 채 배포되는 경우).
    ///
    /// 접기는 <b>확률을 치우치게 만듭니다</b> — 접혀 온 번호가 얹히는 아이템만 더 자주
    /// 나옵니다. 그래서 정상 경로가 아니라 대비책이고, 실제로 접힐 때 경고를 남깁니다.
    /// 예전에는 <c>(n + 2) % 10 + 1</c>(3칸 순환)이었는데, 카탈로그 순서가 바뀌면 조용히
    /// 틀린 답을 내는 식이라 의미가 드러나는 형태로 바꿨습니다.
    /// </remarks>
    public static uint ResolveImplementedItem(uint itemDefinition) =>
        itemDefinition >= 1 && itemDefinition <= ImplementedItemCount
            ? itemDefinition
            : (itemDefinition - 1) % ImplementedItemCount + 1;

    private void Update()
    {
        if (!_configured) return;
        SynchronizeGrants(); // 씬/캐릭터보다 먼저 받은 배정도 재생합니다.
        foreach (var entry in _entries.Values)
        {
            if (entry.Retired || entry.Weapon == null) continue;
            if (entry.SpawnConfirmed && !entry.StateReplayed &&
                Time.frameCount > Math.Max(entry.CreatedFrame, entry.SpawnConfirmedFrame) + 1)
            {
                // 무기 Start/Update가 Replica를 구독한 뒤, 씬보다 먼저 도착한 확정을 재생합니다.
                _services.HostObjects.ReplayState(entry.Entity);
                entry.StateReplayed = true;
            }
            if (IsHost && !entry.SpawnRequested)
            {
                entry.SpawnRequested = true;
                _ = SpawnAsync(entry);
            }
            if (IsNight && entry.Grant.PlayerIdentifier == _services.UserSession.PlayerId &&
                entry.SpawnConfirmed && entry.StateReplayed && !entry.EquipRequested)
            {
                entry.EquipRequested = true;
                _ = EquipAsync(entry);
            }
            var replica = entry.Weapon.GetComponent<HostAuthorityObjectReplica>();
            if (replica != null && replica.Revision > 1)
            {
                foreach (var renderer in entry.Weapon.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
                if (!replica.IsHeld)
                    foreach (var collider in entry.PickupColliders)
                        if (collider != null) collider.enabled = true;
            }
        }
    }

    private async Task SpawnAsync(Entry entry)
    {
        try
        {
            var position = entry.Weapon.transform.position;
            await _services.HostObjects.SendHostSpawnAsync(new HostObjectSpawnRequest(
                entry.World, entry.Entity, entry.Definition, 1,
                position.x, position.y, position.z, 0, 0, 0, 1, entry.Actor));
        }
        catch (Exception exception)
        {
            entry.SpawnRequested = false;
            LogPrinter.LogException(exception);
        }
    }

    private void OnSpawned(ObjectSpawnNotification notification)
    {
        if (_entries.TryGetValue(notification.Spawn.EntityIdentifier, out var entry))
        {
            entry.SpawnConfirmed = true;
            entry.SpawnConfirmedFrame = Time.frameCount;
            if (entry.Retired) Release(entry);
        }
    }

    private async Task EquipAsync(Entry entry)
    {
        for (int attempt = 0; attempt < 3 && !entry.Retired && _configured && IsNight; attempt++)
        {
            try
            {
                var replica = entry.Weapon.GetComponent<HostAuthorityObjectReplica>();
                if (replica.IsHeldByLocalPlayer) return;
                var response = await replica.RequestPickupAsync(TimeSpan.FromSeconds(2));
                if (response.Result.Result == HostObjectResultCode.Success) return;
                LogPrinter.LogWarning($"[밤 아이템] 지급 장착 거절: {response.Result.Result}");
            }
            catch (Exception exception) { LogPrinter.LogException(exception); }
            if (attempt < 2) await Task.Delay(500);
        }
    }

    private void OnLoopChanged(GameLoopChange change)
    {
        if (change.Kind == GameLoopChangeKind.Reset || change.Kind == GameLoopChangeKind.LoopStarted)
            _playerSlots.Clear();
        if (!IsNight) RetireAll();
        if (change.Kind == GameLoopChangeKind.Reset || change.Kind == GameLoopChangeKind.LoopStarted ||
            change.Kind == GameLoopChangeKind.RoundStarted || change.Kind == GameLoopChangeKind.LoopEnded)
            DestroyEntries();
    }

    private void OnWorldChanged(HostWorldContext _) => DestroyEntries();

    private void RetireAll()
    {
        foreach (var entry in _entries.Values)
        {
            if (entry.Retired || entry.Weapon == null) continue;
            entry.Retired = true;
            Release(entry);
        }
    }

    private void Release(Entry entry)
    {
        var replica = entry.Weapon.GetComponent<HostAuthorityObjectReplica>();
        _services.HostWeaponObjects.Expire(entry.Entity, entry.Actor);
        if (replica != null && replica.IsConfigured && _services.HostSession.HasWorld &&
            _services.GameLoop.HasState &&
            _services.HostSession.Accepts(entry.World) &&
            entry.Grant.PlayerIdentifier == _services.UserSession.PlayerId)
            _ = ReleaseAsync(replica);
        (entry.Weapon as IHeldItem)?.DiscardForNightEnd();
        replica?.StopForNightEnd();
        _spawnBinder.ForgetGrantedWeapon(entry.Entity, unregister: false);
    }

    private static async Task ReleaseAsync(HostAuthorityObjectReplica replica)
    {
        try { await replica.RequestNightEndDropAsync(TimeSpan.FromSeconds(2)); }
        catch (Exception exception) { LogPrinter.LogException(exception); }
    }

    private void DestroyEntries()
    {
        RetireAll();
        foreach (var entry in _entries.Values)
        {
            _spawnBinder.ForgetGrantedWeapon(entry.Entity);
            if (entry.Weapon != null) Destroy(entry.Weapon.gameObject);
        }
        _entries.Clear();
    }

    public void DisposeBindings()
    {
        if (!_configured) return;
        _configured = false;
        _services.NightItems.Granted -= OnGranted;
        _services.GameLoop.Changed -= OnLoopChanged;
        _services.HostObjects.ObjectSpawned -= OnSpawned;
        _services.HostSession.WorldChanged -= OnWorldChanged;
        DestroyEntries();
    }

    private void OnDestroy() => DisposeBindings();
}
