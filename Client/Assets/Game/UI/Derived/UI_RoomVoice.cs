using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>대기방 왼쪽에 음성 참가자와 발화 상태를 표시하는 고정 오버레이입니다.</summary>
public sealed class UI_RoomVoice : UIFixed
{
    internal const float AccountRowHeight = 66f;
    internal const float AccountRowGap = 6f;
    internal const float AccountNicknameFontSize = 27f;

    private const float PanelWidth = 366f;
    private const float PanelHeight = 390f;
    private const float ListWidth = 342f;
    private const float ListHeight = 282f;
    private const string WoodTexturePath = "Art/UI/Export/DayTheme/button_wood_blank";

    internal static readonly Color Ink = new Color32(58, 42, 26, 255);
    internal static readonly Color InkDim = new Color32(92, 72, 51, 255);
    internal static readonly Color Leaf = new Color32(173, 213, 126, 255);
    internal static readonly Color Muted = new Color32(196, 69, 47, 255);
    internal static readonly Color Cream = new Color32(246, 230, 190, 255);

    private enum Buttons { MuteButton }
    private enum Texts { TitleLabel, StatusLabel, MuteLabel }
    private enum Objects { AccountListRoot }

    private readonly List<UI_RoomVoiceAccountRow> _accountRows = new();
    private VoiceChatService _voice;
    private IRoomService _room;
    private TextMeshProUGUI _statusLabel;
    private TextMeshProUGUI _muteLabel;
    private Button _muteButton;
    private RectTransform _accountListRoot;

    internal static Texture2D WoodTexture { get; private set; }

    public static UI_RoomVoice Create(Transform fixedRoot)
    {
        if (fixedRoot == null) throw new ArgumentNullException(nameof(fixedRoot));

        WoodTexture ??= Resources.Load<Texture2D>(WoodTexturePath);

        GameObject panelObject = new GameObject(
            "UI_RoomVoice",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(UI_RoomVoice));
        RectTransform panel = panelObject.GetComponent<RectTransform>();
        panel.SetParent(fixedRoot, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, .5f);
        panel.anchoredPosition = new Vector2(24f, 0f);
        panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);

        Image panelHitArea = panelObject.GetComponent<Image>();
        panelHitArea.color = Color.clear;
        panelHitArea.raycastTarget = false;

