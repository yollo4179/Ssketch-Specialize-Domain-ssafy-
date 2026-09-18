using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 등수별 아이템(완전판 §... 1등 자물쇠/2등 전기충격기/3등 권총/4등 RPG) 중 자물쇠를 뺀
/// 나머지 세 무기를 스폰 지점 근처에 주울 수 있게 배치하고, Main Camera에
/// <see cref="CameraShake"/>를 답니다. 정식 등수 드래프트 시스템은 아직 없어 지금은
/// 누구나 주울 수 있는 월드 아이템으로 둡니다 — 드래프트가 생기면 스폰 방식만 바뀌고
/// 무기 자체 로직은 그대로 재사용됩니다.
///
/// ASSET_분류기준문서 분류: 월드 무기 픽업(테이저/클럽/권총/바주카)은 "한 번 또는 드물게
/// 생성"되는 오브젝트라 PrefabFactory.Create()로 만듭니다. 반면 로켓과 이펙트(트레이서/
/// 머즐플래시/임팩트/폭발 파츠)는 Pool.md가 명시한 "총알/투사체/이펙트" — 반복 생성-제거
/// 대상이라 PoolScope로 관리합니다.
/// </summary>
public static class CombatSliceBootstrap
{
    public static void EnsureBuilt(PoolScope poolScope, PrefabFactory prefabs,
        MapLayoutConfig layout, WeaponCatalog weapons)
    {
        PrepareSharedCombat(poolScope);

        // 픽업 자리는 MapLayoutConfig가 정한다. 예전에는 스폰 바로 뒤(z = -2.5)에 네 개를
        // 일렬로 하드코딩해 두어 중앙이 꽉 찼고, 버튼·콘솔과의 간격도 검증되지 않았다.
        // 이제 버튼(180·225·300도)과 더미(45·135·315도)를 피한 링 위에 놓이고,
        // 간격이 좁아지면 설정 검증기가 인스펙터에서 경고한다.
        SpawnWeaponPickups(poolScope, prefabs, layout, weapons, onlyPistolAndClub: false);

        // 더미 표적(DUMMY_TARGET)은 더 이상 배치하지 않습니다.
        //
        // 호스트 권위로 넘어가면서 넉백·기절의 대상은 호스트가 확정한 <b>실제 플레이어
        // Entity</b>가 되었습니다. 배회하는 로컬 더미는 아무에게도 동기화되지 않으므로
        // 내 화면에서만 날아가고, 그 결과를 보고 "넉백이 된다"고 판단하면 실제 네트워크
        // 경로의 문제를 놓칩니다.
        //
        // 인게임 검증은 <c>HostAuthorityLoopbackHost</c>로 합니다 — 실제 소켓으로 2000을
        // 받고 2003·2710를 돌려주므로, 화면에서 움직이는 것이 곧 wire가 도는 증거입니다.
        // 배치 각도(<c>MapLayoutConfig.DummyAnglesDeg</c>)는 무기 픽업 링이 그 자리를
        // 피해 배치되도록 계속 참조하므로 남겨 둡니다.

        if (Object.FindFirstObjectByType<NukeButton>() == null)
        {
            // 다른 설치물과 안 겹치는 자리. 반경·각도는 MapLayoutConfig가 들고 있고,
            // 겹침 여부는 그쪽 검증기가 본다 — 폭탄 목표점(NukeStrike._targetPoint)은
            // 원점(마을 중앙)이라 버튼 자신은 그 폭발 반경 안이지만 마을 중앙보다는
            // 떨어진 곳에 둔다.
            Vector3 buttonPosition = MapLayoutConfig.PositionOnRing(
                layout.NukeButtonRadius, layout.NukeButtonAngleDeg);
            GameObject button = prefabs.Create(ePrefabId.NUKE_BUTTON, buttonPosition, Quaternion.identity);
            button.GetComponent<NukeButton>().Configure(poolScope);
        }
    }

