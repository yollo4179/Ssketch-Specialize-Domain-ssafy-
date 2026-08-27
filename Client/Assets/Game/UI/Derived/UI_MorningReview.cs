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
/// 그림은 실제 3D 오브젝트라 전용 카메라로 <see cref="RenderTexture"/>에 찍어 보여줍니다.
/// 카메라의 far 클립을 캔버스 바로 뒤로 잘라 뒤쪽 배경(집/지형)이 안 들어오게 합니다.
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

    private const int PreviewTextureSize = 512;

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

    private Camera _previewCamera;
    private RenderTexture _previewTexture;

    /// <summary>모든 그림 평가가 끝났을 때 발생합니다. 상위 흐름(PhaseController)이
    /// 라운드 점수 확정과 화면 닫기를 처리합니다.</summary>
    public event Action ReviewCompleted;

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
    /// 즉시 <see cref="ReviewCompleted"/>를 발생시킵니다.</summary>
    public void BeginReview(IReadOnlyList<PaintingReview> paintings)
    {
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

        EnsurePreviewCamera();
        ShowCurrent();
    }

    protected override void OnOpened()
    {
        base.OnOpened();

        // 전체 화면 UI라 마우스가 필요하다. 평소에는 좌클릭이 커서를 다시 잠근다.
        PlayerCameraController.SuppressCursorLock = true;
        OfflinePlayerController.SuppressBasicAttack = true;
    }

    protected override void OnClosed()
    {
        base.OnClosed();

        PlayerCameraController.SuppressCursorLock = false;
        OfflinePlayerController.SuppressBasicAttack = false;
        ReleasePreviewCamera();
    }

    private void ShowCurrent()
    {
        PaintingReview review = _queue[_index];

        _progressLabel.text = (_index + 1) + " / " + _queue.Count;
        _scoreSlider.SetValueWithoutNotify(5f);
        _scoreLabel.text = "5 점";
        _commentInput.SetTextWithoutNotify(string.Empty);
        _submitLabel.text = _index == _queue.Count - 1 ? "평가 완료" : "다음 그림";

        FocusPreviewOn(review.Painting);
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

        _queue[_index].SubmitPlayerReview(
            Mathf.RoundToInt(_scoreSlider.value), _commentInput.text);

        _index++;
        if (_index >= _queue.Count)
        {
            ReviewCompleted?.Invoke();
            return;
        }

        ShowCurrent();
    }

    // -- 그림 미리보기 ---------------------------------------------------

    private void EnsurePreviewCamera()
    {
        if (_previewTexture == null)
        {
            _previewTexture = new RenderTexture(
                PreviewTextureSize, PreviewTextureSize, 16, RenderTextureFormat.Default)
            {
                name = "MorningReview_PaintingPreview"
            };
        }

        if (_previewCamera == null)
        {
            GameObject cameraObject = new GameObject("MorningReviewPreviewCamera");
            _previewCamera = cameraObject.AddComponent<Camera>();
            _previewCamera.orthographic = true;
            _previewCamera.orthographicSize = 0.66f;
            _previewCamera.nearClipPlane = 0.05f;
            _previewCamera.clearFlags = CameraClearFlags.SolidColor;
            _previewCamera.backgroundColor = new Color(0.13f, 0.12f, 0.16f);
            _previewCamera.targetTexture = _previewTexture;

            // 씬의 노출/블룸 같은 후처리가 미리보기까지 날려버리지 않게 끈다.
            UnityEngine.Rendering.Universal.UniversalAdditionalCameraData cameraData =
                cameraObject.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (cameraData != null)
            {
                cameraData.renderPostProcessing = false;
            }

            // 아침은 밤 조명에서 막 넘어온 직후라 그림이 어둡게 찍힌다. 평가 화면은 시간대와
            // 무관하게 그림이 보여야 하므로 전용 조명을 단다. 카메라 뒤쪽에 멀찍이 두고
            // 사거리를 넉넉히 잡아야 캔버스 전체가 고르게 밝다 — 캔버스에 바짝 붙이면
            // 역제곱 감쇠 때문에 가운데만 하얗게 타버린다.
            GameObject lightObject = new GameObject("PreviewLight");
            lightObject.transform.SetParent(cameraObject.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 0f, -2f);
            Light previewLight = lightObject.AddComponent<Light>();
            previewLight.type = LightType.Point;
            previewLight.range = 12f;
            previewLight.intensity = 2.2f;
            previewLight.color = new Color(1f, 0.98f, 0.94f);
            previewLight.shadows = LightShadows.None;
        }

        _paintingImage.texture = _previewTexture;
    }

    /// <summary>그림 정면에 카메라를 세웁니다. 위치와 크기는 실제 렌더러 경계로 계산합니다 —
    /// 그림 루트의 피벗이 캔버스 중심과 일치하지 않아(Painting.CreateFromCanvas가 프레임의
    /// 월드 위치에 루트를 놓고 자식을 재부모화하므로) 고정 오프셋을 쓰면 빗나갑니다.
    /// far 클립은 캔버스 바로 뒤에서 잘라 뒤쪽 배경(집 벽, 지형)이 안 들어오게 합니다.</summary>
    private void FocusPreviewOn(Painting painting)
    {
        if (_previewCamera == null || painting == null)
        {
            return;
        }

        Renderer[] renderers = painting.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        Transform root = painting.transform;
        float viewDistance = bounds.extents.magnitude + 0.9f;

        _previewCamera.transform.SetPositionAndRotation(
            bounds.center + root.forward * viewDistance,
            Quaternion.LookRotation(-root.forward, Vector3.up));

        // 세로를 기준으로 프레임에 맞추고 약간 여백을 준다.
        _previewCamera.orthographicSize = Mathf.Max(bounds.extents.y, 0.3f) * 1.15f;

        // 그림 자체의 두께만 남기고 그 뒤는 잘라낸다.
        _previewCamera.farClipPlane = viewDistance + bounds.extents.magnitude + 0.05f;
    }

    private void ReleasePreviewCamera()
    {
        if (_previewCamera != null)
        {
            _previewCamera.targetTexture = null;
            Destroy(_previewCamera.gameObject);
            _previewCamera = null;
        }

        if (_paintingImage != null)
        {
            _paintingImage.texture = null;
        }

        if (_previewTexture != null)
        {
            _previewTexture.Release();
            Destroy(_previewTexture);
            _previewTexture = null;
        }
    }

    private void OnDestroy()
    {
        if (_submitButton != null)
        {
            _submitButton.onClick.RemoveListener(OnSubmitClicked);
        }

        if (_scoreSlider != null)
        {
            _scoreSlider.onValueChanged.RemoveListener(OnScoreChanged);
        }

        ReviewCompleted = null;
        ReleasePreviewCamera();
    }
}
