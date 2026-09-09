using System;

/*
 * 아침 상호 평가 전용 패킷입니다 (2300번대 Dawn Phase / Evaluation).
 *
 * 처음에는 표준안대로 WorldCommand(2707)의 명령 kind 17과 WorldTransaction(2710)의
 * 변경 kind 17으로 만들었습니다. 팀이 "평가는 2300번대 전용 패킷"으로 정해 그 설계를
 * 버리고 여기로 옮겼습니다 — 드로잉(2100/2101 C2SDrawStrokeChunk)과 같은 관례입니다.
 *
 * 그 결정의 가장 큰 결과는 <b>점수를 집계하는 주체가 Unity 호스트에서 C++ 서버로
 * 바뀌는 것</b>입니다. 드로잉의 DrawHandler처럼 서버가 필드를 검증하고 방 인원에게
 * 중계하며, 호스트는 개입하지 않습니다. 그래서 "제출하지 않은 사람은 평균에서 제외"라는
 * 팀 결정도 서버가 세는 ReviewerCount로 표현됩니다.
 */

// ---------------------------------------------------------------- C2S (2300)

/// <summary>
/// 그림 한 점에 0~10점을 제출합니다.
/// </summary>
/// <remarks>
/// <para>
/// 대상을 <b>그림을 그린 사람의 PlayerId</b>로 지목합니다. 도둑질 때문에 "그린 사람"과
/// "밤이 끝난 시점의 집 주인"이 다를 수 있는데, 작품의 정체성은 그린 사람 쪽이 라운드
/// 내내 고정되기 때문입니다. 점수를 누가 가져가는지는 소유권 확정이 따로 정합니다.
/// </para>
/// <para>
/// <see cref="RoundIndex"/>를 함께 보내는 이유는 <b>평가 시간이 끝나는 순간 누른 표가
/// 서버에 도착했을 때 이미 다음 라운드일 수 있기</b> 때문입니다. 그것을 그대로 반영하면
/// 다음 라운드 그림에 지난 표가 붙습니다.
/// </para>
/// <para>
/// 같은 (제출자, 대상, 라운드)로 두 번 오면 서버가 <b>덮어써야</b> 합니다. 새 표로 세면
/// 한 사람이 두 번 세어져 평균이 흔들립니다.
/// </para>
/// </remarks>
public sealed class SubmitReviewRequest : INetworkMessage
{
    public SubmitReviewRequest(ulong targetPlayerIdentifier, byte roundIndex, byte score)
    {
        TargetPlayerIdentifier = targetPlayerIdentifier;
        RoundIndex = roundIndex;
        Score = score;
    }

    /// <summary>평가 대상 그림을 그린 사람의 PlayerId입니다. 0은 유효하지 않습니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    /// <summary>0부터 세는 라운드 번호입니다.</summary>
    public byte RoundIndex { get; }

    /// <summary>0~10입니다. 벗어난 값은 서버가 거부합니다.</summary>
    public byte Score { get; }

    /// <summary>완전판 §3의 평가 점수 상한입니다.</summary>
    public const byte MaximumScore = 10;

    /// <summary>본문 크기입니다(헤더 4바이트 제외).</summary>
    public const int BodySize = 12;
}

// ---------------------------------------------------------------- S2C (2301)

/// <summary>
/// 그림 한 점의 평가 집계가 갱신됐습니다. 방 전체가 받습니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>평균을 반올림해 보내지 않고 합계와 인원을 따로 싣습니다.</b> 이유가 셋입니다 —
/// 서버와 클라이언트가 반올림을 다르게 해서 점수가 어긋날 여지를 없애고, 화면에
/// "3명 평가 · 평균 7.3"처럼 근거를 보여줄 수 있고, 팀 결정("제출하지 않으면 평균에서
/// 제외")이 <see cref="ReviewerCount"/> 한 필드로 그대로 표현됩니다.
/// </para>
/// <para>
/// 점수를 가져갈 사람은 담지 않습니다. 소유권은 밤이 끝날 때 확정되는 별개의 사실이고,
/// 여기서 한 번 더 보내면 두 값이 어긋날 때 어느 쪽이 맞는지 판단할 근거가 없어집니다.
/// </para>
/// <para>
/// 누군가 늦게 제출하면 같은 그림의 집계가 다시 옵니다. 그때
/// <see cref="Revision"/>이 오르므로, 받는 쪽은 뒤로 가는 값을 재전송으로 보고 버립니다.
/// </para>
/// </remarks>
public sealed class ReviewConfirmedNotification : INetworkMessage
{
    public ReviewConfirmedNotification(
        ulong targetPlayerIdentifier, byte roundIndex, byte reviewerCount,
        ushort scoreTotal, uint revision)
    {
        TargetPlayerIdentifier = targetPlayerIdentifier;
        RoundIndex = roundIndex;
        ReviewerCount = reviewerCount;
        ScoreTotal = scoreTotal;
        Revision = revision;
    }

