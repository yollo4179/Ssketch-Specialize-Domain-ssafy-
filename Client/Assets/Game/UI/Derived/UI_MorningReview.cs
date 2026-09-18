using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 아침 상호 평가 카드입니다. 마을 한가운데 <see cref="ReviewGallery"/>에서 상호작용한
/// 그림 한 점에 대해 0~5점과 한줄평을 받습니다.
///
/// 다른 그림을 평가하려면 카드를 닫고 그 그림 앞에서 다시 상호작용해야 합니다. 완료 판정은
/// <see cref="MorningReviewStage"/>가 관리합니다.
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
    public const int MaximumScore = 5;

    [SerializeField] private TMP_FontAsset _presentationFont;
    private enum eTexts
    {
        TitleLabel,
        ProgressLabel,
        ScoreLabel,
        AnonymityLabel,
        SubmitLabel,
        CommentCountLabel
    }

    private enum eButtons
    {
        SubmitButton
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

    private TextMeshProUGUI _titleLabel;
    private TextMeshProUGUI _progressLabel;
    private TextMeshProUGUI _scoreLabel;
    private TextMeshProUGUI _anonymityLabel;
    private TextMeshProUGUI _submitLabel;
    private TextMeshProUGUI _commentCountLabel;
    private Button _submitButton;
    private RawImage _paintingImage;
    private Slider _scoreSlider;
    private TMP_InputField _commentInput;

    private PaintingReview _review;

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

        HideLegacyNavigationButtons();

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
        _commentCountLabel = Get<TextMeshProUGUI>((int)eTexts.CommentCountLabel);
        _submitButton = Get<Button>((int)eButtons.SubmitButton);
        _paintingImage = Get<RawImage>((int)eRawImages.PaintingImage);
        _scoreSlider = Get<Slider>((int)eSliders.ScoreSlider);
        _commentInput = Get<TMP_InputField>((int)eInputFields.CommentInput);

        ValidateBindings();

        ApplyFont(_titleLabel);
        ApplyFont(_progressLabel);
        ApplyFont(_scoreLabel);
        ApplyFont(_anonymityLabel);
        ApplyFont(_submitLabel);
        ApplyFont(_commentCountLabel);
        if (_commentInput.textComponent != null)
        {
            ApplyFont(_commentInput.textComponent);
        }

        if (_commentInput.placeholder is TextMeshProUGUI placeholder)
        {
            ApplyFont(placeholder);
        }

        _titleLabel.text = "오늘의 그림";
        _anonymityLabel.text = "누가 그렸는지는 공개되지 않아요";
        _titleLabel.richText = false;
        _commentInput.richText = false;

        _scoreSlider.minValue = 0f;
        _scoreSlider.maxValue = MaximumScore;
        _scoreSlider.wholeNumbers = true;

        _submitButton.onClick.AddListener(OnSubmitClicked);
        _scoreSlider.onValueChanged.AddListener(OnScoreChanged);
        _commentInput.onValueChanged.AddListener(OnCommentChanged);
        OnCommentChanged(_commentInput.text);
    }

    private void HideLegacyNavigationButtons()
    {
        Transform panel = transform.Find("Panel");
        if (panel == null) return;

        Transform previous = panel.Find("PreviousButton");
        if (previous != null) previous.gameObject.SetActive(false);

        Transform next = panel.Find("NextButton");
        if (next != null) next.gameObject.SetActive(false);
    }

    private void ValidateBindings()
    {
        if (_titleLabel == null || _progressLabel == null || _scoreLabel == null
            || _anonymityLabel == null || _submitLabel == null || _commentCountLabel == null)
        {
            throw new InvalidOperationException("아침 평가 화면의 텍스트 바인딩에 실패했습니다.");
        }

        if (_submitButton == null)
        {
            throw new InvalidOperationException("아침 평가 화면의 제출 버튼 바인딩에 실패했습니다.");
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
    /// 전시장에서 상호작용한 그림 한 점을 띄웁니다.
    ///
    /// <paramref name="prompt"/>는 그 라운드의 주제(완전판 §2.1)입니다. 무엇을 그리라고
    /// 한 라운드였는지가 곧 평가 기준이므로 제목에 같이 띄웁니다. 이 화면은 주제도
    /// 자리 번호도 스스로 찾아오지 않고 받아만 씁니다 — 화면이 게임 상태를 직접 뒤지지
    /// 않는다는 UI_DEVELOPMENT_RULES.md의 원칙 때문입니다.
    ///
    /// </summary>
    public void BeginReview(PaintingReview review, string prompt)
    {
        _review = review != null && review.Painting != null ? review : null;

        _titleLabel.text = string.IsNullOrEmpty(prompt)
            ? "오늘의 그림"
            : prompt;

        ShowCurrent();
    }

    private void ShowCurrent()
    {
        PaintingReview review = _review;
        if (review == null)
        {
            _progressLabel.text = "평가할 그림이 없습니다";
            _scoreSlider.SetValueWithoutNotify(DefaultScore);
            _scoreLabel.text = DefaultScore + " 점";
            _commentInput.SetTextWithoutNotify(string.Empty);
            OnCommentChanged(string.Empty);
            _submitLabel.text = "평가 등록";
            _submitButton.interactable = false;
            ClearPreview();
            return;
        }

        _progressLabel.text = "이 그림 평가";

        // 이미 점수를 낸 그림이면 낸 값을 그대로 되살립니다 — 고치러 다시 온 사람에게
        // 기본값 5를 보여 주면 "내가 몇 점 줬더라"를 화면이 지워 버립니다.
        int score = review.HasLocalReview
            ? Mathf.Clamp(review.LocalScore, 0, MaximumScore)
            : DefaultScore;

        _scoreSlider.SetValueWithoutNotify(score);
        _scoreLabel.text = score + " 점";
        _commentInput.SetTextWithoutNotify(review.LocalComment);
        OnCommentChanged(_commentInput.text);

        _submitLabel.text = review.HasLocalReview ? "평가 수정" : "평가 등록";
        _submitButton.interactable = true;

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

        PlayerActionGate.IsUIBlocking = false;
        PlayerCameraController.RestoreGameplayCursor();
        ClearPreview();
    }

    /// <summary>
    /// ESC로 점수를 내지 않고 나갑니다.
    /// </summary>
    /// <remarks>
    /// develop의 ESC 닫기 동작을 유지합니다. 다른 그림으로 이동하려면 닫고 다시 접근합니다.
    /// 카드가 닫히면 커서 잠금은 <see cref="OnClosed"/>가 되돌립니다.
    /// </remarks>
    private void Update()
    {
        if (!IsOpen) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            OnEscape();
        }
    }

    public override void OnEscape()
    {
        if (!IsOpen) return;

        CloseRequested?.Invoke();
    }

    private void OnScoreChanged(float value)
    {
        _scoreLabel.text = Mathf.RoundToInt(value) + " 점";
    }

    private void ApplyFont(TMP_Text label)
    {
        UIFonts.TryApplyDefault(label);
        if (_presentationFont != null)
        {
            label.font = _presentationFont;
            label.fontSharedMaterial = _presentationFont.material;
        }
    }

    private void OnCommentChanged(string value)
    {
        _commentCountLabel.text = (value?.Length ?? 0) + " / " + _commentInput.characterLimit;
    }

    private void OnSubmitClicked()
    {
        PaintingReview review = _review;
        if (review == null) return;

        // 로컬에 먼저 반영합니다. 호스트 확정을 기다리는 동안에도 자기가 낸 점수는
        // 화면에 남아 있어야 하고, 서버가 2300을 아직 처리하지 않아(안건 2 미결)
        // 확정이 영영 오지 않을 수도 있습니다.
        review.SubmitLocalReview(
            Mathf.RoundToInt(_scoreSlider.value), _commentInput.text);

        // 제출을 호스트로 보내고 카드를 닫는 것은 상위 흐름의 몫입니다. UI는 게임 상태와
        // 네트워크를 직접 잡지 않고 선택된 그림의 평가만 알립니다.
        Submitted?.Invoke(review);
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

        // 전용 PreviewBounds 안에 가로/세로 그림을 모두 원본 비율로 맞춥니다.
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = surface.Texture.width / (float)surface.Texture.height;
    }

    private void ClearPreview()
    {
        if (_paintingImage != null)
        {
            _paintingImage.texture = null;
            _paintingImage.color = Color.clear;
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

        if (_scoreSlider != null)
        {
            _scoreSlider.onValueChanged.RemoveListener(OnScoreChanged);
        }

        if (_commentInput != null)
        {
            _commentInput.onValueChanged.RemoveListener(OnCommentChanged);
        }

        Submitted = null;
        CloseRequested = null;
        ClearPreview();
    }
}
