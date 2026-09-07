using System;
using UnityEngine;

/// <summary>
/// 시작 씬을 거치지 않고 임의의 게임 씬을 직접 실행해도 공통 앱 서비스를 구성합니다.
/// 이미 StartScene의 GameInstance가 살아 있다면 아무것도 만들지 않으므로 중복되지 않습니다.
/// </summary>
[DefaultExecutionOrder(-1100)]
[DisallowMultipleComponent]
public sealed class SceneAppBootstrap : MonoBehaviour
{
    [SerializeField] private PrefabCatalog _prefabCatalog;

    [Tooltip("StartScene의 GameInstance가 쓰는 것과 같은 ProjectConfig 에셋을 연결하세요. "
        + "서버 주소와 Vivox 자격 증명이 들어 있어 비어 있으면 서비스 조립이 실패합니다.")]
    [SerializeField] private ProjectConfig _projectConfig;

    private void Awake()
    {
        GameInstance existingInstance = FindFirstObjectByType<GameInstance>();
        if (existingInstance != null)
        {
            if (!existingInstance.IsInitialized
                && !existingInstance.HasConfiguration)
            {
                RequireDependencies();
                UIRoot runtimeUIRoot = UIRoot.CreateRuntime(
                    existingInstance.transform);
                existingInstance.Configure(
                    runtimeUIRoot, _prefabCatalog, _projectConfig);
            }

            return;
        }

        RequireDependencies();

        // 비활성 상태에서 의존성을 먼저 연결한 뒤 활성화해야
        // GameInstance.Awake가 빈 설정으로 실행되지 않습니다.
        GameObject appRoot = new GameObject("@AppRoot");
        appRoot.SetActive(false);

        UIRoot uiRoot = UIRoot.CreateRuntime(appRoot.transform);
        GameInstance gameInstance = appRoot.AddComponent<GameInstance>();
        gameInstance.Configure(uiRoot, _prefabCatalog, _projectConfig);
        appRoot.SetActive(true);
    }

    /// <summary>
    /// GameInstance를 구성하는 데 필요한 에셋이 전부 연결됐는지 확인합니다.
    /// </summary>
    /// <remarks>
    /// ProjectConfig가 빠지면 AppCompositionRoot.Build가 Vivox 자격 증명 단계에서 던지고
    /// Services가 null로 남습니다. 그러면 씬의 EntryPoint가 NullReferenceException으로
    /// 무너지는데, 원인이 여기라는 단서가 남지 않아 추적이 어렵습니다.
    /// 그래서 조립 이전에 이 자리에서 분명한 메시지로 멈춥니다.
    /// </remarks>
    private void RequireDependencies()
    {
        if (_prefabCatalog == null)
        {
            throw new InvalidOperationException(
                "SceneAppBootstrap에 PrefabCatalog가 연결되지 않았습니다.");
        }

        if (_projectConfig == null)
        {
            throw new InvalidOperationException(
                $"SceneAppBootstrap({gameObject.name})에 ProjectConfig가 연결되지 않았습니다. "
                + "StartScene의 GameInstance가 쓰는 것과 같은 에셋을 연결하세요. "
                + "연결하지 않으면 이 씬을 직접 Play할 수 없습니다.");
        }
    }
}
