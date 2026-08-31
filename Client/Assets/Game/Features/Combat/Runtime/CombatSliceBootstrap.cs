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
    public static void EnsureBuilt(PoolScope poolScope, PrefabFactory prefabs, MapLayoutConfig layout)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.GetComponent<CameraShake>() == null)
        {
            mainCamera.gameObject.AddComponent<CameraShake>();
        }

        RegisterPools(poolScope);

        if (Object.FindFirstObjectByType<PickupStunWeapon>() == null)
        {
            GameObject taser = SpawnPickup(prefabs, ePrefabId.PICKUP_TASER, new Vector3(-1.6f, 0.3f, -2.5f));
            taser.GetComponent<PickupStunWeapon>().Configure(poolScope);

            GameObject club = SpawnPickup(prefabs, ePrefabId.PICKUP_CLUB, new Vector3(-0.8f, 0.3f, -2.5f));
            club.GetComponent<PickupStunWeapon>().Configure(poolScope);
        }

        if (Object.FindFirstObjectByType<HitscanGun>() == null)
        {
            GameObject pistol = SpawnPickup(prefabs, ePrefabId.PICKUP_PISTOL, new Vector3(0.8f, 0.3f, -2.5f));
            pistol.GetComponent<HitscanGun>().Configure(poolScope);
        }

        if (Object.FindFirstObjectByType<BazookaWeapon>() == null)
        {
            GameObject bazooka = SpawnPickup(prefabs, ePrefabId.PICKUP_BAZOOKA, new Vector3(1.6f, 0.3f, -2.5f));
            bazooka.GetComponent<BazookaWeapon>().Configure(poolScope);
        }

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

    private static GameObject SpawnPickup(PrefabFactory prefabs, ePrefabId id, Vector3 position)
    {
        return prefabs.Create(id, position, Quaternion.identity);
    }
}
