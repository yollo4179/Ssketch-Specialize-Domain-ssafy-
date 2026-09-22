using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 한 매치(기본 3라운드)의 참가자 명단과 누적 점수를 관리합니다. <see cref="PhaseController"/>가
/// 소유합니다.
///
/// 라운드는 3단계로 진행됩니다.
/// 1. 밤 종료 — <see cref="LockOwnership"/>: 완전판 §3대로 "밤이 끝난 시점에 그림이 있던
///    집의 주인"을 확정합니다. 도둑맞은 그림의 점수는 100% 도둑이 가져가고, 어느 집에도
///    없는 그림은 §7.2 판정대로 아무도 가져가지 않습니다.
/// 2. 아침 — <see cref="UI_MorningReview"/>가 그림을 한 점씩 익명으로 보여주고
///    <see cref="PaintingReview.SubmitLocalReview"/>로 0~10점과 한줄평을 받습니다.
/// 3. 아침 종료 — <see cref="CommitRound"/>: 그림별 점수를 소유자에게 합산합니다.
/// </summary>
public sealed class MatchDirector
{
    /// <summary>기존 호출부를 위한 로컬 참가자 라벨입니다.</summary>
    public static string LocalPlayerLabel => MatchIdentity.LocalLabel;

    /// <summary>완전판 §1: 기본 3라운드(5라운드 선택 가능 — 아직 선택 UI 없음).</summary>
    public const int DefaultTotalRounds = 3;

    private readonly List<MatchParticipant> _participants;
    private readonly List<PaintingReview> _currentRound = new List<PaintingReview>();
    private readonly List<PaintingRoundArchive> _paintingArchive = new List<PaintingRoundArchive>();

    /// <summary>명단을 직접 넣습니다. 방에서 만들 때 쓰는 경로입니다.</summary>
    public MatchDirector(IReadOnlyList<MatchParticipant> participants)
    {
        if (participants == null || participants.Count == 0)
            throw new System.ArgumentException("참가자가 비어 있습니다.", nameof(participants));

        _participants = new List<MatchParticipant>(participants);
    }

    /// <summary>기존 동작 그대로인 싱글 기본 명단입니다.</summary>
    public MatchDirector() : this(CreateOfflineParticipants()) { }

    public IReadOnlyList<MatchParticipant> Participants => _participants;

    /// <summary>서버 PlayerId와 일치하는 참가자를 찾습니다.</summary>
    public MatchParticipant FindByPlayerIdentifier(ulong playerIdentifier)
    {
        if (playerIdentifier == 0) return null;
        for (int i = 0; i < _participants.Count; i++)
            if (_participants[i].PlayerIdentifier == playerIdentifier) return _participants[i];
        return null;
    }

    /// <summary>로컬 플레이어의 참가자입니다. 명단에 없으면 null입니다.</summary>
    public MatchParticipant LocalParticipant
    {
        get
        {
            for (int i = 0; i < _participants.Count; i++)
                if (_participants[i].IsLocalPlayer) return _participants[i];
            return null;
        }
    }

    /// <summary>
    /// 로컬 플레이어가 명단에서 몇 번째인지입니다. 없으면 -1입니다.
    /// </summary>
    /// <remarks>
    /// 집과 이젤이 명단 순서대로 배정되므로(<c>DrawingSliceBootstrap</c>), "내 집이 어느
    /// 방향인가"가 이 값으로 정해집니다. 싱글에서는 항상 0이었지만 방에서는 사람마다
    /// 다릅니다.
    /// </remarks>
    public int LocalParticipantIndex
    {
        get
        {
            for (int i = 0; i < _participants.Count; i++)
                if (_participants[i].IsLocalPlayer) return i;
            return -1;
        }
    }

    /// <summary>싱글/샌드박스용 기본 명단입니다. 아무도 조작하지 않는 라이벌 셋을 둡니다.</summary>
    public static MatchDirector CreateOffline() => new MatchDirector(CreateOfflineParticipants());

