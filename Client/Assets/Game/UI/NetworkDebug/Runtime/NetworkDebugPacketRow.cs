using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class NetworkDebugPacketRow : MonoBehaviour
{
    [SerializeField] private Button selectButton;
    [SerializeField] private TextMeshProUGUI headerLabel;
    [SerializeField] private TextMeshProUGUI payloadLabel;
    private NetworkDebugRecord _record;
    private Action<NetworkDebugRecord> _selected;

    public long RecordId => _record?.RecordId ?? 0;

    public void Configure(NetworkDebugRecord record, Action<NetworkDebugRecord> selected)
    {
        _record = record ?? throw new ArgumentNullException(nameof(record));
        _selected = selected;
        if (selectButton == null || headerLabel == null || payloadLabel == null)
            throw new InvalidOperationException("NetworkDebugPacketRow 프리팹 참조가 연결되지 않았습니다.");
        selectButton.onClick.RemoveListener(OnSelected);
        selectButton.onClick.AddListener(OnSelected);
        UIFonts.TryApplyDefault(headerLabel);
        UIFonts.TryApplyDefault(payloadLabel);
        Refresh(record);
    }

    public void Refresh(NetworkDebugRecord record)
    {
        _record = record;
        headerLabel.text = $"[{record.Timestamp:HH:mm:ss.fff}] [{record.Transport.ToString().ToUpperInvariant()}] [{record.Domain}] " +
            $"{record.PacketId} (ID: {(ushort)record.PacketId}, Seq: {record.Sequence}, " +
            $"{record.PayloadSize} B) [{record.Status}]";
        payloadLabel.text = string.IsNullOrEmpty(record.PayloadSummary)
            ? record.ErrorMessage : "Payload: " + record.PayloadSummary;
    }

    private void OnSelected() => _selected?.Invoke(_record);
    private void OnDestroy() { if (selectButton != null) selectButton.onClick.RemoveListener(OnSelected); }
}
