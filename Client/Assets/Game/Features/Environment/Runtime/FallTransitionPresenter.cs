using System.Collections.Generic;
using UnityEngine;

/// <summary>Local presentation only. Movement continues to fall while input is blocked.</summary>
public sealed class FallTransitionPresenter : MonoBehaviour
{
    public const float FallSeconds = 1.6f;
    public const float RevealSeconds = .4f;
    private static FallTransitionPresenter _current;
    public static bool IsPlaying => _current != null && _current._playing;
    private CharacterMotor _motor;
    private UIManager _ui;
    private UI_FallTransition _view;
    private bool _playing, _timed, _revealing;
    private float _startedAt, _revealAt, _lastProgressAt;

    public void Initialize(CharacterMotor motor, UIManager ui)
    {
        _current = this;
        _motor = motor;
        _ui = ui;
        if (_motor != null) _motor.FallPresentationChanged += OnFallProgress;
        var root = new GameObject("UI_FallTransition", typeof(RectTransform));
        _view = root.AddComponent<UI_FallTransition>();
        _ui.RegisterAll(new List<UIBase> { _view });
        var rect = (RectTransform)root.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    public static void BeginDuelFall()
    {
        if (_current != null) _current.Begin(true);
    }

    public static void CancelDuelFall()
    {
        if (_current != null && _current._timed) _current.Cancel();
    }

    private void Begin(bool timed)
    {
        if (_playing) return;
        _playing = true;
        _timed = timed;
        _revealing = false;
        _startedAt = Time.unscaledTime;
        _lastProgressAt = _startedAt;
        _ui.Open<UI_FallTransition>();
        _view.SetFrame(0f);
    }

    private void OnFallProgress(float progress, bool returned)
    {
        if (_timed && _playing) return;
        if (!_playing) Begin(false);
        if (_revealing) return; // Prediction replay cannot restart an already completed fall.
        _lastProgressAt = Time.unscaledTime;
        _view.SetFrame(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / .85f)));
        if (returned) Reveal();
    }

    private void Reveal()
    {
        _view.SetFrame(1f);
        _revealing = true;
        _revealAt = Time.unscaledTime + .2f;
    }

    private void Update()
    {
        // Guests use a separate predictive motor, so also observe the local displayed transform.
        if (!_timed && !_revealing && _motor != null &&
            FallRecoveryZone.TryGetFallProgress(_motor.transform.position, out float progress))
            OnFallProgress(progress, false);
        if (!_playing) return;
        if (_timed && !_revealing)
        {
            float t = (Time.unscaledTime - _startedAt) / FallSeconds;
            _view.SetFrame(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .9f)));
            if (t >= 1f) Reveal();
        }
        // An authoritative correction can return the local actor without a predicted recovery tick.
        if (!_timed && !_revealing && Time.unscaledTime - _lastProgressAt > .25f)
            Reveal();
        if (!_revealing) return;
        float reveal = Mathf.Clamp01((Time.unscaledTime - _revealAt) / RevealSeconds);
        _view.SetFrame(1f, 1f - reveal);
        if (reveal >= 1f) Cancel();
    }

    private void Cancel()
    {
        _playing = false;
        _timed = false;
        _revealing = false;
        if (_view != null) _ui.Close<UI_FallTransition>();
    }

    private void OnDestroy()
    {
        if (_motor != null) _motor.FallPresentationChanged -= OnFallProgress;
        if (_current == this) _current = null;
        if (_view != null)
        {
            _ui.Unregister(_view);
            if (Application.isPlaying) Destroy(_view.gameObject);
            else DestroyImmediate(_view.gameObject);
        }
    }
}
