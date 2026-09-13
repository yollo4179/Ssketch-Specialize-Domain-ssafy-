using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class UI_SettingsModal : UIModal
{
    public enum Kind { Reset, Discard, Revert }

    [Tooltip("기호는 폰트 문자가 아니라 스프라이트입니다. 문화재돌봄체에 ↶ ✎ ▣ 글리프가 "
        + "없어서 텍스트로 찍으면 □로 치환됩니다. 흰색 실루엣을 색으로 물들여 씁니다.")]
    [SerializeField] private Image _symbolIcon;
    [SerializeField] private Sprite _resetSprite;
    [SerializeField] private Sprite _discardSprite;
    [SerializeField] private Sprite _revertSprite;
    [SerializeField] private TextMeshProUGUI _titleLabel;
    [SerializeField] private TextMeshProUGUI _bodyLabel;
    [Tooltip("화면 설정 확인 모달에서 \"무엇을 적용했는지\"를 한 줄로 보여 주는 상자입니다.")]
    [SerializeField] private GameObject _summary;
    [SerializeField] private TextMeshProUGUI _summaryLabel;
    [SerializeField] private TextMeshProUGUI _countdownLabel;
    [SerializeField] private Slider _countdownSlider;
    [SerializeField] private Button _leftButton;
    [SerializeField] private Button _middleButton;
    [SerializeField] private Button _primaryButton;
    [SerializeField] private TextMeshProUGUI _leftLabel;
    [SerializeField] private TextMeshProUGUI _middleLabel;
    [SerializeField] private TextMeshProUGUI _primaryLabel;

    private static readonly Color DangerInk = new Color(169f / 255f, 54f / 255f, 37f / 255f, 1f);

    private Kind _kind;
    private Action _left;
    private Action _middle;
    private Action _primary;
    private float _remaining;
    private GameObject _returnFocus;

    protected override void OnInitialize()
    {
        foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true))
            HeritageFonts.TryApply(text);
        _leftButton.onClick.AddListener(() => _left?.Invoke());
        _middleButton.onClick.AddListener(() => _middle?.Invoke());
        _primaryButton.onClick.AddListener(() => _primary?.Invoke());
    }

    public void Prepare(Kind kind, string title, string body,
        string leftText, Action left, string primaryText, Action primary,
        string middleText = null, Action middle = null, string summary = null)
    {
        _kind = kind;
        _returnFocus = EventSystem.current?.currentSelectedGameObject;
        _titleLabel.text = title;
        _bodyLabel.text = body ?? string.Empty;
        _bodyLabel.gameObject.SetActive(!string.IsNullOrEmpty(body));
        if (_summary != null) _summary.SetActive(!string.IsNullOrEmpty(summary));
        if (_summaryLabel != null) _summaryLabel.text = summary ?? string.Empty;
        _leftLabel.text = leftText;
        _primaryLabel.text = primaryText;
        _left = left;
        _primary = primary;
        _middle = middle;
        _middleButton.gameObject.SetActive(!string.IsNullOrEmpty(middleText));
        _middleLabel.text = middleText ?? string.Empty;
        // 가운데 자리는 "저장 안 함"처럼 되돌릴 수 없는 쪽에만 씁니다. 안전한 행동과
        // 같은 모양이면 안 되므로 붉은 글씨로 구분합니다(SETTINGS_UI.md §6.4).
        _middleLabel.color = DangerInk;
        _symbolIcon.sprite = kind == Kind.Reset ? _resetSprite
            : kind == Kind.Discard ? _discardSprite
            : _revertSprite;
        bool revert = kind == Kind.Revert;
        _countdownSlider.gameObject.SetActive(revert);
        _countdownLabel.gameObject.SetActive(revert);
        _remaining = revert ? 15f : 0f;
        RenderCountdown();
    }

    protected override void OnOpened() => _primaryButton.Select();

    protected override void OnClosed()
    {
        if (_returnFocus != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(_returnFocus);
    }

    private void Update()
    {
        if (!IsOpen) return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
            CycleTab(keyboard.shiftKey.isPressed ? -1 : 1);
        if (_kind != Kind.Revert) return;
        _remaining -= Time.unscaledDeltaTime;
        RenderCountdown();
        if (_remaining <= 0f)
        {
            _kind = Kind.Reset;
            _left?.Invoke();
        }
    }

    private void CycleTab(int direction)
    {
        Button[] available = _middleButton.gameObject.activeSelf
            ? new[] { _leftButton, _middleButton, _primaryButton }
            : new[] { _leftButton, _primaryButton };
        GameObject selected = EventSystem.current?.currentSelectedGameObject;
        int index = Array.FindIndex(available, button => button.gameObject == selected);
        int next = (index + direction + available.Length) % available.Length;
        available[next].Select();
    }

    private void RenderCountdown()
    {
        if (_countdownSlider == null) return;
        _countdownSlider.minValue = 0f;
        _countdownSlider.maxValue = 15f;
        _countdownSlider.value = Mathf.Max(0f, _remaining);
        _countdownLabel.text = $"{Mathf.CeilToInt(Mathf.Max(0f, _remaining))}초 뒤 이전 설정으로 돌아갑니다.";
    }

    public override void OnEscape()
    {
        if (_kind == Kind.Revert) _left?.Invoke();
        else _left?.Invoke();
    }
}
