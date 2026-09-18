using System;
using System.Collections.Generic;

public enum MatchRankingStatus : byte { AwaitingDeathmatch = 1, Deathmatch = 2, Final = 3 }

public sealed class MatchRankingNotification : INetworkMessage
{
    public MatchRankingNotification(uint gameLoopId, MatchRankingStatus status,
        IReadOnlyList<ServerFinalScoreEntry> entries, IReadOnlyList<ulong> deathmatchPlayers)
    {
        GameLoopId = gameLoopId; Status = status;
        Entries = new List<ServerFinalScoreEntry>(entries).AsReadOnly();
        DeathmatchPlayers = new List<ulong>(deathmatchPlayers).AsReadOnly();
    }
    public uint GameLoopId { get; }
    public MatchRankingStatus Status { get; }
    public IReadOnlyList<ServerFinalScoreEntry> Entries { get; }
    public IReadOnlyList<ulong> DeathmatchPlayers { get; }
}

/// <summary>
/// 결투가 끝난 순서를 서버에 제출합니다(2303). <b>현재 호스트만 보냅니다.</b>
/// </summary>
/// <remarks>
/// 서버는 이 순서를 검증한 뒤 최상위 동점 그룹만 1..N위로 확정하고 2302(Status=3)를
/// 내려 준 다음 2901로 판을 닫습니다. 승패를 서버가 다시 시뮬레이션하지는 않습니다 —
/// <b>호스트의 판정을 그대로 받되 명단 일치만 엄격히 봅니다.</b> 누락·중복·비참가자·
/// 이전 판·조기 제출은 거절됩니다.
/// </remarks>
public sealed class DeathmatchResultRequest : INetworkMessage
{
    public DeathmatchResultRequest(uint gameLoopId, IReadOnlyList<ulong> orderedPlayers)
    {
        GameLoopId = gameLoopId;
        OrderedPlayers = new List<ulong>(orderedPlayers).AsReadOnly();
    }

    public uint GameLoopId { get; }

    /// <summary>1위부터 최하위까지입니다. 시작 시 고정된 참가자 전원이 빠짐없이 들어갑니다.</summary>
    public IReadOnlyList<ulong> OrderedPlayers { get; }
}

public sealed class DeathmatchResultRequestCodec : IPayloadCodec<DeathmatchResultRequest>
{
    public byte[] Encode(DeathmatchResultRequest message)
    {
        Validate(message);
        var writer = new PacketWriter(5);
        writer.WriteUInt32(message.GameLoopId);
        writer.WriteUInt8((byte)message.OrderedPlayers.Count);
        foreach (var player in message.OrderedPlayers) writer.WriteUInt64(player);
        return writer.ToArray();
    }

    public DeathmatchResultRequest Decode(ReadOnlyMemory<byte> payload)
    {
        var reader = new PacketReader(payload.Span);
        uint loop = reader.ReadUInt32();
        byte count = reader.ReadUInt8();
        var players = new ulong[count];
        for (int i = 0; i < count; i++) players[i] = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(DeathmatchResultRequest));
        var message = new DeathmatchResultRequest(loop, players);
        Validate(message);
        return message;
    }

    private static void Validate(DeathmatchResultRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        if (message.GameLoopId == 0)
            throw new ProtocolViolationException("Deathmatch result needs a game loop id.");
        int count = message.OrderedPlayers.Count;
        if (count < 2 || count > 6)
            throw new ProtocolViolationException("Deathmatch result needs 2~6 players.");

        // 중복은 서버가 거절합니다. 보내기 전에 잡아야 원인이 드러납니다 — 서버는
        // deathmatch_result_rejected 한 줄만 남기고 판은 계속 멈춰 있습니다.
        var seen = new HashSet<ulong>();
        foreach (var player in message.OrderedPlayers)
        {
            if (player == 0)
                throw new ProtocolViolationException("Deathmatch result has an empty player id.");
            if (!seen.Add(player))
                throw new ProtocolViolationException(
                    $"Duplicate deathmatch player {player}.");
        }
    }
}

