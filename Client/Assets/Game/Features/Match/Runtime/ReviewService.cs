using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 평가 점수를 호스트에 제출하고 확정을 기다리는 서비스입니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>잠정 적용 (안건 2 미결).</b> 서버 7000번대에 <c>7011~7016</c> relay가 아직 없어
/// 이 경로로 보낸 명령은 지금은 응답 없이 타임아웃됩니다. 그래도 지금 만드는 이유는
/// 서버가 붙는 순간 코드를 고치지 않고 동작해야 하기 때문입니다(작업 규칙 3). 그때까지
/// 화면은 자기가 낸 점수를 그대로 보여주고, 확정이 오면 조용히 그 값으로 바뀝니다.
/// </para>
/// <para>
/// 재전송 안전은 <c>WorldCommandRequest.RequestId</c>가 담당합니다. 같은 그림에 두 번
/// 제출하면 <b>같은 requestId를 재사용</b>해, 앞선 요청이 늦게 도착하더라도 호스트가
/// 한 번만 반영합니다 — 새 ID를 발급하면 표가 두 번 세어질 수 있습니다.
/// </para>
/// <para>
/// 이 서비스가 점수를 들고 있지 않는 것은 의도입니다. 점수의 주인은
/// <see cref="PaintingReview"/>이고, 여기는 "보냈는지 / 닿았는지"만 압니다. 둘을 합치면
/// 화면이 어느 쪽을 믿어야 하는지 판단할 근거가 사라집니다.
/// </para>
/// </remarks>
public sealed class ReviewService
{
    /// <summary>표준안에 없는 새 명령입니다 — 잠정 적용 (안건 9 미결).</summary>
    private const ushort SubmitReviewCommandKind = (ushort)HostWorldCommandKind.SubmitReview;

    private readonly Func<ushort, byte[], TimeSpan, CancellationToken, Task<bool>> _send;
    private readonly Dictionary<uint, ulong> _requestByPainting = new Dictionary<uint, ulong>();
    private readonly HashSet<uint> _inFlight = new HashSet<uint>();

    /// <param name="send">
    /// 명령 종류·본문·타임아웃을 받아 호스트에 보내고 성공 여부를 돌려주는 함수입니다.
    /// <c>DrawingService.SendWorldAsync</c>와 같은 역할이며, 여기서 직접 네트워크를
    /// 잡지 않는 것은 7011 봉투를 만드는 코드가 이미 있고 그것을 두 벌로 만들면
    /// <c>requestId</c> 발급기가 둘이 되기 때문입니다.
    /// </param>
    public ReviewService(
        Func<ushort, byte[], TimeSpan, CancellationToken, Task<bool>> send)
    {
        _send = send ?? throw new ArgumentNullException(nameof(send));
    }

    /// <summary>기본 대기 시간입니다. 서버가 7011을 처리하지 않는 동안은 이만큼 뒤 실패합니다.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    /// <summary>제출을 보냈지만 아직 결과를 못 받은 그림 수입니다. 진단용입니다.</summary>
    public int PendingCount => _inFlight.Count;

    /// <summary>호스트가 제출을 받아들인 횟수입니다.</summary>
    public int AcceptedCount { get; private set; }

    /// <summary>제출이 실패하거나 타임아웃된 횟수입니다.</summary>
    public int FailedCount { get; private set; }

    /// <summary>세계가 바뀌면(재시작·호스트 교체) 발급 기록을 버립니다.</summary>
    public void Reset()
    {
        _requestByPainting.Clear();
        _inFlight.Clear();
    }

    /// <summary>
    /// 그림 한 점에 점수를 제출합니다.
    /// </summary>
    /// <remarks>
    /// 같은 그림에 대한 제출이 이미 날아가 있는 동안에는 보내지 않습니다 — 사람이 버튼을
    /// 두 번 누르면 두 요청이 경쟁하고, 어느 쪽이 마지막인지 호스트가 알 수 없습니다.
    /// </remarks>
    /// <returns>호스트가 받아들였으면 true입니다. 보내지 못했거나 거절·타임아웃이면 false.</returns>
    public async Task<bool> SubmitAsync(
        PaintingReview review, int roundIndex, int score,
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (review == null) return false;

        // 네트워크에 등록되지 않은 그림입니다(방 없이 도는 단독 씬). 호스트가 어느
        // 그림인지 알 수 없으므로 보내지 않고, 로컬 점수만 남습니다.
        if (review.PaintingIdentifier == 0) return false;

        if (roundIndex < 0 || roundIndex > byte.MaxValue) return false;
        if (score < 0 || score > SubmitReviewCommand.MaximumScore) return false;

        uint painting = review.PaintingIdentifier;
        if (!_inFlight.Add(painting)) return false;

        try
        {
            byte[] payload = WorldChangePayloads.WriteSubmitReview(
                new SubmitReviewCommand(painting, (byte)roundIndex, (byte)score));

            bool accepted = await _send(
                SubmitReviewCommandKind, payload, timeout, cancellationToken);

            if (accepted)
            {
                AcceptedCount++;
                review.MarkLocalReviewConfirmed();
            }
            else
            {
                FailedCount++;
            }

            return accepted;
        }
        finally
        {
            _inFlight.Remove(painting);
        }
    }

    /// <summary>기본 대기 시간으로 제출합니다.</summary>
    public Task<bool> SubmitAsync(
        PaintingReview review, int roundIndex, int score,
        CancellationToken cancellationToken = default) =>
        SubmitAsync(review, roundIndex, score, DefaultTimeout, cancellationToken);

    /// <summary>
    /// 이 그림에 쓸 <c>requestId</c>를 정합니다. 같은 그림은 늘 같은 값을 씁니다.
    /// </summary>
    /// <remarks>
    /// 호출하는 쪽이 봉투를 만들 때 쓰라고 공개해 둔 것입니다. 지금 <see cref="_send"/>가
    /// 봉투를 직접 만들기 때문에 여기서 강제하지는 못하지만, 서버가 7011을 처리하기
    /// 시작하면 <b>이 값으로 고정해야</b> 같은 표가 두 번 세어지지 않습니다.
    /// </remarks>
    public ulong RequestIdentifierFor(uint paintingIdentifier, Func<ulong> allocate)
    {
        if (_requestByPainting.TryGetValue(paintingIdentifier, out ulong existing))
        {
            return existing;
        }

        ulong issued = allocate != null ? allocate() : 0UL;
        _requestByPainting[paintingIdentifier] = issued;
        return issued;
    }
}
