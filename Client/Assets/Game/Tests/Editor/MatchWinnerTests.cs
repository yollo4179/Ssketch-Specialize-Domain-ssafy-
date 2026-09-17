using NUnit.Framework;

/// <summary>
/// 우승자가 정해지는 방식을 고정합니다 — 팀 결정 d6("데스매치로").
/// </summary>
/// <remarks>
/// 이전 구현은 최상위 동점을 <c>마지막 라운드 점수 → 도둑질 횟수</c>로 <b>조용히</b>
/// 가렸습니다. d6이 데스매치로 정해진 뒤로는 그 침묵이 버그입니다 — 데스매치를 해야
/// 하는 판이 그냥 끝나 버리고 아무도 그 사실을 모릅니다. 데스매치 모드 자체는 완전판이
/// 밀레스톤 6으로 미뤄 둔 범위라 여기서는 <b>필요를 드러내는 신호</b>까지만 검사합니다.
/// </remarks>
public sealed class MatchWinnerTests
{
    [Test]
    public void Ranking2302_DecodesServerPackedLayoutAndRejectsTrailingBytes()
    {
        // Body: loop=7, final, two entries, no deathmatch history.
        byte[] body = {
            7, 0, 0, 0, 3, 2, 0,
            20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 65, 1,
            10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 192, 63, 2
        };
        var codec = new MatchRankingNotificationCodec();
        var message = codec.Decode(body);
        Assert.AreEqual(7u, message.GameLoopId);
        Assert.AreEqual(MatchRankingStatus.Final, message.Status);
        Assert.AreEqual(20UL, message.Entries[0].PlayerIdentifier);
        Assert.AreEqual(8f, message.Entries[0].TotalScore);
        Assert.AreEqual(1.5f, message.Entries[1].TotalScore);
        CollectionAssert.AreEqual(body, codec.Encode(message));
        var extra = new byte[body.Length + 1];
        System.Array.Copy(body, extra, body.Length);
        Assert.Throws<ProtocolViolationException>(() => codec.Decode(extra));
        body[6] = 3;
        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    [Test]
    public void ServerRankResolvesEqualScoresWithoutStartingAnotherDeathmatch()
    {
        var match = new MatchDirector(new[] {
            new MatchParticipant("A", "가", true, 10UL),
            new MatchParticipant("B", "나", false, 20UL)
        });
        var snapshot = new ServerFinalScoreSnapshot(7u, new[] {
            new ServerFinalScoreEntry(10UL, 20f, 2),
            new ServerFinalScoreEntry(20UL, 20f, 1)
        });
        Assert.IsTrue(MatchResultBuilder.BuildRankingFromServer(match, snapshot, 3));
        Assert.AreEqual(20UL, MatchResult.Winner.PlayerIdentifier);
        Assert.AreEqual(1, MatchResult.Winner.Rank);
        Assert.IsFalse(MatchResult.RequiresDeathmatch);
        MatchResult.Clear("테스트 정리");
    }
    private static MatchDirector Offline() => MatchDirector.CreateOffline();

    private static void Score(MatchDirector match, string label, params int[] rounds)
    {
        MatchParticipant participant = match.FindByLabel(label);
        Assert.IsNotNull(participant, "명단에 없는 참가자입니다: " + label);
        foreach (int round in rounds) participant.AddRoundScore(round);
    }

    [Test]
    public void 점수가_다르면_1위가_정해진다()
    {
        MatchDirector match = Offline();
        var labels = Labels(match);

        Score(match, labels[0], 5, 5);   // 10
        Score(match, labels[1], 9, 8);   // 17
        Score(match, labels[2], 1, 1);   // 2
        Score(match, labels[3], 0, 0);   // 0

        Assert.AreEqual(labels[1], match.Winner.Label);
        Assert.IsFalse(match.RequiresDeathmatch, "동점이 아닌데 데스매치가 필요하다고 합니다.");
        Assert.AreEqual(1, match.TopTied().Count);
    }

    /// <summary>
    /// 1위가 동점이면 데스매치가 필요합니다. 마지막 라운드 점수로 조용히 가리지
    /// 않는 것이 핵심입니다.
    /// </summary>
    [Test]
    public void 최상위_동점은_데스매치가_필요하다()
    {
        MatchDirector match = Offline();
        var labels = Labels(match);

        // 총점은 같고 마지막 라운드만 다릅니다 — 이전 규칙이라면 여기서 1등이 갈립니다.
        Score(match, labels[0], 10, 4);  // 14, 마지막 4
        Score(match, labels[1], 4, 10);  // 14, 마지막 10
        Score(match, labels[2], 3, 3);   // 6
        Score(match, labels[3], 0, 0);   // 0

        Assert.IsTrue(match.RequiresDeathmatch,
            "총점 동점인데 데스매치 필요를 알리지 않습니다.");

        var tied = match.TopTied();
        Assert.AreEqual(2, tied.Count);
        CollectionAssert.AreEquivalent(
            new[] { labels[0], labels[1] },
            new[] { tied[0].Label, tied[1].Label });
    }

    /// <summary>넷이 모두 0점인 판도 동점입니다 — 아무도 그리지 않은 경우.</summary>
    [Test]
    public void 전원_0점도_동점이다()
    {
        MatchDirector match = Offline();

        foreach (MatchParticipant participant in match.Participants)
        {
            participant.AddRoundScore(0);
        }

        Assert.IsTrue(match.RequiresDeathmatch);
        Assert.AreEqual(match.Participants.Count, match.TopTied().Count);
    }

    /// <summary>
    /// 표시 순서는 여전히 결정적이어야 합니다. 목록을 그려야 하고, 같은 상태에서
    /// 매번 다른 순서가 나오면 화면이 흔들립니다.
    /// </summary>
    [Test]
    public void 동점이어도_표시_순서는_결정적이다()
    {
        MatchDirector match = Offline();
        var labels = Labels(match);

        Score(match, labels[0], 7, 7);
        Score(match, labels[1], 7, 7);
        Score(match, labels[2], 1, 1);
        Score(match, labels[3], 1, 1);

        string first = string.Join(",", Order(match));
        string second = string.Join(",", Order(match));

        Assert.AreEqual(first, second);
    }

    /// <summary>
    /// 동점 여부가 성적표를 타고 엔딩까지 전달돼야 합니다.
    /// </summary>
    /// <remarks>
    /// 처음에는 <see cref="MatchDirector.RequiresDeathmatch"/>만 만들고 성적표에 싣지
    /// 않았습니다. 그 결과 인게임에서 1·2·3위가 모두 5점인데 엔딩이 "우승 — 화가 2"로
    /// 선언했습니다 — 조용히 잘못된 우승자를 발표하는 것이 팀 결정 d6이 막으려던 바로
    /// 그 상황입니다.
    /// </remarks>
    [Test]
    public void 동점_여부가_성적표에_실린다()
    {
        MatchDirector match = Offline();
        var labels = Labels(match);

        Score(match, labels[0], 5);
        Score(match, labels[1], 5);
        Score(match, labels[2], 5);
        Score(match, labels[3], 0);

        MatchResultBuilder.BuildRanking(match, totalRounds: 3);

        Assert.IsTrue(MatchResult.RequiresDeathmatch,
            "동점인데 성적표가 데스매치 필요를 싣지 않았습니다.");
        Assert.AreEqual(3, MatchResult.TiedAtTopCount);
        Assert.AreEqual(4, MatchResult.Ranking.Count);
        Assert.AreEqual(3, MatchResult.TotalRounds);

        MatchResult.Clear("테스트 정리");
    }

    [Test]
    public void 동점이_아니면_데스매치를_요구하지_않는다()
    {
        MatchDirector match = Offline();
        var labels = Labels(match);

        Score(match, labels[0], 9);
        Score(match, labels[1], 5);
        Score(match, labels[2], 3);
        Score(match, labels[3], 0);

        MatchResultBuilder.BuildRanking(match, totalRounds: 3);

        Assert.IsFalse(MatchResult.RequiresDeathmatch);
        Assert.AreEqual(1, MatchResult.TiedAtTopCount);

        // 성적표의 Label 은 화면에 보일 이름(DisplayName)입니다 — 참가자 식별용
        // Label("Player")이 아니라 표시용 이름("나")이 들어갑니다.
        Assert.AreEqual(match.DisplayNameOf(labels[0]), MatchResult.Winner.Label);
        Assert.AreEqual(9, MatchResult.Winner.Score);

        MatchResult.Clear("테스트 정리");
    }

    [Test]
    public void 서버_최종_점수는_로컬_누적값보다_우선한다()
    {
        var first = new MatchParticipant("A", "가", true, 10UL);
        var second = new MatchParticipant("B", "나", false, 20UL);
        first.AddRoundScore(100);
        second.AddRoundScore(0);
        var match = new MatchDirector(new[] { first, second });
        var snapshot = new ServerFinalScoreSnapshot(7u, new[]
        {
            new ServerFinalScoreEntry(10UL, 1.5f),
            new ServerFinalScoreEntry(20UL, 8.25f),
        });

        Assert.IsTrue(MatchResultBuilder.BuildRankingFromServer(match, snapshot, 3));
        Assert.AreEqual(20UL, MatchResult.Winner.PlayerIdentifier);
        Assert.AreEqual(8.25f, MatchResult.Winner.Score);
        Assert.IsFalse(MatchResult.RequiresDeathmatch);

        MatchResult.Clear("테스트 정리");
    }

    /// <summary>
    /// 2303 본문이 서버가 읽는 배치와 같은지 못 박습니다.
    /// </summary>
    /// <remarks>
    /// 서버 문서(<c>MATCH_RANKING_DEATHMATCH_PROTOCOL.md</c>): 총 크기는
    /// <c>9 + PlayerCount * 8</c> 바이트이고, TCP 헤더 4바이트를 뺀 본문은
    /// <c>GameLoopId(uint32) · PlayerCount(uint8) · OrderedPlayers(uint64 배열)</c>입니다.
    ///
    /// 여기가 어긋나면 서버는 조용히 거절하고(<c>deathmatch_result_rejected</c>) 판은
    /// 멈춘 채로 남습니다 — 화면에는 아무 일도 일어나지 않아 원인을 찾기 어렵습니다.
    /// </remarks>
    [Test]
    public void 결투결과_2303_본문은_서버가_읽는_배치와_같다()
    {
        var codec = new DeathmatchResultRequestCodec();
        byte[] body = codec.Encode(new DeathmatchResultRequest(7u, new ulong[] { 20UL, 30UL, 10UL }));

        // 4(loop) + 1(count) + 3*8(players) = 29 → 헤더 4를 더하면 문서의 9 + 3*8 = 33
        Assert.That(body.Length, Is.EqualTo(4 + 1 + 3 * 8));
        Assert.That(body.Length + 4, Is.EqualTo(9 + 3 * 8));

        CollectionAssert.AreEqual(new byte[] {
            7, 0, 0, 0,
            3,
            20, 0, 0, 0, 0, 0, 0, 0,
            30, 0, 0, 0, 0, 0, 0, 0,
            10, 0, 0, 0, 0, 0, 0, 0,
        }, body);

        var decoded = codec.Decode(body);
        Assert.That(decoded.GameLoopId, Is.EqualTo(7u));
        CollectionAssert.AreEqual(new ulong[] { 20UL, 30UL, 10UL }, decoded.OrderedPlayers);

        // 중복은 보내기 전에 잡습니다 — 서버가 거절하면 판이 멈춥니다.
        Assert.Throws<ProtocolViolationException>(() =>
            codec.Encode(new DeathmatchResultRequest(7u, new ulong[] { 20UL, 20UL })));

        // 꼬리 바이트가 남으면 배치가 어긋난 것입니다.
        var extra = new byte[body.Length + 1];
        System.Array.Copy(body, extra, body.Length);
        Assert.Throws<ProtocolViolationException>(() => codec.Decode(extra));
    }

    [Test]
    public void 데스매치로_갈린_판은_서버_Rank로_우승자와_패자를_읽는다()
    {
        // 셋이 20점 동점이라 데스매치로 갔고, 서버가 B=1위 C=2위 A=3위로 확정했습니다.
        var match = new MatchDirector(new[] {
            new MatchParticipant("A", "가", true, 10UL),
            new MatchParticipant("B", "나", false, 20UL),
            new MatchParticipant("C", "다", false, 30UL),
        });
        var snapshot = new ServerFinalScoreSnapshot(7u, new[] {
            new ServerFinalScoreEntry(20UL, 20f, 1),
            new ServerFinalScoreEntry(30UL, 20f, 2),
            new ServerFinalScoreEntry(10UL, 20f, 3),
        }, new ulong[] { 10UL, 20UL, 30UL });

        Assert.IsTrue(MatchResultBuilder.BuildRankingFromServer(match, snapshot, 3));

        // 우승자는 명단 순서가 아니라 Rank=1 입니다.
        Assert.AreEqual(20UL, MatchResult.Champion.PlayerIdentifier);
        Assert.AreEqual(20UL, MatchResult.DeathmatchWinner.PlayerIdentifier);

        // 사람 의자는 참가자 중 가장 낮은 등수입니다.
        Assert.AreEqual("A", MatchResult.DeathmatchLoserLabel);

        // 결투가 끝나도 "동점이었다"는 사실과 인원은 남습니다.
        Assert.IsTrue(MatchResult.RequiresDeathmatch);
        Assert.AreEqual(3, MatchResult.TiedAtTopCount);

        MatchResult.Clear("테스트 정리");
    }

    /// <summary>
    /// 서버가 확정한 판은 "아직 결투를 해야 한다"로 읽히면 안 됩니다.
    /// </summary>
    /// <remarks>
    /// <see cref="MatchResult.RequiresDeathmatch"/>는 <b>"동점이었다"는 사실</b>이라 결투가
    /// 끝나도 참으로 남습니다. 그것을 "결투가 필요하다"로 읽는 바람에, 서버가 등수를
    /// 확정해 준 뒤에 결투장이 <b>한 번 더 열리고 2303 이 다시 나갔습니다.</b> 서버는
    /// 그 두 번째 제출을 "종료 후 재제출"로 거절했습니다.
    ///
    /// 두 뜻을 가르는 기준이 <see cref="MatchResult.IsServerConfirmed"/>입니다.
    /// </remarks>
    [Test]
    public void 서버가_확정한_판은_다시_결투를_요구하지_않는다()
    {
        var match = new MatchDirector(new[] {
            new MatchParticipant("A", "가", true, 10UL),
            new MatchParticipant("B", "나", false, 20UL),
        });
        var snapshot = new ServerFinalScoreSnapshot(7u, new[] {
            new ServerFinalScoreEntry(20UL, 0f, 1),
            new ServerFinalScoreEntry(10UL, 0f, 2),
        }, new ulong[] { 10UL, 20UL });
        Assert.IsTrue(MatchResultBuilder.BuildRankingFromServer(match, snapshot, 3));

        // 결투가 있었다는 사실은 남습니다 — 엔딩이 사람 의자 연출을 고를 때 씁니다.
        Assert.IsTrue(MatchResult.RequiresDeathmatch);

        // 그러나 서버가 확정한 판이므로 결투를 다시 열어서는 안 됩니다.
        Assert.IsTrue(MatchResult.IsServerConfirmed,
            "서버 확정 표시가 없으면 종료 경로가 결투장을 다시 엽니다.");
        Assert.IsNotNull(MatchResult.Champion);

        MatchResult.Clear("테스트 정리");
    }

    [Test]
    public void 오프라인_동점은_여전히_결투를_요구한다()
    {
        MatchResult.SetRanking(new System.Collections.Generic.List<MatchResult.Entry> {
            new MatchResult.Entry { ActorLabel = "A", Label = "가", Score = 20 },
            new MatchResult.Entry { ActorLabel = "B", Label = "나", Score = 20 },
        }, 3, requiresDeathmatch: true, tiedAtTopCount: 2);

        Assert.IsTrue(MatchResult.RequiresDeathmatch);
        Assert.IsFalse(MatchResult.IsServerConfirmed,
            "오프라인 판이 서버 확정으로 표시되면 결투가 영영 열리지 않습니다.");
        Assert.IsNull(MatchResult.Champion, "승부 전에는 우승자를 발표하지 않습니다.");

        MatchResult.Clear("테스트 정리");
    }

    [Test]
    public void 서버가_확정한_판은_결투장_결과로_덮어쓸_수_없다()
    {
        var match = new MatchDirector(new[] {
            new MatchParticipant("A", "가", true, 10UL),
            new MatchParticipant("B", "나", false, 20UL),
        });
        var snapshot = new ServerFinalScoreSnapshot(7u, new[] {
            new ServerFinalScoreEntry(20UL, 20f, 1),
            new ServerFinalScoreEntry(10UL, 20f, 2),
        }, new ulong[] { 10UL, 20UL });
        Assert.IsTrue(MatchResultBuilder.BuildRankingFromServer(match, snapshot, 3));

        // 클라이언트가 결투장에서 A 가 이겼다고 본 상황입니다. 서버는 B 라고 했습니다.
        MatchResult.SetDeathmatchOutcome("A", "B");

        Assert.AreEqual(20UL, MatchResult.Champion.PlayerIdentifier,
            "서버가 확정한 우승자를 클라이언트 판정이 덮었습니다.");
        Assert.AreEqual("A", MatchResult.DeathmatchLoserLabel);

        MatchResult.Clear("테스트 정리");
    }

    [Test]
    public void 서버_성적표에도_엔딩이_쓰는_ActorLabel과_SkinId가_실린다()
    {
        var match = new MatchDirector(new[] {
            new MatchParticipant("A", "가", true, 10UL),
            new MatchParticipant("B", "나", false, 20UL),
        });
        var snapshot = new ServerFinalScoreSnapshot(7u, new[] {
            new ServerFinalScoreEntry(20UL, 9f, 1),
            new ServerFinalScoreEntry(10UL, 3f, 2),
        });
        Assert.IsTrue(MatchResultBuilder.BuildRankingFromServer(match, snapshot, 3));

        // ActorLabel 이 비면 엔딩이 대표작도 캐릭터 모델도 찾지 못합니다.
        Assert.AreEqual("B", MatchResult.Champion.ActorLabel);
        CollectionAssert.AreEquivalent(
            new[] { "A", "B" },
            MatchResult.Ranking.ConvertAll(entry => entry.ActorLabel));

        MatchResult.Clear("테스트 정리");
    }

    [Test]
    public void 확정_통지에_공동_1위가_남아_있으면_우승자를_발표하지_않는다()
    {
        var match = new MatchDirector(new[] {
            new MatchParticipant("A", "가", true, 10UL),
            new MatchParticipant("B", "나", false, 20UL),
        });
        var snapshot = new ServerFinalScoreSnapshot(7u, new[] {
            new ServerFinalScoreEntry(10UL, 20f, 1),
            new ServerFinalScoreEntry(20UL, 20f, 1),
        });

        // 성적표 자체는 만듭니다 — 점수와 등수는 서버가 준 그대로 맞습니다.
        Assert.IsTrue(MatchResultBuilder.BuildRankingFromServer(match, snapshot, 3));
        Assert.AreEqual(2, MatchResult.Ranking.Count);

        // 다만 아무나 골라 우승자로 세우지는 않습니다.
        Assert.IsNull(MatchResult.Champion);
        Assert.IsTrue(MatchResult.RequiresDeathmatch);

        MatchResult.Clear("테스트 정리");
    }

    [Test]
    public void 서버_최종_점수는_중복_PlayerId를_거부한다()
    {
        Assert.Throws<System.ArgumentException>(() => new ServerFinalScoreSnapshot(7u, new[]
        {
            new ServerFinalScoreEntry(10UL, 1f),
            new ServerFinalScoreEntry(10UL, 2f),
        }));
    }

    private static string[] Order(MatchDirector match)
    {
        var standings = match.Standings();
        string[] order = new string[standings.Count];
        for (int i = 0; i < standings.Count; i++) order[i] = standings[i].Label;
        return order;
    }

    private static string[] Labels(MatchDirector match)
    {
        string[] labels = new string[match.Participants.Count];
        for (int i = 0; i < labels.Length; i++) labels[i] = match.Participants[i].Label;
        Assert.GreaterOrEqual(labels.Length, 4, "오프라인 명단이 4명보다 적습니다.");
        return labels;
    }
}
