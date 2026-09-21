using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_WaitingRoomPlayerRow : MonoBehaviour
{
    public const float PreferredHeight = 62f;

    /// <summary>행 안쪽 가로 여백입니다. 위쪽 "참가자" 머리글이 이름과 줄을 맞추려면
    /// 같은 값만큼 들여써야 하므로 밖에서 읽을 수 있게 둡니다.</summary>
    public const int HorizontalPadding = 4;
    private const float StandardFontSize = 25f;
    private const string KickTexturePath = "Art/UI/Extra/kick";

    /// <summary>오른쪽 세 칸의 고정 폭입니다. 이 값이 흔들리면 행끼리 줄이 어긋납니다.
    /// 역할 칸은 가장 긴 문구("준비 완료")가 잘리지 않을 만큼 잡았습니다.</summary>
    private const float RoleColumnWidth = 130f;
    private const float SkinColumnWidth = 96f;
    private const float KickColumnWidth = 58f;
    private static readonly Color Ink = new Color32(58, 42, 26, 255);
    private static readonly Color InkDim = new Color32(92, 72, 51, 255);
    private static readonly Color Ready = new Color(0f, .59f, .25f);
    private static readonly Color Waiting = new Color(.85f, .55f, 0f);

    [SerializeField] private TextMeshProUGUI _playerLabel, _roleLabel, _skinLabel;
    [SerializeField] private Button _kickButton;
    private ulong _playerId;
    private CanvasGroup _kickGroup;
    public event Action<ulong> KickRequested;

    private void Awake()
    {
        if (_playerLabel == null || _roleLabel == null || _skinLabel == null || _kickButton == null)
            throw new InvalidOperationException("UI_WaitingRoomPlayerRow Prefab의 UI 참조를 확인해 주세요.");
        ApplyCompactLayout();
        ApplyNotebookStyle();
        _kickButton.onClick.AddListener(OnKick);
    }

    public void Render(RoomPlayer player, int slot, ulong hostId, ulong localId, bool localIsHost, bool busy,
        CharacterSkinCatalog skinCatalog = null)
    {
        bool occupied = player != null;
        _roleLabel.gameObject.SetActive(occupied); _skinLabel.gameObject.SetActive(occupied);

        // 내보내기 칸은 <b>자리를 항상 남깁니다.</b> 버튼을 꺼 버리면 그 행에서만 칸이
        // 사라져 역할·스킨이 오른쪽으로 밀리고, 내 행과 남의 행의 줄이 어긋납니다.
        // 보이고 눌리는 것만 껐다 켭니다.
        bool canKick = occupied && localIsHost && player.Id != localId;
        _kickButton.gameObject.SetActive(occupied);
        SetKickVisible(canKick);
        if (!occupied)
        {
            _playerLabel.color = InkDim;
            _playerLabel.text = $"{slot}. 빈 자리";
            return;
        }
        _playerId = player.Id;
        bool isMe = player.Id == localId; bool isHost = player.Id == hostId;
        _playerLabel.color = Ink;
        // 내부 PlayerId 는 띄우지 않습니다. 사람이 서로를 알아보는 데 쓰는 것은 닉네임이고,
        // 번호는 그 옆에서 자리만 차지하며 긴 닉네임을 밀어냅니다.
        _playerLabel.text = $"{slot}. {player.Nickname}" + (isMe ? "  [나]" : string.Empty);
        _roleLabel.text = isHost ? "방장" : player.IsReady ? "준비 완료" : "대기 중";
        _roleLabel.color = isHost || player.IsReady ? Ready : Waiting;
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
            layout.padding = new RectOffset(HorizontalPadding, HorizontalPadding, 7, 7);
            layout.spacing = 3f;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = false;
        }

        LayoutElement rootLayout = GetComponent<LayoutElement>();
        if (rootLayout != null) rootLayout.preferredHeight = PreferredHeight;

        LayoutElement[] childLayouts = GetComponentsInChildren<LayoutElement>(true);
        for (int i = 0; i < childLayouts.Length; i++)
            if (childLayouts[i] != rootLayout) childLayouts[i].preferredHeight = 48f;

        _playerLabel.fontSize = StandardFontSize;
        _roleLabel.fontSize = StandardFontSize;
        _skinLabel.fontSize = StandardFontSize;
        _playerLabel.fontStyle = FontStyles.Bold;
        _roleLabel.fontStyle = FontStyles.Bold;
        _skinLabel.fontStyle = FontStyles.Bold;
        _playerLabel.overflowMode = TextOverflowModes.Ellipsis;
        _roleLabel.overflowMode = TextOverflowModes.Ellipsis;
        _skinLabel.overflowMode = TextOverflowModes.Ellipsis;

        // 줄을 맞추는 핵심입니다.
        //
        // 가로 레이아웃이 childForceExpandWidth=false 라, 늘어나는 칸이 하나도 없으면
        // 모든 칸이 <b>글자 길이만큼만</b> 차지한 채 왼쪽부터 붙습니다. 그러면 이름이
        // 길고 짧음에 따라 뒤의 역할·스킨 칸이 행마다 다른 자리에 섭니다 — 지금 증상이
        // 그것입니다.
        //
        // 이름 칸에 flexibleWidth 를 주어 남는 폭을 혼자 먹게 하면, 뒤 세 칸은 언제나
        // 오른쪽 끝에서 같은 자리에 섭니다.
        SetFlexibleWidth(_playerLabel, 1f);
        SetPreferredWidth(_roleLabel, RoleColumnWidth);
        SetPreferredWidth(_skinLabel, SkinColumnWidth);
        SetPreferredWidth(_kickButton, KickColumnWidth);

        // 칸 안에서의 정렬도 고정합니다. 안 그러면 같은 칸이어도 글자 수에 따라
        // 좌우로 흔들립니다.
        _playerLabel.alignment = TextAlignmentOptions.MidlineLeft;
        _roleLabel.alignment = TextAlignmentOptions.Midline;
        _skinLabel.alignment = TextAlignmentOptions.Midline;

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
        icon.texture = Resources.Load<Texture2D>(KickTexturePath);
        icon.color = Color.white;
        icon.raycastTarget = false;

        AspectRatioFitter aspectFitter = iconObject.GetComponent<AspectRatioFitter>();
        aspectFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspectFitter.aspectRatio = 110f / 90f;
        _kickButton.targetGraphic = icon;
    }

    /// <summary>내보내기 버튼을 보이거나 감춥니다. 자리는 그대로 둡니다.</summary>
    private void SetKickVisible(bool visible)
    {
        if (_kickGroup == null)
        {
            _kickGroup = _kickButton.GetComponent<CanvasGroup>();
            if (_kickGroup == null) _kickGroup = _kickButton.gameObject.AddComponent<CanvasGroup>();
        }

        _kickGroup.alpha = visible ? 1f : 0f;
        _kickGroup.interactable = visible;
        _kickGroup.blocksRaycasts = visible;
    }

    private static void SetFlexibleWidth(Component component, float weight)
    {
        LayoutElement element = component.GetComponent<LayoutElement>();
        if (element == null) element = component.gameObject.AddComponent<LayoutElement>();
        element.flexibleWidth = weight;
    }

    private static void SetPreferredWidth(Component component, float width)
    {
        LayoutElement element = component.GetComponent<LayoutElement>();
        if (element == null) element = component.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = width;
        element.minWidth = width;
        element.flexibleWidth = 0f;
    }

    private void OnDestroy()
    { _kickButton?.onClick.RemoveListener(OnKick); }
}