public sealed class MatchRankingNotificationCodec : IPayloadCodec<MatchRankingNotification>
{
    public byte[] Encode(MatchRankingNotification message)
    {
        Validate(message);
        var writer = new PacketWriter(7);
        writer.WriteUInt32(message.GameLoopId);
        writer.WriteUInt8((byte)message.Status);
        writer.WriteUInt8((byte)message.Entries.Count);
        writer.WriteUInt8((byte)message.DeathmatchPlayers.Count);
        foreach (var entry in message.Entries)
        {
            writer.WriteUInt64(entry.PlayerIdentifier);
            writer.WriteSingle(entry.TotalScore);
            writer.WriteUInt8(entry.Rank);
        }
        foreach (var player in message.DeathmatchPlayers) writer.WriteUInt64(player);
        return writer.ToArray();
    }
    public MatchRankingNotification Decode(ReadOnlyMemory<byte> payload)
    {
        var reader = new PacketReader(payload.Span);
        uint loop = reader.ReadUInt32();
        var status = (MatchRankingStatus)reader.ReadUInt8();
        byte count = reader.ReadUInt8(), fighterCount = reader.ReadUInt8();
        if (count == 0 || count > EvaluationProtocol.MaximumEvaluationCount || fighterCount > count)
            throw new ProtocolViolationException("Invalid ranking counts.");
        var entries = new ServerFinalScoreEntry[count];
        for (int i = 0; i < count; i++)
        {
            ulong player = reader.ReadUInt64();
            float score = reader.ReadFiniteSingle("TotalScore");
            byte rank = reader.ReadUInt8();
            if (player == 0 || score < 0 || rank == 0 || rank > count)
                throw new ProtocolViolationException("Invalid ranking entry.");
            entries[i] = new ServerFinalScoreEntry(player, score, rank);
        }
        var fighters = new ulong[fighterCount];
        for (int i = 0; i < fighters.Length; i++) fighters[i] = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(MatchRankingNotification));
        var message = new MatchRankingNotification(loop, status, entries, fighters);
        Validate(message);
        return message;
    }
    private static void Validate(MatchRankingNotification message)
    {
        if (message == null || message.GameLoopId == 0 || (byte)message.Status < 1 || (byte)message.Status > 3 ||
            message.Entries.Count == 0 || message.Entries.Count > EvaluationProtocol.MaximumEvaluationCount ||
            message.DeathmatchPlayers.Count > message.Entries.Count || message.DeathmatchPlayers.Count == 1 ||
            (message.Status != MatchRankingStatus.Final && message.DeathmatchPlayers.Count < 2))
            throw new ProtocolViolationException("Invalid ranking header.");
        var ids = new HashSet<ulong>();
        byte previous = 0;
        foreach (var entry in message.Entries)
        {
            if (entry == null || !ids.Add(entry.PlayerIdentifier) || entry.Rank == 0 ||
                entry.Rank > message.Entries.Count || entry.Rank < previous)
                throw new ProtocolViolationException("Invalid ranking entry.");
            previous = entry.Rank;
        }
        if (message.Entries[0].Rank != 1)
            throw new ProtocolViolationException("Ranking must start at rank 1.");
        var fighters = new HashSet<ulong>();
        foreach (var player in message.DeathmatchPlayers)
            if (!ids.Contains(player) || !fighters.Add(player))
                throw new ProtocolViolationException("Invalid deathmatch participant.");
    }
}

public static class EvaluationProtocol
{
    // Server MaxRoomPlayerCount (RoomTypes.h). Keep this wire limit in sync with the server.
    public const byte MaximumEvaluationCount = 6;
    public const byte MaximumScore = 10;
    public const ushort MaximumCommentByteLength = 120;
}

public sealed class EvaluationEntry
{
    public EvaluationEntry(ulong artworkIdentifier, byte score, string comment = null)
    {
        ArtworkIdentifier = artworkIdentifier;
        Score = score;
        Comment = comment ?? string.Empty;
    }

