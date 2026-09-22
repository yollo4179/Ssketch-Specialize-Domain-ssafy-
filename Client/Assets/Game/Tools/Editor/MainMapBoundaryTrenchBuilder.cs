using UnityEditor;
using UnityEngine;

/// <summary>
/// 맵 테두리를 따라 도는 도랑과, 거기 빠진 사람을 마을 한가운데로 돌려보내는 복귀
/// 영역입니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>왜.</b> 메인 맵에는 낙하 처리가 아예 없었습니다. 산을 넘어간 사람은 받아 줄 것이
/// 없어 영원히 떨어졌습니다. 대기실은 처음부터 <see cref="FallRecoveryZone"/>을 갖고
/// 있었지만 마을은 못 받았습니다.
/// </para>
/// <para>
/// <b>보이지 않는 벽이 아니라 도랑입니다.</b> 벽은 "가면 안 된다"고 말하고 사람은 그것을
/// 시험합니다. 발밑이 끊긴 자리는 "가면 대가가 있다"를 한눈에 말하고, 화면에 글자를 띄울
/// 필요가 없습니다.
/// </para>
/// <para>
/// <b>용암은 걷어냈습니다.</b> 처음에는 맵 아래 900m 짜리 용암 바다였다가, 지평선까지
/// 붉은 바닥이 깔리는 것이 싫어 테두리 띠로 줄였습니다. 그 뒤에도 폭 4m 짜리 틈에서는
/// 빛나는 바닥이 제대로 읽히지 않고 <b>가장자리만 붉게 보여서</b>, 불을 빼고 그냥 돌
/// 틈으로 두기로 했습니다. 경계를 알리는 일은 끊긴 발밑이 이미 하고 있습니다.
/// </para>
/// <para>
/// <b>폭은 한 번의 도움닫기 점프입니다.</b> 점프 높이 1.2m · 중력 -20 이면 체공 0.69초고,
/// 달리기 7m/s 로 <b>4.85m</b> 를 납니다. 도랑을 그보다 조금 좁게(<see cref="TrenchInner"/>
/// ~ <see cref="TrenchOuter"/>) 파서 <b>달리면 간신히 건너고 걸어서 뛰면 빠지게</b>
/// 했습니다(걸음 4m/s 는 2.8m).
/// </para>
/// <para>
/// <b>지형에 실제로 구멍을 뚫습니다.</b> 땅 위에 무언가를 얹는 것으로는 "건넌다"가
/// 성립하지 않습니다 — 그냥 걸어서 지나가게 됩니다. Unity 지형의 구멍은 그리기와 충돌을
/// 함께 없애므로, 건너지 못하면 정말로 빠집니다.
/// </para>
/// </remarks>
public static class MainMapBoundaryTrenchBuilder
{
    private const string Folder = "Assets/Game/Features/Environment/Prefabs/MainVillageNature/Wetlands";
    private const string ConfigFolder = "Assets/Game/Features/Environment/Config";
    private const string GroupName = "Boundary_Trench";

    /// <summary>예전 이름들입니다. 용암 시절에 만든 것을 걷어내기 위해 남겨 둡니다.</summary>
    private static readonly string[] LegacyGroupNames = { "Lava_Sea", "Lava_Rim" };

    /// <summary>
    /// 도랑의 안쪽·바깥쪽 경계입니다. <b>체비셰프 거리</b>(=max(|x|,|z|))로 재므로 지형과
    /// 같은 정사각 테두리가 됩니다. 지형은 ±125 이니 바깥에 5m 턱이 남습니다 — 건너뛴
    /// 사람이 디딜 자리입니다.
    /// </summary>
    private const float TrenchInner = 116f;

    private const float TrenchOuter = 120f;

    /// <summary>도랑 바닥 높이입니다. 테두리 지형이 1.4~2.8m 이니 4~5m 깊이입니다.</summary>
    /// <remarks>
    /// 바닥은 보라고 두는 것이 아니라 <b>아래가 비치지 않게 막으려고</b> 둡니다. 폭 4m
    /// 짜리 틈은 가장자리에 바짝 붙지 않으면 바닥이 눈에 들어오지 않습니다 — 깊이 D 일 때
    /// 눈높이 H 에서 바닥이 보이는 거리는 <b>L ≤ H·W/D</b> 뿐입니다.
    /// </remarks>
    private const float FloorY = -2.5f;

