using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Assets/ThirdParty/ 아래 팩들의 프리팹을 한 씬에 격자로 늘어놓아, 무엇이 들어 있는지
/// 한눈에 보고 고를 수 있게 한다. 팩 원본은 .gitignore 대상이므로 생성된 씬도
/// 커밋하지 않는다(Docs/THIRD_PARTY_ASSETS.md 규칙 3).
///
/// 그래서 씬은 .gitignore에 등록된 <see cref="ShowcaseFolder"/>에 저장한다. 이 스크립트
/// 자체는 팩에 의존하지 않으므로(경로 문자열만 참조) 커밋해도 안전하다.
///
/// 씬은 두 가지로 만든다.
/// - 전체 팩을 한 씬에: 샘플(분류당 N개)로만 쓴다. 어느 팩이 있는지 훑는 용도다.
/// - 팩 하나만 한 씬에: <see cref="ThirdPartyShowcaseWindow"/>에서 고른 팩 하나를 제한
///   없이 전부 배치한다. 팩 하나를 실제로 뜯어볼 때 쓴다.
/// </summary>
public static class ThirdPartyShowcaseBuilder
{
    private const string ShowcaseFolder = "Assets/_Showcase";
    private const string CombinedScenePath = ShowcaseFolder + "/ThirdPartyShowcase.unity";

    /// <summary>한 줄에 놓을 최소 개수. 개수가 많으면 정사각형에 가깝게 늘린다.</summary>
    private const int MinColumnsPerRow = 20;

    /// <summary>한 줄 최대 개수. 이 이상은 좌우로 너무 길어져 훑기 어렵다.</summary>
    private const int MaxColumnsPerRow = 40;

    /// <summary>격자 칸 사이 여백(m). 프리팹 실제 크기에 이만큼 더해 칸 크기를 정한다.</summary>
    private const float CellMargin = 1.5f;

    /// <summary>칸 크기 상한(m). 큰 건물 하나 때문에 격자 전체가 벌어지는 걸 막는다.</summary>
    private const float MaxCellSize = 12f;

    private const float CategoryGap = 6f;
    private const float PackGap = 25f;

    /// <summary>이 개수를 넘게 배치하려 하면 한 번 물어본다.</summary>
    private const int HeavyPrefabCount = 1500;

    /// <summary>훑을 팩 하나. 폴더가 없으면 그 팩은 조용히 건너뛴다.</summary>
    public readonly struct PackEntry
    {
        public readonly string Path;
        public readonly string Label;

        /// <summary>팩 전용 씬 파일 이름에 쓴다. 경로·공백이 없는 짧은 이름이어야 한다.</summary>
        public readonly string Id;

        /// <summary>프리팹이 아니라 오디오 클립을 늘어놓는 팩(배경음 팩 등).</summary>
        public readonly bool AudioPack;

        public PackEntry(string path, string label, string id, bool audioPack = false)
        {
            Path = path;
            Label = label;
            Id = id;
            AudioPack = audioPack;
        }
    }

    /// <summary>
    /// Nature Biomes는 서브팩(Meadow Forest / Tropical Jungle)을 따로 등록한다. 한 팩으로
    /// 묶으면 둘의 분류 폴더 이름이 겹쳐서 씬에서 어느 쪽 건지 구분이 안 된다.
    /// </summary>
    public static readonly PackEntry[] Packs =
    {
        new PackEntry("Assets/ThirdParty/Synty/PolygonAncientEmpire",
            "Synty · Ancient Empire (로마/고대)", "AncientEmpire"),
        new PackEntry("Assets/ThirdParty/Synty/PolygonNature",
            "Synty · Nature", "Nature"),
        new PackEntry("Assets/ThirdParty/Synty/PolygonNatureBiomes/PNB_Meadow_Forest",
            "Synty · Meadow Forest", "MeadowForest"),
        new PackEntry("Assets/ThirdParty/Synty/PolygonNatureBiomes/PNB_Tropical_Jungle",
            "Synty · Tropical Jungle", "TropicalJungle"),
        new PackEntry("Assets/ThirdParty/Synty/PolygonParticleFX",
            "Synty · Particle FX", "ParticleFX"),
        new PackEntry("Assets/ThirdParty/ithappy",
            "ithappy · Arctic", "Arctic"),
        new PackEntry("Assets/ThirdParty/Cute Humanoid Animals",
            "Cute Humanoid Animals", "CuteHumanoidAnimals"),
        new PackEntry("Assets/ThirdParty/polyperfect",
            "Low Poly Ultimate Pack (polyperfect)", "LowPolyUltimate"),
        new PackEntry("Assets/ThirdParty/Town Music Pack Volume 2",
            "Town Music Pack Volume 2", "TownMusic", audioPack: true),
    };

