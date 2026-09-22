using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UI_InGameMenu : UIWindow
{
    public override eUILayer Layer => eUILayer.EscapeMenu;

    public event Action ResumeRequested;
    public event Action SettingsRequested;
    public event Action LeaveRequested;
    private enum Buttons { ResumeButton, SettingsButton, LeaveButton }
    private Button[] _buttons;
    private TextMeshProUGUI _status;

    protected override void OnInitialize()
    {
        Bind<Button>(typeof(Buttons));
        _buttons = new[] { GetButton(0), GetButton(1), GetButton(2) };
        _buttons[0].onClick.AddListener(() => ResumeRequested?.Invoke());
        _buttons[1].onClick.AddListener(() => SettingsRequested?.Invoke());
        _buttons[2].onClick.AddListener(() => LeaveRequested?.Invoke());
        _status = transform.Find("StatusLabel").GetComponent<TextMeshProUGUI>();
    }

    protected override void OnOpened() => _buttons[0].Select();
    public override void OnEscape() => ResumeRequested?.Invoke();
    public void SetBusy(bool busy, string message)
    {
        foreach (Button button in _buttons) button.interactable = !busy;
        _status.text = message;
    }
}