    /// <summary>
    /// 방 참가자로 명단을 만듭니다.
    /// </summary>
    /// <remarks>
    /// 라벨은 <see cref="MatchIdentity.LabelFor"/>가 EntityId로 만듭니다 — 서버가 방 안에서
    /// 발급한 값이라 모든 클라이언트가 같은 라벨을 얻습니다. 참가자 <b>순서는 서버가 준
    /// 순서를 그대로</b> 씁니다. 그래야 네 명이 각자 계산해도 집 배정이 일치합니다.
    ///
    /// EntityId가 아직 없는 참가자는 제외합니다. 그런 참가자는 집도 그림도 가질 수 없습니다.
    /// </remarks>
    public static MatchDirector CreateFromRoom(RoomSnapshot room, UserSessionManager session)
    {
        if (room == null) throw new System.ArgumentNullException(nameof(room));
        if (session == null) throw new System.ArgumentNullException(nameof(session));

        List<MatchParticipant> participants = new List<MatchParticipant>(room.Players.Count);
        for (int i = 0; i < room.Players.Count; i++)
        {
            RoomPlayer player = room.Players[i];
            if (player.EntityIdentifier == 0)
            {
                LogPrinter.LogWarning(
                    $"[Match] PlayerId {player.Id}에 EntityId가 없어 매치 명단에서 제외합니다.");
                continue;
            }

            participants.Add(new MatchParticipant(
                MatchIdentity.LabelFor(player.EntityIdentifier),
                string.IsNullOrWhiteSpace(player.Nickname) ? $"플레이어 {player.Id}" : player.Nickname,
                isLocalPlayer: session.IsMe(player.Id),
                playerIdentifier: player.Id));
        }

        return new MatchDirector(participants);
    }

    private static List<MatchParticipant> CreateOfflineParticipants() =>
        new List<MatchParticipant>
        {
            new MatchParticipant(MatchIdentity.OfflineLocalLabel, "나", isLocalPlayer: true),
            new MatchParticipant("Painter2", "화가 2", isLocalPlayer: false),
            new MatchParticipant("Painter3", "화가 3", isLocalPlayer: false),
            new MatchParticipant("Painter4", "화가 4", isLocalPlayer: false),
        };

    /// <summary>이번 라운드에 평가 대상인 그림들입니다. 밤이 끝날 때 채워지고 다음 라운드
    /// 밤이 끝날 때까지 유지됩니다. 완료된 기록은 <see cref="PaintingArchive"/>로 복사됩니다.</summary>
    public IReadOnlyList<PaintingReview> CurrentRoundPaintings => _currentRound;

    /// <summary>현재 평가 목록의 실제 그림에 기록된 라운드입니다. 아직 없으면 0입니다.</summary>
    public int CurrentPaintingRoundNumber
    {
        get
        {
            foreach (PaintingReview review in _currentRound)
                if (review?.Painting != null && review.Painting.RoundNumber > 0)
                    return review.Painting.RoundNumber;
            return 0;
        }
    }

    /// <summary>
    /// 완료된 라운드별 그림 기록입니다. 각 기록은 실제 비활성 Painting 오브젝트를 계속
    /// 참조하므로, 우수작 전시가 필요할 때 <see cref="Painting.ShowArchived"/>로 되살릴 수 있습니다.
    /// </summary>
    public IReadOnlyList<PaintingRoundArchive> PaintingArchive => _paintingArchive;

    public PaintingRoundArchive FindArchivedRound(int roundNumber)
    {
        foreach (PaintingRoundArchive archive in _paintingArchive)
            if (archive.RoundNumber == roundNumber) return archive;
        return null;
    }

