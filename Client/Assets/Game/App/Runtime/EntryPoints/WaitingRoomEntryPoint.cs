using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// WaitingRoomScene의 방 참가자와 준비 상태 기능을 연결하는 진입점입니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class WaitingRoomEntryPoint : MonoBehaviour
{
    private Button _nextButton;
    private SceneFlowManager _sceneFlow;

    private void Start()
    {
        AppServices services = GameInstance.Instance.Services;
        _sceneFlow = services.SceneFlow;
        _nextButton = SceneNavigationButtonFactory.Create(
            services.UI.Root.FixedRoot);
        _nextButton.onClick.AddListener(OnNextRequested);
    }

    private void OnDestroy()
    {
        if (_nextButton == null)
        {
            return;
        }

        _nextButton.onClick.RemoveListener(OnNextRequested);
        Destroy(_nextButton.gameObject);
    }

    private void OnNextRequested()
    {
        _sceneFlow.Load(eSceneId.InGame);
    }
}
