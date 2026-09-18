using UnityEngine;

using System.Collections.Generic;

/// <summary>
/// 낮(점심)-밤(저녁)-아침 페이즈 타이머 (완전판 §7.3: 절대 시간 = 비율 × 기준값, 기준값은
/// 문서 자체가 TBD). 씬 시작과 동시에 돌아야 하므로 자가 초기화 싱글턴입니다.
///
/// 낮이 끝날 때 완전판 §2.1 규칙("점심이 종료될 때, 플레이어와 플레이어의 그림이 집으로
/// 이동합니다")대로 진행 중이던 그리기 세션을 강제 종료하고, 아직 집에 없는 모든 그림을
/// 자동으로 집으로 보냅니다.
///
/// 매치 골격: 기본 3라운드를 돌고 나면 <see cref="IsMatchOver"/>가 되어 타이머가 멈추고
/// 엔딩 씬으로 넘어갑니다 — 성적표는 <see cref="MatchResult"/>에 담아 전달합니다.
/// 라운드 점수 정산은 Dawn과 EvaluateResult가 모두 끝난 시점에 수행하며, 완료 그림은
/// 파괴하지 않고 비활성 보관합니다.
/// </summary>
public sealed class PhaseController : MonoBehaviour
{
    private static PhaseController _instance;

    public static PhaseController Instance
    {
        get
        {
            if (_instance == null)
            {
                GameObject go = new GameObject("PhaseController");
                _instance = go.AddComponent<PhaseController>();
            }

            return _instance;
        }
    }

    /// <summary>
    /// 이미 있는 페이즈 컨트롤러입니다. <b>없으면 만들지 않고 null을 돌려줍니다.</b>
    /// </summary>
    /// <remarks>
    /// <see cref="Instance"/>는 없으면 새로 만들고, 그 <c>Awake</c>가
    /// <see cref="MatchResult.Clear"/>를 부릅니다 — 새 매치가 지난 판의 순위를 물려받지
    /// 않게 하려는 것입니다. 그래서 <b>씬을 떠난 뒤 <see cref="Instance"/>를 건드리면
    /// 방금 만든 성적표가 지워집니다.</b> 엔딩 화면이 "결과가 없습니다"로 뜨는 원인이
    /// 그것이었습니다.
    ///
    /// 정리 경로·이벤트 핸들러·진단 HUD처럼 <b>없어도 되는 곳은 이쪽을 쓰세요.</b>
    /// 만드는 것이 의도인 곳(씬 진입 시 설정)만 <see cref="Instance"/>를 씁니다.
    /// </remarks>
    public static PhaseController Current => _instance;

    public GamePhase CurrentPhase { get; private set; } = GamePhase.Day;

    /// <summary>현재 페이즈의 전체 길이(초)입니다. <see cref="TimeRemaining"/>과 짝을
    /// 이뤄 진행률이 됩니다 - 하늘이 이 진행률로 시각을 계산합니다.</summary>
    public float CurrentPhaseDuration => DurationFor(CurrentPhase);
    public bool NetworkControlled { get; set; }

    /// <summary>서버 Transition에서 현재까지 준비 완료한 인원입니다.</summary>
    public byte ServerTransitionReadyCount { get; private set; }

    /// <summary>2900 수신 시 서버 매치의 라운드 범위를 적용합니다.</summary>
    public void BeginServerGameLoop(uint gameLoopId, byte currentRound, byte totalRounds)
    {
        if (!NetworkControlled || gameLoopId == 0 || currentRound < 1 ||
            totalRounds < currentRound) return;
        if (_serverGameLoopId != gameLoopId)
        {
            _serverGameLoopId = gameLoopId;
            _serverFinalScores = null;
            _serverGameLoopEnded = false;
            _serverCompletedRounds = 0;
            _serverEndReason = null;
            _deathmatchOpened = false;
        }
        _totalRounds = totalRounds;
        RoundNumber = currentRound;
        NetworkRoundIndex = currentRound - 1;
        _observedRounds = Mathf.Max(_observedRounds, currentRound);
        IsMatchOver = false;
        ServerTransitionReadyCount = 0;
    }

    /// <summary>2902를 반영합니다. Phase 표현은 2904가 올 때까지 바꾸지 않습니다.</summary>
    public void ApplyServerRoundStarted(
        uint gameLoopId, byte currentRound, byte totalRounds) =>
        BeginServerGameLoop(gameLoopId, currentRound, totalRounds);

    /// <summary>
    /// 2904에서만 호출하는 서버 Phase 진입점입니다. 이전 Phase 정리는 2906에서 이미
    /// 끝났으므로 여기서는 새 Phase의 표현과 진입 작업만 수행합니다.
    /// </summary>
    public void ApplyServerPhaseStarted(
        ServerGameLoopPhase phase, byte currentRound,
        float secondsRemaining, uint revision)
    {
        if (!NetworkControlled || currentRound < 1) return;

        // 결투 페이즈는 그리기 페이즈가 아닙니다. ToDrawingSessionPhase 로 넘기면
        // 대응하는 값이 없어 예외가 납니다 — 여기서 갈라 보냅니다.
        if (phase == ServerGameLoopPhase.Deathmatch)
        {
            RoundNumber = currentRound;
            OpenServerDeathmatch();
            return;
        }

        DrawingSessionPhase next = ToDrawingSessionPhase(phase);
        DrawingSessionPhase previous = _hasNetworkPhase ? _networkPhase : next;
        bool startsRound = next == DrawingSessionPhase.Drawing &&
            (!_hasNetworkPhase || previous != DrawingSessionPhase.Drawing);

        ForceFinishPaintingInteractions(next);
        _networkPhase = next;
        _hasNetworkPhase = true;
        RoundNumber = currentRound;
        NetworkRoundIndex = currentRound - 1;
        _observedRounds = Mathf.Max(_observedRounds, currentRound);
        TimeRemaining = Mathf.Max(0f, secondsRemaining);
        CurrentPhase = MatchPhaseMap.ToGamePhase(next);
        ServerTransitionReadyCount = 0;

        if (startsRound)
        {
            _prompt.Roll(MatchPhaseMap.PromptSeed(revision, RoundNumber));
            Match.ResetReady();
        }
        if (next == DrawingSessionPhase.Evaluation)
            OpenMorningReview();

        // 결과 컷신은 여기(2904)에서 엽니다. 서버가 EvaluationResult 에 들어가면서
        // 집계 결과(2301)를 먼저 보내고 그 다음에 2904 를 보내므로, 이 시점에는 점수와
        // 평이 이미 도착해 있습니다.
        //
        // 예전에는 2906 Transition 에서 열었는데, 그 전환은 서버가 전원의
        // TransitionReady 를 기다리는 중이라 <b>아직 집계조차 하지 않은 때</b>였습니다.
        // 그래서 컷신이 "집계 중..." 만 띄운 채 시작했습니다.
        if (next == DrawingSessionPhase.EvaluationResult)
            _reviewStage?.PlayResultCutscene();

        ApplyPhaseToWorld();
    }

    /// <summary>2905에서 표시 타이머를 멈춥니다. 다음 Phase는 적용하지 않습니다.</summary>
    public void ApplyServerPhaseEnded()
    {
        if (!NetworkControlled) return;
        TimeRemaining = 0f;
    }

    /// <summary>2906에 해당하는 로컬 정리를 실행합니다. 호출자는 transition별 1회를 보장합니다.</summary>
    public void CompleteServerTransition(
        ServerGameLoopPhase endingPhase, ServerGameLoopPhase nextPhase,
        byte currentRound, uint revision)
    {
        if (!NetworkControlled) return;
        if (endingPhase == ServerGameLoopPhase.Daytime &&
            nextPhase == ServerGameLoopPhase.Night)
        {
            EndDayPhase();
        }
        else if (endingPhase == ServerGameLoopPhase.Night &&
                 nextPhase == ServerGameLoopPhase.Dawn)
        {
            ForceFinishPaintingInteractions(DrawingSessionPhase.Evaluation);
            Match.LockOwnership(RoundNumber);
        }
        else if (endingPhase == ServerGameLoopPhase.Dawn &&
                 nextPhase == ServerGameLoopPhase.EvaluationResult)
        {
            // 점수 입력만 닫고 기둥과 그림은 결과 표시 동안 유지합니다.
            //
            // <b>여기서 결과 컷신을 열지 않습니다.</b> 이 전환(2906)은 서버가 전원의
            // TransitionReady 를 기다리는 중이라 아직 집계 전이고, 여기서 열면 컷신이
            // "집계 중..." 만 띄운 채 시작합니다. 여는 것은 2904 를 받는
            // <see cref="ApplyServerPhaseStarted"/> 입니다.
            _reviewStage?.EndEvaluation();
        }
        else if (endingPhase == ServerGameLoopPhase.EvaluationResult &&
                  nextPhase == ServerGameLoopPhase.Daytime)
        {
            EndMorningPhase(finishLocalMatch: false);
        }
        else
        {
            throw new System.InvalidOperationException(
                $"허용되지 않은 서버 Phase 전환입니다: {endingPhase} -> {nextPhase}");
        }
    }

