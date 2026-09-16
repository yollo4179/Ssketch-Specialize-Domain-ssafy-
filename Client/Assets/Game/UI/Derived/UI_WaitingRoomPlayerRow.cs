using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_WaitingRoomPlayerRow : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _playerLabel, _roleLabel, _skinLabel;
    [SerializeField] private Button _kickButton;
    private ulong _playerId;
    public event Action<ulong> KickRequested;

    private void Awake()
    {
        if (_playerLabel == null || _roleLabel == null || _skinLabel == null || _kickButton == null)
            throw new InvalidOperationException("UI_WaitingRoomPlayerRow Prefab의 UI 참조를 확인해 주세요.");
        ApplyCompactLayout();
        _kickButton.onClick.AddListener(OnKick);
    }

    public void Render(RoomPlayer player, int slot, ulong hostId, ulong localId, bool localIsHost, bool busy,
        CharacterSkinCatalog skinCatalog = null)
    {
        bool occupied = player != null;
        _roleLabel.gameObject.SetActive(occupied); _skinLabel.gameObject.SetActive(occupied);
        _kickButton.gameObject.SetActive(occupied && localIsHost && player.Id != localId);
        if (!occupied) { _playerLabel.text = $"{slot}. 빈 자리"; return; }
        _playerId = player.Id;
        bool isMe = player.Id == localId; bool isHost = player.Id == hostId;
        _playerLabel.text = $"{slot}. {player.Nickname}  (ID {player.Id})" + (isMe ? "  [나]" : string.Empty);
        _roleLabel.text = isHost ? "방장" : player.IsReady ? "준비 완료" : "대기 중";
        _roleLabel.color = isHost || player.IsReady ? new Color(.35f, 1f, .62f) : new Color(1f, .75f, .3f);
        _skinLabel.text = skinCatalog != null
            ? skinCatalog.DisplayName(player.SkinId)
            : $"스킨 {player.SkinId}";
        _kickButton.interactable = !busy;
    }
    private void OnKick() => KickRequested?.Invoke(_playerId);

    private void ApplyCompactLayout()
    {
        HorizontalLayoutGroup layout = GetComponent<HorizontalLayoutGroup>();
        if (layout != null)
        {
            layout.padding = new RectOffset(6, 6, 4, 4);
            layout.spacing = 4f;
        }

        LayoutElement rootLayout = GetComponent<LayoutElement>();
        if (rootLayout != null) rootLayout.preferredHeight = 42f;

        LayoutElement[] childLayouts = GetComponentsInChildren<LayoutElement>(true);
        for (int i = 0; i < childLayouts.Length; i++)
            if (childLayouts[i] != rootLayout) childLayouts[i].preferredHeight = 34f;

        _playerLabel.fontSize = 14f;
        _roleLabel.fontSize = 13f;
        _skinLabel.fontSize = 13f;
    }

    private void OnDestroy()
    { _kickButton?.onClick.RemoveListener(OnKick); }
}
