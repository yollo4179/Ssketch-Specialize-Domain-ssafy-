using System;
using NUnit.Framework;

/// <summary>
/// 상호작용 wire 계약(7100 / 7101 / 7102) 회귀 테스트입니다.
///
/// 이 세 패킷은 <b>클라이언트 쪽 제안</b>이고 아직 서버에 없습니다. 그래서 더욱
/// 바이트를 고정해 둡니다 — 서버 담당자가 이 값을 보고 구현하게 됩니다.
/// </summary>
public sealed class InteractionProtocolTests
{
    private MessageRegistry _registry;

    [SetUp]
    public void SetUp() => _registry = MessageRegistry.CreateDefault();

    [Test]
    public void 번호는_공통_상호작용_구간인_7100번대다()
    {
        // 원래 3100~3102였습니다. 배치 규칙이 공통 상호작용 요청을 7000번대로 정했고,
        // 통신 설계 표준안이 3101~3104를 입력/스냅샷에 쓰므로 옮겼습니다.
        Assert.AreEqual(7100, (ushort)PacketId.CharacterInteractionRequest);
        Assert.AreEqual(7101, (ushort)PacketId.CharacterInteractionResponse);
        Assert.AreEqual(7102, (ushort)PacketId.CharacterInteractionNotification);
    }

    /// <summary>
    /// 공유 상태를 바꾸는 명령이므로 유실을 허용할 수 없습니다. UDP로 새어 나가면
    /// 안 됩니다.
    /// </summary>
    [Test]
    public void 상호작용은_TCP에서만_허용된다()
    {
        Assert.IsTrue(_registry.IsAllowed(
            PacketId.CharacterInteractionRequest, NetworkMessageTransport.Tcp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.CharacterInteractionRequest, NetworkMessageTransport.Udp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.CharacterInteractionNotification, NetworkMessageTransport.Udp));
    }

    [Test]
    public void _7100_골든벡터()
    {
        byte[] body = new CharacterInteractionRequestCodec().Encode(
            new CharacterInteractionRequest(
                InteractionTargetKind.Player, 0x1122334455667788UL, CharacterActionState.Emote));

        CollectionAssert.AreEqual(
            new byte[]
            {
                0x00,                                           // targetKind = Player
                0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11, // targetId (u64 LE)
                0x02                                            // action = Emote
            },
            body);
    }

    [Test]
    public void _7101_골든벡터()
    {
        byte[] body = new CharacterInteractionResponseCodec().Encode(
            new CharacterInteractionResponse(PacketResultCode.NotInRoom, CharacterActionState.Interact));

        CollectionAssert.AreEqual(new byte[] { 0x12, 0x00, 0x01 }, body);
    }

    [Test]
    public void _7102_골든벡터()
    {
        byte[] body = new CharacterInteractionNotificationCodec().Encode(
            new CharacterInteractionNotification(
                42, InteractionTargetKind.Player, 7UL, CharacterActionState.Emote));

        CollectionAssert.AreEqual(
            new byte[]
            {
                0x2A, 0x00,                                     // actorEntityId = 42
                0x00,                                           // targetKind = Player
                0x07, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // targetId = 7
                0x02                                            // action = Emote
            },
            body);
    }

    [Test]
    public void 왕복하면_값이_보존된다()
    {
        CharacterInteractionNotificationCodec codec = new();
        CharacterInteractionNotification sent = new(
            42, InteractionTargetKind.Player, 7UL, CharacterActionState.Emote);

        CharacterInteractionNotification received = codec.Decode(codec.Encode(sent));

        Assert.AreEqual(sent.ActorEntityIdentifier, received.ActorEntityIdentifier);
        Assert.AreEqual(sent.TargetKind, received.TargetKind);
        Assert.AreEqual(sent.TargetIdentifier, received.TargetIdentifier);
        Assert.AreEqual(sent.Action, received.Action);
    }

    /// <summary>UDP 코덱과 같은 정책 — 모르는 연출값으로 세션을 끊지 않습니다.</summary>
    [Test]
    public void 모르는_Action은_None으로_강등한다()
    {
        CharacterInteractionRequestCodec codec = new();
        byte[] body = codec.Encode(new CharacterInteractionRequest(
            InteractionTargetKind.Player, 1UL, CharacterActionState.Emote));
        body[9] = 200;

        Assert.AreEqual(CharacterActionState.None, codec.Decode(body).Action);
    }

    /// <summary>
    /// 대상 종류는 연출값이 아니라 <b>무엇을 조회할지</b>를 정합니다. 모르면 조회 자체가
    /// 불가능하므로 강등하지 않고 거부합니다.
    /// </summary>
    [Test]
    public void 모르는_TargetKind는_거부한다()
    {
        CharacterInteractionRequestCodec codec = new();
        byte[] body = codec.Encode(new CharacterInteractionRequest(
            InteractionTargetKind.Player, 1UL, CharacterActionState.Emote));
        body[0] = 200;

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    [Test]
    public void 본문이_남으면_거부한다()
    {
        CharacterInteractionRequestCodec codec = new();
        byte[] body = codec.Encode(new CharacterInteractionRequest(
            InteractionTargetKind.Player, 1UL, CharacterActionState.Emote));
        byte[] padded = new byte[body.Length + 1];
        Buffer.BlockCopy(body, 0, padded, 0, body.Length);

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(padded));
    }
}
