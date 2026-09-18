using NUnit.Framework;

public sealed class GameLoopProtocolTests
{
    [Test]
    public void NightItemGrant_MatchesServerFrameAndRegisteredCodec()
    {
        byte[] frame = { 21, 0, 152, 8, 4, 3, 2, 1, 2,
            8, 7, 6, 5, 4, 3, 2, 1, 11, 0, 0, 0 };
        var decoder = new PacketDecoder();
        decoder.Append(frame);
        Assert.IsTrue(decoder.TryRead(out var envelope));
        var registry = MessageRegistry.CreateDefault();
        Assert.IsTrue(registry.IsAllowed(PacketId.NightItemGrantedNotification, NetworkMessageTransport.Tcp));
        Assert.IsFalse(registry.IsAllowed(PacketId.NightItemGrantedNotification, NetworkMessageTransport.Udp));
        var grant = (NightItemGrantedNotification)registry.Deserialize(envelope.PacketId, envelope.Payload);
        Assert.AreEqual(0x01020304u, grant.GameLoopId);
        Assert.AreEqual(2, grant.Round);
        Assert.AreEqual(0x0102030405060708UL, grant.PlayerIdentifier);
        Assert.AreEqual(11u, grant.ItemDefinitionId);
        CollectionAssert.AreEqual(frame, new PacketEncoder().Encode(
            new PacketEnvelope(PacketId.NightItemGrantedNotification, registry.Serialize(grant), 0)));
    }

    [Test]
    public void NightItemGrant_RejectsMalformedPayload()
    {
        var codec = new NightItemGrantedNotificationCodec();
        var valid = codec.Encode(new NightItemGrantedNotification(1, 1, 42, 1));
        for (int length = 0; length < valid.Length; length++)
        {
            byte[] truncated = new byte[length];
            System.Array.Copy(valid, truncated, length);
            Assert.Throws<ProtocolViolationException>(() => codec.Decode(truncated));
        }
        Assert.Throws<ProtocolViolationException>(() => codec.Decode(new byte[18]));
        foreach (var invalid in new[] {
            new NightItemGrantedNotification(0, 1, 42, 1),
            new NightItemGrantedNotification(1, 0, 42, 1),
            new NightItemGrantedNotification(1, 1, 0, 1),
            new NightItemGrantedNotification(1, 1, 42, 0),
            new NightItemGrantedNotification(1, 1, 42, 12) })
            Assert.Throws<ProtocolViolationException>(() => codec.Encode(invalid));
    }

