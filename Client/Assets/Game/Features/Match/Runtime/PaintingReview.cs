using UnityEngine;

/// <summary>
/// 한 라운드에서 그림 한 점이 평가되는 동안의 상태입니다. 밤이 끝날 때 소유권이 확정되고
/// (<see cref="ScoringLabel"/>), 아침 평가에서 참가자들이 0~10점을 채웁니다.
///
/// 완전판 §3: 아침 평가에서 원작자(<see cref="ArtistLabel"/>)는 화면에 드러나지 않습니다 —
/// 이 데이터가 알고 있는 것과 UI가 보여주는 것은 별개입니다.
/// </summary>
/// <remarks>
/// <para>
/// 점수의 근거는 세 층입니다. 위에 있는 것이 이깁니다.
/// </para>
/// <list type="number">
///   <item><b>호스트 확정</b>(<see cref="HasConfirmedScore"/>) — 멀티플레이의 정답입니다.</item>
///   <item><b>로컬 제출</b>(<see cref="LocalScore"/>) — 확정이 오기 전 낙관적으로 보여줄 값.</item>
///   <item><b>자동 점수</b>(<see cref="AutoScore"/>) — 방 없이 도는 단독 테스트용 대체값.</item>
/// </list>
/// <para>
/// 세 층으로 나눈 이유는 서버가 아직 <c>2707</c>을 처리하지 않기 때문입니다(안건 2 미결).
/// 확정이 영영 오지 않아도 화면은 자기가 낸 점수를 보여줘야 하고, 확정이 오는 순간
/// 조용히 그 값으로 바뀌어야 합니다.
/// </para>
/// </remarks>
public sealed class PaintingReview
{
    /// <summary>아직 이 클라이언트가 평가하지 않았음을 나타내는 값입니다.</summary>
    public const int NotReviewed = -1;

    /// <summary>완전판 §3의 평가 점수 상한입니다.</summary>
    public const int MaximumScore = 10;

    public PaintingReview(
        Painting painting, string scoringLabel, int autoScore,
        ulong targetPlayerIdentifier = 0)
    {
        Painting = painting;
        RoundNumber = painting != null ? painting.RoundNumber : 0;
        ArtistLabel = painting != null ? painting.OwnerLabel : string.Empty;
        ScoringLabel = scoringLabel;
        AutoScore = autoScore;
        TargetPlayerIdentifier = targetPlayerIdentifier;
        LocalScore = NotReviewed;
        LocalComment = string.Empty;
    }

    public Painting Painting { get; }

    /// <summary>
    /// 평가 목록이 만들어질 당시 그림의 라운드입니다. 기둥이 이전 라운드 그림을 현재
    /// 네 슬롯에 잘못 게시하지 않도록, 변경 가능한 씬 검색 결과 대신 이 값을 사용합니다.
    /// </summary>
    public int RoundNumber { get; }

    /// <summary>
    /// 이 그림을 그린 사람의 PlayerId입니다. 서버가 평가를 이 값으로 식별합니다.
    /// </summary>
    /// <remarks>
    /// 도둑질 때문에 "그린 사람"과 "밤이 끝난 시점의 집 주인"(<see cref="ScoringLabel"/>)이
    /// 다를 수 있는데, 작품의 정체성은 그린 사람 쪽이 라운드 내내 고정되므로 그쪽을
    /// 식별자로 씁니다. 점수를 누가 가져가는지는 소유권 확정이 따로 정합니다.
    ///
    /// 0이면 아직 네트워크 명단과 이어지지 않은 그림이라는 뜻이고, 그 경우 제출하지
    /// 않습니다 — 서버가 어느 그림인지 알 수 없기 때문입니다.
    /// </remarks>
    public ulong TargetPlayerIdentifier { get; }

    /// <summary>이 그림을 실제로 그린 사람입니다. 아침 화면에는 절대 표시하지 않습니다.</summary>
    public string ArtistLabel { get; }

    /// <summary>밤이 끝난 시점에 이 그림이 있던 집의 주인 — 점수를 가져갈 사람입니다.
    /// 비어 있으면 어느 집에도 없었다는 뜻이고, 그 경우 아무도 점수를 못 가져갑니다.</summary>
    public string ScoringLabel { get; }

    public bool WasStolen =>
        !string.IsNullOrEmpty(ScoringLabel) && ScoringLabel != ArtistLabel;

    /// <summary>
    /// 방 없이 도는 단독 테스트에서 쓰는 대체 점수입니다(물감 자국 기반).
    /// </summary>
    /// <remarks>
    /// 멀티플레이 경로에서는 쓰지 않습니다. 지우지 않고 남기는 이유는 방 없이 씬만 열어
    /// 페이즈와 라운드를 확인하는 작업이 계속 필요하고, 그때 점수가 전부 0이면 라운드가
    /// 정산됐는지 화면으로 판단할 수 없기 때문입니다.
    /// </remarks>
    public int AutoScore { get; }

