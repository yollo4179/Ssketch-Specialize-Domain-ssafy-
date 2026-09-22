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

    public event Action PreviousRequested;
    public event Action NextRequested;
    public event Action CloseRequested;
    public bool CanClose { get; private set; }

    private void Awake()
    {
        transform.localScale = Vector3.one;
        CacheStarWidths();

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
        UpdateComments(
            confirmed ? review.ConfirmedComments : null,
            roomPlayerCount);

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

    private void UpdateComments(IReadOnlyList<string> comments, int roomPlayerCount)
    {
        var visibleComments = new List<string>();
        if (comments != null)
        {
            for (int i = 0; i < comments.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(comments[i]))
                    visibleComments.Add(comments[i].Trim());
            }
        }

        if (_countLabel != null) _countLabel.text = $"{Mathf.Max(0, roomPlayerCount)}명";
        if (_emptyLabel != null) _emptyLabel.gameObject.SetActive(visibleComments.Count == 0);

        int rowCount = _commentRows != null ? _commentRows.Length : 0;
        for (int i = 0; i < rowCount; i++)
        {
            bool visible = i < visibleComments.Count;
            if (_commentRows[i] != null) _commentRows[i].SetActive(visible);
            if (visible && _commentLabels != null && i < _commentLabels.Length &&
                _commentLabels[i] != null)
            {
                _commentLabels[i].text = visibleComments[i];
            }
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
