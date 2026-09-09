using System;
using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// 공용 오브젝트 wire 계약(2404~2407) 회귀 테스트입니다.
///
/// 이 패킷들은 <b>클라이언트 쪽 제안</b>이고 아직 서버에 없습니다. 그래서 더욱 바이트를
/// 고정해 둡니다 — 서버 담당자가 이 값을 보고 구현하게 됩니다.
/// </summary>
public sealed class WorldObjectProtocolTests
{
    private MessageRegistry _registry;

    [SetUp]
    public void SetUp() => _registry = MessageRegistry.CreateDefault();

    private static WorldObjectRecord Painting(
        ushort entityIdentifier,
        ushort owner = 0,
        ushort holder = 0,
        byte slot = WorldObjectProtocol.NoLocationSlot,
        WorldObjectFlags flags = WorldObjectFlags.None) =>
        new WorldObjectRecord(entityIdentifier, WorldObjectKind.Painting,
            owner, holder, slot, flags);

    // ------------------------------------------------------- EntityId 구간

    [Test]
    public void 오브젝트는_캐릭터와_다른_구간을_쓴다()
    {
        Assert.AreEqual(1000, EntityIdRange.WorldObjectBegin);
        Assert.AreEqual(4999, EntityIdRange.WorldObjectEnd);

        Assert.AreEqual(EntityKind.Character, EntityIdRange.Classify(999));
        Assert.AreEqual(EntityKind.WorldObject, EntityIdRange.Classify(1000));
        Assert.AreEqual(EntityKind.WorldObject, EntityIdRange.Classify(4999));
        Assert.AreEqual(EntityKind.Unknown, EntityIdRange.Classify(5000));
    }

    // ----------------------------------------------------------- 번호·전송

    [Test]
    public void 번호는_월드_오브젝트_예약_구간이다()
    {
        Assert.AreEqual(2404, (ushort)PacketId.WorldObjectCommandRequest);
        Assert.AreEqual(2405, (ushort)PacketId.WorldObjectCommandResponse);
        Assert.AreEqual(2406, (ushort)PacketId.WorldObjectChangedNotification);
        Assert.AreEqual(2407, (ushort)PacketId.WorldObjectSnapshotNotification);
    }

    /// <summary>
    /// 소유권과 위치는 유실되면 사람마다 다른 것을 보게 되는 공유 상태입니다.
    /// UDP로 새어 나가면 안 됩니다.
    /// </summary>
    [Test]
    public void 공용_오브젝트는_TCP에서만_허용된다()
    {
        Assert.IsTrue(_registry.IsAllowed(
            PacketId.WorldObjectCommandRequest, NetworkMessageTransport.Tcp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.WorldObjectCommandRequest, NetworkMessageTransport.Udp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.WorldObjectSnapshotNotification, NetworkMessageTransport.Udp));
    }

    // -------------------------------------------------------------- 골든

    [Test]
    public void _2406_골든벡터()
    {
        byte[] body = new WorldObjectChangedNotificationCodec().Encode(
            new WorldObjectChangedNotification(
                Painting(1005, owner: 2, holder: 3, slot: 1, flags: WorldObjectFlags.Stolen)));

        CollectionAssert.AreEqual(
            new byte[]
            {
                0xED, 0x03, // entityId      = 1005
                0x01,       // kind          = Painting
                0x02, 0x00, // owner         = 2
                0x03, 0x00, // holder        = 3
                0x01,       // locationSlot  = 1
                0x01, 0x00  // flags         = Stolen
            },
            body);
        Assert.AreEqual(WorldObjectProtocol.RecordSize, body.Length);
    }

    [Test]
    public void _2404와_2405의_본문_크기가_고정된다()
    {
        Assert.AreEqual(4, new WorldObjectCommandRequestCodec().Encode(
            new WorldObjectCommandRequest(1005, WorldObjectCommand.Place, 2)).Length);

        Assert.AreEqual(5, new WorldObjectCommandResponseCodec().Encode(
            new WorldObjectCommandResponse(
                PacketResultCode.Success, 1005, WorldObjectCommand.PickUp)).Length);
    }

