using System;

public sealed class AppServices : IDisposable
{
    private bool _disposed;

    internal AppServices(
        UIManager ui,
        SceneFlowManager sceneFlow,
        InputManager input,
        AssetManager assets,
        PrefabFactory prefabs,
        PoolManager pools)
    {
        UI = ui ?? throw new ArgumentNullException(
            nameof(ui), "UIManager가 전달되지 않았습니다.");
        SceneFlow = sceneFlow ?? throw new ArgumentNullException(
            nameof(sceneFlow), "SceneFlowManager가 전달되지 않았습니다.");
        Input = input ?? throw new ArgumentNullException(
            nameof(input), "InputManager가 전달되지 않았습니다.");
        Assets = assets ?? throw new ArgumentNullException(
            nameof(assets), "AssetManager가 전달되지 않았습니다.");
        Prefabs = prefabs ?? throw new ArgumentNullException(
            nameof(prefabs), "PrefabFactory가 전달되지 않았습니다.");
        Pools = pools ?? throw new ArgumentNullException(
            nameof(pools), "PoolManager가 전달되지 않았습니다.");
    }

    public UIManager UI { get; }
    public SceneFlowManager SceneFlow { get; }
    public InputManager Input { get; }
    public AssetManager Assets { get; }
    public PrefabFactory Prefabs { get; }
    public PoolManager Pools { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // Instance를 먼저 제거한 뒤 원본 Asset 참조를 해제한다.
        Pools.Dispose();
        Assets.Dispose();
        UI.Clear();
    }
}
