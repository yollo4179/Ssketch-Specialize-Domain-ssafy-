using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_RoomJoin : UIWindow
{
    private enum Buttons
    {
        RefreshButton,
        BackButton
    }

    private enum Texts
    {
        RoomListTitleLabel,
        RoomCountLabel,
        RefreshLabel,
        BackLabel
    }

    private enum RectTransforms
    {
        RoomContent
    }

    private enum ScrollRects
    {
        RoomScrollView
    }

    [SerializeField] private UI_StartRoomRow _roomRowPrefab;

    private readonly List<UI_StartRoomRow> _rows = new List<UI_StartRoomRow>();
    private Button _refreshButton;
    private Button _backButton;
    private TextMeshProUGUI _roomCountLabel;
    private RectTransform _roomContent;
    private ScrollRect _roomScrollView;

    public event Action RefreshRequested;
    public event Action BackRequested;
    public event Action<RoomSummary> JoinRequested;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<Button>(typeof(Buttons));
        Bind<TextMeshProUGUI>(typeof(Texts));
        Bind<RectTransform>(typeof(RectTransforms));
        Bind<ScrollRect>(typeof(ScrollRects));

        _refreshButton = GetButton((int)Buttons.RefreshButton);
        _backButton = GetButton((int)Buttons.BackButton);
        _roomCountLabel = Get<TextMeshProUGUI>((int)Texts.RoomCountLabel);
        _roomContent = Get<RectTransform>((int)RectTransforms.RoomContent);
        _roomScrollView = Get<ScrollRect>((int)ScrollRects.RoomScrollView);

        ValidateConfiguration();

        TextMeshProUGUI title = Get<TextMeshProUGUI>((int)Texts.RoomListTitleLabel);
        TextMeshProUGUI refresh = Get<TextMeshProUGUI>((int)Texts.RefreshLabel);
        TextMeshProUGUI back = Get<TextMeshProUGUI>((int)Texts.BackLabel);
        title.text = "방 참가";
        refresh.text = "새로고침";
        back.text = "뒤로";
        UIFonts.TryApplyDefault(title);
        UIFonts.TryApplyDefault(_roomCountLabel);
        UIFonts.TryApplyDefault(refresh);
        UIFonts.TryApplyDefault(back);

        _roomScrollView.movementType = ScrollRect.MovementType.Clamped;
        _roomScrollView.horizontal = false;
        _roomScrollView.vertical = true;
        _refreshButton.onClick.AddListener(OnRefreshClicked);
        _backButton.onClick.AddListener(OnBackClicked);
        ConfigureHover(_refreshButton);
        ConfigureHover(_backButton);
    }

    protected override void OnOpened()
    {
        base.OnOpened();
        ResetScrollToTop();
    }

    protected override void OnClosed()
    {
        base.OnClosed();
        ClearRows();
    }

    public void ShowRooms(IReadOnlyList<RoomSummary> rooms)
    {
        ClearRows();

        int count = rooms?.Count ?? 0;
        _roomCountLabel.text = count == 0
            ? "현재 참가 가능한 방이 없습니다."
            : $"방 {count}개";

        if (rooms != null)
        {
            foreach (RoomSummary room in rooms)
            {
                UI_StartRoomRow row = Instantiate(_roomRowPrefab, _roomContent, false);
                row.gameObject.SetActive(true);
                row.SetRoom(room);
                row.JoinRequested += OnRowJoinRequested;
                _rows.Add(row);
            }
        }

        SetInteractable(true);
        ResetScrollToTop();
    }

    public void ShowLoading(string message)
    {
        _roomCountLabel.text = message ?? string.Empty;
        SetInteractable(false);
    }

    public void ShowError(string message)
    {
        _roomCountLabel.text = message ?? string.Empty;
        SetInteractable(true);
    }

    public void SetInteractable(bool value)
    {
        _refreshButton.interactable = value;
        _backButton.interactable = value;
        foreach (UI_StartRoomRow row in _rows)
        {
            if (row != null)
                row.SetInteractable(value);
        }
    }

    private void ValidateConfiguration()
    {
        if (_refreshButton == null || _backButton == null ||
            _roomCountLabel == null || _roomContent == null ||
            _roomScrollView == null || _roomRowPrefab == null)
        {
            throw new InvalidOperationException(
                "방 참가 UI의 고정 자식 이름 또는 방 목록 행 프리팹 연결을 확인해 주세요.");
        }
    }

    private void ResetScrollToTop()
    {
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_roomContent);
        _roomContent.anchoredPosition = Vector2.zero;
        _roomScrollView.StopMovement();
        _roomScrollView.verticalNormalizedPosition = 1f;
    }

    private void OnRowJoinRequested(RoomSummary room) => JoinRequested?.Invoke(room);
    private void OnRefreshClicked() => RefreshRequested?.Invoke();
    private void OnBackClicked() => BackRequested?.Invoke();

    private void ClearRows()
    {
        foreach (UI_StartRoomRow row in _rows)
        {
            if (row == null)
                continue;

            row.JoinRequested -= OnRowJoinRequested;
            Destroy(row.gameObject);
        }

        _rows.Clear();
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
        if (_refreshButton != null)
            _refreshButton.onClick.RemoveListener(OnRefreshClicked);
        if (_backButton != null)
            _backButton.onClick.RemoveListener(OnBackClicked);
        ClearRows();
    }
}