    [Test]
    public void 그림_네_장_snapshot은_41바이트다()
    {
        List<WorldObjectRecord> objects = new()
        {
            Painting(1001, 1, 0, 0), Painting(1002, 2, 0, 1),
            Painting(1003, 3, 0, 2), Painting(1004, 4, 0, 3)
        };

        byte[] body = new WorldObjectSnapshotNotificationCodec().Encode(
            new WorldObjectSnapshotNotification(objects));

        Assert.AreEqual(1 + WorldObjectProtocol.RecordSize * 4, body.Length);
        Assert.AreEqual(4, body[0], "첫 바이트는 개수다.");
    }

    // -------------------------------------------------------------- 왕복

    [Test]
    public void 왕복하면_모든_필드가_보존된다()
    {
        WorldObjectChangedNotificationCodec codec = new();
        WorldObjectRecord sent = Painting(1005, 2, 3, 1, WorldObjectFlags.Stolen);

        WorldObjectRecord received = codec.Decode(
            codec.Encode(new WorldObjectChangedNotification(sent))).Record;

        Assert.AreEqual(sent.EntityIdentifier, received.EntityIdentifier);
        Assert.AreEqual(sent.Kind, received.Kind);
        Assert.AreEqual(sent.OwnerEntityIdentifier, received.OwnerEntityIdentifier);
        Assert.AreEqual(sent.HolderEntityIdentifier, received.HolderEntityIdentifier);
        Assert.AreEqual(sent.LocationSlot, received.LocationSlot);
        Assert.AreEqual(sent.Flags, received.Flags);
    }

    /// <summary>바닥에 떨어진 그림 — 주인도 소지자도 자리도 없는 상태.</summary>
    [Test]
    public void 아무_것도_없는_상태도_표현된다()
    {
        WorldObjectChangedNotificationCodec codec = new();

        WorldObjectRecord received = codec.Decode(
            codec.Encode(new WorldObjectChangedNotification(Painting(1001)))).Record;

        Assert.IsFalse(received.IsHeld);
        Assert.IsFalse(received.HasOwner);
        Assert.IsFalse(received.IsPlaced);
    }

    [Test]
    public void 오브젝트가_없는_snapshot도_유효하다()
    {
        WorldObjectSnapshotNotificationCodec codec = new();

        byte[] body = codec.Encode(
            new WorldObjectSnapshotNotification(Array.Empty<WorldObjectRecord>()));

        Assert.AreEqual(1, body.Length);
        Assert.AreEqual(0, codec.Decode(body).Objects.Count);
    }

    // ---------------------------------------------------------- 검증 규칙

    /// <summary>서버가 새 오브젝트 종류를 먼저 추가해도 세션이 끊기면 안 됩니다.</summary>
    [Test]
    public void 모르는_종류는_None으로_강등한다()
    {
        WorldObjectChangedNotificationCodec codec = new();
        byte[] body = codec.Encode(new WorldObjectChangedNotification(Painting(1001)));
        body[2] = 200;

        Assert.AreEqual(WorldObjectKind.None, codec.Decode(body).Record.Kind);
    }

    [Test]
    public void 계약에_없는_flag_비트는_버린다()
    {
        WorldObjectChangedNotificationCodec codec = new();
        byte[] body = codec.Encode(new WorldObjectChangedNotification(Painting(1001)));
        body[8] = 0xFF;
        body[9] = 0xFF;

        Assert.AreEqual(WorldObjectFlags.Known, codec.Decode(body).Record.Flags);
    }

    /// <summary>
    /// 종류·flag와 달리 명령은 <b>무엇을 할지</b>를 정합니다. 모르는 채로 넘어가면
    /// 서버와 클라이언트가 서로 다른 일을 했다고 믿게 되므로 거부합니다.
    /// </summary>
    [Test]
    public void 모르는_명령은_거부한다()
    {
        WorldObjectCommandRequestCodec codec = new();
        byte[] body = codec.Encode(
            new WorldObjectCommandRequest(1001, WorldObjectCommand.PickUp, 0));
        body[2] = 200;

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    [Test]
    public void 선언한_개수와_길이가_다르면_거부한다()
    {
        WorldObjectSnapshotNotificationCodec codec = new();
        byte[] body = codec.Encode(
            new WorldObjectSnapshotNotification(new[] { Painting(1001) }));
        body[0] = 5;

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    [Test]
    public void 본문이_남으면_거부한다()
    {
        WorldObjectChangedNotificationCodec codec = new();
        byte[] body = codec.Encode(new WorldObjectChangedNotification(Painting(1001)));
        byte[] padded = new byte[body.Length + 1];
        Buffer.BlockCopy(body, 0, padded, 0, body.Length);

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(padded));
    }
}
