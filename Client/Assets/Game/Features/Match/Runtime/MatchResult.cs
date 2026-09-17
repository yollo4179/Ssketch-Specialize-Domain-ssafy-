using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 서버가 확정한 한 플레이어의 최종 누적 점수입니다.
/// 향후 최종 점수 패킷 DTO는 이 모델로 변환한 뒤 게임 로직에 전달합니다.
/// </summary>
public sealed class ServerFinalScoreEntry
{
    public ServerFinalScoreEntry(ulong playerIdentifier, float totalScore, byte rank = 0)
    {
        if (playerIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(playerIdentifier));
        if (float.IsNaN(totalScore) || float.IsInfinity(totalScore) || totalScore < 0f)
            throw new ArgumentOutOfRangeException(nameof(totalScore));

        PlayerIdentifier = playerIdentifier;
        TotalScore = totalScore;
        Rank = rank;
    }

    public ulong PlayerIdentifier { get; }
    public float TotalScore { get; }
    public byte Rank { get; }
}

/// <summary>
/// 패킷 명칭과 무관하게 게임 로직이 소비하는 서버 권위 최종 점수 스냅샷입니다.
/// </summary>
public sealed class ServerFinalScoreSnapshot
{
    public ServerFinalScoreSnapshot(
        uint gameLoopId, IReadOnlyList<ServerFinalScoreEntry> scores)
    {
        if (gameLoopId == 0) throw new ArgumentOutOfRangeException(nameof(gameLoopId));
        if (scores == null) throw new ArgumentNullException(nameof(scores));
        if (scores.Count == 0)
            throw new ArgumentException("최종 점수 목록이 비어 있습니다.", nameof(scores));

        var copy = new List<ServerFinalScoreEntry>(scores.Count);
        var playerIds = new HashSet<ulong>();
        for (int i = 0; i < scores.Count; i++)
        {
            ServerFinalScoreEntry score = scores[i] ??
                throw new ArgumentException("최종 점수 항목이 null입니다.", nameof(scores));
            if (!playerIds.Add(score.PlayerIdentifier))
                throw new ArgumentException(
                    $"중복된 최종 점수 PlayerId입니다: {score.PlayerIdentifier}", nameof(scores));
            copy.Add(score);
        }

        GameLoopId = gameLoopId;
        Scores = copy.AsReadOnly();
    }

    public uint GameLoopId { get; }
    public IReadOnlyList<ServerFinalScoreEntry> Scores { get; }
}

/// <summary>
/// 매치가 끝났을 때의 성적표입니다. 씬을 넘어가면 인게임 오브젝트가 전부 사라지므로,
/// 엔딩 씬이 읽을 수 있도록 <b>정적</b>으로 들고 갑니다.
///
/// 네트워크 매치의 순위는 서버 최종 점수 스냅샷으로 만들고, 오프라인 매치만
/// <see cref="MatchDirector.Standings"/>의 로컬 누적 점수를 사용합니다.
///
/// 우승작은 <b>매치 전체에서 가장 높은 점수를 받은 그림 한 점</b>입니다. 순위 1등의
/// 그림이 아닐 수 있습니다 — 누적 점수는 세 라운드의 합이라 한 점의 최고작과 갈릴 수
/// 있고, 액자에 걸 그림으로는 최고작이 맞습니다.
/// </summary>
public static class MatchResult
{
    public sealed class Entry
    {
        public ulong PlayerIdentifier;
        public byte Rank;
        public string Label;          // 화면에 보일 이름 (예: "나", "화가 2")
        public float Score;           // 서버가 확정한 누적 점수
        public bool IsLocalPlayer;
        public string ActorLabel;
        public uint SkinId;
    }

    public sealed class Artwork
    {
        public Texture2D Texture;
        public float AverageScore;
        public int Round;
    }
    private static readonly Dictionary<string, Artwork> _artworks = new Dictionary<string, Artwork>();
    public static Entry Champion => DeathmatchWinner ?? (RequiresDeathmatch ? null : Winner);
    public static string DeathmatchLoserLabel { get; private set; }
    public static Artwork ChampionArtwork => Champion != null && Champion.ActorLabel != null &&
        _artworks.TryGetValue(Champion.ActorLabel, out Artwork art) ? art : null;

