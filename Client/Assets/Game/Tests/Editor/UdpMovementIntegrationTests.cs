using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 실제 UDP 소켓으로 클라이언트와 명세 기반 더미 서버를 관통 검증합니다.
/// </summary>
/// <remarks>
/// 앞선 테스트들은 코덱과 서비스를 각각 떼어 봤습니다. 여기서는 로컬 상태가
/// <see cref="PlayerMovementService.PublishLocalState"/>에서 출발해 진짜 datagram이 되어
/// 나가고, 서버가 명세대로 읽고, 30Hz snapshot으로 돌아와 원격 버퍼에 쌓이는 전 구간을
/// 한 번에 봅니다. 서버는 클라이언트 codec을 쓰지 않으므로, 통과한다는 것은
/// <b>클라이언트가 혼자 틀린 규격을 쓰고 있지 않다</b>는 뜻입니다.
///
/// <para>
/// <b>지금은 전부 건너뜁니다 — 검사하는 경로가 제품에서 사라졌습니다.</b>
/// <c>cc92e38 "feat: integrate host-authoritative input movement"</c>가 3003/3004
/// (클라이언트 권위 좌표 업로드)를 기본 <c>MessageRegistry</c>에서 빼면서, 이 파일의
/// 여섯 테스트가 모두 <c>Unregistered message type: UpdateCharacterStateRequest</c>로
/// 실패합니다. <c>PacketModels.cs</c>가 그 제거를 의도된 것으로 기록하고 있으므로
/// (enum/codec은 과거 캡처 fixture 때문에만 남김), 등록을 되살리는 것은 답이 아닙니다.
/// </para>
/// <para>
/// <b>그렇다고 지우지도 않았습니다.</b> 위 문단이 약속하는 "클라이언트가 혼자 틀린
/// 규격을 쓰고 있지 않다"는 보장이 <b>새 경로(3101/3104)에는 아직 없습니다</b> —
/// <c>HostAuthorityProtocolTests</c>와 <c>HostAuthorityServiceTests</c>는 가짜 인메모리
/// 클라이언트를 쓰고, 실제 소켓을 관통하는 이동 검증은 이 파일뿐이었습니다. 파일을
/// 지우면 그 공백이 조용해지고, 와이어 규격이 어긋나도 인게임에서야 드러납니다.
/// </para>
/// <para>
/// 남은 작업: <c>UdpSpecCompliantTestServer</c>를 3101을 읽고 3104를 보내는 형태로
/// 다시 만들고 여섯 테스트를 그 위로 이식하는 것. 이동 담당 범위이며,
/// <c>Docs/Project/Dev/EVALUATION_ROUND_CONTRACT.md</c>에 기록해 두었습니다.
/// </para>
/// </remarks>
[Ignore("검사 대상인 3003/3004 경로가 cc92e38에서 제거됐습니다. 3101/3104 소켓 검증으로 "
    + "이식하기 전까지 건너뜁니다 — 지우지 않는 이유는 클래스 주석에 있습니다.")]
public sealed class UdpMovementIntegrationTests
{
    private UdpSpecCompliantTestServer _server;
    private IUdpNetworkClient _udp;
    private FakeRoomService _room;
    private RoomEntityIdRegistry _entities;
    private PlayerMovementService _service;
    private float _now;

    [SetUp]
    public void SetUp()
    {
        _now = 100f;
        _server = new UdpSpecCompliantTestServer(broadcast: false);

        _udp = NetworkClientFactory.CreateUdp(new NetworkLimits(
            UdpPacketHeader.RecommendedMaxPayloadSize,
            UdpPacketHeader.RecommendedMaxDatagramSize));
        NetworkTestPump.Run(_udp, () => _udp.ConnectAsync(
            new NetworkEndpoint("127.0.0.1", _server.Port, TimeSpan.FromSeconds(2))));

        _room = new FakeRoomService();
        _entities = new RoomEntityIdRegistry(_room);

        UserSessionManager session = new UserSessionManager();
        session.SetLoggedIn(1UL, "나나");
        _service = new PlayerMovementService(_udp, _entities, _room, session, 30f, () => _now);

        _room.SetRoom(Room(1UL, 2UL));
    }

    [TearDown]
    public void TearDown()
    {
        _service?.Dispose();
        _entities?.Dispose();
        if (_udp != null) NetworkTestPump.Run(_udp, () => _udp.DisposeAsync().AsTask(), 2000);
        _server?.Dispose();
    }

    [Test]
    public void 보낸_상태를_서버가_명세대로_읽는다()
    {
        _service.PublishLocalState(new CharacterState(
            new Vector3(12f, 3f, -4f), 90f, new Vector3(1f, 0f, 2f),
            CharacterStateFlags.Grounded | CharacterStateFlags.Sprinting,
            CharacterActionState.Emote, 7, 555u));

        Assert.IsTrue(_server.WaitForDatagrams(1), "서버가 datagram을 받지 못했다.");

        CollectionAssert.IsEmpty(_server.ProtocolViolations,
            "서버가 명세 위반으로 판정했다: " + string.Join(" / ", _server.ProtocolViolations));

        UdpSpecCompliantTestServer.ReceivedDatagram datagram = _server.ReceivedDatagrams[0];
        Assert.AreEqual(51, datagram.Raw.Length, "명세상 3003 datagram은 51바이트다.");
        Assert.AreEqual(3003, datagram.PacketId);
        Assert.AreNotEqual(0u, datagram.Sequence, "헤더 sequence가 실려 나가지 않았다.");

        Assert.IsTrue(_server.TryGetEntity(1, out UdpSpecCompliantTestServer.EntityState state));
        Assert.AreEqual(12f, state.PositionX, 0.001f);
        Assert.AreEqual(3f, state.PositionY, 0.001f);
        Assert.AreEqual(-4f, state.PositionZ, 0.001f);
        Assert.AreEqual(90f, state.Yaw, 0.001f);
        Assert.AreEqual(2f, state.VelocityZ, 0.001f);
        Assert.AreEqual((ushort)3, state.Flags, "Grounded|Sprinting = 3");
        Assert.AreEqual((byte)CharacterActionState.Emote, state.ActionState);
        Assert.AreEqual((ushort)7, state.ActionSequence);
        Assert.AreEqual(555u, state.ActionStartTick);
    }

