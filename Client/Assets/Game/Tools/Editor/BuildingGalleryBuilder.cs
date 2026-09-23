using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 서드파티 팩마다 <b>건물만</b> 골라 팩 전용 씬 하나에 늘어놓는다. 집·랜드마크를 고를 때
/// "어느 팩에 어떤 건물이 있는가"를 한 화면에서 보기 위한 것이다.
///
/// <see cref="ThirdPartyShowcaseBuilder"/>는 팩 전체를 폴더 순서대로 늘어놓는다. 프리팹이
/// 9천 개라 건물을 찾으려면 나무·동물·무기 사이를 한참 스크롤해야 한다. 이 도구는 같은
/// 격자 방식을 쓰되 <see cref="IsBuilding"/>로 한 번 거른다.
///
/// <b>건물 판정은 이름이 아니라 치수로 한다.</b> 팩 이름은 자주 틀린다 —
/// <c>SM_Bld_Stone_Cabin_01</c>은 지붕 뼈대만 남은 폐허였고 <c>Bin_House_Small</c>은
/// 쓰레기통이다(Docs/ASSET_SELECTION.md 2절). 그래서 바운즈를 재서 "사람이 들어갈 만한
/// 덩치"인지 보고, 크기만으로는 안 걸러지는 무리(나무·동물·차량·벽 조각)는 폴더 이름으로
/// 통째로 뺀다.
///
/// 놓치는 것보다 몇 개 더 들어오는 편이 낫다 — 갤러리에 트럭이 한 대 섞이는 값은 싸지만,
/// 빠진 건물은 찾을 방법이 없다. 문턱은 그 쪽으로 기울여 잡았다.
///
/// 생성된 씬은 팩 원본(.gitignore 대상)을 직접 참조하므로 <see cref="GalleryFolder"/>에
/// 저장한다. 그 폴더도 .gitignore에 들어 있다 — 커밋하면 팩을 안 받은 팀원 화면에서
/// 참조가 전부 깨진다(Docs/THIRD_PARTY_ASSETS.md 규칙 3). 이 스크립트는 경로 문자열만
/// 참조하므로 커밋해도 안전하고, 팩이 있는 PC에서 다시 돌리면 씬이 그대로 재생성된다.
/// </summary>
public static class BuildingGalleryBuilder
{
    private const string GalleryFolder = "Assets/_Showcase";
    private const string ThirdPartyRoot = "Assets/ThirdParty";

    // ---------------------------------------------------------------- 건물 판정

    /// <summary>바닥 지름(가로·세로 중 큰 쪽)과 높이의 하한(m). 이 둘을 함께 넘으면
    /// 건물로 본다. 오두막 중 가장 작은 것이 4.4 x 5.0 x 6.7 이라 그 아래에 잡았다.</summary>
    private const float MinFootprint = 3.5f;
    private const float MinHeight = 2.5f;

    /// <summary>바닥은 좁아도 높으면 건물로 친다 — 풍차·급수탑·사일로·등대는 발자국이
    /// 2~3m뿐이지만 마을에서 건물 역할을 한다. 가로등처럼 정말 가느다란 것은
    /// <see cref="TallMinFootprint"/>로 뺀다.</summary>
    private const float TallHeight = 6f;
    private const float TallMinFootprint = 1.5f;

    /// <summary>
    /// 바닥 지름 상한(m). 이보다 크면 건물이 아니라 배경이다 — 스카이돔(466m),
    /// 구름 고리(1047m), 지형 섬(273m)이 여기 걸린다.
    ///
    /// 이름 목록(<see cref="ExcludedNames"/>)만으로는 이런 것들을 끝까지 못 잡는다.
    /// <c>Clouds_Japan</c>는 복수형이라, <c>SM_Generic_CloudRing_01</c>은 붙여 쓴
    /// 합성어라 "cloud"에 안 걸렸다. 새 팩이 들어와도 같은 일이 반복되므로, 이름과
    /// 무관하게 크기로 막는 마지막 그물을 둔다.
    ///
    /// 진짜 큰 랜드마크는 살아남아야 한다 — 금문교 120m, 시드니 오페라하우스 106m.
    /// </summary>
    private const float MaxFootprint = 250f;

