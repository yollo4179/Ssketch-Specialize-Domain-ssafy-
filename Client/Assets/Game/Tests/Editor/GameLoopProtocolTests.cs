using NUnit.Framework;

public sealed class GameLoopProtocolTests
{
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
}
