using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 진행 중인 QTE의 키 시퀀스와 남은 시간을 그리는 프로토타입 HUD입니다.
///
/// <b>OnGUI는 최종 인터페이스가 아닙니다</b>(<c>Client/AGENTS.md</c>). 정식 UI 프리팹이
/// 생기면 이 컴포넌트만 교체하면 되고, 규칙을 들고 있는 <see cref="QteSession"/>은
/// 손대지 않습니다.
/// </summary>
[RequireComponent(typeof(QteRunner))]
[DisallowMultipleComponent]
public sealed class QteHud : MonoBehaviour
{
    private const float PanelWidth = 520f;
    private const float PanelHeight = 96f;
    private const float KeyBoxSize = 40f;
    private const float KeyGap = 6f;

    private static readonly Color DoneColor = new Color(0.36f, 0.78f, 0.45f);
    private static readonly Color NextColor = new Color(1f, 0.86f, 0.32f);
    private static readonly Color RestColor = new Color(0.62f, 0.64f, 0.68f);
    private static readonly Color GaugeColor = new Color(0.94f, 0.51f, 0.36f);

    private QteRunner _runner;
    private GUIStyle _keyStyle;
    private GUIStyle _titleStyle;
    private Texture2D _fill;

    private void Awake()
    {
        _runner = GetComponent<QteRunner>();
    }

    private void OnDestroy()
    {
        if (_fill != null)
        {
            Destroy(_fill);
        }
    }

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        if (_runner == null || !_runner.IsRunning)
        {
            return;
        }

        QteSession session = _runner.Session;
        IReadOnlyList<eQteKey> keys = session.CurrentKeys;
        if (keys == null)
        {
            return;
        }

        EnsureResources();

        float x = Screen.width * 0.5f - PanelWidth * 0.5f;
        float y = Screen.height - PanelHeight - 96f;
        GUI.Box(new Rect(x, y, PanelWidth, PanelHeight), GUIContent.none);

        GUI.Label(new Rect(x + 14f, y + 6f, PanelWidth - 28f, 22f), BuildTitle(session), _titleStyle);

        DrawGauge(x + 14f, y + 30f, PanelWidth - 28f, session);
        DrawKeys(x, y + 44f, keys, session.InputIndex);
    }

    private string BuildTitle(QteSession session)
    {
        string name = SecurityRules.DisplayNameOf(session.Challenge.Purpose);

        string stage = session.Challenge.StageCount > 1
            ? $"  {session.StageIndex + 1} / {session.Challenge.StageCount}단계"
            : string.Empty;

        string restart = session.RestartCount > 0
            ? $"   실패 {session.RestartCount}회 — 처음부터"
            : string.Empty;

        return name + " 해제" + stage + restart + "        ESC : 그만두기";
    }

    private void DrawGauge(float x, float y, float width, QteSession session)
    {
        float ratio = session.RemainingRatio(Time.time);

        GUI.color = new Color(1f, 1f, 1f, 0.18f);
        GUI.DrawTexture(new Rect(x, y, width, 6f), _fill);

        GUI.color = GaugeColor;
        GUI.DrawTexture(new Rect(x, y, width * ratio, 6f), _fill);
        GUI.color = Color.white;
    }

    private void DrawKeys(float panelX, float y, IReadOnlyList<eQteKey> keys, int inputIndex)
    {
        float totalWidth = keys.Count * KeyBoxSize + (keys.Count - 1) * KeyGap;
        float x = panelX + PanelWidth * 0.5f - totalWidth * 0.5f;

        for (int i = 0; i < keys.Count; i++)
        {
            Rect rect = new Rect(x + i * (KeyBoxSize + KeyGap), y, KeyBoxSize, KeyBoxSize);

            _keyStyle.normal.textColor =
                i < inputIndex ? DoneColor :
                i == inputIndex ? NextColor : RestColor;

            GUI.Box(rect, QteKeys.ToDisplay(keys[i]), _keyStyle);
        }
    }

    private void EnsureResources()
    {
        if (_keyStyle == null)
        {
            _keyStyle = new GUIStyle(GUI.skin.box)
            {
                font = UIFonts.LegacyBold,
                fontSize = 20,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
            };
        }

        if (_titleStyle == null)
        {
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft,
            };
        }

        if (_fill == null)
        {
            _fill = new Texture2D(1, 1);
            _fill.SetPixel(0, 0, Color.white);
            _fill.Apply();
        }
    }
}