    public void SetServerTransitionReadyCount(byte count) =>
        ServerTransitionReadyCount = count;

    /// <summary>2903은 정리 보정용입니다. 실제 정산은 EvaluateResult 종료에서 정확히 한 번 수행합니다.</summary>
    public void ApplyServerRoundEnded(byte endedRound)
    {
        if (!NetworkControlled || endedRound < 1) return;
        _observedRounds = Mathf.Max(_observedRounds, endedRound);
    }

    /// <summary>2901을 최종 결과와 Ending 흐름에 반영합니다.</summary>
    public void ApplyServerGameLoopEnded(
        uint gameLoopId, byte completedRounds, GameLoopEndReason reason)
    {
        if (!NetworkControlled || IsMatchOver) return;
        if (gameLoopId == 0 || gameLoopId != _serverGameLoopId)
        {
            LogPrinter.LogWarning(
                $"[Evaluation][Final] 현재 매치와 다른 GameLoopEnd를 무시합니다. " +
                $"received={gameLoopId} active={_serverGameLoopId}");
            return;
        }
        _observedRounds = Mathf.Max(_observedRounds, completedRounds);

        // 마지막 라운드는 다음 Daytime 전환 없이 2901로 끝납니다.
        if (_hasNetworkPhase && _networkPhase == DrawingSessionPhase.EvaluationResult)
            FinalizeCurrentRound();

        _serverGameLoopEnded = true;
        _serverCompletedRounds = completedRounds;
        _serverEndReason = reason;

        if (reason != GameLoopEndReason.Completed)
        {
            LogPrinter.LogWarning(
                $"[Evaluation][Final] 정상 완료가 아니므로 서버 최종 점수를 기다리지 않습니다. " +
                $"loop={gameLoopId} reason={reason}");
            MatchResult.SetRanking(
                new List<MatchResult.Entry>(), Mathf.Max(_observedRounds, 1));
            IsMatchOver = true;
            FinishPreparedMatch(null);
            return;
        }

        TryCompleteServerMatch();
    }

    /// <summary>
    /// 향후 최종 점수 패킷 핸들러가 호출할 게임 로직 진입점입니다. 패킷 이름과 ID는
    /// 이 계층에 노출하지 않으며, 2901이 오기 전에는 값만 보관합니다.
    /// </summary>
    public bool ApplyServerFinalScores(ServerFinalScoreSnapshot snapshot)
    {
        if (!NetworkControlled || IsMatchOver || snapshot == null) return false;
        if (snapshot.GameLoopId != _serverGameLoopId)
        {
            LogPrinter.LogWarning(
                $"[Evaluation][Final] 현재 매치와 다른 최종 점수를 무시합니다. " +
                $"received={snapshot.GameLoopId} active={_serverGameLoopId}");
            return false;
        }

        _serverFinalScores = snapshot;
        LogPrinter.Log(LogTag.Evaluation,
            $"[Evaluation][Final][Stored] loop={snapshot.GameLoopId} " +
            $"count={snapshot.Scores.Count}");
        TryCompleteServerMatch();
        return true;
    }

    private static DrawingSessionPhase ToDrawingSessionPhase(ServerGameLoopPhase phase)
    {
        switch (phase)
        {
            case ServerGameLoopPhase.Daytime: return DrawingSessionPhase.Drawing;
            case ServerGameLoopPhase.Night: return DrawingSessionPhase.Chaos;
            case ServerGameLoopPhase.Dawn: return DrawingSessionPhase.Evaluation;
            case ServerGameLoopPhase.EvaluationResult: return DrawingSessionPhase.EvaluationResult;
            default: throw new System.ArgumentOutOfRangeException(nameof(phase));
        }
    }

    // ---------------------------------------------------------------------
    // 호스트 권위 라운드·페이즈
    //
    // 잠정 적용 (안건 10 미결): 이 파일은 드로잉 슬라이스에 있지만 라운드·매치 전체를
    // 관장합니다. 근본 해결은 Match로 시계를 옮기고(MatchClock) 드로잉이 그것을
    // 구독하는(DrawingPhaseReactor) 분리인데, 페이즈가 지금 동작하지 않는 상태에서
    // 구조를 옮기면 구조 변경과 동작 수정을 구분할 수 없게 됩니다. 그래서 이번에는
    // 아래 두 메서드에만 변경을 모아 두었습니다 — 드로잉 담당과 동시 수정이 나도
    // 충돌 면적이 여기로 국한됩니다. 판단 규칙은 Features/Match 의 MatchPhaseMap에
    // 있어, 규칙을 바꿀 때 이 파일을 열 필요가 없습니다.
    // ---------------------------------------------------------------------

    /// <summary>
    /// 호스트 페이즈만 반영합니다. 라운드 정산은 하지 않습니다.
    /// </summary>
    /// <remarks>
    /// <c>DrawingService.StateChanged</c>가 이 형태로 부릅니다 — 그쪽은 <c>PhaseChange</c>에서
    /// <c>phase</c>만 남기고 <c>roundIndex</c>·<c>phaseEndTick</c>을 버립니다. 라운드
    /// 번호를 모르는 경로에서 정산까지 하면 <see cref="MatchDirector.CommitRound"/>가
    /// 한 칸 밀린 라운드에 점수를 붙일 수 있으므로, <b>정산은 권위 있는 값을 들고 오는
    /// 아래 경로에만</b> 맡깁니다. 두 경로는 같은 2710 트랜잭션에서 갈라져 나오므로
    /// 이쪽이 먼저 와도 화면 페이즈만 앞서 바뀔 뿐입니다.
    /// </remarks>
    public void ApplyNetworkPhase(DrawingSessionPhase phase)
    {
        if (!NetworkControlled) return;

        ForceFinishPaintingInteractions(phase);
        CurrentPhase = MatchPhaseMap.ToGamePhase(phase);
        ApplyPhaseToWorld();
    }

    /// <summary>
    /// 호스트가 확정한 페이즈·라운드를 그대로 반영합니다. 네트워크 매치에서 라운드가
    /// 넘어가고 우승자가 정해지는 <b>유일한 경로</b>입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 확장 전에는 <see cref="CurrentPhase"/>와 <see cref="IsMatchOver"/>만 갱신했고,
    /// 그래서 네트워크 매치는 <see cref="RoundNumber"/>가 영원히 1이고
    /// <see cref="MatchDirector.CommitRound"/>·<see cref="FinishMatch"/>가 한 번도 돌지
    /// 않았습니다 — 라운드가 넘어가지도, 성적표가 만들어지지도 않았습니다. 여기서
    /// 오프라인 <see cref="AdvancePhase"/>가 하던 정산을 <b>호스트가 정한 경계에서</b>
    /// 대신 실행합니다.
    /// </para>
    /// <para>
    /// 경계 판단의 기준은 <see cref="CurrentPhase"/>가 아니라 따로 들고 있는
    /// <c>_networkPhase</c>입니다. 여섯 단계가 셋으로 접히면서
    /// <c>evaluation → roundresult</c>처럼 <see cref="GamePhase"/>가 그대로인 전환이
    /// 생기고, 그 전환이 바로 라운드 정산 시점이기 때문입니다.
    /// </para>
    /// <para>
    /// 같은 페이즈가 다시 와도(재전송·재접속) 정산은 한 번만 돕니다. 두 번 하면 그
    /// 라운드 점수가 두 배가 됩니다.
    /// </para>
    /// </remarks>
    /// <param name="roundIndex">0부터 세는 호스트 라운드 번호입니다.</param>
    /// <param name="secondsRemaining">페이즈가 끝나기까지 남은 초입니다.</param>
    /// <param name="ruleRevision">주제를 넷이 같게 뽑기 위한 씨앗의 한쪽입니다.</param>
    public void ApplyNetworkPhase(
        DrawingSessionPhase phase, int roundIndex, float secondsRemaining, uint ruleRevision)
    {
        if (!NetworkControlled) return;

        DrawingSessionPhase previous = _hasNetworkPhase ? _networkPhase : phase;
        bool changed = !_hasNetworkPhase || previous != phase;
        _networkPhase = phase;
        _hasNetworkPhase = true;

        // 라운드 번호를 정산보다 먼저 확정합니다 — CommitRound가 "몇 라운드의 점수인가"를
        // 이 값으로 판단하므로, 뒤로 옮기면 한 칸 밀린 라운드에 점수가 붙습니다.
        if (roundIndex >= 0)
        {
            RoundNumber = roundIndex + 1;
            NetworkRoundIndex = roundIndex;
        }

        _observedRounds = Mathf.Max(_observedRounds, RoundNumber);

        // 남은 시간은 매번 갱신합니다. 페이즈가 그대로여도 호스트가 다시 알려 준 값이
        // 우리 로컬 카운트다운보다 정확하고, 재접속한 사람의 타이머도 여기서 맞습니다.
        if (secondsRemaining >= 0f) TimeRemaining = secondsRemaining;

        ForceFinishPaintingInteractions(phase);
        CurrentPhase = MatchPhaseMap.ToGamePhase(phase);

        if (changed) ApplyNetworkBoundary(previous, phase, ruleRevision);

        ApplyPhaseToWorld();
    }

