using UnityEngine;

/// <summary>발밑이 무엇인지입니다. 발소리 클립을 고르는 데만 씁니다.</summary>
public enum eFootstepSurface
{
    /// <summary>물어볼 바닥이 없거나 아는 표면이 아닙니다. 합성 기본음을 씁니다.</summary>
    Default = 0,
    Grass = 1,
    Dirt = 2,
    Rock = 3,
    Water = 4,
}

/// <summary>
/// 발밑 표면을 가립니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>걸음마다 한 번만 부릅니다.</b> 매 프레임이 아니라 한 걸음(걷기 1.9m·뛰기 2.6m)마다
/// 이므로 레이캐스트 한 번과 <c>GetAlphamaps</c> 한 칸 읽기로 충분합니다. 매 프레임 불렀다면
/// 스플랫맵 읽기가 부담이 됩니다.
/// </para>
/// <para>
/// <b>콜라이더의 재질이 아니라 지형 스플랫맵을 봅니다.</b> 메인맵 바닥은 Unity Terrain
/// 하나이고, 풀·흙·자갈이 <b>같은 콜라이더 위에 텍스처로</b> 칠해져 있습니다. 그래서
/// 콜라이더나 태그로는 구분할 수 없고, 그 지점에서 어느 TerrainLayer 가 가장 진한지를
/// 물어봐야 합니다.
/// </para>
/// <para>
/// <b>Terrain 을 캐시하지 않고 레이캐스트가 맞힌 것을 씁니다.</b> 이 프로젝트에는 Terrain 이
/// 여러 개입니다(<c>VillageTerrain</c>·<c>WetlandTerrain</c>·<c>OrganicGroundTerrain</c>·
/// 개울숲). <c>Terrain.activeTerrain</c> 은 그중 하나만 돌려주므로, 다른 지형에 서 있으면
/// 엉뚱한 스플랫맵을 읽습니다.
/// </para>
/// </remarks>
public static class FootstepSurface
{
    /// <summary>발 위에서 이만큼(m) 위에서 아래로 쏩니다. 경사에서 발이 살짝 묻힙니다.</summary>
    private const float ProbeStart = 0.35f;

    /// <summary>쏘는 길이(m)입니다. 이보다 먼 바닥은 밟고 있는 것이 아닙니다.</summary>
    private const float ProbeLength = 1.4f;

    /// <summary>물에 잠겼다고 볼 반경(m)입니다. 발목 정도만 봅니다.</summary>
    private const float WaterCheckRadius = 0.25f;

    private static readonly RaycastHit[] Hits = new RaycastHit[8];

    private static int _waterMask = -1;

    /// <summary>
    /// 이 자리의 표면입니다. 모르면 <see cref="eFootstepSurface.Default"/> 입니다.
    /// </summary>
    /// <param name="footPosition">발이 닿은 자리(캐릭터 루트 위치)입니다.</param>
    /// <param name="self">자기 콜라이더를 맞히지 않으려고 넘기는 루트입니다.</param>
    public static eFootstepSurface Resolve(Vector3 footPosition, Transform self)
    {
        // 물이 먼저입니다. 얕은 물은 바닥 위에 겹쳐 있어, 아래로 쏘면 물이 아니라 그 밑의
        // 지형이 맞습니다. 트리거일 수 있으므로 Collide 로 봅니다.
        if (IsInWater(footPosition)) return eFootstepSurface.Water;

        Vector3 origin = footPosition + Vector3.up * ProbeStart;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, Hits, ProbeLength,
            ~0, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        Terrain terrain = null;
        bool hitSomething = false;

        for (int index = 0; index < count; index++)
        {
            RaycastHit hit = Hits[index];
            if (hit.collider == null) continue;

            // 자기 몸을 맞힌 것은 버립니다. CharacterController 의 캡슐이 발 아래까지
            // 내려와 있어 그대로 두면 항상 자기 자신이 가장 가깝습니다.
            if (self != null && hit.collider.transform.IsChildOf(self)) continue;

            if (hit.distance >= nearest) continue;

            nearest = hit.distance;
            hitSomething = true;
            terrain = hit.collider.GetComponent<Terrain>();
        }

        if (!hitSomething) return eFootstepSurface.Default;

        // 지형이 아니면(집 바닥·이젤 받침·다리) 아는 표면이 아닙니다. 기본음으로 둡니다 —
        // 나무·타일 클립을 붙일 자리는 eSfxId 210 부터 비어 있습니다.
        return terrain != null
            ? FromTerrain(terrain, footPosition)
            : eFootstepSurface.Default;
    }

    private static bool IsInWater(Vector3 position)
    {
        if (_waterMask == -1)
        {
            int layer = LayerMask.NameToLayer("Water");
            _waterMask = layer >= 0 ? 1 << layer : 0;
        }

        return _waterMask != 0 && Physics.CheckSphere(position, WaterCheckRadius, _waterMask,
            QueryTriggerInteraction.Collide);
    }