    [MenuItem("Tools/Third Party/3. 에셋 쇼케이스 맵 생성 (전체 팩 샘플: 분류당 12개)")]
    private static void BuildSample() => BuildScene(Packs, 12, CombinedScenePath);

    [MenuItem("Tools/Third Party/4. 팩 하나만 전체 보기...")]
    private static void OpenSinglePackWindow() => ThirdPartyShowcaseWindow.Open();

    /// <summary>
    /// 열려 있는 씬에 실제로 몇 개가 들어갔는지, 디스크의 개수와 대조해서 찍는다.
    /// "다 안 들어간 것 같다" 싶을 때 눈대중 대신 숫자로 확인하기 위한 것이다.
    /// </summary>
    [MenuItem("Tools/Third Party/5. 쇼케이스 씬 내용 점검")]
    private static void Audit()
    {
        var lines = new List<string> { "구분 | 디스크 | 씬 배치 | 상태" };
        int diskTotal = 0;
        int sceneTotal = 0;

        foreach (PackEntry pack in Packs)
        {
            if (!AssetDatabase.IsValidFolder(pack.Path))
            {
                lines.Add($"{pack.Label} | (폴더 없음) | - | 건너뜀");
                continue;
            }

            int onDisk = CountOnDisk(pack);
            GameObject packRoot = GameObject.Find(RootName(pack));
            int inScene = 0;
            if (packRoot != null)
            {
                foreach (Transform child in packRoot.GetComponentsInChildren<Transform>(true))
                {
                    // 라벨용 TextMesh는 프리팹이 아니므로 세지 않는다.
                    if (pack.AudioPack)
                    {
                        if (child.GetComponent<AudioSource>() != null)
                            inScene++;
                    }
                    else if (PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject))
                    {
                        inScene++;
                    }
                }
            }

            // 이 씬에 아예 없는 팩은 합계에서 뺀다. 팩 하나짜리 씬을 점검할 때 나머지
            // 팩들 때문에 "일부만 배치됨"으로 보이면 숫자를 못 믿게 된다.
            string state;
            if (packRoot == null)
            {
                state = "이 씬에 없음";
            }
            else
            {
                diskTotal += onDisk;
                sceneTotal += inScene;
                state = inScene >= onDisk
                    ? "전체"
                    : $"일부 ({inScene * 100 / Mathf.Max(1, onDisk)}%)";
            }

            lines.Add($"{pack.Label} | {onDisk} | {inScene} | {state}");
        }

        lines.Add($"합계(씬에 있는 팩만) | {diskTotal} | {sceneTotal} | " +
            (sceneTotal >= diskTotal ? "전체 배치됨" : "일부만 배치됨"));

