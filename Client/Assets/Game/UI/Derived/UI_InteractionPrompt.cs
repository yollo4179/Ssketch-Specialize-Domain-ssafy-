using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum eInteractionPromptKey
{
    E,
    F,
    Q,
    R,
    One,
    Two,
    Move,
    Shift,
    Space,
    T,
    Tab,
    Escape,
    MouseLeft,
    MouseRight,
    V
}

/// <summary>우측 조작 안내 목록에 제출하는 항목 하나입니다.</summary>
public readonly struct InteractionPromptHint
{
    public InteractionPromptHint(
        eInteractionPromptKey key,
        string description,
        int priority = 0)
    {
        Key = key;
        Description = description ?? string.Empty;
        Priority = priority;
    }

    public eInteractionPromptKey Key { get; }
    public string Description { get; }
    public int Priority { get; }
}

/// <summary>
/// 활성화 요청을 받은 조작만 화면 우측 목록에 표시하는 상시 HUD입니다.
/// 요청은 호출 주체별로 보관하므로 한 시스템이 자기 안내를 지워도 다른 시스템의 안내는
/// 유지됩니다. 모든 안내는 같은 우측 목록에 표시합니다.
/// </summary>
public sealed class UI_InteractionPrompt : UIFixed
{
    private enum eTexts
    {
        PromptText
    }

    private sealed class SourceHints
    {
        public readonly List<InteractionPromptHint> Items = new List<InteractionPromptHint>(4);
    }

    private static readonly eInteractionPromptKey[] DisplayOrder =
    {
        eInteractionPromptKey.Move,
        eInteractionPromptKey.Shift,
        eInteractionPromptKey.Space,
        eInteractionPromptKey.T,
        eInteractionPromptKey.V,
        eInteractionPromptKey.Tab,
        eInteractionPromptKey.Escape,
        eInteractionPromptKey.E,
        eInteractionPromptKey.F,
        eInteractionPromptKey.Q,
        eInteractionPromptKey.R,
        eInteractionPromptKey.One,
        eInteractionPromptKey.Two,
        eInteractionPromptKey.MouseLeft,
        eInteractionPromptKey.MouseRight
    };

    private const float ListWidth = 390f;
    private const float RowHeight = 48f;
    private const float HorizontalPadding = 20f;
    private const float VerticalPadding = 14f;
    private const int BasicKeyCount = 7;
    private const float SectionGap = 20f;

    private readonly Dictionary<object, SourceHints> _sources =
        new Dictionary<object, SourceHints>();
    private readonly Dictionary<eInteractionPromptKey, TextMeshProUGUI> _rows =
        new Dictionary<eInteractionPromptKey, TextMeshProUGUI>();
    private readonly InteractionPromptHint[] _resolved =
        new InteractionPromptHint[DisplayOrder.Length];
    private readonly bool[] _hasResolved = new bool[DisplayOrder.Length];

    private TextMeshProUGUI _promptText;
    private RectTransform _panel;
    private RectTransform _separator;

    public int ActiveHintCount { get; private set; }

    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<TextMeshProUGUI>(typeof(eTexts));
        _promptText = Get<TextMeshProUGUI>((int)eTexts.PromptText);
        if (_promptText == null)
        {
            throw new InvalidOperationException(
                "상호작용 프롬프트 텍스트 바인딩에 실패했습니다.");
        }

        UIFonts.TryApplyDefault(_promptText);
        _panel = transform.Find("Panel") as RectTransform;
        if (_panel == null)
        {
            throw new InvalidOperationException(
                "상호작용 프롬프트 Panel 바인딩에 실패했습니다.");
        }

