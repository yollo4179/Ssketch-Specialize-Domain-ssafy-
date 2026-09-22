using UnityEngine;

/// <summary>
/// 결투 중에 화면 위에 남은 사람과 승부 결과를 띄웁니다.
/// </summary>
/// <remarks>
/// <b>왜 필요한가.</b> 장외패는 떨어진 순간 화면에서 상대가 사라지는 것으로만 보여서,
/// 누가 떨어졌는지도 몇 명이 남았는지도 알 수 없습니다. 특히 동점자가 아니라 결투에
/// 끼지 못한 사람은 마을에 남아 있어, 안내가 없으면 게임이 멈춘 것으로 보입니다.
///
/// <see cref="EndingEntryPoint"/>·<see cref="HostAuthorityPlaytestRunner"/>와 같은
/// IMGUI 방식입니다. 결투는 한 판에 한 번 잠깐 뜨는 화면이라 UI 프리팹을 만들 만큼의
/// 수명이 없습니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class DuelArenaHud : MonoBehaviour
{
    private DuelArenaBout _bout;
    private bool _localIsFighting;
    private GUIStyle _title;
    private GUIStyle _line;

    public void Bind(DuelArenaBout bout, bool localIsFighting)
    {
        _bout = bout;
        _localIsFighting = localIsFighting;
    }

    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        if (_bout == null || FallTransitionPresenter.IsPlaying) return;

        EnsureStyles();

        GUI.Label(
            new Rect(0f, Screen.height * 0.06f, Screen.width, 40f),
            _bout.IsSettled ? "결투 종료" : "동점 — 결투", _title);

        GUI.Label(
            new Rect(0f, Screen.height * 0.12f, Screen.width, 28f),
            HeadlineText(), _line);

        DrawRoster();
    }

    private string HeadlineText()
    {
        if (_bout.IsSettled)
        {
            return _bout.Winner != null
                ? $"장외패 — {_bout.Winner.DisplayName} 우승"
                : "승자를 가리지 못했습니다";
        }

        if (!_localIsFighting)
        {
            // 결투에 끼지 못한 사람에게는 "기다리는 중"이라고 말해 줘야 합니다.
            return $"동점자 {_bout.StandingCount}명이 겨루는 중입니다";
        }

        return $"밀어서 떨어뜨리십시오 — {_bout.StandingCount}명 남음";
    }

    /// <summary>참가자 이름을 세로로 세우고 떨어진 사람에 줄을 긋듯 흐리게 둡니다.</summary>
    private void DrawRoster()
    {
        System.Collections.Generic.IReadOnlyList<DuelArenaBout.Fighter> fighters = _bout.Fighters;
        float y = Screen.height * 0.18f;

        for (int index = 0; index < fighters.Count; index++)
        {
            DuelArenaBout.Fighter fighter = fighters[index];

            _line.normal.textColor = fighter.IsOut
                ? new Color(0.62f, 0.62f, 0.66f, 0.75f)
                : (fighter.IsLocalPlayer ? new Color(1f, 0.88f, 0.45f) : Color.white);

            GUI.Label(
                new Rect(0f, y, Screen.width, 24f),
                fighter.IsOut ? $"{fighter.DisplayName} — 장외" : fighter.DisplayName,
                _line);

            y += 24f;
        }

        _line.normal.textColor = Color.white;
    }

    private void EnsureStyles()
    {
        if (_title != null) return;

        _title = new GUIStyle(GUI.skin.label)
        {
            font = UIFonts.LegacyBold,
            fontSize = 30,
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Normal,
        };
        _title.normal.textColor = new Color(1f, 0.72f, 0.4f);

        _line = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleCenter,
        };
        _line.normal.textColor = Color.white;
    }
}
