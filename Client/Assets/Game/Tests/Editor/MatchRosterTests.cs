using System;
using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// 매치 참가자 명단과 로컬 정체성 테스트입니다.
/// </summary>
/// <remarks>
/// 여기서 지키는 것은 <b>집과 이젤이 누구 것인가</b>입니다. 집은 참가자 명단 순서대로
/// 배정되고(<c>DrawingSliceBootstrap.BuildVillage</c>), 내 이젤은
/// <see cref="MatchDirector.LocalParticipantIndex"/>로 정해집니다. 이 둘이 클라이언트마다
/// 어긋나면 "내 그림이 남의 집에 걸리는" 증상이 나옵니다.
/// </remarks>
public sealed class MatchRosterTests
{
    [TearDown]
    public void TearDown() => MatchIdentity.ResetToOffline();

    private static RoomSnapshot Room(params (ulong playerId, ushort entityId, string nickname)[] rows)
    {
        List<RoomPlayer> players = new List<RoomPlayer>();
        foreach ((ulong playerId, ushort entityId, string nickname) in rows)
            players.Add(new RoomPlayer(playerId, entityId, nickname, false, 0u));
        return new RoomSnapshot(1UL, rows[0].playerId, 4,
            RoomState.Waiting, 1, false, "테스트 방", players);
    }

    private static UserSessionManager Session(ulong playerId)
    {
        UserSessionManager session = new UserSessionManager();
        session.SetLoggedIn(playerId, "테스터");
        return session;
    }

    // ------------------------------------------------------------ 정체성

    [Test]
    public void 기본은_싱글_라벨이다()
    {
        Assert.AreEqual(MatchIdentity.OfflineLocalLabel, MatchIdentity.LocalLabel);
        Assert.IsFalse(MatchIdentity.IsNetworked);
        Assert.IsTrue(MatchIdentity.IsLocal("Player"));
    }

    /// <summary>주인 없는 집의 라벨은 빈 문자열이다. 이걸 내 것으로 보면 안 된다.</summary>
    [TestCase(null)]
    [TestCase("")]
    public void 빈_라벨은_내_것이_아니다(string label)
    {
        Assert.IsFalse(MatchIdentity.IsLocal(label));
    }

    [Test]
    public void 방에_들어가면_라벨이_갈린다()
    {
        MatchIdentity.BindLocal("E7");

        Assert.AreEqual("E7", MatchIdentity.LocalLabel);
        Assert.IsTrue(MatchIdentity.IsNetworked);
        Assert.IsTrue(MatchIdentity.IsLocal("E7"));
        Assert.IsFalse(MatchIdentity.IsLocal("Player"), "싱글 라벨이 남아 있다.");
    }

    [Test]
    public void 빈_라벨로_결합하면_싱글로_되돌아간다()
    {
        MatchIdentity.BindLocal("E7");

        MatchIdentity.BindLocal(null);

        Assert.AreEqual(MatchIdentity.OfflineLocalLabel, MatchIdentity.LocalLabel);
        Assert.IsFalse(MatchIdentity.IsNetworked);
    }

    // ------------------------------------------------------------ 명단

    [Test]
    public void 싱글_기본_명단은_그대로다()
    {
        MatchDirector offline = MatchDirector.CreateOffline();

        Assert.AreEqual(4, offline.Participants.Count);
        Assert.AreEqual(0, offline.LocalParticipantIndex);
        Assert.AreEqual(MatchIdentity.OfflineLocalLabel, offline.LocalParticipant.Label);
    }

    [Test]
    public void 방_참가자로_명단을_만든다()
    {
        MatchDirector match = MatchDirector.CreateFromRoom(
            Room((10UL, 1, "가"), (20UL, 2, "나"), (30UL, 3, "다")), Session(20UL));

        Assert.AreEqual(3, match.Participants.Count);
        Assert.AreEqual("E1", match.Participants[0].Label);
        Assert.AreEqual("나", match.Participants[1].DisplayName);
        Assert.AreEqual(1, match.LocalParticipantIndex);
    }

    /// <summary>
    /// 같은 방을 누가 보든 참가자 <b>순서</b>는 같아야 한다. 집이 순서대로 배정되므로
    /// 순서가 어긋나면 사람마다 다른 집을 자기 집으로 여긴다.
    /// </summary>
    [Test]
    public void 순서는_모두에게_같고_로컬_위치만_다르다()
    {
        RoomSnapshot room = Room((10UL, 1, "가"), (20UL, 2, "나"), (30UL, 3, "다"), (40UL, 4, "라"));

        MatchDirector second = MatchDirector.CreateFromRoom(room, Session(20UL));
        MatchDirector fourth = MatchDirector.CreateFromRoom(room, Session(40UL));

        for (int i = 0; i < second.Participants.Count; i++)
        {
            Assert.AreEqual(second.Participants[i].Label, fourth.Participants[i].Label,
                $"{i}번 참가자의 라벨이 다르다.");
        }

        Assert.AreEqual(1, second.LocalParticipantIndex);
        Assert.AreEqual(3, fourth.LocalParticipantIndex);
    }

    [Test]
    public void 로컬_참가자는_한_명뿐이다()
    {
        MatchDirector match = MatchDirector.CreateFromRoom(
            Room((10UL, 1, "가"), (20UL, 2, "나"), (30UL, 3, "다")), Session(30UL));

        int localCount = 0;
        foreach (MatchParticipant participant in match.Participants)
            if (participant.IsLocalPlayer) localCount++;

        Assert.AreEqual(1, localCount);
    }

    /// <summary>EntityId가 없으면 집도 그림도 가질 수 없으므로 명단에서 뺀다.</summary>
    [Test]
    public void EntityId가_없는_참가자는_제외한다()
    {
        MatchDirector match = MatchDirector.CreateFromRoom(
            Room((10UL, 1, "가"), (20UL, 0, "아직"), (30UL, 3, "다")), Session(10UL));

        Assert.AreEqual(2, match.Participants.Count);
        Assert.AreEqual("E1", match.Participants[0].Label);
        Assert.AreEqual("E3", match.Participants[1].Label);
    }

    [Test]
    public void 명단에_없는_세션이면_로컬이_없다()
    {
        MatchDirector match = MatchDirector.CreateFromRoom(
            Room((10UL, 1, "가"), (20UL, 2, "나")), Session(99UL));

        Assert.IsNull(match.LocalParticipant);
        Assert.AreEqual(-1, match.LocalParticipantIndex);
    }

    [Test]
    public void 빈_명단은_거부한다()
    {
        Assert.Throws<ArgumentException>(
            () => new MatchDirector(new List<MatchParticipant>()));
        Assert.Throws<ArgumentNullException>(
            () => MatchDirector.CreateFromRoom(null, Session(1UL)));
    }
}