        string report = string.Join("\n", lines);
        LogPrinter.Log(LogTag.Showcase, $"[Showcase] 점검 결과\n{report}");
        EditorUtility.DisplayDialog("쇼케이스 씬 점검", report, "확인");
    }

    /// <summary>팩 하나만 전용 씬에 배치한다.</summary>
    /// <param name="maxPerCategory">분류별 최대 개수. 0이면 제한 없음(전체).</param>
    /// <param name="interactive">
    /// false면 확인·완료 대화상자와 "열린 씬 저장할까요" 물음을 건너뛴다. 스크립트나
    /// 외부 도구(MCP 등)에서 부를 때 쓴다. 대화상자가 뜨면 클릭할 때까지 멈춰버린다.
    /// 결과는 콘솔의 [Showcase] 로그로 확인한다.
    /// </param>
    public static void BuildSingle(PackEntry pack, int maxPerCategory, bool interactive = true)
    {
        if (!AssetDatabase.IsValidFolder(pack.Path))
        {
            string missing = $"폴더가 없습니다. 이 팩은 이 PC에 임포트되지 않았습니다.\n\n{pack.Path}";
            if (interactive)
                EditorUtility.DisplayDialog("쇼케이스", missing, "확인");
            else
                LogPrinter.LogError($"[Showcase] {missing}");
            return;
        }

        if (interactive)
        {
            int estimate = EstimatePlaced(pack, maxPerCategory);
            if (estimate > HeavyPrefabCount)
            {
                bool ok = EditorUtility.DisplayDialog(
                    "전체 배치",
                    $"{pack.Label}\n\n{estimate}개를 한 씬에 배치합니다. 에디터가 수 분간 " +
                    "멈출 수 있고 씬도 무거워집니다.\n\n분류당 개수를 제한하면 훨씬 가볍습니다.",
                    "그래도 배치", "취소");
                if (!ok)
                    return;
            }
        }

        BuildScene(new[] { pack }, maxPerCategory, ScenePathFor(pack), interactive);
    }

    /// <summary>
    /// 이름으로 팩을 찾아 배치한다. 대화상자 없이 도는 경로라 외부 도구에서 부르기 좋다.
    /// <paramref name="id"/>는 <see cref="PackEntry.Id"/>다.
    /// </summary>
    public static void BuildSingleById(string id, int maxPerCategory)
    {
        foreach (PackEntry pack in Packs)
        {
            if (pack.Id == id)
            {
                BuildSingle(pack, maxPerCategory, interactive: false);
                return;
            }
        }

        LogPrinter.LogError(
            $"[Showcase] '{id}' 라는 팩이 없습니다. 쓸 수 있는 Id: " +
            string.Join(", ", Packs.Select(pack => pack.Id)));
    }

    public static string ScenePathFor(PackEntry pack) =>
        $"{ShowcaseFolder}/Pack_{pack.Id}.unity";

    /// <summary>디스크에 있는 배치 대상 개수(프리팹, 오디오 팩이면 클립).</summary>
    public static int CountOnDisk(PackEntry pack)
    {
        if (!AssetDatabase.IsValidFolder(pack.Path))
            return 0;

        string filter = pack.AudioPack ? "t:AudioClip" : "t:Prefab";
        return AssetDatabase.FindAssets(filter, new[] { pack.Path }).Length;
    }

    /// <summary>
    /// 분류별 프리팹 개수. 이걸 한 번 받아 두면 "분류당 N개면 몇 개가 배치되나"를
    /// 프로젝트를 다시 훑지 않고 계산할 수 있다(<see cref="EstimatePlaced"/>).
    /// 프리팹 수천 개짜리 팩을 매 Repaint마다 세면 창이 버벅인다.
    /// </summary>
    public static int[] GetCategorySizes(PackEntry pack)
    {
        if (pack.AudioPack || !AssetDatabase.IsValidFolder(pack.Path))
            return System.Array.Empty<int>();

        return GroupByCategory(pack.Path).Select(pair => pair.Value.Count).ToArray();
    }

    /// <param name="maxPerCategory">분류별 최대 개수. 0이면 제한 없음(전체).</param>
    public static int EstimatePlaced(int[] categorySizes, int maxPerCategory)
    {
        if (categorySizes == null)
            return 0;

        if (maxPerCategory <= 0)
            return categorySizes.Sum();

        return categorySizes.Sum(size => Mathf.Min(maxPerCategory, size));
    }

    private static int EstimatePlaced(PackEntry pack, int maxPerCategory)
    {
        if (pack.AudioPack || maxPerCategory <= 0)
            return CountOnDisk(pack);

        return EstimatePlaced(GetCategorySizes(pack), maxPerCategory);
    }

    private static string RootName(PackEntry pack) => $"=== {pack.Label} ===";

    /// <param name="maxPerCategory">분류별 최대 개수. 0이면 제한 없음.</param>
    private static void BuildScene(
        IEnumerable<PackEntry> packs, int maxPerCategory, string scenePath,
        bool interactive = true)
    {
        // 비대화 모드에서는 묻지 않는다. 열려 있던 씬의 수정분은 버려지므로, 부르는 쪽에서
        // 저장 상태를 확인하고 들어와야 한다.
        if (interactive && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene = EditorSceneManager.NewScene(
            NewSceneSetup.EmptyScene, NewSceneMode.Single);

        CreateEnvironment();

        float packZ = 0f;
        int totalPlaced = 0;
        var summary = new List<string>();

        try
        {
            foreach (PackEntry pack in packs)
            {
                if (!AssetDatabase.IsValidFolder(pack.Path))
                {
                    summary.Add($"건너뜀 (폴더 없음): {pack.Path}");
                    continue;
                }

                var packRoot = new GameObject(RootName(pack));
                packRoot.transform.position = new Vector3(0f, 0f, packZ);

                int placed;
                float depthUsed = pack.AudioPack
                    ? PlaceAudio(pack.Path, packRoot.transform, out placed)
                    : PlacePack(pack, packRoot.transform, maxPerCategory, out placed);

                totalPlaced += placed;
                summary.Add($"{pack.Label} — {placed}개");

                CreateLabel(packRoot.transform, pack.Label, new Vector3(-8f, 3f, 0f), 1.2f);

                packZ += depthUsed + PackGap;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        CreateGround(packZ);

        Directory.CreateDirectory(ShowcaseFolder);
        AssetDatabase.Refresh();
        EditorSceneManager.SaveScene(scene, scenePath);

        LogPrinter.Log(LogTag.Showcase,
            $"[Showcase] 완료 — {totalPlaced}개 배치, 저장 위치: {scenePath}\n" +
            string.Join("\n", summary));

        if (interactive)
        {
            EditorUtility.DisplayDialog(
                "쇼케이스 맵 생성 완료",
                $"{totalPlaced}개를 배치했습니다.\n\n저장: {scenePath}\n\n" +
                string.Join("\n", summary),
                "확인");
        }
    }

    /// <summary>
    /// 프리팹을 팩 루트 기준 상대 폴더 경로로 묶는다. 폴더 "이름"만 쓰면 Meadow Forest와
    /// Tropical Jungle의 <c>Prefabs</c>처럼 이름이 겹치는 분류가 한 덩어리로 합쳐지고,
    /// 거기에 분류당 제한이 걸려 한쪽이 통째로 사라진다.
    /// </summary>
    private static SortedDictionary<string, List<string>> GroupByCategory(string packPath)
    {
        var byCategory = new SortedDictionary<string, List<string>>(
            System.StringComparer.Ordinal);

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { packPath }))
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            string directory = Path.GetDirectoryName(assetPath);
            directory = directory == null ? string.Empty : directory.Replace('\\', '/');

            string category = directory.StartsWith(packPath, System.StringComparison.Ordinal)
                ? directory.Substring(packPath.Length).Trim('/')
                : directory;
            if (string.IsNullOrEmpty(category))
                category = "(root)";

            if (!byCategory.TryGetValue(category, out List<string> list))
            {
                list = new List<string>();
                byCategory.Add(category, list);
            }
            list.Add(assetPath);
        }

        return byCategory;
    }

    /// <summary>팩 하나를 배치하고, 사용한 Z 깊이를 돌려준다.</summary>
    private static float PlacePack(
        PackEntry pack, Transform packRoot, int maxPerCategory, out int placed)
    {
        placed = 0;

        SortedDictionary<string, List<string>> byCategory = GroupByCategory(pack.Path);
        int estimate = Mathf.Max(1, maxPerCategory > 0
            ? byCategory.Sum(pair => Mathf.Min(maxPerCategory, pair.Value.Count))
            : byCategory.Sum(pair => pair.Value.Count));

        float z = 0f;
        foreach (KeyValuePair<string, List<string>> pair in byCategory)
        {
            List<string> paths = pair.Value;
            paths.Sort(System.StringComparer.Ordinal);
            if (maxPerCategory > 0 && paths.Count > maxPerCategory)
                paths = paths.Take(maxPerCategory).ToList();

            var categoryRoot = new GameObject(pair.Key);
            categoryRoot.transform.SetParent(packRoot, false);
            categoryRoot.transform.localPosition = new Vector3(0f, 0f, z);
            CreateLabel(categoryRoot.transform, pair.Key, new Vector3(-4f, 1.5f, 0f), 0.5f);

            var spawned = new List<GameObject>(paths.Count);
            bool canceled = false;
            foreach (string assetPath in paths)
            {
                // 프리팹 수천 개짜리 팩은 몇 분씩 걸린다. 진행률을 보여주고 중간에
                // 빠져나올 수 있게 한다.
                if (placed % 25 == 0 && EditorUtility.DisplayCancelableProgressBar(
                        $"{pack.Label} 배치 중", $"{pair.Key} — {placed}/{estimate}",
                        placed / (float)estimate))
                {
                    canceled = true;
                    break;
                }

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null)
                    continue;

                var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
                if (instance == null)
                    continue;

                instance.transform.SetParent(categoryRoot.transform, false);
                spawned.Add(instance);
                placed++;
            }

            z += LayOutGrid(spawned) + CategoryGap;

            // 취소해도 지금까지 놓은 건 그대로 두고 씬을 저장한다. 어디까지 들어갔는지는
            // '5. 쇼케이스 씬 내용 점검'으로 확인하면 된다.
            if (canceled)
                break;
        }

        return z;
    }

    /// <summary>격자로 늘어놓고, 사용한 Z 깊이를 돌려준다.</summary>
    private static float LayOutGrid(List<GameObject> spawned)
    {
        if (spawned.Count == 0)
            return 0f;

        float cell = Mathf.Min(MaxCellSize, LargestFootprint(spawned) + CellMargin);

        // 개수가 많으면 열을 늘려 정사각형에 가깝게 만든다. 20열로 고정하면 프리팹
        // 700개짜리 분류가 앞뒤로만 길어져서 훑기 어렵다.
        int columns = Mathf.Clamp(
            Mathf.CeilToInt(Mathf.Sqrt(spawned.Count)), MinColumnsPerRow, MaxColumnsPerRow);
        int rows = Mathf.Max(1, Mathf.CeilToInt(spawned.Count / (float)columns));

        for (int i = 0; i < spawned.Count; i++)
        {
            int column = i % columns;
            int row = i / columns;
            spawned[i].transform.localPosition = new Vector3(column * cell, 0f, -row * cell);
        }

        return rows * cell;
    }

    /// <summary>배경음 팩을 미리듣기용 AudioSource로 늘어놓는다.</summary>
    private static float PlaceAudio(string folder, Transform packRoot, out int placed)
    {
        placed = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(
                AssetDatabase.GUIDToAssetPath(guid));
            if (clip == null)
                continue;

            var trackObject = new GameObject(clip.name);
            trackObject.transform.SetParent(packRoot, false);
            AudioSource source = trackObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.playOnAwake = false;
            source.loop = true;
            // 2D로 둬야 카메라 위치와 무관하게 들린다. 미리듣기 용도다.
            source.spatialBlend = 0f;
            placed++;
        }

        return 0f;
    }

    /// <summary>가장 큰 프리팹의 가로/세로 지름. 격자 칸 크기의 기준이 된다.</summary>
    private static float LargestFootprint(List<GameObject> objects)
    {
        float largest = 1f;
        foreach (GameObject go in objects)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                continue;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            largest = Mathf.Max(largest, bounds.size.x, bounds.size.z);
        }
        return largest;
    }

    private static void CreateEnvironment()
    {
        var lightObject = new GameObject("Directional Light");
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;
        lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.farClipPlane = 3000f;
        cameraObject.transform.position = new Vector3(60f, 45f, -60f);
        cameraObject.transform.rotation = Quaternion.Euler(30f, 25f, 0f);

        // Play를 눌러 직접 날아다니며 볼 수 있게 한다. GameInstance나 AppServices에
        // 의존하지 않으므로 이 씬만 열어서 Play해도 동작한다.
        cameraObject.AddComponent<ShowcaseFlyCamera>();

        // 배경음 팩 미리듣기용.
        if (cameraObject.GetComponent<AudioListener>() == null)
            cameraObject.AddComponent<AudioListener>();
    }

    private static void CreateGround(float depth)
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        // Plane 원본이 10m라 localScale 1 = 10m다.
        ground.transform.localScale = new Vector3(40f, 1f, Mathf.Max(10f, depth / 10f + 5f));
        ground.transform.position = new Vector3(180f, -0.01f, depth * 0.5f - 20f);
        ground.isStatic = true;
    }

    /// <summary>씬 뷰에서 어느 구역인지 읽을 수 있게 3D 텍스트를 세운다.</summary>
    private static void CreateLabel(
        Transform parent, string text, Vector3 localPosition, float size)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Shared/Fonts/Resources/Fonts/Binggrae.ttf");
        if (font == null)
            return; // 폰트를 못 찾으면 라벨만 생략한다. 배치 자체는 영향 없다.

        var labelObject = new GameObject($"[label] {text}");
        labelObject.transform.SetParent(parent, false);
        labelObject.transform.localPosition = localPosition;

        TextMesh mesh = labelObject.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.font = font;
        mesh.fontSize = 64;
        mesh.characterSize = size;
        mesh.anchor = TextAnchor.MiddleLeft;
        mesh.color = Color.black;
        labelObject.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }
}
