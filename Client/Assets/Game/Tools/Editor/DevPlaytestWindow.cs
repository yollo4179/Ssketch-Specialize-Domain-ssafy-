using UnityEditor;
using UnityEngine;

/// <summary>
/// 이동 동기화를 시험할 때 [로비 → 방 → 대기실]을 손으로 밟지 않게 해 주는 창입니다.
/// </summary>
/// <remarks>
/// 씬을 고치지 않습니다. 설정만 <see cref="EditorPrefs"/>에 남기고,
/// <see cref="DevAutoConnectRunner"/>가 Play 시작 직후 스스로 붙어 그 값을 읽습니다.
/// 끄면 다음 Play부터 평소대로 돌아갑니다.
/// </remarks>
public sealed class DevPlaytestWindow : EditorWindow
{
    private bool _enabled;
    private string _nickname;
    private DevAutoConnectRunner.RoomEntryMode _mode;
    private string _roomTitle;

    [MenuItem("Tools/SSketch/Quick Playtest")]
    private static void Open()
    {
        DevPlaytestWindow window = GetWindow<DevPlaytestWindow>(false, "Quick Playtest");
        window.minSize = new Vector2(340f, 260f);
        window.Load();
        window.Show();
    }

    private void OnEnable() => Load();

    private void Load()
    {
        _enabled = DevAutoConnectRunner.ReadEditorEnabled();
        _nickname = DevAutoConnectRunner.ReadEditorNickname();
        _mode = DevAutoConnectRunner.ReadEditorMode();
        _roomTitle = DevAutoConnectRunner.ReadEditorRoomTitle();
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Play를 누르면 연결·로그인·방 생성/참가·대기실 이동까지 자동으로 진행합니다.\n" +
            "StartScene에서 실행하세요. 기존 화면 코드는 건드리지 않습니다.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();

        _enabled = EditorGUILayout.ToggleLeft("자동 접속 사용", _enabled);

        using (new EditorGUI.DisabledScope(!_enabled))
        {
            _nickname = EditorGUILayout.TextField("닉네임", _nickname);
            _mode = (DevAutoConnectRunner.RoomEntryMode)EditorGUILayout.EnumPopup("입장 방식", _mode);

            using (new EditorGUI.DisabledScope(_mode == DevAutoConnectRunner.RoomEntryMode.JoinFirst))
            {
                _roomTitle = EditorGUILayout.TextField("방 제목", _roomTitle);
            }
        }

        if (EditorGUI.EndChangeCheck())
        {
            DevAutoConnectRunner.WriteEditorConfiguration(_enabled, _nickname, _mode, _roomTitle);
        }

        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button(_enabled ? "자동 접속으로 Play" : "그냥 Play", GUILayout.Height(30f)))
            {
                DevAutoConnectRunner.WriteEditorConfiguration(_enabled, _nickname, _mode, _roomTitle);
                EditorApplication.isPlaying = true;
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("2인 테스트", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "에디터 한 대는 방 생성, 빌드한 실행 파일은 참가로 띄우면 됩니다.\n" +
            $"Client.exe -devplaytest -nickname 손님 -room {_roomTitle} -join",
            MessageType.None);

        if (GUILayout.Button("참가용 실행 인자 복사"))
        {
            EditorGUIUtility.systemCopyBuffer =
                $"-devplaytest -nickname 손님 -room {_roomTitle} -join";
            ShowNotification(new GUIContent("복사했습니다"));
        }
    }
}
