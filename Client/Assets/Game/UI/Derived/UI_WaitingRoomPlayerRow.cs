using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_WaitingRoomPlayerRow : MonoBehaviour
{
    /// <summary>행 높이는 노트 괘선 간격과 같습니다(<c>UI_WaitingRoom.RulePitch</c>).
    /// 행마다 글씨가 괘선 하나에 앉습니다.</summary>
    public const float PreferredHeight = 61.7f;

    // 칸 배치입니다. 대기방 머리말이 같은 값으로 열 이름을 달기 때문에 공개합니다.
    // 내보내기 칸은 버튼이 없는 행에서도 자리를 비워 둡니다 — 비우지 않으면 방장이 보는
    // 목록과 손님이 보는 목록의 칸 위치가 달라지고 머리말과 어긋납니다.
    public const float HorizontalPadding = 6f;
    private const float ColumnSpacing = 6f;
    public const float RoleColumnWidth = 118f;
    public const float SkinColumnWidth = 104f;
    private const float KickColumnWidth = 52f;
    private const float RowWidth = 516f;
    public const float SkinColumnLeft =
        RowWidth - HorizontalPadding - KickColumnWidth - ColumnSpacing - SkinColumnWidth;
    public const float RoleColumnLeft = SkinColumnLeft - ColumnSpacing - RoleColumnWidth;

    private const float NameFontSize = 25f;
    private const float ColumnFontSize = 22f;
    private const string KickTexturePath = "Art/UI/Extra/kick";
    private static readonly Color Ink = new Color32(58, 42, 26, 255);
    private static readonly Color InkDim = new Color32(92, 72, 51, 255);
    private static readonly Color EmptySlot = new Color32(92, 72, 51, 120);
    private static readonly Color Host = new Color32(176, 82, 24, 255);
    private static readonly Color Ready = new Color32(0, 138, 60, 255);
    private static readonly Color Waiting = new Color32(128, 104, 78, 255);

    private RawImage _kickIcon;
    private bool _initialized;

    [SerializeField] private TextMeshProUGUI _playerLabel, _roleLabel, _skinLabel;
    [SerializeField] private Button _kickButton;
    private ulong _playerId;
    public event Action<ulong> KickRequested;

    private void Awake() => EnsureInitialized();

    /// <summary>
    /// 행은 목록이 접혀 있는(비활성) 동안에도 만들어집니다. 그때는 Awake가 펼칠 때까지 미뤄져
    /// <see cref="Render"/>가 먼저 돌고, 뒤늦은 Awake가 색·굵기를 기본값으로 덮어 빈 자리가
    /// 진하게 찍히고 숨긴 내보내기 아이콘이 다시 나타났습니다. 그래서 Render도 여기부터 부릅니다.
    /// </summary>
    private void EnsureInitialized()
    {
        if (_initialized) return;
        if (_playerLabel == null || _roleLabel == null || _skinLabel == null || _kickButton == null)
            throw new InvalidOperationException("UI_WaitingRoomPlayerRow Prefab의 UI 참조를 확인해 주세요.");
        _initialized = true;
        ApplyCompactLayout();
        ApplyNotebookStyle();
        _kickButton.onClick.AddListener(OnKick);
    }

    public void Render(RoomPlayer player, int slot, ulong hostId, ulong localId, bool localIsHost, bool busy,
        CharacterSkinCatalog skinCatalog = null)
    {
        EnsureInitialized();
        bool occupied = player != null;
        // 칸은 비워도 자리는 남깁니다(위 상수 주석). 글자만 지우고 버튼은 숨기기만 합니다.
        _roleLabel.text = string.Empty; _skinLabel.text = string.Empty;
        bool canKick = occupied && localIsHost && player.Id != localId;
        if (_kickIcon != null) _kickIcon.enabled = canKick;
        _kickButton.interactable = canKick && !busy;
        if (!occupied)
        {
            // 빈 자리는 흐리게 둡니다. 사람이 있는 행과 같은 굵기로 찍히면 목록이 꽉 차
            // 보여 누가 들어와 있는지 한눈에 안 들어옵니다. 번호도 뺐습니다 — 괘선이 이미
            // 줄을 나누고 인원은 머리말에 있습니다.
            _playerLabel.fontStyle = FontStyles.Normal;
            _playerLabel.color = EmptySlot;
            _playerLabel.text = "빈 자리";
            return;
        }
        _playerId = player.Id;
        bool isMe = player.Id == localId; bool isHost = player.Id == hostId;
        // 플레이어 ID는 뺐습니다. 화면에서 쓸 곳이 없고 닉네임을 밀어내기만 했습니다.
        // 이 글상자는 서식 태그가 꺼져 있으므로(닉네임에 태그를 넣어 화면을 꾸미지 못하게)
        // "(나)"도 태그 없이 붙입니다.
        _playerLabel.fontStyle = FontStyles.Bold;
        _playerLabel.color = Ink;
        _playerLabel.text = isMe ? $"{player.Nickname} (나)" : player.Nickname;
        _roleLabel.text = isHost ? "방장" : player.IsReady ? "준비 완료" : "대기 중";
        _roleLabel.color = isHost ? Host : player.IsReady ? Ready : Waiting;
        _skinLabel.text = skinCatalog != null
            ? skinCatalog.DisplayName(player.SkinId)
            : $"스킨 {player.SkinId}";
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
            // 아래쪽 여백을 작게 둬 글씨가 행 바닥의 괘선에 앉게 합니다.
            layout.padding = new RectOffset((int)HorizontalPadding, (int)HorizontalPadding, 10, 4);
            layout.spacing = ColumnSpacing;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = false;
        }

        LayoutElement rootLayout = GetComponent<LayoutElement>();
        if (rootLayout != null) rootLayout.preferredHeight = PreferredHeight;

        LayoutElement[] childLayouts = GetComponentsInChildren<LayoutElement>(true);
        for (int i = 0; i < childLayouts.Length; i++)
            if (childLayouts[i] != rootLayout) childLayouts[i].preferredHeight = PreferredHeight - 14f;

        _playerLabel.fontSize = NameFontSize;
        _roleLabel.fontSize = ColumnFontSize;
        _skinLabel.fontSize = ColumnFontSize;
        _playerLabel.fontStyle = FontStyles.Bold;
        _roleLabel.fontStyle = FontStyles.Bold;
        _skinLabel.fontStyle = FontStyles.Normal;
        _playerLabel.alignment = TextAlignmentOptions.BottomLeft;
        _roleLabel.alignment = TextAlignmentOptions.Bottom;
        _skinLabel.alignment = TextAlignmentOptions.Bottom;
        _playerLabel.overflowMode = TextOverflowModes.Ellipsis;
        _roleLabel.overflowMode = TextOverflowModes.Ellipsis;
        _skinLabel.overflowMode = TextOverflowModes.Ellipsis;

        SetPreferredWidth(_roleLabel, RoleColumnWidth);
        SetPreferredWidth(_skinLabel, SkinColumnWidth);
        SetPreferredWidth(_kickButton, KickColumnWidth);

        TextMeshProUGUI kickLabel = _kickButton.GetComponentInChildren<TextMeshProUGUI>(true);
        if (kickLabel != null) kickLabel.gameObject.SetActive(false);
    }

    private void ApplyNotebookStyle()
    {
        Image rowBackground = GetComponent<Image>();
        if (rowBackground != null) rowBackground.color = Color.clear;
        _playerLabel.color = Ink;
        _skinLabel.color = InkDim;

        Image kickBackground = _kickButton.GetComponent<Image>();
        if (kickBackground != null) kickBackground.color = Color.clear;

        GameObject iconObject = new GameObject(
            "KickIcon",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(RawImage),
            typeof(AspectRatioFitter));
        iconObject.layer = gameObject.layer;
        iconObject.transform.SetParent(_kickButton.transform, false);
        iconObject.transform.SetAsFirstSibling();

        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.anchorMin = Vector2.zero;
        iconRect.anchorMax = Vector2.one;
        iconRect.offsetMin = iconRect.offsetMax = Vector2.zero;

        RawImage icon = iconObject.GetComponent<RawImage>();
        _kickIcon = icon;
        icon.texture = Resources.Load<Texture2D>(KickTexturePath);
        icon.color = Color.white;
        icon.raycastTarget = false;

        AspectRatioFitter aspectFitter = iconObject.GetComponent<AspectRatioFitter>();
        aspectFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspectFitter.aspectRatio = 110f / 90f;
        _kickButton.targetGraphic = icon;
    }

    private static void SetPreferredWidth(Component component, float width)
    {
        LayoutElement element = component.GetComponent<LayoutElement>();
        if (element != null) element.preferredWidth = width;
    }

    private void OnDestroy()
    { _kickButton?.onClick.RemoveListener(OnKick); }
}
