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
                // 결투 페이즈는 그리기 페이즈로 옮길 값이 없습니다. PhaseController 가
                // 결투장을 여는 쪽으로 따로 갈라 받습니다.
                if (IsDrawingPhase(state.Phase))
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
                // 전환이 돈다는 것은 페이즈가 이미 끝났다는 뜻입니다. PhaseEnded 를 앞서
                // 받았다면 같은 값을 다시 넣을 뿐이고, 두 변경이 한 스냅샷에 묶여 와서
                // PhaseEnded 가 따로 오지 않은 경우를 여기서 받습니다 — 그러지 않으면
                // 밤에만 떠야 하는 것들이 전환 내내 남습니다.
                _phaseController.ApplyServerPhaseEnded();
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
                GameLoopEndReason endReason =
                    state.EndReason ?? GameLoopEndReason.ServerError;
                // 호스트 퇴장은 정상적인 경기 결과가 아닙니다. RoomLeave보다 2901이 먼저
                // 도착하므로 여기서 결과 처리를 시작하면 호스트 이탈 모달보다 EndingScene
                // 전환이 앞서 버립니다. 인게임 메뉴 컨트롤러가 같은 2901을 받아 복귀를
                // 안내하며, 나머지 종료 사유는 기존 결과 처리 경로를 유지합니다.
                if (ShouldApplyLoopEndToResults(endReason))
                {
                    _phaseController.ApplyServerGameLoopEnded(
                        state.GameLoopId, state.CurrentRound, endReason);
                }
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
            GameLoopEndReason endReason =
                state.EndReason ?? GameLoopEndReason.ServerError;
            if (ShouldApplyLoopEndToResults(endReason))
            {
                _phaseController.ApplyServerGameLoopEnded(
                    state.GameLoopId, state.CurrentRound, endReason);
            }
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
            if (IsDrawingPhase(state.Phase))
                _applyDrawingPhase?.Invoke(ToDrawingSessionPhase(state.Phase));
            _phaseController.ApplyServerPhaseStarted(
                state.Phase, state.CurrentRound,
                state.DisplaySecondsRemaining, state.Revision);
            _setMovementEnabled?.Invoke(true);
        }
    }

    /// <summary>그리기 슬라이스가 아는 페이즈입니까. 결투(4)만 아닙니다.</summary>
    private static bool IsDrawingPhase(ServerGameLoopPhase phase) =>
        phase != ServerGameLoopPhase.Deathmatch;

    internal static bool ShouldApplyLoopEndToResults(GameLoopEndReason reason) =>
        reason != GameLoopEndReason.HostLeft;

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

    /// <summary>
    /// 전환 컷신을 띄웁니다. 페이즈 표현이 실제로 바뀌는 전환에서만 엽니다.
    /// </summary>
    /// <remarks>
    /// <c>Dawn → EvaluationResult</c>처럼 서버 Phase 는 바뀌는데 낮·밤·아침
    /// (<see cref="GamePhase"/>)은 그대로인 전환이 있습니다. 거기서 컷신을 열면 하늘이
    /// 아무 데도 안 가는 3.5초를 플레이어가 그냥 기다립니다.
    /// </remarks>
    private static PhaseTransitionCutscene BeginTransitionCutscene(GameLoopSnapshot state)
    {
        // 결투는 낮·밤·아침 어디에도 속하지 않습니다. 하늘을 바꿀 것이 없으니 컷신도
        // 열지 않습니다 — 열면 아무 데도 안 가는 전환을 3.5초 기다리게 됩니다.
        if (!IsDrawingPhase(state.Phase) || !IsDrawingPhase(state.NextPhase)) return null;

        GamePhase from = MatchPhaseMap.ToGamePhase(ToDrawingSessionPhase(state.Phase));
        GamePhase to = MatchPhaseMap.ToGamePhase(ToDrawingSessionPhase(state.NextPhase));

        return from == to ? null : PhaseTransitionCutscene.Play(from, to);
    }

    private async Task CompleteTransitionAsync(
        GameLoopSnapshot state, CancellationToken token)
    {
        try
        {
            // 컷신을 먼저 엽니다. 뒤따르는 정리(그림·플레이어를 집으로 보내기)가 레터박스
            // 뒤에서 일어나야 화면에서 물건이 순간이동하는 것이 덜 보입니다.
            PhaseTransitionCutscene cutscene = BeginTransitionCutscene(state);

            _phaseController.CompleteServerTransition(
                state.Phase, state.NextPhase, state.CurrentRound, state.Revision);
            if (state.Phase == ServerGameLoopPhase.Daytime &&
                state.NextPhase == ServerGameLoopPhase.Night)
                _applyDayToNightHomecoming?.Invoke();

            // 컷신이 자리를 잡을 때까지 준비를 미룹니다 — 서버는 전원이 준비될 때까지
            // 다음 페이즈를 시작하지 않으므로, 모두가 전환 장면을 함께 봅니다.
            //
            // <b>컷신이 끝날 때까지 기다리지는 않습니다.</b> 서버의 5초 타이머는 전환을
            // 시작할 때부터 도는데, 3.5초를 다 쓰면 2906 전파·준비 왕복·페이즈 경계의
            // 무거운 작업에 쓸 여유가 1.5초뿐입니다. 넘기면 서버가 기다리지 않고 전환을
            // 밀어 컷신이 잘립니다. 그래서 화면은 3.5초를 쓰되 준비는 2.6초에 보냅니다.
            if (cutscene != null) await cutscene.ReadyGate;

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
