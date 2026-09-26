using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 아침 평가에 AI 를 평가자 한 명으로 붙입니다.
///
/// <list type="bullet">
///   <item><b>호스트</b> — 서버가 아침(<c>Dawn</c>)을 시작하면 라운드 그림을 판정하고
///         결과를 2304(<see cref="HostAiVerdictRequest"/>)로 보냅니다.</item>
///   <item><b>모두</b> — 서버가 받아들인 판정을 2305(<see cref="AiVerdictNotification"/>)로
///         받아 각 <see cref="PaintingReview"/>에 적습니다(한 줄 평, AI 가 본 것).</item>
/// </list>
///
/// <b>평균은 서버가 냅니다.</b> 서버가 AI 점수를 평가자 한 명으로 사람 점수와 함께
/// 나눠 2301 에 싣고, 이 클래스는 점수 계산에 관여하지 않습니다. 판정이 실패하거나
/// 아침이 끝난 뒤에 도착하면 서버가 그 그림을 사람 평균만으로 냅니다.
/// </summary>
/// <remarks>
/// <para>
/// AI 점수는 <b>0.5점 단위</b>(0~10 = 0~5점)입니다. 판정 규칙이 측정으로 고른 0~10
/// 눈금이라 그대로 보내고, 서버가 평균에 넣을 때 절반으로 읽습니다.
/// </para>
/// <para>
/// 판정기는 <b>호스트가 처음 판정할 때</b> 만듭니다. 기기 내 모델(ONNX)을 모든
/// 클라이언트가 올릴 이유가 없고, 경기 중에 호스트가 바뀌어도 새 호스트에서 만들어집니다.
/// </para>
/// </remarks>
public sealed class AiReviewCoordinator : IDisposable
{
    private const string ConfigResourcePath = "ArtworkEvaluationConfig";

    private readonly IGameLoopClientService _gameLoop;
    private readonly INetworkClient _network;
    private readonly Func<bool> _isRoomHost;
    private readonly Func<bool> _isAiEvaluatorEnabled;
    private readonly string _gameServerHost;
    private readonly Color _canvasBaseColor;
    private readonly IDisposable _subscription;
    private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
    private readonly List<IDisposable> _ownedResources = new List<IDisposable>();

    private ArtworkEvaluationController _evaluator;
    private bool _judgeResolved;
    private bool _disposed;

    private uint _evaluatedGameLoopId;
    private byte _evaluatedRound;

    private uint _appliedGameLoopId;
    private byte _appliedRound;
    private uint _appliedRevision;

    /// <param name="isRoomHost">방 호스트인지입니다. 서버가 2304 를 받는 기준과 같아야
    /// 합니다(<c>Room::SubmitAiEvaluation</c> 이 방 호스트만 받습니다).</param>
    /// <param name="isAiEvaluatorEnabled">방을 만들 때 "인공지능 평가자"를 켰는지입니다
    /// (<see cref="AiEvaluatorRoomSetting"/>). 꺼져 있으면 판정하지 않고 사람 평균만 씁니다.</param>
    /// <param name="gameServerHost">게임 서버 주소(<c>ProjectConfig.ServerHost</c>). 판정 설정
    /// 에셋이 없으면 이 호스트의 판정 서버로 요청합니다 — 배포 서버에서는 게임 서버와 같은
    /// EC2 에서 판정 서버가 돕니다.</param>
    /// <param name="canvasBaseColor">기기 내 판정기가 잉크와 바탕을 가를 때 씁니다.</param>
    public AiReviewCoordinator(
        IGameLoopClientService gameLoop,
        INetworkClient network,
        Func<bool> isRoomHost,
        Func<bool> isAiEvaluatorEnabled,
        string gameServerHost,
        Color canvasBaseColor)
    {
        _gameServerHost = gameServerHost;
        _gameLoop = gameLoop ?? throw new ArgumentNullException(nameof(gameLoop));
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _isRoomHost = isRoomHost ?? throw new ArgumentNullException(nameof(isRoomHost));
        _isAiEvaluatorEnabled = isAiEvaluatorEnabled ??
            throw new ArgumentNullException(nameof(isAiEvaluatorEnabled));
        _canvasBaseColor = canvasBaseColor;

        _subscription = _network.Messages.Subscribe<AiVerdictNotification>(OnVerdictNotification);
        _gameLoop.Changed += OnChanged;

        // 씬보다 먼저 아침이 시작됐으면 지금 판정합니다.
        TryEvaluateSafely(_gameLoop.Current);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _gameLoop.Changed -= OnChanged;
        _subscription?.Dispose();
        _lifetime.Cancel();
        _lifetime.Dispose();

        foreach (IDisposable resource in _ownedResources)
        {
            try { resource.Dispose(); }
            catch (Exception error) { LogPrinter.LogException(error); }
        }
        _ownedResources.Clear();
        _evaluator = null;
    }