    /// <summary>
    /// <b>폴더</b> 이름에 이 조각이 들어 있으면 건물로 보지 않는다(소문자 부분 일치).
    ///
    /// 크기만으로는 못 거르는 것들이다 — 참나무는 8 x 12m, 기린은 5m, 버스는 12m라
    /// 전부 문턱을 넘는다. 팩들이 이미 주제별 폴더로 나뉘어 있으므로 폴더로 빼는 것이
    /// 가장 정확하고 싸다.
    ///
    /// <c>parts</c>는 polyperfect <c>Buildings_M/parts/</c> 같은 벽·지붕·문 조각이다.
    /// 3x3m 벽 한 장이 문턱을 넘어 들어오면 갤러리가 조각으로 뒤덮인다.
    ///
    /// <b>파일 이름에는 적용하지 않는다.</b> 부분 일치라 애먼 것이 걸린다 —
    /// <c>Building_Pol<u>ice</u>station</c>이 "ice"에, <c>House_Medieval_<u>Stone</u></c>이
    /// "stone"에 걸려 사라진다. 이름으로 거를 것은 <see cref="ExcludedNames"/>에 따로 둔다.
    /// </summary>
    private static readonly string[] ExcludedSegments =
    {
        "animal", "people", "character", "vehicle", "weapon", "food", "drink", "dish",
        "furniture", "electronic", "tool", "music", "sport", "cloth",
        "nature", "terrain", "tile", "plant", "tree", "rock", "stone", "foliage",
        "vegetation", "deadwood", "ice", "snow", "mountain", "iceberg",
        "parts", "banner", "pottery", "basket", "attach", "pillars", "space", "racing",
        "fx", "particle", "vfx", "skymaster", "gi proxy", "script", "demo", "resources",

        // polyperfect는 같은 모델을 _M(재질 분리)과 _T(텍스처 아틀라스) 두 벌로 준다.
        // 둘 다 넣으면 갤러리가 정확히 두 배가 되고 어느 쪽을 고른 건지 헷갈린다.
        // 이 프로젝트는 _M 쪽만 쓰므로(ThirdPartyUsed 아래가 전부 _M) _T를 뺀다.
        "/_t/",

        // Landmarks_Islands_M은 Landmarks_M과 같은 랜드마크를 섬 위에 얹은 것뿐이다.
        "landmarks_islands",
    };

    /// <summary>
    /// 파일 이름에 이 <b>낱말</b>이 들어 있으면 뺀다(<c>_</c>·공백·<c>-</c>로 끊어 비교).
    ///
    /// 폴더로는 못 거르는 것들이다 — <c>Military_M</c>에는 막사·사령부 같은 건물과
    /// 헬기·장갑차가 같이 있고, Synty <c>Prefabs/Environment</c>에는 배경 건물과 덤불이
    /// 섞여 있다. 크기 문턱도 이들을 못 거른다(헬기 12m, 배경 산 80m).
    ///
    /// 낱말 단위로 보는 이유는 <see cref="ExcludedSegments"/> 주석과 같다. 부분 일치로
    /// 보면 <c>Bumper_<u>Cars</u>_Booth</c>(놀이기구 매표소)가 "car"에 걸려 사라진다.
    /// </summary>
    private static readonly string[] ExcludedNames =
    {
        // 가로 시설물
        "lamp", "antenna", "billboard", "streetlight", "trafficlight", "sign", "statue",
        "barrier", "bus", "pipe",
        // 탈것
        "boat", "ship", "shipwreck", "car", "truck", "tank", "helicopter", "plane", "jet",
        "wagon", "cart", "shuttle",
        // 공성 병기
        "catapult", "ballista", "trebuchet", "balloon",
        // 풍경·하늘
        "asteroid", "moon", "planet", "cloud", "skydome", "fog", "bush", "grass",
        "mountain", "tree", "rock", "cliff", "hologram", "ground", "island", "field",
        "straw", "whale", "skeleton", "skyline", "cloudring", "hill", "volcano",
        "waterfall", "ramp", "kite", "stonestack", "monolith",
        // 건물의 부품. Synty AncientEmpire의 Prefabs/Buildings는 통짜 건물이 아니라
        // 벽·지붕 모듈 200여 개라, 이걸 안 빼면 갤러리가 지붕 조각으로 뒤덮인다.
        "door", "stairs", "pillar", "column", "obelisk", "generator", "crane", "cargo",
        "wall", "roof", "traffic",
    };