    public static void OfferParticipantPainting(string actorLabel, Texture2D texture, float average, int round)
    {
        if (texture == null) return;
        if (string.IsNullOrEmpty(actorLabel)) { ReleaseTexture(texture); return; }
        if (_artworks.TryGetValue(actorLabel, out Artwork previous))
        {
            if (previous.AverageScore >= average) { ReleaseTexture(texture); return; }
            if (previous.Texture != null) ReleaseTexture(previous.Texture);
        }
        _artworks[actorLabel] = new Artwork { Texture = texture, AverageScore = average, Round = round };
    }

    public static void SetDeathmatchOutcome(string winnerLabel, string loserLabel)
    {
        DeathmatchWinner = string.IsNullOrEmpty(winnerLabel) ? null : Ranking.Find(entry => entry.ActorLabel == winnerLabel);
        DeathmatchLoserLabel = DeathmatchWinner != null && loserLabel != winnerLabel &&
            !string.IsNullOrEmpty(loserLabel) && Ranking.Exists(entry => entry.ActorLabel == loserLabel) ? loserLabel : null;
    }

    /// <summary>등수 순으로 정렬된 결과. 비어 있으면 엔딩 씬이 안내 문구만 띄웁니다.</summary>
    public static List<Entry> Ranking { get; private set; } = new List<Entry>();

    public static int TotalRounds { get; private set; }

    /// <summary>매치 최고점 그림을 떠 둔 사진. 없으면 null입니다.</summary>
    public static Texture2D BestPainting { get; private set; }

    /// <summary>최고작을 그린 사람의 표시 이름. 사진이 없으면 비어 있습니다.</summary>
    public static string BestPaintingArtist { get; private set; }

    /// <summary>최고작이 받은 점수입니다. 참가자들이 각자 매긴 점수의 평균이라
    /// 0~10 범위입니다 — 팀 결정 d4에 따라 미제출자는 평균에서 제외됩니다
    /// (<see cref="PaintingReview.RoundScore"/>).</summary>
    public static int BestPaintingScore { get; private set; }

    /// <summary>
    /// 표시용 1위입니다. <see cref="RequiresDeathmatch"/>가 true면 <b>이 값만 보고
    /// 우승자를 발표해서는 안 됩니다.</b>
    /// </summary>
    public static Entry Winner => Ranking.Count > 0 ? Ranking[0] : null;

    /// <summary>
    /// 최상위가 누적 점수 동점입니까 (팀 결정 d6: 동점은 데스매치로 가립니다).
    /// </summary>
    /// <remarks>
    /// 이것을 싣지 않았을 때 실제로 이런 화면이 나왔습니다 — 1·2·3위가 모두 5점인데
    /// "우승 — 화가 2"로 선언. 조용히 잘못된 우승자를 발표하는 것이 d6이 막으려던
    /// 바로 그 상황입니다.
    /// </remarks>
    public static bool RequiresDeathmatch { get; private set; }

    /// <summary>최상위 동점자 수입니다. 동점이 아니면 1입니다.</summary>
    public static int TiedAtTopCount { get; private set; }

    /// <summary>
    /// 동점을 결투장에서 가린 결과입니다. 결투를 하지 않았으면 null 입니다.
    /// </summary>
    /// <remarks>
    /// <see cref="RequiresDeathmatch"/>는 <b>점수가 동점이었다</b>는 사실이라 결투가
    /// 끝나도 그대로 둡니다 — 그 판이 어떻게 끝났는지를 지우면 엔딩이 평범한 우승과
    /// 결투 우승을 구분할 수 없습니다. 우승자는 이 값으로 따로 싣습니다.
    /// </remarks>
    public static Entry DeathmatchWinner { get; private set; }

    /// <summary>결투장에서 마지막까지 남은 사람을 싣습니다.</summary>
    /// <param name="displayName">화면에 띄울 이름입니다.</param>
    /// <param name="isLocalPlayer">이 클라이언트가 이겼습니까.</param>
    public static void SetDeathmatchWinner(string displayName, bool isLocalPlayer)
    {
        if (string.IsNullOrEmpty(displayName))
        {
            // 이름 없는 우승자를 싣느니 결투를 안 한 것으로 둡니다 — 엔딩이 빈칸을
            // "우승 — "으로 그리는 것보다 동점 사실을 그대로 알리는 편이 낫습니다.
            DeathmatchWinner = null;
            return;
        }

        float score = Ranking.Count > 0 ? Ranking[0].Score : 0f;
        ulong playerIdentifier = 0;
        for (int i = 0; i < Ranking.Count; i++)
        {
            if (Ranking[i].Label != displayName) continue;
            playerIdentifier = Ranking[i].PlayerIdentifier;
            break;
        }
        DeathmatchWinner = new Entry
        {
            PlayerIdentifier = playerIdentifier,
            Label = displayName,
            Score = score,
            IsLocalPlayer = isLocalPlayer,
        };
    }

