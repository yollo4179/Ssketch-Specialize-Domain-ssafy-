using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 아침 상호 평가 카드입니다. 마을 한가운데 <see cref="ReviewGallery"/>에 걸린 이번
/// 라운드 그림을 최대 네 점까지 넘겨 보며 0~10점과 한줄평을 받습니다.
///
/// 평가 페이즈에 들어오면 첫 그림을 자동으로 열고, 좌우 버튼으로 다른 그림을 선택합니다.
/// 전시장에서 그림 앞의 E를 눌러 해당 그림부터 다시 열 수도 있습니다. 표시 순서와 완료
/// 판정은 <see cref="MorningReviewStage"/>가 관리합니다.
///
/// 원작자는 절대 표시하지 않습니다 — <see cref="PaintingReview.ArtistLabel"/>을 이 화면이
/// 읽지 않는 것으로 그 규칙을 지킵니다. 자기가 그린 그림도 똑같이 평가 대상에 들어갑니다
/// (완전판이 "지금 소유한 그림"으로 정리한 부분).
///
/// 그림은 <see cref="PaintingSurface"/>가 스트로크를 다시 그려 만든 캔버스 텍스처를 그대로
/// 띄웁니다. 기둥에 실물이 걸려 있어도 카드가 그 앞을 가리므로, 점수를 매기는 동안 볼
/// 그림은 카드 안에 있어야 합니다.
/// </summary>
public sealed class UI_MorningReview : UIWindow
{
    private enum eTexts
    {
        TitleLabel,
        ProgressLabel,
        ScoreLabel,
        AnonymityLabel,
        SubmitLabel
    }

    private enum eButtons
    {
        SubmitButton,
        PreviousButton,
        NextButton
    }

    private enum eRawImages
    {
        PaintingImage
    }

    private enum eSliders
    {
        ScoreSlider
    }

    private enum eInputFields
    {
        CommentInput
    }

    /// <summary>점수를 아직 안 낸 그림의 슬라이더 기본값입니다.</summary>
    private const int DefaultScore = 5;

    /// <summary>방 정원과 평가 전시장 슬롯 수에 맞춘 한 라운드 최대 작품 수입니다.</summary>
    private const int MaximumReviewCount = 4;

    private TextMeshProUGUI _titleLabel;
    private TextMeshProUGUI _progressLabel;
    private TextMeshProUGUI _scoreLabel;
    private TextMeshProUGUI _anonymityLabel;
    private TextMeshProUGUI _submitLabel;
    private Button _submitButton;
    private Button _previousButton;
    private Button _nextButton;
    private RawImage _paintingImage;
    private Slider _scoreSlider;
    private TMP_InputField _commentInput;

    private readonly List<PaintingReview> _reviews = new List<PaintingReview>();
    private int _index;

    private PaintingReview CurrentReview =>
        _index >= 0 && _index < _reviews.Count ? _reviews[_index] : null;

    /// <summary>
    /// 점수를 매겼습니다. 로컬 반영은 이 화면이 이미 했고, 구독자는 호스트로 보내는 일과
    /// 화면을 닫는 일을 합니다.
    /// </summary>
    /// <remarks>
    /// 이 화면이 네트워크를 직접 잡지 않는 것은 <c>UI_DEVELOPMENT_RULES.md</c>의 원칙
    /// 때문입니다 — 화면은 게임 상태를 직접 뒤지지 않고 받아만 씁니다.
    /// </remarks>
    public event Action<PaintingReview> Submitted;

    /// <summary>점수를 내지 않고 나가겠다고 했습니다(ESC).</summary>
    public event Action CloseRequested;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        // 기존 평가 프리팹에는 이동 버튼이 없었습니다. 제출 버튼의 표현을 복제해
        // 구버전 프리팹도 별도 수작업 없이 새 목록 UI로 열릴 수 있게 합니다.
        EnsureNavigationButtons();

        Bind<TextMeshProUGUI>(typeof(eTexts));
        Bind<Button>(typeof(eButtons));
        Bind<RawImage>(typeof(eRawImages));
        Bind<Slider>(typeof(eSliders));
        Bind<TMP_InputField>(typeof(eInputFields));