        UI_RoomVoice view = panelObject.GetComponent<UI_RoomVoice>();
        view.Build(panel);
        view.Initialize();
        return view;
    }

    protected override void OnInitialize()
    {
        base.OnInitialize();
        Bind<Button>(typeof(Buttons));
        Bind<TextMeshProUGUI>(typeof(Texts));
        Bind<GameObject>(typeof(Objects));
        _muteButton = GetButton((int)Buttons.MuteButton);
        _statusLabel = Get<TextMeshProUGUI>((int)Texts.StatusLabel);
        _muteLabel = Get<TextMeshProUGUI>((int)Texts.MuteLabel);
        _accountListRoot = GetObject((int)Objects.AccountListRoot)?.GetComponent<RectTransform>();
        if (_muteButton == null || _statusLabel == null || _muteLabel == null || _accountListRoot == null)
            throw new InvalidOperationException("UI_RoomVoice 필수 컴포넌트 바인딩이 누락되었습니다.");
    }

    public void Configure(VoiceChatService voice, IRoomService room)
    {
        _voice = voice ?? throw new ArgumentNullException(nameof(voice));
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _voice.Changed += OnVoiceChanged;
        _voice.ParticipantsChanged += Render;
        _room.Changed += OnRoomChanged;
        _muteButton.onClick.AddListener(ToggleMute);
        Render();
    }

    private void Build(RectTransform parent)
    {
        TextMeshProUGUI title = CreateLabel(parent, nameof(Texts.TitleLabel), 29f, FontStyles.Bold);
        title.text = "음성 채팅";
        title.color = Cream;
        title.alignment = TextAlignmentOptions.MidlineLeft;
        SetRect(title.rectTransform, new Vector2(12f, 0f), new Vector2(145f, 42f));

        TextMeshProUGUI status = CreateLabel(parent, nameof(Texts.StatusLabel), 19f, FontStyles.Normal);
        status.alignment = TextAlignmentOptions.MidlineRight;
        status.overflowMode = TextOverflowModes.Ellipsis;
        SetRect(status.rectTransform, new Vector2(157f, 2f), new Vector2(197f, 38f));

        GameObject listObject = new GameObject(nameof(Objects.AccountListRoot), typeof(RectTransform));
        RectTransform listRect = listObject.GetComponent<RectTransform>();
        listRect.SetParent(parent, false);
        SetRect(listRect, new Vector2(12f, -44f), new Vector2(ListWidth, ListHeight));

        GameObject buttonObject = new GameObject(
            nameof(Buttons.MuteButton),
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(RawImage),
            typeof(Button));
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.SetParent(parent, false);
        SetRect(buttonRect, new Vector2(98f, -337f), new Vector2(256f, 48f));

        RawImage buttonImage = buttonObject.GetComponent<RawImage>();
        buttonImage.texture = WoodTexture;
        buttonImage.uvRect = new Rect(0f, .2f, 1f, .58f);
        buttonImage.color = new Color(1f, 1f, 1f, .86f);

        Button button = buttonObject.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, .94f, .72f, 1f);
        colors.pressedColor = new Color(.72f, .56f, .37f, 1f);
        colors.disabledColor = new Color(.45f, .45f, .45f, .55f);
        colors.colorMultiplier = 1f;
        button.colors = colors;
        button.targetGraphic = buttonImage;

        TextMeshProUGUI label = CreateLabel(
            buttonRect, nameof(Texts.MuteLabel), 22f, FontStyles.Bold);
        label.alignment = TextAlignmentOptions.Center;
        label.color = Ink;
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
    }

    private void ToggleMute() => TryToggleMute();

    /// <summary>버튼과 WaitingRoom V 단축키가 공유하는 마이크 토글 경로입니다.</summary>
    public bool TryToggleMute()
    {
        if (_voice == null || !_voice.Current.IsInChannel) return false;
        try
        {
            _voice.SetInputMuted(!_voice.Current.IsInputMuted);
            return true;
        }
        catch (Exception exception) { LogPrinter.LogException(exception); }
        return false;
    }

    private void OnVoiceChanged(VoiceChatSnapshot _) => Render();
    private void OnRoomChanged(RoomSnapshot _, RoomChange __) => Render();

    private void Render()
    {
        if (_voice == null || _room == null) return;

        VoiceChatSnapshot state = _voice.Current;
        _statusLabel.text = state.State == VoiceChatState.Faulted
            ? "연결 오류"
            : StateText(state.State);
        _statusLabel.color = state.State == VoiceChatState.Faulted
            ? new Color(1f, .48f, .4f, .95f)
            : new Color(Cream.r, Cream.g, Cream.b, .78f);

        RenderAccountRows(_room.Current, _voice.Participants, state.IsInputMuted);
        _muteLabel.text = state.IsInputMuted ? "V  마이크 켜기" : "V  마이크 끄기";
        _muteButton.interactable = state.IsInChannel;
    }

    private void RenderAccountRows(
        RoomSnapshot room,
        IReadOnlyList<VoiceParticipantSnapshot> voiceParticipants,
        bool localInputMuted)
    {
        int accountCount = room?.Players.Count ?? 0;
        while (_accountRows.Count < accountCount)
            _accountRows.Add(UI_RoomVoiceAccountRow.Create(_accountListRoot));

        for (int i = 0; i < _accountRows.Count; i++)
        {
            bool visible = i < accountCount;
            _accountRows[i].gameObject.SetActive(visible);
            if (!visible) continue;

            RoomPlayer account = room.Players[i];
            VoiceParticipantSnapshot participant = FindVoiceParticipant(voiceParticipants, account.Id);
            bool isLocal = participant?.IsSelf == true || account.Id == _voice.Current.PlayerId;
            _accountRows[i].Configure(account, participant, isLocal && localInputMuted);
            ((RectTransform)_accountRows[i].transform).anchoredPosition =
                new Vector2(0f, -(AccountRowHeight + AccountRowGap) * i);
        }
    }

    private static VoiceParticipantSnapshot FindVoiceParticipant(
        IReadOnlyList<VoiceParticipantSnapshot> participants,
        ulong playerId)
    {
        for (int i = 0; i < participants.Count; i++)
            if (participants[i].GamePlayerId == playerId) return participants[i];
        return null;
    }

    private static string StateText(VoiceChatState state) => state switch
    {
        VoiceChatState.Initializing => "초기화 중",
        VoiceChatState.LoggingIn => "로그인 중",
        VoiceChatState.Ready => "채널 대기",
        VoiceChatState.JoiningChannel => "연결 중",
        VoiceChatState.JoinedChannel => "연결됨",
        VoiceChatState.LeavingChannel => "연결 종료 중",
        VoiceChatState.LoggedOut => "로그아웃",
        _ => string.Empty
    };

    internal static TextMeshProUGUI CreateLabel(
        Transform parent,
        string name,
        float size,
        FontStyles style)
    {
        GameObject labelObject = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(parent, false);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.fontSize = size;
        label.fontStyle = style;
        label.color = Color.white;
        label.raycastTarget = false;
        UIFonts.TryApplyDefault(label);
        return label;
    }

    internal static Image CreateImage(Transform parent, string name)
    {
        GameObject imageObject = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    internal static void SetRect(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private void OnDestroy()
    {
        if (_voice != null)
        {
            _voice.Changed -= OnVoiceChanged;
            _voice.ParticipantsChanged -= Render;
        }
        if (_room != null) _room.Changed -= OnRoomChanged;
        _muteButton?.onClick.RemoveListener(ToggleMute);
    }
}