    /// <summary>페이즈 경계에서 오프라인 모드와 같은 정산을 실행합니다.</summary>
    /// <remarks>
    /// 순서가 규칙입니다. 정산(<see cref="MatchPhaseMap.CommitsRound"/>)이 종료 판정보다
    /// 먼저여야 합니다 — 호스트가 <c>evaluation</c>에서 <c>gameresult</c>로 곧장 갈 수
    /// 있고, 그때 순서가 뒤바뀌면 마지막 라운드 점수가 성적표에 빠집니다.
    /// </remarks>
    private void ApplyNetworkBoundary(
        DrawingSessionPhase previous, DrawingSessionPhase phase, uint ruleRevision)
    {
        // 네트워크 페이즈는 로컬 AdvancePhase를 호출하지 않으므로, 이 경계에서 직접
        // 캔버스를 Painting으로 바꾸지 않으면 붓질만 끝나고 집을 오브젝트가 생기지 않습니다.
        if (MatchPhaseMap.CompletesDrawing(previous, phase)) EndDayPhase();

        // 완전판 §3: 밤이 끝난 시점의 집 소유주가 그 그림의 점수를 가져갑니다.
        if (MatchPhaseMap.LocksOwnership(previous, phase)) Match.LockOwnership(RoundNumber);

        if (MatchPhaseMap.CommitsRound(previous, phase))
        {
            FinalizeCurrentRound();
        }

        if (previous == DrawingSessionPhase.Evaluation &&
            phase == DrawingSessionPhase.EvaluationResult)
        {
            // 구형 2710 경로에는 2906/2904 처럼 나뉜 두 시점이 없고 이 경계 하나뿐입니다.
            // 그래서 입력을 닫는 것과 컷신을 여는 것을 여기서 함께 합니다.
            _reviewStage?.EndEvaluation();
            _reviewStage?.PlayResultCutscene();
        }

        if (MatchPhaseMap.StartsRound(previous, phase))
        {
            // 씨앗을 호스트 값으로 맞춰 넷이 같은 주제를 봅니다 (팀 결정 d8).
            _prompt.Roll(MatchPhaseMap.PromptSeed(ruleRevision, RoundNumber));

            // 자리표시자를 대신 준비시키지 않습니다 — 실제 참가자가 각자 보내옵니다.
            Match.ResetReady();
        }

        // 그림을 기둥에 거는 순서도 주제와 같은 씨앗을 씁니다 — 넷이 같은 자리에서
        // 같은 그림을 봐야 "북쪽 그림"이라는 말이 통합니다.
        if (MatchPhaseMap.OpensReview(phase))
        {
            OpenMorningReview();
        }

        if (phase == DrawingSessionPhase.GameResult)
        {
            IsMatchOver = true;
            FinishMatch();
        }
    }

    /// <summary>그릴 수 없는 페이즈로 넘어갔으면 진행 중이던 그리기를 강제로 끝냅니다.</summary>
    /// <summary>
    /// 밤이 끝나면 바닥에 남은 함정을 모두 걷습니다.
    /// </summary>
    /// <remarks>
    /// 함정은 밤(도둑질)에만 쓰는 물건입니다. 남겨 두면 다음 페이즈의 그림 배달 동선이나
    /// 평가 전시장까지 지뢰밭이 되고, 라운드가 넘어가며 계속 쌓입니다.
    ///
    /// 걸려 있던 효과도 함께 걷습니다 — 페이즈가 바뀌었는데 화면이 검은 채로 남거나
    /// 움직일 수 없으면 그 라운드를 통째로 놓칩니다.
    /// </remarks>
    private static void RecoverTrapsOutsideNight(DrawingSessionPhase phase)
    {
        if (phase == DrawingSessionPhase.Chaos) return;

        TrapDevice.RecoverAll();
        TrapDarknessEffect.Local?.Clear();
        PlayerActionGate.ClearMovementBind();
    }

    private static void ForceFinishPaintingInteractions(DrawingSessionPhase phase)
    {
        RecoverTrapsOutsideNight(phase);

        if (MatchPhaseMap.AllowsPainting(phase)) return;

        foreach (PaintingEasel easel in
            UnityEngine.Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            if (easel != null && easel.ParticipatesInMatch)
                easel.ForceFinishIfPainting();
        }

        foreach (PaintingTouchUp touchUp in
            UnityEngine.Object.FindObjectsByType<PaintingTouchUp>(FindObjectsSortMode.None))
        {
            touchUp.ForceFinishIfTouchingUp();
        }
    }

    /// <summary>
    /// 호스트가 알려 준 0부터 세는 라운드 번호입니다. 아직 못 받았으면 -1입니다.
    /// </summary>
    /// <remarks>
    /// 평가 확정을 반영할 때 "지금이 몇 라운드인가"의 근거입니다. 화면용
    /// <see cref="RoundNumber"/>와 값이 하나 차이나므로 따로 둡니다 — 둘을 하나로 합치면
    /// 호스트 값과 화면 값을 헷갈려 확정이 한 라운드 밀립니다.
    /// </remarks>
    public int NetworkRoundIndex { get; private set; } = -1;

    /// <summary>
    /// 호스트가 알려 준 6단계 페이즈입니다. 아직 못 받았으면 <c>Waiting</c>입니다.
    /// </summary>
    /// <remarks>
    /// 화면용 <see cref="CurrentPhase"/>는 3단계라 <c>evaluation</c>과 <c>roundresult</c>가
    /// 구분되지 않습니다. 그 둘의 경계가 바로 라운드 정산 시점이므로, 검증할 때는 이
    /// 값을 봐야 합니다.
    /// </remarks>
    public DrawingSessionPhase NetworkPhase => _networkPhase;

    /// <summary>호스트 페이즈를 한 번이라도 받았습니까. false면 아무도 발행하지 않는 것입니다.</summary>
    public bool HasNetworkPhase => _hasNetworkPhase;

    private DrawingSessionPhase _networkPhase;
    private bool _hasNetworkPhase;

    /// <summary>호스트가 실제로 돌린 라운드 수입니다. 성적표가 이 값을 씁니다 — 호스트가
    /// 5라운드를 돌렸는데 로컬 설정이 3이면 엔딩이 "3일이 지났습니다"로 거짓말합니다.</summary>
    private int _observedRounds;
    private uint _serverGameLoopId;
    private ServerFinalScoreSnapshot _serverFinalScores;

    /// <summary>결투장을 이미 열었습니까. 2904 가 재전송돼도 두 번 열지 않습니다.</summary>
    private bool _deathmatchOpened;
    private bool _serverGameLoopEnded;
    private byte _serverCompletedRounds;
    private GameLoopEndReason? _serverEndReason;
    public int RoundNumber { get; private set; } = 1;
    public float TimeRemaining { get; private set; }

    /// <summary>마지막 라운드의 아침까지 끝나면 true가 되고, 이후 타이머와 페이즈 전환이
    /// 모두 멈춥니다.</summary>
    public bool IsMatchOver { get; private set; }

    /// <summary>참가자 명단과 누적 점수입니다. 페이즈 컨트롤러가 소유해 씬과 수명을
    /// 함께합니다 — static으로 두면 플레이 모드를 다시 시작해도 점수가 남아버립니다.</summary>
    public MatchDirector Match { get; private set; } = MatchDirector.CreateOffline();