    // ---------------------------------------------------------------- 배치

    /// <summary>한 줄의 가로 길이 상한(m). 넘으면 다음 줄로 내린다. 넓게 잡으면
    /// 위에서 내려다볼 때 한 줄이 화면을 벗어나고, 좁게 잡으면 앞뒤로 길어진다.</summary>
    private const float RowWidthLimit = 160f;

    /// <summary>건물 사이 여백(m)과, 이름표가 들어갈 앞쪽 여유(m).</summary>
    private const float ItemGap = 3f;
    private const float LabelSpace = 2.5f;

    /// <summary>분류(원본 폴더) 사이 여백(m).</summary>
    private const float CategoryGap = 12f;

    /// <summary>팩 하나에서 고른 건물 하나.</summary>
    private readonly struct Entry
    {
        public readonly string Path;
        public readonly GameObject Prefab;

        /// <summary>프리팹 루트 기준 바운즈. 배치할 때 피벗을 무시하고 칸 한가운데에
        /// 밑면을 바닥에 맞춰 놓는 데 쓴다 — 팩마다 피벗이 제각각이라 그대로 놓으면
        /// 격자가 어긋나고 일부는 공중에 뜬다.</summary>
        public readonly Bounds Bounds;

        public Entry(string path, GameObject prefab, Bounds bounds)
        {
            Path = path;
            Prefab = prefab;
            Bounds = bounds;
        }
    }

    /// <summary>씬 하나를 만들 단위. 보통 <see cref="ThirdPartyRoot"/> 바로 아래 폴더
    /// 하나다.</summary>
    private readonly struct Pack
    {
        public readonly string Path;
        public readonly string Label;

        /// <summary>씬 파일 이름에 쓴다. 공백·경로 문자가 없어야 한다.</summary>
        public readonly string Id;

        public Pack(string path, string label, string id)
        {
            Path = path;
            Label = label;
            Id = id;
        }
    }

    /// <summary>
    /// 이 퍼블리셔 폴더는 한 단계 더 내려가 자식마다 씬을 만든다. Synty는 한 폴더 아래
    /// 성격이 다른 팩이 여럿(고대 제국 / 자연 / 파티클) 들어 있어, 한 씬에 몰면
    /// 고대 제국 건물 200채가 자연 팩과 섞인다.
    /// </summary>
    private static readonly string[] SplitPublishers = { "Synty" };

    // ---------------------------------------------------------------- 진입점

    [MenuItem("Tools/Third Party/7. 팩별 건물 갤러리 씬 생성 (전체)")]
    private static void BuildAllInteractive() => BuildAll(true);

    [MenuItem("Tools/Third Party/8. 건물 판정 미리 보기 (씬 생성 안 함)")]
    private static void DryRunInteractive() => LogPrinter.Log(LogTag.BuildingGallery, DryRun());

