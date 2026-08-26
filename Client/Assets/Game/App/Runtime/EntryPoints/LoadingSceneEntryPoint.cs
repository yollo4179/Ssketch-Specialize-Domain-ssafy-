using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class LoadingSceneEntryPoint : MonoBehaviour
{
    [SerializeField] private UI_Loading _loadingView;

    private UIManager _uiManager;
    private SceneFlowManager _sceneFlow;
    private bool _isRegistered;

    private void Start()
    {
        if (_loadingView == null)
        {
            throw new InvalidOperationException(
                "LoadingSceneEntryPoint에 로딩 화면이 연결되지 않았습니다.");
        }

        AppServices services = GameInstance.Instance.Services;
        _uiManager = services.UI;
        _sceneFlow = services.SceneFlow;

        _uiManager.RegisterAll(new List<UIBase> { _loadingView });
        _isRegistered = true;
        _uiManager.Open<UI_Loading>();

        StartCoroutine(LoadTargetScene());
    }

    private IEnumerator LoadTargetScene()
    {
        yield return _sceneFlow.LoadPendingSceneAsync(
            _loadingView.SetProgress);
    }

    private void OnDestroy()
    {
        if (_loadingView == null)
        {
            return;
        }

        if (_isRegistered && _uiManager != null)
        {
            _uiManager.Unregister(_loadingView);
            _isRegistered = false;
        }

        Destroy(_loadingView.gameObject);
    }
}
