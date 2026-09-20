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
        // 야구방망이도 공용 픽업 + 카탈로그 정의로 옮겼습니다(양식 통일 2/3).
        // 수치는 옮기기 전 실제 동작 그대로입니다(사거리 2.2 · 넉백 2.2 · 쿨 0.8 ·
        // 기절 2초 · 게이지 15). 명중 이펙트는 전용 프리팹과 같은 FX_HOVL_HIT 입니다.
        SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, ClubDisplayName,
            layout.ItemPickupPosition(2));
        // 권총은 전용 프리팹(HitscanGun)에서 공용 픽업 + 카탈로그 정의로 옮겼습니다.
        // 산탄·반동·화면 흔들림·발사음·탄도 굵기가 전부 카탈로그 값이 되었고, 수치는
        // 옮기기 전 실제 동작을 그대로 복사했습니다(사거리 120 · 탄창 8 · 재장전 1.5).
        SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, PistolDisplayName,
            layout.ItemPickupPosition(3));

        // 로켓런처도 공용 픽업 + 카탈로그 정의로 옮겼습니다(양식 통일 3/3).
        // 로켓 자체는 그대로 전용 투사체(ROCKET Pool · 연기 트레일 · 폭발 연출)를 쓰며,
        // 정의의 PooledProjectileId 가 그것을 지목합니다.
        SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, RocketLauncherDisplayName,
            layout.ItemPickupPosition(4));

        // 스턴건은 전용 프리팹이 없습니다. 공용 픽업에 카탈로그 정의를 얹는 쪽이
        // 이 프로젝트의 규약입니다(PICKUP_CATALOG_WEAPON 주석 참고).
        SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, StunGunDisplayName,
            layout.ItemPickupPosition(5));

        // 섬광탄·연막탄도 전용 프리팹 없이 공용 픽업 + 카탈로그 정의로 동작합니다.
        SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, FlashbangDisplayName,
            layout.ItemPickupPosition(6));
        SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, SmokeGrenadeDisplayName,
            layout.ItemPickupPosition(7));

        // 전기 충격기입니다. 맞히면 한 방에 3초 기절이지만 사거리가 짧고 쿨이 3초입니다.
        //
        // <b>외형은 아직 임시입니다.</b> 카탈로그의 Model 칸이 비어 있어 공용 픽업의
        // 임시 원기둥(지름 0.1 · 높이 0.4)이 그대로 보입니다. 실제 모델이 정해지면
        // 카탈로그 항목의 Model 에 프리팹을 꽂고 ModelScale/Position/Euler 를 눈으로
        // 맞추면 됩니다 — 이 배치 줄과 코드는 건드릴 필요가 없습니다.
        SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, TaserDisplayName,
            layout.ItemPickupPosition(8));

        // 함정은 <b>배포하지 않습니다.</b> 팀 결정으로 아이템 목록에서 빠졌습니다.
        //
        // 구현은 그대로 남겨 둡니다(eTrapKind · TrapDevice · TrapTriggerWatcher ·
        // TrapDarknessEffect, CatalogWeapon 의 함정 모드). 다시 쓰기로 하면 아래 한 줄을
        // 되살리면 되고, 카탈로그의 함정 3종 정의와 번호도 그대로 예약되어 있습니다.
        //
        // SpawnCatalogPickupIfMissing(poolScope, prefabs, weapons, VisionTrapDisplayName,
        //     layout.ItemPickupPosition(9));
    }

    /// <summary>인게임 테스트로 깔아 두는 카탈로그 무기의 이름입니다. 카탈로그의
    /// DisplayName 과 <b>정확히</b> 같아야 합니다 — 이름이 어긋나면 조용히 안 깔립니다.</summary>
    private const string TaserDisplayName = "전기 충격기";
    private const string ClubDisplayName = "야구방망이";
    private const string PistolDisplayName = "권총";
    private const string RocketLauncherDisplayName = "로켓런처";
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

    // SpawnTestPickupIfMissing 은 없앴습니다. 인게임에 까는 6종이 전부 공용 픽업으로
    // 옮겨져 무기 종류를 묻던 중복 검사가 필요 없어졌습니다. 전용 프리팹 경로
    // (SpawnLegacyPickup)는 아직 옮기지 않은 전기 충격기 때문에 남아 있으며,
    // 아래 SpawnWeaponPickups(샌드박스 전체 배치)에서만 쓰입니다.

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
        if (Object.FindFirstObjectByType<CatalogWeapon>() != null)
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

            // 전용 프리팹 분기는 없습니다 — 모든 무기가 공용 픽업 하나로 스폰됩니다.
            // LegacyPickupId 는 이제 <b>아이템 번호</b>로만 쓰입니다
            // (CatalogWeapon.ItemPrefabId → 장착 애니메이션 전환).
            GameObject pickup = SpawnPickup(prefabs, ePrefabId.PICKUP_CATALOG_WEAPON, position);
            CatalogWeapon catalogWeapon = pickup.GetComponent<CatalogWeapon>();
            catalogWeapon.Configure(weapon);
            catalogWeapon.Configure(poolScope);  // 탄도(FX_TRACER) 대여용
        }
    }

    /// <summary>
    /// 서버가 배정한 밤 아이템을 무기 오브젝트로 만듭니다.
    /// </summary>
    /// <remarks>
    /// 전용 프리팹 분기가 없습니다 — 구현된 무기가 전부 공용 픽업 + 카탈로그 정의로
    /// 통일되어, 정의만 주면 종류를 묻지 않고 만들 수 있습니다. 예전에는 LegacyPickupId
    /// 로 전용 프리팹을 고른 뒤 종류별로 Configure 를 나눠 불렀는데, 그 프리팹들은
    /// 이제 없습니다(PrefabCatalog 의 603~606 항목도 함께 제거).
    /// </remarks>
    public static Component CreateGrantedWeapon(PoolScope poolScope, PrefabFactory prefabs,
        WeaponDefinition definition, Vector3 position)
    {
        if (definition == null) throw new System.ArgumentNullException(nameof(definition));

        GameObject pickup = SpawnPickup(prefabs, ePrefabId.PICKUP_CATALOG_WEAPON, position);
        CatalogWeapon catalog = pickup.GetComponent<CatalogWeapon>();
        if (catalog == null)
        {
            Object.Destroy(pickup);
            throw new System.InvalidOperationException(
                "공용 픽업 프리팹에 CatalogWeapon 이 없습니다.");
        }

        catalog.Configure(definition);
        catalog.Configure(poolScope);
        return catalog;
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