        _titleLabel = Get<TextMeshProUGUI>((int)eTexts.TitleLabel);
        _progressLabel = Get<TextMeshProUGUI>((int)eTexts.ProgressLabel);
        _scoreLabel = Get<TextMeshProUGUI>((int)eTexts.ScoreLabel);
        _anonymityLabel = Get<TextMeshProUGUI>((int)eTexts.AnonymityLabel);
        _submitLabel = Get<TextMeshProUGUI>((int)eTexts.SubmitLabel);
        _submitButton = Get<Button>((int)eButtons.SubmitButton);
        _previousButton = Get<Button>((int)eButtons.PreviousButton);
        _nextButton = Get<Button>((int)eButtons.NextButton);
        _paintingImage = Get<RawImage>((int)eRawImages.PaintingImage);
        _scoreSlider = Get<Slider>((int)eSliders.ScoreSlider);
        _commentInput = Get<TMP_InputField>((int)eInputFields.CommentInput);

        ValidateBindings();

        UIFonts.TryApplyDefault(_titleLabel);
        UIFonts.TryApplyDefault(_progressLabel);
        UIFonts.TryApplyDefault(_scoreLabel);
        UIFonts.TryApplyDefault(_anonymityLabel);
        UIFonts.TryApplyDefault(_submitLabel);
        if (_commentInput.textComponent != null)
        {
            UIFonts.TryApplyDefault(_commentInput.textComponent);
        }

        if (_commentInput.placeholder is TextMeshProUGUI placeholder)
        {
            UIFonts.TryApplyDefault(placeholder);
        }

        _titleLabel.text = "아침 — 상호 평가";
        _anonymityLabel.text = "누가 그렸는지는 공개되지 않습니다.   ·   ESC : 닫기";

        _scoreSlider.minValue = 0f;
        _scoreSlider.maxValue = PaintingReview.MaximumScore;
        _scoreSlider.wholeNumbers = true;

