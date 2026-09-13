using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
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

    public event Action<string> SendRequested;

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
    }

    private void OnInputSubmit(string _) => Submit();
    private void Submit()
    {
        string content = _input.text;
        if (string.IsNullOrWhiteSpace(content)) return;
        SendRequested?.Invoke(content);
        _input.text = string.Empty;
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
