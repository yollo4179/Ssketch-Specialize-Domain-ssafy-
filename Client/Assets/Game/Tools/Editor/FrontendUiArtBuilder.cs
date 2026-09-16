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
        "Assets/Game/UI/WaitingRoom/Prefabs/Visuals/PF_WaitingRoomRosterVisual.prefab",
        "Assets/Game/UI/WaitingRoom/Prefabs/Visuals/PF_RoomCodeVisual.prefab",
        "Assets/Game/UI/WaitingRoom/Prefabs/Visuals/PF_RoomVoiceVisual.prefab",
        "Assets/Game/UI/WaitingRoom/Prefabs/Visuals/PF_RoomChatVisual.prefab",
        "Assets/Game/UI/Ending/Prefabs/Visuals/PF_EndingNavigationVisual.prefab",
        "Assets/Game/UI/InGame/Prefabs/Visuals/PF_DrawingSessionVisual.prefab",
        "Assets/Game/UI/InGame/Prefabs/Visuals/PF_DrawingFinishVisual.prefab"
    };
    private static Color Ink => Hex("3e3023");
    private static Color Dim => Hex("746249");
    private static readonly string[] Names = { "노을화가", "숲속산책", "작은붓", "빈 자리" };

    [MenuItem("Tools/SSketch/InGame HUD Art/Build Develop UI Extensions")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play Mode를 종료한 뒤 실행해 주세요.");
        InGameHudArtBuilder.Build();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            RectTransform[] roots = { Roster(scene), RoomCode(scene), Voice(scene), Chat(scene), Ending(scene), DrawingSession(scene), DrawingFinish(scene) };
            for (int i = 0; i < roots.Length; i++) Save(roots[i], Path.GetDirectoryName(Paths[i]).Replace('\\','/') + "/");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
        Debug.Log("최신 develop 대응 시각 프리팹 7종 생성 완료. 입력/게임 서비스 연결은 포함하지 않습니다.");
    }
    private static Image Panel(string name, Transform parent, float x, float y, float w, float h, bool wood = false, float border = 12)
    { return Pic(name, parent, wood ? "wood-frame" : "paper-frame", x, y, w, h, (wood ? 20f : 18f) / border); }
    private static void Text(string name, Transform parent, string text, float x, float y, float w, float h = 36, float size = 25, bool bold = false, Color? color = null)
    { Label(name, parent, text, x, y, w, h, size, bold, color); }
    private static void Icon(string name, Transform parent, string icon, float x, float y, float size = 28, Color? color = null)
    { Pic(name, parent, "icon-" + icon, x, y, size, size).color = color ?? Ink; }
    private static void ActionVisual(string name, Transform parent, string caption, float x, float y, float w, float h = 54, bool primary = false)
    {
        var image = Pic(name, parent, primary ? "button-primary" : "tool-normal", x, y, w, h);
        Label(name + "Label", image.transform, caption, 10, 4, w - 20, h - 8, 25, true,
            primary ? Hex("fff3d6") : Ink, TextAlignmentOptions.Center);
    }
    private static RectTransform Roster(Scene scene)
    {
        var root = Root("PF_WaitingRoomRosterVisual", scene, 880, 484);
        Panel("RosterHeader", root, 0, 0, 880, 60, true);
        Key(root, "RosterTabKey", "Tab", 20, 14, 56, 32);
        Text("RosterSummary", root, "숲속 작은 전시회  ·  3/4명  ·  준비 2/3", 90, 12, 722, 38, 25, true);
        Icon("RosterChevron", root, "chevron", 827, 18, 24);
        var body = Panel("RosterExpandedBody", root, 0, 70, 880, 414, false, 18).transform;
        Text("RoomDetailLabel", body, "3 라운드  ·  공개  ·  대기 중", 24, 20, 820, 38, 25);
        Text("PlayerListLabel", body, "참가자", 24, 65, 340, 38, 25, true);
        Text("RoleColumnLabel", body, "준비 상태", 410, 65, 140, 38, 25, true);
        Text("SkinColumnLabel", body, "캐릭터", 554, 65, 126, 38, 25, true);
        string[] status = { "방장", "준비 완료", "대기 중", "" };
        for (int i = 0; i < 4; i++)
        {
            var row = Pic("PlayerRow_" + i, body, "rounded-white", 24, 112 + i * 64, 832, 58);
            row.color = Hex(i == 0 ? "e8d29e" : "eee3c8");
            Text("PlayerName_" + i, row.transform, (i + 1) + ". " + Names[i] + (i == 0 ? "  [나]" : ""), 14, 8, 352, 40, 25, i == 0);
            Text("PlayerStatus_" + i, row.transform, status[i], 386, 8, 140, 40, 25, true, Hex(i < 2 ? "4f7144" : "95622d"));
            Text("PlayerSkin_" + i, row.transform, i == 3 ? "" : new[] {"돼지", "고양이", "토끼"}[i], 530, 8, 126, 40);
            if (i == 1 || i == 2) ActionVisual("KickVisual_" + i, row.transform, "강퇴", 692, 7, 120, 44);
        }
        Text("RosterWorldHint", body, "준비·캐릭터 변경·퇴장은 월드 패드에서", 24, 373, 832, 30, 21, false, Dim);
        return root;
    }
    private static RectTransform RoomCode(Scene scene)
    {
        var root = Root("PF_RoomCodeVisual", scene, 340, 60);
        Panel("RoomCodeFrame", root, 0, 0, 340, 60);
        Icon("RoomCodeKeyIcon", root, "key", 18, 17, 26);
        Text("RoomCodeCaption", root, "방 코드", 54, 11, 110, 38, 25);
        Text("RoomCodeValue", root, "635364", 174, 9, 150, 42, 28, true);
        return root;
    }
    private static RectTransform Voice(Scene scene)
    {
        var root = Root("PF_RoomVoiceVisual", scene, 440, 350);
        Panel("VoiceFrame", root, 0, 0, 440, 350, false, 18);
        Icon("VoiceMicIcon", root, "mic", 22, 22, 28);
        Text("VoiceTitleLabel", root, "음성 채팅", 60, 16, 196, 40, 25, true);
        Text("VoiceStatusLabel", root, "연결됨", 300, 16, 116, 40, 25, false, Hex("4f7144"));
        for (int i = 0; i < 3; i++)
        {
            Text("VoiceName_" + i, root, Names[i], 24, 76 + i * 50, 238, 42, 30);
            Text("VoiceRole_" + i, root, i == 0 ? "방장" : i == 1 ? "준비" : "대기", 269, 78 + i * 50, 95, 40, 25, false, Dim);
            Icon("VoiceState_" + i, root, i == 2 ? "mic-muted" : "mic", 378, 83 + i * 50, 26, Hex(i == 0 ? "4f7144" : "86785f"));
        }
        ActionVisual("VoiceMuteVisual", root, "V  ·  마이크 끄기", 24, 258, 392, 60);
        return root;
    }
    private static RectTransform Chat(Scene scene)
    {
        var root = Root("PF_RoomChatVisual", scene, 400, 344);
        Panel("ChatFrame", root, 0, 0, 400, 344, false, 18);
        Text("ChatTitleLabel", root, "화실 대화", 24, 18, 352, 40, 25, true);
        Text("ChatSenderLabel", root, "노을화가", 24, 82, 352, 36, 25, true, Hex("965439"));
        Text("ChatMessageLabel", root, "반가워요! 준비되면 시작해요.", 24, 124, 352, 70, 24);
        Pic("ChatInputVisual", root, "inset", 24, 259, 260, 60);
        Text("ChatPlaceholder", root, "메시지 입력", 40, 270, 228, 38, 23, false, Dim);
        ActionVisual("ChatSendVisual", root, "전송", 294, 259, 82, 60, true);
        return root;
    }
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