        _submitButton.onClick.AddListener(OnSubmitClicked);
        _previousButton.onClick.AddListener(OnPreviousClicked);
        _nextButton.onClick.AddListener(OnNextClicked);
        _scoreSlider.onValueChanged.AddListener(OnScoreChanged);
    }

    private void EnsureNavigationButtons()
    {
        Transform panel = transform.Find("Panel");
        Transform submit = panel != null ? panel.Find("SubmitButton") : null;
        if (panel == null || submit == null) return;

        EnsureNavigationButton(panel, submit.gameObject,
            "PreviousButton", "PreviousArrowLabel", "<", -170f);
        EnsureNavigationButton(panel, submit.gameObject,
            "NextButton", "NextArrowLabel", ">", 170f);
    }

    private static void EnsureNavigationButton(
        Transform panel,
        GameObject template,
        string buttonName,
        string labelName,
        string glyph,
        float x)
    {
        if (panel.Find(buttonName) != null) return;

        GameObject created = Instantiate(template, panel, false);
        created.name = buttonName;

        RectTransform rect = (RectTransform)created.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, 92f);
        rect.sizeDelta = new Vector2(64f, 96f);

        TextMeshProUGUI label = created.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null)
        {
            label.name = labelName;
            label.text = glyph;
            label.fontSize = 36f;
        }

        Button button = created.GetComponent<Button>();
        if (button == null) return;

        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
    }

    private void ValidateBindings()
    {
        if (_titleLabel == null || _progressLabel == null || _scoreLabel == null
            || _anonymityLabel == null || _submitLabel == null)
        {
            throw new InvalidOperationException("아침 평가 화면의 텍스트 바인딩에 실패했습니다.");
        }

        if (_submitButton == null || _previousButton == null || _nextButton == null)
        {
            throw new InvalidOperationException("아침 평가 화면의 제출 또는 이동 버튼 바인딩에 실패했습니다.");
        }

        if (_paintingImage == null)
        {
            throw new InvalidOperationException("아침 평가 화면의 그림 표시 영역 바인딩에 실패했습니다.");
        }

        if (_scoreSlider == null)
        {
            throw new InvalidOperationException("아침 평가 화면의 점수 슬라이더 바인딩에 실패했습니다.");
        }

        if (_commentInput == null)
        {
            throw new InvalidOperationException("아침 평가 화면의 한줄평 입력란 바인딩에 실패했습니다.");
        }
    }

    /// <summary>
    /// 이번 라운드의 그림을 받아 <paramref name="initialIndex"/>부터 띄웁니다.
    ///
    /// <paramref name="prompt"/>는 그 라운드의 주제(완전판 §2.1)입니다. 무엇을 그리라고
    /// 한 라운드였는지가 곧 평가 기준이므로 제목에 같이 띄웁니다. 이 화면은 주제도
    /// 자리 번호도 스스로 찾아오지 않고 받아만 씁니다 — 화면이 게임 상태를 직접 뒤지지
    /// 않는다는 UI_DEVELOPMENT_RULES.md의 원칙 때문입니다.
    ///
    /// 목록은 전시장과 같은 결정적 순서로 전달됩니다. UI는 최대 네 점만 보관하며,
    /// 좌우 버튼으로 이동해도 각 <see cref="PaintingReview"/>에 저장된 제출값을 되살립니다.
    /// </summary>
    public void BeginReview(
        IReadOnlyList<PaintingReview> reviews,
        string prompt,
        int initialIndex = 0)
    {
        _reviews.Clear();
        if (reviews != null)
        {
            for (int i = 0; i < reviews.Count && _reviews.Count < MaximumReviewCount; i++)
            {
                PaintingReview review = reviews[i];
                if (review != null && review.Painting != null) _reviews.Add(review);
            }
        }

        _titleLabel.text = string.IsNullOrEmpty(prompt)
            ? "아침 — 상호 평가"
            : "아침 — 상호 평가   ·   주제: " + prompt;

        _index = _reviews.Count > 0
            ? Mathf.Clamp(initialIndex, 0, _reviews.Count - 1)
            : 0;
        ShowCurrent();
    }

    private void ShowCurrent()
    {
        PaintingReview review = CurrentReview;
        if (review == null)
        {
            _progressLabel.text = "평가할 그림이 없습니다";
            _scoreSlider.SetValueWithoutNotify(DefaultScore);
            _scoreLabel.text = DefaultScore + " 점";
            _commentInput.SetTextWithoutNotify(string.Empty);
            _submitLabel.text = "평가 등록";
            _submitButton.interactable = false;
            _previousButton.interactable = false;
            _nextButton.interactable = false;
            ClearPreview();
            return;
        }

        _progressLabel.text = "그림 " + (_index + 1) + " / " + _reviews.Count;

        // 이미 점수를 낸 그림이면 낸 값을 그대로 되살립니다 — 고치러 다시 온 사람에게
        // 기본값 5를 보여 주면 "내가 몇 점 줬더라"를 화면이 지워 버립니다.
        int score = review.HasLocalReview
            ? review.LocalScore
            : DefaultScore;

        _scoreSlider.SetValueWithoutNotify(score);
        _scoreLabel.text = score + " 점";
        _commentInput.SetTextWithoutNotify(review.LocalComment);

        _submitLabel.text = review.HasLocalReview ? "평가 수정" : "평가 등록";
        _submitButton.interactable = true;
        _previousButton.interactable = _index > 0;
        _nextButton.interactable = _index + 1 < _reviews.Count;

        ShowPainting(review.Painting);
    }

    protected override void OnOpened()
    {
        base.OnOpened();

        // 점수 슬라이더와 한줄평에 마우스가 필요하다. 평소에는 좌클릭이 커서를 다시 잠근다.
        PlayerCameraController.SuppressCursorLock = true;

        // 평가 중에는 기본 공격도 아이템 사용도 상호작용도 막습니다. 버튼을 누르는
        // 좌클릭이 그대로 무기 발사로 새던 문제를 여기서 한 번에 차단합니다.
        PlayerActionGate.IsUIBlocking = true;
    }

    protected override void OnClosed()
    {
        base.OnClosed();

        PlayerCameraController.SuppressCursorLock = false;
        PlayerActionGate.IsUIBlocking = false;
        ClearPreview();
    }

    /// <summary>
    /// ESC로 점수를 내지 않고 나갑니다.
    /// </summary>
    /// <remarks>
    /// 닫기 버튼을 따로 두지 않은 것은 프리팹 구조를 건드리지 않기 위해서입니다. ESC는
    /// 이 프로젝트에서 이미 "지금 하던 것 취소"입니다(<c>DoorLock</c>의 QTE 취소).
    /// 카드가 닫히면 커서 잠금은 <see cref="OnClosed"/>가 되돌립니다.
    /// </remarks>
    private void Update()
    {
        if (!IsOpen) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            CloseRequested?.Invoke();
        }
    }

    private void OnScoreChanged(float value)
    {
        _scoreLabel.text = Mathf.RoundToInt(value) + " 점";
    }

    private void OnPreviousClicked()
    {
        if (_index <= 0) return;
        _index--;
        ShowCurrent();
    }

    private void OnNextClicked()
    {
        if (_index + 1 >= _reviews.Count) return;
        _index++;
        ShowCurrent();
    }

    private void OnSubmitClicked()
    {
        PaintingReview review = CurrentReview;
        if (review == null) return;

        // 로컬에 먼저 반영합니다. 호스트 확정을 기다리는 동안에도 자기가 낸 점수는
        // 화면에 남아 있어야 하고, 서버가 2300을 아직 처리하지 않아(안건 2 미결)
        // 확정이 영영 오지 않을 수도 있습니다.
        review.SubmitLocalReview(
            Mathf.RoundToInt(_scoreSlider.value), _commentInput.text);

        // 제출을 호스트로 보내는 것과 카드를 닫는 것은 상위 흐름의 몫입니다. 연결돼
        // 있지 않으면 로컬 점수만 남습니다 — 방 없이 도는 단독 씬에서도 이 화면은
        // 그대로 돌아가야 합니다.
        Submitted?.Invoke(review);

        // 등록한 뒤에는 아직 평가하지 않은 다음 그림으로 이동합니다. 전부 평가했다면
        // 현재 그림에 머물러 결과 페이즈가 올 때까지 수정할 수 있게 합니다.
        for (int offset = 1; offset < _reviews.Count; offset++)
        {
            int candidate = (_index + offset) % _reviews.Count;
            if (_reviews[candidate].HasLocalReview) continue;

            _index = candidate;
            ShowCurrent();
            break;
        }
    }

    // -- 그림 미리보기 ---------------------------------------------------

    /// <summary>그림의 캔버스 텍스처를 그대로 띄웁니다. 텍스처의 uv (0,0)이 정면 기준
    /// 좌하단이라(<see cref="PaintingSurface"/>) 그린 그대로 나옵니다.</summary>
    private void ShowPainting(Painting painting)
    {
        PaintingSurface surface = painting != null
            ? painting.GetComponentInChildren<PaintingSurface>(true)
            : null;

        if (surface == null || surface.Texture == null)
        {
            ClearPreview();
            return;
        }

        _paintingImage.texture = surface.Texture;
        _paintingImage.color = Color.white;

        // 캔버스는 세로가 긴 비율이라 정사각 영역에 그대로 넣으면 그림이 늘어난다.
        AspectRatioFitter fitter = _paintingImage.GetComponent<AspectRatioFitter>();
        if (fitter == null)
        {
            fitter = _paintingImage.gameObject.AddComponent<AspectRatioFitter>();
        }

        fitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
        fitter.aspectRatio = surface.Texture.width / (float)surface.Texture.height;
    }

    private void ClearPreview()
    {
        if (_paintingImage != null)
        {
            _paintingImage.texture = null;
        }
    }

    private void OnDestroy()
    {
        // 열린 채로 파괴되면 OnClosed가 안 불릴 수 있습니다. 차단이 남으면 이후 씬에서
        // 좌클릭과 E가 통째로 먹히지 않으므로 여기서도 풀어 줍니다.
        PlayerActionGate.Reset();
        PlayerCameraController.SuppressCursorLock = false;

        if (_submitButton != null)
        {
            _submitButton.onClick.RemoveListener(OnSubmitClicked);
        }

        if (_previousButton != null)
        {
            _previousButton.onClick.RemoveListener(OnPreviousClicked);
        }

        if (_nextButton != null)
        {
            _nextButton.onClick.RemoveListener(OnNextClicked);
        }

        if (_scoreSlider != null)
        {
            _scoreSlider.onValueChanged.RemoveListener(OnScoreChanged);
        }

        Submitted = null;
        CloseRequested = null;
        ClearPreview();
    }
}
