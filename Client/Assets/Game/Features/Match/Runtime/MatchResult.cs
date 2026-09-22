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
        uint gameLoopId, IReadOnlyList<ServerFinalScoreEntry> scores,
        IReadOnlyList<ulong> deathmatchPlayers = null)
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

        var fighters = new List<ulong>();
        if (deathmatchPlayers != null)
        {
            for (int i = 0; i < deathmatchPlayers.Count; i++)
            {
                ulong fighter = deathmatchPlayers[i];
                if (!playerIds.Contains(fighter))
                    throw new ArgumentException(
                        $"순위에 없는 데스매치 참가자입니다: {fighter}",
                        nameof(deathmatchPlayers));
                fighters.Add(fighter);
            }
        }

        GameLoopId = gameLoopId;
        Scores = copy.AsReadOnly();
        DeathmatchPlayers = fighters.AsReadOnly();
    }

    public uint GameLoopId { get; }
    public IReadOnlyList<ServerFinalScoreEntry> Scores { get; }

    /// <summary>
    /// 서버가 고정한 데스매치 참가자 명단입니다. 데스매치가 없었으면 비어 있습니다.
    ///
    /// <b>순서는 경기 결과가 아닙니다.</b> 누가 이기고 졌는지는 오직
    /// <see cref="ServerFinalScoreEntry.Rank"/>로 읽습니다 — 이 명단은 "이 판이
    /// 데스매치로 갈렸다"는 사실과 그 대상이 누구였는지만 알려 줍니다.
    /// </summary>
    public IReadOnlyList<ulong> DeathmatchPlayers { get; }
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

    /// <summary>
    /// 한 라운드에 걸렸던 그림 한 점의 기록입니다. 엔딩에서 "1차·2차·3차에 무엇을
    /// 그렸고 몇 점이었나"를 되짚어 보여 주는 데 씁니다.
    /// </summary>
    /// <remarks>
    /// AI 결과는 진단용으로 남기지만 현재 점수와 대표작 선택에는 사람 평가 평균만 씁니다.
    /// </remarks>
    public sealed class RoundArtwork
    {
        public int Round;
        public Texture2D Texture;
        public string ArtistLabel;      // 그린 사람 (표시용 이름)
        public string ScoringLabel;     // 점수를 가져간 사람 (도둑질이면 다름)
        public bool WasStolen;
        public int HumanScore;          // 사람 평가 평균(0~5, 정수 반올림)
        public int AiScore;             // AI 판정 0~10, 없으면 -1
        public int TotalScore;          // 현재는 HumanScore와 같음
    }

    private static readonly List<RoundArtwork> _roundArtworks = new List<RoundArtwork>();

    /// <summary>라운드 순서대로 쌓인 그림 기록입니다. 엔딩이 그대로 훑어 그립니다.</summary>
    public static IReadOnlyList<RoundArtwork> RoundArtworks => _roundArtworks;

    /// <summary>라운드가 끝날 때 그림 한 점을 기록합니다. 인게임 씬을 떠나면 그림
    /// 오브젝트가 사라지므로 <b>그 전에</b> 떠 둔 사진을 받습니다.</summary>
    public static void AddRoundArtwork(RoundArtwork artwork)
    {
        if (artwork == null || artwork.Texture == null) return;

        // 같은 라운드·같은 그린이가 두 번 들어오면 뒤엣것으로 바꿉니다 — 재정산이
        // 돌아도 목록이 늘어나지 않아야 합니다.
        for (int index = 0; index < _roundArtworks.Count; index++)
        {
            RoundArtwork existing = _roundArtworks[index];
            if (existing.Round != artwork.Round ||
                existing.ArtistLabel != artwork.ArtistLabel)
            {
                continue;
            }

            if (existing.Texture != null && existing.Texture != artwork.Texture)
            {
                ReleaseTexture(existing.Texture);
            }

            _roundArtworks[index] = artwork;
            return;
        }

        _roundArtworks.Add(artwork);
    }
    private static readonly Dictionary<string, Artwork> _artworks = new Dictionary<string, Artwork>();
    /// <summary>
    /// 이 판의 우승자입니다. 없으면 null 이고, 엔딩은 발표 대신 안내 문구를 띄웁니다.
    /// </summary>
    /// <remarks>
    /// <b>서버가 확정한 판(<see cref="IsServerConfirmed"/>)에서는 서버만 봅니다.</b>
    /// 프로토콜이 "우승자는 Status=3인 Entries의 Rank=1 항목"이라고 못박습니다
    /// (<c>Server/docs/MATCH_RANKING_DEATHMATCH_PROTOCOL.md</c>). 클라이언트가 결투장에서
    /// 본 결과나 누적 점수로 다시 정하면 두 화면이 서로 다른 우승자를 발표할 수 있습니다 —
    /// 점수 집계가 어긋났을 때 실제로 그런 일이 있었습니다.
    ///
    /// 서버 판이 아닌 오프라인 매치만 예전처럼 결투 결과와 1위를 씁니다.
    /// </remarks>
    public static Entry Champion => IsServerConfirmed
        ? ServerRankedFirst
        : DeathmatchWinner ?? (RequiresDeathmatch ? null : Winner);

    /// <summary>
    /// 순위를 서버가 확정해 주었습니까. 오프라인 매치에서는 false 입니다.
    /// </summary>
    public static bool IsServerConfirmed { get; private set; }

    /// <summary>
    /// 서버가 1위로 확정한 항목입니다. <b>1위가 없거나 둘 이상이면 null 입니다</b> —
    /// 확정 통지에 공동 1위가 남아 있으면 그것은 아직 갈리지 않은 판이라, 아무나 골라
    /// 발표하느니 발표하지 않는 편이 맞습니다.
    /// </summary>
    private static Entry ServerRankedFirst
    {
        get
        {
            Entry first = null;
            for (int i = 0; i < Ranking.Count; i++)
            {
                if (Ranking[i].Rank != 1) continue;
                if (first != null) return null;
                first = Ranking[i];
            }
            return first;
        }
    }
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

    /// <summary>
    /// 결투장에서 본 승패를 성적표에 싣습니다. <b>오프라인 매치 전용입니다.</b>
    /// </summary>
    /// <remarks>
    /// 서버가 확정한 판에서는 아무것도 하지 않고 경고만 남깁니다. 승패를 정하는 것은
    /// 서버이고(2302 Rank), 클라이언트는 결과를 2303으로 제출할 뿐입니다. 여기서
    /// 덮어쓰면 서버가 내려 준 순위와 화면이 어긋납니다.
    /// </remarks>
    public static void SetDeathmatchOutcome(string winnerLabel, string loserLabel)
    {
        if (IsServerConfirmed)
        {
            LogPrinter.LogWarning(
                "[Match] 서버가 확정한 판의 우승자를 클라이언트가 덮어쓰려 했습니다. "
                + $"무시합니다 (winner={winnerLabel}). 결투 결과는 2303으로 제출해야 합니다.");
            return;
        }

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

    /// <summary>최고작이 나온 라운드입니다.</summary>
    public static int BestPaintingRound { get; private set; }

    /// <summary>최고작이 받은 사람 평가 평균입니다. 0~5이며 미제출자는 평균에서 제외됩니다
    /// (<see cref="PaintingReview.RoundScore"/>).</summary>
    public static float BestPaintingScore { get; private set; }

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
    public static void OfferBestPainting(Texture2D snapshot, string artist, float score, int round)
    {
        if (snapshot == null)
        {
            return;
        }

        if (BestPainting != null && score <= BestPaintingScore)
        {
            ReleaseTexture(snapshot);
            return;
        }

        if (BestPainting != null)
        {
            ReleaseTexture(BestPainting);
        }

        BestPainting = snapshot;
        BestPaintingArtist = artist;
        BestPaintingScore = score;
        BestPaintingRound = round;
    }

    /// <summary>매치가 끝날 때 순위를 확정합니다. 최고작 사진은 그대로 둡니다.</summary>
    /// <remarks>
    /// <b>오프라인 매치용입니다.</b> 서버가 내려 준 순위는
    /// <see cref="SetServerRanking"/>으로 실어야 우승자 판정이 서버를 따릅니다.
    /// </remarks>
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
        IsServerConfirmed = false;
    }

    /// <summary>
    /// 서버가 확정한 순위를 싣습니다. 이 뒤로 우승자는 <b>Rank=1 항목 하나뿐</b>이고,
    /// 클라이언트가 결투장에서 본 결과로 덮어쓸 수 없습니다.
    /// </summary>
    /// <param name="deathmatchPlayers">
    /// 서버가 고정한 데스매치 참가자 명단입니다. 비어 있으면 데스매치가 없던 판입니다.
    /// </param>
    /// <remarks>
    /// 데스매치 우승자·패자도 <b>명단이 아니라 등수로</b> 읽습니다. 프로토콜이 "순서
    /// 자체는 경기 결과가 아니다"라고 적어 두었습니다 — 명단의 첫 번째를 우승자로 읽으면
    /// 표시 순서를 승패로 오해하게 됩니다.
    ///
    /// 엔딩의 "사람 의자" 연출은 <b>데스매치 참가자 중 가장 낮은 등수</b>를 패자로 씁니다.
    /// </remarks>
    public static void SetServerRanking(
        List<Entry> ranking, int totalRounds, IReadOnlyList<ulong> deathmatchPlayers)
    {
        Ranking = ranking ?? new List<Entry>();
        TotalRounds = totalRounds;
        IsServerConfirmed = true;

        // 확정 통지에 공동 1위가 남아 있으면 아직 갈리지 않은 판입니다. Champion 이
        // null 을 돌려주고 엔딩은 발표 대신 안내 문구를 띄웁니다.
        int tiedAtTop = 0;
        for (int i = 0; i < Ranking.Count; i++) if (Ranking[i].Rank == 1) tiedAtTop++;

        int fighterCount = deathmatchPlayers != null ? deathmatchPlayers.Count : 0;

        // 데스매치가 끝난 뒤에도 "동점이었다"는 사실은 남깁니다 — 지우면 엔딩이 평범한
        // 우승과 결투 우승을 구분할 수 없습니다. 인원은 서버가 고정한 참가자 수입니다
        // (프로토콜의 DeathmatchPlayerCount = 최상위 동점자 수).
        RequiresDeathmatch = fighterCount > 0 || tiedAtTop > 1;
        TiedAtTopCount = Mathf.Max(fighterCount > 0 ? fighterCount : tiedAtTop, 1);

        DeathmatchWinner = null;
        DeathmatchLoserLabel = null;
        if (fighterCount == 0) return;

        Entry champion = Champion;
        Entry worst = null;
        bool championFought = false;
        for (int i = 0; i < fighterCount; i++)
        {
            Entry fighter = Ranking.Find(entry => entry.PlayerIdentifier == deathmatchPlayers[i]);
            if (fighter == null) continue;
            if (fighter == champion) championFought = true;
            if (worst == null || fighter.Rank > worst.Rank) worst = fighter;
        }

        // 1위가 결투에 나가지 않았다면 우리가 명단이나 등수를 잘못 읽은 것입니다.
        // 결투 연출을 세우지 않고 평범한 우승으로 둡니다.
        if (!championFought) return;

        DeathmatchWinner = champion;
        DeathmatchLoserLabel = worst != null && worst != champion ? worst.ActorLabel : null;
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
            ReleaseTexture(BestPainting);
            BestPainting = null;
        }

        BestPaintingArtist = null;
        BestPaintingScore = 0;
        BestPaintingRound = 0;
        Ranking = new List<Entry>();
        TotalRounds = 0;
        RequiresDeathmatch = false;
        TiedAtTopCount = 1;
        DeathmatchWinner = null;
        DeathmatchLoserLabel = null;
        IsServerConfirmed = false;
        foreach (Artwork art in _artworks.Values) if (art.Texture != null) ReleaseTexture(art.Texture);
        _artworks.Clear();
    }
    private static void ReleaseTexture(Texture2D texture)
    {
        if (Application.isPlaying) Object.Destroy(texture); else Object.DestroyImmediate(texture);
    }
}