    /// <summary>
    /// 라운드마다 최고작 후보를 갱신합니다 — 지금까지의 최고점보다 높을 때만 사진을
    /// 새로 뜹니다. 보관 그림도 인게임 씬을 떠날 때 사라지므로 그 전에 불러야 합니다.
    /// </summary>
    public static void OfferBestPainting(Texture2D snapshot, string artist, int score)
    {
        if (snapshot == null)
        {
            return;
        }

        if (BestPainting != null && score <= BestPaintingScore)
        {
            Object.Destroy(snapshot);
            return;
        }

        if (BestPainting != null)
        {
            Object.Destroy(BestPainting);
        }

        BestPainting = snapshot;
        BestPaintingArtist = artist;
        BestPaintingScore = score;
    }

    /// <summary>매치가 끝날 때 순위를 확정합니다. 최고작 사진은 그대로 둡니다.</summary>
    public static void SetRanking(
        List<Entry> ranking, int totalRounds,
        bool requiresDeathmatch = false, int tiedAtTopCount = 1)
    {
        Ranking = ranking ?? new List<Entry>();
        DeathmatchWinner = null;
        DeathmatchLoserLabel = null;
        TotalRounds = totalRounds;
        RequiresDeathmatch = requiresDeathmatch;
        TiedAtTopCount = tiedAtTopCount;
    }

    /// <summary>
    /// 다시 시작할 때 호출합니다. 떠 둔 사진도 함께 버립니다.
    /// </summary>
    /// <param name="reason">
    /// 왜 비우는지입니다. <b>정당한 호출은 반드시 적어 주세요.</b>
    /// </param>
    /// <remarks>
    /// 사유 없이 채워진 성적표를 비우면 경고와 호출 스택이 남습니다. 이 값은 씬을 건너기
    /// 위해 정적이라, 엔딩이 읽기 전에 누가 비우면 화면에는 "결과가 없습니다"로만 보이고
    /// 원인이 드러나지 않기 때문입니다.
    ///
    /// 실제로 그 일이 있었습니다 — <c>PhaseController.Instance</c>는 없으면 새로 만들고
    /// 그 <c>Awake</c>가 이 메서드를 부르는데, 씬을 떠난 뒤 정리 코드가 <c>Instance</c>를
    /// 건드려 방금 만든 성적표를 지웠습니다. 그래서
    /// <see cref="PhaseController.Current"/>가 생겼습니다.
    /// </remarks>
    public static void Clear(string reason = null)
    {
        // 이미 만들어진 성적표를 지우는 것은 대개 실수입니다. 이 정적 값은 씬을 건너기
        // 위한 것이라, 엔딩이 읽기 전에 누가 비우면 "결과가 없습니다"로만 보이고 원인이
        // 드러나지 않습니다. 그래서 그 순간의 호출 경로를 남깁니다.
        if (Ranking.Count > 0 && string.IsNullOrEmpty(reason))
        {
            LogPrinter.LogWarning(
                $"[Match] 사유 없이 성적표({Ranking.Count}명)를 비웁니다. 엔딩이 읽기 전이면 버그입니다."
                + "\n" + StackTraceUtility.ExtractStackTrace());
        }

        if (BestPainting != null)
        {
            Object.Destroy(BestPainting);
            BestPainting = null;
        }

        BestPaintingArtist = null;
        BestPaintingScore = 0;
        Ranking = new List<Entry>();
        TotalRounds = 0;
        RequiresDeathmatch = false;
        TiedAtTopCount = 1;
        DeathmatchWinner = null;
        DeathmatchLoserLabel = null;
        foreach (Artwork art in _artworks.Values) if (art.Texture != null) ReleaseTexture(art.Texture);
        _artworks.Clear();
    }
    private static void ReleaseTexture(Texture2D texture)
    {
        if (Application.isPlaying) Object.Destroy(texture); else Object.DestroyImmediate(texture);
    }
}
