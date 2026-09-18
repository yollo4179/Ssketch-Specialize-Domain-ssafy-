using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

public interface INightItemGrantService : IDisposable
{
    IReadOnlyDictionary<ulong, NightItemGrantedNotification> Grants { get; }
    NightItemGrantedNotification LocalGrant { get; }
    bool TryGetGrant(ulong playerId, out NightItemGrantedNotification grant);
    event Action<NightItemGrantedNotification> Granted;
    event Action Cleared;
}

/// <summary>현재 라운드의 서버 배정을 보관합니다. 생성·장착·소비는 수행하지 않습니다.</summary>
public sealed class NightItemGrantService : INightItemGrantService
{
    private readonly IGameLoopClientService _gameLoop;
    private readonly UserSessionManager _session;
    private readonly IDisposable _subscription;
    private readonly Dictionary<ulong, NightItemGrantedNotification> _grants =
        new Dictionary<ulong, NightItemGrantedNotification>();
    private bool _disposed;

    public NightItemGrantService(INetworkClient network, IGameLoopClientService gameLoop,
        UserSessionManager session)
    {
        if (network == null) throw new ArgumentNullException(nameof(network));
        _gameLoop = gameLoop ?? throw new ArgumentNullException(nameof(gameLoop));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        Grants = new ReadOnlyDictionary<ulong, NightItemGrantedNotification>(_grants);
        _subscription = network.Messages.Subscribe<NightItemGrantedNotification>(OnGranted);
        _gameLoop.Changed += OnLoopChanged;
    }

    public IReadOnlyDictionary<ulong, NightItemGrantedNotification> Grants { get; }
    public NightItemGrantedNotification LocalGrant =>
        TryGetGrant(_session.PlayerId, out var grant) ? grant : null;
    public bool TryGetGrant(ulong playerId, out NightItemGrantedNotification grant) =>
        _grants.TryGetValue(playerId, out grant);
    public event Action<NightItemGrantedNotification> Granted;
    public event Action Cleared;

    private void OnGranted(NightItemGrantedNotification message)
    {
        if (_disposed || message == null || !_gameLoop.HasState) return;
        var current = _gameLoop.Current;
        if (current.Status != GameLoopClientStatus.Running ||
            current.Phase != ServerGameLoopPhase.Night || !current.HasStartedPhase ||
            message.GameLoopId != current.GameLoopId || message.Round != current.CurrentRound ||
            message.PlayerIdentifier == 0 || message.ItemDefinitionId < 1 || message.ItemDefinitionId > 11)
            return;

        // 플레이어마다 한 번만 배정합니다. 충돌하는 재수신도 최초 확정값을 유지합니다.
        if (_grants.ContainsKey(message.PlayerIdentifier)) return;
        _grants.Add(message.PlayerIdentifier, message);
        Granted?.Invoke(message);
    }

    private void OnLoopChanged(GameLoopChange change)
    {
        if (change.Kind == GameLoopChangeKind.Reset || change.Kind == GameLoopChangeKind.LoopStarted ||
            change.Kind == GameLoopChangeKind.LoopEnded || change.Kind == GameLoopChangeKind.RoundStarted)
            Clear();
    }

    private void Clear()
    {
        if (_grants.Count == 0) return;
        _grants.Clear();
        Cleared?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _subscription.Dispose();
        _gameLoop.Changed -= OnLoopChanged;
        _grants.Clear();
        Granted = null;
        Cleared = null;
    }
}
