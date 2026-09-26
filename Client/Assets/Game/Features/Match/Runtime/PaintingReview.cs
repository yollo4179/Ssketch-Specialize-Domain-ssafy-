using UnityEngine;

/// <summary>
/// 한 라운드에서 그림 한 점이 평가되는 동안의 상태입니다. 밤이 끝날 때 소유권이 확정되고
/// (<see cref="ScoringLabel"/>), 아침 평가에서 참가자들이 0~5점을 채웁니다.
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
    public const int MaximumScore = 5;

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

    // ---- 서버 확정 ----

    /// <summary>서버가 이 그림의 평가 결과를 확정했습니까.</summary>
    public bool HasConfirmedScore { get; private set; }

    private float _confirmedAverageScore;
    private System.Collections.Generic.IReadOnlyList<string> _confirmedComments =
        System.Array.Empty<string>();

    public System.Collections.Generic.IReadOnlyList<string> ConfirmedComments =>
        _confirmedComments;

    /// <summary>
    /// 이 그림의 라운드 점수입니다 (서버 확정 평균 0~5, 정수 반올림).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 팀 결정 d4에 따라 <b>제출된 점수의 평균</b>입니다. 이전 구현은
    /// <c>내 점수 + 자동점수 × 3</c>으로 네 명분을 합산했는데, 그것은 사람이
    /// 한 명뿐이라는 가정 위에 서 있었습니다. 평균으로 바꾸면 몇 명이 평가했든 한 그림의
    /// 값이 같은 자에서 읽히고, "제출하지 않은 사람은 분모에서 제외"가 그대로 성립합니다.
    /// </para>
    /// <para>
    /// 팀 결정 d5("자기 그림에 점수를 줄 수 있어야 함")는 서버 집계 정책이며,
    /// 클라이언트는 서버가 계산해 보낸 평균을 그대로 사용합니다.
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
                return Mathf.Clamp(Mathf.RoundToInt(_confirmedAverageScore), 0, MaximumScore);
            }

            return HasLocalReview ? LocalScore : AutoScore;
        }
    }

    /// <summary>서버가 계산한 평균입니다.</summary>
    public float AverageScore =>
        HasConfirmedScore ? _confirmedAverageScore : RoundScore;

    /// <summary>AI 점수의 최댓값입니다. <b>0.5점 단위</b>라 10 이 5점입니다 — 판정 규칙
    /// (<c>AiService/server.py</c>)은 측정으로 고른 0~10 눈금을 그대로 쓰고, 사람 평가와
    /// 같은 0~5점으로 읽을 때만 절반으로 봅니다(<see cref="AiScorePoints"/>).</summary>
    /// <remarks>AI 는 평가자 한 명으로 <b>서버가</b> 평균에 넣습니다. 이 클라이언트는
    /// 2301 로 받은 평균(<see cref="AverageScore"/>)을 그대로 쓰고 따로 더하지 않습니다.</remarks>
    public const int MaximumAiScore = 10;

    /// <summary>AI 판정이 아직 없음을 나타내는 값입니다. 0.5점 단위입니다.</summary>
    public int AiScore { get; private set; } = NotReviewed;

    public bool HasAiScore => AiScore >= 0;

    /// <summary>AI 점수를 사람 평가와 같은 0~5점으로 읽은 값입니다. 판정이 없으면 -1.</summary>
    public float AiScorePoints => HasAiScore ? AiScore * 0.5f : -1f;

    /// <summary>서버가 받아들여 방 전체에 알린(2305) 판정인지입니다. 이것만 평균에
    /// 들어갔으므로 화면에는 이것만 보여 줍니다 — 호스트는 판정을 직접 하므로, 서버가
    /// 늦었다고 거부한 판정도 로컬에는 <see cref="HasAiScore"/>로 남아 있을 수 있습니다.</summary>
    public bool HasConfirmedAiScore { get; private set; }

    /// <summary>AI가 주제를 알아봤다고 판정했는지입니다.</summary>
    public bool AiMatched { get; private set; }

    /// <summary>AI가 그림에서 실제로 알아본 것입니다. 비어 있을 수 있습니다.</summary>
    public string AiSeen { get; private set; } = string.Empty;

    /// <summary>AI 한 줄 평입니다.</summary>
    public string AiComment { get; private set; } = string.Empty;

    /// <summary>점수의 출처(<c>gms</c> · <c>mock</c> · <c>coverage</c>)입니다. 화면과
    /// 로그에서 "지금 보고 있는 점수가 진짜 AI 판정인가"를 구분하기 위해 남깁니다.</summary>
    public string AiSource { get; private set; } = string.Empty;

    /// <summary>순위와 대표작 선택에 들어가는 평균입니다. 서버가 확정한 값에는 AI 가
    /// 평가자 한 명으로 이미 들어 있습니다(판정이 없거나 늦으면 사람 평균만).</summary>
    public int CombinedRoundScore => RoundScore;

    /// <summary>AI 판정 결과를 반영합니다. <b>실패한 판정은 받지 않습니다</b> —
    /// 서버가 죽어서 0점인 것과 백지라서 0점인 것은 다른 사건이고, 실패를 0점으로
    /// 기록하면 그림을 아무도 본 적 없는데 순위가 바뀝니다.</summary>
    /// <returns>반영했으면 true.</returns>
    public bool ApplyAiVerdict(ArtworkVerdict verdict)
    {
        if (verdict == null || !verdict.IsSuccess)
        {
            return false;
        }

        AiScore = Mathf.Clamp(verdict.Score, 0, MaximumAiScore);
        AiMatched = verdict.Matched;
        AiSeen = verdict.Seen ?? string.Empty;
        AiComment = verdict.Comment ?? string.Empty;
        AiSource = verdict.Source ?? string.Empty;
        return true;
    }

    /// <summary>이 그림을 채점한 AI 평가자 페르소나의 이름입니다. 기기 내 판정기가 채점했거나
    /// 모르면 비어 있습니다.</summary>
    public string AiPersonaName { get; private set; } = string.Empty;

    /// <summary>서버가 알린(2305) 판정을 반영하고 확정으로 표시합니다.</summary>
    /// <param name="personaName">채점한 페르소나 이름. 없으면 null.</param>
    /// <returns>반영했으면 true.</returns>
    public bool ApplyConfirmedAiVerdict(ArtworkVerdict verdict, string personaName = null)
    {
        if (!ApplyAiVerdict(verdict))
        {
            return false;
        }

        HasConfirmedAiScore = true;
        AiPersonaName = personaName ?? string.Empty;
        return true;
    }

    /// <summary>이 클라이언트의 점수를 기록합니다. 아직 호스트 확정은 아닙니다.</summary>
    public void SubmitLocalReview(int score, string comment)
    {
        int clampedScore = Mathf.Clamp(score, 0, MaximumScore);
        string normalizedComment = comment ?? string.Empty;
        if (HasLocalReview && LocalScore == clampedScore &&
            string.Equals(LocalComment, normalizedComment, System.StringComparison.Ordinal))
            return;

        LocalScore = clampedScore;
        LocalComment = normalizedComment;
        IsLocalReviewSent = false;
        IsLocalReviewConfirmed = false;
    }

    /// <summary>제출을 서버로 보냈음을 기록합니다. 점수 자체는 바뀌지 않습니다.</summary>
    public void MarkLocalReviewSent()
    {
        if (HasLocalReview) IsLocalReviewSent = true;
    }

    /// <summary>서버 2301이 확정한 평균 점수와 댓글을 반영합니다.</summary>
    public bool ApplyConfirmedResult(
        float averageScore, System.Collections.Generic.IReadOnlyList<string> comments)
    {
        if (float.IsNaN(averageScore) || float.IsInfinity(averageScore)) return false;

        HasConfirmedScore = true;
        _confirmedAverageScore = Mathf.Clamp(averageScore, 0f, MaximumScore);
        if (comments == null || comments.Count == 0)
        {
            _confirmedComments = System.Array.Empty<string>();
        }
        else
        {
            string[] copy = new string[comments.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = comments[i] ?? string.Empty;
            _confirmedComments = System.Array.AsReadOnly(copy);
        }
        if (HasLocalReview) IsLocalReviewConfirmed = true;
        return true;
    }
}
