using System;
using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// 과거 Player / Movement wire 계약(3003 / 3004) 캡처를 읽는 codec 회귀 테스트입니다.
///
/// <see cref="PacketGoldenTests"/>와 같은 원칙입니다 — 왕복만 검증하면 클라이언트가 혼자
/// 틀린 규격으로 일관되게 동작해도 통과하므로, C++ 서버와 맞춰야 하는 값은
/// <b>고정 바이트 배열</b>로 못박습니다. 이 파일의 기대값과 SSketch PlayerMovement UDP
/// Packet Specification §4·§5는 항상 같아야 합니다.
///
/// 현재 인게임 registry에는 등록하지 않습니다. 실제 이동은 2000~2003 호스트 권위
/// 경로만 사용하며, 이 fixture는 과거 패킷을 새 규격으로 오해하지 않게 보존합니다.
/// </summary>
public sealed class PlayerMovementProtocolTests
{
    private MessageRegistry _registry;
    private UdpPacketEncoder _encoder;

    [SetUp]
    public void SetUp()
    {
        _registry = MessageRegistry.CreateDefault();
        _encoder = new UdpPacketEncoder(new NetworkLimits(
            UdpPacketHeader.RecommendedMaxPayloadSize,
            UdpPacketHeader.RecommendedMaxDatagramSize));
    }

    /// <summary>비활성 legacy codec의 캡처 바이트만 직접 재현합니다.</summary>
    private byte[] Frame(INetworkMessage message, uint sequence)
    {
        if (message is UpdateCharacterStateRequest update)
            return _encoder.Encode(new PacketEnvelope(
                PacketId.UpdateCharacterStateRequest,
                new UpdateCharacterStateRequestCodec().Encode(update), sequence));
        if (message is RoomCharacterSnapshotNotification snapshot)
            return _encoder.Encode(new PacketEnvelope(
                PacketId.RoomCharacterSnapshotNotification,
                new RoomCharacterSnapshotNotificationCodec().Encode(snapshot), sequence));
        throw new ArgumentException("legacy movement message가 아닙니다.", nameof(message));
    }

    private static UpdateCharacterStateRequest SampleUpdate() =>
        new UpdateCharacterStateRequest(
            entityIdentifier: 0x0102,
            clientTick: 0x11223344u,
            positionX: 1f, positionY: 2f, positionZ: 3f,
            yaw: 90f,
            velocityX: 4f, velocityY: 5f, velocityZ: 6f,
            flags: CharacterStateFlags.Grounded | CharacterStateFlags.Sprinting,
            actionState: CharacterActionState.Emote,
            actionSequence: 0x5566,
            actionStartTick: 0x778899AAu);

    private static CharacterSnapshotRecord SampleRecord(ushort entityIdentifier) =>
        new CharacterSnapshotRecord(
            entityIdentifier,
            positionX: 1f, positionY: 2f, positionZ: 3f,
            yaw: 90f,
            velocityX: 4f, velocityY: 5f, velocityZ: 6f,
            flags: CharacterStateFlags.Grounded,
            actionState: CharacterActionState.None,
            actionSequence: 0,
            actionStartTick: 0u);

    // ------------------------------------------------------- 3003 golden

    [Test]
    public void _3003은_헤더8_본문43_총51바이트다()
    {
        Assert.AreEqual(43, CharacterStateProtocol.UpdateBodySize);
        Assert.AreEqual(51, Frame(SampleUpdate(), 1u).Length);
    }

    /// <summary>
    /// 명세 §4의 offset 표를 바이트 단위로 고정합니다. 필드 하나의 크기나 순서가
    /// 바뀌면 뒤따르는 모든 필드가 밀리므로, 부분 검사가 아니라 전체를 못박습니다.
    /// </summary>
    [Test]
    public void _3003_골든벡터()
    {
        byte[] frame = Frame(SampleUpdate(), 1u);

        CollectionAssert.AreEqual(
            new byte[]
            {
                // ---- header (8)
                0x33, 0x00,             // size = 51
                0xBB, 0x0B,             // packetId = 3003
                0x01, 0x00, 0x00, 0x00, // sequence = 1
                // ---- body (43)
                0x02, 0x01,             //  8 entityId       = 0x0102
                0x44, 0x33, 0x22, 0x11, // 10 clientTick     = 0x11223344
                0x00, 0x00, 0x80, 0x3F, // 14 positionX      = 1.0f
                0x00, 0x00, 0x00, 0x40, // 18 positionY      = 2.0f
                0x00, 0x00, 0x40, 0x40, // 22 positionZ      = 3.0f
                0x00, 0x00, 0xB4, 0x42, // 26 yaw            = 90.0f
                0x00, 0x00, 0x80, 0x40, // 30 velocityX      = 4.0f
                0x00, 0x00, 0xA0, 0x40, // 34 velocityY      = 5.0f
                0x00, 0x00, 0xC0, 0x40, // 38 velocityZ      = 6.0f
                0x03, 0x00,             // 42 stateFlags     = Grounded|Sprinting
                0x02,                   // 44 actionState    = Emote
                0x66, 0x55,             // 45 actionSequence = 0x5566
                0xAA, 0x99, 0x88, 0x77  // 47 actionStartTick= 0x778899AA
            },
            frame);
    }