    /// <summary>
    /// 방 참가자로 만든 명단으로 갈아 끼웁니다. 라운드가 시작되기 전에만 유효합니다.
    /// </summary>
    /// <remarks>
    /// 점수가 이미 쌓인 뒤에 바꾸면 그 기록이 사라지므로, 씬 진입 시점에 한 번만
    /// 부르는 것을 전제로 합니다. 로컬 정체성도 여기서 함께 갱신해
    /// <see cref="MatchIdentity"/>와 명단이 어긋나지 않게 합니다.
    /// </remarks>
    public void BindMatch(MatchDirector match)
    {
        if (match == null) throw new System.ArgumentNullException(nameof(match));

        Match = match;

        MatchParticipant local = match.LocalParticipant;
        if (local != null) MatchIdentity.BindLocal(local.Label);
        else MatchIdentity.ResetToOffline();
    }

    public int TotalRounds => _totalRounds;

    // 이 값들은 PhaseConfig 에셋에서 주입됩니다(Configure). 에셋이 연결되지 않은 씬에서도
    // 페이즈가 돌아야 하므로 완전판 기본값을 그대로 들고 있습니다.
    private float _baseSecondsPerRatioUnit = 60f;
    private int _dayRatio = 2;
    private int _nightRatio = 3;
    private int _morningRatio = 1;
    private int _totalRounds = MatchDirector.DefaultTotalRounds;

    private MorningReviewStage _reviewStage;

    /// <summary>동점으로 끝났을 때 장외패로 가리는 결투장입니다. 동점이 아니면 만들지
    /// 않습니다.</summary>
    private DuelArenaStage _duelStage;

    private DuelArenaConfig _duelArenaConfig;

    /// <summary>결투장 무대가 쓰는 개울 숲 지형입니다. 대기방과 같은 원본입니다.</summary>
    private WillowCreekLayout _creekLayout;

    private RoundPrompt _prompt;

    /// <summary>라이벌 3명을 낮이 시작되자마자 준비 완료로 두는 프로토타입 임시 처리입니다.
    /// 아무도 조작하지 않는 자리표시자라 스스로 준비할 방법이 없고, 그러면 완전판 §2.1의
    /// "전원 준비 시 종료"를 확인할 수 없습니다. 멀티플레이가 붙으면 없어집니다.</summary>
    private const bool RivalsAutoReady = true;

    /// <summary>완전판 §2.1: 이번 라운드에 그릴 주제입니다("접두사 + 접미사"). 라운드가
    /// 바뀔 때 새로 뽑히고, 그 라운드의 낮·밤·아침 내내 같은 문장이 유지됩니다.</summary>
    public string CurrentPrompt => _prompt != null ? _prompt.Text : RoundPrompt.MissingPoolText;

    /// <summary>InGameEntryPoint가 씬에 연결된 <see cref="PhaseConfig"/>를 넘겨줍니다.
    /// null이면 위의 완전판 기본값을 그대로 씁니다 — 설정 에셋이 없는 테스트 씬에서도
    /// 페이즈 자체는 정상 동작해야 하기 때문입니다. 이미 진행 중인 페이즈의 남은 시간도
    /// 새 길이에 맞춰 다시 계산합니다(보통 씬 시작 직후 한 번만 호출됨).
    ///
    /// <paramref name="promptConfig"/>는 주제 단어 목록입니다. 이것도 없으면 주제 자리에
    /// 그 사실을 적어 두고 페이즈는 그대로 돌아갑니다.
    /// <paramref name="totalRounds"/>는 방의 MaxDay이며, 있으면 에셋 기본값보다 우선합니다.
    ///
    /// <paramref name="duelArenaConfig"/>는 동점일 때 내려가는 결투장의 수치입니다. 없으면
    /// 코드 기본값으로 세웁니다 — 설정 에셋을 연결하지 않은 씬에서도 동점 판이 결투로
    /// 이어져야 하기 때문입니다.</summary>
    public void Configure(PhaseConfig config, PromptConfig promptConfig = null,
        int? totalRounds = null, DuelArenaConfig duelArenaConfig = null,
        WillowCreekLayout creekLayout = null)
    {
        _duelArenaConfig = duelArenaConfig;
        _creekLayout = creekLayout;

        // 주제는 페이즈 설정과 별개 에셋이라 따로 받습니다. 첫 라운드 주제는 여기서
        // 뽑힙니다 — Awake 시점에는 아직 단어 목록을 받기 전입니다.
        _prompt = new RoundPrompt(promptConfig);
        _prompt.Roll();

        if (config != null)
        {
            _baseSecondsPerRatioUnit = config.BaseSecondsPerRatioUnit;
            _dayRatio = config.DayRatio;
            _nightRatio = config.NightRatio;
            _morningRatio = config.MorningRatio;
        }

        _totalRounds = totalRounds.GetValueOrDefault(
            config != null ? config.TotalRounds : MatchDirector.DefaultTotalRounds);
        if (_totalRounds < 1)
            _totalRounds = MatchDirector.DefaultTotalRounds;

        TimeRemaining = DurationFor(CurrentPhase);
    }

    private void Awake()
    {
        _instance = this;
        TimeRemaining = DurationFor(CurrentPhase);

        // 설정 에셋 없이 이 컴포넌트만 올린 테스트 씬에서도 주제 자리가 비지 않도록
        // 빈 목록으로라도 만들어 둡니다. Configure가 오면 진짜 목록으로 교체됩니다.
        _prompt = new RoundPrompt(null);

        // 첫 라운드의 낮도 준비 상태에서 시작합니다.
        Match.ResetReady(RivalsAutoReady);

        // 성적표는 씬을 건너기 위해 static입니다 — 새 매치를 시작할 때 직접 비우지 않으면
        // 지난 판의 순위와 사진이 그대로 남습니다.
        MatchResult.Clear("새 매치 시작");
    }

    private void Update()
    {
        // 결투는 매치가 끝난 뒤에 도는 판이라 아래 두 갈래(호스트 시계 / 로컬 타이머)
        // 보다 먼저 돌려야 합니다. 둘 다 IsMatchOver 에서 되돌아가므로, 뒤에 두면
        // 결투가 한 프레임도 돌지 않습니다.
        if (_duelStage != null && _duelStage.IsRunning)
        {
            _duelStage.Tick(Time.deltaTime);
            return;
        }

        if (NetworkControlled)
        {
            // 호스트가 알려 준 남은 시간을 로컬에서 이어 셉니다. 이것이 없으면 화면의
            // 페이즈 타이머가 아예 멈춰 있습니다 — 다음 PhaseChange가 올 때마다 다시
            // 맞춰지므로 오차는 누적되지 않습니다.
            //
            // 0이 되어도 페이즈를 넘기지 않습니다. 넘기는 것은 호스트의 PhaseChange
            // 뿐입니다 — 넷이 각자 넘기면 라운드가 어긋납니다.
            if (!IsMatchOver && TimeRemaining > 0f)
            {
                TimeRemaining = Mathf.Max(0f, TimeRemaining - Time.unscaledDeltaTime);
            }

            return;
        }

        if (IsMatchOver)
        {
            return;
        }

        TimeRemaining -= Time.deltaTime;
        if (TimeRemaining <= 0f)
        {
            AdvancePhase();
        }
    }

    /// <summary>완전판 §2.1의 "모든 플레이어가 준비된 상태이면 종료 가능"입니다. 로컬
    /// 플레이어의 준비 상태를 뒤집고, 그 결과 전원이 준비됐으면 낮을 그 자리에서 끝냅니다.
    ///
    /// 낮에만 의미가 있습니다 — 준비는 "그리기를 마쳤다"는 신고이기 때문입니다.
    /// 밤/아침에 부르면 아무 일도 하지 않습니다.</summary>
    public void ToggleLocalReady()
    {
        if (IsMatchOver || CurrentPhase != GamePhase.Day)
        {
            return;
        }

        MatchParticipant local = Match.FindByLabel(MatchDirector.LocalPlayerLabel);
        if (local == null)
        {
            return;
        }

        local.SetReady(!local.IsReady);

        if (Match.AllReady)
        {
            AdvancePhase();
        }
    }

