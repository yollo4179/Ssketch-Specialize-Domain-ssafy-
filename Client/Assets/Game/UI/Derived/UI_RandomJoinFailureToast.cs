using System;
using System.Collections;
using TMPro;
using UnityEngine;

public sealed class UI_RandomJoinFailureToast : UIToast
{
    private enum eTexts
    {
        MessageLabel
    }

    private TextMeshProUGUI _messageLabel;
    private CanvasGroup _canvasGroup;
    private Coroutine _fadeCoroutine;

    public event Action DismissRequested;

    protected override void OnInitialize()
    {
        base.OnInitialize();
        Bind<TextMeshProUGUI>(typeof(eTexts));
        _messageLabel = Get<TextMeshProUGUI>((int)eTexts.MessageLabel);
        _canvasGroup = GetComponent<CanvasGroup>();
        if (_messageLabel == null || _canvasGroup == null)
            throw new InvalidOperationException(
                "랜덤 참가 실패 알림의 MessageLabel 또는 CanvasGroup 설정을 확인해 주세요.");

        UIFonts.TryApplyDefault(_messageLabel);
        _messageLabel.text = string.Empty;
        _canvasGroup.alpha = 0f;
    }

    protected override void OnOpened()
    {
        base.OnOpened();
        RestartFade();
    }

    protected override void OnClosed()
    {
        base.OnClosed();
        if (_fadeCoroutine != null)
        {
            StopCoroutine(_fadeCoroutine);
            _fadeCoroutine = null;
        }
        if (_canvasGroup != null)
            _canvasGroup.alpha = 0f;
    }

    public void SetMessage(string message)
    {
        _messageLabel.text = message ?? string.Empty;
        if (IsOpen)
            RestartFade();
    }

    private void RestartFade()
    {
        if (_fadeCoroutine != null)
            StopCoroutine(_fadeCoroutine);
        _fadeCoroutine = StartCoroutine(PlayFade());
    }

    private IEnumerator PlayFade()
    {
        yield return FadeTo(1f, 0.2f);
        yield return new WaitForSecondsRealtime(2.8f);
        yield return FadeTo(0f, 0.5f);
        _fadeCoroutine = null;
        DismissRequested?.Invoke();
    }

    private IEnumerator FadeTo(float targetAlpha, float duration)
    {
        float startAlpha = _canvasGroup.alpha;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _canvasGroup.alpha = Mathf.Lerp(
                startAlpha, targetAlpha, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        _canvasGroup.alpha = targetAlpha;
    }
}
