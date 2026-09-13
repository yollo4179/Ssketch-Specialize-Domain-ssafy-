using System;
using System.Collections;
using TMPro;
using UnityEngine;

public sealed class UI_SettingsToast : UIToast
{
    [SerializeField] private TextMeshProUGUI _messageLabel;
    [SerializeField] private CanvasGroup _canvasGroup;
    private Coroutine _routine;
    public event Action DismissRequested;

    protected override void OnInitialize()
    {
        HeritageFonts.TryApply(_messageLabel);
        _canvasGroup.alpha = 0f;
    }

    public void SetMessage(string message)
    {
        _messageLabel.text = message ?? string.Empty;
        if (IsOpen) Restart();
    }

    protected override void OnOpened() => Restart();

    protected override void OnClosed()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        if (_canvasGroup != null) _canvasGroup.alpha = 0f;
    }

    private void Restart()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(ShowRoutine());
    }

    private IEnumerator ShowRoutine()
    {
        _canvasGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(2.2f);
        _canvasGroup.alpha = 0f;
        _routine = null;
        DismissRequested?.Invoke();
    }
}