    /// <summary>현재 페이즈를 즉시 끝내고 다음 페이즈로 넘어갑니다. 타이머가 0이 되면
    /// 자동 호출되고, DayNightButton도 수동 스킵으로 직접 호출합니다.</summary>
    public void AdvancePhase()
    {
        if (NetworkControlled) return;
        if (IsMatchOver)
        {
            return;
        }

        switch (CurrentPhase)
        {
            case GamePhase.Day:
                EndDayPhase();
                break;
            case GamePhase.Night:
                EndNightPhase();
                break;
            default:
                EndMorningPhase();
                break;
        }

        if (IsMatchOver)
        {
            // 마지막 아침이 끝났다 — 페이즈를 더 넘기지 않고 결과 화면으로 굳힌다.
            TimeRemaining = 0f;
            return;
        }

        GamePhase previousPhase = CurrentPhase;
        CurrentPhase = Next(CurrentPhase);

        // 오프라인은 기다려 줄 서버가 없으므로 페이즈를 먼저 넘기고 컷신을 띄웁니다.
        // 하늘은 컷신이 직접 몰기 때문에(DayNightController.SweepTo) 새 페이즈의 시각으로
        // 튀지 않고 노을을 지나갑니다.
        PhaseTransitionCutscene.Play(previousPhase, CurrentPhase);

        if (CurrentPhase == GamePhase.Day)
        {
            RoundNumber++;

            // 완전판 §2.1: 주제는 라운드마다 새로 정해집니다.
            _prompt.Roll();

            // 준비 상태도 라운드마다 초기화합니다 — 지난 낮에 누른 준비가 남아 있으면
            // 새 라운드가 시작하자마자 끝나 버립니다.
            Match.ResetReady(RivalsAutoReady);
        }

        TimeRemaining = DurationFor(CurrentPhase);
        ApplyPhaseToWorld();
    }

    private static GamePhase Next(GamePhase phase)
    {
        if (phase == GamePhase.Day) return GamePhase.Night;
        if (phase == GamePhase.Night) return GamePhase.Morning;
        return GamePhase.Day;
    }

    public string PeekNextPhaseLabel()
    {
        if (IsMatchOver)
        {
            return "종료됨";
        }

        if (CurrentPhase == GamePhase.Morning && RoundNumber >= _totalRounds)
        {
            return "최종 결과";
        }

        switch (Next(CurrentPhase))
        {
            case GamePhase.Day: return "낮";
            case GamePhase.Night: return "밤";
            default: return "아침";
        }
    }

    private float DurationFor(GamePhase phase)
    {
        int ratio = phase == GamePhase.Day ? _dayRatio
            : phase == GamePhase.Night ? _nightRatio
            : _morningRatio;
        return ratio * _baseSecondsPerRatioUnit;
    }

    private void EndDayPhase()
    {
        foreach (PaintingEasel easel in
            UnityEngine.Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            if (easel != null && easel.ParticipatesInMatch)
                easel.ForceFinishIfPainting();
        }

        // 완전판 §6: '제출' 개념이 없고 백지 캔버스도 평가 대상이다. 각 클라이언트가
        // 모든 참가자의 완성본 오브젝트를 만들어야 이후 같은 Object Entity에 연결해
        // 운반 모습을 함께 볼 수 있다. 이는 편집 권한을 주는 동작이 아니라 이미 끝난
        // 캔버스를 화면 오브젝트로 바꾸는 동작이다.
        EnsureParticipantPaintings();

        // 아직 다른 플레이어가 없어 라이벌 3명은 그림을 그리지 않는다. 매 라운드 루프를
        // 끝까지 돌려보려면 훔칠 대상이 계속 있어야 하므로, 이 시점에 없는 만큼 채운다.
        // Rival paintings are no longer synthesized; participants draw their own.

        foreach (Painting painting in
            UnityEngine.Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            if (painting == null || painting.IsArchived ||
                painting.RoundNumber != RoundNumber) continue;
            House house = House.FindByOwner(painting.OwnerLabel);
            if (house == null || painting.CurrentHouse == house)
            {
                continue;
            }

            house.ReceivePainting(painting);
        }
    }

    /// <summary>
    /// 각 참가자의 이번 라운드 캔버스를 완성 그림으로 한 번씩 만듭니다.
    /// </summary>
    private void EnsureParticipantPaintings()
    {
        HashSet<string> completedOwners = new HashSet<string>();
        foreach (Painting painting in
            UnityEngine.Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            // 이미 이번 경계가 처리됐다면 멱등으로 빠집니다. RoundNumber가 0인 그림은
            // 출처를 증명할 수 없는 고아/연습 그림일 수 있으므로 정상 작품의 생성을
            // 막는 근거로 사용하지 않습니다.
            if (painting != null && !painting.IsArchived &&
                painting.RoundNumber == RoundNumber &&
                Match.FindByLabel(painting.OwnerLabel) != null)
                completedOwners.Add(painting.OwnerLabel);
        }

        foreach (PaintingEasel easel in
            UnityEngine.Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            if (easel == null || !easel.ParticipatesInMatch ||
                Match.FindByLabel(easel.OwnerLabel) == null ||
                completedOwners.Contains(easel.OwnerLabel))
            {
                continue;
            }

            Painting created = easel.ProducePainting();
            if (created != null)
            {
                created.AssignRound(RoundNumber);
                completedOwners.Add(easel.OwnerLabel);
            }
        }
    }

    /// <summary>완전판 §3: 밤이 끝난 시점의 집 소유주가 그 그림의 점수를 가져갑니다.
    /// 여기서는 귀속만 확정하고, 실제 점수는 아침 상호 평가가 끝난 뒤 합산됩니다.</summary>
    private void EndNightPhase()
    {
        Match.LockOwnership(RoundNumber);

        // 오프라인에는 호스트가 준 ruleRevision이 없습니다. 자리 순열은 라운드 번호만으로
        // 정합니다 — 혼자 도는 씬이라 남과 맞출 상대가 없습니다.
        OpenMorningReview();
    }

    /// <summary>라운드 정산 뒤 그림 오브젝트와 평가 정보를 파괴하지 않고 숨겨 보관합니다.</summary>
    private void EndMorningPhase(bool finishLocalMatch = true)
    {
        FinalizeCurrentRound();
        DismissEvaluationGallery();

        if (finishLocalMatch && RoundNumber >= _totalRounds)
        {
            IsMatchOver = true;
            FinishMatch();
        }
    }

    /// <summary>한 라운드의 점수 확정과 그림 보관을 멱등으로 처리합니다.</summary>
    private void FinalizeCurrentRound()
    {
        int completedRound = Match.CurrentPaintingRoundNumber;
        if (completedRound < 1) completedRound = RoundNumber;
        if (Match.FindArchivedRound(completedRound) != null) return;

        CloseMorningReview();
        Match.CommitRound();
        MatchResultBuilder.CaptureRoundBest(Match);
        Match.ArchiveCurrentRound(completedRound);
    }

    /// <summary>
    /// 성적표를 굳히고 엔딩 씬으로 넘깁니다. 성적표는 <see cref="MatchResult"/>에 정적으로
    /// 담아 두는데, 씬을 넘어가면 인게임 오브젝트가 전부 파괴되기 때문입니다.
    /// </summary>
    private void TryCompleteServerMatch()
    {
        if (!_serverGameLoopEnded || _serverEndReason != GameLoopEndReason.Completed) return;
        if (_serverFinalScores == null)
        {
            LogPrinter.LogWarning(
                $"[Evaluation][Final] GameLoopEnd 이후 서버 최종 점수를 기다립니다. " +
                $"loop={_serverGameLoopId}");
            return;
        }

        int totalRounds = Mathf.Max(_serverCompletedRounds, (byte)1);
        if (!MatchResultBuilder.BuildRankingFromServer(
                Match, _serverFinalScores, totalRounds))
        {
            LogPrinter.LogError(
                $"[Evaluation][Final] 서버 최종 점수로 성적표를 만들지 못했습니다. " +
                $"loop={_serverGameLoopId}");
            return;
        }

        IsMatchOver = true;
        FinishPreparedMatch(ResolveServerTopTied());
    }

    private List<MatchParticipant> ResolveServerTopTied()
    {
        var tied = new List<MatchParticipant>();
        int count = Mathf.Min(MatchResult.TiedAtTopCount, MatchResult.Ranking.Count);
        for (int i = 0; i < count; i++)
        {
            MatchParticipant participant = Match.FindByPlayerIdentifier(
                MatchResult.Ranking[i].PlayerIdentifier);
            if (participant != null) tied.Add(participant);
        }
        return tied;
    }

    private void FinishMatch()
    {
        TimeRemaining = 0f;

        // 라운드 수는 호스트가 정합니다 (팀 결정 d7: 지금은 3라운드지만 나중에 선택 UI가
        // 붙어도 이 코드는 그대로여야 합니다). 로컬 설정값을 쓰면 호스트가 5라운드를
        // 돌렸는데 엔딩이 "3일이 지났습니다"로 거짓말합니다.
        MatchResultBuilder.BuildRanking(
            Match, NetworkControlled ? Mathf.Max(_observedRounds, 1) : _totalRounds);

        // 그리는 중이었다면 캔버스를 정리해 두고 넘어갑니다.
        FinishPreparedMatch(Match.TopTied());
    }

