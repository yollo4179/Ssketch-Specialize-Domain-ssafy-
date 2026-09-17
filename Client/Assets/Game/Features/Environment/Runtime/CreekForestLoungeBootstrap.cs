using UnityEngine;

/// <summary>
/// 개울 숲에 화판과 거울을 놓습니다. 대기 마당이 하던 일을 이 숲이 대신 맡습니다.
///
/// 대기 마당(<see cref="WaitingYardBootstrap"/>)은 평평한 원판에 산을 둘러 세운 임시
/// 공간이었습니다. 같은 기능을 이미 지형이 잡힌 숲에 옮기면 공간을 하나 덜 들고 갈 수
/// 있습니다 — 마당의 바닥·산·조명은 숲에 이미 있는 것들입니다.
///
/// 수치는 <see cref="WaitingYardConfig"/> 를 그대로 씁니다. 거울이 맡을 캐릭터 목록과
/// 두 링의 반지름이 거기 있고, 두 벌로 나누면 한쪽만 고쳐 어긋나기 때문입니다.
///
/// <b>지형에 맞춰 앉힙니다.</b> 마당은 바닥이 평면이라 링 위 좌표를 그대로 썼지만, 숲은
/// 개울과 비탈이 있어 그대로 놓으면 물에 잠기거나 공중에 뜹니다. 이상적인 링 좌표
/// 둘레에서 <b>평평하고 물길이 아닌 자리</b>를 찾아 내려놓습니다.
/// </summary>
public static class CreekForestLoungeBootstrap
{
    private const string RootName = "CreekForestLounge";

