using System;

internal static class GameLoopWire
{
    /// <summary>
    /// 페이즈 번호를 읽습니다. <b>상한은 열거형의 마지막 값을 따라갑니다.</b>
    /// </summary>
    /// <remarks>
    /// 예전에는 <c>EvaluationResult</c>(3)를 직접 적어 두었습니다. 그래서
    /// <see cref="ServerGameLoopPhase.Deathmatch"/>(4)를 열거형에 넣고도 여기를 잊자,
    /// 서버가 결투 페이즈를 여는 순간 <b>디코드가 터지고 연결이 끊겼습니다.</b> 화면에는
    /// 아무 일도 없이 판이 멈춘 것처럼 보였고, 서버 로그에는 10초 뒤
    /// <c>host_snapshot_stalled</c> 만 남았습니다.
    ///
    /// 새 페이즈가 늘어도 이 줄은 다시 고치지 않도록 마지막 값을 기준으로 잡습니다.
    /// </remarks>
    public static ServerGameLoopPhase Phase(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        if (value > (byte)ServerGameLoopPhase.Deathmatch)
            throw new ProtocolViolationException($"Unknown GameLoop phase: {value}.");
        return (ServerGameLoopPhase)value;
    }

    public static GameLoopPhaseEndReason PhaseEndReason(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        if (value > (byte)GameLoopPhaseEndReason.MatchAborted)
            throw new ProtocolViolationException($"Unknown GameLoop phase end reason: {value}.");
        return (GameLoopPhaseEndReason)value;
    }

    public static GameLoopEndReason EndReason(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        if (value > (byte)GameLoopEndReason.Aborted)
            throw new ProtocolViolationException($"Unknown GameLoop end reason: {value}.");
        return (GameLoopEndReason)value;
    }

    public static GameLoopTransitionStep TransitionStep(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        if (value > (byte)GameLoopTransitionStep.Completed)
            throw new ProtocolViolationException($"Unknown GameLoop transition step: {value}.");
        return (GameLoopTransitionStep)value;
    }
}

public sealed class GameLoopStartNotificationCodec : IPayloadCodec<GameLoopStartNotification>
{
    public byte[] Encode(GameLoopStartNotification m) { PacketWriter w = new PacketWriter(19); w.WriteUInt32(m.GameLoopId); w.WriteUInt32(m.Revision); w.WriteUInt8(m.TotalRounds); w.WriteUInt8(m.CurrentRound); w.WriteUInt8((byte)m.Phase); w.WriteUInt32(m.PhaseStartServerTimeMs); w.WriteUInt32(m.PhaseEndServerTimeMs); return w.ToArray(); }
    public GameLoopStartNotification Decode(ReadOnlyMemory<byte> p) { PacketReader r = new PacketReader(p.Span); var m = new GameLoopStartNotification(r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt8(), r.ReadUInt8(), GameLoopWire.Phase(ref r), r.ReadUInt32(), r.ReadUInt32()); r.EnsureFullyConsumed(nameof(GameLoopStartNotification)); return m; }
}

public sealed class GameLoopEndNotificationCodec : IPayloadCodec<GameLoopEndNotification>
{
    public byte[] Encode(GameLoopEndNotification m) { PacketWriter w = new PacketWriter(14); w.WriteUInt32(m.GameLoopId); w.WriteUInt32(m.Revision); w.WriteUInt8((byte)m.Reason); w.WriteUInt8(m.CompletedRounds); w.WriteUInt32(m.EndServerTimeMs); return w.ToArray(); }
    public GameLoopEndNotification Decode(ReadOnlyMemory<byte> p) { PacketReader r = new PacketReader(p.Span); var m = new GameLoopEndNotification(r.ReadUInt32(), r.ReadUInt32(), GameLoopWire.EndReason(ref r), r.ReadUInt8(), r.ReadUInt32()); r.EnsureFullyConsumed(nameof(GameLoopEndNotification)); return m; }
}

public sealed class GameRoundStartNotificationCodec : IPayloadCodec<GameRoundStartNotification>
{
    public byte[] Encode(GameRoundStartNotification m) { PacketWriter w = new PacketWriter(14); w.WriteUInt32(m.GameLoopId); w.WriteUInt32(m.Revision); w.WriteUInt8(m.CurrentRound); w.WriteUInt8(m.TotalRounds); w.WriteUInt32(m.RoundStartServerTimeMs); return w.ToArray(); }
    public GameRoundStartNotification Decode(ReadOnlyMemory<byte> p) { PacketReader r = new PacketReader(p.Span); var m = new GameRoundStartNotification(r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt8(), r.ReadUInt8(), r.ReadUInt32()); r.EnsureFullyConsumed(nameof(GameRoundStartNotification)); return m; }
}

