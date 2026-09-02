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
        Camera mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.GetComponent<CameraShake>() == null)
        {
            mainCamera.gameObject.AddComponent<CameraShake>();
        }

        RegisterPools(poolScope);

        // 픽업 자리는 MapLayoutConfig가 정한다. 예전에는 스폰 바로 뒤(z = -2.5)에 네 개를
        // 일렬로 하드코딩해 두어 중앙이 꽉 찼고, 버튼·콘솔과의 간격도 검증되지 않았다.
        // 이제 버튼(180·225·300도)과 더미(45·135·315도)를 피한 링 위에 놓이고,
        // 간격이 좁아지면 설정 검증기가 인스펙터에서 경고한다.
        SpawnWeaponPickups(poolScope, prefabs, layout, weapons);

        if (Object.FindFirstObjectByType<WanderDummyAI>() == null)
        {
            SpawnDummyTargets(prefabs, layout);
        }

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
    /// 카탈로그의 무기를 전부 링 위에 놓습니다.
    ///
    /// 전용 프리팹이 지정된 넷(테이저/클럽/권총/바주카)은 그 프리팹을 그대로 쓰고, 나머지는
    /// 공용 픽업 프리팹에 <see cref="CatalogWeapon"/>을 붙여 정의대로 굴립니다 — 그래야
    /// 무기를 하나 더 넣을 때 프리팹을 새로 만들지 않고 카탈로그에 한 줄만 추가하면 됩니다.
    ///
    /// 이미 무기가 배치돼 있으면(씬 재진입 등) 통째로 건너뜁니다. 하나씩 확인하면 플레이어가
    /// 주워서 다른 데 놓아둔 무기를 "없다"고 판단해 중복 생성하게 됩니다.
    /// </summary>
    private static void SpawnWeaponPickups(PoolScope poolScope, PrefabFactory prefabs,
        MapLayoutConfig layout, WeaponCatalog weapons)
    {
        if (Object.FindFirstObjectByType<PickupStunWeapon>() != null
            || Object.FindFirstObjectByType<CatalogWeapon>() != null)
        {
            return;
        }

        if (weapons == null || weapons.Count == 0)
        {
            Debug.LogWarning("[전투] WeaponCatalog가 없어 무기를 배치하지 못했습니다. "
                             + "InGameEntryPoint의 Weapon Catalog 칸을 확인하세요.");
            return;
        }

        for (int i = 0; i < weapons.Count; i++)
        {
            WeaponDefinition weapon = weapons.Get(i);
            if (weapon == null) continue;

            Vector3 position = layout.ItemPickupPosition(i);

            if (weapon.LegacyPickupId != ePrefabId.NONE)
            {
                SpawnLegacyPickup(poolScope, prefabs, weapon.LegacyPickupId, position);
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
        ePrefabId id, Vector3 position)
    {
        GameObject pickup = SpawnPickup(prefabs, id, position);

        PickupStunWeapon melee = pickup.GetComponent<PickupStunWeapon>();
        if (melee != null) melee.Configure(poolScope);

        HitscanGun gun = pickup.GetComponent<HitscanGun>();
        if (gun != null) gun.Configure(poolScope);

        BazookaWeapon bazooka = pickup.GetComponent<BazookaWeapon>();
        if (bazooka != null) bazooka.Configure(poolScope);
    }

    /// <summary>맞으면 StunnableActor를 통해 기절/블라스트 넉백을 실제로 볼 수 있는
    /// 배회형 표적입니다. ASSET_분류기준문서: 죽거나 다시 생성되지 않고 씬 내내 살아있는
    /// 대상이라 몬스터 대역(400~499) ID를 쓰지만 Pool이 아니라 PrefabFactory.Create()로
    /// 만듭니다 — COTTAGE/PAINTING_STATION과 같은 분류(한 번 생성).</summary>
    private static void SpawnDummyTargets(PrefabFactory prefabs, MapLayoutConfig layout)
    {
        // 반경·각도는 MapLayoutConfig. y=0 — 더미는 플레이어(UnityChanPlayer)와 같은 발밑
        // 원점 기준(CharacterController center=0.83 방식)이라 0.9가 아니라 0이 지면이다.
        IReadOnlyList<float> angles = layout.DummyAnglesDeg;

        for (int i = 0; i < angles.Count; i++)
        {
            Vector3 position = MapLayoutConfig.PositionOnRing(layout.DummyRadius, angles[i]);
            GameObject dummy = prefabs.Create(ePrefabId.DUMMY_TARGET, position, Quaternion.identity);
            dummy.name = "DummyTarget_" + (i + 1);
        }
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
