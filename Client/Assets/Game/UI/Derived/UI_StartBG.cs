using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_StartBG : UIWindow
{

    /*For Access Enum for children*/
    private enum eButtons
    {
        StartButton,
        SettingsButton,
        ExitButton
    }

    private enum eTexts
    {
        StartLabel,
        SettingsLabel,
        ExitLabel
    }
    /*For Access Enum for children*/



    /*For eButtons*/
    private Button _startButton;
    private Button _settingsButton;
    private Button _exitButton;
    /*For eButtons*/


    /*For Labels*/
    private TextMeshProUGUI _startLabel;
    private TextMeshProUGUI _settingsLabel;
    private TextMeshProUGUI _exitLabel;
    /*For Labels*/

    /*For Events*/
    public event Action StartRequested;
    public event Action SettingsRequested;
    public event Action ExitRequested;
    /*For Events*/
    
    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<Button>(typeof(eButtons));
        Bind<TextMeshProUGUI>(typeof(eTexts));

        _startButton = GetButton((int)eButtons.StartButton);
        _settingsButton = GetButton((int)eButtons.SettingsButton);
        _exitButton = GetButton((int)eButtons.ExitButton);
        _startLabel = Get<TextMeshProUGUI>((int)eTexts.StartLabel);
        _settingsLabel = Get<TextMeshProUGUI>((int)eTexts.SettingsLabel);
        _exitLabel = Get<TextMeshProUGUI>((int)eTexts.ExitLabel);

        ValidateConfiguration();

        UIFonts.TryApplyDefault(_startLabel);
        UIFonts.TryApplyDefault(_settingsLabel);
        UIFonts.TryApplyDefault(_exitLabel);

        _startLabel.text = "시작하기";
        _settingsLabel.text = "설정";
        _exitLabel.text = "나가기";

        _startButton.onClick.AddListener(OnStartClicked);
        _settingsButton.onClick.AddListener(OnSettingsClicked);
        _exitButton.onClick.AddListener(OnExitClicked);

    }

    private void OnDestroy()
    {
        if (_startButton != null)
        {
            _startButton.onClick.RemoveListener(OnStartClicked);
        }

        if (_settingsButton != null)
        {
            _settingsButton.onClick.RemoveListener(OnSettingsClicked);
        }

        if (_exitButton != null)
        {
            _exitButton.onClick.RemoveListener(OnExitClicked);
        }

    }

    private void ValidateConfiguration()
    {
        if (_startButton == null)
        {
            throw new InvalidOperationException("시작 버튼 바인딩에 실패했습니다.");
        }

        if (_settingsButton == null)
        {
            throw new InvalidOperationException("설정 버튼 바인딩에 실패했습니다.");
        }

        if (_exitButton == null)
        {
            throw new InvalidOperationException("나가기 버튼 바인딩에 실패했습니다.");
        }

        if (_startLabel == null)
        {
            throw new InvalidOperationException("시작 버튼 텍스트 바인딩에 실패했습니다.");
        }

        if (_settingsLabel == null)
        {
            throw new InvalidOperationException("설정 버튼 텍스트 바인딩에 실패했습니다.");
        }

        if (_exitLabel == null)
        {
            throw new InvalidOperationException("나가기 버튼 텍스트 바인딩에 실패했습니다.");
        }

    }

    private void OnStartClicked()
    {
        StartRequested?.Invoke();
    }

    private void OnSettingsClicked()
    {
        SettingsRequested?.Invoke();
    }

    private void OnExitClicked()
    {
        ExitRequested?.Invoke();
    }

}