    [Test]
    public void _3003은_왕복해도_모든_필드가_보존된다()
    {
        UpdateCharacterStateRequest sent = SampleUpdate();
        UpdateCharacterStateRequestCodec codec = new();

        UpdateCharacterStateRequest received = codec.Decode(codec.Encode(sent));

        Assert.AreEqual(sent.EntityIdentifier, received.EntityIdentifier);
        Assert.AreEqual(sent.ClientTick, received.ClientTick);
        Assert.AreEqual(sent.PositionX, received.PositionX);
        Assert.AreEqual(sent.PositionY, received.PositionY);
        Assert.AreEqual(sent.PositionZ, received.PositionZ);
        Assert.AreEqual(sent.Yaw, received.Yaw);
        Assert.AreEqual(sent.VelocityX, received.VelocityX);
        Assert.AreEqual(sent.VelocityY, received.VelocityY);
        Assert.AreEqual(sent.VelocityZ, received.VelocityZ);
        Assert.AreEqual(sent.Flags, received.Flags);
        Assert.AreEqual(sent.ActionState, received.ActionState);
        Assert.AreEqual(sent.ActionSequence, received.ActionSequence);
        Assert.AreEqual(sent.ActionStartTick, received.ActionStartTick);
    }

    // ------------------------------------------------------- 3004 golden

    [Test]
    public void _3004_record는_39바이트다()
    {
        Assert.AreEqual(39, CharacterStateProtocol.SnapshotRecordSize);
        Assert.AreEqual(5, CharacterStateProtocol.SnapshotHeaderSize);
    }

    /// <summary>명세 §5.2 "크기 예시": 8 + 5 + 39×6 = 247 bytes.</summary>
    [Test]
    public void _3004는_6명이면_247바이트다()
    {
        List<CharacterSnapshotRecord> records = new();
        for (ushort i = 1; i <= 6; i++) records.Add(SampleRecord(i));

        byte[] frame = Frame(new RoomCharacterSnapshotNotification(1000u, records), 0u);

        Assert.AreEqual(247, frame.Length);
        Assert.AreEqual(247, frame[0] | (frame[1] << 8), "size 필드가 실제 길이와 달라졌다.");
        Assert.AreEqual(3004, frame[2] | (frame[3] << 8));
        Assert.AreEqual(6, frame[12], "entityCount는 헤더 8 + serverTick 4 뒤에 온다.");
    }

    [Test]
    public void _3004는_참가자가_없어도_유효하다()
    {
        byte[] frame = Frame(
            new RoomCharacterSnapshotNotification(7u, Array.Empty<CharacterSnapshotRecord>()), 0u);

        Assert.AreEqual(13, frame.Length);
        Assert.AreEqual(0, frame[12]);
    }

    [Test]
    public void _3004는_왕복해도_레코드_순서와_값이_보존된다()
    {
        List<CharacterSnapshotRecord> records = new()
        {
            SampleRecord(11), SampleRecord(22), SampleRecord(33)
        };
        RoomCharacterSnapshotNotificationCodec codec = new();

        RoomCharacterSnapshotNotification received =
            codec.Decode(codec.Encode(new RoomCharacterSnapshotNotification(4242u, records)));

        Assert.AreEqual(4242u, received.ServerTick);
        Assert.AreEqual(3, received.Characters.Count);
        Assert.AreEqual(11, received.Characters[0].EntityIdentifier);
        Assert.AreEqual(22, received.Characters[1].EntityIdentifier);
        Assert.AreEqual(33, received.Characters[2].EntityIdentifier);
        Assert.AreEqual(90f, received.Characters[1].Yaw);
        Assert.AreEqual(CharacterStateFlags.Grounded, received.Characters[2].Flags);
    }

    /// <summary>웨이팅 룸 정원 6명이 구조적 한도 안에 들어오는지 확인합니다.</summary>
    [Test]
    public void 웨이팅룸_정원은_한_datagram에_들어간다()
    {
        Assert.GreaterOrEqual(CharacterStateProtocol.MaximumRecordsPerDatagram, 6);
    }

