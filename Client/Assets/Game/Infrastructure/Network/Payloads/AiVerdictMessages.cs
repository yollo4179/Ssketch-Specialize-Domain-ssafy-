using System;
using System.Collections.Generic;

// ---------------------------------------------------------------------------
// AI 판정 브로드캐스트 — 2304 / 2305
//
// **아직 팀 계약이 아닙니다.** 설계 근거와 검증 규칙은 저장소에 올리지 않는 로컬 문서
// `Client/Docs/Project/Dev/AiVerdictLocal/PACKET_DESIGN.md`에 있습니다. 받아들여지면
// 그 배치표를 `PACKET_SPEC.md §10.5~10.6`으로 옮기고 C++ 코덱과 함께 확정해야 합니다.
//
// 왜 필요한가: AI 판정 점수가 순위에 들어가는데(`PaintingReview.CombinedRoundScore`)
// 지금은 클라이언트마다 따로 판정을 불러서, 같은 그림에 다른 점수가 나오면 순위가
// 사람마다 갈립니다. 판정은 호스트에서 한 번만 하고 결과를 방 전체가 같은 값으로
// 받아야 합니다.
//
// 헤더는 4바이트입니다 — 2300번대는 호스트 권위 계열(2707~2712)의 8바이트가 아닙니다.
// ---------------------------------------------------------------------------

/// <summary>
/// 점수를 낸 판정기의 종류입니다. <b>이 필드가 없으면 안 됩니다</b> — 화면과 점수판이
/// "진짜 AI 판정인가, 서버가 없어서 칠한 넓이로 낸 값인가"를 구분할 수 없게 됩니다.
/// </summary>
/// <remarks><see cref="ArtworkVerdict.Source"/> 문자열을 그대로 싣지 않고 숫자로 바꾸는
/// 것은 와이어에 자유 문자열을 늘리지 않기 위해서입니다.</remarks>
public enum eAiJudgeSource : byte
{
    Unknown = 0,

    /// <summary>외부 비전 모델(<c>gms</c>).</summary>
    Gms = 1,

    /// <summary>프록시 모의 판정(<c>mock</c>). 크레딧을 쓰지 않는 개발용입니다.</summary>
    Mock = 2,

    /// <summary>칠한 넓이 기준 대체 채점(<c>coverage</c>). 그림 내용을 보지 않습니다.</summary>
    Coverage = 3,

    /// <summary>기기 내 분류기(<c>ondevice</c>). 아직 붙지 않았지만 번호를 비워 둡니다 —
    /// 나중에 값을 바꾸면 이미 돌던 빌드와 어긋납니다.</summary>
    OnDevice = 4,
}

public static class AiVerdictProtocol
{
    /// <summary>한 번에 실을 수 있는 판정 수입니다. 평가 목록과 같은 상한을 씁니다.</summary>
    public const byte MaximumVerdictCount = EvaluationProtocol.MaximumEvaluationCount;

    /// <summary>"AI가 본 것"의 상한입니다. 화면 한 줄에 들어갈 길이면 충분합니다.</summary>
    public const ushort MaximumSeenByteLength = 60;

    /// <summary><see cref="AiVerdictEntry.Matched"/>가 실리는 비트입니다.</summary>
    public const byte FlagMatched = 0x01;

    /// <summary>정의된 비트 외에 무엇이 서 있으면 거부합니다 — 뜻을 모르는 값을
    /// 받아 두면 나중에 비트를 추가할 때 옛 클라이언트가 조용히 오동작합니다.</summary>
    public const byte KnownFlags = FlagMatched;

    /// <summary><see cref="ArtworkVerdict.Source"/> 문자열을 와이어 값으로 바꿉니다.
    /// 모르는 문자열은 <see cref="eAiJudgeSource.Unknown"/>입니다 — 판정을 버리지는
    /// 않습니다. 점수는 유효한데 출처 이름만 새로 생긴 경우일 수 있습니다.</summary>
    public static eAiJudgeSource ToJudgeSource(string source)
    {
        if (string.IsNullOrEmpty(source)) return eAiJudgeSource.Unknown;

        switch (source)
        {
            case "gms": return eAiJudgeSource.Gms;
            case "mock": return eAiJudgeSource.Mock;
            case "coverage": return eAiJudgeSource.Coverage;
            case "ondevice": return eAiJudgeSource.OnDevice;
            default: return eAiJudgeSource.Unknown;
        }
    }

