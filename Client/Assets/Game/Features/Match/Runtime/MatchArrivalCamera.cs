using System;
using UnityEngine;

/// <summary>Finishes the local arrival shot before entering the server's all-player ready barrier.</summary>
[DefaultExecutionOrder(10000)]
public sealed class MatchArrivalCamera : MonoBehaviour
{
    public const float Duration = 4f;
    public static bool IsPlaying => _active != null;
    private static MatchArrivalCamera _active;
    private Camera _gameCamera, _shot;
    private IGameLoopClientService _loop;
    private Action _arrived;
    private Vector3 _startPosition;
    private Quaternion _startRotation;
    private float _startedAt;
    private bool _hasPose;
    public bool CameraArrived { get; private set; }

    public void Initialize(Camera gameCamera, IGameLoopClientService loop, Action arrived)
    {
        if (gameCamera == null || loop == null) throw new ArgumentNullException();
        _gameCamera = gameCamera;
        _loop = loop;
        _arrived = arrived;
        _active = this;
        var go = new GameObject("MatchArrivalShot");
        go.transform.SetParent(transform, false);
        _shot = go.AddComponent<Camera>();
        _shot.CopyFrom(gameCamera);
        _shot.depth = gameCamera.depth + 1;
        // The camera exists before the first rendered frame; the normal camera keeps tracking underneath.
        _shot.enabled = true;
    }

    private void LateUpdate()
    {
        if (_gameCamera == null || _shot == null || _loop == null) return;
        var state = _loop.Current;
        if (state.Status == GameLoopClientStatus.Finished)
        {
            Finish();
            return;
        }
        if (!_hasPose)
        {
            _hasPose = true;
            _startedAt = Time.unscaledTime;
            _startPosition = _gameCamera.transform.position - _gameCamera.transform.forward * 24f + Vector3.up * 15f;
            _startRotation = Quaternion.LookRotation(
                _gameCamera.transform.position + _gameCamera.transform.forward * 5f - _startPosition);
        }
        float elapsed = Time.unscaledTime - _startedAt;
        float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / Duration));
        _shot.transform.SetPositionAndRotation(
            Vector3.Lerp(_startPosition, _gameCamera.transform.position, t),
            Quaternion.Slerp(_startRotation, _gameCamera.transform.rotation, t));
        _shot.fieldOfView = _gameCamera.fieldOfView;
        if (!CameraArrived && elapsed >= Duration)
        {
            CameraArrived = true;
            var callback = _arrived;
            _arrived = null;
            callback?.Invoke();
        }
        // Arriving early never grants early control; wait for the authoritative first phase.
        if (CameraArrived && state.Status == GameLoopClientStatus.Running && state.HasStartedPhase)
            Finish();
    }
    private void Finish()
    {
        if (_shot != null) _shot.enabled = false;
        if (_active == this) _active = null;
        enabled = false;
        ReleaseCamera();
    }
    private void OnDestroy()
    {
        if (_active == this) _active = null;
        ReleaseCamera();
        _arrived = null;
    }
    private void ReleaseCamera()
    {
        if (_shot == null) return;
        var cameraObject = _shot.gameObject;
        _shot = null;
        if (Application.isPlaying) Destroy(cameraObject);
        else DestroyImmediate(cameraObject);
    }
}