    public ulong ArtworkIdentifier { get; }
    public byte Score { get; }
    public string Comment { get; }
}

/// <summary>
/// 현재 평가자가 이번 라운드에 입력한 평가 목록 전체를 서버에 제출합니다(2300).
/// 같은 평가자가 다시 보내면 서버는 이전 목록을 이 목록으로 교체합니다.
/// </summary>
public sealed class SubmitReviewRequest : INetworkMessage
{
    public SubmitReviewRequest(
        uint gameLoopId, byte currentRound, IReadOnlyList<EvaluationEntry> evaluations)
    {
        GameLoopId = gameLoopId;
        CurrentRound = currentRound;
        Evaluations = Copy(evaluations);
    }

    public uint GameLoopId { get; }
    public byte CurrentRound { get; }
    public IReadOnlyList<EvaluationEntry> Evaluations { get; }
    public const int PrefixBodySize = 6;

    private static IReadOnlyList<EvaluationEntry> Copy(IReadOnlyList<EvaluationEntry> source)
    {
        if (source == null || source.Count == 0) return Array.Empty<EvaluationEntry>();
        EvaluationEntry[] copy = new EvaluationEntry[source.Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
        return Array.AsReadOnly(copy);
    }
}

public sealed class ArtworkEvaluationResult
{
    public ArtworkEvaluationResult(
        ulong artworkIdentifier, float averageScore, IReadOnlyList<string> comments)
    {
        ArtworkIdentifier = artworkIdentifier;
        AverageScore = averageScore;
        Comments = Copy(comments);
    }

    public ulong ArtworkIdentifier { get; }
    public float AverageScore { get; }
    public IReadOnlyList<string> Comments { get; }

    private static IReadOnlyList<string> Copy(IReadOnlyList<string> source)
    {
        if (source == null || source.Count == 0) return Array.Empty<string>();
        string[] copy = new string[source.Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = source[i] ?? string.Empty;
        return Array.AsReadOnly(copy);
    }
}

/// <summary>서버가 라운드 종료 시 브로드캐스트하는 전체 작품 평가 결과입니다(2301).</summary>
public sealed class EvaluationResultNotification : INetworkMessage
{
    public EvaluationResultNotification(
        uint gameLoopId, byte currentRound, IReadOnlyList<ArtworkEvaluationResult> artworkResults)
    {
        GameLoopId = gameLoopId;
        CurrentRound = currentRound;
        ArtworkResults = Copy(artworkResults);
    }

    public uint GameLoopId { get; }
    public byte CurrentRound { get; }
    public IReadOnlyList<ArtworkEvaluationResult> ArtworkResults { get; }
    public const int PrefixBodySize = 6;

    private static IReadOnlyList<ArtworkEvaluationResult> Copy(
        IReadOnlyList<ArtworkEvaluationResult> source)
    {
        if (source == null || source.Count == 0) return Array.Empty<ArtworkEvaluationResult>();
        ArtworkEvaluationResult[] copy = new ArtworkEvaluationResult[source.Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
        return Array.AsReadOnly(copy);
    }
}

public sealed class SubmitReviewRequestCodec : IPayloadCodec<SubmitReviewRequest>
{
    public byte[] Encode(SubmitReviewRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        ValidateHeader(message.GameLoopId, message.CurrentRound, message.Evaluations.Count);

        PacketWriter writer = new PacketWriter(SubmitReviewRequest.PrefixBodySize);
        writer.WriteUInt32(message.GameLoopId);
        writer.WriteUInt8(message.CurrentRound);
        writer.WriteUInt8((byte)message.Evaluations.Count);
        var artworkIdentifiers = new HashSet<ulong>();
        for (int i = 0; i < message.Evaluations.Count; i++)
        {
            EvaluationEntry entry = message.Evaluations[i]
                ?? throw new ArgumentException("Evaluation entry cannot be null.", nameof(message));
            ValidateEntry(entry);
            if (!artworkIdentifiers.Add(entry.ArtworkIdentifier))
                throw new ProtocolViolationException(
                    $"Duplicate evaluation ArtworkIdentifier {entry.ArtworkIdentifier}.");
            byte[] comment = PacketWriter.Utf8Bytes(
                entry.Comment, EvaluationProtocol.MaximumCommentByteLength, nameof(entry.Comment));
            writer.WriteUInt64(entry.ArtworkIdentifier);
            writer.WriteUInt8(entry.Score);
            writer.WriteUInt16((ushort)comment.Length);
            writer.WriteRaw(comment);
        }
        return writer.ToArray();
    }

