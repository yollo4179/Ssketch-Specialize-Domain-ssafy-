using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class UI_RoomChat : MonoBehaviour
{
    [SerializeField] private RectTransform _messagesRoot;
    [SerializeField] private ScrollRect _scrollRect;
    [SerializeField] private TMP_InputField _input;
    [SerializeField] private Button _sendButton;
    [SerializeField] private TextMeshProUGUI _messagePrefab;
    [SerializeField] private int _maximumVisibleMessages = 100;
    private readonly Queue<TextMeshProUGUI> _messages = new Queue<TextMeshProUGUI>();
    private SettingsService _settings;
    private ProfanityWordList _profanityWords;
    private bool _keyboardFocused;

    public event Action<string> SendRequested;
    public event Action InputFocusReleased;
    public bool HasInputFocus => _keyboardFocused || (_input != null && _input.isFocused);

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
        _sendButton.onClick.AddListener(Submit);
        _input.onSubmit.AddListener(OnInputSubmit);
    }

    public void AddMessage(string sender, string content, bool isLocalPlayer)
    {
        TextMeshProUGUI row = Instantiate(_messagePrefab, _messagesRoot, false);
        row.gameObject.SetActive(true);
        string visible = _settings != null && _settings.Current.gameplay.profanityFilter && _profanityWords != null
            ? _profanityWords.Mask(content) : content;
        row.text = $"<b>{Escape(sender)}</b>  {Escape(visible)}";
        row.color = isLocalPlayer ? new Color(.55f, .9f, 1f) : Color.white;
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

    /// <summary>T 단축키로 채팅 입력을 시작합니다.</summary>
    public bool FocusInput()
    {
        if (_input == null || !_input.interactable) return false;
        _keyboardFocused = true;
        EventSystem.current?.SetSelectedGameObject(_input.gameObject);
        StartCoroutine(ActivateInputNextFrame());
        return true;
    }

    private IEnumerator ActivateInputNextFrame()
    {
        // T를 누른 프레임에 바로 활성화하면 그 T 자체가 채팅 첫 글자로 들어갈 수 있습니다.
        yield return null;
        if (!_keyboardFocused || _input == null || !_input.interactable) yield break;
        EventSystem.current?.SetSelectedGameObject(_input.gameObject);
        _input.Select();
        _input.ActivateInputField();
    }

    /// <summary>작성 중인 내용은 유지한 채 ESC로 채팅 입력만 종료합니다.</summary>
    public void ReleaseInputFocus()
    {
        if (_input == null) return;
        bool wasFocused = HasInputFocus;
        _keyboardFocused = false;
        _input.DeactivateInputField();
        if (EventSystem.current?.currentSelectedGameObject == _input.gameObject)
            EventSystem.current.SetSelectedGameObject(null);
        if (wasFocused) InputFocusReleased?.Invoke();
    }

    private void OnInputSubmit(string _)
    {
        Submit();
        ReleaseInputFocus();
    }
    private void Submit()
    {
        string content = _input.text;
        if (string.IsNullOrWhiteSpace(content)) return;
        SendRequested?.Invoke(content);
        _input.text = string.Empty;
        _keyboardFocused = true;
        _input.ActivateInputField();
    }
    private static string Escape(string value) => (value ?? string.Empty)
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private void OnDestroy()
    {
        if (_sendButton != null) _sendButton.onClick.RemoveListener(Submit);
        if (_input != null) _input.onSubmit.RemoveListener(OnInputSubmit);
    }
}