    /// <summary>
    /// 씬을 만들지 않고 무엇이 몇 개 걸리는지만 센다. 판정 문턱을 손볼 때 쓴다 —
    /// 씬을 만들어 보고 세는 것은 팩 하나에 몇 분씩 걸린다.
    /// </summary>
    public static string DryRun()
    {
        var lines = new List<string> { "[BuildingGallery] 판정 미리 보기" };
        int total = 0;

        try
        {
            foreach (Pack pack in DiscoverPacks())
            {
                SortedDictionary<string, List<Entry>> byCategory = CollectBuildings(pack);
                int count = byCategory.Sum(pair => pair.Value.Count);
                total += count;

                int onDisk = AssetDatabase.IsValidFolder(pack.Path)
                    ? AssetDatabase.FindAssets("t:Prefab", new[] { pack.Path }).Length
                    : 0;

                lines.Add($"\n■ {pack.Label} — 건물 {count} / 프리팹 {onDisk}");
                foreach (KeyValuePair<string, List<Entry>> pair in byCategory)
                {
                    IEnumerable<string> sample = pair.Value
                        .Take(4)
                        .Select(entry => Path.GetFileNameWithoutExtension(entry.Path));
                    lines.Add($"    {pair.Key} ({pair.Value.Count}) — {string.Join(", ", sample)}");
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        lines.Add($"\n합계 {total}채");
        return string.Join("\n", lines);
    }

    /// <summary>
    /// 팩마다 건물 갤러리 씬을 하나씩 만든다. 결과는 콘솔 <c>[BuildingGallery]</c> 로그.
    /// </summary>
    /// <param name="interactive">
    /// false면 대화상자를 띄우지 않는다. MCP 같은 외부 도구에서 부를 때 쓴다 —
    /// 대화상자가 뜨면 사람이 누를 때까지 에디터가 멈춘다.
    /// </param>
    public static void BuildAll(bool interactive)
    {
        // 플레이 중에는 EditorSceneManager.NewScene이 예외를 던진다. 절반쯤 만들다
        // 멈추면 열려 있던 씬도 못 돌려놓으므로 들어가기 전에 막는다.
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            const string message = "플레이 모드에서는 씬을 만들 수 없습니다. 정지하고 다시 실행하세요.";
            if (interactive)
            {
                EditorUtility.DisplayDialog("건물 갤러리", message, "확인");
            }
            else
            {
                LogPrinter.LogError($"[BuildingGallery] {message}");
            }
            return;
        }

        if (interactive && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        // 갤러리 씬을 여느라 열려 있던 씬이 닫힌다. 작업하던 씬으로 되돌려 놓는다.
        string originalScene = SceneManager.GetActiveScene().path;

        Directory.CreateDirectory(GalleryFolder);
        AssetDatabase.Refresh();

        var report = new List<string>();
        int totalBuildings = 0;
        int builtScenes = 0;

        try
        {
            foreach (Pack pack in DiscoverPacks())
            {
                SortedDictionary<string, List<Entry>> byCategory = CollectBuildings(pack);
                int count = byCategory.Sum(pair => pair.Value.Count);
                if (count == 0)
                {
                    report.Add($"{pack.Label} — 건물 없음 (건너뜀)");
                    continue;
                }

                string scenePath = BuildScene(pack, byCategory);
                totalBuildings += count;
                builtScenes++;
                report.Add($"{pack.Label} — {count}채 / 분류 {byCategory.Count}개 → {scenePath}");
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();

            // 중간에 실패해도 작업하던 씬으로는 돌려놓는다. 갤러리 씬이 열린 채로
            // 남으면 다음에 무심코 그 위에 작업하게 된다.
            if (!string.IsNullOrEmpty(originalScene))
            {
                EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
            }
        }

        string summary =
            $"[BuildingGallery] 씬 {builtScenes}개 / 건물 {totalBuildings}채\n"
            + string.Join("\n", report);
        LogPrinter.Log(LogTag.BuildingGallery, summary);

        if (interactive)
        {
            EditorUtility.DisplayDialog("건물 갤러리 생성 완료", summary, "확인");
        }
    }

    // ---------------------------------------------------------------- 팩 찾기

    /// <summary><see cref="ThirdPartyRoot"/> 아래를 훑어 씬을 만들 팩 목록을 만든다.
    /// 목록을 코드에 박아 두면 팩을 새로 임포트할 때마다 이 파일을 고쳐야 한다.</summary>
    private static IEnumerable<Pack> DiscoverPacks()
    {
        if (!AssetDatabase.IsValidFolder(ThirdPartyRoot))
        {
            yield break;
        }

        foreach (string top in AssetDatabase.GetSubFolders(ThirdPartyRoot).OrderBy(p => p))
        {
            string topName = Path.GetFileName(top);

            if (SplitPublishers.Contains(topName))
            {
                foreach (string child in AssetDatabase.GetSubFolders(top).OrderBy(p => p))
                {
                    string childName = Path.GetFileName(child);
                    yield return new Pack(
                        child, $"{topName} · {childName}", Sanitize($"{topName}_{childName}"));
                }
                continue;
            }

            yield return new Pack(top, topName, Sanitize(topName));
        }
    }

    /// <summary>파일 이름으로 쓸 수 있게 공백·기호를 없앤다.</summary>
    private static string Sanitize(string name)
    {
        var builder = new System.Text.StringBuilder(name.Length);
        foreach (char c in name)
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(c);
            }
        }
        return builder.Length == 0 ? "Pack" : builder.ToString();
    }

    // ---------------------------------------------------------------- 고르기

    /// <summary>팩 안의 건물을 원본 폴더별로 묶어 돌려준다.</summary>
    private static SortedDictionary<string, List<Entry>> CollectBuildings(Pack pack)
    {
        var byCategory = new SortedDictionary<string, List<Entry>>(System.StringComparer.Ordinal);
        if (!AssetDatabase.IsValidFolder(pack.Path))
        {
            return byCategory;
        }

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { pack.Path });
        for (int i = 0; i < guids.Length; i++)
        {
            if (i % 100 == 0)
            {
                EditorUtility.DisplayProgressBar(
                    $"{pack.Label} — 건물 고르는 중", $"{i}/{guids.Length}", i / (float)guids.Length);
            }

            string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (IsExcludedPath(assetPath, pack.Path))
            {
                continue;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null || !IsBuilding(prefab, out Bounds bounds))
            {
                continue;
            }

            string category = CategoryOf(assetPath, pack.Path);
            if (!byCategory.TryGetValue(category, out List<Entry> list))
            {
                list = new List<Entry>();
                byCategory.Add(category, list);
            }
            list.Add(new Entry(assetPath, prefab, bounds));
        }

        EditorUtility.ClearProgressBar();
        return byCategory;
    }

    /// <summary>팩 루트 아래 상대 폴더. 갤러리에서 분류 이름이자 구역 이름이 된다.</summary>
    private static string CategoryOf(string assetPath, string packPath)
    {
        string directory = Path.GetDirectoryName(assetPath);
        directory = directory == null ? string.Empty : directory.Replace('\\', '/');

        string category = directory.StartsWith(packPath, System.StringComparison.Ordinal)
            ? directory.Substring(packPath.Length).Trim('/')
            : directory;

        return string.IsNullOrEmpty(category) ? "(root)" : category;
    }

    /// <summary>제외 폴더·이름에 걸리는지. 팩 루트 자체의 이름은 보지 않는다 —
    /// <c>PolygonNature</c>처럼 팩 이름에 제외 단어가 들어 있으면 통째로 사라진다.</summary>
    private static bool IsExcludedPath(string assetPath, string packPath)
    {
        string directory = Path.GetDirectoryName(assetPath);
        directory = directory == null ? string.Empty : directory.Replace('\\', '/');
        if (directory.StartsWith(packPath, System.StringComparison.Ordinal))
        {
            directory = directory.Substring(packPath.Length);
        }
        directory = directory.ToLowerInvariant();

        foreach (string segment in ExcludedSegments)
        {
            if (directory.Contains(segment))
            {
                return true;
            }
        }

        // 이름은 낱말 단위로 본다. 부분 일치로 보면 "car"가 Bumper_Cars_Booth(놀이기구
        // 매표소)에까지 걸린다. 대신 복수형은 같은 낱말로 친다 — Clouds_Japan,
        // SM_Env_Background_Islands_01처럼 복수로만 쓰인 이름이 실제로 빠져나갔다.
        foreach (string word in Path.GetFileNameWithoutExtension(assetPath)
                     .ToLowerInvariant().Split('_', ' ', '-'))
        {
            if (ExcludedNames.Contains(word))
            {
                return true;
            }

            if (word.Length > 3 && word.EndsWith("s", System.StringComparison.Ordinal)
                && ExcludedNames.Contains(word.Substring(0, word.Length - 1)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>치수로 건물인지 본다. <paramref name="bounds"/>는 프리팹 루트 기준이다.</summary>
    private static bool IsBuilding(GameObject prefab, out Bounds bounds)
    {
        if (!TryMeasure(prefab, out bounds))
        {
            return false;
        }

        float footprint = Mathf.Max(bounds.size.x, bounds.size.z);
        float height = bounds.size.y;

        if (footprint > MaxFootprint)
        {
            return false;
        }

        bool bigEnough = footprint >= MinFootprint && height >= MinHeight;
        bool tallStructure = height >= TallHeight && footprint >= TallMinFootprint;
        return bigEnough || tallStructure;
    }

    /// <summary>
    /// 프리팹 루트 기준 바운즈를 잰다.
    ///
    /// <c>Renderer.bounds</c>를 쓰지 않는 이유가 둘 있다. 꺼져 있는(<c>SetActive(false)</c>)
    /// 오브젝트는 값이 갱신되어 있지 않고, 파티클·트레일 렌더러는 실행 전 바운즈가 엉뚱하게
    /// 커서 VFX 프리팹이 전부 "건물"로 잡힌다. 그래서 메쉬 바운즈를 직접 변환한다.
    /// </summary>
    private static bool TryMeasure(GameObject prefab, out Bounds bounds)
    {
        bounds = new Bounds();
        bool any = false;

        Matrix4x4 worldToRoot = prefab.transform.worldToLocalMatrix;

        foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || filter.GetComponent<MeshRenderer>() == null)
            {
                continue;
            }
            Encapsulate(ref bounds, ref any,
                filter.sharedMesh.bounds, worldToRoot * filter.transform.localToWorldMatrix);
        }

        foreach (SkinnedMeshRenderer skinned in
            prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skinned.sharedMesh == null)
            {
                continue;
            }
            Encapsulate(ref bounds, ref any,
                skinned.sharedMesh.bounds, worldToRoot * skinned.transform.localToWorldMatrix);
        }

        return any;
    }

    /// <summary>메쉬 바운즈의 여덟 꼭짓점을 옮겨 담는다. 회전한 자식이 있으면 중심과
    /// 크기만 옮겨서는 안 맞는다.</summary>
    private static void Encapsulate(
        ref Bounds bounds, ref bool any, Bounds meshBounds, Matrix4x4 matrix)
    {
        Vector3 center = meshBounds.center;
        Vector3 extents = meshBounds.extents;

        for (int corner = 0; corner < 8; corner++)
        {
            var offset = new Vector3(
                (corner & 1) == 0 ? -extents.x : extents.x,
                (corner & 2) == 0 ? -extents.y : extents.y,
                (corner & 4) == 0 ? -extents.z : extents.z);

            Vector3 point = matrix.MultiplyPoint3x4(center + offset);
            if (!any)
            {
                bounds = new Bounds(point, Vector3.zero);
                any = true;
            }
            else
            {
                bounds.Encapsulate(point);
            }
        }
    }

    // ---------------------------------------------------------------- 씬 만들기

    private static string BuildScene(Pack pack, SortedDictionary<string, List<Entry>> byCategory)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateEnvironment();

        var packRoot = new GameObject($"=== {pack.Label} ===");
        CreateLabel(packRoot.transform, pack.Label, new Vector3(0f, 7f, 10f), 0.9f);

        int total = byCategory.Sum(pair => pair.Value.Count);
        int placed = 0;
        float z = 0f;
        float widest = 0f;

        foreach (KeyValuePair<string, List<Entry>> pair in byCategory)
        {
            List<Entry> entries = pair.Value;
            entries.Sort((a, b) => System.StringComparer.Ordinal.Compare(a.Path, b.Path));

            // 하이어라키에는 마지막 폴더 이름만 쓴다. 전체 경로를 그대로 쓰면
            // "Low Poly Ultimate Pack/_M/Prefabs_M/Medieval_M" 처럼 길어서 창을 넓혀도
            // 뒤쪽(정작 구분되는 부분)이 잘린다. 전체 경로는 씬 안 이름표에 적는다.
            int lastSlash = pair.Key.LastIndexOf('/');
            string shortName = lastSlash < 0 ? pair.Key : pair.Key.Substring(lastSlash + 1);

            var categoryRoot = new GameObject($"{shortName} ({entries.Count})");
            categoryRoot.transform.SetParent(packRoot.transform, false);
            categoryRoot.transform.localPosition = new Vector3(0f, 0f, z);
            // 이름표에도 짧은 이름을 쓴다. 전체 경로를 0.8 크기로 세우면 글자 폭이
            // 60m를 넘어 뒤쪽 분류까지 덮는다. 어느 팩인지는 씬 이름이 이미 말해 준다.
            CreateLabel(categoryRoot.transform,
                $"▼ {shortName}  ({entries.Count})", new Vector3(0f, 4f, 4f), 0.6f);

            float depth = LayOutCategory(entries, categoryRoot.transform, ref placed, total,
                pack.Label, out float width);

            widest = Mathf.Max(widest, width);
            z -= depth + CategoryGap;
        }

        CreateGround(widest, -z);

        string scenePath = $"{GalleryFolder}/Buildings_{pack.Id}.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        return scenePath;
    }

    /// <summary>
    /// 한 분류를 줄바꿈 격자로 놓고, 쓴 깊이를 돌려준다.
    ///
    /// 칸 크기를 하나로 통일하지 않는다. 팩 안에 60m짜리 경기장과 4m짜리 헛간이 같이
    /// 있으면 통일된 칸은 경기장에 맞춰지고, 헛간 수십 채가 빈 벌판에 점처럼 흩어진다.
    /// 대신 건물마다 제 폭만큼만 차지하고 줄이 <see cref="RowWidthLimit"/>를 넘으면 내린다.
    /// </summary>
    private static float LayOutCategory(
        List<Entry> entries, Transform parent, ref int placed, int total, string packLabel,
        out float widthUsed)
    {
        float x = 0f;
        float z = 0f;
        float rowDepth = 0f;
        widthUsed = 0f;

        foreach (Entry entry in entries)
        {
            float width = entry.Bounds.size.x + ItemGap;
            float depth = entry.Bounds.size.z + ItemGap + LabelSpace;

            if (x > 0f && x + width > RowWidthLimit)
            {
                z -= rowDepth;
                x = 0f;
                rowDepth = 0f;
            }

            if (placed % 25 == 0)
            {
                EditorUtility.DisplayProgressBar(
                    $"{packLabel} — 배치 중", $"{placed}/{total}", placed / (float)total);
            }

            var instance = PrefabUtility.InstantiatePrefab(entry.Prefab) as GameObject;
            if (instance != null)
            {
                instance.transform.SetParent(parent, false);

                // 피벗이 어디에 있든 칸 한가운데에, 밑면을 바닥(y=0)에 맞춰 놓는다.
                Vector3 slot = new Vector3(x + width * 0.5f, 0f, z - depth * 0.5f);
                instance.transform.localPosition = slot - new Vector3(
                    entry.Bounds.center.x, entry.Bounds.min.y, entry.Bounds.center.z);

                CreateLabel(parent, instance.name,
                    new Vector3(slot.x, 0.2f, z - depth + LabelSpace * 0.5f), 0.25f);
                placed++;
            }

            x += width;
            rowDepth = Mathf.Max(rowDepth, depth);
            widthUsed = Mathf.Max(widthUsed, x);
        }

        return -z + rowDepth;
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
        camera.farClipPlane = 5000f;
        cameraObject.transform.position = new Vector3(30f, 35f, 40f);
        cameraObject.transform.rotation = Quaternion.Euler(35f, 180f, 0f);

        // 씬만 열어 Play를 누르면 바로 날아다니며 볼 수 있다. 부트스트랩에 의존하지 않는다.
        cameraObject.AddComponent<ShowcaseFlyCamera>();
        cameraObject.AddComponent<AudioListener>();
    }

    private static void CreateGround(float width, float depth)
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";

        // Plane 원본이 10m라 localScale 1 = 10m다.
        float w = Mathf.Max(20f, width + 20f);
        float d = Mathf.Max(20f, depth + 20f);
        ground.transform.localScale = new Vector3(w / 10f, 1f, d / 10f);
        ground.transform.position = new Vector3(width * 0.5f, -0.01f, -depth * 0.5f);
        ground.isStatic = true;
    }

    /// <summary>씬 뷰에서 이름을 읽을 수 있게 3D 텍스트를 세운다.</summary>
    private static void CreateLabel(
        Transform parent, string text, Vector3 localPosition, float size)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Shared/Fonts/Resources/Fonts/Binggrae.ttf");
        if (font == null)
        {
            return; // 폰트를 못 찾으면 이름표만 생략한다. 배치 자체는 영향 없다.
        }

        var labelObject = new GameObject($"[label] {text}");
        labelObject.transform.SetParent(parent, false);
        labelObject.transform.localPosition = localPosition;

        // 분류는 -Z 방향으로 쌓이므로 보는 쪽은 +Z다. TextMesh는 그대로 두면 -Z를 보고
        // 서서, 정작 보는 쪽에서는 글자가 좌우로 뒤집혀 읽힌다.
        labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        TextMesh mesh = labelObject.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.font = font;
        mesh.fontSize = 64;
        mesh.characterSize = size;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.color = Color.black;
        labelObject.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }
}