    private void FinishPreparedMatch(IReadOnlyList<MatchParticipant> topTied)
    {
        TimeRemaining = 0f;

        foreach (PaintingEasel easel in
            UnityEngine.Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            if (easel != null && easel.ParticipatesInMatch)
                easel.ForceFinishIfPainting();
        }

        // 최상위가 동점이면 엔딩으로 가지 않고 결투장으로 내려갑니다 (팀 결정 d6:
        // 동점은 데스매치로). 결투를 시작했으면 엔딩은 승부가 난 뒤에 열립니다 —
        // 여기서 씬을 넘기면 방금 내려보낸 사람들이 그대로 사라집니다.
        //
        // <b>서버가 확정한 판은 제외합니다.</b> 그쪽에서 결투는 서버가 여는
        // 데스매치 페이즈(2904 Phase=4)로만 시작하고, 여기까지 왔다는 것은 이미
        // 승부가 나고 2302(Status=3)로 등수까지 확정됐다는 뜻입니다.
        //
        // <see cref="MatchResult.RequiresDeathmatch"/>는 "동점이었다"는 <b>사실</b>이라
        // 결투가 끝나도 참으로 남습니다. 그것을 "아직 결투를 해야 한다"로 읽어
        // 확정된 판을 결투장으로 다시 내려보냈고, 2303 이 한 번 더 나가 서버가
        // "종료 후 재제출"로 거절했습니다.
        if (!MatchResult.IsServerConfirmed &&
            MatchResult.RequiresDeathmatch && TryStartDeathmatch(topTied)) return;

        GoToEnding();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>
    /// <b>개발 전용.</b> 점수와 상관없이 지금 명단 그대로 결투를 시작합니다.
    /// </summary>
    /// <remarks>
    /// 정식 진입로는 "최종 점수 동점"뿐이라, 결투장을 눈으로 확인하려면 넷이서 같은
    /// 점수로 3라운드를 끝내야 합니다. 그 조건을 만들기가 사실상 불가능해서 개발 빌드에만
    /// 문을 하나 둡니다 — <see cref="HostAuthorityPlaytestRunner"/>의 버튼이 부릅니다.
    /// </remarks>
    public bool ForceStartDeathmatchForTesting() =>
        TryStartDeathmatch(Match != null ? Match.Participants : null);

    /// <summary>
    /// <b>개발 전용.</b> 이미 확정된 현재 라운드 평가 목록을 읽어 카드만 엽니다.
    /// 그림·평가 목록·전시장을 만들거나 배치를 바꾸지 않습니다.
    /// </summary>
    public bool ForceOpenEvaluationForTesting()
    {
        if (!CanOpenEvaluationForTesting) return false;
        if (Match == null) return false;
        if (Match.CurrentRoundPaintings.Count == 0) return false;

        if (!EnsureMorningReviewStage()) return false;

        return _reviewStage.OpenCardForTesting(
            Match.CurrentRoundPaintings,
            CurrentPrompt);
    }

    /// <summary>
    /// <b>기존 플레이테스트 러너 전용.</b> 러너가 만든 가짜 그림을 정식 평가 전시에
    /// 태웁니다. F3 경로에서는 호출하지 않습니다.
    /// </summary>
    public bool ForceBuildEvaluationForPlaytestRunner()
    {
        if (Match == null) return false;

        Match.LockOwnership(RoundNumber);
        if (Match.CurrentRoundPaintings.Count == 0) return false;

        OpenMorningReview();
        return true;
    }

    /// <summary><b>개발 전용.</b> F3 평가 토글이 현재 상태를 확인합니다.</summary>
    public bool IsEvaluationOpenForTesting => _reviewStage != null && _reviewStage.IsCardOpen;

    /// <summary>
    /// <b>개발 전용.</b> F3으로 평가 카드를 열 수 있는 Dawn 페이즈인지 확인합니다.
    /// 네트워크에서는 EvaluationResult도 화면상 Morning이므로 호스트 세부 페이즈를
    /// 기준으로 구분합니다.
    /// </summary>
    public bool CanOpenEvaluationForTesting =>
        !IsMatchOver &&
        (NetworkControlled
            ? _hasNetworkPhase && _networkPhase == DrawingSessionPhase.Evaluation
            : CurrentPhase == GamePhase.Morning);

    /// <summary><b>개발 전용.</b> 전시는 유지하고 평가 카드만 닫습니다.</summary>
    public void ForceCloseEvaluationForTesting() => _reviewStage?.CloseCardForTesting();

    /// <summary><b>개발 전용.</b> 평가 입력을 닫고 결과 컷신을 시작합니다.</summary>
    /// <remarks>
    /// 정식 경로는 입력을 닫는 시점(2906)과 컷신을 여는 시점(2904)이 나뉘어 있지만,
    /// 여기서는 눌러서 바로 보는 것이 목적이라 둘을 이어서 부릅니다.
    /// </remarks>
    public void ForceEndEvaluationForTesting()
    {
        _reviewStage?.EndEvaluation();
        _reviewStage?.PlayResultCutscene();
    }
#endif

    /// <summary>
    /// 동점자들을 결투장으로 내려보냅니다. 내려보내지 못하면 false 이고, 부르는 쪽은
    /// 평소대로 엔딩으로 갑니다 — 엔딩이 동점 사실만 알리는 이전 동작입니다.
    /// </summary>
    private bool TryStartDeathmatch(IReadOnlyList<MatchParticipant> fighters)
    {
        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        if (services == null)
        {
            // 페이즈 로직만 돌리는 단독 테스트 씬입니다. 결투장을 세울 수 없습니다.
            return false;
        }

        if (_duelStage == null)
        {
            _duelStage = new DuelArenaStage(_duelArenaConfig, _creekLayout);
            _duelStage.Settled += OnDeathmatchSettled;
        }

        return _duelStage.TryOpen(fighters);
    }

    /// <summary>
    /// 서버가 데스매치 페이즈(2904 Phase=4)를 열었습니다. 동점자들을 결투장으로
    /// 내려보냅니다.
    /// </summary>
    /// <remarks>
    /// 싸울 사람은 <b>서버가 고정한 명단</b>(2302 의 DeathmatchPlayers)으로 정합니다.
    /// 클라이언트가 점수를 다시 비교해 뽑으면, 집계가 한 곳이라도 어긋난 순간 서버가
    /// 기다리는 사람과 우리가 내려보낸 사람이 달라집니다 — 그러면 제출한 2303 이
    /// 명단 불일치로 거절되고 판은 그대로 멈춥니다.
    /// </remarks>
    private void OpenServerDeathmatch()
    {
        if (_deathmatchOpened) return;

        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        IReadOnlyList<ulong> roster = services != null && services.GameLoop != null
            ? services.GameLoop.DeathmatchPlayers
            : null;
        if (roster == null || roster.Count < 2)
        {
            LogPrinter.LogError(
                "[Deathmatch] 서버가 결투 페이즈를 열었는데 참가자 명단이 없습니다. "
                + "2302(Status=1)를 놓쳤을 수 있습니다. 결투장을 열지 못합니다.");
            return;
        }

        var fighters = new List<MatchParticipant>(roster.Count);
        for (int i = 0; i < roster.Count; i++)
        {
            MatchParticipant participant = Match.FindByPlayerIdentifier(roster[i]);
            if (participant == null)
            {
                LogPrinter.LogError(
                    $"[Deathmatch] 명단의 playerId={roster[i]} 가 참가자 목록에 없습니다.");
                return;
            }
            fighters.Add(participant);
        }

        _deathmatchOpened = true;
        LogPrinter.Log(LogTag.Match, $"[Deathmatch] 서버 지시로 결투 시작 — {fighters.Count}명");
        if (!TryStartDeathmatch(fighters))
        {
            // 결투장을 못 세우면 서버는 영원히 2303 을 기다립니다. 세우지 못한 것을
            // 조용히 넘기지 않습니다.
            LogPrinter.LogError("[Deathmatch] 결투장을 세우지 못했습니다. 판이 멈춥니다.");
            _deathmatchOpened = false;
        }
    }

    /// <summary>
    /// 결투 결과를 서버에 제출합니다(2303). <b>현재 호스트만 보냅니다.</b>
    /// </summary>
    /// <remarks>
    /// 순서는 <b>1위부터 최하위까지 전원</b>입니다. 우승자를 맨 앞에 두고, 나머지는
    /// 탈락의 역순으로 놓습니다 — 마지막에 떨어진 사람이 2위입니다.
    ///
    /// 서버는 시작할 때 고정한 명단과 <b>완전히 일치</b>할 것을 요구합니다. 하나라도
    /// 빠지거나 겹치면 거절하고, 거절은 판을 멈춘 채로 둡니다.
    /// </remarks>
    private void SubmitDeathmatchResult(DuelArenaBout.Fighter winner)
    {
        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        if (services == null || services.GameLoop == null) return;

        HostAuthorityWorldBridge bridge =
            UnityEngine.Object.FindFirstObjectByType<HostAuthorityWorldBridge>();
        if (bridge == null || !bridge.IsLocalAuthorityHost)
        {
            // 게스트는 보내지 않습니다. 서버가 호스트 것만 받습니다.
            return;
        }

        IReadOnlyList<ulong> roster = services.GameLoop.DeathmatchPlayers;
        if (roster == null || roster.Count < 2) return;

        var order = new List<ulong>(roster.Count);
        var seen = new HashSet<ulong>();

        ulong winnerIdentifier = IdentifierOf(winner != null ? winner.Label : null);
        if (winnerIdentifier != 0 && seen.Add(winnerIdentifier)) order.Add(winnerIdentifier);

        if (_duelStage != null)
        {
            IReadOnlyList<DuelArenaBout.Fighter> eliminated = _duelStage.EliminationOrder;
            for (int i = eliminated.Count - 1; i >= 0; i--)
            {
                ulong identifier = IdentifierOf(eliminated[i].Label);
                if (identifier != 0 && seen.Add(identifier)) order.Add(identifier);
            }
        }

        // 결투 도중 나간 사람처럼 순서를 모르는 참가자는 뒤에 붙입니다. 서버는 이탈자를
        // 포함해 명단 전원을 요구하므로, 빼면 통째로 거절됩니다.
        for (int i = 0; i < roster.Count; i++)
            if (seen.Add(roster[i])) order.Add(roster[i]);

        LogPrinter.Log(LogTag.Match,
            $"[Deathmatch] 2303 제출 — {string.Join(", ", order)}");
        _ = services.GameLoop.SubmitDeathmatchResultAsync(order);
    }

    private ulong IdentifierOf(string label)
    {
        if (string.IsNullOrEmpty(label) || Match == null) return 0;
        MatchParticipant participant = Match.FindByLabel(label);
        return participant != null ? participant.PlayerIdentifier : 0UL;
    }

    /// <summary>결투가 끝났습니다. 우승자를 성적표에 싣고 엔딩을 엽니다.</summary>
    /// <remarks>
    /// <b>여기서 정한 승패가 유효한 것은 오프라인 매치뿐입니다.</b> 서버가 붙은 판에서는
    /// 호스트가 2303으로 순서를 제출하고 서버가 2302(Status=3)로 등수를 확정합니다 —
    /// <see cref="MatchResult.SetDeathmatchOutcome"/>가 그 판을 알아보고 무시합니다.
    /// 2303 송신은 아직 구현돼 있지 않습니다.
    /// </remarks>
    private void OnDeathmatchSettled(DuelArenaBout.Fighter winner)
    {
        if (NetworkControlled)
        {
            // 서버 판에서는 여기서 엔딩으로 가지 않습니다. 2303 을 제출하면 서버가
            // 2302(Status=3)로 등수를 확정하고 2901 로 판을 닫습니다. 그 흐름이
            // TryCompleteServerMatch 를 거쳐 엔딩을 엽니다 — 먼저 넘어가면 아직
            // 확정되지 않은 순위로 우승자를 발표하게 됩니다.
            SubmitDeathmatchResult(winner);
            return;
        }

        MatchResult.SetDeathmatchOutcome(winner != null ? winner.Label : null,
            _duelStage != null ? _duelStage.LastDefeatedLabel : null);

        GoToEnding();
    }

    private void GoToEnding()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        GameInstance.Instance.Services.SceneFlow.Load(eSceneId.Ending);
    }