    /// <summary>완전판 §2.1: 낮은 시간이 다 되거나 <b>전원이 준비 완료</b>하면 끝납니다.</summary>
    public bool AllReady
    {
        get
        {
            foreach (MatchParticipant participant in _participants)
            {
                if (!participant.IsReady)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public int ReadyCount
    {
        get
        {
            int count = 0;
            foreach (MatchParticipant participant in _participants)
            {
                if (participant.IsReady)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>낮이 시작될 때 호출합니다. 준비 상태는 라운드 안에서만 의미가 있습니다.
    ///
    /// <paramref name="readyRivals"/>는 아직 아무도 조작하지 않는 라이벌 3명을 곧바로 준비
    /// 완료로 두는 <b>프로토타입 임시 처리</b>입니다. 이들이 영영 준비하지 않으면 "전원 준비"
    /// 조건이 절대 성립하지 않아 조기 종료를 확인조차 할 수 없기 때문입니다. 멀티플레이가
    /// 붙으면 각 클라이언트가 자기 준비 상태를 보내오므로 이 인자는 사라집니다.</summary>
    public void ResetReady(bool readyRivals)
    {
        foreach (MatchParticipant participant in _participants)
        {
            participant.SetReady(!participant.IsLocalPlayer && readyRivals);
        }
    }

    /// <summary>
    /// 라운드가 시작될 때 전원을 준비 해제합니다. 멀티플레이 경로가 쓰는 형태입니다.
    /// </summary>
    /// <remarks>
    /// <see cref="ResetReady(bool)"/>와 달리 아무도 대신 준비시키지 않습니다. 실제
    /// 참가자가 각자 <see cref="SetReady"/>를 보내오기 때문입니다 — 여기서 자리표시자를
    /// 준비 완료로 두면 "전원 준비"가 즉시 성립해 낮이 시작하자마자 끝납니다.
    /// </remarks>
    public void ResetReady() => ResetReady(readyRivals: false);

    public void SetReady(string label, bool ready)
    {
        FindByLabel(label)?.SetReady(ready);
    }

    public MatchParticipant FindByLabel(string label)
    {
        if (string.IsNullOrEmpty(label))
        {
            return null;
        }

        foreach (MatchParticipant participant in _participants)
        {
            if (participant.Label == label)
            {
                return participant;
            }
        }

        return null;
    }

    public string DisplayNameOf(string label)
    {
        MatchParticipant participant = FindByLabel(label);
        return participant != null ? participant.DisplayName : label;
    }

    /// <summary>밤이 끝난 시점에 호출합니다. 씬에 남아 있는 그림들의 귀속을 확정하고
    /// 아침 평가 대상 목록을 만듭니다. 점수는 아직 합산하지 않습니다.</summary>
    public void LockOwnership(int roundNumber = 0)
    {
        _currentRound.Clear();

        // 씬 검색 순서는 보장되지 않습니다. 먼저 창작자별 후보를 하나로 정규화해야
        // 중복/고아 Painting이 평가 슬롯 수를 늘리거나 정상 작품을 밀어내지 않습니다.
        Dictionary<string, Painting> paintingsByArtist = new Dictionary<string, Painting>();

        foreach (Painting painting in
            Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            if (painting == null || painting.IsArchived) continue;
            // 라운드가 지정된 실제 게임 경로에서는 미지정(0) 그림도 받지 않습니다.
            // 0을 통과시키면 이전/고아 그림이 네 슬롯 중 하나를 차지할 수 있습니다.
            if (roundNumber > 0 && painting.RoundNumber != roundNumber) continue;

            string artistLabel = painting.OwnerLabel;
            if (FindByLabel(artistLabel) == null) continue;

            if (paintingsByArtist.TryGetValue(artistLabel, out Painting existing))
            {
                Painting preferred = PreferEvaluationPainting(existing, painting);
                paintingsByArtist[artistLabel] = preferred;
                LogPrinter.LogWarning(
                    $"[Match] {artistLabel}의 {roundNumber}라운드 그림이 중복되었습니다. " +
                    $"paintingId={preferred.PaintingId} 한 점만 평가합니다.");
                continue;
            }

            paintingsByArtist.Add(artistLabel, painting);
        }

        // 참가자 명단 순서로 만들면 FindObjectsByType의 비결정적 순서에 영향받지 않고,
        // 참가자당 정확히 한 점이라는 평가 계약도 이 경계에서 보장됩니다.
        foreach (MatchParticipant participant in _participants)
        {
            if (!paintingsByArtist.TryGetValue(participant.Label, out Painting painting))
                continue;

            // 완전판 §2.3: 소유권은 "마지막에 있었던 집의 주인". §7.1(2)이 "바닥에 떨어진
            // 그림도 마지막으로 있던 집의 주인에게"로 정리했으므로, 들고 도망치다 떨궈
            // CurrentHouse가 비어 있어도 LastHouse로 귀속시킨다(무주공산이 아니다).
            House house = painting.CurrentHouse != null ? painting.CurrentHouse : painting.LastHouse;
            string scoringLabel = house != null ? house.OwnerLabel : null;
            _currentRound.Add(new PaintingReview(
                painting, scoringLabel, ScorePainting(painting),
                ResolveArtistPlayerIdentifier(painting)));
        }
    }

    /// <summary>
    /// 같은 창작자의 중복 그림 중 네트워크 캔버스와 이어진 정상 작품을 우선합니다.
    /// 둘의 신뢰도가 같으면 ID가 작은 쪽을 골라 씬 검색 순서와 무관하게 결정합니다.
    /// </summary>
    private static Painting PreferEvaluationPainting(Painting left, Painting right)
    {
        bool leftNetworkCanvas =
            left.GetComponentInChildren<NetworkCanvasBinding>(true) != null;
        bool rightNetworkCanvas =
            right.GetComponentInChildren<NetworkCanvasBinding>(true) != null;

        if (leftNetworkCanvas != rightNetworkCanvas)
            return rightNetworkCanvas ? right : left;

        if (left.PaintingId == 0) return right;
        if (right.PaintingId == 0) return left;
        return right.PaintingId < left.PaintingId ? right : left;
    }

    /// <summary>
    /// 그림을 그린 사람의 PlayerId를 찾습니다. 없으면 0입니다.
    /// </summary>
    /// <remarks>
    /// 서버가 평가를 이 값으로 식별합니다(전용 패킷 2300/2301). 방 없이 도는 단독 씬은
    /// 참가자에게 PlayerId가 없어 0이 되고, 그 경우 제출 경로가 조용히 비활성화됩니다.
    /// </remarks>
    private ulong ResolveArtistPlayerIdentifier(Painting painting)
    {
        if (painting == null) return 0;

        MatchParticipant artist = FindByLabel(painting.OwnerLabel);
        return artist != null ? artist.PlayerIdentifier : 0;
    }

    /// <summary>
    /// 서버가 집계한 평가 결과를 이번 라운드 목록에 반영합니다.
    /// </summary>
    /// <remarks>
    /// 라운드 번호를 함께 보고 어긋나면 버립니다 — 라운드가 넘어간 뒤 도착한 확정을
    /// 그대로 반영하면 다음 라운드의 그림에 지난 라운드 점수가 붙습니다.
    /// </remarks>
    /// <returns>반영했으면 true입니다.</returns>
    public bool ApplyConfirmedReview(
        ulong artworkIdentifier, int currentRound, float averageScore,
        IReadOnlyList<string> comments, int activeRound)
    {
        if (artworkIdentifier == 0 || currentRound != activeRound) return false;

        foreach (PaintingReview review in _currentRound)
        {
            if (review.TargetPlayerIdentifier != artworkIdentifier) continue;
            return review.ApplyConfirmedResult(averageScore, comments);
        }

        return false;
    }

    /// <summary>아침이 끝날 때 호출합니다. 그림별 점수를 소유자에게 합산하고, 도둑질
    /// 성공 횟수를 기록합니다. 참가자마다 정확히 한 번씩 라운드 점수가 기록됩니다(0점이어도).</summary>
    public void CommitRound()
    {
        Dictionary<string, int> roundTotals = new Dictionary<string, int>();
        foreach (MatchParticipant participant in _participants)
        {
            roundTotals[participant.Label] = 0;
        }

        foreach (PaintingReview review in _currentRound)
        {
            string scoringLabel = review.ScoringLabel;
            if (string.IsNullOrEmpty(scoringLabel) || !roundTotals.ContainsKey(scoringLabel))
            {
                // 어느 집에도 없었거나 참가자가 아닌 소유주 — 아무도 가져가지 않는다.
                continue;
            }

            // 사람 점수(평균) + AI 판정. AI가 없으면 사람 점수만 들어갑니다 — AI 기능이
            // 꺼져 있을 때 점수가 달라지지 않아야 합니다.
            roundTotals[scoringLabel] += review.CombinedRoundScore;

            if (review.WasStolen)
            {
                FindByLabel(scoringLabel)?.RegisterTheft();
            }
        }

        foreach (MatchParticipant participant in _participants)
        {
            participant.AddRoundScore(roundTotals[participant.Label]);
        }
    }

    /// <summary>
    /// 정산이 끝난 현재 라운드의 평가·그림 정보를 보존하고 실제 그림은 숨깁니다.
    /// 같은 라운드를 재처리해도 기록과 오브젝트 수가 늘지 않습니다.
    /// </summary>
    public PaintingRoundArchive ArchiveCurrentRound(int roundNumber)
    {
        int paintingRound = CurrentPaintingRoundNumber;
        if (paintingRound > 0) roundNumber = paintingRound;

        PaintingRoundArchive existing = FindArchivedRound(roundNumber);
        if (existing != null) return existing;

        var reviews = new List<PaintingReview>(_currentRound);
        var archive = new PaintingRoundArchive(roundNumber, reviews);
        _paintingArchive.Add(archive);

        foreach (PaintingReview review in reviews)
            if (review?.Painting != null) review.Painting.Archive(roundNumber);

        return archive;
    }

    /// <summary>
    /// 누적 점수 내림차순 순위입니다.
    /// </summary>
    /// <remarks>
    /// 동점이면 마지막 라운드 점수 → 도둑질 횟수로 <b>표시 순서를</b> 정합니다. 이 순서는
    /// 목록을 그리기 위한 것이고 <b>우승자를 정하는 근거가 아닙니다</b> — 팀 결정 d6이
    /// 동점 처리를 데스매치로 정했기 때문입니다. 최상위가 동점인지는
    /// <see cref="RequiresDeathmatch"/>로 따로 물어야 합니다.
    /// </remarks>
    public List<MatchParticipant> Standings()
    {
        List<MatchParticipant> sorted = new List<MatchParticipant>(_participants);
        sorted.Sort(CompareForStanding);
        return sorted;
    }

    /// <summary>
    /// 1위가 누적 점수 동점입니까 (팀 결정 d6: 동점은 데스매치로 가립니다).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 이전 구현은 <c>마지막 라운드 점수 → 도둑질 횟수</c>로 <b>조용히</b> 1등을
    /// 정했습니다. d6이 데스매치로 정해진 뒤로는 그 침묵이 버그입니다 — 데스매치를
    /// 해야 하는 판이 그냥 끝나 버리고, 아무도 그 사실을 모릅니다.
    /// </para>
    /// <para>
    /// 데스매치 자체는 별도 모드이고 완전판이 밀레스톤 6으로 미뤄 둔 범위라 여기서
    /// 만들지 않습니다. 이 속성은 <b>그 필요를 드러내는 신호</b>이고, 데스매치가
    /// 만들어지면 그때 이 값을 보고 들어가면 됩니다. 그때까지는 화면이 "동점 — 데스매치
    /// 필요"를 보여주는 것이 조용히 잘못된 우승자를 발표하는 것보다 낫습니다.
    /// </para>
    /// </remarks>
    public bool RequiresDeathmatch
    {
        get
        {
            List<MatchParticipant> standings = Standings();
            return standings.Count >= 2
                && standings[0].TotalScore == standings[1].TotalScore;
        }
    }

    /// <summary>최상위 동점자 전원입니다. 동점이 아니면 1위 한 명만 들어 있습니다.</summary>
    public List<MatchParticipant> TopTied()
    {
        List<MatchParticipant> standings = Standings();
        List<MatchParticipant> tied = new List<MatchParticipant>();

        for (int i = 0; i < standings.Count; i++)
        {
            if (i > 0 && standings[i].TotalScore != standings[0].TotalScore) break;
            tied.Add(standings[i]);
        }

        return tied;
    }

    /// <summary>
    /// 표시용 1위입니다. 동점이면 <see cref="RequiresDeathmatch"/>가 true이므로
    /// 이 값만 보고 우승자를 발표해서는 안 됩니다.
    /// </summary>
    public MatchParticipant Winner
    {
        get
        {
            List<MatchParticipant> standings = Standings();
            return standings.Count > 0 ? standings[0] : null;
        }
    }

    private static int CompareForStanding(MatchParticipant a, MatchParticipant b)
    {
        int byTotal = b.TotalScore.CompareTo(a.TotalScore);
        if (byTotal != 0)
        {
            return byTotal;
        }

        int byLastRound = b.LastRoundScore.CompareTo(a.LastRoundScore);
        if (byLastRound != 0)
        {
            return byLastRound;
        }

        return b.TheftCount.CompareTo(a.TheftCount);
    }

    /// <summary>아직 사람이 아닌 참가자 3명을 대신하는 임시 채점 — 캔버스에서 붓이 닿은
    /// 픽셀 비율을 0~10점으로 환산합니다. 빈 캔버스가 0점이 되는 것은 의도된 동작입니다
    /// (완전판의 "백지 전략"은 허용되지만 점수를 보장하지는 않음).
    ///
    /// 예전에는 캔버스에 붙은 물감 자국 오브젝트(PaintStamp) 수를 셌지만, 붓질이 벡터
    /// 스트로크로 바뀌면서 그런 오브젝트 자체가 없어졌습니다. 칠한 넓이 기준이 오히려
    /// 원래 의도("많이 그릴수록 점수가 오른다")에 더 가깝습니다.</summary>
    private static int ScorePainting(Painting painting)
    {
        if (painting == null)
        {
            return 0;
        }

        PaintingSurface surface = painting.GetComponentInChildren<PaintingSurface>(true);
        if (surface == null)
        {
            return 0;
        }

        float normalized = surface.CoverageRatio / Mathf.Max(0.0001f, surface.CoverageForFullScore);
        return Mathf.Clamp(Mathf.RoundToInt(normalized * 10f), 0, 10);
    }
}

/// <summary>한 라운드가 끝난 뒤에도 유지되는 그림·평가 정보 묶음입니다.</summary>
public sealed class PaintingRoundArchive
{
    private readonly List<PaintingReview> _paintings;

    internal PaintingRoundArchive(int roundNumber, List<PaintingReview> paintings)
    {
        RoundNumber = roundNumber;
        _paintings = paintings ?? new List<PaintingReview>();
    }

    public int RoundNumber { get; }
    public IReadOnlyList<PaintingReview> Paintings => _paintings;

    /// <summary>현재 전시 중인 보관 그림을 모두 다시 숨깁니다.</summary>
    public void HideAll()
    {
        foreach (PaintingReview review in _paintings)
            if (review?.Painting != null) review.Painting.HideArchived();
    }
}