    /// <summary>와이어 값을 화면·로그에 쓰는 문자열로 되돌립니다.</summary>
    public static string ToSourceName(eAiJudgeSource source)
    {
        switch (source)
        {
            case eAiJudgeSource.Gms: return "gms";
            case eAiJudgeSource.Mock: return "mock";
            case eAiJudgeSource.Coverage: return "coverage";
            case eAiJudgeSource.OnDevice: return "ondevice";
            default: return "unknown";
        }
    }
}

/// <summary>판정 한 건입니다.</summary>
public sealed class AiVerdictEntry
{
    public AiVerdictEntry(ulong targetPlayerIdentifier, byte score, bool matched,
        eAiJudgeSource source, string comment = null, string seen = null)
    {
        TargetPlayerIdentifier = targetPlayerIdentifier;
        Score = score;
        Matched = matched;
        Source = source;
        Comment = comment ?? string.Empty;
        Seen = seen ?? string.Empty;
    }

    /// <summary><b>그림을 그린 사람</b>의 PlayerId입니다. 2300과 같은 식별 방식입니다 —
    /// 도둑질 때문에 그린 사람과 집 주인이 달라질 수 있는데, 작품의 정체성은 그린 사람
    /// 쪽이 라운드 내내 고정됩니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    public byte Score { get; }
    public bool Matched { get; }
    public eAiJudgeSource Source { get; }
    public string Comment { get; }
    public string Seen { get; }
}

/// <summary>
/// 호스트가 이번 라운드의 AI 판정을 서버에 올립니다(2304). <b>현재 호스트만 보냅니다.</b>
/// </summary>
/// <remarks>
/// 응답 패킷이 없습니다. 서버는 거절을 조용히 버리고, 받아들이면 2305를 방에 보냅니다
/// (2300과 같은 관례). <b>실패한 판정은 싣지 않습니다</b> — 0점으로 실으면 아무도 그림을
/// 본 적이 없는데 순위가 바뀝니다.
/// </remarks>
public sealed class HostAiVerdictRequest : INetworkMessage
{
    public HostAiVerdictRequest(uint gameLoopId, byte currentRound,
        IReadOnlyList<AiVerdictEntry> verdicts)
    {
        GameLoopId = gameLoopId;
        CurrentRound = currentRound;
        Verdicts = AiVerdictCodecShared.Copy(verdicts);
    }

    public uint GameLoopId { get; }
    public byte CurrentRound { get; }
    public IReadOnlyList<AiVerdictEntry> Verdicts { get; }

    /// <summary>고정부 크기입니다 — `gameLoopId` 4 + `currentRound` 1 + `count` 1.</summary>
    public const int PrefixBodySize = 6;
}

/// <summary>서버가 방 전체에 확정 판정을 뿌립니다(2305).</summary>
public sealed class AiVerdictNotification : INetworkMessage
{
    public AiVerdictNotification(uint gameLoopId, byte currentRound, uint revision,
        IReadOnlyList<AiVerdictEntry> verdicts)
    {
        GameLoopId = gameLoopId;
        CurrentRound = currentRound;
        Revision = revision;
        Verdicts = AiVerdictCodecShared.Copy(verdicts);
    }

    public uint GameLoopId { get; }
    public byte CurrentRound { get; }

    /// <summary>갱신마다 증가합니다. 받는 쪽은 <b>낮은 값을 버립니다</b> — 없으면 늦게
    /// 도착한 옛 값이 새 값을 덮어씁니다(2301의 <c>revision</c>과 같은 이유).</summary>
    public uint Revision { get; }

    public IReadOnlyList<AiVerdictEntry> Verdicts { get; }

    /// <summary>고정부 크기입니다 — 위 셋 + `revision` 4.</summary>
    public const int PrefixBodySize = 10;
}