    // ---------------------------------------------------------------------
    // 아침 상호 평가 화면 (밀레스톤 4)
    // ---------------------------------------------------------------------

    /// <summary>아침이 시작될 때 마을 한가운데 평가 전시장을 세웁니다. 그림을 거는 일과
    /// 평가 카드를 여닫는 일은 <see cref="MorningReviewStage"/>가 합니다 — 여기는 언제
    /// 시작하고 언제 치우는지만 압니다.</summary>
    private void OpenMorningReview()
    {
        if (!EnsureMorningReviewStage()) return;

        EnsureEvaluationGallery();

        _reviewStage.Open(
            Match.CurrentRoundPaintings, CurrentPrompt, RoundNumber);
    }

    /// <summary>
    /// 아침이 끝났으니 전시와 전시장을 함께 치웁니다. 낮과 밤 동안 광장에 서 있을 이유가
    /// 없습니다.
    ///
    /// <b>정산(<see cref="FinalizeCurrentRound"/>)보다 먼저 부르면 안 됩니다.</b> 그 안의
    /// CommitRound·CaptureRoundBest 가 걸린 그림을 아직 읽고 있습니다.
    ///
    /// <b><see cref="FinalizeCurrentRound"/> 안에 두지 않는 이유</b> — 그 메서드는 세 곳에서
    /// 불리고(2901 보정, 네트워크 페이즈 반영, 아침 종료) 맨 앞에 "이미 보관한 라운드면
    /// 반환"하는 멱등 가드가 있습니다. 네트워크 흐름에서는 페이즈 반영 때 한 번 돌고 아침
    /// 종료 때는 가드에 걸려 되돌아오므로, 안에 두면 <b>정리가 어느 호출에서 도는지가
    /// 흐름마다 달라집니다.</b> 걷는 시점은 "아침이 끝났다" 하나여야 합니다.
    /// </summary>
    private void DismissEvaluationGallery() => EvaluationGalleryBootstrap.Dismiss();

    /// <summary>
    /// 평가 전시장을 세웁니다. <b>세우기 전에 그 자리를 비웁니다.</b>
    ///
    /// 전시장은 상설물이 아니라 아침에만 섭니다. 그래서 전시 벽이 생기는 순간 그 자리에
    /// 서 있던 사람이 벽에 갇힐 수 있는데, 상설로 두었던 이유가 바로 그것이었습니다.
    /// 비우는 일을 먼저 해서 대신합니다.
    ///
    /// 이 자리에 둔 이유는 <see cref="OpenMorningReview"/>가 <b>네 경로의 공통
    /// 깔때기</b>이기 때문입니다 — 서버 확정 전환, 네트워크 페이즈 반영, 로컬 밤 종료,
    /// 플레이테스트 러너가 모두 여기로 들어옵니다. 전환마다 따로 걸면 한 경로를
    /// 빠뜨렸을 때 "전시장이 없어 그림을 걸지 못했습니다" 만 남습니다.
    /// </summary>
    private void EnsureEvaluationGallery()
    {
        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        if (services == null) return;

        // 누가 옮기는지는 디렉터가 가립니다 — 권위 호스트면 방 전원, 게스트면 아무것도,
        // 오프라인이면 로컬 플레이어. NetworkControlled 를 넘기는 이유는 오프라인 씬에도
        // 브리지 컴포넌트가 붙어 있어 브리지 유무로는 게스트와 구분되지 않기 때문입니다.
        EvaluationGalleryConfig config = EvaluationGalleryBootstrap.ResolveConfig();
        int moved = GalleryClearanceDirector.ClearFootprint(
            FindFirstObjectByType<HostAuthorityWorldBridge>(), config, NetworkControlled);
        if (moved > 0)
            LogPrinter.Log(LogTag.EvaluationGallery, $"[EvaluationGallery] 전시장 자리에 있던 {moved}명을 소파 뒤로 옮겼습니다.");

        EvaluationGalleryBootstrap.EnsureBuilt(services.Prefabs, config);
    }

    private bool EnsureMorningReviewStage()
    {
        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        if (services == null)
        {
            // 페이즈 로직 자체는 UI 없이도 계속 돌아야 한다(단독 테스트 씬 등).
            return false;
        }

        if (_reviewStage == null)
        {
            _reviewStage = new MorningReviewStage(services);
            _reviewStage.Completed += OnReviewCompleted;
            _reviewStage.Submitted += OnReviewSubmitted;
        }

        return true;
    }

    private void CloseMorningReview()
    {
        _reviewStage?.Close();
    }

