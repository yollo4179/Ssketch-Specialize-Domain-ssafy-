using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_WaitingRoomPlayerRow : MonoBehaviour
{
    public const float PreferredHeight = 58f;
    private const float StandardFontSize = 25f;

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

    /// <summary>부모 목록의 안쪽 너비를 행 배경과 가로 레이아웃이 그대로 사용하게 합니다.</summary>
    public void StretchToParentWidth()
    {
        if (transform is not RectTransform rect) return;

        rect.anchorMin = new Vector2(0f, rect.anchorMin.y);
        rect.anchorMax = new Vector2(1f, rect.anchorMax.y);
        rect.sizeDelta = new Vector2(0f, rect.sizeDelta.y);

        LayoutElement rootLayout = GetComponent<LayoutElement>();
        if (rootLayout != null)
        {
            rootLayout.minWidth = 0f;
            rootLayout.preferredWidth = -1f;
            rootLayout.flexibleWidth = 1f;
        }
    }

    private void ApplyCompactLayout()
    {
        HorizontalLayoutGroup layout = GetComponent<HorizontalLayoutGroup>();
        if (layout != null)
        {
            layout.padding = new RectOffset(6, 6, 4, 4);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = false;
        }

        LayoutElement rootLayout = GetComponent<LayoutElement>();
        if (rootLayout != null) rootLayout.preferredHeight = PreferredHeight;

        LayoutElement[] childLayouts = GetComponentsInChildren<LayoutElement>(true);
        for (int i = 0; i < childLayouts.Length; i++)
            if (childLayouts[i] != rootLayout) childLayouts[i].preferredHeight = 50f;

        _playerLabel.fontSize = StandardFontSize;
        _roleLabel.fontSize = StandardFontSize;
        _skinLabel.fontSize = StandardFontSize;
        _playerLabel.overflowMode = TextOverflowModes.Ellipsis;
        _roleLabel.overflowMode = TextOverflowModes.Ellipsis;
        _skinLabel.overflowMode = TextOverflowModes.Ellipsis;

        SetPreferredWidth(_roleLabel, 130f);
        SetPreferredWidth(_skinLabel, 145f);
        SetPreferredWidth(_kickButton, 88f);

        TextMeshProUGUI kickLabel = _kickButton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (kickLabel != null) kickLabel.fontSize = StandardFontSize;
    }

    private static void SetPreferredWidth(Component component, float width)
    {
        LayoutElement element = component.GetComponent<LayoutElement>();
        if (element != null) element.preferredWidth = width;
    }

    private void OnDestroy()
    { _kickButton?.onClick.RemoveListener(OnKick); }
}