    /// <summary>
    /// 그 지점에서 가장 진한 TerrainLayer 를 찾아 표면으로 바꿉니다.
    /// </summary>
    /// <remarks>
    /// 한 칸(1x1)만 읽습니다. 전체 알파맵을 받으면 지형 하나가 수 MB 라 걸음마다 읽을 수
    /// 없습니다.
    /// </remarks>
    private static eFootstepSurface FromTerrain(Terrain terrain, Vector3 position)
    {
        TerrainData data = terrain.terrainData;
        if (data == null || data.alphamapLayers == 0) return eFootstepSurface.Default;

        Vector3 local = position - terrain.transform.position;
        Vector3 size = data.size;
        if (size.x <= 0f || size.z <= 0f) return eFootstepSurface.Default;

        int x = Mathf.Clamp(
            Mathf.FloorToInt(local.x / size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
        int z = Mathf.Clamp(
            Mathf.FloorToInt(local.z / size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);

        float[,,] maps = data.GetAlphamaps(x, z, 1, 1);

        int dominant = 0;
        float best = -1f;
        for (int layer = 0; layer < data.alphamapLayers; layer++)
        {
            float weight = maps[0, 0, layer];
            if (weight <= best) continue;
            best = weight;
            dominant = layer;
        }

        TerrainLayer[] layers = data.terrainLayers;
        if (layers == null || dominant >= layers.Length || layers[dominant] == null)
            return eFootstepSurface.Default;

        return FromLayerName(layers[dominant].name);
    }

    /// <summary>
    /// TerrainLayer 이름으로 표면을 정합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>이름으로 가리는 이유</b>: 레이어를 에셋 참조로 묶어 두면 지형을 다시 칠하거나
    /// 레이어 순서를 바꿀 때마다 표를 손봐야 합니다. 이름 조각으로 보면 새 레이어를 추가해도
    /// 대개 알아서 맞습니다.
    /// </para>
    /// <para>
    /// <b>메인맵의 넷만 보고 규칙을 짜면 모자랍니다.</b> 이 프로젝트에는 지형이 여섯 개
    /// (<c>OrganicGroundTerrain</c>·<c>VillageTerrain</c>·<c>WetlandTerrain</c>·
    /// <c>DuelArenaTerrain</c>·<c>Creek_ReferenceTerrain</c>·<c>WillowVillage_Terrain</c>)이고
    /// 레이어는 모두 13종입니다. 처음에 <c>Ground_*</c> 넷만 보고 규칙을 짰다가
    /// <c>Flowers</c>·<c>Leaves</c>·<c>Pebbles</c> 셋이 기본음으로 떨어졌습니다 — 마을과
    /// 결투장의 상당 면적이 그 셋입니다.
    /// </para>
    /// <para>
    /// <b><c>leaf</c> 와 <c>leaves</c> 는 다릅니다.</b> 실제 레이어 이름이
    /// <c>layer_LeavesLeaves_normals...</c> 라 <c>leaf</c> 로는 안 걸립니다. 어간
    /// <c>leav</c> 로 봅니다.
    /// </para>
    /// <para>
    /// 순서가 뜻을 정합니다 — <c>Pebbles_Sand</c> 처럼 두 낱말이 겹치는 이름은 먼저 걸리는
    /// 쪽이 이깁니다. 조약돌이 섞인 모래는 바위 쪽 소리가 더 그럴듯해서 Rock 을 앞에 둡니다.
    /// </para>
    /// </remarks>
    private static eFootstepSurface FromLayerName(string layerName)
    {
        if (string.IsNullOrEmpty(layerName)) return eFootstepSurface.Default;

        string name = layerName.ToLowerInvariant();

        if (name.Contains("meadow") || name.Contains("grass") || name.Contains("moss") ||
            name.Contains("flower"))
            return eFootstepSurface.Grass;

        if (name.Contains("gravel") || name.Contains("rock") || name.Contains("stone") ||
            name.Contains("cliff") || name.Contains("slate") || name.Contains("pebble"))
            return eFootstepSurface.Rock;

        if (name.Contains("earth") || name.Contains("dirt") || name.Contains("soil") ||
            name.Contains("leaf") || name.Contains("leav") || name.Contains("mud") ||
            name.Contains("sand"))
            return eFootstepSurface.Dirt;

        return eFootstepSurface.Default;
    }

    /// <summary>표면과 걸음걸이에 맞는 소리 번호입니다.</summary>
    public static eSfxId ToSfxId(eFootstepSurface surface, bool running)
    {
        switch (surface)
        {
            case eFootstepSurface.Grass:
                return running ? eSfxId.PLAYER_FOOTSTEP_RUN_GRASS : eSfxId.PLAYER_FOOTSTEP_WALK_GRASS;
            case eFootstepSurface.Dirt:
                return running ? eSfxId.PLAYER_FOOTSTEP_RUN_DIRT : eSfxId.PLAYER_FOOTSTEP_WALK_DIRT;
            case eFootstepSurface.Rock:
                return running ? eSfxId.PLAYER_FOOTSTEP_RUN_ROCK : eSfxId.PLAYER_FOOTSTEP_WALK_ROCK;
            case eFootstepSurface.Water:
                return running ? eSfxId.PLAYER_FOOTSTEP_RUN_WATER : eSfxId.PLAYER_FOOTSTEP_WALK_WATER;
            default:
                return running ? eSfxId.PLAYER_FOOTSTEP_RUN : eSfxId.PLAYER_FOOTSTEP_WALK;
        }
    }
}
