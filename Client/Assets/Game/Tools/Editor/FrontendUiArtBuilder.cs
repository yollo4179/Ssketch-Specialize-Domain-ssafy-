#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static InGameHudArtBuilder;

/// <summary>develop bfd56c7b의 UI 계약을 표현하는 독립 시각 프리팹. 런타임 UI를 교체하지 않습니다.</summary>
public static class FrontendUiArtBuilder
{
    internal const string ArtFolder = "Art/UI/Prototypes/InGameHUD/";
    private const string Fonts = "Assets/Game/Shared/Fonts/Resources/Fonts/";
    internal static readonly string[] Paths = {
        "Assets/Game/UI/Ending/Prefabs/Visuals/PF_EndingNavigationVisual.prefab",
        "Assets/Game/UI/InGame/Prefabs/Visuals/PF_DrawingSessionVisual.prefab",
        "Assets/Game/UI/InGame/Prefabs/Visuals/PF_DrawingFinishVisual.prefab"
    };
    private static Color Ink => Hex("3e3023");
    private static Color Dim => Hex("746249");

    [MenuItem("Tools/SSketch/InGame HUD Art/Build Develop UI Extensions")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play Mode를 종료한 뒤 실행해 주세요.");
        InGameHudArtBuilder.Build();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            RectTransform[] roots = { Ending(scene), DrawingSession(scene), DrawingFinish(scene) };
            for (int i = 0; i < roots.Length; i++) Save(roots[i], Path.GetDirectoryName(Paths[i]).Replace('\\','/') + "/");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
        Debug.Log("최신 develop 대응 시각 프리팹 3종 생성 완료. 입력/게임 서비스 연결은 포함하지 않습니다.");
    }
    private static Image Panel(string name, Transform parent, float x, float y, float w, float h, bool wood = false, float border = 12)
    { return Pic(name, parent, wood ? "wood-frame" : "paper-frame", x, y, w, h, (wood ? 20f : 18f) / border); }
    private static void Text(string name, Transform parent, string text, float x, float y, float w, float h = 36, float size = 25, bool bold = false, Color? color = null)
    { Label(name, parent, text, x, y, w, h, size, bold, color); }
    private static void Icon(string name, Transform parent, string icon, float x, float y, float size = 28, Color? color = null)
    { Pic(name, parent, "icon-" + icon, x, y, size, size).color = color ?? Ink; }
    private static RectTransform Ending(Scene scene)
    {
        var root = Root("PF_EndingNavigationVisual", scene, 620, 128);
        Panel("ReturnWaitingVisual", root, 0, 0, 302, 70, true, 16);
        Key(root, "ReturnEnterKey", "Enter", 20, 19, 64, 32);
        Text("ReturnWaitingLabel", root, "대기방으로", 96, 14, 190, 42, 28, true);
        Panel("ReturnMainVisual", root, 318, 0, 302, 70, true, 16);
        Icon("ReturnHomeIcon", root, "home", 341, 21, 28);
        Text("ReturnMainLabel", root, "메인화면으로", 385, 14, 218, 42, 28, true);
        Label("ReturnHintLabel", root, "대기방에서 다시 시작하거나 메인화면으로 이동할 수 있어요", 0, 85, 620, 38, 23, false, Hex("fff2d3"), TextAlignmentOptions.Center);
        return root;
    }
    private static RectTransform DrawingSession(Scene scene)
    {
        var root = Root("PF_DrawingSessionVisual", scene, 420, 278);
        Panel("DrawingPhaseFrame", root, 0, 0, 420, 70, true, 12);
        Icon("DrawingPhaseIcon", root, "sun", 18, 23, 26);
        Text("DrawingRoundLabel", root, "Round 1 / 3", 58, 9, 252, 26, 20, false, Dim);
        Text("DrawingPhaseLabel", root, "낮 · 그림 그리기", 58, 33, 252, 31, 24, true);
        Text("DrawingTimerLabel", root, "1:54", 323, 19, 82, 42, 30, true);
        Panel("DrawingTopicFrame", root, 0, 80, 420, 108, false, 12);
        Text("DrawingTopicCaption", root, "오늘의 주제", 18, 87, 380, 26, 20, false, Dim);
        var topic = Label("DrawingTopicLabel", root, "잠든 찻잔", 18, 114, 380, 68, 27, true, Ink);
        topic.textWrappingMode = TextWrappingModes.Normal;
        topic.overflowMode = TextOverflowModes.Overflow;
        Panel("DrawingProgressFrame", root, 0, 198, 420, 40, false, 6);
        Text("DrawingProgressLabel", root, "완료 2 / 4 · 내 그림은 그리는 중", 14, 202, 392, 32, 21);
        Icon("DrawingCameraIcon", root, "camera", 2, 252, 22, Hex("fff2d3"));
        Text("DrawingFixedViewLabel", root, "시점 고정 · 낮/밤 같은 화구", 34, 247, 382, 31, 21, false, Hex("fff2d3"));
        return root;
    }
    private static RectTransform DrawingFinish(Scene scene)
    {
        var root = Root("PF_DrawingFinishVisual", scene, 248, 52);
        Panel("FinishFrame", root, 0, 0, 248, 52, false, 8);
        Key(root, "FinishKey", "F", 28, 10);
        Text("FinishLabel", root, "편집 종료", 74, 6, 156, 40, 25, true);
        return root;
    }
}
#endif