    /// <summary>이 클라이언트가 제출한 점수입니다. 아직 안 냈으면 <see cref="NotReviewed"/>.</summary>
    public int LocalScore { get; private set; }

    public string LocalComment { get; private set; }

    /// <summary>이 클라이언트가 점수를 냈습니까.</summary>
    public bool HasLocalReview => LocalScore != NotReviewed;

    /// <summary>제출을 서버로 보냈습니까. 집계 확정과는 별개입니다.</summary>
    public bool IsLocalReviewSent { get; private set; }

    /// <summary>로컬 제출이 서버 집계로 뒷받침됐습니까.</summary>
    public bool IsLocalReviewConfirmed { get; private set; }

    // ---- 호스트 확정 ----

    /// <summary>호스트가 이 그림의 평가 결과를 확정했습니까.</summary>
    public bool HasConfirmedScore { get; private set; }

    /// <summary>확정된 제출 인원입니다 (팀 결정 d4: 미제출자는 여기서 빠집니다).</summary>
    public int ReviewerCount { get; private set; }

    /// <summary>확정된 제출 점수의 합입니다.</summary>
    public int ScoreTotal { get; private set; }

    private uint _confirmedRevision;

    /// <summary>
    /// 이 그림의 라운드 점수입니다 (0~10).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 팀 결정 d4에 따라 <b>제출된 점수의 평균</b>입니다. 이전 구현은
    /// <c>내 점수 + 자동점수 × 3</c>으로 네 명분을 합해 0~40을 냈는데, 그것은 사람이
    /// 한 명뿐이라는 가정 위에 서 있었습니다. 평균으로 바꾸면 몇 명이 평가했든 한 그림의
    /// 값이 같은 자에서 읽히고, "제출하지 않은 사람은 분모에서 제외"가 그대로 성립합니다.
    /// </para>
    /// <para>
    /// 팀 결정 d5("자기 그림에 점수를 줄 수 있어야 함")는 분모에 자신을 포함한다는
    /// 뜻이고, 여기서는 따로 처리할 것이 없습니다 — 호스트가 세어 보낸
    /// <see cref="ReviewerCount"/>에 이미 들어 있습니다.
    /// </para>
    /// <para>
    /// 아무도 평가하지 않았으면 0입니다. 확정이 아직 없으면 로컬 제출값, 그것도 없으면
    /// <see cref="AutoScore"/>로 내려갑니다.
    /// </para>
    /// </remarks>
    public int RoundScore
    {
        get
        {
            if (HasConfirmedScore)
            {
                return ReviewerCount > 0
                    ? Mathf.Clamp(
                        Mathf.RoundToInt(ScoreTotal / (float)ReviewerCount), 0, MaximumScore)
                    : 0;
            }

            return HasLocalReview ? LocalScore : AutoScore;
        }
    }

    /// <summary>화면에 근거를 보여주기 위한 평균입니다 (예: "3명 평가 · 평균 7.3").</summary>
    public float AverageScore =>
        HasConfirmedScore && ReviewerCount > 0 ? ScoreTotal / (float)ReviewerCount : RoundScore;

    /// <summary>이 클라이언트의 점수를 기록합니다. 아직 호스트 확정은 아닙니다.</summary>
    public void SubmitLocalReview(int score, string comment)
    {
        LocalScore = Mathf.Clamp(score, 0, MaximumScore);
        LocalComment = comment ?? string.Empty;
        IsLocalReviewSent = false;
        IsLocalReviewConfirmed = false;
    }

    /// <summary>제출을 서버로 보냈음을 기록합니다. 점수 자체는 바뀌지 않습니다.</summary>
    public void MarkLocalReviewSent()
    {
        if (HasLocalReview) IsLocalReviewSent = true;
    }

    /// <summary>
    /// 호스트가 확정한 평가 결과를 반영합니다.
    /// </summary>
    /// <remarks>
    /// 같은 그림의 집계가 여러 번 올 수 있습니다 — 누군가 늦게 제출하면 인원과 합이
    /// 함께 오릅니다. <paramref name="revision"/>이 뒤로 가는 것은 재전송이므로
    /// 무시합니다. 이것을 걸러내지 않으면 늦게 도착한 옛 집계가 최신 점수를 덮어씁니다.
    /// </remarks>
    /// <returns>반영했으면 true, 재전송이라 무시했으면 false입니다.</returns>
    public bool ApplyConfirmedScore(int reviewerCount, int scoreTotal, uint revision)
    {
        if (HasConfirmedScore && !SequenceComparison.IsNewer(revision, _confirmedRevision))
        {
            return false;
        }

        HasConfirmedScore = true;
        ReviewerCount = Mathf.Max(0, reviewerCount);
        ScoreTotal = Mathf.Max(0, scoreTotal);
        _confirmedRevision = revision;

        // 내가 낸 표가 집계에 들어갔다는 뜻입니다.
        if (HasLocalReview && ReviewerCount > 0) IsLocalReviewConfirmed = true;

        return true;
    }
}
