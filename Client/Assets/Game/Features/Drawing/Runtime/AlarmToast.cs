using UnityEngine;

/// <summary>
/// 침입 경보/검거 알림용 화면 배너입니다. 실제 수신자가 따로 없는 싱글플레이
/// 프로토타입이라 현재 플레이어 화면에 그대로 띄웁니다. 정식 UI 프레임워크(UIManager
/// 계열 토스트)가 생기기 전까지는 OnGUI로 최소한의 가시성만 확보합니다.
/// </summary>
public sealed class AlarmToast : MonoBehaviour
{
    private static AlarmToast _instance;

    private static AlarmToast Instance
    {
        get
        {
            if (_instance == null)
            {
                GameObject go = new GameObject("AlarmToast");
                _instance = go.AddComponent<AlarmToast>();
            }

            return _instance;
        }
    }

    private string _message;
    private float _hideAtTime;

    public static void Show(string text, float durationSeconds = 3.5f)
    {
        AlarmToast toast = Instance;
        toast._message = text;
        toast._hideAtTime = Time.time + durationSeconds;
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(_message) || Time.time >= _hideAtTime)
        {
            return;
        }

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 19,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
        };
        style.normal.textColor = new Color(1f, 0.42f, 0.38f);

        GUI.Box(new Rect(Screen.width * 0.5f - 240f, 62f, 480f, 46f), _message, style);
    }
}