/// <summary>2304와 2305가 같은 항목 구조를 쓰므로 읽고 쓰는 코드를 한곳에 둡니다.</summary>
internal static class AiVerdictCodecShared
{
    internal static IReadOnlyList<AiVerdictEntry> Copy(IReadOnlyList<AiVerdictEntry> source)
    {
        if (source == null || source.Count == 0) return Array.Empty<AiVerdictEntry>();
        AiVerdictEntry[] copy = new AiVerdictEntry[source.Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
        return Array.AsReadOnly(copy);
    }

    internal static void ValidateHeader(uint gameLoopId, byte currentRound, int count)
    {
        if (gameLoopId == 0)
            throw new ProtocolViolationException("AI verdict GameLoopId cannot be 0.");
        if (currentRound == 0)
            throw new ProtocolViolationException("AI verdict CurrentRound cannot be 0.");
        if (count <= 0 || count > AiVerdictProtocol.MaximumVerdictCount)
            throw new ProtocolViolationException(
                $"AI verdict count {count} must be 1..{AiVerdictProtocol.MaximumVerdictCount}.");
    }

    internal static void ValidateEntry(AiVerdictEntry entry)
    {
        if (entry.TargetPlayerIdentifier == 0)
            throw new ProtocolViolationException("AI verdict TargetPlayerIdentifier cannot be 0.");
        if (entry.Score > EvaluationProtocol.MaximumScore)
            throw new ProtocolViolationException(
                $"AI verdict score {entry.Score} exceeds {EvaluationProtocol.MaximumScore}.");
        if (!Enum.IsDefined(typeof(eAiJudgeSource), entry.Source))
            throw new ProtocolViolationException($"Unknown AI judge source {(byte)entry.Source}.");
    }

    internal static void WriteEntries(PacketWriter writer, IReadOnlyList<AiVerdictEntry> verdicts)
    {
        var seenIdentifiers = new HashSet<ulong>();

        for (int i = 0; i < verdicts.Count; i++)
        {
            AiVerdictEntry entry = verdicts[i]
                ?? throw new ArgumentException("AI verdict entry cannot be null.", nameof(verdicts));
            ValidateEntry(entry);

            if (!seenIdentifiers.Add(entry.TargetPlayerIdentifier))
                throw new ProtocolViolationException(
                    $"Duplicate AI verdict TargetPlayerIdentifier {entry.TargetPlayerIdentifier}.");

            byte[] comment = PacketWriter.Utf8Bytes(
                entry.Comment, EvaluationProtocol.MaximumCommentByteLength, nameof(entry.Comment));
            byte[] seen = PacketWriter.Utf8Bytes(
                entry.Seen, AiVerdictProtocol.MaximumSeenByteLength, nameof(entry.Seen));

            writer.WriteUInt64(entry.TargetPlayerIdentifier);
            writer.WriteUInt8(entry.Score);
            writer.WriteUInt8(entry.Matched ? AiVerdictProtocol.FlagMatched : (byte)0);
            writer.WriteUInt8((byte)entry.Source);
            writer.WriteUInt8(0);                                   // reserved
            writer.WriteUInt16((ushort)comment.Length);
            writer.WriteUInt16((ushort)seen.Length);

            // 길이 필드 둘이 본문보다 앞에 모여 있습니다 — 1000 RoomCreateRequest와 같은
            // 관례이며 순서를 지켜야 합니다.
            writer.WriteRaw(comment);
            writer.WriteRaw(seen);
        }
    }

    internal static AiVerdictEntry[] ReadEntries(ref PacketReader reader, byte count)
    {
        AiVerdictEntry[] entries = new AiVerdictEntry[count];
        var seenIdentifiers = new HashSet<ulong>();

        for (int i = 0; i < entries.Length; i++)
        {
            ulong targetPlayerIdentifier = reader.ReadUInt64();
            byte score = reader.ReadUInt8();
            byte flags = reader.ReadUInt8();
            byte source = reader.ReadUInt8();
            byte reserved = reader.ReadUInt8();

            if ((flags & ~AiVerdictProtocol.KnownFlags) != 0)
                throw new ProtocolViolationException($"Unknown AI verdict flags 0x{flags:X2}.");
            if (reserved != 0)
                throw new ProtocolViolationException("AI verdict reserved byte must be 0.");

            ushort commentLength = reader.ReadUInt16();
            ushort seenLength = reader.ReadUInt16();

            if (commentLength > EvaluationProtocol.MaximumCommentByteLength)
                throw new ProtocolViolationException(
                    $"AI verdict comment is {commentLength} bytes; maximum is " +
                    $"{EvaluationProtocol.MaximumCommentByteLength}.");
            if (seenLength > AiVerdictProtocol.MaximumSeenByteLength)
                throw new ProtocolViolationException(
                    $"AI verdict seen text is {seenLength} bytes; maximum is " +
                    $"{AiVerdictProtocol.MaximumSeenByteLength}.");

            string comment = reader.ReadUtf8(commentLength);
            string seen = reader.ReadUtf8(seenLength);

            var entry = new AiVerdictEntry(targetPlayerIdentifier, score,
                (flags & AiVerdictProtocol.FlagMatched) != 0, (eAiJudgeSource)source,
                comment, seen);
            ValidateEntry(entry);

            if (!seenIdentifiers.Add(entry.TargetPlayerIdentifier))
                throw new ProtocolViolationException(
                    $"Duplicate AI verdict TargetPlayerIdentifier {entry.TargetPlayerIdentifier}.");

            entries[i] = entry;
        }

        return entries;
    }
}

public sealed class HostAiVerdictRequestCodec : IPayloadCodec<HostAiVerdictRequest>
{
    public byte[] Encode(HostAiVerdictRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        AiVerdictCodecShared.ValidateHeader(
            message.GameLoopId, message.CurrentRound, message.Verdicts.Count);

        PacketWriter writer = new PacketWriter(HostAiVerdictRequest.PrefixBodySize);
        writer.WriteUInt32(message.GameLoopId);
        writer.WriteUInt8(message.CurrentRound);
        writer.WriteUInt8((byte)message.Verdicts.Count);
        AiVerdictCodecShared.WriteEntries(writer, message.Verdicts);
        return writer.ToArray();
    }