    private void OnChanged(GameLoopChange change)
    {
        if (_disposed || change == null) return;
        if (change.Kind == GameLoopChangeKind.PhaseStarted)
            TryEvaluateSafely(change.Snapshot);
    }

    /// <summary>
    /// 판정 준비에서 난 예외를 여기서 멈춥니다. 생성자(씬 Start)와 페이즈 이벤트에서
    /// 부르므로, 설정 에셋·기기 내 모델 로드 실패가 게임 진행을 깨면 안 됩니다.
    /// </summary>
    private void TryEvaluateSafely(GameLoopSnapshot state)
    {
        try
        {
            TryEvaluate(state);
        }
        catch (Exception error)
        {
            LogPrinter.LogWarning("[Evaluation][AI] 판정을 시작하지 못했습니다. 사람 평가만 씁니다: " +
                error.Message);
        }
    }

    private void TryEvaluate(GameLoopSnapshot state)
    {
        if (_disposed || state == null) return;
        if (state.Status != GameLoopClientStatus.Running || !state.HasStartedPhase) return;
        if (state.Phase != ServerGameLoopPhase.Dawn) return;
        if (!_isRoomHost()) return;
        if (!_isAiEvaluatorEnabled()) return;

        // 한 라운드에 한 번만 판정합니다. 크레딧을 두 번 쓰지 않습니다.
        if (_evaluatedGameLoopId == state.GameLoopId && _evaluatedRound == state.CurrentRound) return;

        ArtworkEvaluationController evaluator = EnsureEvaluator();
        if (evaluator == null) return;

        _evaluatedGameLoopId = state.GameLoopId;
        _evaluatedRound = state.CurrentRound;
        _ = EvaluateAndShareAsync(evaluator, state.GameLoopId, state.CurrentRound, _lifetime.Token);
    }

    private async Task EvaluateAndShareAsync(ArtworkEvaluationController evaluator,
        uint gameLoopId, byte round, CancellationToken cancellationToken)
    {
        try
        {
            PhaseController phase = PhaseController.Current;
            if (phase == null || phase.RoundNumber != round)
            {
                LogPrinter.LogWarning(
                    $"[Evaluation][AI] 라운드가 맞지 않아 판정하지 않습니다. server={round} " +
                    $"local={(phase != null ? phase.RoundNumber : -1)}");
                return;
            }

            IReadOnlyList<PaintingReview> reviews = phase.Match.CurrentRoundPaintings;
            AiJudgePersonas.Persona persona = PersonaForRound(round);
            await evaluator.EvaluateRoundAsync(reviews, phase.CurrentPrompt, cancellationToken,
                persona.Id);
            if (cancellationToken.IsCancellationRequested) return;

            List<AiVerdictEntry> entries = BuildEntries(reviews, round);
            if (entries.Count == 0)
            {
                LogPrinter.LogWarning(
                    $"[Evaluation][AI] 보낼 판정이 없습니다. requested={evaluator.LastRequestedCount} " +
                    $"reason='{evaluator.LastFailureReason}'");
                return;
            }

            await _network.SendAsync(new HostAiVerdictRequest(gameLoopId, round, entries),
                cancellationToken);
            LogPrinter.Log(LogTag.Evaluation,
                $"[Evaluation][AI] 판정 {entries.Count}/{evaluator.LastRequestedCount}건을 보냈습니다. " +
                $"loop={gameLoopId} round={round}");
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception error)
        {
            // 판정이 안 가도 서버가 그 라운드를 사람 평균만으로 냅니다. 아침을 막지 않습니다.
            LogPrinter.LogWarning("[Evaluation][AI] 판정을 보내지 못했습니다: " + error.Message);
        }
    }

