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
///    <see cref="PaintingReview.SubmitPlayerReview"/>로 0~10점과 한줄평을 받습니다.
/// 3. 아침 종료 — <see cref="CommitRound"/>: 그림별 점수를 소유자에게 합산합니다.
/// </summary>
public sealed class MatchDirector
{
    /// <summary>싱글 프로토타입에서 실제로 조작되는 플레이어의 식별자입니다.
    /// House/Painting의 ownerLabel과 대조됩니다.</summary>
    public static string LocalPlayerLabel { get; private set; } = "Player";

    public void UseRoomParticipants(RoomSnapshot room, ulong selfPlayerId)
    {
        _participants.Clear();
        LocalPlayerLabel = "Player:" + selfPlayerId;
        var players = new List<RoomPlayer>(room.Players);
        players.Sort((a, b) => a.Id.CompareTo(b.Id));
        foreach (var player in players)
            _participants.Add(new MatchParticipant("Player:" + player.Id, player.Nickname, player.Id == selfPlayerId));
    }

    /// <summary>완전판 §1: 기본 3라운드(5라운드 선택 가능 — 아직 선택 UI 없음).</summary>
    public const int DefaultTotalRounds = 3;


    private readonly List<MatchParticipant> _participants;
    private readonly List<PaintingReview> _currentRound = new List<PaintingReview>();

    public MatchDirector()
    {
        LocalPlayerLabel = "Player";
        _participants = new List<MatchParticipant>
        {
            new MatchParticipant(LocalPlayerLabel, "나", isLocalPlayer: true),
        };
    }

    public IReadOnlyList<MatchParticipant> Participants => _participants;

    /// <summary>이번 라운드에 평가 대상인 그림들입니다. 밤이 끝날 때 채워지고 다음 라운드
    /// 밤이 끝날 때까지 유지됩니다(아침이 끝나 그림 오브젝트가 파괴된 뒤에도 기록은 남음).</summary>
    public IReadOnlyList<PaintingReview> CurrentRoundPaintings => _currentRound;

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
    public void LockOwnership()
    {
        _currentRound.Clear();

        foreach (Painting painting in
            Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            // 완전판 §2.3: 소유권은 "마지막에 있었던 집의 주인". §7.1(2)이 "바닥에 떨어진
            // 그림도 마지막으로 있던 집의 주인에게"로 정리했으므로, 들고 도망치다 떨궈
            // CurrentHouse가 비어 있어도 LastHouse로 귀속시킨다(무주공산이 아니다).
            House house = painting.CurrentHouse != null ? painting.CurrentHouse : painting.LastHouse;
            string scoringLabel = house != null ? house.OwnerLabel : null;
            _currentRound.Add(new PaintingReview(
                painting, scoringLabel, ScorePainting(painting)));
        }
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

            roundTotals[scoringLabel] += review.TotalScore;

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

    /// <summary>누적 점수 내림차순 순위입니다. 동점이면 완전판 §7.2가 MVP 대체안으로 제시한
    /// 순서(마지막 라운드 점수 → 도둑질 횟수)로 가릅니다. 완전판의 본래 타이브레이크인
    /// 데스매치는 밀레스톤 6으로 미뤄져 있습니다.</summary>
    public List<MatchParticipant> Standings()
    {
        List<MatchParticipant> sorted = new List<MatchParticipant>(_participants);
        sorted.Sort(CompareForStanding);
        return sorted;
    }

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