    public static GameObject EnsureBuilt(
        PrefabFactory prefabs,
        WaitingYardConfig config,
        PlayerAnimationConfig animationConfig,
        PlayerMovementConfig movementConfig,
        GameObject forest,
        CharacterSkinCatalog skinCatalog = null)
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null) return existing;

        if (prefabs == null || forest == null) return null;
        if (config == null) config = WaitingYardConfig.CreateDefault();

        var terrain = forest.GetComponentInChildren<TerrainCollider>(true);
        if (terrain == null)
        {
            LogPrinter.LogWarning("[CreekLounge] 숲에 지형 콜라이더가 없어 화판·거울을 놓지 않습니다.");
            return null;
        }

        Vector3 origin = forest.transform.position;
        var root = new GameObject(RootName);
        root.transform.position = origin;

        float median = MedianGroundHeight(terrain, origin);

        BuildEasels(prefabs, config, root.transform, terrain, origin, median);
        BuildMirrors(prefabs, config, animationConfig, movementConfig,
            root.transform, terrain, origin, median, skinCatalog);

        return root;
    }

    private static void BuildEasels(
        PrefabFactory prefabs, WaitingYardConfig config, Transform parent,
        TerrainCollider terrain, Vector3 origin, float median)
    {
        int count = Mathf.Max(1, config.EaselCount);
        for (int i = 0; i < count; i++)
        {
            float angle = WaitingYardConfig.RingAngleDeg(i, count);
            if (!TryFindSpot(terrain, origin, median, config.EaselRingRadius, angle, out Vector3 spot))
            {
                LogPrinter.LogWarning($"[CreekLounge] 화판 {i}: 앉힐 평지를 못 찾았습니다.");
                continue;
            }

            GameObject easel = prefabs.Create(ePrefabId.PAINTING_STATION, spot, FacingCenter(spot, origin));
            if (easel == null) continue;
            easel.name = $"CreekEasel_{i}";
            easel.transform.SetParent(parent, true);
            MakeFreeDraw(easel);
        }
    }

    private static void BuildMirrors(
        PrefabFactory prefabs, WaitingYardConfig config,
        PlayerAnimationConfig animationConfig, PlayerMovementConfig movementConfig,
        Transform parent, TerrainCollider terrain, Vector3 origin, float median,
        CharacterSkinCatalog skinCatalog)
    {
        ePrefabId[] skins = config.MirrorSkins;
        if (skins == null || skins.Length == 0)
        {
            LogPrinter.LogWarning("[CreekLounge] 설정에 거울용 캐릭터가 없습니다.");
            return;
        }

        for (int i = 0; i < skins.Length; i++)
        {
            float angle = WaitingYardConfig.RingAngleDeg(i, skins.Length);
            if (!TryFindSpot(terrain, origin, median, config.MirrorRingRadius, angle, out Vector3 spot))
            {
                LogPrinter.LogWarning($"[CreekLounge] 거울 {i}({skins[i]}): 앉힐 평지를 못 찾았습니다.");
                continue;
            }

            GameObject mirror = prefabs.Create(ePrefabId.SKIN_MIRROR, spot, FacingCenter(spot, origin));
            if (mirror == null) continue;
            mirror.name = $"CreekMirror_{skins[i]}";
            mirror.transform.SetParent(parent, true);

            var skinMirror = mirror.GetComponent<SkinMirror>();
            if (skinMirror == null)
            {
                LogPrinter.LogWarning($"[CreekLounge] {mirror.name} 에 SkinMirror 가 없습니다.");
                continue;
            }

            skinMirror.Configure(prefabs, skins[i], DisplayNameOf(skins[i]),
                animationConfig, movementConfig, skinCatalog);
        }
    }

    /// <summary>
    /// 연습용 화판으로 바꿉니다. 기본 화판은 <b>낮 페이즈이고 내 집 화판일 때만</b>
    /// 열리는데, 이 숲은 게임이 도는 곳이 아니라 그 조건이 영영 성립하지 않습니다.
    /// 대기 마당 화판도 같은 이유로 <c>_freeDraw</c> 가 켜져 있었습니다 — 프리팹
    /// 원본은 꺼져 있으므로 세울 때마다 켜 줘야 합니다.
    /// </summary>
    private static void MakeFreeDraw(GameObject easel)
    {
        var painting = easel.GetComponentInChildren<PaintingEasel>(true);
        if (painting == null)
        {
            LogPrinter.LogWarning($"[CreekLounge] {easel.name} 에 PaintingEasel 이 없습니다.");
            return;
        }

        painting.SetFreeDraw(true);
    }

    /// <summary>거울·화판이 숲 한가운데를 바라보게 합니다.</summary>
    private static Quaternion FacingCenter(Vector3 spot, Vector3 origin)
    {
        Vector3 toCenter = new Vector3(origin.x - spot.x, 0f, origin.z - spot.z);
        return toCenter.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(toCenter.normalized, Vector3.up)
            : Quaternion.identity;
    }

    /// <summary>
    /// 이상적인 링 좌표 둘레를 훑어 가장 평평한 자리를 찾습니다. 중앙값보다 크게 낮은
    /// 곳은 개울 바닥이므로 제외합니다 — 물에 잠긴 화판은 쓸 수 없습니다.
    /// </summary>
    private static bool TryFindSpot(
        TerrainCollider terrain, Vector3 origin, float median,
        float radius, float angleDeg, out Vector3 spot)
    {
        float bestScore = float.NegativeInfinity;
        spot = Vector3.zero;

        for (float da = -35f; da <= 35f; da += 5f)
        {
            for (float dr = -2.5f; dr <= 2.5f; dr += 0.5f)
            {
                float a = (angleDeg + da) * Mathf.Deg2Rad;
                float r = radius + dr;
                float x = origin.x + Mathf.Cos(a) * r;
                float z = origin.z + Mathf.Sin(a) * r;

                if (!TryGround(terrain, origin, x, z, out float y, out float normalY)) continue;
                if (normalY < 0.96f) continue;
                if (y < median - 0.6f) continue;

                float score = normalY * 10f - Mathf.Abs(da) * 0.04f - Mathf.Abs(dr) * 0.2f;
                if (score <= bestScore) continue;

                bestScore = score;
                spot = new Vector3(x, y, z);
            }
        }

        return bestScore > float.NegativeInfinity;
    }

    private static float MedianGroundHeight(TerrainCollider terrain, Vector3 origin)
    {
        var heights = new System.Collections.Generic.List<float>();
        for (float x = -14f; x <= 14f; x += 2f)
            for (float z = -14f; z <= 14f; z += 2f)
                if (TryGround(terrain, origin, origin.x + x, origin.z + z, out float y, out _))
                    heights.Add(y);

        if (heights.Count == 0) return origin.y;
        heights.Sort();
        return heights[heights.Count / 2];
    }

    /// <summary>
    /// 지형만 인정합니다. 첫 충돌을 그대로 쓰면 나무 꼭대기나 바위 윗면을 지면으로 읽어
    /// 물건이 공중에 떠 버립니다 — 실제로 승강장이 5m 뜬 적이 있습니다.
    /// </summary>
    private static bool TryGround(
        TerrainCollider terrain, Vector3 origin, float x, float z,
        out float y, out float normalY)
    {
        RaycastHit[] hits = Physics.RaycastAll(
            new Vector3(x, origin.y + 60f, z), Vector3.down, 200f);

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider != terrain) continue;
            y = hits[i].point.y;
            normalY = hits[i].normal.y;
            return true;
        }

        y = 0f;
        normalY = 0f;
        return false;
    }

    /// <summary>거울 안내 문구에 쓰는 이름입니다.</summary>
    private static string DisplayNameOf(ePrefabId skin)
    {
        switch (skin)
        {
            case ePrefabId.LOCAL_PLAYER: return "기본";
            case ePrefabId.LOCAL_PLAYER_CAT: return "고양이";
            case ePrefabId.LOCAL_PLAYER_BLACKCAT: return "검은 고양이";
            case ePrefabId.LOCAL_PLAYER_DOG: return "강아지";
            case ePrefabId.LOCAL_PLAYER_BUNNY: return "토끼";
            case ePrefabId.LOCAL_PLAYER_BUNNY_CONCEPT: return "토끼";
            case ePrefabId.LOCAL_PLAYER_CHICK: return "병아리";
            case ePrefabId.LOCAL_PLAYER_PIG: return "돼지";
            default: return skin.ToString();
        }
    }
}
