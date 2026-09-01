using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_StartRoomRow : MonoBehaviour
{
    [SerializeField] private Button _joinButton;
    [SerializeField] private TextMeshProUGUI _infoLabel;
    [SerializeField] private TextMeshProUGUI _joinButtonLabel;
    private RoomSummary _room;
    private bool _canJoin;

    public event Action<RoomSummary> JoinRequested;

    private void Awake()
    {
        if (_joinButton == null || _infoLabel == null ||
            _joinButtonLabel == null)
        {
            throw new InvalidOperationException(
                "UI_StartRoomRow의 정보 라벨과 참가 버튼 연결을 확인해 주세요.");
        }

        _joinButtonLabel.text = "참가";
        UIFonts.TryApplyDefault(_infoLabel);
        UIFonts.TryApplyDefault(_joinButtonLabel);
        ConfigureHover(_joinButton);
        _joinButton.onClick.AddListener(OnJoinClicked);
    }

    public void SetRoom(RoomSummary room)
    {
        _room = room ?? throw new ArgumentNullException(nameof(room));
        string host = string.IsNullOrWhiteSpace(room.HostNickname)
            ? "정보 없음"
            : room.HostNickname;
        string mode = room.GameModeIdentifier == 0
            ? "기본 모드"
            : $"모드 #{room.GameModeIdentifier}";
        string state = room.State == RoomState.Waiting
            ? "대기 중"
            : "게임 진행 중";

        string privateLabel = room.IsPrivateRoom ? "  [비밀방]" : string.Empty;
        _infoLabel.text =
            $"<b>{room.RoomTitle}</b>{privateLabel}\n" +
            $"<size=17>방장 {host} · {room.PlayerCount}/{room.MaximumPlayers}명 · {mode} · {state}</size>";

        _canJoin = room.State == RoomState.Waiting &&
            room.PlayerCount < room.MaximumPlayers;
        _joinButton.interactable = _canJoin;
    }

    public void SetInteractable(bool value) =>
        _joinButton.interactable = value && _canJoin;

    private void OnJoinClicked()
    {
        if (_room != null && _canJoin)
            JoinRequested?.Invoke(_room);
    }

    private static void ConfigureHover(Button button)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
        colors.selectedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
        colors.pressedColor = new Color(0.75f, 0.85f, 1f, 1f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    private void OnDestroy()
    {
        if (_joinButton != null)
            _joinButton.onClick.RemoveListener(OnJoinClicked);
    }
}