    public SubmitReviewRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        uint gameLoopId = reader.ReadUInt32();
        byte currentRound = reader.ReadUInt8();
        byte count = reader.ReadUInt8();
        ValidateHeader(gameLoopId, currentRound, count);

        EvaluationEntry[] entries = new EvaluationEntry[count];
        var artworkIdentifiers = new HashSet<ulong>();
        for (int i = 0; i < entries.Length; i++)
        {
            ulong artworkId = reader.ReadUInt64();
            byte score = reader.ReadUInt8();
            ushort commentLength = reader.ReadUInt16();
            if (commentLength > EvaluationProtocol.MaximumCommentByteLength)
                throw new ProtocolViolationException(
                    $"Evaluation comment is {commentLength} bytes; maximum is " +
                    $"{EvaluationProtocol.MaximumCommentByteLength}.");
            EvaluationEntry entry = new EvaluationEntry(
                artworkId, score, reader.ReadUtf8(commentLength));
            ValidateEntry(entry);
            if (!artworkIdentifiers.Add(entry.ArtworkIdentifier))
                throw new ProtocolViolationException(
                    $"Duplicate evaluation ArtworkIdentifier {entry.ArtworkIdentifier}.");
            entries[i] = entry;
        }

        reader.EnsureFullyConsumed(nameof(SubmitReviewRequest));
        return new SubmitReviewRequest(gameLoopId, currentRound, entries);
    }

    private static void ValidateHeader(uint gameLoopId, byte currentRound, int count)
    {
        if (gameLoopId == 0)
            throw new ProtocolViolationException("Evaluation GameLoopId cannot be 0.");
        if (currentRound == 0)
            throw new ProtocolViolationException("Evaluation CurrentRound cannot be 0.");
        if (count < 0 || count > EvaluationProtocol.MaximumEvaluationCount)
            throw new ProtocolViolationException(
                $"Evaluation count {count} exceeds {EvaluationProtocol.MaximumEvaluationCount}.");
    }

