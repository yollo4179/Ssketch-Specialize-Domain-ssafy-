using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class UI_RoomChat : MonoBehaviour
{
    private const float PanelTransitionDuration = .14f;
    private const float PanelTransitionOffset = 72f;
    [SerializeField] private RectTransform _messagesRoot;
    [SerializeField] private ScrollRect _scrollRect;
    [SerializeField] private TMP_InputField _input;
    [SerializeField] private Button _sendButton;
    [SerializeField] private TextMeshProUGUI _messagePrefab;
    [SerializeField] private int _maximumVisibleMessages = 100;
    private readonly Queue<TextMeshProUGUI> _messages = new Queue<TextMeshProUGUI>();
    private SettingsService _settings;
    private ProfanityWordList _profanityWords;
    private bool _isChatting;
    private Coroutine _activateCoroutine;
    private Coroutine _releaseCoroutine;
    private RectTransform _panelRect;
    private CanvasGroup _panelCanvasGroup;
    private Vector2 _panelRestPosition;
    private Coroutine _panelTransition;

    public event Action<string> SendRequested;
    public bool HasInputFocus => _isChatting;

    public void ConfigureSettings(SettingsService settings)
    {
        _settings = settings;
        _profanityWords = Resources.Load<ProfanityWordList>("ProfanityWordList");
    }

    private void Awake()
    {
        if (_messagesRoot == null || _scrollRect == null || _input == null ||
            _sendButton == null || _messagePrefab == null)
            throw new InvalidOperationException("UI_RoomChat prefab references are incomplete.");
        _messagePrefab.gameObject.SetActive(false);
        _input.characterLimit = ChatProtocolLimits.MaximumMessageCharacters;
        _input.lineType = TMP_InputField.LineType.SingleLine;
        _sendButton.onClick.AddListener(SubmitAndRelease);
        _input.onSubmit.AddListener(OnInputSubmit);
        _input.onDeselect.AddListener(OnInputDeselected);
        _panelRect = (RectTransform)transform;
        _panelRestPosition = _panelRect.anchoredPosition;
        _panelCanvasGroup = GetComponent<CanvasGroup>();
        if (_panelCanvasGroup == null) _panelCanvasGroup = gameObject.AddComponent<CanvasGroup>();
        ApplyHiddenPanelState();
    }

    public void AddMessage(string sender, string content, bool isLocalPlayer)
    {
        TextMeshProUGUI row = Instantiate(_messagePrefab, _messagesRoot, false);
        row.gameObject.SetActive(true);
        string visible = _settings != null && _settings.Current.gameplay.profanityFilter && _profanityWords != null
            ? _profanityWords.Mask(content) : content;
        row.text = $"<b>{Escape(sender)}</b>  {Escape(visible)}";
        row.color = isLocalPlayer
            ? new Color32(139, 80, 55, 255)
            : new Color32(61, 52, 43, 255);
        _messages.Enqueue(row);
        while (_messages.Count > Mathf.Max(1, _maximumVisibleMessages))
            Destroy(_messages.Dequeue().gameObject);
        Canvas.ForceUpdateCanvases();
        _scrollRect.verticalNormalizedPosition = 0f;
    }

    public void SetInteractable(bool interactable)
    {
        _input.interactable = interactable;
        _sendButton.interactable = interactable;
        if (!interactable) ReleaseInputFocus();
    }

    /// <summary>설정에서 지정한 채팅 단축키로 입력을 시작합니다.</summary>
    public bool FocusInput()
    {
        if (_isChatting || _input == null || !_input.interactable) return false;
        StopReleaseCoroutine();
        _isChatting = true;
        PlayerActionGate.IsChatBlocking = true;
        SetPanelVisible(true);
        EventSystem.current?.SetSelectedGameObject(_input.gameObject);
        _activateCoroutine = StartCoroutine(ActivateInputNextFrame());
        return true;
    }

    private IEnumerator ActivateInputNextFrame()
    {
        // 단축키를 누른 프레임에 바로 활성화하면 그 입력 자체가 채팅 첫 글자로 들어갈 수 있습니다.
        yield return null;
        _activateCoroutine = null;
        if (!_isChatting || _input == null || !_input.interactable) yield break;
        EventSystem.current?.SetSelectedGameObject(_input.gameObject);
        _input.Select();
        _input.ActivateInputField();
    }

    /// <summary>작성 중인 내용은 유지한 채 ESC로 채팅 입력만 종료합니다.</summary>
    public void ReleaseInputFocus()
    {
        bool wasChatting = _isChatting;
        _isChatting = false;
        PlayerActionGate.IsChatBlocking = false;
        StopActivateCoroutine();
        ForceReleaseInputField();
        if (wasChatting) SetPanelVisible(false);
        if (wasChatting && isActiveAndEnabled)
            _releaseCoroutine = StartCoroutine(EnsureReleasedNextFrame());
    }

    private IEnumerator EnsureReleasedNextFrame()
    {
        yield return null;
        _releaseCoroutine = null;
        if (_isChatting) yield break;
        ForceReleaseInputField();
        PlayerActionGate.IsChatBlocking = false;
    }

    private void OnInputSubmit(string _) => SubmitAndRelease();
    private void OnInputDeselected(string _) { if (_isChatting) ReleaseInputFocus(); }
    private void SubmitAndRelease() { Submit(); ReleaseInputFocus(); }

    private void Submit()
    {
        string content = _input.text;
        if (string.IsNullOrWhiteSpace(content)) return;
        SendRequested?.Invoke(content);
        _input.text = string.Empty;
    }

    private void ForceReleaseInputField()
    {
        if (_input == null) return;
        _input.DeactivateInputField();
        GameObject selected = EventSystem.current?.currentSelectedGameObject;
        if (selected != null &&
            (selected == _input.gameObject || selected.transform.IsChildOf(_input.transform)))
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void StopActivateCoroutine()
    {
        if (_activateCoroutine == null) return;
        StopCoroutine(_activateCoroutine);
        _activateCoroutine = null;
    }

    private void StopReleaseCoroutine()
    {
        if (_releaseCoroutine == null) return;
        StopCoroutine(_releaseCoroutine);
        _releaseCoroutine = null;
    }

    private void SetPanelVisible(bool visible)
    {
        StopPanelTransition();
        // 숨긴 상태에서도 수신 메시지는 계속 쌓이고 T로 다시 입력할 수 있어야 합니다.
        _panelCanvasGroup.interactable = visible;
        _panelCanvasGroup.blocksRaycasts = visible;
        if (!isActiveAndEnabled)
        {
            ApplyHiddenPanelState();
            return;
        }
        _panelTransition = StartCoroutine(AnimatePanelTransition(visible));
    }

    private IEnumerator AnimatePanelTransition(bool visible)
    {
        Vector2 from = _panelRect.anchoredPosition;
        Vector2 to = visible ? _panelRestPosition : _panelRestPosition + Vector2.down * PanelTransitionOffset;
        float fromAlpha = _panelCanvasGroup.alpha;
        float toAlpha = visible ? 1f : 0f;
        float elapsed = 0f;
        while (elapsed < PanelTransitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / PanelTransitionDuration));
            _panelRect.anchoredPosition = Vector2.LerpUnclamped(from, to, eased);
            _panelCanvasGroup.alpha = Mathf.LerpUnclamped(fromAlpha, toAlpha, eased);
            yield return null;
        }
        _panelRect.anchoredPosition = to;
        _panelCanvasGroup.alpha = toAlpha;
        _panelTransition = null;
    }

    private void StopPanelTransition()
    {
        if (_panelTransition == null) return;
        StopCoroutine(_panelTransition);
        _panelTransition = null;
    }

    private void ApplyHiddenPanelState()
    {
        if (_panelRect == null || _panelCanvasGroup == null) return;
        _panelRect.anchoredPosition = _panelRestPosition + Vector2.down * PanelTransitionOffset;
        _panelCanvasGroup.alpha = 0f;
        _panelCanvasGroup.interactable = false;
        _panelCanvasGroup.blocksRaycasts = false;
    }

    private static string Escape(string value) => (value ?? string.Empty)
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private void OnDisable()
    {
        StopActivateCoroutine();
        StopReleaseCoroutine();
        StopPanelTransition();
        ApplyHiddenPanelState();
        _isChatting = false;
        PlayerActionGate.IsChatBlocking = false;
        ForceReleaseInputField();
    }

    private void OnDestroy()
    {
        PlayerActionGate.IsChatBlocking = false;
        if (_sendButton != null) _sendButton.onClick.RemoveListener(SubmitAndRelease);
        if (_input != null)
        {
            _input.onSubmit.RemoveListener(OnInputSubmit);
            _input.onDeselect.RemoveListener(OnInputDeselected);
        }
    }
}
