using System;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 앱 수명 GameLoop 상태를 현재 인게임 씬의 표현과 연결합니다. 다음 페이즈 표현은
/// PhaseStarted에서만 적용하고, Transition에서는 정리와 Ready 전송만 수행합니다.
/// </summary>
public sealed class InGamePhaseCoordinator : IDisposable
{
    private readonly IGameLoopClientService _gameLoop;
    private readonly PhaseController _phaseController;
    private readonly Action<bool> _setMovementEnabled;
    private readonly Action _applyDayToNightHomecoming;
    private readonly Action<DrawingSessionPhase> _applyDrawingPhase;
    private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
    private bool _disposed;
    private uint _handledGameLoopId;
    private uint _handledTransitionId;

    public InGamePhaseCoordinator(
        IGameLoopClientService gameLoop,
        PhaseController phaseController,
        Action<bool> setMovementEnabled,
        Action applyDayToNightHomecoming,
        Action<DrawingSessionPhase> applyDrawingPhase)
    {
        _gameLoop = gameLoop ?? throw new ArgumentNullException(nameof(gameLoop));
        _phaseController = phaseController ?? throw new ArgumentNullException(nameof(phaseController));
        _setMovementEnabled = setMovementEnabled;
        _applyDayToNightHomecoming = applyDayToNightHomecoming;
        _applyDrawingPhase = applyDrawingPhase;

        _gameLoop.Changed += OnChanged;
        Replay(_gameLoop.Current);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gameLoop.Changed -= OnChanged;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    private void OnChanged(GameLoopChange change)
    {
        if (_disposed || change == null) return;
        GameLoopSnapshot state = change.Snapshot;
        switch (change.Kind)
        {
            case GameLoopChangeKind.LoopStarted:
                _handledGameLoopId = state.GameLoopId;
                _handledTransitionId = 0;
                _phaseController.BeginServerGameLoop(
                    state.GameLoopId, state.CurrentRound, state.TotalRounds);
                break;
            case GameLoopChangeKind.RoundStarted:
                _phaseController.ApplyServerRoundStarted(
                    state.GameLoopId, state.CurrentRound, state.TotalRounds);
                break;
            case GameLoopChangeKind.PhaseStarted:
                _handledTransitionId = 0;
                _applyDrawingPhase?.Invoke(ToDrawingSessionPhase(state.Phase));
                _phaseController.ApplyServerPhaseStarted(
                    state.Phase, state.CurrentRound,
                    state.DisplaySecondsRemaining, state.Revision);
                _setMovementEnabled?.Invoke(true);
                break;
            case GameLoopChangeKind.PhaseEnded:
                _phaseController.ApplyServerPhaseEnded();
                _setMovementEnabled?.Invoke(false);
                break;
            case GameLoopChangeKind.TransitionChanged:
                _setMovementEnabled?.Invoke(false);
                StartTransition(state);
                break;
            case GameLoopChangeKind.TransitionReadyChanged:
                _phaseController.SetServerTransitionReadyCount(state.ReadyPlayerCount);
                break;
            case GameLoopChangeKind.RoundEnded:
                _phaseController.ApplyServerRoundEnded(state.CurrentRound);
                break;
            case GameLoopChangeKind.FinalScoresChanged:
                _phaseController.ApplyServerFinalScores(_gameLoop.FinalScores);
                break;
            case GameLoopChangeKind.LoopEnded:
                _setMovementEnabled?.Invoke(false);
                _phaseController.ApplyServerGameLoopEnded(
                    state.GameLoopId, state.CurrentRound,
                    state.EndReason ?? GameLoopEndReason.ServerError);
                break;
            case GameLoopChangeKind.Reset:
                _handledGameLoopId = 0;
                _handledTransitionId = 0;
                break;
        }
    }

    private void Replay(GameLoopSnapshot state)
    {
        if (state == null || state.Status == GameLoopClientStatus.Idle) return;
        _handledGameLoopId = state.GameLoopId;
        _phaseController.BeginServerGameLoop(
            state.GameLoopId, state.CurrentRound, state.TotalRounds);

        if (_gameLoop.FinalScores != null)
            _phaseController.ApplyServerFinalScores(_gameLoop.FinalScores);
        if (state.Status == GameLoopClientStatus.Finished)
        {
            _phaseController.ApplyServerGameLoopEnded(
                state.GameLoopId, state.CurrentRound,
                state.EndReason ?? GameLoopEndReason.ServerError);
            return;
        }

        if (state.Status == GameLoopClientStatus.Transition && state.TransitionId != 0)
        {
            _phaseController.ApplyServerPhaseEnded();
            _setMovementEnabled?.Invoke(false);
            StartTransition(state);
            return;
        }

        if (state.HasStartedPhase)
        {
            _applyDrawingPhase?.Invoke(ToDrawingSessionPhase(state.Phase));
            _phaseController.ApplyServerPhaseStarted(
                state.Phase, state.CurrentRound,
                state.DisplaySecondsRemaining, state.Revision);
            _setMovementEnabled?.Invoke(true);
        }
    }

    private static DrawingSessionPhase ToDrawingSessionPhase(ServerGameLoopPhase phase)
    {
        switch (phase)
        {
            case ServerGameLoopPhase.Daytime:
                return DrawingSessionPhase.Drawing;
            case ServerGameLoopPhase.Night:
                return DrawingSessionPhase.Chaos;
            case ServerGameLoopPhase.Dawn:
                return DrawingSessionPhase.Evaluation;
            case ServerGameLoopPhase.EvaluationResult:
                return DrawingSessionPhase.EvaluationResult;
            default:
                throw new ArgumentOutOfRangeException(nameof(phase), phase, null);
        }
    }

    private void StartTransition(GameLoopSnapshot state)
    {
        if (state.GameLoopId == 0 || state.TransitionId == 0 ||
            (state.TransitionStep != GameLoopTransitionStep.WaitingClients &&
             state.TransitionStep != GameLoopTransitionStep.Completed) ||
            (_handledGameLoopId == state.GameLoopId &&
             _handledTransitionId == state.TransitionId)) return;

        _handledGameLoopId = state.GameLoopId;
        _handledTransitionId = state.TransitionId;
        _ = CompleteTransitionAsync(state, _lifetime.Token);
    }

    private async Task CompleteTransitionAsync(
        GameLoopSnapshot state, CancellationToken token)
    {
        try
        {
            _phaseController.CompleteServerTransition(
                state.Phase, state.NextPhase, state.CurrentRound, state.Revision);
            if (state.Phase == ServerGameLoopPhase.Daytime &&
                state.NextPhase == ServerGameLoopPhase.Night)
                _applyDayToNightHomecoming?.Invoke();

            await _gameLoop.MarkTransitionReadyAsync(state.TransitionId, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
        }
    }
}
