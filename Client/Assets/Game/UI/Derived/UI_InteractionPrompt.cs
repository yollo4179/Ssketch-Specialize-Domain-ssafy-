using System;
using TMPro;

/// <summary>
/// 상호작용 가능한 대상(이젤, 무기, 옮길 수 있는 그림 등) 근처에서 "E : ..." 같은
/// 안내 문구를 띄우는 상시 HUD입니다. UI_DEVELOPMENT_RULES.md 기준 Fixed 레이어는
/// 등록 후 계속 상주하며 Open 상태를 유지하므로, PlayerInteractor는 UIManager의
/// Open/Close가 아니라 이 클래스의 ShowPrompt/HidePrompt로 텍스트 표시만 매 프레임
/// 토글합니다.
/// </summary>
public sealed class UI_InteractionPrompt : UIFixed
{
    private enum eTexts
    {
        PromptText
    }

    private TextMeshProUGUI _promptText;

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
        HidePrompt();
    }

    public void ShowPrompt(string message)
    {
        if (_promptText == null || string.IsNullOrEmpty(message))
        {
            HidePrompt();
            return;
        }

        _promptText.text = message;
        _promptText.gameObject.SetActive(true);
    }

    public void HidePrompt()
    {
        if (_promptText != null)
        {
            _promptText.gameObject.SetActive(false);
        }
    }
}