    private static List<AiVerdictEntry> BuildEntries(IReadOnlyList<PaintingReview> reviews, int round)
    {
        var entries = new List<AiVerdictEntry>();
        if (reviews == null) return entries;

        foreach (PaintingReview review in reviews)
        {
            // 그린 사람을 모르면 서버가 그림을 찾을 수 없습니다(그림 ID = 그린 사람 PlayerId).
            if (review == null || !review.HasAiScore || review.TargetPlayerIdentifier == 0) continue;
            // 판정하는 사이 라운드 목록이 바뀌었으면 다른 라운드 그림의 판정을 싣지 않습니다.
            if (review.RoundNumber != round) continue;

            entries.Add(new AiVerdictEntry(
                review.TargetPlayerIdentifier,
                (byte)Mathf.Clamp(review.AiScore, 0, PaintingReview.MaximumAiScore),
                review.AiMatched,
                AiVerdictProtocol.ToJudgeSource(review.AiSource),
                TruncateUtf8(review.AiComment, EvaluationProtocol.MaximumCommentByteLength),
                TruncateUtf8(review.AiSeen, AiVerdictProtocol.MaximumSeenByteLength)));
        }

        return entries;
    }

    private void OnVerdictNotification(AiVerdictNotification message)
    {
        if (_disposed || message == null) return;

        GameLoopSnapshot state = _gameLoop.Current;
        if (state == null || state.GameLoopId != message.GameLoopId) return;

        PhaseController phase = PhaseController.Current;
        if (phase == null || phase.RoundNumber != message.CurrentRound) return;

        // 같은 라운드의 더 오래된 판정이 늦게 오면 버립니다.
        bool sameRound = _appliedGameLoopId == message.GameLoopId && _appliedRound == message.CurrentRound;
        if (sameRound && message.Revision <= _appliedRevision) return;
        _appliedGameLoopId = message.GameLoopId;
        _appliedRound = message.CurrentRound;
        _appliedRevision = message.Revision;

        IReadOnlyList<PaintingReview> reviews = phase.Match.CurrentRoundPaintings;
        string personaName = PersonaForRound(message.CurrentRound).DisplayName;
        foreach (AiVerdictEntry entry in message.Verdicts)
        {
            PaintingReview review = FindReview(reviews, entry.TargetPlayerIdentifier);
            if (review == null || review.RoundNumber != message.CurrentRound) continue;

            // 페르소나는 외부 모델(GMS)만 연기합니다. 기기 내 판정기가 대신 채점한 그림에
            // 페르소나 이름을 붙이면 그 캐릭터가 채점한 것처럼 보이므로 붙이지 않습니다.
            bool byPersona = entry.Source == eAiJudgeSource.Gms || entry.Source == eAiJudgeSource.Mock;
            review.ApplyConfirmedAiVerdict(ArtworkVerdict.Success(
                    entry.Score, entry.Matched, entry.Seen, entry.Comment,
                    AiVerdictProtocol.ToSourceName(entry.Source), 0),
                byPersona ? personaName : null);
        }
    }

    /// <summary>판 씨앗과 라운드로 정한 이 라운드의 채점 페르소나입니다. 모두 같은 값을 얻습니다.</summary>
    private static AiJudgePersonas.Persona PersonaForRound(int round) =>
        AiJudgePersonas.ForRound(unchecked((uint)WorldSeed.Current), round);

    private static PaintingReview FindReview(IReadOnlyList<PaintingReview> reviews, ulong artist)
    {
        if (reviews == null || artist == 0) return null;
        foreach (PaintingReview review in reviews)
        {
            if (review != null && review.TargetPlayerIdentifier == artist) return review;
        }
        return null;
    }

