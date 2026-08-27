using UnityEngine;

/// <summary>
/// 한 라운드에서 그림 한 점이 평가되는 동안의 상태입니다. 밤이 끝날 때 소유권이 확정되고
/// (<see cref="ScoringLabel"/>), 아침 평가에서 플레이어가 점수와 한줄평을 채웁니다.
///
/// 완전판 §3: 아침 평가에서 원작자(<see cref="ArtistLabel"/>)는 화면에 드러나지 않습니다 —
/// 이 데이터가 알고 있는 것과 UI가 보여주는 것은 별개입니다.
/// </summary>
public sealed class PaintingReview
{
    /// <summary>아직 플레이어가 평가하지 않았음을 나타내는 값입니다.</summary>
    public const int NotReviewed = -1;

    public PaintingReview(Painting painting, string scoringLabel, int autoScore)
    {
        Painting = painting;
        ArtistLabel = painting != null ? painting.OwnerLabel : string.Empty;
        ScoringLabel = scoringLabel;
        AutoScore = autoScore;
        PlayerScore = NotReviewed;
        PlayerComment = string.Empty;
    }

    public Painting Painting { get; }

    /// <summary>이 그림을 실제로 그린 사람입니다. 아침 화면에는 절대 표시하지 않습니다.</summary>
    public string ArtistLabel { get; }

    /// <summary>밤이 끝난 시점에 이 그림이 있던 집의 주인 — 점수를 가져갈 사람입니다.
    /// 비어 있으면 어느 집에도 없었다는 뜻이고, 그 경우 아무도 점수를 못 가져갑니다.</summary>
    public string ScoringLabel { get; }

    public bool WasStolen =>
        !string.IsNullOrEmpty(ScoringLabel) && ScoringLabel != ArtistLabel;

    /// <summary>아직 사람이 아닌 참가자 3명을 대신하는 임시 점수입니다(물감 자국 기반).
    /// 밀레스톤 4 이후에도 멀티플레이가 붙기 전까지는 이 값이 남습니다.</summary>
    public int AutoScore { get; }

    public int PlayerScore { get; private set; }

    public string PlayerComment { get; private set; }

    public bool HasPlayerReview => PlayerScore != NotReviewed;

    /// <summary>완전판 §3: 참가자 4명이 각자 0~10점을 매기므로 그림 한 점의 라운드 점수는
    /// 그 4개의 합입니다. 지금은 플레이어 1명만 실제로 매기고 나머지 3명은
    /// <see cref="AutoScore"/>로 대신합니다. 플레이어가 시간 안에 평가하지 못한 그림은
    /// 완전판 §7.2가 열어둔 "미평가 기본값" 자리라, 여기서는 자동 점수로 대신합니다.</summary>
    public int TotalScore
    {
        get
        {
            int playerRating = HasPlayerReview ? PlayerScore : AutoScore;
            return playerRating + AutoScore * 3;
        }
    }

    public void SubmitPlayerReview(int score, string comment)
    {
        PlayerScore = Mathf.Clamp(score, 0, 10);
        PlayerComment = comment ?? string.Empty;
    }
}
