using System;
using System.Collections.Generic;
using NUnit.Framework;
using Random = UnityEngine.Random;

/// <summary>
/// 풍경 시드와 집기 중재 테스트입니다.
///
/// 둘 다 "여러 사람이 같은 것을 보는가"를 지키는 장치인데, 방식이 정반대입니다 —
/// 시드는 <b>통신 없이</b> 같은 결과를 만들고, 중재는 <b>서버가 정한</b> 결과를 따릅니다.
/// </summary>
public sealed class WorldSeedAndCarryTests
{
    [TearDown]
    public void TearDown()
    {
        WorldSeed.Clear();
        CarryArbiter.Clear();
    }

    private static List<float> Scatter(int count)
    {
        List<float> values = new List<float>(count);
        for (int i = 0; i < count; i++) values.Add(Random.Range(0f, 360f));
        return values;
    }

    // ------------------------------------------------------------- WorldSeed

    [Test]
    public void 서버_시드를_받고_0은_미정으로_본다()
    {
        WorldSeed.Bind(12345u);
        Assert.AreEqual(12345, WorldSeed.Current);
        Assert.IsTrue(WorldSeed.IsBound);

        WorldSeed.Bind(0u);
        Assert.AreEqual(WorldSeed.FallbackSeed, WorldSeed.Current);
        Assert.IsFalse(WorldSeed.IsBound);
    }

    /// <summary>같은 방에 있는 사람들이 같은 숲을 봐야 한다.</summary>
    [Test]
    public void 같은_시드면_같은_배치가_나온다()
    {
        WorldSeed.Bind(777u);

        List<float> first = null;
        List<float> second = null;
        WorldSeed.Run(WorldSeed.InGameDressing, () => first = Scatter(50));
        WorldSeed.Run(WorldSeed.InGameDressing, () => second = Scatter(50));

        CollectionAssert.AreEqual(first, second);
    }

    [Test]
    public void 시드가_다르면_배치도_다르다()
    {
        List<float> roomA = null;
        List<float> roomB = null;

        WorldSeed.Bind(777u);
        WorldSeed.Run(WorldSeed.InGameDressing, () => roomA = Scatter(50));
        WorldSeed.Bind(778u);
        WorldSeed.Run(WorldSeed.InGameDressing, () => roomB = Scatter(50));

        CollectionAssert.AreNotEqual(roomA, roomB);
    }

    /// <summary>구분자가 없으면 대기실과 인게임의 나무가 똑같은 자리에 선다.</summary>
    [Test]
    public void 대기실과_인게임은_다른_배치를_얻는다()
    {
        WorldSeed.Bind(777u);

        List<float> waiting = null;
        List<float> inGame = null;
        WorldSeed.Run(WorldSeed.WaitingRoomDressing, () => waiting = Scatter(50));
        WorldSeed.Run(WorldSeed.InGameDressing, () => inGame = Scatter(50));

        CollectionAssert.AreNotEqual(waiting, inGame);
    }

    /// <summary>
    /// 복원하지 않으면 배치 이후의 무기 탄퍼짐·이펙트까지 고정된 수열을 따르게 된다.
    /// </summary>
    [Test]
    public void 전역_난수_상태를_되돌린다()
    {
        Random.InitState(999);
        float expected = Random.Range(0f, 1f);

        Random.InitState(999);
        WorldSeed.Run(WorldSeed.InGameDressing, () => Scatter(100));

        Assert.AreEqual(expected, Random.Range(0f, 1f), 0.0001f);
    }

    [Test]
    public void 빌드가_실패해도_복원한다()
    {
        Random.InitState(555);
        float expected = Random.Range(0f, 1f);

        Random.InitState(555);
        Assert.Throws<InvalidOperationException>(() =>
            WorldSeed.Run(WorldSeed.InGameDressing, () => throw new InvalidOperationException()));

        Assert.AreEqual(expected, Random.Range(0f, 1f), 0.0001f);
    }

    // --------------------------------------------------------- CarryArbiter

    [Test]
    public void 중재자가_없으면_로컬에서_처리한다()
    {
        Assert.IsNull(CarryArbiter.Current);
        Assert.IsFalse(CarryArbiter.HandleGrab(null));
        Assert.IsFalse(CarryArbiter.HandleRelease(null));
    }

    private sealed class Fixture : IDisposable
    {
        public FakeNetworkClient Network = new FakeNetworkClient();
        public FakeRoomService Room = new FakeRoomService();
        public RoomEntityIdRegistry Entities;
        public WorldObjectService Objects;
        public NetworkedCarryArbiter Arbiter;
        public List<ushort> Granted = new List<ushort>();
        public int Revoked;
        public ushort Resolved = 1002;