    [Test]
    public void EnumBearingNotifications_RoundTripWithoutTrailingBytes()
    {
        var loopStart = new GameLoopStartNotification(
            10, 7, 3, 1, ServerGameLoopPhase.Night, 1_000, 31_000);
        GameLoopStartNotification decodedLoopStart =
            new GameLoopStartNotificationCodec().Decode(
                new GameLoopStartNotificationCodec().Encode(loopStart));
        Assert.That(decodedLoopStart.Phase, Is.EqualTo(ServerGameLoopPhase.Night));
        Assert.That(decodedLoopStart.PhaseStartServerTimeMs, Is.EqualTo(1_000u));
        Assert.That(decodedLoopStart.PhaseEndServerTimeMs, Is.EqualTo(31_000u));

        var loopEnd = new GameLoopEndNotification(
            10, 8, GameLoopEndReason.HostLeft, 2, 32_000);
        GameLoopEndNotification decodedLoopEnd =
            new GameLoopEndNotificationCodec().Decode(
                new GameLoopEndNotificationCodec().Encode(loopEnd));
        Assert.That(decodedLoopEnd.Reason, Is.EqualTo(GameLoopEndReason.HostLeft));
        Assert.That(decodedLoopEnd.CompletedRounds, Is.EqualTo(2));
        Assert.That(decodedLoopEnd.EndServerTimeMs, Is.EqualTo(32_000u));

        var phaseStart = new GamePhaseStartNotification(
            10, 9, 2, ServerGameLoopPhase.Dawn, 33_000, 63_000);
        GamePhaseStartNotification decodedPhaseStart =
            new GamePhaseStartNotificationCodec().Decode(
                new GamePhaseStartNotificationCodec().Encode(phaseStart));
        Assert.That(decodedPhaseStart.Phase, Is.EqualTo(ServerGameLoopPhase.Dawn));
        Assert.That(decodedPhaseStart.PhaseStartServerTimeMs, Is.EqualTo(33_000u));
        Assert.That(decodedPhaseStart.PhaseEndServerTimeMs, Is.EqualTo(63_000u));

        var phaseEnd = new GamePhaseEndNotification(
            10, 10, 2, ServerGameLoopPhase.Dawn,
            GameLoopPhaseEndReason.TimerExpired, 63_000);
        GamePhaseEndNotification decodedPhaseEnd =
            new GamePhaseEndNotificationCodec().Decode(
                new GamePhaseEndNotificationCodec().Encode(phaseEnd));
        Assert.That(decodedPhaseEnd.Phase, Is.EqualTo(ServerGameLoopPhase.Dawn));
        Assert.That(decodedPhaseEnd.Reason, Is.EqualTo(GameLoopPhaseEndReason.TimerExpired));
        Assert.That(decodedPhaseEnd.PhaseEndServerTimeMs, Is.EqualTo(63_000u));

        var transition = new GamePhaseTransitionNotification(
            10, 10, 2, ServerGameLoopPhase.Dawn, ServerGameLoopPhase.Daytime,
            GameLoopTransitionStep.WaitingClients, 99);
        GamePhaseTransitionNotification decodedTransition =
            new GamePhaseTransitionNotificationCodec().Decode(
                new GamePhaseTransitionNotificationCodec().Encode(transition));
        Assert.That(decodedTransition.EndingPhase, Is.EqualTo(ServerGameLoopPhase.Dawn));
        Assert.That(decodedTransition.NextPhase, Is.EqualTo(ServerGameLoopPhase.Daytime));
        Assert.That(decodedTransition.Step, Is.EqualTo(GameLoopTransitionStep.WaitingClients));
        Assert.That(decodedTransition.TransitionId, Is.EqualTo(99u));
    }

    /// <summary>
    /// 서버가 보내는 모든 페이즈 번호를 받아들이는지 봅니다.
    /// </summary>
    /// <remarks>
    /// 결투 페이즈(4)를 열거형에만 넣고 코덱의 상한 검사를 잊었을 때, 서버가 그 페이즈를
    /// 여는 순간 <b>디코드가 터져 연결이 끊겼습니다.</b> 화면에는 판이 그냥 멈춘 것처럼
    /// 보이고 원인이 드러나지 않습니다. 페이즈가 늘어날 때마다 여기서 걸리도록
    /// 열거형 전체를 훑습니다.
    /// </remarks>
    [Test]
    public void 코덱은_열거형에_있는_모든_페이즈를_받아들인다()
    {
        foreach (ServerGameLoopPhase phase in
            System.Enum.GetValues(typeof(ServerGameLoopPhase)))
        {
            var start = new GamePhaseStartNotification(10, 9, 2, phase, 1_000, 2_000);
            var codec = new GamePhaseStartNotificationCodec();
            Assert.That(codec.Decode(codec.Encode(start)).Phase, Is.EqualTo(phase),
                phase + " 페이즈를 코덱이 되돌려주지 못했습니다.");
        }

        // 열거형에 없는 값은 계속 거절해야 합니다.
        byte unknown = (byte)(System.Enum.GetValues(typeof(ServerGameLoopPhase)).Length);
        byte[] body = { 10, 0, 0, 0, 9, 0, 0, 0, 2, unknown, 0, 0, 0, 0, 0, 0, 0, 0 };
        Assert.Throws<ProtocolViolationException>(
            () => new GamePhaseStartNotificationCodec().Decode(body));
    }
}
