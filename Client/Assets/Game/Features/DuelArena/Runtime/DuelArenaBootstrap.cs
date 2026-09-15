using UnityEngine;

/// <summary>
/// 결투장을 마을 지하에 세웁니다. 무대는 <b>개울 숲 대기방과 같은 지형</b>입니다.
/// </summary>
/// <remarks>
/// <para>
/// 처음에는 돌 원판 하나를 따로 구워 썼습니다. 지금은 대기방 지형을 그대로 쓰되
/// <b>막이를 꺼서</b> 무대로 만듭니다 — 그 지형은 원래 허공에 뜬 40×40m 섬이고,
/// 가장자리가 끊기는 것을 막이로 가려 둔 것뿐입니다. 막이를 걷으면 <b>걸어 나가면
/// 떨어지는</b> 무대가 됩니다. 그것이 곧 장외패입니다.
/// </para>
/// <para>
/// <b>파생 프리팹을 굽지 않습니다.</b> 막이가 루트 바로 아래 자식으로 분리돼 있어서,
/// 같은 프리팹을 결투장 자리에 세우고 <b>그 인스턴스에서만</b> 끄면 됩니다. 사본을
/// 구우면 대기방이 나중에 손질될 때 결투장만 옛 모습으로 굳고, 같은 지형이 두 벌
/// 저장소에 남습니다.
/// </para>
/// <para>
/// <b>끄는 것이 셋입니다.</b> 산 울타리와 정상 투명벽은 걸어 나가지 못하게 막고,
/// <c>ContinuousFloorSupport</c> 는 <b>최저 지형 아래에 보조 충돌 바닥</b>을 깔아 둡니다
/// (Docs/PREFAB_AUTHORING_RULES). 셋째를 빠뜨리면 떨어져도 그 바닥에 착지해
/// <b>아무도 장외로 잡히지 않고 판이 끝나지 않습니다</b> — 화면상으로는 그냥
/// 결투가 안 끝나는 것으로만 보입니다.
/// </para>
/// <para>
/// 화판과 거울은 <see cref="CreekForestLoungeBootstrap"/> 가 따로 놓습니다. 결투장은
/// 그것을 부르지 않으므로 <b>애초에 서지 않습니다</b> — 껐다 켤 필요가 없습니다.
/// </para>
/// </remarks>
public static class DuelArenaBootstrap
{
    private const string RootName = "DuelArena";

    /// <summary>결투장에서 꺼야 하는 자식들입니다. 이름은 대기방 프리팹의 루트 자식입니다.</summary>
    private static readonly string[] BarrierChildren =
    {
        "Asset_Mountain_Enclosure",
        "Summit_Invisible_Barrier",
        "ContinuousFloorSupport",
    };

