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
    public static void EnsureBuilt(PoolScope poolScope, PrefabFactory prefabs)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.GetComponent<CameraShake>() == null)
        {
            mainCamera.gameObject.AddComponent<CameraShake>();
        }

        RegisterPools(poolScope);

        if (Object.FindFirstObjectByType<PickupStunWeapon>() == null)
        {
            SpawnPickup(prefabs, ePrefabId.PICKUP_TASER, new Vector3(-1.6f, 0.3f, -2.5f));
            SpawnPickup(prefabs, ePrefabId.PICKUP_CLUB, new Vector3(-0.8f, 0.3f, -2.5f));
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
            SpawnDummyTargets(prefabs);
        }

        if (Object.FindFirstObjectByType<NukeButton>() == null)
        {
            // 그림 스테이션 링(3.2m)/낮밤 콘솔(8m,225도)/더미 스폰(9m,45·135·315도)과
            // 안 겹치는 반경 6m, 300도 자리 — 폭탄 목표점(NukeStrike._targetPoint)은
            // 원점(마을 중앙)이라 버튼 자신은 그 폭발 반경(40m) 안이지만 마을 중앙보다는
            // 떨어진 곳에 둔다.
            Vector3 buttonPosition = new Vector3(3f, 0f, -5.2f);
            GameObject button = prefabs.Create(ePrefabId.NUKE_BUTTON, buttonPosition, Quaternion.identity);
            button.GetComponent<NukeButton>().Configure(poolScope);
        }
    }

    /// <summary>맞으면 StunnableActor를 통해 기절/블라스트 넉백을 실제로 볼 수 있는
    /// 배회형 표적입니다. ASSET_분류기준문서: 죽거나 다시 생성되지 않고 씬 내내 살아있는
    /// 대상이라 몬스터 대역(400~499) ID를 쓰지만 Pool이 아니라 PrefabFactory.Create()로
    /// 만듭니다 — COTTAGE/PAINTING_STATION과 같은 분류(한 번 생성).</summary>
    private static void SpawnDummyTargets(PrefabFactory prefabs)
    {
        // 반경 9m — 그림 스테이션 링(3.2m)과 낮/밤 콘솔(225도, 반경 8m) 바깥이라
        // 스폰 시 겹치지 않는다. y=0 — 더미는 플레이어(UnityChanPlayer)와 같은 발밑
        // 원점 기준(CharacterController center=0.83 방식)이라 0.9가 아니라 0이 지면이다.
        Vector3[] positions =
        {
            new Vector3(6.36f, 0f, 6.36f), // 45도
            new Vector3(-6.36f, 0f, 6.36f), // 135도
            new Vector3(6.36f, 0f, -6.36f), // 315도
        };

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject dummy = prefabs.Create(ePrefabId.DUMMY_TARGET, positions[i], Quaternion.identity);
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

        // FX_SPARK는 연사 머즐플래시/임팩트뿐 아니라 폭발(플래시/불덩이10/잔불16/연기8/
        // 파편 일부)까지 같이 쓰므로 넉넉하게 잡는다.
        if (!poolScope.TryGetPoolInfo(ePrefabId.FX_SPARK, out _))
        {
            poolScope.Register(ePrefabId.FX_SPARK, initialCount: 24, expandCount: 16, maxRetainedCount: 80);
        }

        if (!poolScope.TryGetPoolInfo(ePrefabId.FX_TRACER, out _))
        {
            poolScope.Register(ePrefabId.FX_TRACER, initialCount: 6, expandCount: 4, maxRetainedCount: 20);
        }

        if (!poolScope.TryGetPoolInfo(ePrefabId.FX_CUBE, out _))
        {
            poolScope.Register(ePrefabId.FX_CUBE, initialCount: 8, expandCount: 6, maxRetainedCount: 24);
        }

        if (!poolScope.TryGetPoolInfo(ePrefabId.FX_RING, out _))
        {
            poolScope.Register(ePrefabId.FX_RING, initialCount: 2, expandCount: 2, maxRetainedCount: 6);
        }
    }

    private static GameObject SpawnPickup(PrefabFactory prefabs, ePrefabId id, Vector3 position)
    {
        return prefabs.Create(id, position, Quaternion.identity);
    }
}
