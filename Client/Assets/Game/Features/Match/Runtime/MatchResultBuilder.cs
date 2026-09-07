using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 엔딩 화면이 읽을 <see cref="MatchResult"/>를 채웁니다.
///
/// 두 시점에 나뉘어 호출됩니다.
/// 1. 라운드마다 아침이 끝날 때 — <see cref="CaptureRoundBest"/>로 그 라운드 최고작을
///    사진으로 떠 둡니다. 완전판 §3대로 아침이 끝나면 그림 오브젝트가 전부 파괴되므로,
///    <b>파괴 전에</b> 떠야 합니다.
/// 2. 매치가 끝날 때 — <see cref="BuildRanking"/>으로 순위를 굳힙니다.
///
/// 그림을 3D로 촬영하지 않는 이유: 붓질이 벡터 스트로크로 바뀌면서
/// <see cref="PaintingSurface.Texture"/>가 그려진 그림 그 자체입니다. 픽셀만 복사하면
/// 되고, 카메라·조명·렌더 요청이 필요 없습니다.
/// </summary>
public static class MatchResultBuilder
{
    /// <summary>
    /// 이번 라운드에서 가장 높은 점수를 받은 그림을 사진으로 떠 <see cref="MatchResult"/>에
    /// 후보로 냅니다. 지금까지의 최고점보다 낮으면 버려집니다.
    /// </summary>
    public static void CaptureRoundBest(MatchDirector match)
    {
        if (match == null)
        {
            return;
        }

        PaintingReview best = null;
        foreach (PaintingReview review in match.CurrentRoundPaintings)
        {
            if (review == null || review.Painting == null)
            {
                // 아침 사이에 파괴된 그림 — 뜰 수 있는 픽셀이 없습니다.
                continue;
            }

            if (best == null || review.TotalScore > best.TotalScore)
            {
                best = review;
            }
        }

        if (best == null)
        {
            return;
        }

        Texture2D snapshot = Snapshot(best.Painting);
        MatchResult.OfferBestPainting(
            snapshot, match.DisplayNameOf(best.ArtistLabel), best.TotalScore);
    }

    /// <summary>매치가 끝나는 순간 순위를 굳힙니다.</summary>
    public static void BuildRanking(MatchDirector match, int totalRounds)
    {
        var ranking = new List<MatchResult.Entry>();

        if (match != null)
        {
            foreach (MatchParticipant participant in match.Standings())
            {
                ranking.Add(new MatchResult.Entry
                {
                    Label = participant.DisplayName,
                    Score = participant.TotalScore,
                    IsLocalPlayer = participant.IsLocalPlayer,
                });
            }
        }

        MatchResult.SetRanking(ranking, totalRounds);
    }

    /// <summary>
    /// 캔버스 텍스처를 복사해 씬 전환에도 살아남는 사진 한 장을 만듭니다.
    /// 원본은 그림과 함께 파괴되므로 참조만 들고 가면 안 됩니다.
    /// </summary>
    private static Texture2D Snapshot(Painting painting)
    {
        PaintingSurface surface = painting.GetComponentInChildren<PaintingSurface>(true);
        Texture2D source = surface != null ? surface.Texture : null;
        if (source == null)
        {
            return null;
        }

        var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
        {
            filterMode = source.filterMode,
            wrapMode = TextureWrapMode.Clamp,
        };

        copy.SetPixels32(source.GetPixels32());
        copy.Apply(false, false);
        return copy;
    }
}