    /// <summary>
    /// 이미 서 있으면 아무것도 하지 않습니다. 씬에 손으로 놓아 둔 것과 겹쳐 두 벌이
    /// 세워지는 것을 막습니다.
    /// </summary>
    /// <param name="layout">
    /// 대기방 지형이 들어 있는 배치표입니다(<see cref="WillowCreekLayout.EnvironmentPrefab"/>).
    /// 대기방과 <b>같은 원본</b>을 써야 지형이 손질될 때 결투장도 함께 따라갑니다.
    /// </param>
    public static GameObject EnsureBuilt(WillowCreekLayout layout, DuelArenaConfig config)
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null) return existing;

        if (layout == null || layout.EnvironmentPrefab == null)
        {
            Debug.LogWarning("[DuelArena] 개울 숲 배치표가 없어 결투장을 세우지 않습니다. "
                + "InGameEntryPoint 의 WillowCreek Layout 연결을 확인하십시오.");
            return null;
        }

        // 설정 에셋을 연결하지 않은 씬에서도 뜨게 합니다(PREFAB_AUTHORING_RULES 2-2).
        if (config == null) config = DuelArenaConfig.CreateDefault();

        GameObject arena = Object.Instantiate(
            layout.EnvironmentPrefab, config.Origin, Quaternion.identity);
        arena.name = RootName;

        int opened = OpenBarriers(arena.transform);
        if (opened < BarrierChildren.Length)
        {
            // 하나라도 못 끄면 장외가 안 날 수 있습니다. 조용히 넘어가면 결투가 끝나지
            // 않는 것으로만 보이므로 이름을 찍어 둡니다.
            Debug.LogWarning(
                $"[DuelArena] 막이 {BarrierChildren.Length}개 중 {opened}개만 껐습니다. "
                + "대기방 프리팹의 자식 이름이 바뀌었는지 확인하십시오 — 남은 막이가 "
                + "있으면 밀려나도 떨어지지 않습니다.");
        }

        // 지형 콜라이더가 바로 서 있어야 아래 레이가 맞습니다.
        Physics.SyncTransforms();

        BuildFallCatcher(arena.transform, config);
        return arena;
    }

    /// <summary>
    /// 무대 아래로 떨어진 사람을 받아 주는 그물입니다.
    /// </summary>
    /// <remarks>
    /// 막이를 걷은 섬은 가장자리가 끊기고 아래에 아무 바닥도 없습니다. 받아 주는 것이
    /// 없으면 구경하러 내려온 사람이 <b>무한히 떨어집니다</b>. 결투 중에는
    /// <see cref="DuelArenaStage"/> 가 이 그물을 끕니다 — 살려 두면 떨어진 사람이 다시
    /// 올라와 장외패가 성립하지 않습니다.
    ///
    /// 장외 기준보다 한참 아래에 둡니다. 위에 있으면 떨어지는 도중에 건져 올려져
    /// 아무도 지지 않습니다.
    /// </remarks>
    private static void BuildFallCatcher(Transform parent, DuelArenaConfig config)
    {
        var catcher = new GameObject("FallCatcher");
        catcher.transform.SetParent(parent, false);
        catcher.transform.localPosition = new Vector3(0f, config.EliminationDepth - 20f, 0f);

        var box = catcher.AddComponent<BoxCollider>();
        box.isTrigger = true;

        // 섬보다 훨씬 넓게 폅니다. 밀려난 사람은 옆으로 한참 날아갑니다.
        box.size = new Vector3(config.ArenaRadius * 20f, 6f, config.ArenaRadius * 20f);

        // 받아 준 사람을 섬 한가운데 땅 위에 내려놓습니다. 지형이 기복이 있어 높이는
        // 재야 합니다 — 설정은 XZ 만 정합니다.
        Vector3 arrival = config.ArrivalPoint;
        if (TryGround(arrival, config, out Vector3 ground)) arrival = ground;

        catcher.AddComponent<DuelArenaFallCatcher>().Configure(arrival);
    }

    /// <summary>
    /// 그 XZ 의 발밑을 찾습니다. 기복 있는 지형이라 같은 XZ 라도 높이가 다릅니다.
    /// </summary>
    /// <remarks>
    /// 못 찾으면 false 입니다 — 섬 밖이거나 아직 콜라이더가 서기 전입니다. 그때 원점
    /// 높이를 그냥 쓰면 지형에 파묻히거나 공중에 뜨므로, 부르는 쪽이 알고 넘어가야
    /// 합니다.
    /// </remarks>
    public static bool TryGround(Vector3 point, DuelArenaConfig config, out Vector3 ground)
    {
        ground = point;

        var from = new Vector3(point.x, config.OriginY + 60f, point.z);
        if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 200f,
                ~0, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        // 발이 지면에 박히지 않게 살짝 띄웁니다.
        ground = hit.point + Vector3.up * 0.2f;
        return true;
    }

    /// <summary>
    /// 결투장 인스턴스에서 막이를 끕니다. 끈 개수를 돌려줍니다.
    /// </summary>
    private static int OpenBarriers(Transform arena)
    {
        int opened = 0;
        for (int index = 0; index < BarrierChildren.Length; index++)
        {
            Transform child = arena.Find(BarrierChildren[index]);
            if (child == null) continue;

            child.gameObject.SetActive(false);
            opened++;
        }

        return opened;
    }
}