    /// <summary>
    /// 설정 에셋을 읽어 판정기를 만듭니다. 쓸 판정기가 없으면 null 이고, 그러면 AI 없이
    /// 사람 평균만으로 진행됩니다.
    /// </summary>
    /// <remarks>
    /// 켜고 끄는 것은 방을 만들 때 고른 "인공지능 평가자"입니다. 설정 에셋은 프록시 주소와
    /// 제한 시간을 줄 뿐이고(주소는 에디터에서만 따릅니다), 에셋이 없으면 기본값과 게임
    /// 서버 호스트의 8765 를 씁니다. 에셋의 <c>Enabled</c>를 끄면 개발용 비상 스위치로
    /// 방 설정과 무관하게 판정하지 않습니다.
    /// </remarks>
    /// <remarks>
    /// 외부 모델(GMS)을 먼저 씁니다. 기기 내 모델은 접미사 5종만 알고 형용사를 보지
    /// 못하므로, 앞에 두면 그 다섯 주제에서 형용사가 영영 판정되지 않습니다. 프록시가
    /// 꺼져 있거나 실패하면 기기 내 모델로 넘어갑니다. 칠한 넓이만 보는
    /// <see cref="CoverageArtworkEvaluationService"/>는 실제 점수로 쓰지 않습니다.
    /// </remarks>
    private ArtworkEvaluationController EnsureEvaluator()
    {
        if (_judgeResolved) return _evaluator;
        _judgeResolved = true;

        ArtworkEvaluationConfig config = Resources.Load<ArtworkEvaluationConfig>(ConfigResourcePath);
        // 판정 서버는 게임 서버와 같은 호스트에 있습니다. 에디터에서만 에셋의 주소로 바꿔
        // 끼울 수 있습니다 - 개발 PC 의 에셋(127.0.0.1)이 실수로 빌드에 들어가도 배포
        // 빌드가 플레이어 자기 PC 로 판정을 요청하지 않게 합니다.
#if UNITY_EDITOR
        string baseUrl = config != null ? config.BaseUrl : ResolveProxyUrl(_gameServerHost);
#else
        string baseUrl = ResolveProxyUrl(_gameServerHost);
#endif
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<ArtworkEvaluationConfig>();
            _ownedResources.Add(new ScriptableObjectLifetime(config));
        }

        if (!config.Enabled)
        {
            LogPrinter.Log(LogTag.Evaluation,
                "[Evaluation][AI] 판정이 꺼져 있습니다(ArtworkEvaluationConfig). 사람 평가만 씁니다.");
            return null;
        }

        IArtworkEvaluationService remote = null;
        if (config.UseRemoteEvaluation)
        {
            var client = new BackendApiClient(config.RequestTimeout);
            // 배포 판정 서버는 이 토큰이 없으면 거부합니다(로컬 프록시는 확인하지 않음).
            client.SetDefaultHeader("X-SSketch-Token", config.ClientToken);
            _ownedResources.Add(client);
            remote = new BackendArtworkEvaluationService(client, baseUrl);
            LogPrinter.Log(LogTag.Evaluation, "[Evaluation][AI] 판정 서버: " + baseUrl);
        }

        OnDeviceArtworkEvaluationService onDevice =
            OnDeviceArtworkEvaluationService.TryCreate(_canvasBaseColor);

        if (remote == null && onDevice == null)
        {
            LogPrinter.LogWarning("[Evaluation][AI] 쓸 수 있는 판정기가 없습니다. 사람 평가만 씁니다.");
            return null;
        }

        var chain = new FallbackArtworkEvaluationService(true, remote, onDevice);
        _ownedResources.Add(chain);
        _evaluator = new ArtworkEvaluationController(chain, config.MaximumImageSize);
        return _evaluator;
    }

    /// <summary>게임 서버 호스트의 판정 서버 주소입니다. 호스트를 모르면 이 PC 입니다.</summary>
    private static string ResolveProxyUrl(string gameServerHost)
    {
        string host = string.IsNullOrWhiteSpace(gameServerHost) ? "127.0.0.1" : gameServerHost.Trim();
        return $"http://{host}:{ArtworkEvaluationConfig.DefaultProxyPort}";
    }

    /// <summary>런타임에 만든 기본 설정 인스턴스를 코디네이터와 함께 정리합니다.</summary>
    private sealed class ScriptableObjectLifetime : IDisposable
    {
        private readonly ScriptableObject _target;

        public ScriptableObjectLifetime(ScriptableObject target) => _target = target;

        public void Dispose()
        {
            if (_target != null) UnityEngine.Object.Destroy(_target);
        }
    }

    /// <summary>UTF-8 바이트 상한에 맞춰 자릅니다. 코덱이 상한을 넘는 문자열을 거부하면
    /// 판정 묶음 전체가 가지 못하므로, 보내기 전에 글자 경계에서 자릅니다.</summary>
    private static string TruncateUtf8(string text, int maximumBytes)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (Encoding.UTF8.GetByteCount(text) <= maximumBytes) return text;

        var builder = new StringBuilder();
        int used = 0;
        for (int index = 0; index < text.Length; index++)
        {
            int length = char.IsHighSurrogate(text[index]) && index + 1 < text.Length ? 2 : 1;
            int bytes = Encoding.UTF8.GetByteCount(text.ToCharArray(index, length));
            if (used + bytes > maximumBytes) break;
            builder.Append(text, index, length);
            used += bytes;
            index += length - 1;
        }
        return builder.ToString();
    }
}
