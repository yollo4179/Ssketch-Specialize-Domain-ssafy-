using System;
using System.Collections.Generic;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class UI_Settings : UIWindow
{
    public override eUILayer Layer => eUILayer.EscapeMenu;

    [Serializable]
    private sealed class ControlDef
    {
        public string label;
        public string action;
        public string part;
        public string help;
        public string group;
        public ControlDef(string label, string action, string help, string group = null, string part = null)
        { this.label = label; this.action = action; this.help = help; this.group = group; this.part = part; }
    }

    [SerializeField] private TextMeshProUGUI _titleLabel;
    [SerializeField] private TextMeshProUGUI _tabDescriptionLabel;
    [SerializeField] private TextMeshProUGUI _dirtyLabel;
    [SerializeField] private Button[] _tabButtons;
    [SerializeField] private TextMeshProUGUI[] _tabLabels;
    [SerializeField] private GameObject[] _tabUnderlines;
    [SerializeField] private RectTransform _rowContent;
    [SerializeField] private ScrollRect _scrollRect;
    [SerializeField] private GameObject _keyHeadings;
    [SerializeField] private GameObject _qteNotice;
    [SerializeField] private TextMeshProUGUI _groupHeadingPrefab;
    [SerializeField] private Button _backButton;
    [SerializeField] private Button _resetButton;
    [SerializeField] private Button _applyButton;
    [SerializeField] private UI_SettingsRowSelector _selectorPrefab;
    [SerializeField] private UI_SettingsRowToggle _togglePrefab;
    [SerializeField] private UI_SettingsRowSlider _sliderPrefab;
    [SerializeField] private UI_SettingsRowDropdown _dropdownPrefab;
    [SerializeField] private UI_SettingsRowKeyBind _keyBindPrefab;

    [Tooltip("드롭다운이 펼치는 목록입니다. 창 루트 아래에 하나만 만들어 행들이 돌려 씁니다 "
        + "— 행 안에 두면 스크롤 뷰의 RectMask2D가 펼친 목록을 잘라냅니다.")]
    [SerializeField] private UI_SettingsDropdownList _dropdownListPrefab;
    [SerializeField] private InputActionAsset _playerActions;

    private readonly List<UI_SettingsRowBase> _rows = new List<UI_SettingsRowBase>();
    private readonly List<GameObject> _decorations = new List<GameObject>();
    private readonly float[] _scrollPositions = { 1f, 1f, 1f, 1f };
    private SettingsService _settings;
    private UIManager _ui;
    private UI_SettingsModal _modal;
    private UI_SettingsToast _toast;
    private InputActionAsset _runtimeActions;
    private InputActionRebindingExtensions.RebindingOperation _rebind;
    private Coroutine _layoutRefresh;
    private UI_SettingsDropdownList _dropdownList;
    private UI_SettingsRowKeyBind _rebindRow;
    private int _rebindControlIndex = -1;
    private int _rebindSlot;
    private string _rebindPreviousOverride;
    private int _tab;
    private int _focusedRow;

    private static readonly string[] TabDescriptions =
    {
        "게임 화면이 보이는 방식을 정합니다.",
        "키와 마우스 버튼을 원하는 대로 바꿉니다.",
        "음량과 음성 대화 장치를 조절합니다.",
        "조작감과 채팅 표시를 손봅니다."
    };

    /// <summary>
    /// 프로토타입과 같은 순서·그룹·설명입니다. 그룹이 채워진 항목 앞에 머리말을 답니다.
    /// </summary>
    private static readonly ControlDef[] Controls =
    {
        new ControlDef("앞으로 이동", "Move", "캐릭터를 시선 방향 앞으로 이동합니다.", "이동", "up"),
        new ControlDef("뒤로 이동", "Move", "캐릭터를 뒤쪽으로 이동합니다.", null, "down"),
        new ControlDef("왼쪽 이동", "Move", "캐릭터를 왼쪽으로 이동합니다.", null, "left"),
        new ControlDef("오른쪽 이동", "Move", "캐릭터를 오른쪽으로 이동합니다.", null, "right"),
        new ControlDef("달리기", "Run", "누르고 있는 동안 더 빠르게 이동합니다."),
        new ControlDef("점프", "Jump", "캐릭터가 뛰어오릅니다."),
        // 상호작용과 그리기·보강은 키가 달라야 합니다. 이젤 옆에 무기가 있거나 밤에 걸린
        // 그림 앞에 서면 둘 다 되는 자리라, 한 키로 쓰면 무엇이 될지 알 수 없습니다.
        // 같은 키를 고르면 TryFindConflict가 막습니다.
        new ControlDef("상호작용·집기", "Interact", "문을 열고, 무기나 그림을 집거나 내려놓습니다.", "행동"),
        new ControlDef("그리기·보강", "Carry", "이젤에서 그리기를 시작·종료하고, 밤에는 걸린 그림을 보강합니다."),
        // 밀기(Push, Q)는 게임에서 쓰지 않아 목록에서 뺐습니다.
        new ControlDef("던지기·재장전", "Throw", "그림을 던지거나 장착한 무기를 재장전합니다."),
        new ControlDef("공격·사용", "Attack", "장착한 도구나 무기를 사용합니다."),
        new ControlDef("장착 아이템 버리기", "DropWeapon", "현재 손에 든 무기를 바닥에 내려놓습니다."),
        new ControlDef("맨손 전환", "Holster", "획득한 아이템을 보관하고 맨손으로 전환합니다."),
        new ControlDef("아이템 꺼내기", "EquipItem", "보관 중인 아이템을 다시 손에 듭니다."),
        new ControlDef("1인칭 시점", "ViewFirstPerson", "카메라를 1인칭 시점으로 전환합니다.", "카메라"),
        new ControlDef("3인칭 시점", "ViewThirdPerson", "카메라를 3인칭 시점으로 전환합니다."),
        new ControlDef("시점 전환", "ViewToggle", "1인칭과 3인칭 시점을 번갈아 전환합니다."),
        new ControlDef("프리룩", "FreeLook", "누르는 동안 캐릭터 방향을 유지한 채 화면만 돌립니다."),
        new ControlDef("조준", "Aim", "원거리 무기를 들었을 때 견착 조준합니다."),
        new ControlDef("채팅", "Chat", "대기방 채팅 입력창을 엽니다.", "소통")
    };

    protected override void OnInitialize()
    {
        foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true)) HeritageFonts.TryApply(text);
        _titleLabel.text = "설정";
        string[] names = { "화면", "조작", "소리", "게임플레이" };
        for (int i = 0; i < _tabButtons.Length; i++)
        {
            int index = i;
            _tabLabels[i].text = names[i];
            _tabButtons[i].onClick.AddListener(() => SelectTab(index));
            UI_SettingsTabFocus focus = _tabButtons[i].GetComponent<UI_SettingsTabFocus>()
                ?? _tabButtons[i].gameObject.AddComponent<UI_SettingsTabFocus>();
            focus.Configure(this, index);
        }
        _backButton.onClick.AddListener(RequestBack);
        _resetButton.onClick.AddListener(RequestReset);
        _applyButton.onClick.AddListener(Apply);

        // 하단 줄의 방향키 이동도 전달자가 맡습니다. 설정 창의 Selectable은 모두
        // Navigation.None이라 자동 내비게이션이 대신 움직여 주지 않습니다.
        Button[] footer = { _backButton, _resetButton, _applyButton };
        for (int i = 0; i < footer.Length; i++)
        {
            if (footer[i] == null) continue;
            UI_SettingsFooterFocus focus = footer[i].GetComponent<UI_SettingsFooterFocus>()
                ?? footer[i].gameObject.AddComponent<UI_SettingsFooterFocus>();
            focus.Configure(this, i);
        }
        if (_playerActions != null) _runtimeActions = Instantiate(_playerActions);
    }

    public void Configure(SettingsService settings, UIManager ui,
        UI_SettingsModal modal, UI_SettingsToast toast)
    {
        _settings = settings;
        _ui = ui;
        _modal = modal;
        _toast = toast;
        _settings.Changed += RefreshDirty;
        _settings.Applied += SyncRuntimeOverrides;
        SyncRuntimeOverrides();
    }

    protected override void OnOpened()
    {
        RenderTab();
        _tabButtons[_tab].Select();
    }

    protected override void OnClosed()
    {
        CloseDropdown();
        CancelRebind(false);
    }

    private void OnDestroy()
    {
        if (_settings == null) return;
        _settings.Changed -= RefreshDirty;
        _settings.Applied -= SyncRuntimeOverrides;
    }

    private void SyncRuntimeOverrides()
    {
        if (_runtimeActions == null || _settings == null) return;
        _runtimeActions.RemoveAllBindingOverrides();
        string json = _settings.Current.inputOverrides;
        if (!string.IsNullOrEmpty(json))
            _runtimeActions.LoadBindingOverridesFromJson(json);
    }

    private void SelectTab(int tab)
    {
        CloseDropdown();
        _scrollPositions[_tab] = _scrollRect.verticalNormalizedPosition;
        _tab = Mathf.Clamp(tab, 0, 3);
        RenderTab();
        if (_rows.Count > 0) _rows[0].Select();
    }

    public void OnTabMove(int index, MoveDirection direction)
    {
        if (direction == MoveDirection.Left || direction == MoveDirection.Right)
        {
            int next = Mathf.Clamp(index + (direction == MoveDirection.Left ? -1 : 1), 0, _tabButtons.Length - 1);
            if (next != index)
            {
                _scrollPositions[_tab] = _scrollRect.verticalNormalizedPosition;
                _tab = next;
                RenderTab();
                _tabButtons[next].Select();
            }
            return;
        }

        if (direction == MoveDirection.Down && _rows.Count > 0)
            _rows[0].Select();
        else if (direction == MoveDirection.Up)
            _backButton.Select();
    }

    private void RenderTab()
    {
        // 목록을 연 행이 여기서 파괴됩니다. 먼저 닫지 않으면 없어진 행을 기준으로 뜬
        // 목록이 화면에 남습니다.
        CloseDropdown();
        foreach (UI_SettingsRowBase row in _rows) if (row != null) Destroy(row.gameObject);
        foreach (GameObject decoration in _decorations) if (decoration != null) Destroy(decoration);
        _rows.Clear();
        _decorations.Clear();
        _tabDescriptionLabel.text = TabDescriptions[_tab];
        for (int i = 0; i < _tabLabels.Length; i++)
        {
            _tabLabels[i].fontStyle = i == _tab ? FontStyles.Bold : FontStyles.Normal;
            if (_tabUnderlines != null && i < _tabUnderlines.Length && _tabUnderlines[i] != null)
                _tabUnderlines[i].SetActive(i == _tab);
        }
        _keyHeadings.SetActive(_tab == 1);
        _qteNotice.SetActive(_tab == 1);
        switch (_tab)
        {
            case 0: BuildDisplay(); break;
            case 1: BuildControls(); break;
            case 2: BuildAudio(); break;
            default: BuildGameplay(); break;
        }
        if (_qteNotice.activeSelf)
            _qteNotice.transform.SetAsLastSibling();
        RebuildRowsLayout();
        _scrollRect.verticalNormalizedPosition = _scrollPositions[_tab];
        if (_layoutRefresh != null) StopCoroutine(_layoutRefresh);
        _layoutRefresh = StartCoroutine(RebuildRowsNextFrame());
        RefreshDirty();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        LogPrinter.Log(LogTag.Settings, $"[Settings] {_tabLabels[_tab].text} 탭에 설정 행 {_rows.Count}개를 표시했습니다.", this);
#endif
    }

    private void RebuildRowsLayout()
    {
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_rowContent);
        Canvas.ForceUpdateCanvases();
    }

    private IEnumerator RebuildRowsNextFrame()
    {
        yield return null;
        RebuildRowsLayout();
        _scrollRect.verticalNormalizedPosition = _scrollPositions[_tab];
        _layoutRefresh = null;
    }

    private void BuildDisplay()
    {
        SettingsValues.DisplayValues d = _settings.Current.display;
        // 독점 전체화면(ExclusiveFullScreen)은 뺐습니다 — 고르면 Windows 디스플레이 모드가
        // 실제로 바뀌어 바탕화면 아이콘 크기와 배치까지 흐트러지고, 게임을 꺼도 그대로
        // 남습니다. 화면에 "전체화면"이라고 적힌 칸은 테두리 없는 창(FullScreenWindow)
        // 입니다 — 플레이어에게는 둘이 똑같이 화면을 꽉 채운 모습이라 익숙한 이름을 씁니다.
        // 저장값은 1=전체화면(테두리 없음) / 2=창 모드라 칸 번호와 다릅니다. 표로 갈라 둡니다.
        int[] modeValues = { 1, 2 };
        string[] modes = { WindowModeLabel(1), WindowModeLabel(2) };
        int modeIndex = Mathf.Max(0, Array.IndexOf(modeValues, d.windowMode));
        AddSelector("화면 모드", "게임 화면을 표시하는 방식을 선택합니다.", modes, modeIndex, value =>
        { SettingsValues.DisplayValues x = _settings.Current.display; _settings.SetDisplay(modeValues[value], x.resolutionWidth, x.resolutionHeight, x.vsync, x.graphicPreset); RenderTabKeepingFocus(); });

        // 해상도는 선택기가 아니라 드롭다운입니다. Screen.resolutions를 그대로 쓰던 시절에는
        // 이 개발 PC만 해도 27칸(4:3·5:4·16:10 혼재)이 나와서 화살표를 스무 번 눌러야
        // 원하는 값에 닿았습니다. 16:9 표준 몇 개만 남기고(DisplayResolutions) 목록을
        // 펼쳐 한 번에 고릅니다.
        List<DisplayResolutions.Option> resolutions = DisplayResolutions.Build();
        string[] resolutionLabels = new string[resolutions.Count];
        for (int i = 0; i < resolutions.Count; i++) resolutionLabels[i] = resolutions[i].FullText;
        int selected = DisplayResolutions.FindClosestIndex(
            resolutions, d.resolutionWidth, d.resolutionHeight);
        UI_SettingsRowDropdown resolution = AddDropdown("해상도", d.windowMode == 1
            ? "전체화면에서는 모니터 기본 해상도를 사용합니다."
            : "16:9 표준 해상도 중에서 고릅니다. 모니터 권장 해상도와 같은 값을 권장합니다.",
            resolutionLabels, selected, value =>
            { DisplayResolutions.Option option = resolutions[value]; SettingsValues.DisplayValues x = _settings.Current.display; _settings.SetDisplay(x.windowMode, option.Width, option.Height, x.vsync, x.graphicPreset); });
        resolution.SetInteractable(d.windowMode != 1);
        AddToggle("수직동기화", "화면 찢김을 줄이지만 입력 지연이 조금 늘 수 있습니다.", d.vsync, value => { SettingsValues.DisplayValues x = _settings.Current.display; _settings.SetDisplay(x.windowMode, x.resolutionWidth, x.resolutionHeight, value, x.graphicPreset); });
        string[] quality = { "낮음", "보통", "높음" };
        AddSelector("그래픽 품질", "낮출수록 저사양 PC에서 더 부드럽게 동작합니다.", quality, Array.IndexOf(quality, d.graphicPreset), value => { SettingsValues.DisplayValues x = _settings.Current.display; _settings.SetDisplay(x.windowMode, x.resolutionWidth, x.resolutionHeight, x.vsync, quality[value]); });
    }

    private void BuildAudio()
    {
        SettingsValues.AudioValues a = _settings.Current.audio;
        AddGroupHeading("게임 사운드");
        AddAudioSlider("전체 음량", "모든 소리의 최종 출력 크기를 조절합니다.", a.master, v => SetAudio(_settings.Current.audio, master: v));
        AddAudioSlider("배경 음악", "로비와 게임 중 재생되는 음악의 크기입니다.", a.bgm, v => SetAudio(_settings.Current.audio, bgm: v));
        AddAudioSlider("효과음", "그리기, 버튼, 타격 등 상호작용 소리의 크기입니다.", a.sfx, v => SetAudio(_settings.Current.audio, sfx: v));
        AddToggle("백그라운드 음소거", "게임 창이 비활성화되면 소리만 잠시 끕니다.", a.muteBackground, v => SetAudio(_settings.Current.audio, background: v));
        AddGroupHeading("음성 대화");
        AddAudioSlider("음성 대화", "다른 플레이어의 음성 채팅 크기를 조절합니다.", a.voice, v => SetAudio(_settings.Current.audio, voice: v));
        AddDeviceSelector("음성 출력 장치", "음성 대화에 사용할 장치입니다. 게임 소리는 OS 기본 장치를 따릅니다.", true, a.voiceOutputDevice);
        AddDeviceSelector("음성 입력 장치", "음성 대화에 사용할 마이크입니다. 로그인 후 장치 목록을 불러옵니다.", false, a.voiceInputDevice);
        AddToggle("마이크 음소거", "내 마이크의 음성 전송을 끄거나 켭니다.", a.micMuted, v => SetAudio(_settings.Current.audio, mic: v));
    }

    private void BuildGameplay()
    {
        SettingsValues.GameplayValues g = _settings.Current.gameplay;
        AddSlider("마우스 감도", "시선 회전의 민감도를 조절합니다.", 1, 100, g.mouseSens, v =>
        { SettingsValues.GameplayValues x = _settings.Current.gameplay; _settings.SetGameplay(v, x.fov, x.profanityFilter); });
        AddSlider("시야각", "한 화면에 보이는 카메라 범위를 조절합니다.", 60, 110, g.fov, v =>
        { SettingsValues.GameplayValues x = _settings.Current.gameplay; _settings.SetGameplay(x.mouseSens, v, x.profanityFilter); });
        AddToggle("채팅 비속어 필터", "부적절한 단어를 별표와 부드러운 문구로 바꿉니다.", g.profanityFilter, v =>
        { SettingsValues.GameplayValues x = _settings.Current.gameplay; _settings.SetGameplay(x.mouseSens, x.fov, v); });
    }

    private void BuildControls()
    {
        if (_runtimeActions == null) return;
        InputActionMap map = _runtimeActions.FindActionMap("Player", true);
        for (int i = 0; i < Controls.Length; i++)
        {
            int controlIndex = i;
            ControlDef def = Controls[i];
            if (!string.IsNullOrEmpty(def.group)) AddGroupHeading(def.group);
            InputAction action = map.FindAction(def.action, true);
            int primary = FindBinding(action, def.part, false);
            int secondary = FindBinding(action, def.part, true);
            UI_SettingsRowKeyBind row = Instantiate(_keyBindPrefab, _rowContent);
            row.gameObject.SetActive(true);
            row.Configure(def.label, def.help, Display(action, primary), Display(action, secondary),
                slot => BeginRebind(row, controlIndex, slot), OnRowMove);
            _rows.Add(row);
        }
    }

    private void BeginRebind(UI_SettingsRowKeyBind row, int controlIndex, int slot)
    {
        CancelRebind(false);
        ControlDef def = Controls[controlIndex];
        InputAction action = _runtimeActions.FindActionMap("Player", true).FindAction(def.action, true);
        int binding = FindBinding(action, def.part, slot == 1);
        if (binding < 0) return;
        _rebindRow = row;
        _rebindControlIndex = controlIndex;
        _rebindSlot = slot;
        _rebindPreviousOverride = action.bindings[binding].overridePath;
        row.SetWaiting(slot);
        action.actionMap.Disable();
        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
        _rebind = action.PerformInteractiveRebinding(binding)
            .WithControlsExcluding("<Mouse>/position").WithControlsExcluding("<Mouse>/delta")
            .OnCancel(_ => FinishRebind(action, false)).OnComplete(_ => FinishRebind(action, true));
        _rebind.Start();
    }

    private void FinishRebind(InputAction action, bool completed)
    {
        UI_SettingsRowKeyBind row = _rebindRow;
        int controlIndex = _rebindControlIndex;
        int slot = _rebindSlot;
        int binding = controlIndex >= 0
            ? FindBinding(action, Controls[controlIndex].part, slot == 1)
            : -1;
        string acceptedPath = binding >= 0 ? action.bindings[binding].effectivePath : string.Empty;
        string retryMessage = null;
        string warningMessage = null;

        if (completed && binding >= 0)
        {
            if (IsClearCommand(acceptedPath))
            {
                if (slot == 0 && IsRequiredPrimary(Controls[controlIndex]))
                    retryMessage = "이 조작은 기본 키를 비울 수 없어요.";
                else
                    action.ApplyBindingOverride(binding, string.Empty);
            }
            else if (IsForbidden(acceptedPath))
                retryMessage = "이 키는 다른 기능이 쓰고 있어요.";
            else if (TryFindConflict(acceptedPath, action, binding, out string conflict))
                retryMessage = $"이미 \"{conflict}\"에 사용 중이에요.";
            else
                warningMessage = WarningFor(acceptedPath);

            if (retryMessage != null)
            {
                if (string.IsNullOrEmpty(_rebindPreviousOverride))
                    action.RemoveBindingOverride(binding);
                else
                    action.ApplyBindingOverride(binding, _rebindPreviousOverride);
            }
        }

        _rebind?.Dispose(); _rebind = null;
        action.actionMap.Enable();
        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = true;
        if (completed && retryMessage == null)
            _settings.SetInputOverrides(_runtimeActions.SaveBindingOverridesAsJson());
        if (row != null && controlIndex >= 0)
        {
            ControlDef def = Controls[controlIndex];
            row.SetKeys(Display(action, FindBinding(action, def.part, false)), Display(action, FindBinding(action, def.part, true)));
            row.Select();
        }
        _rebindRow = null;
        _rebindControlIndex = -1;
        _rebindPreviousOverride = null;

        if (retryMessage != null)
        {
            ShowToast(retryMessage);
            StartCoroutine(RestartRebindNextFrame(row, controlIndex, slot));
        }
        else if (!string.IsNullOrEmpty(warningMessage))
            ShowToast(warningMessage);
    }

    private IEnumerator RestartRebindNextFrame(UI_SettingsRowKeyBind row, int controlIndex, int slot)
    {
        yield return null;
        if (IsOpen && row != null) BeginRebind(row, controlIndex, slot);
    }

    private void CancelRebind(bool showToast)
    {
        if (_rebind == null) return;
        _rebind.Cancel();
        if (showToast) ShowToast("키 변경을 취소했어요.");
    }

    public override void OnEscape()
    {
        // 순서가 중요합니다. 열린 목록이 있으면 그것만 닫고 창은 그대로 둡니다 —
        // 목록을 열어 놓고 Esc 를 눌렀는데 설정 창이 닫히면 되돌릴 방법이 없습니다.
        if (CloseDropdown()) return;
        if (_rebind != null) { CancelRebind(true); return; }
        GameObject selected = EventSystem.current?.currentSelectedGameObject;
        if (selected != null && selected.transform.IsChildOf(_rowContent))
            _tabButtons[_tab].Select();
        else RequestBack();
    }

    /// <summary>하단 버튼 줄의 방향키 이동입니다. 0=뒤로 가기, 1=이 탭 기본값, 2=적용.</summary>
    public void OnFooterMove(int index, MoveDirection direction)
    {
        if (direction == MoveDirection.Up)
        {
            for (int i = _rows.Count - 1; i >= 0; i--)
                if (_rows[i].IsInteractable) { _rows[i].Select(); return; }
            _tabButtons[_tab].Select();
            return;
        }

        if (direction != MoveDirection.Left && direction != MoveDirection.Right) return;

        Button[] footer = { _backButton, _resetButton, _applyButton };
        int step = direction == MoveDirection.Left ? -1 : 1;
        for (int i = 1; i <= footer.Length; i++)
        {
            int next = (index + step * i + footer.Length * i) % footer.Length;
            if (footer[next] != null && footer[next].interactable) { footer[next].Select(); return; }
        }
    }

    /// <summary>
    /// 목록을 다시 만들되 포커스를 같은 자리에 되돌립니다. 화면 모드를 바꾸면 해상도 행의
    /// 잠금이 달라져 목록을 새로 만들어야 하는데, 그냥 다시 만들면 포커스를 쥐고 있던
    /// 행이 파괴되어 <b>방향키 조작이 그대로 끊깁니다</b>.
    /// </summary>
    private void RenderTabKeepingFocus()
    {
        int index = _focusedRow;
        RenderTab();
        if (_rows.Count == 0) return;
        index = Mathf.Clamp(index, 0, _rows.Count - 1);
        for (int i = index; i < _rows.Count; i++)
            if (_rows[i].IsInteractable) { _rows[i].Select(); return; }
        for (int i = index - 1; i >= 0; i--)
            if (_rows[i].IsInteractable) { _rows[i].Select(); return; }
    }

    private void OnRowMove(UI_SettingsRowBase row, MoveDirection direction)
    {
        // 목록이 열린 채 값이 바뀌면 굵게 표시된 칸과 실제 값이 어긋납니다.
        CloseDropdown();
        int index = _rows.IndexOf(row);
        if (direction == MoveDirection.Left || direction == MoveDirection.Right)
        { row.Nudge(direction == MoveDirection.Left ? -1 : 1); return; }
        if (direction == MoveDirection.Up)
        {
            for (int i = index - 1; i >= 0; i--) if (_rows[i].IsInteractable) { _rows[i].Select(); return; }
            _tabButtons[_tab].Select(); return;
        }
        if (direction == MoveDirection.Down)
        {
            for (int i = index + 1; i < _rows.Count; i++) if (_rows[i].IsInteractable) { _rows[i].Select(); return; }
            (_applyButton.interactable ? _applyButton : _backButton).Select();
        }
    }

    public void OnRowSelected(UI_SettingsRowBase row)
    {
        // 값이 바뀌어 목록을 다시 만들 때 같은 자리로 포커스를 되돌리기 위해 기억합니다.
        int index = _rows.IndexOf(row);
        if (index >= 0) _focusedRow = index;
        if (row == null || _scrollRect == null || _scrollRect.viewport == null) return;
        Canvas.ForceUpdateCanvases();
        RectTransform target = (RectTransform)row.transform;
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_scrollRect.viewport, target);
        Rect viewport = _scrollRect.viewport.rect;
        Vector2 position = _rowContent.anchoredPosition;
        if (bounds.min.y < viewport.yMin)
            position.y += viewport.yMin - bounds.min.y + 8f;
        else if (bounds.max.y > viewport.yMax)
            position.y -= bounds.max.y - viewport.yMax + 8f;
        _rowContent.anchoredPosition = position;
    }

    private void RequestReset()
    {
        string name = _tabLabels[_tab].text;
        _modal.Prepare(UI_SettingsModal.Kind.Reset, $"{name} 설정을 기본값으로 되돌릴까요?",
            "현재 카테고리에서 바꾼 값이 모두 기본값으로 돌아갑니다.",
            "취소", CloseModal, "기본값으로", () =>
            {
                _settings.Reset((SettingsTab)_tab);
                if (_tab == (int)SettingsTab.Controls)
                {
                    _runtimeActions?.RemoveAllBindingOverrides();
                    _settings.SetInputOverrides(string.Empty);
                }
                CloseModal();
                RenderTab();
                ShowToast($"{name} 설정을 기본값으로 되돌렸어요.");
            });
        _ui.Open<UI_SettingsModal>();
    }

    private void RequestBack()
    {
        if (!_settings.AnyDirty) { _ui.Close<UI_Settings>(); return; }
        _modal.Prepare(UI_SettingsModal.Kind.Discard, "변경한 설정이 남아 있어요", "저장하지 않고 돌아가면 변경한 내용이 사라집니다.",
            "계속 설정", CloseModal, "저장하고 나가기", () => { _settings.SaveCurrent(); CloseModal(); _ui.Close<UI_Settings>(); },
            "저장 안 함", () => { _settings.Discard(); SyncRuntimeOverrides(); CloseModal(); _ui.Close<UI_Settings>(); });
        _ui.Open<UI_SettingsModal>();
    }

    private void Apply()
    {
        if (_runtimeActions != null)
        {
            // 정규화는 값의 주인인 SettingsService 가 합니다. 같은 값이면 그쪽이
            // 알아서 무시하므로 여기서 비교하지 않습니다.
            _settings.SetInputOverrides(_runtimeActions.SaveBindingOverridesAsJson());
        }
        if (_settings.Apply())
        {
            SettingsValues.DisplayValues d = _settings.Current.display;
            // 전체화면은 저장된 해상도가 아니라 모니터 해상도로 뜹니다(SettingsService.ApplyDisplay).
            // 저장값을 그대로 찍으면 실제 화면과 다른 숫자를 보여 줍니다.
            int shownWidth = d.resolutionWidth, shownHeight = d.resolutionHeight;
            if (d.windowMode != 2) DisplayResolutions.NativeSize(out shownWidth, out shownHeight);
            _modal.Prepare(UI_SettingsModal.Kind.Revert, "이 화면 설정을 유지할까요?",
                "화면이 잘 보이지 않으면 잠시 기다리세요. 이전 설정으로 자동 복원됩니다.",
                "이전 설정으로", () => { _settings.RevertDisplay(); CloseModal(); RenderTab(); ShowToast("이전 화면 설정으로 되돌렸어요."); },
                "이대로 사용", () => { _settings.ConfirmDisplay(); CloseModal(); ShowToast("설정을 적용했어요."); },
                summary: $"{shownWidth} × {shownHeight} · {WindowModeLabel(d.windowMode)}");
            _ui.Open<UI_SettingsModal>();
        }
        else ShowToast("설정을 적용했어요.");
    }

    /// <summary>화면 모드 저장값을 화면에 찍을 이름으로 바꿉니다. 2 말고는 전부 전체화면입니다
    /// (SettingsService.ClampWindowMode와 같은 규칙).</summary>
    private static string WindowModeLabel(int windowMode) => windowMode == 2 ? "창 모드" : "전체화면";

    private void CloseModal() => _ui.Close<UI_SettingsModal>();
    private void ShowToast(string message) { _toast.SetMessage(message); _ui.Open<UI_SettingsToast>(); }
    private void RefreshDirty() { if (_settings == null) return; _dirtyLabel.gameObject.SetActive(_settings.AnyDirty); _applyButton.interactable = _settings.AnyDirty; }

    private UI_SettingsRowSelector AddSelector(string label, string desc, string[] values, int index, Action<int> changed)
    { UI_SettingsRowSelector row = Instantiate(_selectorPrefab, _rowContent); row.gameObject.SetActive(true); row.Configure(label, desc, values, Mathf.Max(0, index), changed, OnRowMove); _rows.Add(row); return row; }
    private void AddToggle(string label, string desc, bool value, Action<bool> changed)
    { UI_SettingsRowToggle row = Instantiate(_togglePrefab, _rowContent); row.gameObject.SetActive(true); row.Configure(label, desc, value, changed, OnRowMove); _rows.Add(row); }
    private void AddSlider(string label, string desc, int min, int max, int value, Action<int> changed)
    { UI_SettingsRowSlider row = Instantiate(_sliderPrefab, _rowContent); row.gameObject.SetActive(true); row.Configure(label, desc, min, max, value, changed, OnRowMove); _rows.Add(row); }
    private void AddAudioSlider(string label, string desc, int value, Action<int> changed) => AddSlider(label, desc, 0, 100, value, changed);

    /// <summary>
    /// 정해진 후보 중 하나를 드롭다운으로 고르는 행입니다. 목록은 창이 들고 있는
    /// <see cref="UI_SettingsDropdownList"/> 하나를 돌려 씁니다.
    /// </summary>
    private UI_SettingsRowDropdown AddDropdown(string label, string desc, string[] values, int index, Action<int> changed)
    { UI_SettingsRowDropdown row = Instantiate(_dropdownPrefab, _rowContent); row.gameObject.SetActive(true); row.Configure(label, desc, values, Mathf.Max(0, index), changed, OnRowMove, OpenDropdown); _rows.Add(row); return row; }

    /// <summary>
    /// 목록 실체는 창 루트 아래(스크롤 뷰 마스크 밖)에 한 번만 만듭니다. 행은 매 탭 전환마다
    /// 새로 생기고 사라지므로 목록을 행에 두면 수명이 맞지 않습니다.
    /// </summary>
    private UI_SettingsDropdownList DropdownList
    {
        get
        {
            if (_dropdownList == null && _dropdownListPrefab != null)
            {
                _dropdownList = Instantiate(_dropdownListPrefab, transform);
                _dropdownList.name = _dropdownListPrefab.name;
            }
            return _dropdownList;
        }
    }

    private void OpenDropdown(UI_SettingsRowDropdown row)
    {
        UI_SettingsDropdownList list = DropdownList;
        if (list == null || row == null) return;
        if (list.IsOpen) { list.Close(); return; }
        list.Open(row.Field, row.Values, row.Index,
            index => row.SetIndex(index, true), row.Select);
    }

    /// <summary>목록이 열려 있으면 닫습니다. 참이면 이번 입력을 목록이 소비했습니다.</summary>
    private bool CloseDropdown()
    {
        if (_dropdownList == null || !_dropdownList.IsOpen) return false;
        _dropdownList.Close();
        return true;
    }

    private void AddDeviceSelector(string label, string desc, bool output, string selected)
    {
        IReadOnlyList<string> source = output ? _settings.VoiceOutputDeviceNames : _settings.VoiceInputDeviceNames;
        var values = new List<string> { output ? "시스템 기본 출력" : "시스템 기본 입력" };
        values.AddRange(source);
        int index = string.IsNullOrEmpty(selected) ? 0 : Mathf.Max(0, values.IndexOf(selected));
        AddSelector(label, desc, values.ToArray(), index, i =>
        { SettingsValues.AudioValues a = _settings.Current.audio; string device = i == 0 ? string.Empty : values[i]; if (output) SetAudio(a, output: device); else SetAudio(a, input: device); });
    }

    private void AddGroupHeading(string label)
    {
        if (_groupHeadingPrefab == null) return;
        TextMeshProUGUI heading = Instantiate(_groupHeadingPrefab, _rowContent);
        heading.text = label;
        heading.gameObject.SetActive(true);
        _decorations.Add(heading.gameObject);
    }

    private void SetAudio(SettingsValues.AudioValues a, int? master = null, int? bgm = null, int? sfx = null,
        int? voice = null, string output = null, string input = null, bool? mic = null, bool? background = null)
    { _settings.SetAudio(master ?? a.master, bgm ?? a.bgm, sfx ?? a.sfx, voice ?? a.voice,
        output ?? a.voiceOutputDevice, input ?? a.voiceInputDevice, mic ?? a.micMuted, background ?? a.muteBackground); }

    private static int FindBinding(InputAction action, string part, bool secondary)
    {
        int seen = 0;
        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding b = action.bindings[i];
            if (!string.IsNullOrEmpty(part))
            { if (!b.isPartOfComposite || b.name != part) continue; if (seen++ == (secondary ? 1 : 0)) return i; }
            else if (!b.isComposite && !b.isPartOfComposite && b.groups.Contains("Keyboard&Mouse"))
            { bool second = b.name == "Secondary"; if (second == secondary) return i; }
        }
        return -1;
    }

    /// <summary>
    /// 키캡에 찍을 이름입니다. Input System이 주는 영문 이름을 프로토타입의 한글 표기로
    /// 바꿉니다 — 한국어 화면에 `Left Shift`, `Left Button`이 섞이면 읽는 결이 끊깁니다.
    /// 표에 없는 키(A, W, F1 …)는 영문 그대로 둡니다.
    /// </summary>
    private static readonly Dictionary<string, string> KeyDisplayNames = new Dictionary<string, string>
    {
        { "Left Shift", "왼쪽 Shift" }, { "Right Shift", "오른쪽 Shift" },
        { "Left Ctrl", "왼쪽 Ctrl" }, { "Right Ctrl", "오른쪽 Ctrl" },
        { "Left Alt", "왼쪽 Alt" }, { "Right Alt", "오른쪽 Alt" },
        { "Left Button", "마우스 왼쪽" }, { "Right Button", "마우스 오른쪽" },
        { "Middle Button", "마우스 휠 클릭" }
    };

    private static string Display(InputAction action, int index)
    {
        if (index < 0 || string.IsNullOrEmpty(action.bindings[index].effectivePath))
            return "없음";

        string name = InputControlPath.ToHumanReadableString(
            action.bindings[index].effectivePath, InputControlPath.HumanReadableStringOptions.OmitDevice);
        return KeyDisplayNames.TryGetValue(name, out string korean) ? korean : name;
    }

    private bool TryFindConflict(string path, InputAction currentAction, int currentBinding, out string label)
    {
        for (int i = 0; i < Controls.Length; i++)
        {
            ControlDef def = Controls[i];
            InputAction action = _runtimeActions.FindActionMap("Player", true).FindAction(def.action, true);
            for (int slot = 0; slot < 2; slot++)
            {
                int binding = FindBinding(action, def.part, slot == 1);
                if (binding < 0 || (action == currentAction && binding == currentBinding)) continue;
                if (string.Equals(action.bindings[binding].effectivePath, path, StringComparison.OrdinalIgnoreCase))
                { label = def.label; return true; }
            }
        }
        label = string.Empty;
        return false;
    }

    /// <summary>기본 키를 비우면 게임을 진행할 수 없는 조작입니다. 그리기·보강(Carry)은 E와
    /// 나뉜 뒤로 그림을 그릴 유일한 키라 여기에 넣었습니다.</summary>
    private static bool IsRequiredPrimary(ControlDef def) =>
        def.action == "Move" || def.action == "Attack" || def.action == "Interact" || def.action == "Carry";

    private static bool IsClearCommand(string path) => PathEndsWith(path, "backspace") || PathEndsWith(path, "delete");

    private static bool IsForbidden(string path) =>
        PathEndsWith(path, "escape") || PathEndsWith(path, "enter") || PathEndsWith(path, "numpadEnter") ||
        PathEndsWith(path, "f8") || PathEndsWith(path, "f9") || PathEndsWith(path, "f12");

    private static string WarningFor(string path)
    {
        if (PathEndsWith(path, "b")) return "그리기 중에는 이 키가 \"브러시 순환\"으로 동작합니다.";
        if (PathEndsWith(path, "x")) return "그리기 중에는 이 키가 \"지우개 전환\"으로 동작합니다.";
        for (int i = 1; i <= 8; i++)
            if (PathEndsWith(path, "digit" + i)) return "그리기 중에는 이 키가 \"색상 선택\"으로 동작합니다.";
        return null;
    }

    private static bool PathEndsWith(string path, string control) =>
        !string.IsNullOrEmpty(path) && path.EndsWith("/" + control, StringComparison.OrdinalIgnoreCase);

}
