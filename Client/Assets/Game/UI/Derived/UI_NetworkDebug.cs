using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_NetworkDebug : UIWindow
{
    private enum Buttons { PauseButton, ClearButton, CloseButton, ReceiveTabButton, SendTabButton }
    private enum Texts
    {
        TitleLabel, RecordCountLabel, ReceiveHeaderDetailLabel, ReceivePayloadTypeLabel,
        ReceivePayloadDataLabel, ReceiveRawHexLabel, SendHeaderDetailLabel,
        SendPayloadTypeLabel, SendPayloadDataLabel, SendRawHexLabel
    }
    private enum Panels { ReceivePanel, SendPanel, ReceiveDetailPanel, SendDetailPanel }
    private enum Inputs { SearchInput }
    private enum Toggles { CaptureToggle, AutoScrollToggle }

    [SerializeField] private NetworkDebugPacketRow packetRowPrefab;
    [SerializeField] private NetworkDebugDomainTab domainTabPrefab;
    [SerializeField] private Transform receivePacketContent;
    [SerializeField] private Transform sendPacketContent;
    [SerializeField] private Transform receiveDomainContent;
    [SerializeField] private Transform sendDomainContent;

    private readonly List<NetworkDebugPacketRow> _rows = new List<NetworkDebugPacketRow>();
    private INetworkDebugStream _stream;
    private UIManager _uiManager;
    private NetworkDebugDirection _direction = NetworkDebugDirection.Receive;
    private NetworkDebugTransport _transport = NetworkDebugTransport.Tcp;
    private NetworkDebugDomain _domain = NetworkDebugDomain.All;
    private string _search = string.Empty;
    private Button _pauseButton, _clearButton, _closeButton, _receiveButton, _sendButton;
    private Button _tcpButton, _udpButton;
    private TMP_InputField _searchInput;
    private Toggle _captureToggle, _autoScrollToggle;
    private GameObject _receivePanel, _sendPanel;
    private TextMeshProUGUI _countLabel;
    private bool _rebuildRequested;

    public void Attach(INetworkDebugStream stream, UIManager uiManager)
    {
        Detach();
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _uiManager = uiManager ?? throw new ArgumentNullException(nameof(uiManager));
        _stream.RecordAdded += OnRecordChanged;
        _stream.RecordUpdated += OnRecordChanged;
        _stream.RecordsCleared += Rebuild;
        _captureToggle.isOn = _stream.IsCaptureEnabled;
        Rebuild();
    }

    public void Detach()
    {
        if (_stream != null)
        {
            _stream.RecordAdded -= OnRecordChanged;
            _stream.RecordUpdated -= OnRecordChanged;
            _stream.RecordsCleared -= Rebuild;
        }
        _stream = null;
    }

    protected override void OnInitialize()
    {
        base.OnInitialize();
        Bind<Button>(typeof(Buttons)); Bind<TextMeshProUGUI>(typeof(Texts));
        Bind<GameObject>(typeof(Panels)); Bind<TMP_InputField>(typeof(Inputs)); Bind<Toggle>(typeof(Toggles));
        _pauseButton = GetButton((int)Buttons.PauseButton); _clearButton = GetButton((int)Buttons.ClearButton);
        _closeButton = GetButton((int)Buttons.CloseButton); _receiveButton = GetButton((int)Buttons.ReceiveTabButton);
        _sendButton = GetButton((int)Buttons.SendTabButton); _searchInput = Get<TMP_InputField>((int)Inputs.SearchInput);
        _captureToggle = Get<Toggle>((int)Toggles.CaptureToggle); _autoScrollToggle = Get<Toggle>((int)Toggles.AutoScrollToggle);
        _receivePanel = GetObject((int)Panels.ReceivePanel); _sendPanel = GetObject((int)Panels.SendPanel);
        _countLabel = Get<TextMeshProUGUI>((int)Texts.RecordCountLabel);
        ValidateConfiguration(); ApplyPresentation(); CreateTransportButtons(); RegisterListeners();
        CreateDomainTabs(); ApplyDirection(); ApplyTransport();
    }

    protected override void OnOpened() { Rebuild(); }

    private void ValidateConfiguration()
    {
        if (_pauseButton == null || _clearButton == null || _closeButton == null ||
            _receiveButton == null || _sendButton == null || _searchInput == null ||
            _captureToggle == null || _autoScrollToggle == null || _receivePanel == null ||
            _sendPanel == null || _countLabel == null || packetRowPrefab == null || domainTabPrefab == null ||
            receivePacketContent == null || sendPacketContent == null || receiveDomainContent == null || sendDomainContent == null)
            throw new InvalidOperationException("UI_NetworkDebug 프리팹의 필수 바인딩 또는 참조가 누락되었습니다.");
    }

    private void ApplyPresentation()
    {
        foreach (Texts value in Enum.GetValues(typeof(Texts)))
            UIFonts.TryApplyDefault(Get<TextMeshProUGUI>((int)value));
    }

    private void RegisterListeners()
    {
        _pauseButton.onClick.AddListener(TogglePause); _clearButton.onClick.AddListener(Clear);
        _closeButton.onClick.AddListener(Close); _receiveButton.onClick.AddListener(() => SetDirection(NetworkDebugDirection.Receive));
        _sendButton.onClick.AddListener(() => SetDirection(NetworkDebugDirection.Send));
        _tcpButton.onClick.AddListener(() => SetTransport(NetworkDebugTransport.Tcp));
        _udpButton.onClick.AddListener(() => SetTransport(NetworkDebugTransport.Udp));
        _searchInput.onValueChanged.AddListener(SetSearch); _captureToggle.onValueChanged.AddListener(SetCapture);
    }

    private void CreateTransportButtons()
    {
        Transform parent = _receiveButton.transform.parent;
        _tcpButton = CreateTransportButton(_receiveButton, "TcpTransportButton", "TCP", parent);
        _udpButton = CreateTransportButton(_receiveButton, "UdpTransportButton", "UDP", parent);

        SetTabLayout(_receiveButton, -150f);
        SetTabLayout(_sendButton, -50f);
        SetTabLayout(_tcpButton, 50f);
        SetTabLayout(_udpButton, 150f);
    }

    private static Button CreateTransportButton(
        Button template, string objectName, string label, Transform parent)
    {
        GameObject clone = Instantiate(template.gameObject, parent);
        clone.name = objectName;
        Button button = clone.GetComponent<Button>();
        button.onClick.RemoveAllListeners();
        TextMeshProUGUI text = clone.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text != null)
        {
            text.text = label;
            UIFonts.TryApplyDefault(text);
        }
        return button;
    }

    private static void SetTabLayout(Button button, float anchoredX)
    {
        if (!(button.transform is RectTransform rect)) return;
        rect.anchoredPosition = new Vector2(anchoredX, rect.anchoredPosition.y);
        rect.sizeDelta = new Vector2(90f, rect.sizeDelta.y);
    }

    private void CreateDomainTabs()
    {
        foreach (NetworkDebugDomain domain in Enum.GetValues(typeof(NetworkDebugDomain)))
        {
            Instantiate(domainTabPrefab, receiveDomainContent).Configure(domain, SetDomain);
            Instantiate(domainTabPrefab, sendDomainContent).Configure(domain, SetDomain);
        }
    }

    private void TogglePause()
    {
        if (_stream == null) return;
        _stream.IsPaused = !_stream.IsPaused;
        if (!_stream.IsPaused) Rebuild();
    }
    private void Clear() { _stream?.Clear(); }
    private void Close() { if (_uiManager != null) _uiManager.Close<UI_NetworkDebug>(); }
    private void SetCapture(bool value) { if (_stream != null) _stream.IsCaptureEnabled = value; }
    private void SetSearch(string value) { _search = value ?? string.Empty; Rebuild(); }
    private void SetDomain(NetworkDebugDomain value) { _domain = value; Rebuild(); }
    private void SetDirection(NetworkDebugDirection value) { _direction = value; _domain = NetworkDebugDomain.All; ApplyDirection(); Rebuild(); }
    private void SetTransport(NetworkDebugTransport value) { _transport = value; ApplyTransport(); Rebuild(); }
    private void ApplyDirection() { _receivePanel.SetActive(_direction == NetworkDebugDirection.Receive); _sendPanel.SetActive(_direction == NetworkDebugDirection.Send); }
    private void ApplyTransport()
    {
        if (_tcpButton != null) _tcpButton.interactable = _transport != NetworkDebugTransport.Tcp;
        if (_udpButton != null) _udpButton.interactable = _transport != NetworkDebugTransport.Udp;
    }
    private void OnRecordChanged(NetworkDebugRecord _)
    {
        if (IsOpen && !(_stream?.IsPaused ?? true)) _rebuildRequested = true;
    }

    private void LateUpdate()
    {
        if (!_rebuildRequested) return;
        _rebuildRequested = false;
        Rebuild();
    }

    private void Rebuild()
    {
        if (!IsInitialized || _stream == null) return;
        foreach (NetworkDebugPacketRow row in _rows) if (row != null) Destroy(row.gameObject);
        _rows.Clear();
        IReadOnlyList<NetworkDebugRecord> records = _stream.GetSnapshot();
        Transform content = _direction == NetworkDebugDirection.Receive ? receivePacketContent : sendPacketContent;
        int displayed = 0;
        for (int i = records.Count - 1; i >= 0 && displayed < 200; i--)
        {
            NetworkDebugRecord record = records[i];
            if (!Matches(record)) continue;
            NetworkDebugPacketRow row = Instantiate(packetRowPrefab, content);
            row.transform.SetAsFirstSibling();
            row.Configure(record, ShowDetail); _rows.Add(row); displayed++;
        }
        _countLabel.text = $"{_rows.Count} / {_stream.Count}";
        if (_autoScrollToggle.isOn && content is RectTransform rect) LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
    }

    private bool Matches(NetworkDebugRecord record)
    {
        if (record.Direction != _direction || record.Transport != _transport ||
            (_domain != NetworkDebugDomain.All && record.Domain != _domain)) return false;
        if (string.IsNullOrWhiteSpace(_search)) return true;
        string needle = _search.Trim();
        return record.PacketId.ToString().IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
            ((ushort)record.PacketId).ToString().Contains(needle) || record.Sequence.ToString().Contains(needle) ||
            record.PayloadTypeName.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
            record.PayloadSummary.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void ShowDetail(NetworkDebugRecord record)
    {
        bool receive = record.Direction == NetworkDebugDirection.Receive;
        int offset = receive ? 0 : 4;
        Get<TextMeshProUGUI>((int)Texts.ReceiveHeaderDetailLabel + offset).text =
            $"{record.Timestamp:O}\n{record.Transport.ToString().ToUpperInvariant()} / {record.Direction} / {record.Domain}\n{record.PacketId} ({(ushort)record.PacketId})\nSeq: {record.Sequence}, {record.PayloadSize} B\nStatus: {record.Status}\n{record.ErrorMessage}";
        Get<TextMeshProUGUI>((int)Texts.ReceivePayloadTypeLabel + offset).text = record.PayloadTypeName;
        Get<TextMeshProUGUI>((int)Texts.ReceivePayloadDataLabel + offset).text = record.PayloadDetail;
        Get<TextMeshProUGUI>((int)Texts.ReceiveRawHexLabel + offset).text = record.RawHex;
    }

    private void OnDestroy()
    {
        Detach();
        if (_pauseButton != null) _pauseButton.onClick.RemoveAllListeners();
        if (_clearButton != null) _clearButton.onClick.RemoveAllListeners();
        if (_closeButton != null) _closeButton.onClick.RemoveAllListeners();
        if (_receiveButton != null) _receiveButton.onClick.RemoveAllListeners();
        if (_sendButton != null) _sendButton.onClick.RemoveAllListeners();
        if (_tcpButton != null) _tcpButton.onClick.RemoveAllListeners();
        if (_udpButton != null) _udpButton.onClick.RemoveAllListeners();
        if (_searchInput != null) _searchInput.onValueChanged.RemoveListener(SetSearch);
        if (_captureToggle != null) _captureToggle.onValueChanged.RemoveListener(SetCapture);
    }
}
