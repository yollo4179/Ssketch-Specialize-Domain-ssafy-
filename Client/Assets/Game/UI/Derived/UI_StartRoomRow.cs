using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 방 목록의 한 줄입니다. 열 순서는 `자물쇠 | 방 제목 | 라운드 | 인원 | 방 상태`로
/// 고정이며 헤더와 같은 폭을 씁니다(디자인 킷 §3).
/// </summary>
/// <remarks>
/// 참가 버튼이 따로 없고 <b>행 전체가 버튼</b>입니다. 들어갈 수 없는 방(게임 중이거나
/// 정원이 찬 방)은 눌리지 않게 하되, <b>행 전체를 흐리게 만들지는 않습니다.</b>
/// 방 정보는 계속 읽혀야 하므로, 못 들어가는 이유는 상태 칩의 색으로만 알립니다
/// (작업 명세서 v3 AC-07).
/// </remarks>
public sealed class UI_StartRoomRow : MonoBehaviour
{
    /// <summary>대기 중 칩 색입니다.</summary>
    private static readonly Color WaitingChipColor = new Color32(0xC8, 0xD8, 0xA9, 0xFF);

    /// <summary>게임 중 칩 색입니다(연분홍).</summary>
    private static readonly Color PlayingChipColor = new Color32(0xE8, 0xB5, 0xAC, 0xFF);

    private static readonly Color InkColor = new Color32(0x3A, 0x2A, 0x1A, 0xFF);
    private static readonly Color PlayingTextColor = new Color32(0x8C, 0x2F, 0x22, 0xFF);

    [SerializeField] private Button _rowButton;
    [SerializeField] private Image _lockIcon;
    [SerializeField] private TextMeshProUGUI _titleLabel;
    [SerializeField] private TextMeshProUGUI _roundLabel;
    [SerializeField] private TextMeshProUGUI _playersLabel;
    [SerializeField] private Image _stateChipImage;
    [SerializeField] private TextMeshProUGUI _stateLabel;

    private RoomSummary _room;
    private bool _canJoin;

    public event Action<RoomSummary> JoinRequested;

    private void Awake()
    {
        if (_rowButton == null || _lockIcon == null || _titleLabel == null ||
            _roundLabel == null || _playersLabel == null ||
            _stateChipImage == null || _stateLabel == null)
        {
            throw new InvalidOperationException(
                "UI_StartRoomRow의 열 라벨과 행 버튼 연결을 확인해 주세요.");
        }

        RoomBrowserFonts.TryApply(_titleLabel);
        RoomBrowserFonts.TryApply(_roundLabel);
        RoomBrowserFonts.TryApply(_playersLabel);
        RoomBrowserFonts.TryApply(_stateLabel);
        _rowButton.onClick.AddListener(OnRowClicked);
    }

    public void SetRoom(RoomSummary room)
    {
        _room = room ?? throw new ArgumentNullException(nameof(room));

        _lockIcon.gameObject.SetActive(room.IsPrivateRoom);
        _titleLabel.text = room.RoomTitle;

        // gameModeIdentifier에 라운드 수를 싣습니다(ROOM_BROWSER_UI.md §3).
        // 3·5가 아닌 값이 와도 숨기지 않고 그대로 보여 주어 이상함이 드러나게 합니다.
        _roundLabel.text = $"{room.GameModeIdentifier}R";
        _playersLabel.text = $"{room.PlayerCount}/{room.MaximumPlayers}";

        bool isWaiting = room.State == RoomState.Waiting;
        _stateLabel.text = isWaiting ? "대기 중" : "게임 중";
        _stateChipImage.color = isWaiting ? WaitingChipColor : PlayingChipColor;
        _stateLabel.color = isWaiting ? InkColor : PlayingTextColor;

        _canJoin = isWaiting && room.PlayerCount < room.MaximumPlayers;
        _rowButton.interactable = _canJoin;
    }

    public void SetInteractable(bool value) =>
        _rowButton.interactable = value && _canJoin;

    private void OnRowClicked()
    {
        if (_room != null && _canJoin)
            JoinRequested?.Invoke(_room);
    }

    private void OnDestroy()
    {
        if (_rowButton != null)
            _rowButton.onClick.RemoveListener(OnRowClicked);
    }
}
