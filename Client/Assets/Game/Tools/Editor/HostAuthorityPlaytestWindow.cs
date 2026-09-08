using UnityEditor;
using UnityEngine;

/// <summary>
/// 호스트 권위 이동·공격을 인게임에서 시험할 때 쓰는 창입니다.
/// </summary>
/// <remarks>
/// 씬을 고치지 않습니다. 설정만 <see cref="EditorPrefs"/>에 남기고,
/// <see cref="HostAuthorityPlaytestRunner"/>가 Play 시작 직후 스스로 붙어 그 값을 읽습니다.
/// 끄면 다음 Play부터 평소대로 돌아갑니다 —
/// <see cref="DevPlaytestWindow"/>와 같은 방식입니다.
///
/// <b>로비·방 흐름과 무관합니다.</b> 호스트 권위 경로는 9103 권위 구성만 있으면
/// 성립하므로 InGameScene을 직접 열어 Play해도 됩니다. 로그인이 필요한 Quick Playtest와
/// 헷갈리지 않도록 창을 따로 두었습니다.
/// </remarks>
public sealed class HostAuthorityPlaytestWindow : EditorWindow
{
    private bool _enabled;
    private bool _startLoopbackHost;
    private string _address;

    [MenuItem("Tools/SSketch/Host Authority Playtest")]
    private static void Open()
    {
        HostAuthorityPlaytestWindow window =
            GetWindow<HostAuthorityPlaytestWindow>(false, "Host Authority Playtest");
        window.minSize = new Vector2(380f, 320f);
        window.Load();
        window.Show();
    }

    private void OnEnable() => Load();

    private void Load()
    {
        _enabled = HostAuthorityPlaytestRunner.ReadEditorEnabled();
        _startLoopbackHost = HostAuthorityPlaytestRunner.ReadEditorStartHost();
        _address = HostAuthorityPlaytestRunner.ReadEditorAddress();
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Play를 누르면 가짜 호스트를 띄우고 클라이언트를 거기에 붙입니다.\n" +
            "InGameScene을 열어 두고 실행하세요. 로그인·방 입장은 거치지 않습니다.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();

        _enabled = EditorGUILayout.ToggleLeft("호스트 권위 시험 사용", _enabled);

        using (new EditorGUI.DisabledScope(!_enabled))
        {
            _startLoopbackHost = EditorGUILayout.ToggleLeft(
                "이 창이 가짜 호스트를 띄운다", _startLoopbackHost);
            _address = EditorGUILayout.TextField("주소", _address);
        }

        if (EditorGUI.EndChangeCheck())
        {
            HostAuthorityPlaytestRunner.WriteEditorConfiguration(
                _enabled, _startLoopbackHost, _address);
        }

        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button(_enabled ? "호스트 권위로 Play" : "그냥 Play", GUILayout.Height(30f)))
            {
                HostAuthorityPlaytestRunner.WriteEditorConfiguration(
                    _enabled, _startLoopbackHost, _address);
                EditorApplication.isPlaying = true;
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("무엇을 봐야 하는가", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "화면 왼쪽 위 HUD가 판단 근거입니다.\n\n" +
            "· 내 Entity가 0이 아니고 시뮬레이션이 '진행'이어야 합니다.\n" +
            "· 움직일 때 '입력 batch'가 늘어야 합니다. 안 늘면 예측만 돌고 있습니다.\n" +
            "· '미확정'이 계속 쌓이면 확정 tick이 돌아오지 않는 것입니다.\n" +
            "· '재조정' 보정치가 매 프레임 크게 튀면 예측 규칙이 호스트와 어긋난 것입니다.\n" +
            "· '모르는 Entity'가 계속 오르면 TCP Spawn 경로가 끊긴 것입니다.",
            MessageType.None);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("2인 테스트", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "에디터가 가짜 호스트를 띄우고, 빌드한 실행 파일을 참가로 붙입니다.\n" +
            "가짜 호스트는 한쪽만 띄워야 하므로 참가하는 쪽은 -nohost를 줍니다.\n\n" +
            $"Client.exe -hostauthoritytest -nohost -address {_address}",
            MessageType.None);

        if (GUILayout.Button("참가용 실행 인자 복사"))
        {
            EditorGUIUtility.systemCopyBuffer =
                $"-hostauthoritytest -nohost -address {_address}";
            ShowNotification(new GUIContent("복사했습니다"));
        }
    }
}
