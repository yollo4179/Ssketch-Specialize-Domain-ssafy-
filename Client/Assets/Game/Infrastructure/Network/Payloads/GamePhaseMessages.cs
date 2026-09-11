using System;

/*
 * 서버가 확정한 게임 페이즈입니다 (2800 Phase).
 *
 * <b>정본은 C++ 서버의 GamePhasePacket.h 입니다.</b> 서버가 자기 스케줄러로
 * 낮→저녁→아침을 돌리고(`Room::StartPhase`/`NextPhase`) 방 전체에 통보합니다.
 *
 * 서버는 세 단계만 압니다. 클라이언트의 여섯 단계(DrawingSessionPhase)는 경계에서
 * 무엇을 해야 하는지 — 라운드 정산·그림 완성·소유권 잠금 — 를 가리기 위한 것이고,
 * 그 구분은 서버 계약에 자리가 없습니다. 매핑은 GamePhaseTranslation이 합니다.
 */

/// <summary>서버 <c>GamePhase</c>입니다. 값이 서버와 같아야 합니다.</summary>
public enum ServerGamePhase : byte
{
    /// <summary>낮 — 이젤에서 그림을 그립니다.</summary>
    Day = 0,

    /// <summary>저녁 — 훔치기·보강.</summary>
    Night = 1,

    /// <summary>아침 — 평가.</summary>
    Morning = 2,
}

/// <summary>
/// 페이즈가 바뀌었습니다. 방 전체가 받습니다.
/// </summary>
public sealed class GamePhaseUpdateNotification : INetworkMessage
{
    public GamePhaseUpdateNotification(
        ServerGamePhase phase, uint phaseSequence, ulong phaseEndServerTimeMs)
    {
        Phase = phase;
        PhaseSequence = phaseSequence;
        PhaseEndServerTimeMs = phaseEndServerTimeMs;
    }

    public ServerGamePhase Phase { get; }

    /// <summary>
    /// 페이즈가 바뀔 때마다 1씩 오릅니다. <b>늦게 도착한 통보를 가려내는 근거</b>입니다 —
    /// 번호만 보고 지난 것이면 버립니다.
    /// </summary>
    public uint PhaseSequence { get; }

    /// <summary>
    /// 이 페이즈가 끝나는 <b>서버의 Unix 시각(ms)</b>입니다
    /// (<c>TimeUtils::GetUnixTimeMs</c>).
    /// </summary>
    public ulong PhaseEndServerTimeMs { get; }

    /// <summary>헤더를 뺀 크기입니다. 서버 구조체 17 = 헤더 4 + 13.</summary>
    public const int BodySize = 1 + 4 + 8;
}

public sealed class GamePhaseUpdateNotificationCodec : IPayloadCodec<GamePhaseUpdateNotification>
{
    public byte[] Encode(GamePhaseUpdateNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(GamePhaseUpdateNotification.BodySize);
        writer.WriteUInt8((byte)message.Phase);
        writer.WriteUInt32(message.PhaseSequence);
        writer.WriteUInt64(message.PhaseEndServerTimeMs);
        return writer.ToArray();
    }

    // 모르는 Phase 값이어도 던지지 않습니다. 역직렬화 예외는 이 파이프라인에서
    // 세션 종료로 이어집니다(TcpNetworkClient.Pump). 서버가 네 번째 페이즈를 추가하면
    // 그때는 받는 쪽이 조용히 무시하는 편이 맞습니다.
    public GamePhaseUpdateNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        byte phase = reader.ReadUInt8();
        uint sequence = reader.ReadUInt32();
        ulong endTime = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(GamePhaseUpdateNotification));

        return new GamePhaseUpdateNotification((ServerGamePhase)phase, sequence, endTime);
    }
}

/// <summary>
/// 서버의 세 페이즈를 클라이언트의 여섯 페이즈로 옮깁니다.
/// </summary>
/// <remarks>
/// <para>
/// 서버 <c>Phase3(아침)</c>은 클라이언트 <see cref="DrawingSessionPhase.Evaluation"/>으로
/// 갑니다. <c>RoundResult</c>가 아닙니다 — 아침은 <b>평가를 하는 시간</b>이고,
/// <c>RoundResult</c>는 평가가 끝나 점수가 확정된 뒤입니다. 서버가 아침을 알리자마자
/// <c>RoundResult</c>로 보내면 평가창이 열리지 않은 채 점수가 정산됩니다
/// (<see cref="MatchPhaseMap.OpensReview"/>·<see cref="MatchPhaseMap.CommitsRound"/>).
/// </para>
/// <para>
/// <c>Waiting</c>·<c>RoundResult</c>·<c>GameResult</c>는 서버 계약에 대응하는 값이
/// 없습니다. 그 세 단계는 서버가 페이즈를 더 잘게 나누기 전까지 클라이언트가 계속
/// 스스로 만듭니다.
/// </para>
/// </remarks>
public static class GamePhaseTranslation
{
    public static bool TryToSessionPhase(
        ServerGamePhase phase, out DrawingSessionPhase sessionPhase)
    {
        switch (phase)
        {
            case ServerGamePhase.Day:
                sessionPhase = DrawingSessionPhase.Drawing;
                return true;
            case ServerGamePhase.Night:
                sessionPhase = DrawingSessionPhase.Chaos;
                return true;
            case ServerGamePhase.Morning:
                sessionPhase = DrawingSessionPhase.Evaluation;
                return true;
            default:
                sessionPhase = DrawingSessionPhase.Waiting;
                return false;
        }
    }
}