    public HostAiVerdictRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        uint gameLoopId = reader.ReadUInt32();
        byte currentRound = reader.ReadUInt8();
        byte count = reader.ReadUInt8();
        AiVerdictCodecShared.ValidateHeader(gameLoopId, currentRound, count);

        AiVerdictEntry[] entries = AiVerdictCodecShared.ReadEntries(ref reader, count);
        reader.EnsureFullyConsumed(nameof(HostAiVerdictRequest));
        return new HostAiVerdictRequest(gameLoopId, currentRound, entries);
    }
}

public sealed class AiVerdictNotificationCodec : IPayloadCodec<AiVerdictNotification>
{
    public byte[] Encode(AiVerdictNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        AiVerdictCodecShared.ValidateHeader(
            message.GameLoopId, message.CurrentRound, message.Verdicts.Count);

        PacketWriter writer = new PacketWriter(AiVerdictNotification.PrefixBodySize);
        writer.WriteUInt32(message.GameLoopId);
        writer.WriteUInt8(message.CurrentRound);
        writer.WriteUInt8((byte)message.Verdicts.Count);
        writer.WriteUInt32(message.Revision);
        AiVerdictCodecShared.WriteEntries(writer, message.Verdicts);
        return writer.ToArray();
    }

    public AiVerdictNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        uint gameLoopId = reader.ReadUInt32();
        byte currentRound = reader.ReadUInt8();
        byte count = reader.ReadUInt8();
        uint revision = reader.ReadUInt32();
        AiVerdictCodecShared.ValidateHeader(gameLoopId, currentRound, count);

        AiVerdictEntry[] entries = AiVerdictCodecShared.ReadEntries(ref reader, count);
        reader.EnsureFullyConsumed(nameof(AiVerdictNotification));
        return new AiVerdictNotification(gameLoopId, currentRound, revision, entries);
    }
}
