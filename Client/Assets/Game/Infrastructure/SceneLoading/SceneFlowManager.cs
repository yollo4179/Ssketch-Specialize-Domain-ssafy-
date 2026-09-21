using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 일반 Unity 씬의 전환 순서와 중복 요청을 관리합니다.
/// 최종 목적지를 바로 로드하지 않고 LoadingScene을 거쳐 비동기로 로드할 수 있습니다.
/// </summary>
/// <remarks>
/// <para>기본 사용법:</para>
/// <code>
/// // MainMenu 등 전환을 요청하는 쪽
/// services.SceneFlow.Load(eSceneId.InGame);
///
/// // LoadingSceneEntryPoint의 Coroutine
/// yield return services.SceneFlow.LoadPendingSceneAsync(OnProgressChanged);
/// </code>
/// <para>주의점:</para>
/// <list type="bullet">
/// <item>최종 목적지만 Load에 전달합니다. LoadingScene을 직접 요청하면 안 됩니다.</item>
/// <item>전환 중 들어온 추가 요청은 Queue에 쌓지 않고 무시합니다.</item>
/// <item>LoadingScene이 Build Settings에 없으면 목적지 씬을 동기 방식으로 직접 로드합니다.</item>
/// <item>이 클래스는 현재 활성 씬을 추적하지 않습니다. pending은 현재 씬이 아니라 LoadingScene 다음 목적지입니다.</item>
/// <item>SceneManager를 직접 호출하면 이 클래스의 전환 상태와 일치하지 않을 수 있으므로 앱 전환은 이 클래스를 통합니다.</item>
/// <item>LoadPendingSceneAsync는 반드시 MonoBehaviour.StartCoroutine 또는 다른 Coroutine 내부에서 실행합니다.</item>
/// </list>
/// </remarks>
public sealed class SceneFlowManager
{
    // 실제 Unity Load API 호출만 담당합니다.
    private readonly ISceneLoader _sceneLoader;

    // LoadingScene 다음에 로드할 최종 목적지입니다.
    // 현재 활성 씬을 의미하지 않습니다.
    private eSceneId _pendingScene;

    // SceneId는 enum이라 기본값이 유효한 값일 수 있으므로,
    // 실제 pending 요청 존재 여부를 별도 bool로 구분합니다.
    private bool _hasPendingScene;

    /// <summary>
    /// 씬 로드 구현을 주입하여 SceneFlowManager를 생성합니다.
    /// </summary>
    /// <param name="sceneLoader">Unity 씬 로드 API를 감싼 구현입니다.</param>
    public SceneFlowManager(ISceneLoader sceneLoader)
    {
        _sceneLoader = sceneLoader
            ?? throw new ArgumentNullException(
                nameof(sceneLoader), "씬 로더가 전달되지 않았습니다.");
    }

    /// <summary>
    /// 씬 전환 요청이 시작되어 아직 최종 목적지 활성화 준비가 끝나지 않았는지 나타냅니다.
    /// </summary>
    /// <remarks>
    /// LoadingScene이 없어서 직접 로드하는 fallback에서는 Load 호출 직전에 false로 돌아갑니다.
    /// 현재 활성 씬이나 씬 로드 성공 여부를 나타내는 값은 아닙니다.
    /// </remarks>
    public bool IsTransitioning { get; private set; }

    /// <summary>
    /// LoadingScene을 거쳐 최종 목적지로 이동하는 전환을 요청합니다.
    /// </summary>
    /// <param name="targetScene">Loading이 아닌 최종 목적지 SceneId입니다.</param>
    /// <remarks>
    /// 전환 중 다시 호출하면 새 요청을 예약하지 않고 경고만 출력합니다.
    /// LoadingScene이 Build Settings에 없으면 targetScene을 즉시 직접 로드합니다.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// targetScene으로 Loading을 직접 전달한 경우 발생합니다.
    /// </exception>
    public void Load(eSceneId targetScene)
    {
        if (targetScene == eSceneId.Loading)
        {
            throw new ArgumentException(
                "LoadingScene은 중간 로딩 씬이므로 최종 목적지로 지정할 수 없습니다.",
                nameof(targetScene));
        }

        if (IsTransitioning)
        {
            LogPrinter.LogWarning(
                $"Scene transition is already running. Ignored: {targetScene}");
            return;
        }

        _pendingScene = targetScene;
        _hasPendingScene = true;
        IsTransitioning = true;

        string loadingSceneName = SceneCatalog.GetSceneName(eSceneId.Loading);
        if (!Application.CanStreamedLevelBeLoaded(loadingSceneName))
        {
            LogPrinter.LogWarning(
                "LoadingScene이 Build Settings에 없어 대상 씬을 직접 로드합니다.");
            _hasPendingScene = false;
            IsTransitioning = false;
            _sceneLoader.Load(SceneCatalog.GetSceneName(targetScene));
            return;
        }

        _sceneLoader.Load(loadingSceneName);
    }

    /// <summary>
    /// 중간 LoadingScene 없이 목적지 씬을 즉시 로드합니다.
    /// 호스트 이탈처럼 현재 화면을 계속 보여 줄 이유가 없는 복구 경로에서만 사용합니다.
    /// </summary>
    public void LoadDirect(eSceneId targetScene)
    {
        if (targetScene == eSceneId.Loading)
        {
            throw new ArgumentException(
                "LoadingScene은 직접 전환의 목적지로 지정할 수 없습니다.",
                nameof(targetScene));
        }

        if (IsTransitioning)
        {
            LogPrinter.LogWarning(
                $"Scene transition is already running. Ignored direct load: {targetScene}");
            return;
        }

        _pendingScene = default;
        _hasPendingScene = false;
        IsTransitioning = false;
        _sceneLoader.Load(SceneCatalog.GetSceneName(targetScene));
    }

    /// <summary>
    /// Load에서 저장한 최종 목적지를 비동기로 로드하고 진행률을 전달합니다.
    /// LoadingScene의 EntryPoint에서 한 번만 실행합니다.
    /// </summary>
    /// <param name="progressChanged">
    /// 0부터 1까지 정규화된 진행률을 받을 Callback입니다. null도 허용합니다.
    /// </param>
    /// <returns>Coroutine에서 실행할 IEnumerator입니다.</returns>
    /// <remarks>
    /// Unity AsyncOperation의 0.9 진행률을 사용자 표시용 1.0으로 정규화합니다.
    /// 로드 준비가 끝날 때까지 allowSceneActivation을 false로 유지하고,
    /// 상태를 정리한 뒤 true로 바꾸어 목적지 씬을 활성화합니다.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Load를 먼저 호출하지 않았거나 pending 요청이 이미 소비된 경우 발생합니다.
    /// </exception>
    public IEnumerator LoadPendingSceneAsync(Action<float> progressChanged)
    {
        if (!_hasPendingScene)
        {
            throw new InvalidOperationException(
                "로딩할 대상 씬이 지정되지 않았습니다.");
        }

        string targetSceneName = SceneCatalog.GetSceneName(_pendingScene);
        AsyncOperation operation = _sceneLoader.LoadAsync(targetSceneName);
        operation.allowSceneActivation = false;

        while (operation.progress < 0.9f)
        {
            float normalizedProgress = Mathf.Clamp01(operation.progress / 0.9f);
            progressChanged?.Invoke(normalizedProgress);
            yield return null;
        }

        progressChanged?.Invoke(1f);
        yield return null;

        _hasPendingScene = false;
        IsTransitioning = false;
        operation.allowSceneActivation = true;
    }
}
