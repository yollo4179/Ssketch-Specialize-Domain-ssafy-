using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>대기방의 음성 상태와 참가자 계정 목록을 표시하는 창입니다.</summary>
public sealed class UI_RoomVoice : UIDraggable
{
    internal const float StandardFontSize = 25f;
    internal const float AccountNicknameFontSize = 30f;
    internal const float AccountRowHeight = 42f;
    private const float PanelWidth = 440f;
    private const float ListWidth = 416f;
    private const float ListHeight = 168f;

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

    public static UI_RoomVoice Create(Transform windowWidgetRoot)
    {
        if (windowWidgetRoot == null) throw new ArgumentNullException(nameof(windowWidgetRoot));
        GameObject panelObject = new GameObject("UI_RoomVoice", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(UI_RoomVoice));
        RectTransform panel = panelObject.GetComponent<RectTransform>();
        panel.SetParent(windowWidgetRoot, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
        panel.anchoredPosition = new Vector2(24f, -24f);
        panel.sizeDelta = new Vector2(PanelWidth, 300f);
        panelObject.GetComponent<Image>().color = new Color(.035f, .075f, .12f, .4f);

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
        TextMeshProUGUI title = CreateLabel(
            parent, nameof(Texts.TitleLabel), StandardFontSize, FontStyles.Bold);
        title.text = "음성 채팅";
        SetRect(title.rectTransform, new Vector2(12f, -8f), new Vector2(132f, 36f));
        TextMeshProUGUI status = CreateLabel(
            parent, nameof(Texts.StatusLabel), StandardFontSize, FontStyles.Normal);
        status.overflowMode = TextOverflowModes.Ellipsis;
        SetRect(status.rectTransform, new Vector2(148f, -8f), new Vector2(280f, 36f));

        GameObject viewportObject = new GameObject("AccountViewport", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
        viewportRect.SetParent(parent, false);
        SetRect(viewportRect, new Vector2(12f, -50f), new Vector2(ListWidth, ListHeight));
        viewportObject.GetComponent<Image>().color = new Color(0f, 0f, 0f, .01f);

        GameObject listObject = new GameObject(nameof(Objects.AccountListRoot), typeof(RectTransform));
        RectTransform listRect = listObject.GetComponent<RectTransform>();
        listRect.SetParent(viewportRect, false);
        SetRect(listRect, Vector2.zero, new Vector2(ListWidth, ListHeight));
        ScrollRect scroll = viewportObject.GetComponent<ScrollRect>();
        scroll.viewport = viewportRect;
        scroll.content = listRect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        GameObject buttonObject = new GameObject(nameof(Buttons.MuteButton), typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(Button));
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.SetParent(parent, false);
        SetRect(buttonRect, new Vector2(12f, -228f), new Vector2(ListWidth, 56f));
        buttonObject.GetComponent<Image>().color = new Color(.12f, .38f, .58f, 1f);
        TextMeshProUGUI label = CreateLabel(
            buttonRect, nameof(Texts.MuteLabel), StandardFontSize, FontStyles.Bold);
        label.alignment = TextAlignmentOptions.Center;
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
        if (_voice == null) return;
        VoiceChatSnapshot state = _voice.Current;
        _statusLabel.text = state.State == VoiceChatState.Faulted
            ? $"연결 오류: {state.Error}" : $"상태: {StateText(state.State)}";
        _statusLabel.color = state.State == VoiceChatState.Faulted
            ? new Color(1f, .45f, .4f) : new Color(.65f, .8f, 1f);
        RenderAccountRows(_room.Current, _voice.Participants);
        _muteLabel.text = state.IsInputMuted ? "V : 마이크 켜기" : "V : 마이크 끄기";
        _muteButton.interactable = state.IsInChannel;
    }

    private void RenderAccountRows(
        RoomSnapshot room,
        IReadOnlyList<VoiceParticipantSnapshot> voiceParticipants)
    {
        int accountCount = room?.Players.Count ?? 0;
        _accountListRoot.sizeDelta = new Vector2(
            ListWidth, Mathf.Max(ListHeight, accountCount * AccountRowHeight));
        while (_accountRows.Count < accountCount)
            _accountRows.Add(UI_RoomVoiceAccountRow.Create(_accountListRoot));
        for (int i = 0; i < _accountRows.Count; i++)
        {
            bool visible = i < accountCount;
            _accountRows[i].gameObject.SetActive(visible);
            if (!visible) continue;
            RoomPlayer account = room.Players[i];
            _accountRows[i].Configure(
                account,
                account.Id == room.HostPlayerId,
                FindVoiceParticipant(voiceParticipants, account.Id));
            ((RectTransform)_accountRows[i].transform).anchoredPosition =
                new Vector2(0f, -AccountRowHeight * i);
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
        VoiceChatState.JoiningChannel => "채널 참가 중",
        VoiceChatState.JoinedChannel => "음성 연결됨",
        VoiceChatState.LeavingChannel => "채널 퇴장 중",
        VoiceChatState.LoggedOut => "로그아웃",
        _ => state.ToString()
    };

    internal static TextMeshProUGUI CreateLabel(Transform parent, string name, float size, FontStyles style)
    {
        GameObject labelObject = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(parent, false);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.fontSize = size;
        label.fontStyle = style;
        label.color = Color.white;
        label.raycastTarget = false;
        UIFonts.TryApplyDefault(label);
        return label;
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
