using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class MainMenuEntryPoint : MonoBehaviour
{
    [SerializeField] private UI_StartBG _startView;

    private UIManager _uiManager;
    private SceneFlowManager _sceneFlow;
    private bool _isRegistered;

    private void Start()
    {
        if (_startView == null)
        {
            throw new InvalidOperationException(
                "MainMenuEntryPoint에 시작 화면이 연결되지 않았습니다.");
        }

        AppServices services = GameInstance.Instance.Services;
        _uiManager = services.UI;
        _sceneFlow = services.SceneFlow;
        _uiManager.RegisterAll(new List<UIBase> { _startView });
        _isRegistered = true;

        _startView.StartRequested += OnStartRequested;
        _startView.SettingsRequested += OnSettingsRequested;
        _startView.ExitRequested += OnExitRequested;

        _uiManager.Open<UI_StartBG>();
    }

    private void OnDestroy()
    {
        if (_startView == null)
        {
            return;
        }

        _startView.StartRequested -= OnStartRequested;
        _startView.SettingsRequested -= OnSettingsRequested;
        _startView.ExitRequested -= OnExitRequested;

        if (_isRegistered && _uiManager != null)
        {
            _uiManager.Unregister(_startView);
            _isRegistered = false;
        }

        Destroy(_startView.gameObject);
    }

    private void OnStartRequested()
    {
        _sceneFlow.Load(eSceneId.InGame);
    }

    private static void OnSettingsRequested()
    {
        Debug.Log("Settings UI is not implemented yet.");
    }

    private static void OnExitRequested()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
