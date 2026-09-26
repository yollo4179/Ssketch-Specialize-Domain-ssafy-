using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 엔딩 화면이 읽을 <see cref="MatchResult"/>를 채웁니다.
///
/// 두 시점에 나뉘어 호출됩니다.
/// 1. 라운드마다 EvaluateResult가 끝날 때 — <see cref="CaptureRoundBest"/>로 그 라운드
///    최고작을 사진으로 떠 둡니다. 원본은 인게임 씬에 비활성 보관됩니다.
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
        float bestScore = float.MinValue;

        foreach (PaintingReview review in match.CurrentRoundPaintings)
        {
            if (review == null || review.Painting == null)
            {
                // 아침 사이에 파괴된 그림 — 뜰 수 있는 픽셀이 없습니다.
                continue;
            }

            int total = review.CombinedRoundScore;
            float artworkScore = review.AverageScore;

            // 최고작은 서버가 확정한 사람 평가 평균(0~5)으로 고릅니다.
            if (best == null || artworkScore > bestScore)
            {
                best = review;
                bestScore = artworkScore;
            }

            MatchResult.OfferParticipantPainting(review.ArtistLabel, Snapshot(review.Painting),
                artworkScore, review.RoundNumber);

            // 엔딩에서 라운드별로 되짚어 보여 줄 기록입니다.
            MatchResult.AddRoundArtwork(new MatchResult.RoundArtwork
            {
                Round = review.RoundNumber,
                Texture = Snapshot(review.Painting),
                ArtistLabel = match.DisplayNameOf(review.ArtistLabel),
                ScoringLabel = string.IsNullOrEmpty(review.ScoringLabel)
                    ? string.Empty
                    : match.DisplayNameOf(review.ScoringLabel),
                WasStolen = review.WasStolen,
                HumanScore = review.RoundScore,
                // 서버가 받아들인(2305) 판정만 적습니다. 호스트 PC 에는 서버가 거부한
                // 판정도 남아 있어, 그대로 쓰면 호스트 엔딩에만 평균에 없는 AI 점수가 보입니다.
                AiScore = review.HasConfirmedAiScore ? review.AiScore : -1,
                TotalScore = total,
            });
        }

        if (best == null)
        {
            return;
        }

        // 최고작의 이름은 <b>그린 사람이 아니라 점수를 받는 사람</b>입니다.
        //
        // 훔친 그림도 밤이 끝난 시점의 집 주인에게 귀속됩니다. 그 그림이 평가를 잘 받아
        // 최고작이 되면 우승자는 훔쳐 온 사람이고, 엔딩도 그 이름을 불러야 순위표와
        // 어긋나지 않습니다. 귀속이 안 잡힌 그림(아무 집에도 안 들어간 경우)만 원작자로
        // 물러납니다.
        string bestOwner = string.IsNullOrEmpty(best.ScoringLabel)
            ? best.ArtistLabel : best.ScoringLabel;

        Texture2D snapshot = Snapshot(best.Painting);
        MatchResult.OfferBestPainting(
            snapshot, match.DisplayNameOf(bestOwner), bestScore, best.RoundNumber);
    }

    /// <summary>매치가 끝나는 순간 순위를 굳힙니다.</summary>
    public static void BuildRanking(MatchDirector match, int totalRounds)
    {
        var ranking = new List<MatchResult.Entry>();
        LogPrinter.Log(LogTag.Evaluation, $"[Evaluation][Final][ClientCalculated] rounds={totalRounds} " +
            $"count={match?.Participants.Count ?? 0}");

        if (match != null)
        {
            foreach (MatchParticipant participant in match.Standings())
            {
                LogPrinter.Log(LogTag.Evaluation,
                    $"[Evaluation][Final][ClientCalculated] playerId={participant.PlayerIdentifier} " +
                    $"name={participant.DisplayName} rounds={totalRounds} " +
                    $"roundScores=[{string.Join(", ", participant.RoundScores)}] " +
                    $"totalScore={participant.TotalScore}");
                ranking.Add(new MatchResult.Entry
                {
                    PlayerIdentifier = participant.PlayerIdentifier,
                    Label = participant.DisplayName,
                    ActorLabel = participant.Label,
                    SkinId = SkinFor(participant),
                    Score = participant.TotalScore,
                    IsLocalPlayer = participant.IsLocalPlayer,
                });
            }
        }

        // 동점 여부를 함께 싣습니다 (팀 결정 d6). 순위 목록만 넘기면 엔딩이 1위를
        // 그대로 우승자로 발표하고, 최상위가 동점인 판이 조용히 끝납니다.
        MatchResult.SetRanking(
            ranking, totalRounds,
            match != null && match.RequiresDeathmatch,
            match != null ? match.TopTied().Count : 1);

        // 성적표가 비어 있으면 엔딩이 안내 문구만 띄웁니다. 그 상태를 조용히 넘기지
        // 않습니다 — 명단이 비었다는 뜻이고, 원인은 여기서만 알 수 있습니다.
        if (ranking.Count == 0)
        {
            LogPrinter.LogWarning(
                "[Match] 성적표가 비었습니다. 참가자 명단이 비어 있습니다"
                + (match == null ? " (match 가 null)" : $" (참가자 {match.Participants.Count}명)"));
        }
        else
        {
            LogPrinter.Log(LogTag.Match, $"[Match] 성적표 {ranking.Count}명 / {totalRounds}라운드 · "
                + $"1위 {ranking[0].Label} {ranking[0].Score}점");
        }
    }

    /// <summary>
    /// 서버가 확정한 최종 누적 점수로 성적표를 만듭니다. 로컬 라운드 합산값은
    /// 사용하지 않습니다.
    /// </summary>
    public static bool BuildRankingFromServer(
        MatchDirector match, ServerFinalScoreSnapshot snapshot, int totalRounds)
    {
        if (match == null || snapshot == null) return false;
        if (snapshot.Scores.Count != match.Participants.Count)
        {
            LogPrinter.LogError(
                $"[Evaluation][Final][Server] 참가자 수 불일치: " +
                $"scores={snapshot.Scores.Count} participants={match.Participants.Count}");
            return false;
        }

        var ranking = new List<MatchResult.Entry>(snapshot.Scores.Count);
        for (int i = 0; i < snapshot.Scores.Count; i++)
        {
            ServerFinalScoreEntry score = snapshot.Scores[i];
            MatchParticipant participant = match.FindByPlayerIdentifier(score.PlayerIdentifier);
            if (participant == null)
            {
                LogPrinter.LogError(
                    $"[Evaluation][Final][Server] 명단에 없는 PlayerId입니다: " +
                    $"playerId={score.PlayerIdentifier}");
                return false;
            }

            ranking.Add(new MatchResult.Entry
            {
                PlayerIdentifier = participant.PlayerIdentifier,
                Label = participant.DisplayName,
                // 엔딩은 사람을 ActorLabel 로 찾습니다 — 대표작(ChampionArtwork)도,
                // 세울 캐릭터 모델(SkinId)도 여기서 오지 않으면 빈 채로 그려집니다.
                ActorLabel = participant.Label,
                SkinId = SkinFor(participant),
                Score = score.TotalScore,
                Rank = score.Rank,
                IsLocalPlayer = participant.IsLocalPlayer,
            });
        }

        ranking.Sort((left, right) =>
        {
            if (left.Rank != 0 && right.Rank != 0) return left.Rank.CompareTo(right.Rank);
            int byScore = right.Score.CompareTo(left.Score);
            return byScore != 0
                ? byScore
                : left.PlayerIdentifier.CompareTo(right.PlayerIdentifier);
        });

        // 우승자는 서버가 정합니다 — 여기서 점수로 다시 매기지 않습니다
        // (Server/docs/MATCH_RANKING_DEATHMATCH_PROTOCOL.md: "우승자는 Status=3인
        // Entries의 Rank=1 항목이다").
        MatchResult.SetServerRanking(ranking, totalRounds, snapshot.DeathmatchPlayers);

        MatchResult.Entry champion = MatchResult.Champion;
        if (champion == null)
        {
            // 확정 통지인데 1위가 없거나 둘 이상입니다. 성적표는 그대로 두고 — 점수와
            // 등수는 서버가 준 그대로 맞습니다 — 우승자만 발표하지 않습니다.
            LogPrinter.LogWarning(
                $"[Evaluation][Final][Server] 확정 순위에 단독 1위가 없습니다. " +
                $"loop={snapshot.GameLoopId} count={ranking.Count} " +
                $"rank1={MatchResult.TiedAtTopCount}명");
            return true;
        }

        LogPrinter.Log(LogTag.Evaluation,
            $"[Evaluation][Final][ServerConfirmed] loop={snapshot.GameLoopId} " +
            $"rounds={totalRounds} count={ranking.Count} " +
            $"winnerPlayerId={champion.PlayerIdentifier} winnerScore={champion.Score:R} " +
            $"deathmatch={snapshot.DeathmatchPlayers.Count}명");
        return true;
    }

    /// <summary>
    /// 캔버스 텍스처를 복사해 씬 전환에도 살아남는 사진 한 장을 만듭니다.
    /// 원본은 인게임 씬을 떠날 때 사라지므로 참조만 들고 가면 안 됩니다.
    /// </summary>
    private static uint SkinFor(MatchParticipant participant)
    {
        // Reading a result must not initialize services or create a GameInstance.
        var instance = Object.FindFirstObjectByType<GameInstance>();
        var room = instance != null ? instance.Services?.Room?.Current : null;
        if (room != null)
            foreach (var player in room.Players)
                if (player.Id == participant.PlayerIdentifier) return player.SkinId;
        return 0;
    }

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