    /// <summary>
    /// 도랑 복귀 영역의 천장입니다. 이 높이 아래로 내려가면 돌려보냅니다.
    /// </summary>
    /// <remarks>
    /// 영역은 도랑 띠만 덮으므로 마을 지형과는 무관하지만, <b>띠 안의 지형 최저점
    /// (1.35m)보다는 낮아야</b> 합니다 — 구멍 가장자리에 걸친 한 뼘의 땅에 서 있는 사람이
    /// 빨려 들어가면 안 됩니다. 위로는 걷거나(2.2m) 뛰어넘는(정점 3.4m) 사람이 한참
    /// 위이므로 닿지 않습니다.
    /// </remarks>
    private const float TrenchCeiling = 0f;

    /// <summary>
    /// 천장을 지난 뒤 <b>더 떨어져야 하는 거리</b>입니다. 도랑은 0 — 천장을 지나는 순간
    /// 곧바로 마을 한가운데로 돌려보냅니다.
    /// </summary>
    /// <remarks>
    /// 0이면 <see cref="FallRecoveryZone.TryGetFallProgress"/> 가 이 영역을 건너뛰므로
    /// <see cref="FallTransitionPresenter"/> 의 원형 암전이 <b>아예 돌지 않습니다</b>.
    ///
    /// <b>연출을 켜 봤다가 도로 껐습니다.</b> 2m 를 줬더니 도랑에 빠진 캐릭터가 그 자리에
    /// 멈춘 것처럼 보였습니다 — 암전이 도는 동안
    /// <c>PlayerActionGate.IsInputSuspended</c> 가 조작을 막는데, 도랑은 깊이가 5m 뿐이라
    /// 연출이 의미를 갖기도 전에 조작만 끊깁니다. 맵 밖 추락(50m)과 달리 여기서는
    /// <b>바로 돌려보내는 편이 낫습니다.</b>
    ///
    /// 맵 밖으로 떨어지는 쪽(<c>MainMapFallRecovery</c>)은 그대로 50m 에 암전을 씁니다.
    /// 그쪽은 실제로 한참 떨어지므로 연출할 시간이 있습니다.
    /// </remarks>
    private const float TrenchFallDepth = 0f;

    /// <summary>도랑에 빠진 사람이 기절해 있는 시간(초).</summary>
    private const float StunSeconds = 10f;

    /// <summary>
    /// 도랑 한 변을 몇 토막으로 나눠 그릴지. 벽 윗변이 지형 높이를 따라가야 해서
    /// 한 토막이 2.5m 쯤 되게 잡았습니다 — 성기면 벽이 땅을 뚫고 나옵니다.
    /// </summary>
    private const int SegmentsPerSide = 96;

