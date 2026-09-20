using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 설정 창의 드롭다운 목록입니다. 행 하나가 아니라 <b>창이 하나만 들고 여러 행이 돌려
/// 씁니다.</b>
/// </summary>
/// <remarks>
/// <para>
/// 목록을 행의 자식으로 두면 안 됩니다. 설정 행은 스크롤 뷰 안에 있고 그 뷰포트에
/// <c>RectMask2D</c>가 걸려 있어서(<c>SettingsUIBuilder.BuildSettings</c>), 행 밑으로
/// 펼친 목록이 뷰포트 경계에서 잘립니다. 그래서 <see cref="UI_Settings"/>가 이 목록을
/// <b>창 루트</b> 아래(마스크 밖)에 만들어 두고, 행은 자기 상자의 위치만 넘깁니다.
/// </para>
/// <para>
/// TMP의 <c>TMP_Dropdown</c>을 쓰지 않은 이유도 같습니다. 그쪽은 펼친 목록을 드롭다운
/// 자신의 부모 아래에 붙이므로 스크롤 뷰 안에서는 똑같이 잘립니다.
/// </para>
/// </remarks>
public sealed class UI_SettingsDropdownList : MonoBehaviour
{
    [Tooltip("목록 상자입니다. pivot은 (0,1) — 여는 쪽이 왼쪽 위를 기준으로 자리를 잡습니다.")]
    [SerializeField] private RectTransform _panel;

    [Tooltip("항목이 쌓이는 곳입니다. VerticalLayoutGroup이 붙어 있습니다.")]
    [SerializeField] private RectTransform _content;

    [Tooltip("항목 원본입니다. 비활성 상태로 두고 복제해서 씁니다.")]
    [SerializeField] private Button _itemTemplate;

    [Tooltip("목록 밖을 눌러 닫기 위한 투명한 판입니다. 목록보다 뒤에 있습니다.")]
    [SerializeField] private Button _blocker;

    /// <summary>항목 한 칸의 높이·간격과 상자 안쪽 여백입니다. 프리팹 생성기와 같은 값입니다.</summary>
    private const float ItemHeight = 44f;
    private const float ItemSpacing = 2f;
    private const float PanelPadding = 6f;

    // 고른 항목은 색만으로 알리지 않습니다 — 굵게 + 잎색 면을 함께 씁니다
    // (SETTINGS_UI.md §2.3).
    private static readonly Color SelectedFill = new Color32(159, 181, 141, 255);
    private static readonly Color IdleFill = new Color32(248, 239, 223, 0);

    private readonly List<Button> _items = new List<Button>();
    private Action<int> _chosen;
    private Action _closed;

    public bool IsOpen => gameObject.activeSelf;

    /// <summary>
    /// <b>여기서 <c>SetActive(false)</c>를 부르면 안 됩니다.</b> 프리팹은 이미 비활성으로
    /// 저장되어 있어 <c>Awake</c>는 <see cref="Open"/>이 켜는 순간에야 처음 돌아갑니다 —
    /// 그 안에서 스스로를 끄면 목록이 열리자마자 닫힙니다(실제로 그렇게 나왔습니다).
    /// </summary>
    private void Awake()
    {
        if (_blocker == null) return;
        _blocker.onClick.RemoveListener(Close);
        _blocker.onClick.AddListener(Close);
    }

    /// <summary>
    /// <paramref name="anchor"/>(닫힌 상자) 바로 아래에 목록을 펼칩니다. 아래로 나가면
    /// 위로 뒤집습니다.
    /// </summary>
    /// <param name="chosen">항목을 고르면 그 인덱스를 받습니다. 목록은 곧 닫힙니다.</param>
    /// <param name="closed">고르지 않고 닫혔을 때까지 포함해 항상 마지막에 호출됩니다 —
    /// 여는 쪽이 포커스를 되돌리는 데 씁니다.</param>
    public void Open(RectTransform anchor, IReadOnlyList<string> values, int index,
        Action<int> chosen, Action closed)
    {
        if (anchor == null || values == null || values.Count == 0) return;

        _chosen = chosen;
        _closed = closed;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        BuildItems(values, index);
        Place(anchor, values.Count);

        // 포커스는 일부러 옮기지 않습니다. 목록은 마우스로 고르는 것이고, 키보드는 목록을
        // 열지 않고 행에서 ←/→로 값을 바꿉니다(SETTINGS_UI.md §9.1). 여기서 항목을
        // Select() 하면 설정 창의 Esc 처리와 행 포커스 복귀가 서로 엉킵니다.
    }

    public void Close()
    {
        if (!IsOpen) return;
        gameObject.SetActive(false);
        Action closed = _closed;
        _chosen = null;
        _closed = null;
        closed?.Invoke();
    }

    private void BuildItems(IReadOnlyList<string> values, int index)
    {
        foreach (Button item in _items) if (item != null) Destroy(item.gameObject);
        _items.Clear();

        for (int i = 0; i < values.Count; i++)
        {
            int choice = i;
            Button item = Instantiate(_itemTemplate, _content);
            item.gameObject.SetActive(true);
            // 목록 항목은 드롭다운을 열 때 찍혀 나옵니다. UIBase 의 훑기 뒤입니다.
            UIClickSfx.Attach(item.gameObject);
            item.onClick.AddListener(() =>
            {
                Action<int> chosen = _chosen;
                Close();
                chosen?.Invoke(choice);
            });

            TextMeshProUGUI label = item.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.text = values[i];
                label.fontStyle = i == index ? FontStyles.Bold : FontStyles.Normal;
                HeritageFonts.TryApply(label);
            }

            Image fill = item.targetGraphic as Image;
            if (fill != null) fill.color = i == index ? SelectedFill : IdleFill;
            _items.Add(item);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
    }

    /// <summary>
    /// 상자 아래에 붙입니다. 좌표 계산은 월드 꼭짓점으로 합니다 — 행은 스크롤 뷰 안에서
    /// 움직이므로 부모 기준 좌표를 그대로 쓸 수 없습니다.
    /// </summary>
    private void Place(RectTransform anchor, int count)
    {
        var parent = (RectTransform)transform;
        float height = PanelPadding * 2f + count * ItemHeight +
            Mathf.Max(0, count - 1) * ItemSpacing;

        // 상자와 목록은 같은 캔버스에 있고 중간에 배율이 끼지 않으므로 폭은 그대로 씁니다.
        _panel.sizeDelta = new Vector2(anchor.rect.width, height);

        var corners = new Vector3[4];   // 0=왼아래 1=왼위 2=오른위 3=오른아래
        anchor.GetWorldCorners(corners);

        Vector2 below = parent.InverseTransformPoint(corners[0]);
        Vector2 above = parent.InverseTransformPoint(corners[1]);
        bool fitsBelow = below.y - height >= parent.rect.yMin;
        _panel.anchoredPosition = fitsBelow ? below : new Vector2(above.x, above.y + height);
    }

    /// <summary>열려 있는 동안 Esc로 닫습니다. 설정 창이 먼저 이 창을 물어봅니다.</summary>
    public void OnEscape() => Close();
}
