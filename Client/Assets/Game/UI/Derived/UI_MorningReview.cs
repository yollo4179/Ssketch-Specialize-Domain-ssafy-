using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 아침(아침) 상호 평가 화면입니다. 그 라운드의 그림을 한 점씩 <b>익명으로</b> 보여주고
/// 0~10점과 한줄평을 받습니다 (완전판 §3, 빌드 순서 밀레스톤 4).
///
/// 원작자는 절대 표시하지 않습니다 — <see cref="PaintingReview.ArtistLabel"/>을 이 화면이
/// 읽지 않는 것으로 그 규칙을 지킵니다. 자기가 그린 그림도 똑같이 평가 대상에 들어갑니다
/// (완전판이 "지금 소유한 그림"으로 정리한 부분).
///
/// 그림은 <see cref="PaintingSurface"/>가 스트로크를 다시 그려 만든 캔버스 텍스처를 그대로
/// 띄웁니다. 예전에는 3D 그림을 전용 카메라로 RenderTexture에 찍었는데, 조명·후처리·컬링에
/// 휘둘려 붓질이 미리보기에 안 잡히는 문제가 남아 있었습니다. 그림 원본이 벡터가 되면서
/// 캔버스 텍스처를 직접 보여줄 수 있게 되어 카메라 경로 자체가 필요 없어졌습니다.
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

    private TextMeshProUGUI _titleLabel;
    private TextMeshProUGUI _progressLabel;
    private TextMeshProUGUI _scoreLabel;
    private TextMeshProUGUI _anonymityLabel;
    private TextMeshProUGUI _submitLabel;
    private Button _submitButton;
    private RawImage _paintingImage;
    private Slider _scoreSlider;
    private TMP_InputField _commentInput;

    private readonly List<PaintingReview> _queue = new List<PaintingReview>();
    private int _index;


    /// <summary>모든 그림 평가가 끝났을 때 발생합니다. 상위 흐름(PhaseController)이
    /// 라운드 점수 확정과 화면 닫기를 처리합니다.</summary>
    public event Action ReviewCompleted;

    /// <summary>
    /// 점수를 호스트로 보내는 통로입니다. 연결되지 않으면 비어 있고, 그때도 화면은
    /// 로컬 점수만으로 정상 동작합니다.
    /// </summary>
    /// <remarks>
    /// 이 화면이 네트워크를 직접 잡지 않는 것은 <c>UI_DEVELOPMENT_RULES.md</c>의 원칙
    /// 때문입니다 — 화면은 게임 상태를 직접 뒤지지 않고 받아만 씁니다.
    /// </remarks>
    public event Action<PaintingReview> Submit;

    protected override void OnInitialize()
    {
        base.OnInitialize();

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
        _anonymityLabel.text = "누가 그렸는지는 공개되지 않습니다.";

        _scoreSlider.minValue = 0f;
        _scoreSlider.maxValue = 10f;
        _scoreSlider.wholeNumbers = true;

        _submitButton.onClick.AddListener(OnSubmitClicked);
        _scoreSlider.onValueChanged.AddListener(OnScoreChanged);
    }

    private void ValidateBindings()
    {
        if (_titleLabel == null || _progressLabel == null || _scoreLabel == null
            || _anonymityLabel == null || _submitLabel == null)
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

    /// <summary>평가할 그림 목록을 받아 첫 번째 그림부터 시작합니다. 그림이 하나도 없으면
    /// 즉시 <see cref="ReviewCompleted"/>를 발생시킵니다.
    ///
    /// <paramref name="prompt"/>는 그 라운드의 주제(완전판 §2.1)입니다. 무엇을 그리라고
    /// 한 라운드였는지가 곧 평가 기준이므로 제목에 같이 띄웁니다. 이 화면은 주제를
    /// 스스로 찾아오지 않고 받아만 씁니다 — 화면이 게임 상태를 직접 뒤지지 않는다는
    /// UI_DEVELOPMENT_RULES.md의 원칙 때문입니다.</summary>
    public void BeginReview(IReadOnlyList<PaintingReview> paintings, string prompt = null)
    {
        _titleLabel.text = string.IsNullOrEmpty(prompt)
            ? "아침 — 상호 평가"
            : "아침 — 상호 평가   ·   주제: " + prompt;

        _queue.Clear();
        if (paintings != null)
        {
            foreach (PaintingReview review in paintings)
            {
                // 이미 파괴된 그림은 건너뛴다(라운드 경계에서 들어올 수 있음).
                if (review != null && review.Painting != null)
                {
                    _queue.Add(review);
                }
            }
        }

        _index = 0;

        if (_queue.Count == 0)
        {
            ReviewCompleted?.Invoke();
            return;
        }

        ShowCurrent();
    }

    protected override void OnOpened()
    {
        base.OnOpened();

        // 전체 화면 UI라 마우스가 필요하다. 평소에는 좌클릭이 커서를 다시 잠근다.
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

    private void ShowCurrent()
    {
        PaintingReview review = _queue[_index];

        _progressLabel.text = (_index + 1) + " / " + _queue.Count;
        _scoreSlider.SetValueWithoutNotify(5f);
        _scoreLabel.text = "5 점";
        _commentInput.SetTextWithoutNotify(string.Empty);
        _submitLabel.text = _index == _queue.Count - 1 ? "평가 완료" : "다음 그림";

        ShowPainting(review.Painting);
    }

    private void OnScoreChanged(float value)
    {
        _scoreLabel.text = Mathf.RoundToInt(value) + " 점";
    }

    private void OnSubmitClicked()
    {
        if (_index < 0 || _index >= _queue.Count)
        {
            return;
        }

        PaintingReview review = _queue[_index];

        // 로컬에 먼저 반영합니다. 호스트 확정을 기다리는 동안에도 자기가 낸 점수는
        // 화면에 남아 있어야 하고, 서버가 2707을 아직 처리하지 않아(안건 2 미결)
        // 확정이 영영 오지 않을 수도 있습니다.
        review.SubmitLocalReview(
            Mathf.RoundToInt(_scoreSlider.value), _commentInput.text);

        // 제출을 호스트로 보냅니다. 연결돼 있지 않으면 아무 일도 하지 않습니다 —
        // 방 없이 도는 단독 씬에서도 이 화면은 그대로 돌아가야 합니다.
        Submit?.Invoke(review);

        _index++;
        if (_index >= _queue.Count)
        {
            ReviewCompleted?.Invoke();
            return;
        }

        ShowCurrent();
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

        if (_scoreSlider != null)
        {
            _scoreSlider.onValueChanged.RemoveListener(OnScoreChanged);
        }

        ReviewCompleted = null;
        Submit = null;
        ClearPreview();
    }
}
