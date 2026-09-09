using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 평가 점수를 서버에 제출합니다 (전용 패킷 <c>SubmitReviewRequest</c>, 2300).
/// </summary>
/// <remarks>
/// <para>
/// 처음에는 표준안대로 <c>WorldCommand</c>(2707)의 명령 kind 17로 만들었습니다. 팀이
/// "평가는 2300번대 전용 패킷"으로 정해 그 설계를 버리고 여기로 옮겼습니다 —
/// 드로잉(2100 <c>C2SDrawStrokeChunkRequest</c>)과 같은 관례입니다.
/// </para>
/// <para>
/// 그 결정의 가장 큰 결과는 <b>점수 집계가 Unity 호스트가 아니라 C++ 서버에서
/// 일어나는 것</b>입니다. 그래서 이 서비스는 요청을 보내고 <b>응답을 기다리지
/// 않습니다</b> — 서버가 집계를 갱신하면 방 전체에 <c>ReviewConfirmedNotification</c>
/// (2301)으로 오고, 그 경로가 점수를 반영합니다. 요청·응답을 짝지을 이유가 없어졌으므로
/// <c>requestId</c>도 쓰지 않습니다.
/// </para>
/// <para>
/// 중복 제출은 <b>서버가 덮어써야</b> 합니다 — 같은 (제출자, 대상, 라운드)를 새 표로
/// 세면 한 사람이 두 번 세어져 평균이 흔들립니다. 클라이언트에서도 같은 그림에 대한
/// 제출이 날아가 있는 동안에는 다시 보내지 않아, 서버가 같은 값을 두 번 처리하는 일을
/// 줄입니다.
/// </para>
/// <para>
/// 이 서비스가 점수를 들고 있지 않는 것은 의도입니다. 점수의 주인은
/// <see cref="PaintingReview"/>이고, 여기는 "보냈는지"만 압니다. 둘을 합치면 화면이
/// 어느 쪽을 믿어야 하는지 판단할 근거가 사라집니다.
/// </para>
/// </remarks>
public sealed class ReviewService
{
    private readonly Func<SubmitReviewRequest, CancellationToken, Task<bool>> _send;
    private readonly HashSet<ulong> _inFlight = new HashSet<ulong>();

    /// <param name="send">
    /// 요청을 서버로 보내고 <b>보냈는지</b>를 돌려주는 함수입니다. 서버 응답을 기다리는
    /// 것이 아니라 송신 성공 여부만 봅니다 — 집계 결과는 2301로 따로 옵니다.
    /// </param>
    public ReviewService(Func<SubmitReviewRequest, CancellationToken, Task<bool>> send)
    {
        _send = send ?? throw new ArgumentNullException(nameof(send));
    }

    /// <summary>보냈지만 아직 송신이 끝나지 않은 그림 수입니다. 진단용입니다.</summary>
    public int PendingCount => _inFlight.Count;

    /// <summary>서버로 보낸 횟수입니다.</summary>
    public int SentCount { get; private set; }

    /// <summary>보내지 못한 횟수입니다(연결 끊김·범위 위반).</summary>
    public int FailedCount { get; private set; }

    /// <summary>세계가 바뀌면(재시작·재접속) 진행 중 기록을 버립니다.</summary>
    public void Reset() => _inFlight.Clear();

    /// <summary>
    /// 그림 한 점에 점수를 제출합니다.
    /// </summary>
    /// <remarks>
    /// 같은 그림에 대한 제출이 이미 날아가 있는 동안에는 보내지 않습니다 — 사람이 버튼을
    /// 두 번 누르면 두 요청이 경쟁하고, 어느 쪽이 마지막인지 서버가 알 수 없습니다.
    /// </remarks>
    /// <returns>보냈으면 true입니다. 범위를 벗어났거나 보내지 못하면 false.</returns>
    public async Task<bool> SubmitAsync(
        PaintingReview review, int roundIndex, int score,
        CancellationToken cancellationToken = default)
    {
        if (review == null) return false;

        // 네트워크에 등록되지 않은 그림입니다(방 없이 도는 단독 씬). 서버가 어느 그림인지
        // 알 수 없으므로 보내지 않고, 로컬 점수만 남습니다.
        if (review.TargetPlayerIdentifier == 0) return false;

        if (roundIndex < 0 || roundIndex > byte.MaxValue) return false;
        if (score < 0 || score > SubmitReviewRequest.MaximumScore) return false;

        ulong target = review.TargetPlayerIdentifier;
        if (!_inFlight.Add(target)) return false;

        try
        {
            bool sent = await _send(
                new SubmitReviewRequest(target, (byte)roundIndex, (byte)score),
                cancellationToken);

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
            _inFlight.Remove(target);
        }
    }
}