        public Fixture()
        {
            Entities = new RoomEntityIdRegistry(Room);
            UserSessionManager session = new UserSessionManager();
            session.SetLoggedIn(2UL, "나나");
            Objects = new WorldObjectService(Network, Entities, Room, session);

            List<RoomPlayer> players = new List<RoomPlayer>
            {
                new RoomPlayer(1UL, 1, "P1", false, 0u),
                new RoomPlayer(2UL, 2, "P2", false, 0u)
            };
            Room.SetRoom(new RoomSnapshot(1UL, 1UL, 4,
                RoomState.Waiting, 1, false, "방", players));

            Network.Responder = request =>
            {
                WorldObjectCommandRequest command = (WorldObjectCommandRequest)request;
                return new WorldObjectCommandResponse(
                    PacketResultCode.Success, command.EntityIdentifier, command.Command);
            };

            Arbiter = new NetworkedCarryArbiter(
                Objects, _ => Resolved, Granted.Add, () => Revoked++,
                () => TimeSpan.FromSeconds(1));
        }

        public void Send(ushort id, ushort owner, ushort holder) =>
            Network.Receive(new WorldObjectChangedNotification(
                new WorldObjectRecord(id, WorldObjectKind.Painting, owner, holder,
                    WorldObjectProtocol.NoLocationSlot, WorldObjectFlags.None)));

        public void Dispose()
        {
            Arbiter?.Dispose();
            Objects?.Dispose();
            Entities?.Dispose();
        }
    }

    /// <summary>
    /// 요청 시점에 미리 잡으면, 두 사람이 동시에 집으려 한 순간 둘 다 자기 화면에서는
    /// 잡은 것으로 보인다. 그래서 확정 전에는 아무 일도 일어나지 않아야 한다.
    /// </summary>
    [Test]
    public void 요청만으로는_손에_들어오지_않는다()
    {
        using Fixture fixture = new Fixture();

        bool handled = fixture.Arbiter.HandleGrabRequest(null);

        Assert.IsTrue(handled, "중재자가 가로채야 한다.");
        Assert.AreEqual(1, fixture.Network.Sent.Count);
        Assert.AreEqual(WorldObjectCommand.PickUp,
            ((WorldObjectCommandRequest)fixture.Network.Sent[0]).Command);
        Assert.AreEqual(0, fixture.Granted.Count, "확정 전에 손에 들어왔다.");
    }

    [Test]
    public void 서버가_확정하면_손에_들어온다()
    {
        using Fixture fixture = new Fixture();
        fixture.Arbiter.HandleGrabRequest(null);

        fixture.Send(1002, owner: 2, holder: 2);

        Assert.AreEqual(1, fixture.Granted.Count);
        Assert.AreEqual(1002, fixture.Granted[0]);
    }

    [Test]
    public void 중복_확정에_두_번_붙지_않는다()
    {
        using Fixture fixture = new Fixture();

        fixture.Send(1002, owner: 2, holder: 2);
        fixture.Send(1002, owner: 2, holder: 2);

        Assert.AreEqual(1, fixture.Granted.Count);
    }

    [Test]
    public void 남이_가져가면_내_손에서_떠난다()
    {
        using Fixture fixture = new Fixture();
        fixture.Send(1002, owner: 2, holder: 2);

        fixture.Send(1002, owner: 2, holder: 1);

        Assert.AreEqual(1, fixture.Revoked);
    }

    [Test]
    public void 이미_남이_들고_있으면_요청하지_않는다()
    {
        using Fixture fixture = new Fixture();
        fixture.Send(1002, owner: 2, holder: 1);
        fixture.Network.Sent.Clear();

        bool handled = fixture.Arbiter.HandleGrabRequest(null);

        Assert.IsTrue(handled, "가로채기는 해야 한다 — 로컬에서 집으면 안 되므로.");
        Assert.AreEqual(0, fixture.Network.Sent.Count, "서버도 거절할 요청이라 보내지 않는다.");
    }

    [Test]
    public void 네트워크가_모르는_물건은_로컬로_넘기지_않는다()
    {
        using Fixture fixture = new Fixture();
        fixture.Resolved = 0;

        Assert.IsTrue(fixture.Arbiter.HandleGrabRequest(null),
            "네트워크 모드에서는 등록되지 않은 물건도 로컬 처리로 넘기지 않는다.");
        Assert.IsTrue(fixture.Arbiter.HandleReleaseRequest(null),
            "네트워크 모드에서는 등록되지 않은 물건을 로컬에서 놓지 않는다.");
        Assert.AreEqual(2, fixture.Arbiter.CommandsRejected);
        Assert.AreEqual(0, fixture.Network.Sent.Count);
    }

    [Test]
    public void Dispose_후에는_확정에_반응하지_않는다()
    {
        using Fixture fixture = new Fixture();

        fixture.Arbiter.Dispose();
        fixture.Send(1002, owner: 2, holder: 2);

        Assert.AreEqual(0, fixture.Granted.Count);
    }
}
