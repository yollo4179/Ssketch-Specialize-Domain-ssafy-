using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 평가자가 현재 라운드에 입력한 작품별 평가를 누적하고 서버 규격의 2300 목록으로 보냅니다.
/// 서버는 평가자 한 명당 마지막으로 받은 목록 하나를 보관하므로 매번 누적 목록 전체를
/// 다시 보내야 앞서 평가한 작품이 사라지지 않습니다.
/// </summary>
public sealed class ReviewService
{
    private readonly Func<SubmitReviewRequest, CancellationToken, Task<bool>> _send;
    private readonly Dictionary<ulong, EvaluationEntry> _evaluations =
        new Dictionary<ulong, EvaluationEntry>();
    private readonly SemaphoreSlim _sendGate = new SemaphoreSlim(1, 1);
    private uint _gameLoopId;
    private byte _currentRound;
    private int _pendingCount;

    public ReviewService(Func<SubmitReviewRequest, CancellationToken, Task<bool>> send)
    {
        _send = send ?? throw new ArgumentNullException(nameof(send));
    }

    public int PendingCount => _pendingCount;
    public int SentCount { get; private set; }
    public int FailedCount { get; private set; }

    public void Reset()
    {
        _evaluations.Clear();
        _gameLoopId = 0;
        _currentRound = 0;
    }

    public async Task<bool> SubmitAsync(
        PaintingReview review, uint gameLoopId, int currentRound, int score,
        CancellationToken cancellationToken = default)
    {
        if (review == null || review.TargetPlayerIdentifier == 0 || gameLoopId == 0)
            return false;
        if (currentRound < 1 || currentRound > byte.MaxValue)
            return false;
        if (score < 0 || score > EvaluationProtocol.MaximumScore)
            return false;

        byte round = (byte)currentRound;
        if (_gameLoopId != gameLoopId || _currentRound != round)
        {
            _evaluations.Clear();
            _gameLoopId = gameLoopId;
            _currentRound = round;
        }

        if (!_evaluations.ContainsKey(review.TargetPlayerIdentifier) &&
            _evaluations.Count >= EvaluationProtocol.MaximumEvaluationCount)
            return false;

        _evaluations[review.TargetPlayerIdentifier] = new EvaluationEntry(
            review.TargetPlayerIdentifier, (byte)score, review.LocalComment);

        Interlocked.Increment(ref _pendingCount);
        try
        {
            await _sendGate.WaitAsync(cancellationToken);
            try
            {
                EvaluationEntry[] snapshot = new EvaluationEntry[_evaluations.Count];
                int index = 0;
                foreach (EvaluationEntry entry in _evaluations.Values)
                    snapshot[index++] = entry;

                var request = new SubmitReviewRequest(gameLoopId, round, snapshot);
                LogPrinter.Log(LogTag.Evaluation,
                    $"[Evaluation][C2S][2300][Created] loop={request.GameLoopId} " +
                    $"round={request.CurrentRound} count={request.Evaluations.Count}");
                foreach (EvaluationEntry entry in request.Evaluations)
                    LogPrinter.Log(LogTag.Evaluation,
                        $"[Evaluation][C2S][2300][Created] loop={request.GameLoopId} " +
                        $"round={request.CurrentRound} artworkId={entry.ArtworkIdentifier} score={entry.Score}");

                bool sent = await _send(request, cancellationToken);
                if (sent)
                {
                    SentCount++;
                    review.MarkLocalReviewSent();
                }
                else
                {
                    FailedCount++;
                }
                return sent;
            }
            finally
            {
                _sendGate.Release();
            }
        }
        catch (OperationCanceledException)
        {
            FailedCount++;
            return false;
        }
        finally
        {
            Interlocked.Decrement(ref _pendingCount);
        }
    }
}