    /// <summary>
    /// 실제 방 참가자끼리 몇 가지 무기만 확인하기 위한 제한된 인게임 구성입니다.
    /// 나머지 카탈로그 무기와 핵 버튼은 생성하지 않습니다.
    /// </summary>
    /// <remarks>
    /// 카탈로그 전체(20종)를 깔면 링이 무기로 가득 차 그림 배달 동선을 가립니다. 그래서
    /// 확인하려는 것만 골라 놓습니다 — 여기 한 줄을 더하는 것이 무기를 인게임에서
    /// 만져 보는 방법입니다.
    /// </remarks>
    public static void EnsurePistolAndClubTestBuilt(
        PoolScope poolScope,
        PrefabFactory prefabs,
        MapLayoutConfig layout,
        WeaponCatalog weapons)
    {
        PrepareSharedCombat(poolScope);
        SpawnTestPickupIfMissing(poolScope, prefabs, ePrefabId.PICKUP_CLUB,
            layout.ItemPickupPosition(2), weapons);
        SpawnTestPickupIfMissing(poolScope, prefabs, ePrefabId.PICKUP_PISTOL,
            layout.ItemPickupPosition(3), weapons);

        // 바주카는 전용 프리팹(BazookaWeapon)과 로켓 Pool 을 그대로 씁니다.
        SpawnTestPickupIfMissing(poolScope, prefabs, ePrefabId.PICKUP_BAZOOKA,
            layout.ItemPickupPosition(4), weapons);

        // 스턴건은 전용 프리팹이 없습니다. 공용 픽업에 카탈로그 정의를 얹는 쪽이
        // 이 프로젝트의 규약입니다(PICKUP_CATALOG_WEAPON 주석 참고).
        SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, StunGunDisplayName,
            layout.ItemPickupPosition(5));