    private static void ValidateEntry(EvaluationEntry entry)
    {
        if (entry.ArtworkIdentifier == 0)
            throw new ProtocolViolationException("Evaluation ArtworkIdentifier cannot be 0.");
        if (entry.Score > EvaluationProtocol.MaximumScore)
            throw new ProtocolViolationException(
                $"Evaluation score {entry.Score} exceeds {EvaluationProtocol.MaximumScore}.");
    }
}

public sealed class EvaluationResultNotificationCodec
    : IPayloadCodec<EvaluationResultNotification>
{
    public byte[] Encode(EvaluationResultNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        ValidateHeader(message.GameLoopId, message.CurrentRound, message.ArtworkResults.Count);

        PacketWriter writer = new PacketWriter(EvaluationResultNotification.PrefixBodySize);
        writer.WriteUInt32(message.GameLoopId);
        writer.WriteUInt8(message.CurrentRound);
        writer.WriteUInt8((byte)message.ArtworkResults.Count);
        var artworkIdentifiers = new HashSet<ulong>();
        for (int i = 0; i < message.ArtworkResults.Count; i++)
        {
            ArtworkEvaluationResult result = message.ArtworkResults[i]
                ?? throw new ArgumentException("Artwork result cannot be null.", nameof(message));
            ValidateResult(result);
            if (!artworkIdentifiers.Add(result.ArtworkIdentifier))
                throw new ProtocolViolationException(
                    $"Duplicate artwork result identifier {result.ArtworkIdentifier}.");
            if (result.Comments.Count > EvaluationProtocol.MaximumEvaluationCount)
                throw new ProtocolViolationException(
                    $"Evaluation comment count exceeds {EvaluationProtocol.MaximumEvaluationCount}.");

            writer.WriteUInt64(result.ArtworkIdentifier);
            writer.WriteSingle(result.AverageScore);
            writer.WriteUInt8((byte)result.Comments.Count);
            for (int commentIndex = 0; commentIndex < result.Comments.Count; commentIndex++)
            {
                byte[] comment = PacketWriter.Utf8Bytes(
                    result.Comments[commentIndex], EvaluationProtocol.MaximumCommentByteLength,
                    "EvaluationComment");
                writer.WriteUInt16((ushort)comment.Length);
                writer.WriteRaw(comment);
            }
        }
        return writer.ToArray();
    }

    public EvaluationResultNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        uint gameLoopId = reader.ReadUInt32();
        byte currentRound = reader.ReadUInt8();
        byte artworkCount = reader.ReadUInt8();
        ValidateHeader(gameLoopId, currentRound, artworkCount);

        ArtworkEvaluationResult[] results = new ArtworkEvaluationResult[artworkCount];
        var artworkIdentifiers = new HashSet<ulong>();
        for (int i = 0; i < results.Length; i++)
        {
            ulong artworkId = reader.ReadUInt64();
            float averageScore = reader.ReadFiniteSingle("AverageScore");
            byte commentCount = reader.ReadUInt8();
            if (commentCount > EvaluationProtocol.MaximumEvaluationCount)
                throw new ProtocolViolationException(
                    $"Evaluation comment count {commentCount} exceeds " +
                    $"{EvaluationProtocol.MaximumEvaluationCount}.");
            string[] comments = new string[commentCount];
            for (int commentIndex = 0; commentIndex < comments.Length; commentIndex++)
            {
                ushort commentLength = reader.ReadUInt16();
                if (commentLength > EvaluationProtocol.MaximumCommentByteLength)
                    throw new ProtocolViolationException(
                        $"Evaluation comment is {commentLength} bytes; maximum is " +
                        $"{EvaluationProtocol.MaximumCommentByteLength}.");
                comments[commentIndex] = reader.ReadUtf8(commentLength);
            }
            ArtworkEvaluationResult result = new ArtworkEvaluationResult(
                artworkId, averageScore, comments);
            ValidateResult(result);
            if (!artworkIdentifiers.Add(result.ArtworkIdentifier))
                throw new ProtocolViolationException(
                    $"Duplicate artwork result identifier {result.ArtworkIdentifier}.");
            results[i] = result;
        }

        reader.EnsureFullyConsumed(nameof(EvaluationResultNotification));
        return new EvaluationResultNotification(gameLoopId, currentRound, results);
    }

    private static void ValidateHeader(uint gameLoopId, byte currentRound, int count)
    {
        if (gameLoopId == 0)
            throw new ProtocolViolationException("Evaluation result GameLoopId cannot be 0.");
        if (currentRound == 0)
            throw new ProtocolViolationException("Evaluation result CurrentRound cannot be 0.");
        if (count < 0 || count > EvaluationProtocol.MaximumEvaluationCount)
            throw new ProtocolViolationException(
                $"Artwork result count {count} exceeds {EvaluationProtocol.MaximumEvaluationCount}.");
    }

    private static void ValidateResult(ArtworkEvaluationResult result)
    {
        if (result.ArtworkIdentifier == 0)
            throw new ProtocolViolationException("Artwork result identifier cannot be 0.");
        if (float.IsNaN(result.AverageScore) || float.IsInfinity(result.AverageScore) ||
            result.AverageScore < 0f || result.AverageScore > EvaluationProtocol.MaximumScore)
            throw new ProtocolViolationException(
                $"Artwork average score {result.AverageScore} is outside 0.." +
                $"{EvaluationProtocol.MaximumScore}.");
    }
}