    // ------------------------------------------------------------ 검증 규칙

    [Test]
    public void 선언한_record수와_실제_길이가_다르면_거부한다()
    {
        RoomCharacterSnapshotNotificationCodec codec = new();
        byte[] body = codec.Encode(
            new RoomCharacterSnapshotNotification(1u, new[] { SampleRecord(1) }));

        // entityCount만 2로 올리면 뒤따르는 바이트가 39개 모자란다.
        body[4] = 2;

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    [Test]
    public void datagram에_들어가지_않는_record수는_인코딩하지_않는다()
    {
        List<CharacterSnapshotRecord> tooMany = new();
        for (ushort i = 0; i <= CharacterStateProtocol.MaximumRecordsPerDatagram; i++)
            tooMany.Add(SampleRecord(i));

        Assert.Throws<ProtocolViolationException>(() =>
            new RoomCharacterSnapshotNotificationCodec()
                .Encode(new RoomCharacterSnapshotNotification(1u, tooMany)));
    }

    /// <summary>
    /// NaN이 Transform에 한 번 들어가면 되돌릴 수 없으므로 wire 경계에서 막습니다.
    /// body offset 6 = positionX (frame offset 14 - 헤더 8).
    /// </summary>
    [TestCase(0x00, 0x00, 0xC0, 0x7F, TestName = "NaN은 거부한다")]
    [TestCase(0x00, 0x00, 0x80, 0x7F, TestName = "양의 무한대는 거부한다")]
    [TestCase(0x00, 0x00, 0x80, 0xFF, TestName = "음의 무한대는 거부한다")]
    public void 유한하지_않은_좌표는_거부한다(int b0, int b1, int b2, int b3)
    {
        UpdateCharacterStateRequestCodec codec = new();
        byte[] body = codec.Encode(SampleUpdate());
        body[6] = (byte)b0;
        body[7] = (byte)b1;
        body[8] = (byte)b2;
        body[9] = (byte)b3;

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    /// <summary>
    /// 서버가 5번 비트를 먼저 쓰기 시작해도 클라이언트가 죽지 않아야 합니다.
    /// body offset 34 = stateFlags.
    /// </summary>
    [Test]
    public void 계약에_없는_flag_비트는_버린다()
    {
        UpdateCharacterStateRequestCodec codec = new();
        byte[] body = codec.Encode(SampleUpdate());
        body[34] = 0xFF;
        body[35] = 0xFF;

        UpdateCharacterStateRequest received = codec.Decode(body);

        Assert.AreEqual(CharacterStateFlags.Known, received.Flags);
    }

    /// <summary>
    /// 모르는 Action은 연출값이라 세션을 끊을 이유가 없습니다. 재생하지 않으면 그만입니다.
    /// body offset 36 = actionState.
    /// </summary>
    [Test]
    public void 모르는_ActionState는_None으로_강등한다()
    {
        UpdateCharacterStateRequestCodec codec = new();
        byte[] body = codec.Encode(SampleUpdate());
        body[36] = 200;

        Assert.AreEqual(CharacterActionState.None, codec.Decode(body).ActionState);
    }

    [Test]
    public void 본문이_남으면_거부한다()
    {
        UpdateCharacterStateRequestCodec codec = new();
        byte[] body = codec.Encode(SampleUpdate());
        byte[] padded = new byte[body.Length + 1];
        Buffer.BlockCopy(body, 0, padded, 0, body.Length);

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(padded));
    }

    // ------------------------------------------------------------- registry

    [Test]
    public void 구형_좌표_패킷은_런타임_registry에서_비활성이다()
    {
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.UpdateCharacterStateRequest, NetworkMessageTransport.Udp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.RoomCharacterSnapshotNotification, NetworkMessageTransport.Udp));

        Assert.IsFalse(_registry.IsAllowed(
            PacketId.UpdateCharacterStateRequest, NetworkMessageTransport.Tcp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.RoomCharacterSnapshotNotification, NetworkMessageTransport.Tcp));
        Assert.IsFalse(_registry.IsAllowed(
            typeof(UpdateCharacterStateRequest), NetworkMessageTransport.Tcp));
    }

    [Test]
    public void 이동_패킷_번호는_명세와_같다()
    {
        Assert.AreEqual(3003, (ushort)PacketId.UpdateCharacterStateRequest);
        Assert.AreEqual(3004, (ushort)PacketId.RoomCharacterSnapshotNotification);
    }
}