    [Test]
    public void 서버는_Entity별_최신_상태만_들고_있는다()
    {
        _service.PublishLocalState(Moving(1f));
        Assert.IsTrue(_server.WaitForDatagrams(1));

        _now += 1f;
        _service.PublishLocalState(Moving(2f));
        Assert.IsTrue(_server.WaitForDatagrams(2));

        _server.TryGetEntity(1, out UdpSpecCompliantTestServer.EntityState state);
        Assert.AreEqual(2f, state.PositionX, 0.001f, "서버가 최신 상태로 덮어쓰지 않았다.");
    }

    [Test]
    public void 서버_snapshot이_원격_버퍼까지_도착한다()
    {
        // 서버는 클라이언트가 한 번 보내야 그 endpoint를 알 수 있다.
        _service.PublishLocalState(Moving(0f));
        Assert.IsTrue(_server.WaitForDatagrams(1));

        _server.AddBot(2, 5f, 6f);
        _server.BroadcastOnce();

        NetworkTestPump.Until(_udp, () =>
            _service.TryGetRemote(2, out CharacterSnapshotBuffer remote) && remote.HasAny);

        Assert.IsTrue(_service.TryGetRemote(2, out CharacterSnapshotBuffer buffer));
        Assert.IsTrue(buffer.HasAny, "3004를 받지 못했다.");
        Assert.AreEqual(5f, buffer.Latest.State.Position.x, 0.001f);
        Assert.AreEqual(6f, buffer.Latest.State.Position.z, 0.001f);
        Assert.AreEqual(1, _service.Diagnostics.SnapshotsApplied);
    }

    [Test]
    public void 내_상태는_서버를_돌아_보정용으로만_남는다()
    {
        _service.PublishLocalState(Moving(42f));
        Assert.IsTrue(_server.WaitForDatagrams(1));

        _server.BroadcastOnce();
        NetworkTestPump.Until(_udp, () => _service.TryGetLocalCorrection(out _));

        Assert.IsTrue(_service.TryGetLocalCorrection(out CharacterSnapshot correction));
        Assert.AreEqual(42f, correction.State.Position.x, 0.001f);
        Assert.IsFalse(_service.TryGetRemote(1, out _), "내 Entity가 원격 목록에 들어갔다.");
    }

    [Test]
    public void 연속_snapshot이_버퍼에_쌓인다()
    {
        _service.PublishLocalState(Moving(0f));
        Assert.IsTrue(_server.WaitForDatagrams(1));
        _server.AddBot(2, 0f, 0f);

        for (int i = 0; i < 3; i++)
        {
            _server.BroadcastOnce();
            NetworkTestPump.For(_udp, 30);
        }

        Assert.IsTrue(_service.TryGetRemote(2, out CharacterSnapshotBuffer buffer));
        Assert.AreEqual(CharacterSnapshotBuffer.Capacity, buffer.Count,
            "보간에 쓸 snapshot이 충분히 쌓이지 않았다.");
        Assert.IsTrue(buffer.TrySample(buffer.LastReceivedAt - 0.001f, out _, out _, out _));
    }

    /// <summary>
    /// 방에 없는 Entity가 섞여 와도 클라이언트는 캐릭터를 만들지 않습니다(명세 §8).
    /// </summary>
    [Test]
    public void 모르는_Entity가_섞여_와도_만들지_않는다()
    {
        _service.PublishLocalState(Moving(0f));
        Assert.IsTrue(_server.WaitForDatagrams(1));

        _server.AddBot(2, 1f, 1f);
        _server.AddBot(99, 9f, 9f);
        _server.BroadcastOnce();

        NetworkTestPump.Until(_udp, () => _service.Diagnostics.SnapshotsApplied > 0);

        Assert.IsTrue(_service.TryGetRemote(2, out _), "방에 있는 Entity가 없다.");
        Assert.IsFalse(_service.TryGetRemote(99, out _), "방에 없는 Entity로 캐릭터를 만들었다.");
        Assert.AreEqual(1, _service.Diagnostics.UnknownEntityRecords);
    }

    private static CharacterState Moving(float x) =>
        new CharacterState(new Vector3(x, 0f, 0f), 0f, Vector3.zero,
            CharacterStateFlags.Grounded, CharacterActionState.None, 0, 0u);

    private static RoomSnapshot Room(params ulong[] playerIdentifiers)
    {
        List<RoomPlayer> players = new List<RoomPlayer>();
        ushort entityIdentifier = EntityIdRange.CharacterBegin;
        foreach (ulong id in playerIdentifiers)
            players.Add(new RoomPlayer(id, entityIdentifier++, $"P{id}", false, 0u));
        return new RoomSnapshot(1UL, playerIdentifiers[0], 4,
            RoomState.Waiting, 1, false, "테스트 방", players);
    }
}
