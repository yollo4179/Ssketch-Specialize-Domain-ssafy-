using UnityEngine;

/// <summary>
/// 결투장을 마을 지하에 세웁니다.
/// </summary>
/// <remarks>
/// 형상은 <b>프리팹 한 장</b>(<see cref="ePrefabId.DUEL_ARENA"/>)에 들어 있습니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-1). 프리팹은
/// <c>Tools > Duel Arena > 결투장 프리팹 만들기</c> 가 굽습니다. 그래서 이 클래스가 하는
/// 일은 <b>제자리에 놓는 것</b>뿐입니다.
///
/// <see cref="WaitingYardBootstrap"/> 과 같은 자리 규칙입니다 — 마을과 같은 XZ 원점에
/// y 만 내려 둡니다. 다른 점은 <b>둘레를 막지 않는다</b>는 것으로, 밀려 떨어지는 것이
/// 승부이기 때문입니다.
///
/// 장외 판정과 승자 결정은 여기서 하지 않습니다. 이 클래스는 공간만 세웁니다.
/// </remarks>
public static class DuelArenaBootstrap
{
    private const string RootName = "DuelArena";

    /// <summary>
    /// 이미 서 있으면 아무것도 하지 않습니다. 씬에 손으로 놓아 둔 것과 겹쳐 두 벌이
    /// 세워지는 것을 막습니다.
    /// </summary>
    public static GameObject EnsureBuilt(PrefabFactory prefabs, DuelArenaConfig config)
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null) return existing;

        if (prefabs == null)
        {
            Debug.LogWarning("[DuelArena] PrefabFactory 가 없어 결투장을 세우지 않습니다.");
            return null;
        }

        // 설정 에셋을 연결하지 않은 씬에서도 뜨게 합니다(PREFAB_AUTHORING_RULES 2-2).
        if (config == null) config = DuelArenaConfig.CreateDefault();

        GameObject arena;
        try
        {
            arena = prefabs.Create(ePrefabId.DUEL_ARENA, config.Origin, Quaternion.identity);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
            return null;
        }

        if (arena == null)
        {
            Debug.LogWarning("[DuelArena] DUEL_ARENA 프리팹을 만들지 못했습니다. "
                + "PrefabCatalog 등록을 확인하십시오.");
            return null;
        }

        arena.name = RootName;
        BuildFallCatcher(arena.transform, config);

        // 원판 콜라이더가 바로 서 있어야 아래 판정이 첫 프레임부터 맞습니다.
        Physics.SyncTransforms();
        return arena;
    }

    /// <summary>
    /// 원판 아래로 떨어진 사람을 받아 주는 그물입니다.
    /// </summary>
    /// <remarks>
    /// 프리팹이 아니라 여기서 만듭니다. 크기와 높이가 <see cref="DuelArenaConfig"/>의
    /// 장외 기준에서 계산되는 값이라, 프리팹에 구워 두면 수치를 바꿨을 때 그물만 옛
    /// 자리에 남습니다.
    ///
    /// <b>장외 기준보다 한참 아래</b>에 둡니다. 탈락 판정이 먼저 지나가야 하기
    /// 때문입니다 — 그물이 위에 있으면 떨어지는 도중에 건져 올려져 아무도 지지
    /// 않습니다. 결투 중에는 <see cref="DuelArenaStage"/>가 이것을 끕니다.
    /// </remarks>
    private static void BuildFallCatcher(Transform parent, DuelArenaConfig config)
    {
        var catcher = new GameObject("FallCatcher");
        catcher.transform.SetParent(parent, false);
        catcher.transform.localPosition = new Vector3(0f, config.EliminationDepth - 20f, 0f);

        var box = catcher.AddComponent<BoxCollider>();
        box.isTrigger = true;

        // 원판보다 훨씬 넓게 폅니다. 밀려난 사람은 옆으로 한참 날아가므로, 원판 크기에
        // 맞추면 세게 맞은 사람만 그물을 비껴갑니다.
        box.size = new Vector3(config.PlatformRadius * 20f, 6f, config.PlatformRadius * 20f);

        catcher.AddComponent<DuelArenaFallCatcher>().Configure(config.ArrivalPoint);
    }
}