    public ulong TargetPlayerIdentifier { get; }
    public byte RoundIndex { get; }

    /// <summary>실제로 제출한 사람 수입니다. 평균의 분모이고, 0이면 아무도 평가하지 않았습니다.</summary>
    public byte ReviewerCount { get; }

    /// <summary>제출된 0~10점의 합입니다. 4인 전원이 만점을 줘도 40이라 u16으로 충분합니다.</summary>
    public ushort ScoreTotal { get; }

    /// <summary>집계가 갱신될 때마다 오릅니다. 재전송을 걸러내는 근거입니다.</summary>
    public uint Revision { get; }

    /// <summary>본문 크기입니다(헤더 4바이트 제외).</summary>
    public const int BodySize = 16;
}

// ---------------------------------------------------------------- 코덱

public sealed class SubmitReviewRequestCodec : IPayloadCodec<SubmitReviewRequest>
{
    public byte[] Encode(SubmitReviewRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(SubmitReviewRequest.BodySize);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        writer.WriteUInt8(message.RoundIndex);
        writer.WriteUInt8(message.Score);

        // 서버 구조체가 uint16 Reserved로 4바이트 경계를 맞춥니다. 값은 0입니다.
        writer.WriteUInt16(0);
        return writer.ToArray();
    }

    public SubmitReviewRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong target = reader.ReadUInt64();
        byte roundIndex = reader.ReadUInt8();
        byte score = reader.ReadUInt8();
        reader.ReadUInt16();
        reader.EnsureFullyConsumed(nameof(SubmitReviewRequest));

        return new SubmitReviewRequest(target, roundIndex, score);
    }
}

public sealed class ReviewConfirmedNotificationCodec : IPayloadCodec<ReviewConfirmedNotification>
{
    public byte[] Encode(ReviewConfirmedNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(ReviewConfirmedNotification.BodySize);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        writer.WriteUInt8(message.RoundIndex);
        writer.WriteUInt8(message.ReviewerCount);
        writer.WriteUInt16(message.ScoreTotal);
        writer.WriteUInt32(message.Revision);
        return writer.ToArray();
    }

    /// <remarks>
    /// 앞뒤가 맞지 않는 조합은 <b>프로토콜 위반으로 거부합니다</b> — 평가자가 없는데
    /// 점수 합이 있거나, 제출 인원이 전원 만점을 줘도 나올 수 없는 합계입니다. 그대로
    /// 받으면 평균이 10점을 넘거나 0으로 나누게 되고, 그 증상은 점수판에서야 드러나
    /// 원인을 찾기 어렵습니다.
    /// </remarks>
    public ReviewConfirmedNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong target = reader.ReadUInt64();
        byte roundIndex = reader.ReadUInt8();
        byte reviewerCount = reader.ReadUInt8();
        ushort scoreTotal = reader.ReadUInt16();
        uint revision = reader.ReadUInt32();
        reader.EnsureFullyConsumed(nameof(ReviewConfirmedNotification));

        if (target == 0)
        {
            throw new ProtocolViolationException("평가 대상이 0입니다.");
        }

        if (reviewerCount == 0 && scoreTotal != 0)
        {
            throw new ProtocolViolationException(
                $"평가자가 없는데 점수 합이 {scoreTotal}입니다.");
        }

        if (scoreTotal > reviewerCount * SubmitReviewRequest.MaximumScore)
        {
            throw new ProtocolViolationException(
                $"{reviewerCount}명이 전원 만점을 줘도 나올 수 없는 합계 {scoreTotal}입니다.");
        }

        return new ReviewConfirmedNotification(
            target, roundIndex, reviewerCount, scoreTotal, revision);
    }
}