    /// <summary>플레이어가 모든 그림 평가를 마쳤습니다. 아침 타이머가 끝나기를 기다리지 않고
    /// 바로 다음 페이즈로 넘어갑니다 — 평가가 아침의 유일한 할 일이기 때문입니다.</summary>
    /// <summary>
    /// 평가 점수를 호스트로 보내는 통로입니다. <c>InGameEntryPoint</c>가 연결합니다.
    /// </summary>
    /// <remarks>
    /// 비어 있으면 로컬 점수만 남습니다 — 방 없이 도는 단독 씬에서 정상적인 상태이고,
    /// 서버가 <c>2707</c>을 처리하기 전(안건 2 미결)에도 화면은 그대로 돌아갑니다.
    /// </remarks>
    public System.Action<PaintingReview> ReviewSubmitter { get; set; }

    private void OnReviewSubmitted(PaintingReview review) => ReviewSubmitter?.Invoke(review);

    private void OnReviewCompleted()
    {
        if (CurrentPhase == GamePhase.Morning && !IsMatchOver)
        {
            AdvancePhase();
        }
    }

    private void OnDestroy()
    {
        if (_reviewStage != null)
        {
            _reviewStage.Completed -= OnReviewCompleted;
            _reviewStage.Submitted -= OnReviewSubmitted;
            _reviewStage.Dispose();
            _reviewStage = null;
        }

        if (_duelStage != null)
        {
            _duelStage.Settled -= OnDeathmatchSettled;
            _duelStage.Close();
            _duelStage = null;
        }

        if (_instance == this)
        {
            _instance = null;
        }
    }

    /// <summary>
    /// 페이즈가 바뀐 결과를 월드에 반영합니다.
    ///
    /// 오프라인 진행과 네트워크 반영(둘) 세 경로가 모두 여기를 지납니다. 페이즈에 따라
    /// 달라지는 연출을 각 경로에 흩어 놓으면 한쪽만 갱신되어 어긋납니다.
    /// </summary>
    private void ApplyPhaseToWorld()
    {
        SyncDayNightController();
        SyncStationEasels();
    }

    /// <summary>
    /// 낮이면 그림 스테이션 이젤에 빈 캔버스를 세웁니다.
    /// </summary>
    /// <remarks>
    /// 낮이 끝날 때 <see cref="PaintingEasel.ProducePainting"/>이 캔버스를 그림 쪽으로
    /// 넘기고 이젤을 비워 둡니다. 예전에는 그 자리에서 바로 빈 캔버스를 다시 세웠는데,
    /// 그러면 <b>밤·아침 내내 이젤에 백지가 걸려</b> 방금 그린 그림이 사라진 것처럼
    /// 보였습니다. 다시 세우는 일을 다음 낮으로 미루고 그 시점을 여기로 모읍니다.
    /// </remarks>
    private void SyncStationEasels()
    {
        if (CurrentPhase != GamePhase.Day) return;

        foreach (PaintingEasel easel in
            UnityEngine.Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            if (easel != null && easel.ParticipatesInMatch)
                easel.PrepareBlankCanvas(RoundNumber);
        }

        // 솔로 테스트에서만 도는 픽스처입니다. 빈 캔버스를 세운 <b>뒤</b>여야 그 위에
        // 칠할 수 있습니다.
        DrawingSliceBootstrap.FillRivalEaselsIfSolo();
    }


    private void SyncDayNightController()
    {
        DayNightController controller = DayNightController.Instance;
        if (controller == null)
        {
            return;
        }

        bool shouldBeNight = CurrentPhase == GamePhase.Night;
        if (controller.IsNight != shouldBeNight)
        {
            controller.Toggle();
        }
    }

    // ---------------------------------------------------------------------
    // 프로토타입 HUD — AGENTS.md 기준 OnGUI는 디버그/프로토타입 UI다. 실제 화면은
    // 밀레스톤 4(아침 상호 평가 UI)에서 UI_DEVELOPMENT_RULES.md 절차대로 다시 만든다.
    // ---------------------------------------------------------------------

    private void OnGUI()
    {
        if (IsMatchOver)
        {
            // 최종 순위는 엔딩 씬(EndingEntryPoint)이 그립니다.
            return;
        }

        // 전환 컷신 동안에는 아무것도 그리지 않습니다. IMGUI 는 카메라보다 뒤에 그려져
        // 컷신의 레터박스 위로 올라오므로, 막지 않으면 라운드 표시와 주제 간판이 검은
        // 띠를 뚫고 뜹니다 — 컷신이 아니라 화면이 고장 난 것처럼 보입니다.
        if (PhaseTransitionCutscene.IsPlaying)
        {
            return;
        }

        DrawPhaseBar();
        DrawPromptBar();

        if (CurrentPhase == GamePhase.Day)
        {
            DrawReadyBar();
        }
        else if (CurrentPhase == GamePhase.Morning)
        {
            DrawReviewBar();
        }
    }

    /// <summary>아침 평가 진행 현황입니다. 기둥에 몇 점이 걸렸고 그중 몇 점을 봤는지
    /// 보여 줍니다 — 전체 화면 창이 아니라 마을을 돌아다니며 평가하므로, 남은 것이
    /// 있는지를 화면 어딘가에서는 알 수 있어야 합니다.</summary>
    private void DrawReviewBar()
    {
        if (_reviewStage == null || !_reviewStage.IsOpen)
        {
            return;
        }

        bool done = _reviewStage.ReviewedCount >= _reviewStage.SlotCount;

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleCenter,
        };
        style.normal.textColor = done
            ? new Color(0.55f, 0.95f, 0.6f)
            : new Color(0.88f, 0.88f, 0.9f);

        string label = "평가 " + _reviewStage.ReviewedCount + " / " + _reviewStage.SlotCount +
            (done ? "   ·   평가 완료" : "   ·   마을 한가운데 기둥의 그림에 다가가 E");

        GUI.Box(new Rect(Screen.width * 0.5f - 210f, 86f, 420f, 26f), label, style);
    }

    /// <summary>완전판 §2.1의 준비 현황입니다. 낮에만 띄웁니다 — 다른 페이즈에는 준비라는
    /// 개념이 없습니다.</summary>
    private void DrawReadyBar()
    {
        MatchParticipant local = Match.FindByLabel(MatchDirector.LocalPlayerLabel);
        bool localReady = local != null && local.IsReady;

        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleCenter,
        };
        style.normal.textColor = localReady
            ? new Color(0.55f, 0.95f, 0.6f)
            : new Color(0.88f, 0.88f, 0.9f);

        string label = "준비 " + Match.ReadyCount + " / " + Match.Participants.Count +
            (localReady ? "   ·   준비 완료 (콘솔에서 해제)" : "   ·   다 그렸으면 콘솔에서 준비");

        GUI.Box(new Rect(Screen.width * 0.5f - 210f, 86f, 420f, 26f), label, style);
    }

    /// <summary>완전판 §2.1의 주제를 페이즈 바 바로 아래에 띄웁니다. 낮에만이 아니라
    /// 라운드 내내 보여 줍니다 — 밤에 무엇을 훔칠지, 아침에 무엇을 기준으로 평가할지가
    /// 같은 주제에서 나오기 때문입니다.</summary>
    private void DrawPromptBar()
    {
        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
        };
        style.normal.textColor = new Color(0.95f, 0.92f, 0.75f);

        GUI.Box(
            new Rect(Screen.width * 0.5f - 210f, 54f, 420f, 30f),
            "오늘의 주제 — " + CurrentPrompt,
            style);
    }

    private void DrawPhaseBar()
    {
        GUIStyle style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 18,
            alignment = TextAnchor.MiddleCenter,
        };
        style.normal.textColor = PhaseColor();

        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(TimeRemaining));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        string label = "Round " + RoundNumber + "/" + _totalRounds + " · " + PhaseLabel() +
            " · " + minutes.ToString("0") + ":" + seconds.ToString("00");

        GUI.Box(new Rect(Screen.width * 0.5f - 210f, 10f, 420f, 42f), label, style);
    }

    private string PhaseLabel()
    {
        switch (CurrentPhase)
        {
            case GamePhase.Day: return "낮 (그리기)";
            case GamePhase.Night: return "밤 (도둑질)";
            default: return "아침 (평가)";
        }
    }

    private Color PhaseColor()
    {
        switch (CurrentPhase)
        {
            case GamePhase.Day: return new Color(1f, 0.85f, 0.4f);
            case GamePhase.Night: return new Color(0.62f, 0.72f, 1f);
            default: return new Color(1f, 0.65f, 0.75f);
        }
    }
}