public sealed class GameRoundEndNotificationCodec : IPayloadCodec<GameRoundEndNotification>
{
    public byte[] Encode(GameRoundEndNotification m) { PacketWriter w = new PacketWriter(14); w.WriteUInt32(m.GameLoopId); w.WriteUInt32(m.Revision); w.WriteUInt8(m.EndedRound); w.WriteUInt8(m.TotalRounds); w.WriteUInt32(m.RoundEndServerTimeMs); return w.ToArray(); }
    public GameRoundEndNotification Decode(ReadOnlyMemory<byte> p) { PacketReader r = new PacketReader(p.Span); var m = new GameRoundEndNotification(r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt8(), r.ReadUInt8(), r.ReadUInt32()); r.EnsureFullyConsumed(nameof(GameRoundEndNotification)); return m; }
}

public sealed class GamePhaseStartNotificationCodec : IPayloadCodec<GamePhaseStartNotification>
{
    public byte[] Encode(GamePhaseStartNotification m) { PacketWriter w = new PacketWriter(18); w.WriteUInt32(m.GameLoopId); w.WriteUInt32(m.Revision); w.WriteUInt8(m.CurrentRound); w.WriteUInt8((byte)m.Phase); w.WriteUInt32(m.PhaseStartServerTimeMs); w.WriteUInt32(m.PhaseEndServerTimeMs); return w.ToArray(); }
    public GamePhaseStartNotification Decode(ReadOnlyMemory<byte> p) { PacketReader r = new PacketReader(p.Span); var m = new GamePhaseStartNotification(r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt8(), GameLoopWire.Phase(ref r), r.ReadUInt32(), r.ReadUInt32()); r.EnsureFullyConsumed(nameof(GamePhaseStartNotification)); return m; }
}

public sealed class GamePhaseEndNotificationCodec : IPayloadCodec<GamePhaseEndNotification>
{
    public byte[] Encode(GamePhaseEndNotification m) { PacketWriter w = new PacketWriter(15); w.WriteUInt32(m.GameLoopId); w.WriteUInt32(m.Revision); w.WriteUInt8(m.CurrentRound); w.WriteUInt8((byte)m.Phase); w.WriteUInt8((byte)m.Reason); w.WriteUInt32(m.PhaseEndServerTimeMs); return w.ToArray(); }
    public GamePhaseEndNotification Decode(ReadOnlyMemory<byte> p) { PacketReader r = new PacketReader(p.Span); var m = new GamePhaseEndNotification(r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt8(), GameLoopWire.Phase(ref r), GameLoopWire.PhaseEndReason(ref r), r.ReadUInt32()); r.EnsureFullyConsumed(nameof(GamePhaseEndNotification)); return m; }
}

public sealed class GamePhaseTransitionNotificationCodec : IPayloadCodec<GamePhaseTransitionNotification>
{
    public byte[] Encode(GamePhaseTransitionNotification m) { PacketWriter w = new PacketWriter(16); w.WriteUInt32(m.GameLoopId); w.WriteUInt32(m.Revision); w.WriteUInt8(m.CurrentRound); w.WriteUInt8((byte)m.EndingPhase); w.WriteUInt8((byte)m.NextPhase); w.WriteUInt8((byte)m.Step); w.WriteUInt32(m.TransitionId); return w.ToArray(); }
    public GamePhaseTransitionNotification Decode(ReadOnlyMemory<byte> p) { PacketReader r = new PacketReader(p.Span); var m = new GamePhaseTransitionNotification(r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt8(), GameLoopWire.Phase(ref r), GameLoopWire.Phase(ref r), GameLoopWire.TransitionStep(ref r), r.ReadUInt32()); r.EnsureFullyConsumed(nameof(GamePhaseTransitionNotification)); return m; }
}

public sealed class GamePhaseTransitionReadyRequestCodec : IPayloadCodec<GamePhaseTransitionReadyRequest>
{
    public byte[] Encode(GamePhaseTransitionReadyRequest m) { PacketWriter w = new PacketWriter(13); w.WriteUInt32(m.GameLoopId); w.WriteUInt32(m.TransitionId); w.WriteUInt32(m.Revision); w.WriteBoolean(m.IsReady); return w.ToArray(); }
    public GamePhaseTransitionReadyRequest Decode(ReadOnlyMemory<byte> p) { PacketReader r = new PacketReader(p.Span); var m = new GamePhaseTransitionReadyRequest(r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt32(), r.ReadBoolean()); r.EnsureFullyConsumed(nameof(GamePhaseTransitionReadyRequest)); return m; }
}

public sealed class GamePhaseTransitionReadyNotificationCodec : IPayloadCodec<GamePhaseTransitionReadyNotification>
{
    public byte[] Encode(GamePhaseTransitionReadyNotification m) { PacketWriter w = new PacketWriter(21); w.WriteUInt32(m.GameLoopId); w.WriteUInt32(m.Revision); w.WriteUInt32(m.TransitionId); w.WriteUInt64(m.PlayerIdentifier); w.WriteUInt8(m.ReadyPlayerCount); return w.ToArray(); }
    public GamePhaseTransitionReadyNotification Decode(ReadOnlyMemory<byte> p) { PacketReader r = new PacketReader(p.Span); var m = new GamePhaseTransitionReadyNotification(r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt64(), r.ReadUInt8()); r.EnsureFullyConsumed(nameof(GamePhaseTransitionReadyNotification)); return m; }
}