        ConfigureRoot();
        BuildHintRows();
        GameObject separator = new GameObject("HintSeparator", typeof(RectTransform), typeof(Image));
        _separator = separator.GetComponent<RectTransform>();
        _separator.SetParent(transform, false);
        _separator.anchorMin = new Vector2(0f, 1f);
        _separator.anchorMax = new Vector2(1f, 1f);
        separator.GetComponent<Image>().color = new Color(1f, 1f, 1f, .35f);
        separator.GetComponent<Image>().raycastTarget = false;
        RenderHints();
    }

    /// <summary>
    /// 한 호출 주체가 지금 표시하려는 항목 전체를 교체합니다. 빈 목록은 해당 주체의
    /// 요청을 모두 지우며, 다른 주체가 제출한 항목에는 영향을 주지 않습니다.
    /// </summary>
    public void SetHints(object source, IReadOnlyList<InteractionPromptHint> hints)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));

        if (hints == null || hints.Count == 0)
        {
            ClearHints(source);
            return;
        }

        if (!_sources.TryGetValue(source, out SourceHints state))
        {
            state = new SourceHints();
            _sources.Add(source, state);
        }

        state.Items.Clear();
        for (int i = 0; i < hints.Count; i++)
        {
            InteractionPromptHint hint = hints[i];
            if (!string.IsNullOrWhiteSpace(hint.Description))
            {
                state.Items.Add(hint);
            }
        }

        if (state.Items.Count == 0) _sources.Remove(source);
        RenderHints();
    }

    public void ClearHints(object source)
    {
        if (source == null) return;
        if (_sources.Remove(source)) RenderHints();
    }

    private void ConfigureRoot()
    {
        RectTransform root = transform as RectTransform;
        root.anchorMin = new Vector2(1f, .5f);
        root.anchorMax = new Vector2(1f, .5f);
        root.pivot = new Vector2(1f, .5f);
        root.anchoredPosition = new Vector2(-48f, 0f);
        root.sizeDelta = new Vector2(ListWidth, VerticalPadding * 2f);
    }

    private void BuildHintRows()
    {
        for (int i = 0; i < DisplayOrder.Length; i++)
        {
            eInteractionPromptKey key = DisplayOrder[i];
            TextMeshProUGUI row = i == 0
                ? _promptText
                : Instantiate(_promptText, transform, false);
            row.name = "Hint_" + KeyLabel(key);
            row.fontSize = 28f;
            row.enableAutoSizing = true;
            row.fontSizeMin = 18f;
            row.fontSizeMax = 28f;
            row.alignment = TextAlignmentOptions.MidlineLeft;
            row.raycastTarget = false;

            RectTransform rowTransform = row.rectTransform;
            rowTransform.anchorMin = new Vector2(0f, 1f);
            rowTransform.anchorMax = new Vector2(1f, 1f);
            rowTransform.pivot = new Vector2(.5f, 1f);
            rowTransform.offsetMin = new Vector2(HorizontalPadding, -RowHeight);
            rowTransform.offsetMax = new Vector2(-HorizontalPadding, 0f);
            row.gameObject.SetActive(false);
            _rows.Add(key, row);
        }
    }

    private void RenderHints()
    {
        Array.Clear(_hasResolved, 0, _hasResolved.Length);

        foreach (SourceHints source in _sources.Values)
        {
            for (int i = 0; i < source.Items.Count; i++)
            {
                InteractionPromptHint candidate = source.Items[i];
                int index = Array.IndexOf(DisplayOrder, candidate.Key);
                if (index < 0) continue;
                if (!_hasResolved[index] || candidate.Priority > _resolved[index].Priority)
                {
                    _resolved[index] = candidate;
                    _hasResolved[index] = true;
                }
            }
        }

        bool hasBasic = false;
        bool hasAdditional = false;
        for (int i = 0; i < DisplayOrder.Length; i++)
        {
            if (!_hasResolved[i]) continue;
            if (i < BasicKeyCount) hasBasic = true;
            else hasAdditional = true;
        }
        bool separated = hasBasic && hasAdditional;
        _separator.gameObject.SetActive(separated);
        float sectionOffset = 0f;
        ActiveHintCount = 0;
        for (int i = 0; i < DisplayOrder.Length; i++)
        {
            if (i == BasicKeyCount && separated)
            {
                float lineY = -(VerticalPadding + ActiveHintCount * RowHeight + SectionGap * .5f);
                _separator.offsetMin = new Vector2(HorizontalPadding, lineY - 1f);
                _separator.offsetMax = new Vector2(-HorizontalPadding, lineY + 1f);
                sectionOffset = SectionGap;
            }
            TextMeshProUGUI row = _rows[DisplayOrder[i]];
            bool active = _hasResolved[i];
            row.gameObject.SetActive(active);
            if (!active) continue;

            row.text = Format(DisplayOrder[i], _resolved[i].Description);
            RectTransform rowTransform = row.rectTransform;
            float top = -(VerticalPadding + ActiveHintCount * RowHeight + sectionOffset);
            rowTransform.offsetMin = new Vector2(HorizontalPadding, top - RowHeight);
            rowTransform.offsetMax = new Vector2(-HorizontalPadding, top);
            ActiveHintCount++;
        }

        RectTransform.sizeDelta = new Vector2(
            ListWidth,
            VerticalPadding * 2f + ActiveHintCount * RowHeight + sectionOffset);
        _panel.gameObject.SetActive(ActiveHintCount > 0);
    }

    private static string Format(eInteractionPromptKey key, string description)
    {
        string keys = key == eInteractionPromptKey.Move
            ? "[W] [A] [S] [D]"
            : "[" + KeyLabel(key) + "]";
        return "<b>" + keys + "</b>  " + description;
    }

    private static string KeyLabel(eInteractionPromptKey key)
    {
        switch (key)
        {
            case eInteractionPromptKey.One: return "1";
            case eInteractionPromptKey.Two: return "2";
            case eInteractionPromptKey.Move: return "WASD";
            case eInteractionPromptKey.Shift: return "SHIFT";
            case eInteractionPromptKey.Space: return "SPACE";
            case eInteractionPromptKey.Escape: return "ESC";
            case eInteractionPromptKey.MouseLeft: return "좌클릭";
            case eInteractionPromptKey.MouseRight: return "우클릭";
            default: return key.ToString();
        }
    }

}
