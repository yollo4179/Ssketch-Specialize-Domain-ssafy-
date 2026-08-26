using System;
using TMPro;
using UnityEngine.UI;

public sealed class UI_Loading : UISystem
{
    private enum eSliders
    {
        ProgressSlider
    }

    private enum eTexts
    {
        ProgressLabel
    }

    private Slider _progressSlider;
    private TextMeshProUGUI _progressLabel;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<Slider>(typeof(eSliders));
        Bind<TextMeshProUGUI>(typeof(eTexts));

        _progressSlider = Get<Slider>((int)eSliders.ProgressSlider);
        _progressLabel = Get<TextMeshProUGUI>((int)eTexts.ProgressLabel);

        ValidateConfiguration();
        UIFonts.TryApplyDefault(_progressLabel);
        SetProgress(0f);
    }

    public void SetProgress(float progress)
    {
        float normalizedProgress = UnityEngine.Mathf.Clamp01(progress);
        _progressSlider.value = normalizedProgress;
        _progressLabel.text = $"{normalizedProgress * 100f:0}%";
    }

    private void ValidateConfiguration()
    {
        if (_progressSlider == null)
        {
            throw new InvalidOperationException(
                "로딩 진행률 슬라이더 바인딩에 실패했습니다.");
        }

        if (_progressLabel == null)
        {
            throw new InvalidOperationException(
                "로딩 진행률 텍스트 바인딩에 실패했습니다.");
        }
    }
}
