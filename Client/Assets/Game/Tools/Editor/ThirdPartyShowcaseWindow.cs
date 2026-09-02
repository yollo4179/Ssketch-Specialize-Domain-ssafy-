using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 팩 하나를 골라 그 팩만 담긴 쇼케이스 씬을 만드는 창.
/// 전체 팩을 한 씬에 넣는 샘플 맵과 달리, 여기서는 제한 없이 전부 배치할 수 있다.
/// 씬은 팩마다 따로 저장된다(<c>Assets/_Showcase/Pack_&lt;Id&gt;.unity</c>).
/// </summary>
public sealed class ThirdPartyShowcaseWindow : EditorWindow
{
    /// <summary>0이면 제한 없음(전체). 창을 열 때마다 전체로 시작한다.</summary>
    private int _maxPerCategory;

    private Vector2 _scroll;

    /// <summary>
    /// 개수 세기는 프로젝트 전체 검색이라 매 Repaint마다 돌리면 창이 버벅인다.
    /// 열 때와 '다시 세기'를 누를 때만 센다.
    /// </summary>
    private readonly Dictionary<string, (int OnDisk, int[] CategorySizes)> _counts =
        new Dictionary<string, (int, int[])>();

    public static void Open()
    {
        var window = GetWindow<ThirdPartyShowcaseWindow>(true, "팩 하나만 전체 보기");
        window.minSize = new Vector2(560f, 360f);
        window.RefreshCounts();
        window.Show();
    }

    private void OnEnable() => RefreshCounts();

    private void RefreshCounts()
    {
        _counts.Clear();
        foreach (ThirdPartyShowcaseBuilder.PackEntry pack in ThirdPartyShowcaseBuilder.Packs)
        {
            _counts[pack.Id] = (
                ThirdPartyShowcaseBuilder.CountOnDisk(pack),
                ThirdPartyShowcaseBuilder.GetCategorySizes(pack));
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "팩 하나만 골라 전용 씬에 배치합니다. 씬은 Assets/_Showcase/ 아래에 팩마다 " +
            "따로 저장되고, .gitignore 대상이라 커밋되지 않습니다.\n" +
            "Play를 누르면 ShowcaseFlyCamera로 날아다니며 볼 수 있습니다.",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            _maxPerCategory = EditorGUILayout.IntField(
                new GUIContent("분류당 최대 개수", "0이면 제한 없이 전부 배치합니다."),
                _maxPerCategory);
            _maxPerCategory = Mathf.Max(0, _maxPerCategory);

            if (GUILayout.Button("전체(0)", GUILayout.Width(70f)))
                _maxPerCategory = 0;
            if (GUILayout.Button("다시 세기", GUILayout.Width(80f)))
                RefreshCounts();
        }

        EditorGUILayout.Space();

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (ThirdPartyShowcaseBuilder.PackEntry pack in ThirdPartyShowcaseBuilder.Packs)
            DrawPackRow(pack);
        EditorGUILayout.EndScrollView();
    }

    private void DrawPackRow(ThirdPartyShowcaseBuilder.PackEntry pack)
    {
        if (!_counts.TryGetValue(pack.Id, out (int OnDisk, int[] CategorySizes) count))
            count = (0, System.Array.Empty<int>());

        bool imported = AssetDatabase.IsValidFolder(pack.Path);
        string scenePath = ThirdPartyShowcaseBuilder.ScenePathFor(pack);
        bool sceneExists = System.IO.File.Exists(scenePath);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(pack.Label, EditorStyles.boldLabel);

                using (new EditorGUI.DisabledScope(!imported))
                {
                    if (GUILayout.Button("씬 만들기", GUILayout.Width(90f)))
                        Build(pack);
                }

                using (new EditorGUI.DisabledScope(!sceneExists))
                {
                    if (GUILayout.Button("씬 열기", GUILayout.Width(70f)))
                        OpenScene(scenePath);
                }
            }

            if (!imported)
            {
                EditorGUILayout.LabelField(
                    $"임포트 안 됨 — {pack.Path}", EditorStyles.miniLabel);
                return;
            }

            string unit = pack.AudioPack ? "클립" : "프리팹";
            int estimate = pack.AudioPack
                ? count.OnDisk
                : ThirdPartyShowcaseBuilder.EstimatePlaced(count.CategorySizes, _maxPerCategory);
            string summary = pack.AudioPack
                ? $"{unit} {count.OnDisk}개"
                : $"{unit} {count.OnDisk}개 · 분류 {count.CategorySizes.Length}개 · " +
                  $"이번 설정으로 {estimate}개 배치";

            EditorGUILayout.LabelField(summary, EditorStyles.miniLabel);
            EditorGUILayout.LabelField(
                sceneExists ? $"씬: {scenePath}" : "씬: 아직 없음", EditorStyles.miniLabel);
        }
    }

    private void Build(ThirdPartyShowcaseBuilder.PackEntry pack)
    {
        // 창이 모달 대화상자를 띄우는 동안 자기 OnGUI를 다시 그리지 않도록 먼저 넘긴다.
        EditorApplication.delayCall += () =>
        {
            ThirdPartyShowcaseBuilder.BuildSingle(pack, _maxPerCategory);
            Repaint();
        };
    }

    private static void OpenScene(string scenePath)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
    }
}