    [MenuItem("Tools/Main Map/Build Boundary Trench")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode first.");

        var layout = AssetDatabase.LoadAssetAtPath<MapLayoutConfig>(
            "Assets/Game/Features/Map/Config/MapLayoutConfig.asset");
        string path = AssetDatabase.GetAssetPath(layout.EnvironmentPrefab);
        GameObject map = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Terrain terrain = map.GetComponentInChildren<Terrain>(true);
            if (terrain == null) throw new System.InvalidOperationException("지형을 찾지 못했습니다.");

            int punched = PunchTrench(terrain);
            int removed = ClearProps(map);
            BuildWalls(map, terrain);
            BuildTriggers(map, EnsureTrenchConfig());

            PrefabUtility.SaveAsPrefabAsset(map, path);
            AssetDatabase.SaveAssets();

            Debug.Log($"[BoundaryTrench] 테두리 도랑 {TrenchInner}~{TrenchOuter}m "
                + $"(폭 {TrenchOuter - TrenchInner}m, 달리기 점프 4.85m), 바닥 y={FloorY}, "
                + $"기절 {StunSeconds}초. 지형 구멍 {punched}칸, 떠 있게 될 장식 {removed}개 제거.");
        }
        finally { PrefabUtility.UnloadPrefabContents(map); }
    }

    /// <summary>
    /// 지형에 도랑을 뚫습니다.
    /// </summary>
    /// <remarks>
    /// 구멍 격자는 하이트맵보다 한 칸 작습니다(257 → 256). 250m 를 256 칸으로 나누므로 한
    /// 칸이 0.98m 고, 4m 도랑은 네 칸입니다.
    ///
    /// <b>매번 전부 다시 칠합니다.</b> 지운 칸만 더하면 도랑 위치를 옮겼을 때 예전 구멍이
    /// 남습니다. 이 맵에서 구멍을 쓰는 것은 여기뿐이라 전부 메우고 다시 뚫어도 잃을 것이
    /// 없습니다.
    /// </remarks>
    private static int PunchTrench(Terrain terrain)
    {
        TerrainData data = terrain.terrainData;
        int resolution = data.holesResolution;
        Vector3 origin = terrain.transform.position;
        float cell = data.size.x / resolution;

        // 산 울타리가 도랑을 가로지르는 자리는 뚫지 않습니다 — 아래 주석을 보세요.
        //
        // 프리팹 편집 장면에는 <b>자기만의 물리 장면</b>이 있습니다. 전역 Physics.Raycast 는
        // 여기를 못 보므로 그 장면의 것을 직접 씁니다.
        Physics.SyncTransforms();
        PhysicsScene physics = terrain.gameObject.scene.GetPhysicsScene();

        var holes = new bool[resolution, resolution];
        int punched = 0, blocked = 0;
        for (int z = 0; z < resolution; z++)
        for (int x = 0; x < resolution; x++)
        {
            // 칸 한가운데의 월드 좌표로 판정합니다.
            float worldX = origin.x + (x + 0.5f) * cell;
            float worldZ = origin.z + (z + 0.5f) * cell;
            float chebyshev = Mathf.Max(Mathf.Abs(worldX), Mathf.Abs(worldZ));

            bool inBand = chebyshev >= TrenchInner && chebyshev <= TrenchOuter;
            if (inBand && CoveredByMountain(physics, worldX, worldZ))
            {
                inBand = false;
                blocked++;
            }

            holes[z, x] = !inBand;
            if (inBand) punched++;
        }

        if (blocked > 0)
            Debug.Log($"[BoundaryTrench] 산이 덮은 {blocked}칸은 뚫지 않았습니다.");

        Undo.RegisterCompleteObjectUndo(data, "Punch Boundary Trench");
        data.SetHoles(0, 0, holes);
        EditorUtility.SetDirty(data);
        return punched;
    }

    /// <summary>그 자리를 산 울타리 바위가 덮고 있습니까.</summary>
    /// <remarks>
    /// <b>왜 피해 가는가.</b> 산은 도랑 둘레의 일부를 가로지릅니다. 그 밑을 뚫으면 바위가
    /// 허공에 뜨고, 더 나쁘게는 <b>도랑 안에 설 자리가 생깁니다</b> — 낙하 연출이 도는
    /// 구간에 가만히 서 있게 되어 화면이 어두운 채 멈춥니다
    /// (<see cref="TrenchFallDepth"/>). 막힌 자리는 어차피 바위라 못 지나가므로 경계로서
    /// 하는 일은 그대로입니다.
    ///
    /// <b>콜라이더 bounds 로는 안 됩니다.</b> 처음에 그렇게 쟀더니 둘레의 62% 가 막혔습니다 —
    /// 산은 크고 비스듬한 메시라 축정렬 상자가 실제 형상보다 훨씬 넓게 잡힙니다. 레이로
    /// 재면 12% 입니다.
    /// </remarks>
    private static bool CoveredByMountain(PhysicsScene physics, float worldX, float worldZ)
    {
        var from = new Vector3(worldX, 60f, worldZ);
        int count = physics.Raycast(from, Vector3.down, RayHits, 120f, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            // 지형 자신은 건너뜁니다 — 찾는 것은 그 위에 얹힌 바위입니다.
            if (RayHits[i].collider is TerrainCollider) continue;
            return true;
        }

        return false;
    }

    /// <summary>레이 결과를 담을 자리입니다. 칸마다 새로 만들면 6만 번 할당합니다.</summary>
    private static readonly RaycastHit[] RayHits = new RaycastHit[16];

    /// <summary>
    /// 도랑 자리에 서 있던 장식을 지웁니다 — 발밑이 사라지면 허공에 뜹니다.
    /// </summary>
    /// <remarks>
    /// 구멍보다 조금 넓게 훑습니다. 풀 뭉치는 원점이 가장자리에 걸쳐 있어도 잎이 구멍 위로
    /// 뻗습니다.
    /// </remarks>
    private static int ClearProps(GameObject map)
    {
        const float Margin = 1f;
        int removed = 0;

        for (int g = map.transform.childCount - 1; g >= 0; g--)
        {
            Transform group = map.transform.GetChild(g);
            if (group.name == GroupName || System.Array.IndexOf(LegacyGroupNames, group.name) >= 0) continue;

            for (int i = group.childCount - 1; i >= 0; i--)
            {
                Transform child = group.GetChild(i);
                Vector3 p = child.position;
                float chebyshev = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));
                if (chebyshev < TrenchInner - Margin || chebyshev > TrenchOuter + Margin) continue;

                Object.DestroyImmediate(child.gameObject);
                removed++;
            }
        }

        return removed;
    }

    /// <summary>도랑 속을 그립니다. 벽 둘과 바닥 하나입니다.</summary>
    private static void BuildWalls(GameObject map, Terrain terrain)
    {
        for (int i = 0; i < LegacyGroupNames.Length; i++)
        {
            Transform legacy = map.transform.Find(LegacyGroupNames[i]);
            if (legacy != null) Object.DestroyImmediate(legacy.gameObject);
        }

        Transform old = map.transform.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var group = new GameObject(GroupName).transform;
        group.SetParent(map.transform, false);

        var surface = new GameObject("TrenchSurface");
        surface.transform.SetParent(group, false);

        // 콜라이더를 붙이지 않습니다. 붙이면 도랑 바닥에 착지해 버립니다 — 건너지 못한
        // 사람은 떨어져야 합니다.
        surface.AddComponent<MeshFilter>().sharedMesh = EnsureTrenchMesh(terrain);
        surface.AddComponent<MeshRenderer>().sharedMaterial = EnsureRockMaterial();
    }

    /// <summary>
    /// 도랑에 빠진 사람을 받는 복귀 영역 넷입니다.
    /// </summary>
    /// <remarks>
    /// <b>왜 넷인가.</b> <see cref="FallRecoveryZone"/>이 재는 것은 <b>상자</b>인데 도랑은
    /// 고리라 상자 하나로 덮이지 않습니다. 그래서 한 변씩 맡는 상자를 네 개 둡니다.
    ///
    /// <b>설정 에셋은 하나로 씁니다.</b> 영역이 재는 좌표는 자기 <b>로컬</b> 기준이므로,
    /// 넷을 모두 맵 원점에 두고 Y 로 90도씩 돌리면 같은 상자가 네 변을 덮습니다. 복귀
    /// 지점도 원점(광장)이라 회전에 영향받지 않습니다 — 네 개가 같은 값을 봐도 맞습니다.
    ///
    /// 맵 밖으로 떨어지는 것은 여기가 아니라 루트의 <c>MainMapFallRecovery</c> 가 받습니다.
    /// 둘은 천장 높이도 낙하 거리도 달라서 합칠 수 없습니다.
    /// </remarks>
    private static void BuildTriggers(GameObject map, FallRecoveryConfig config)
    {
        Transform group = map.transform.Find(GroupName);
        string[] sides = { "North", "East", "South", "West" };

        for (int i = 0; i < sides.Length; i++)
        {
            var host = new GameObject("Recovery_" + sides[i]);
            host.transform.SetParent(group, false);
            host.transform.localPosition = Vector3.zero;
            host.transform.localRotation = Quaternion.Euler(0f, 90f * i, 0f);
            host.AddComponent<FallRecoveryZone>().Configure(config);
        }
    }

    /// <summary>
    /// 도랑 전용 복귀 설정입니다. 맵 밖 추락(<c>MainMapFallRecovery</c>)과 따로 둡니다 —
    /// 그쪽은 천장이 -7.5m 에 낙하 거리가 50m 라, 도랑에 그대로 쓰면 바닥을 지나 50m 를
    /// 더 떨어진 뒤에야 돌아옵니다.
    /// </summary>
    private static FallRecoveryConfig EnsureTrenchConfig()
    {
        string path = ConfigFolder + "/MainMapBoundaryTrench.asset";
        var config = AssetDatabase.LoadAssetAtPath<FallRecoveryConfig>(path);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<FallRecoveryConfig>();
            AssetDatabase.CreateAsset(config, path);
        }

        // 한 변을 덮는 상자입니다. 회전한 형제들이 나머지 세 변을 맡습니다. 길이는 지형
        // 폭(250m)을 다 덮게 잡아 모서리에서 끊기지 않게 합니다.
        float thickness = TrenchOuter - TrenchInner;
        float middle = (TrenchInner + TrenchOuter) * 0.5f;
        const float Depth = 60f;

        var so = new SerializedObject(config);
        so.FindProperty("_recoveryBounds").boundsValue = new Bounds(
            new Vector3(0f, TrenchCeiling - Depth * 0.5f, middle),
            new Vector3(250f, Depth, thickness));
        so.FindProperty("_returnLocalPosition").vector3Value = new Vector3(0f, 1.2f, 0f);
        so.FindProperty("_stunSecondsOnRecovery").floatValue = StunSeconds;
        so.FindProperty("_presentationFallDepth").floatValue = TrenchFallDepth;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(config);
        return config;
    }

    /// <summary>
    /// 도랑 속을 그리는 메시입니다 — 바닥 하나에 안쪽·바깥쪽 벽 둘.
    /// </summary>
    /// <remarks>
    /// <b>왜 벽이 필요한가.</b> 처음에는 바닥 판 한 장만 깔았습니다. 그랬더니 도랑 앞에
    /// 서면 <b>바깥 턱 밑으로 하늘이 비쳤습니다</b> — 비스듬한 시선이 바닥 판의 끝을 지나
    /// 지형 뒷면(안 그려집니다)을 통과해 맵 밖으로 빠져나갔기 때문입니다. 판을 넓히는
    /// 것으로는 못 막습니다. 시선이 얕을수록 더 멀리 나가기 때문입니다.
    ///
    /// 벽을 세우면 그 시선이 벽에 막힙니다. 그리고 그게 도랑의 원래 모습이기도 합니다 —
    /// Unity 지형의 구멍은 면만 지울 뿐 <b>단면을 만들어 주지 않습니다</b>.
    ///
    /// <b>벽 윗변은 지형 높이를 따라갑니다.</b> 테두리 지형이 1.35~2.77m 로 출렁여서,
    /// 한 높이로 자르면 낮은 데서는 벽이 잔디 위로 솟고 높은 데서는 틈이 벌어집니다.
    /// </remarks>
    private static Mesh EnsureTrenchMesh(Terrain terrain)
    {
        // 벽은 구멍 경계보다 한 칸 더 밖에 세웁니다.
        //
        // 구멍 격자는 0.98m 단위라 실제로 뚫린 자리가 116.3~120.2 쯤 됩니다. 벽을 116/120 에
        // 딱 세우면 그 사이 반 칸이 지형도 벽도 없는 틈이 되어 하늘이 한 줄 비칩니다.
        // 한 칸 밀어 두면 벽 윗변이 성한 땅 밑으로 들어가 틈이 사라집니다.
        const float WallOutset = 0.8f;
        const float FloorOverhang = 0.5f;   // 바닥을 벽 뒤로 물려 이음매를 감춥니다.
        const float TopBite = 0.15f;        // 벽 윗변을 땅에 살짝 박아 틈을 없앱니다.
        const float SampleStep = 0.6f;      // 지형 높이는 구멍 바깥에서 재야 실제 땅입니다.

        float innerWall = TrenchInner - WallOutset;
        float outerWall = TrenchOuter + WallOutset;

        Vector3[] innerTop = Ring(innerWall, terrain, -SampleStep, TopBite);
        Vector3[] innerBottom = Ring(innerWall, null, 0f, 0f);
        Vector3[] outerTop = Ring(outerWall, terrain, SampleStep, TopBite);
        Vector3[] outerBottom = Ring(outerWall, null, 0f, 0f);
        Vector3[] floorInner = Ring(innerWall - FloorOverhang, null, 0f, 0f);
        Vector3[] floorOuter = Ring(outerWall + FloorOverhang, null, 0f, 0f);

        var vertices = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var triangles = new System.Collections.Generic.List<int>();

        // 바닥. 윗면이 보이도록 감습니다.
        AddStrip(vertices, uvs, triangles, floorOuter, floorInner, true, true);

        // 벽 둘. 둘 다 도랑 속을 향해야 하므로 감는 방향이 서로 반대입니다.
        AddStrip(vertices, uvs, triangles, innerBottom, innerTop, false, true);
        AddStrip(vertices, uvs, triangles, outerBottom, outerTop, false, false);

        string path = Folder + "/Boundary_Trench.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
        }

        mesh.Clear();
        mesh.name = "Boundary_Trench";
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>
    /// 정사각 둘레를 한 바퀴 도는 점들입니다. 마지막 점은 첫 점과 같은 자리라 띠가 닫힙니다.
    /// </summary>
    /// <param name="heightFrom">
    /// null 이면 바닥 높이로 눕힙니다. 지형을 주면 그 높이를 따라갑니다.
    /// </param>
    /// <param name="sampleOffset">지형 높이를 잴 위치를 둘레에서 얼마나 밀지(m).</param>
    /// <param name="bite">잰 높이에서 얼마나 내려 꽂을지(m).</param>
    private static Vector3[] Ring(float radius, Terrain heightFrom, float sampleOffset, float bite)
    {
        int count = SegmentsPerSide * 4;
        var points = new Vector3[count + 1];

        for (int i = 0; i <= count; i++)
        {
            float t = (i % count) / (float)SegmentsPerSide;
            int side = Mathf.Min((int)t, 3);
            float along = ((t - side) * 2f - 1f) * radius;

            Vector2 flat;
            if (side == 0) flat = new Vector2(along, -radius);
            else if (side == 1) flat = new Vector2(radius, along);
            else if (side == 2) flat = new Vector2(-along, radius);
            else flat = new Vector2(-radius, -along);

            float y = FloorY;
            if (heightFrom != null)
            {
                // 둘레에서 바깥(또는 안쪽)으로 밀어 실제 땅 위에서 잽니다.
                float scale = (radius + sampleOffset) / radius;
                var probe = new Vector3(flat.x * scale, 0f, flat.y * scale);
                y = heightFrom.SampleHeight(probe) + heightFrom.transform.position.y - bite;
            }

            points[i] = new Vector3(flat.x, y, flat.y);
        }

        return points;
    }

    /// <summary>
    /// 두 고리 사이를 삼각형으로 잇습니다.
    /// </summary>
    /// <param name="planar">
    /// true 면 UV 를 월드 XZ 로 잡습니다(바닥). false 면 둘레 진행 거리와 높이로 잡습니다(벽).
    /// </param>
    /// <param name="flip">감는 방향을 뒤집어 보이는 면을 반대로 돌립니다.</param>
    private static void AddStrip(
        System.Collections.Generic.List<Vector3> vertices,
        System.Collections.Generic.List<Vector2> uvs,
        System.Collections.Generic.List<int> triangles,
        Vector3[] a, Vector3[] b, bool planar, bool flip)
    {
        const float TileMeters = 6f;
        int start = vertices.Count;
        float run = 0f;

        for (int i = 0; i < a.Length; i++)
        {
            if (i > 0) run += Vector3.Distance(
                new Vector3(a[i].x, 0f, a[i].z), new Vector3(a[i - 1].x, 0f, a[i - 1].z));

            vertices.Add(a[i]);
            vertices.Add(b[i]);
            if (planar)
            {
                uvs.Add(new Vector2(a[i].x / TileMeters, a[i].z / TileMeters));
                uvs.Add(new Vector2(b[i].x / TileMeters, b[i].z / TileMeters));
            }
            else
            {
                uvs.Add(new Vector2(run / TileMeters, a[i].y / TileMeters));
                uvs.Add(new Vector2(run / TileMeters, b[i].y / TileMeters));
            }
        }

        for (int i = 0; i + 1 < a.Length; i++)
        {
            int a0 = start + i * 2, b0 = a0 + 1, a1 = a0 + 2, b1 = a0 + 3;
            if (flip)
            {
                triangles.Add(a0); triangles.Add(b0); triangles.Add(b1);
                triangles.Add(a0); triangles.Add(b1); triangles.Add(a1);
            }
            else
            {
                triangles.Add(a0); triangles.Add(b1); triangles.Add(b0);
                triangles.Add(a0); triangles.Add(a1); triangles.Add(b1);
            }
        }
    }

    /// <summary>
    /// 도랑 단면의 돌 재질입니다. <b>발광이 없습니다</b> — 용암을 걷어낸 자리입니다.
    /// </summary>
    /// <remarks>
    /// 마을 바위(라벤더빛 회색)보다 어둡게 잡습니다. 같은 색이면 도랑이 그냥 그늘로 보여
    /// 끊긴 발밑이 안 읽힙니다.
    /// </remarks>
    private static Material EnsureRockMaterial()
    {
        string path = Folder + "/Boundary_TrenchRock.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetColor("_BaseColor", new Color(0.17f, 0.16f, 0.19f));
        material.SetFloat("_Smoothness", 0.12f);
        material.SetFloat("_Metallic", 0f);
        material.DisableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        EditorUtility.SetDirty(material);
        return material;
    }
}