        // 섬광탄·연막탄도 전용 프리팹 없이 공용 픽업 + 카탈로그 정의로 동작합니다.
        SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, FlashbangDisplayName,
            layout.ItemPickupPosition(6));
        SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, SmokeGrenadeDisplayName,
            layout.ItemPickupPosition(7));

        // 함정은 <b>배포하지 않습니다.</b> 팀 결정으로 아이템 목록에서 빠졌습니다.
        //
        // 구현은 그대로 남겨 둡니다(eTrapKind · TrapDevice · TrapTriggerWatcher ·
        // TrapDarknessEffect, CatalogWeapon 의 함정 모드). 다시 쓰기로 하면 아래 한 줄을
        // 되살리면 되고, 카탈로그의 함정 3종 정의와 번호도 그대로 예약되어 있습니다.
        //
        // SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, VisionTrapDisplayName,
        //     layout.ItemPickupPosition(8));
    }

    /// <summary>인게임 테스트로 깔아 두는 카탈로그 무기의 이름입니다. 카탈로그의
    /// DisplayName 과 <b>정확히</b> 같아야 합니다 — 이름이 어긋나면 조용히 안 깔립니다.</summary>
    private const string StunGunDisplayName = "스턴건";
    private const string FlashbangDisplayName = "섬광탄";
    private const string SmokeGrenadeDisplayName = "연막탄";

    /// <summary>
    /// 함정 아이템의 이름입니다. <b>지금은 배포하지 않습니다</b> — 위 배치 코드가 주석으로
    /// 남아 있고, 되살릴 때 쓰는 이름이라 상수는 남겨 둡니다.
    /// </summary>
    private const string VisionTrapDisplayName = "시야 방해 함정";

    /// <summary>
    /// 카탈로그에서 이름으로 하나를 찾아 공용 픽업으로 깔아 둡니다.
    /// </summary>
    /// <remarks>
    /// 이미 같은 무기가 깔려 있으면 건너뜁니다. 플레이어가 주워서 다른 데 놓아둔 것을
    /// "없다"고 보고 또 만들면 맵에 무기가 늘어납니다.
    /// </remarks>
    private static void SpawnCatalogPickupIfMissing(
        PoolScope poolScope,
        PrefabFactory prefabs,
        WeaponCatalog weapons,
        string displayName,
        Vector3 position)
    {
        if (weapons == null) return;

        WeaponDefinition definition = null;
        for (int i = 0; i < weapons.Count; i++)
        {
            WeaponDefinition candidate = weapons.Get(i);
            if (candidate != null && candidate.DisplayName == displayName)
            {
                definition = candidate;
                break;
            }
        }

        if (definition == null)
        {
            LogPrinter.LogWarning($"[전투] 카탈로그에 '{displayName}' 이(가) 없어 배치하지 못했습니다.");
            return;
        }

        foreach (CatalogWeapon existing in
            Object.FindObjectsByType<CatalogWeapon>(FindObjectsSortMode.None))
        {
            if (existing.WeaponDisplayName == displayName) return;
        }

        GameObject pickup = SpawnPickup(prefabs, ePrefabId.PICKUP_CATALOG_WEAPON, position);
        CatalogWeapon weapon = pickup.GetComponent<CatalogWeapon>();
        weapon.Configure(definition);
        weapon.Configure(poolScope);

        // 함정이면 세 종류의 정의를 모두 넘깁니다. 하나만 넘기면 휠 전환이 돌 곳이
        // 없어 한 종류만 쓰는 아이템이 됩니다.
        if (definition.TrapKind != eTrapKind.None) weapon.ConfigureTraps(weapons);
    }

    private static void SpawnTestPickupIfMissing(PoolScope poolScope, PrefabFactory prefabs,
        ePrefabId id, Vector3 position, WeaponCatalog weapons)
    {
        if (id == ePrefabId.PICKUP_PISTOL && Object.FindFirstObjectByType<HitscanGun>() != null)
            return;

        if (id == ePrefabId.PICKUP_BAZOOKA && Object.FindFirstObjectByType<BazookaWeapon>() != null)
            return;

        if (id == ePrefabId.PICKUP_CLUB)
        {
            PickupStunWeapon[] meleeWeapons =
                Object.FindObjectsByType<PickupStunWeapon>(FindObjectsSortMode.None);
            for (int i = 0; i < meleeWeapons.Length; i++)
                if (meleeWeapons[i].ItemPrefabId == ePrefabId.PICKUP_CLUB) return;
        }

        SpawnLegacyPickup(poolScope, prefabs, id, position, weapons);
    }

    public static void PrepareSharedCombat(PoolScope poolScope)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.GetComponent<CameraShake>() == null)
        {
            mainCamera.gameObject.AddComponent<CameraShake>();
        }

        RegisterPools(poolScope);
    }

    /// <summary>
    /// 카탈로그의 무기를 전부 링 위에 놓습니다.
    ///
    /// 전용 프리팹이 지정된 넷(테이저/클럽/권총/바주카)은 그 프리팹을 그대로 쓰고, 나머지는
    /// 공용 픽업 프리팹에 <see cref="CatalogWeapon"/>을 붙여 정의대로 굴립니다 — 그래야
    /// 무기를 하나 더 넣을 때 프리팹을 새로 만들지 않고 카탈로그에 한 줄만 추가하면 됩니다.
    ///
    /// 이미 무기가 배치돼 있으면(씬 재진입 등) 통째로 건너뜁니다. 하나씩 확인하면 플레이어가
    /// 주워서 다른 데 놓아둔 무기를 "없다"고 판단해 중복 생성하게 됩니다.
    /// </summary>
    private static void SpawnWeaponPickups(
        PoolScope poolScope,
        PrefabFactory prefabs,
        MapLayoutConfig layout,
        WeaponCatalog weapons,
        bool onlyPistolAndClub)
    {
        if (Object.FindFirstObjectByType<PickupStunWeapon>() != null
            || Object.FindFirstObjectByType<CatalogWeapon>() != null)
        {
            return;
        }

        if (weapons == null || weapons.Count == 0)
        {
            LogPrinter.LogWarning("[전투] WeaponCatalog가 없어 무기를 배치하지 못했습니다. "
                             + "InGameEntryPoint의 Weapon Catalog 칸을 확인하세요.");
            return;
        }

        for (int i = 0; i < weapons.Count; i++)
        {
            WeaponDefinition weapon = weapons.Get(i);
            if (weapon == null) continue;
            if (onlyPistolAndClub &&
                weapon.LegacyPickupId != ePrefabId.PICKUP_PISTOL &&
                weapon.LegacyPickupId != ePrefabId.PICKUP_CLUB)
            {
                continue;
            }

            Vector3 position = layout.ItemPickupPosition(i);

            if (weapon.LegacyPickupId != ePrefabId.NONE)
            {
                SpawnLegacyPickup(poolScope, prefabs, weapon.LegacyPickupId, position, weapons);
                continue;
            }

            GameObject pickup = SpawnPickup(prefabs, ePrefabId.PICKUP_CATALOG_WEAPON, position);
            CatalogWeapon catalogWeapon = pickup.GetComponent<CatalogWeapon>();
            catalogWeapon.Configure(weapon);
            catalogWeapon.Configure(poolScope);  // 탄도(FX_TRACER) 대여용
        }
    }

    /// <summary>전용 스크립트가 붙은 기존 픽업입니다. Configure의 인자가 서로 달라
    /// 한 줄로 못 묶고 종류별로 나눕니다.</summary>
    private static void SpawnLegacyPickup(PoolScope poolScope, PrefabFactory prefabs,
        ePrefabId id, Vector3 position, WeaponCatalog weapons)
    {
        GameObject pickup = SpawnPickup(prefabs, id, position);

        PickupStunWeapon melee = pickup.GetComponent<PickupStunWeapon>();
        if (melee != null) melee.Configure(poolScope);

        HitscanGun gun = pickup.GetComponent<HitscanGun>();
        if (gun != null) gun.Configure(poolScope);

        BazookaWeapon bazooka = pickup.GetComponent<BazookaWeapon>();
        if (bazooka != null) bazooka.Configure(poolScope);

        ApplyCatalogTuning(pickup, id, weapons);
    }

    /// <summary>서버 배정용 무기를 생성하고 기존 카탈로그 수치·풀을 적용합니다.</summary>
    public static Component CreateGrantedWeapon(PoolScope poolScope, PrefabFactory prefabs,
        WeaponDefinition definition, Vector3 position)
    {
        var pickup = prefabs.Create(definition.LegacyPickupId != ePrefabId.NONE
            ? definition.LegacyPickupId : ePrefabId.PICKUP_CATALOG_WEAPON, position, Quaternion.identity);
        if (pickup.TryGetComponent<CatalogWeapon>(out var catalog))
        {
            catalog.Configure(definition);
            catalog.Configure(poolScope);
            return catalog;
        }
        if (pickup.TryGetComponent<PickupStunWeapon>(out var melee)) melee.Configure(poolScope);
        if (pickup.TryGetComponent<HitscanGun>(out var gun)) gun.Configure(poolScope);
        if (pickup.TryGetComponent<BazookaWeapon>(out var bazooka)) bazooka.Configure(poolScope);
        foreach (var component in pickup.GetComponents<MonoBehaviour>())
        {
            if (component is ICatalogTunedWeapon tuned) tuned.ApplyCatalogDefinition(definition);
            if (component is IHeldItem) return component;
        }
        Object.Destroy(pickup);
        throw new System.InvalidOperationException("지급 프리팹에 IHeldItem이 없습니다.");
    }

    /// <summary>
    /// 전용 프리팹의 수치를 카탈로그 값으로 맞춥니다.
    /// </summary>
    /// <remarks>
    /// 무기 종류를 묻지 않습니다 — <see cref="ICatalogTunedWeapon"/> 하나만 봅니다.
    /// 종류를 물으면 무기가 늘 때마다 여기에 갈래가 생기고, 하나를 빠뜨리면 그 무기만
    /// 조용히 프리팹의 옛 값을 씁니다.
    ///
    /// 카탈로그에 해당 항목이 없으면 아무것도 하지 않습니다. 카탈로그에 올리지 않은
    /// 실험용 프리팹이 그 경우이고, 그런 무기는 프리팹 값으로 계속 동작해야 합니다.
    /// </remarks>
    private static void ApplyCatalogTuning(GameObject pickup, ePrefabId id, WeaponCatalog weapons)
    {
        if (weapons == null) return;

        ICatalogTunedWeapon tuned = pickup.GetComponent<ICatalogTunedWeapon>();
        if (tuned == null) return;

        tuned.ApplyCatalogDefinition(weapons.FindByLegacyPickup(id));
    }

    /// <summary>Pool.md: "총알/투사체/이펙트"는 반복 생성-제거 대상이라 Pool 대상입니다.
    /// InGameEntryPoint가 이미 만든 PoolScope를 그대로 받아 등록합니다 — PoolManager는
    /// SceneId당 Scope를 하나만 허용하므로 새 Scope를 만들지 않습니다.</summary>
    private static void RegisterPools(PoolScope poolScope)
    {
        if (poolScope == null)
        {
            return;
        }

        if (!poolScope.TryGetPoolInfo(ePrefabId.ROCKET, out _))
        {
            poolScope.Register(ePrefabId.ROCKET, initialCount: 2, expandCount: 2, maxRetainedCount: 6);
        }

        if (!poolScope.TryGetPoolInfo(ePrefabId.FX_TRACER, out _))
        {
            poolScope.Register(ePrefabId.FX_TRACER, initialCount: 6, expandCount: 4, maxRetainedCount: 20);
        }

        // Hovl Studio 이펙트 — 총구 화염/피격은 발사마다 나가는 고빈도 이펙트라 넉넉하게,
        // 로켓 궤적은 로켓 자체 최대치(6개)와 맞춘다.
        if (!poolScope.TryGetPoolInfo(ePrefabId.FX_HOVL_MUZZLE, out _))
        {
            poolScope.Register(ePrefabId.FX_HOVL_MUZZLE, initialCount: 6, expandCount: 4, maxRetainedCount: 16);
        }

        if (!poolScope.TryGetPoolInfo(ePrefabId.FX_HOVL_HIT, out _))
        {
            poolScope.Register(ePrefabId.FX_HOVL_HIT, initialCount: 8, expandCount: 6, maxRetainedCount: 20);
        }

        if (!poolScope.TryGetPoolInfo(ePrefabId.FX_HOVL_PROJECTILE_TRAIL, out _))
        {
            poolScope.Register(ePrefabId.FX_HOVL_PROJECTILE_TRAIL, initialCount: 2, expandCount: 2, maxRetainedCount: 6);
        }

        // VFX Impact — 로켓/핵 폭발의 실제 "터지는" 비주얼. 둘 다 로켓(최대 6개) 규모에
        // 맞춘다 — 핵은 20초 쿨다운이라 동시 발생이 사실상 없다.
        if (!poolScope.TryGetPoolInfo(ePrefabId.FX_VFXIMPACT_EXPLOSION_CORE, out _))
        {
            poolScope.Register(ePrefabId.FX_VFXIMPACT_EXPLOSION_CORE, initialCount: 2, expandCount: 2, maxRetainedCount: 6);
        }

        if (!poolScope.TryGetPoolInfo(ePrefabId.FX_VFXIMPACT_EXPLOSION_RING, out _))
        {
            poolScope.Register(ePrefabId.FX_VFXIMPACT_EXPLOSION_RING, initialCount: 2, expandCount: 2, maxRetainedCount: 6);
        }
    }

    /// <summary>픽업이 바닥에 파묻히지 않게 조금 띄워 놓습니다. 링 좌표(MapLayoutConfig)는
    /// 평면이라 높이가 0이므로 여기서 더합니다.</summary>
    private const float PickupGroundOffset = 0.3f;

    private static GameObject SpawnPickup(PrefabFactory prefabs, ePrefabId id, Vector3 position)
    {
        position.y += PickupGroundOffset;
        return prefabs.Create(id, position, Quaternion.identity);
    }
}
