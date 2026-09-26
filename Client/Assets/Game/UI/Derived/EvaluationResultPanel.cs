using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 결과 컷신에서 현재 작품의 평균 점수와 한줄평을 보여 주는 화면입니다.
/// 작품 이동과 화면 종료는 소유자인 <see cref="EvaluationCutscene"/>에 요청합니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class EvaluationResultPanel : MonoBehaviour
{
    [SerializeField] private TMP_Text _titleLabel;
    [SerializeField] private TMP_Text _scoreLabel;
    [SerializeField] private TMP_Text _countLabel;
    [SerializeField] private TMP_Text _emptyLabel;
    [SerializeField] private TMP_Text _pageLabel;
    [SerializeField] private RectTransform[] _starFillMasks;
    [SerializeField] private RawImage[] _filledStars;
    [SerializeField] private GameObject[] _commentRows;
    [SerializeField] private TMP_Text[] _commentLabels;
    [SerializeField] private Button _previousButton;
    [SerializeField] private Button _nextButton;
    [SerializeField] private Button _closeButton;

    private float[] _fullStarWidths;

    // 한줄평 줄 목록입니다. 사람 한줄평 뒤에 AI 한 줄이 붙으므로, 4명이 모두 쓰면 프리팹의
    // 4줄로 모자랍니다. 그때만 마지막 줄을 복제해 같은 모양으로 한 줄을 더하고, 원래 첫 줄과
    // 마지막 줄 사이에 고르게 다시 놓습니다 — 아래 버튼 자리는 건드리지 않습니다.
    private const string AiIndexText = "AI";
    private readonly List<GameObject> _rows = new List<GameObject>();
    private readonly List<TMP_Text> _rowComments = new List<TMP_Text>();
    private readonly List<TMP_Text> _rowIndices = new List<TMP_Text>();
    private readonly List<RectTransform> _rowRects = new List<RectTransform>();
    private Vector2[] _rowHomePositions = Array.Empty<Vector2>();
    private int _prefabRowCount;

    // W/S 로 고른 한줄평만 펼칩니다. 칸 높이(약 58px) 안에서 줄을 바꾸고, 넘칠 때만
    // 글자를 줄입니다. 나머지 줄은 한 줄로 접고 끝을 "…"로 둡니다. 그림을 넘기면 첫 줄로
    // 돌아갑니다.
    private const float ExpandedMinimumFontSize = 16f;
    private const float CollapsedAlpha = 0.7f;
    private int _selectedComment;
    private int _visibleCommentCount;
    private PaintingReview _shownReview;
    private float _commentFontSize = 25f;
    private Color _commentColor = Color.black;
    private Color _indexColor = Color.black;

    // 고른 줄은 그 줄의 배경 그림에 따뜻한 색을 입혀 표시합니다(프리팹의 종이 그림 그대로).
    private static readonly Color SelectedRowTint = new Color(1f, 0.86f, 0.55f, 1f);
    private readonly List<RawImage> _rowBackgrounds = new List<RawImage>();
    private readonly List<Color> _rowBackgroundColors = new List<Color>();

    // Space 로 고른 한줄평을 크게 봅니다. 한줄평 목록 자리를 결과 창과 같은 종이 그림으로
    // 덮고 문장 전체를 큰 글씨로 보여 줍니다. 프리팹을 바꾸지 않도록 처음 열 때 코드로
    // 만듭니다.
    private const string CommentHintText = "W/S 선택 · Space 크게 보기";
    private const float CommentHintRightInset = 90f;
    private const float ExtraRowsBottomShift = 10f;
    private const float ZoomFontSize = 30f;
    private const float ZoomMinimumFontSize = 18f;
    private readonly List<string> _lineIndices = new List<string>();
    private readonly List<string> _lineTexts = new List<string>();
    private GameObject _zoomRoot;
    private TMP_Text _zoomHeader;
    private TMP_Text _zoomBody;
    private TMP_Text _hintLabel;

    /// <summary>한줄평을 크게 보고 있는지입니다. Esc 는 결과 화면보다 이것을 먼저 닫습니다.</summary>
    public bool IsCommentZoomed => _zoomRoot != null && _zoomRoot.activeSelf;

    public event Action PreviousRequested;
    public event Action NextRequested;
    public event Action CloseRequested;
    public bool CanClose { get; private set; }

    private void Awake()
    {
        transform.localScale = Vector3.one;
        CacheStarWidths();
        CacheCommentRows();
        CreateCommentHint();

        _previousButton?.onClick.AddListener(RequestPrevious);
        _nextButton?.onClick.AddListener(RequestNext);
        _closeButton?.onClick.AddListener(RequestClose);

        if (_closeButton != null) _closeButton.gameObject.SetActive(false);

        // 현재/전체 번호는 제목에 합쳐 표시하므로 기존의 별도 페이지 라벨은 숨깁니다.
        if (_pageLabel != null) _pageLabel.gameObject.SetActive(false);
    }

    /// <summary>현재 카메라가 보여 주는 작품의 확정 결과를 반영합니다.</summary>
    public void ShowResult(
        ReviewStand stand,
        int pageIndex,
        int pageCount,
        int roomPlayerCount)
    {
        PaintingReview review = stand != null ? stand.Review : null;
        if (!ReferenceEquals(review, _shownReview))
        {
            // 다른 그림으로 넘어가면 다시 첫 한줄평부터 보고, 크게 보기는 닫습니다.
            _shownReview = review;
            _selectedComment = 0;
            SetCommentZoom(false);
        }

        int safeCount = Mathf.Max(1, pageCount);
        int safeIndex = Mathf.Clamp(pageIndex, 0, safeCount - 1);

        if (_titleLabel != null)
            _titleLabel.text = $"그림 평가 ({safeIndex + 1}/{safeCount})";

        bool confirmed = review != null && review.HasConfirmedScore;
        // 서버의 평균값은 이미 5점 척도의 점수입니다. 프로토콜이 향후 확장을 위해
        // 10까지 허용하더라도 현재 UI에서 다시 1/2로 환산하지 않습니다.
        float score = confirmed ? review.AverageScore : 0f;
        if (_scoreLabel != null)
            _scoreLabel.text = confirmed ? $"{score:0.0}/5" : "집계 중...";

        UpdateStars(confirmed ? score : 0f);

        // AI 는 평가자 한 명으로 이 평균에 이미 들어 있습니다(서버 합산). 서버가 받아들인
        // 판정만 보여 줍니다 — 거부된 판정은 평균에 없습니다.
        string aiLine = confirmed && review.HasConfirmedAiScore ? FormatAiLine(review) : null;
        UpdateComments(
            confirmed ? review.ConfirmedComments : null,
            roomPlayerCount,
            aiLine);

        if (_previousButton != null) _previousButton.interactable = safeIndex > 0;
        if (_nextButton != null) _nextButton.interactable = safeIndex + 1 < safeCount;
        CanClose = safeIndex == safeCount - 1;
        if (_closeButton != null) _closeButton.gameObject.SetActive(CanClose);
    }

    private void CacheStarWidths()
    {
        int count = _starFillMasks != null ? _starFillMasks.Length : 0;
        _fullStarWidths = new float[count];
        for (int i = 0; i < count; i++)
        {
            RectTransform mask = _starFillMasks[i];
            _fullStarWidths[i] = mask != null ? Mathf.Max(0f, mask.sizeDelta.x) : 0f;
        }
    }

    private void UpdateStars(float score)
    {
        int count = _starFillMasks != null ? _starFillMasks.Length : 0;
        for (int i = 0; i < count; i++)
        {
            float fill = Mathf.Clamp01(score - i);
            RectTransform mask = _starFillMasks[i];
            if (mask != null)
            {
                Vector2 size = mask.sizeDelta;
                size.x = _fullStarWidths[i] * fill;
                mask.sizeDelta = size;
            }

            if (_filledStars != null && i < _filledStars.Length && _filledStars[i] != null)
                _filledStars[i].enabled = fill > 0f;
        }
    }

    /// <summary>"[여백의 선비] 2.0점 · 한줄평" 형태입니다. 페르소나가 없으면 이름을,
    /// 한줄평이 없으면 한줄평을 뺍니다.</summary>
    private static string FormatAiLine(PaintingReview review)
    {
        string score = $"{review.AiScorePoints:0.0}점";
        if (!string.IsNullOrEmpty(review.AiPersonaName))
            score = $"[{review.AiPersonaName}] {score}";

        string comment = review.AiComment != null ? review.AiComment.Trim() : string.Empty;
        return comment.Length > 0 ? $"{score} · {comment}" : score;
    }

    private void UpdateComments(IReadOnlyList<string> comments, int roomPlayerCount, string aiLine)
    {
        var indices = new List<string>();
        var lines = new List<string>();
        if (comments != null)
        {
            for (int i = 0; i < comments.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(comments[i])) continue;
                indices.Add((lines.Count + 1).ToString());
                lines.Add(comments[i].Trim());
            }
        }

        bool hasAi = aiLine != null;
        if (hasAi)
        {
            indices.Add(AiIndexText);
            lines.Add(aiLine);
        }

        if (_countLabel != null)
            _countLabel.text = $"{Mathf.Max(0, roomPlayerCount)}명" + (hasAi ? " + AI" : string.Empty);
        if (_emptyLabel != null) _emptyLabel.gameObject.SetActive(lines.Count == 0);

        EnsureRowCapacity(lines.Count);
        LayoutRows(lines.Count);

        for (int i = 0; i < _rows.Count; i++)
        {
            bool visible = i < lines.Count;
            if (_rows[i] != null) _rows[i].SetActive(visible);
            if (!visible) continue;

            if (_rowComments[i] != null) _rowComments[i].text = lines[i];
            if (_rowIndices[i] != null) _rowIndices[i].text = indices[i];
        }

        _lineIndices.Clear();
        _lineIndices.AddRange(indices);
        _lineTexts.Clear();
        _lineTexts.AddRange(lines);

        _visibleCommentCount = lines.Count;
        _selectedComment = Mathf.Clamp(_selectedComment, 0, Mathf.Max(0, lines.Count - 1));
        if (_hintLabel != null) _hintLabel.gameObject.SetActive(lines.Count > 0);
        if (lines.Count == 0) SetCommentZoom(false);
        ApplyCommentSelection();
    }

    /// <summary>고른 한줄평을 크게 보거나 닫습니다(Space). 한줄평이 없으면 무시합니다.</summary>
    public void ToggleCommentZoom() => SetCommentZoom(!IsCommentZoomed);

    public void SetCommentZoom(bool zoomed)
    {
        if (zoomed && _visibleCommentCount == 0) return;
        if (!zoomed && _zoomRoot == null) return;

        EnsureZoomView();
        if (_zoomRoot == null) return;

        _zoomRoot.SetActive(zoomed);
        if (zoomed) RefreshZoom();
    }

    private void RefreshZoom()
    {
        if (!IsCommentZoomed || _selectedComment >= _lineTexts.Count) return;

        string index = _lineIndices[_selectedComment];
        bool isAi = index == AiIndexText;
        if (_zoomHeader != null)
        {
            _zoomHeader.text = isAi
                ? "AI 평가"
                : $"한줄평 {index} / {_lineTexts.Count - (HasAiLine ? 1 : 0)}";
        }
        if (_zoomBody != null) _zoomBody.text = _lineTexts[_selectedComment];
    }

    private bool HasAiLine => _lineIndices.Count > 0 && _lineIndices[_lineIndices.Count - 1] == AiIndexText;

    /// <summary>한줄평 제목 오른쪽에 조작 안내를 작은 글씨로 붙입니다.</summary>
    private void CreateCommentHint()
    {
        TMP_Text title = FindText(transform, "CommentsTitle");
        if (title == null) return;

        GameObject hint = Instantiate(title.gameObject, title.transform.parent);
        hint.name = "CommentsHint";
        hint.transform.SetSiblingIndex(title.transform.GetSiblingIndex() + 1);
        _hintLabel = hint.GetComponent<TMP_Text>();
        _hintLabel.text = CommentHintText;
        _hintLabel.fontSize = Mathf.Max(16f, title.fontSize * 0.55f);
        _hintLabel.fontStyle = FontStyles.Normal;
        _hintLabel.alignment = TextAlignmentOptions.Right;
        _hintLabel.color = WithAlpha(title.color, CollapsedAlpha);
        _hintLabel.raycastTarget = false;
        _hintLabel.gameObject.SetActive(false);

        // 제목 칸을 그대로 복제하면 오른쪽 끝이 결과 창 종이 가장자리(오른쪽 약 283px)를
        // 넘어 오른쪽 정렬한 안내가 종이 밖에 걸칩니다. 오른쪽 끝만 안으로 당깁니다.
        var hintRect = (RectTransform)hint.transform;
        Vector2 offsetMax = hintRect.offsetMax;
        offsetMax.x -= CommentHintRightInset;
        hintRect.offsetMax = offsetMax;
    }

    /// <summary>크게 보기 상자를 처음 쓸 때 만듭니다. 결과 창의 종이 그림과 한줄평 글꼴을
    /// 그대로 가져다 씁니다. 한줄평 목록 자리(제목 아래 ~ 버튼 위)를 덮습니다.</summary>
    private void EnsureZoomView()
    {
        if (_zoomRoot != null || _prefabRowCount == 0 || _rowComments[0] == null) return;

        Transform board = _rows[0].transform.parent;
        RawImage boardImage = board.GetComponent<RawImage>();

        _zoomRoot = new GameObject("CommentZoom", typeof(RectTransform));
        var rect = (RectTransform)_zoomRoot.transform;
        rect.SetParent(board, false);

        // 버튼보다 앞(아래 층)에 둬서 이전·다음·닫기 버튼은 계속 보이고 눌립니다.
        Transform firstButton = _previousButton != null ? _previousButton.transform : null;
        if (firstButton != null && firstButton.parent == board)
            rect.SetSiblingIndex(firstButton.GetSiblingIndex());
        else
            rect.SetAsLastSibling();

        // 한줄평 줄들이 차지하던 영역입니다: 첫 줄 위쪽 ~ 마지막 줄 아래쪽.
        float top = _rowHomePositions[0].y + 30f;
        float bottom = _rowHomePositions[_prefabRowCount - 1].y - 34f;
        float width = _rowRects[0] != null ? _rowRects[0].sizeDelta.x + 30f : 520f;
        rect.anchorMin = rect.anchorMax = _rowRects[0] != null ? _rowRects[0].anchorMin : new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, top - bottom);
        rect.anchoredPosition = new Vector2(0f, (top + bottom) * 0.5f);

        RawImage background = _zoomRoot.AddComponent<RawImage>();
        if (boardImage != null)
        {
            background.texture = boardImage.texture;
            background.uvRect = boardImage.uvRect;
            background.color = boardImage.color;
            background.material = boardImage.material;
        }
        background.raycastTarget = true;

        _zoomHeader = CreateZoomText(rect, "Header", new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -44f), new Vector2(-60f, 50f), _commentFontSize, FontStyles.Bold);
        _zoomBody = CreateZoomText(rect, "Body", new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(0f, -30f), new Vector2(-60f, -110f), ZoomFontSize, FontStyles.Normal);
        _zoomBody.enableAutoSizing = true;
        _zoomBody.fontSizeMin = ZoomMinimumFontSize;
        _zoomBody.fontSizeMax = ZoomFontSize;
        _zoomBody.textWrappingMode = TextWrappingModes.Normal;
        _zoomBody.alignment = TextAlignmentOptions.TopLeft;

        _zoomRoot.SetActive(false);
    }

    private TMP_Text CreateZoomText(RectTransform parent, string name, Vector2 anchorMin,
        Vector2 anchorMax, Vector2 position, Vector2 sizeDelta, float fontSize, FontStyles style)
    {
        GameObject copy = Instantiate(_rowComments[0].gameObject, parent);
        copy.name = name;
        copy.SetActive(true);
        var rect = (RectTransform)copy.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = sizeDelta;

        TMP_Text text = copy.GetComponent<TMP_Text>();
        text.enableAutoSizing = false;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = _commentColor;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.alignment = TextAlignmentOptions.Left;
        text.raycastTarget = false;
        return text;
    }

    private static TMP_Text FindText(Transform root, string name)
    {
        foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.gameObject.name == name) return text;
        }
        return null;
    }

    /// <summary>
    /// 고른 한줄평을 한 칸 위(-1)나 아래(+1)로 옮깁니다. 양 끝에서는 멈춥니다.
    /// AI 평가는 항상 맨 아래 줄입니다.
    /// </summary>
    public void MoveCommentSelection(int step)
    {
        if (_visibleCommentCount <= 1 || step == 0) return;

        int next = Mathf.Clamp(_selectedComment + step, 0, _visibleCommentCount - 1);
        if (next == _selectedComment) return;

        _selectedComment = next;
        ApplyCommentSelection();
        RefreshZoom();
    }

    /// <summary>고른 줄은 펼치고(줄바꿈, 넘치면 16pt 까지 줄임, 굵게), 나머지는 한 줄로
    /// 접어 조금 흐리게 둡니다. 모든 줄은 마지막 수단으로 "…"로 끝납니다.</summary>
    private void ApplyCommentSelection()
    {
        for (int i = 0; i < _visibleCommentCount && i < _rows.Count; i++)
        {
            bool selected = i == _selectedComment;

            TMP_Text comment = _rowComments[i];
            if (comment != null)
            {
                comment.textWrappingMode = selected ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                comment.enableAutoSizing = selected;
                comment.fontSizeMin = ExpandedMinimumFontSize;
                comment.fontSizeMax = _commentFontSize;
                if (!selected) comment.fontSize = _commentFontSize;
                comment.overflowMode = TextOverflowModes.Ellipsis;
                comment.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
                comment.color = selected ? _commentColor : WithAlpha(_commentColor, CollapsedAlpha);
            }

            TMP_Text index = _rowIndices[i];
            if (index != null)
            {
                index.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
                index.color = selected ? _indexColor : WithAlpha(_indexColor, CollapsedAlpha);
            }

            RawImage background = _rowBackgrounds[i];
            if (background != null)
                background.color = selected ? SelectedRowTint * _rowBackgroundColors[i] : _rowBackgroundColors[i];
        }
    }

    private static Color WithAlpha(Color color, float factor) =>
        new Color(color.r, color.g, color.b, color.a * factor);

    private void CacheCommentRows()
    {
        int count = _commentRows != null ? _commentRows.Length : 0;
        for (int i = 0; i < count; i++)
        {
            GameObject row = _commentRows[i];
            if (row == null) continue;

            TMP_Text comment = _commentLabels != null && i < _commentLabels.Length
                ? _commentLabels[i]
                : null;
            AddRow(row, comment != null ? comment : FindLabel(row, "Comment"));
        }

        _prefabRowCount = _rows.Count;

        // 펼치고 접을 때 되돌릴 기준 모양입니다(프리팹의 첫 줄).
        if (_prefabRowCount > 0 && _rowComments[0] != null)
        {
            _commentFontSize = _rowComments[0].fontSize;
            _commentColor = _rowComments[0].color;
        }
        if (_prefabRowCount > 0 && _rowIndices[0] != null)
            _indexColor = _rowIndices[0].color;

        _rowHomePositions = new Vector2[_prefabRowCount];
        for (int i = 0; i < _prefabRowCount; i++)
        {
            _rowHomePositions[i] = _rowRects[i] != null ? _rowRects[i].anchoredPosition : Vector2.zero;
        }
    }

    private void AddRow(GameObject row, TMP_Text comment)
    {
        _rows.Add(row);
        _rowComments.Add(comment);
        _rowIndices.Add(FindLabel(row, "Index"));
        RawImage background = row.GetComponent<RawImage>();
        _rowBackgrounds.Add(background);
        _rowBackgroundColors.Add(background != null ? background.color : Color.white);
        _rowRects.Add(row.transform as RectTransform);
    }

    private static TMP_Text FindLabel(GameObject row, string childName)
    {
        Transform child = row.transform.Find(childName);
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    /// <summary>줄이 모자라면 마지막 줄을 복제해 같은 모양의 줄을 더합니다.</summary>
    private void EnsureRowCapacity(int needed)
    {
        if (_prefabRowCount == 0) return;

        GameObject source = _rows[_prefabRowCount - 1];
        while (_rows.Count < needed && source != null)
        {
            GameObject clone = Instantiate(source, source.transform.parent);
            clone.name = $"CommentRow_{_rows.Count}";
            clone.transform.SetSiblingIndex(_rows[_rows.Count - 1].transform.GetSiblingIndex() + 1);
            AddRow(clone, FindLabel(clone, "Comment"));

            // 복제할 때 원본이 강조 중이었으면 그 색이 따라오므로, 원래 색으로 되돌립니다.
            int last = _rows.Count - 1;
            _rowBackgroundColors[last] = _rowBackgroundColors[_prefabRowCount - 1];
            if (_rowBackgrounds[last] != null) _rowBackgrounds[last].color = _rowBackgroundColors[last];
        }
    }

    /// <summary>프리팹 줄 수 이하면 원래 자리, 넘으면 원래 첫 줄과 마지막 줄 사이에
    /// 고르게 놓습니다.</summary>
    private void LayoutRows(int visibleCount)
    {
        if (_prefabRowCount < 2) return;

        if (visibleCount <= _prefabRowCount)
        {
            for (int i = 0; i < _prefabRowCount; i++)
            {
                if (_rowRects[i] != null) _rowRects[i].anchoredPosition = _rowHomePositions[i];
            }
            return;
        }

        // 마지막 줄을 조금 더 내려 줄 간격을 벌립니다(5줄이면 약 57px). 원래 자리 그대로
        // 나누면 줄이 겹쳐 보입니다. 이전·다음 버튼 윗변(-307)보다는 위에 머뭅니다.
        Vector2 first = _rowHomePositions[0];
        Vector2 last = _rowHomePositions[_prefabRowCount - 1] + new Vector2(0f, -ExtraRowsBottomShift);
        for (int i = 0; i < visibleCount && i < _rowRects.Count; i++)
        {
            if (_rowRects[i] == null) continue;
            _rowRects[i].anchoredPosition = Vector2.Lerp(first, last, i / (float)(visibleCount - 1));
        }
    }

    private void RequestPrevious() => PreviousRequested?.Invoke();
    private void RequestNext() => NextRequested?.Invoke();
    private void RequestClose()
    {
        if (CanClose) CloseRequested?.Invoke();
    }

    private void OnDestroy()
    {
        _previousButton?.onClick.RemoveListener(RequestPrevious);
        _nextButton?.onClick.RemoveListener(RequestNext);
        _closeButton?.onClick.RemoveListener(RequestClose);

        PreviousRequested = null;
        NextRequested = null;
        CloseRequested = null;
    }
}
