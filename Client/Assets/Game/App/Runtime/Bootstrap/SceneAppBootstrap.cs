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

    private void Awake()
    {
        GameInstance existingInstance = FindFirstObjectByType<GameInstance>();
        if (existingInstance != null)
        {
            if (!existingInstance.IsInitialized
                && !existingInstance.HasConfiguration)
            {
                UIRoot runtimeUIRoot = UIRoot.CreateRuntime(
                    existingInstance.transform);
                existingInstance.Configure(runtimeUIRoot, _prefabCatalog);
            }

            return;
        }

        if (_prefabCatalog == null)
        {
            throw new InvalidOperationException(
                "SceneAppBootstrap에 PrefabCatalog가 연결되지 않았습니다.");
        }

        // 비활성 상태에서 의존성을 먼저 연결한 뒤 활성화해야
        // GameInstance.Awake가 빈 설정으로 실행되지 않습니다.
        GameObject appRoot = new GameObject("@AppRoot");
        appRoot.SetActive(false);

        UIRoot uiRoot = UIRoot.CreateRuntime(appRoot.transform);
        GameInstance gameInstance = appRoot.AddComponent<GameInstance>();
        gameInstance.Configure(uiRoot, _prefabCatalog);
        appRoot.SetActive(true);
    }
}
