using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class NetworkDebugDomainTab : MonoBehaviour
{
    [SerializeField] private Button tabButton;
    [SerializeField] private TextMeshProUGUI tabLabel;
    private NetworkDebugDomain _domain;
    private Action<NetworkDebugDomain> _selected;

    public void Configure(NetworkDebugDomain domain, Action<NetworkDebugDomain> selected)
    {
        if (tabButton == null || tabLabel == null)
            throw new InvalidOperationException("NetworkDebugDomainTab 프리팹 참조가 연결되지 않았습니다.");
        _domain = domain; _selected = selected;
        tabLabel.text = domain.ToString();
        UIFonts.TryApplyDefault(tabLabel);
        tabButton.onClick.RemoveListener(OnSelected);
        tabButton.onClick.AddListener(OnSelected);
    }

    private void OnSelected() => _selected?.Invoke(_domain);
    private void OnDestroy() { if (tabButton != null) tabButton.onClick.RemoveListener(OnSelected); }
}
