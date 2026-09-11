using System;
using System.Collections.Generic;

/*
 * 낮 페이즈 붓질 동기화 패킷입니다 (2100~2103 Day Phase / Drawing).
 *
 * <b>정본은 C++ 서버의 DrawPacket.h 입니다.</b> 클라이언트에는 리스(lease)·캔버스 커밋
 * 기반의 다른 드로잉 계약이 들어 있었는데, 서버에는 그 개념이 아예 없고(‘Lease’ 문자열
 * 0건) v5 패키지도 2100~2103을 "existing"으로 인정한 뒤 2104~2111을 얹습니다. 즉 리스
 * 계약이 계약 밖 구현이었습니다.
 *
 * 캔버스를 가리키는 키는 CanvasId가 아니라 <b>TargetPlayerIdentifier(PlayerId)</b>입니다.
 * 도둑질 때문에 "그린 사람"과 "지금 그림을 가진 사람"이 달라질 수 있는데, 캔버스의
 * 정체성은 원래 주인 쪽이 라운드 내내 고정되기 때문입니다 — 평가(2300)가 대상을 그린
 * 사람의 PlayerId로 지목하는 것과 같은 이유입니다.
 */

/// <summary>붓질 한 조각의 상태입니다. 서버 <c>DrawPacket::StrokeFlags</c>와 값이 같아야 합니다.</summary>
[Flags]
public enum DrawStrokeFlags : byte
{
    None = 0,

    /// <summary>이 조각이 붓질의 시작입니다.</summary>
    Begin = 1 << 0,

    /// <summary>이 조각으로 붓질이 끝납니다.</summary>
    End = 1 << 1,
}

/// <summary>정규화된 캔버스 좌표입니다. 0~65535가 0~1에 대응합니다.</summary>
public readonly struct DrawPoint
{
    public DrawPoint(ushort x, ushort y)
    {
        X = x;
        Y = y;
    }

    public ushort X { get; }
    public ushort Y { get; }

    /// <summary>서버 와이어의 크기입니다(uint16 둘).</summary>
    public const int Size = 4;

    public const float NormalizedMaximum = 65535f;

    /// <summary>0~1 UV를 와이어 값으로 바꿉니다. 범위 밖은 잘라 냅니다.</summary>
    public static DrawPoint FromUv(float u, float v) =>
        new DrawPoint(Quantize(u), Quantize(v));

    public float U => X / NormalizedMaximum;
    public float V => Y / NormalizedMaximum;

    private static ushort Quantize(float value)
    {
        if (float.IsNaN(value)) return 0;

        float scaled = value * NormalizedMaximum;
        if (scaled <= 0f) return 0;
        if (scaled >= NormalizedMaximum) return ushort.MaxValue;
        return (ushort)(scaled + 0.5f);
    }
}

// ---------------------------------------------------------------- C2S (2100)

/// <summary>내 붓질 한 조각을 서버로 올립니다. 서버가 방 인원에게 2101로 중계합니다.</summary>
public sealed class DrawStrokeChunkRequest : INetworkMessage
{
    public DrawStrokeChunkRequest(
        ulong targetPlayerIdentifier,
        ulong strokeIdentifier,
        uint chunkSequence,
        DrawStrokeFlags flags,
        uint color,
        ushort brushSize,
        IReadOnlyList<DrawPoint> points)
    {
        TargetPlayerIdentifier = targetPlayerIdentifier;
        StrokeIdentifier = strokeIdentifier;
        ChunkSequence = chunkSequence;
        Flags = flags;
        Color = color;
        BrushSize = brushSize;
        Points = points ?? Array.Empty<DrawPoint>();
    }

    /// <summary>이 붓질이 올라가는 캔버스의 주인입니다. 남의 캔버스면 사보타주입니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    /// <summary>한 번의 붓질을 잇는 번호입니다. 조각이 나뉘어도 같은 값입니다.</summary>
    public ulong StrokeIdentifier { get; }

    /// <summary>같은 붓질 안에서 0부터 증가합니다. 수신 측이 순서를 되살리는 근거입니다.</summary>
    public uint ChunkSequence { get; }

    public DrawStrokeFlags Flags { get; }

    /// <summary>RGBA8888 (0xRRGGBBAA)입니다.</summary>
    public uint Color { get; }

    public ushort BrushSize { get; }

    public IReadOnlyList<DrawPoint> Points { get; }

    /// <summary>서버 <c>MaximumPointCount</c>와 같아야 합니다.</summary>
    public const int MaximumPointCount = 64;

    /// <summary>헤더를 뺀 고정부 크기입니다. 뒤에 점이 <c>PointCount</c>개 이어집니다.</summary>
    public const int PrefixBodySize = 8 + 8 + 4 + 1 + 4 + 2 + 1;
}

// ---------------------------------------------------------------- S2C (2101)

/// <summary>누군가의 붓질 한 조각입니다. 방 전체가 받습니다.</summary>
public sealed class DrawStrokeChunkNotification : INetworkMessage
{
    public DrawStrokeChunkNotification(
        ulong drawerPlayerIdentifier,
        ulong targetPlayerIdentifier,
        ulong strokeIdentifier,
        uint chunkSequence,
        DrawStrokeFlags flags,
        uint color,
        ushort brushSize,
        IReadOnlyList<DrawPoint> points)
    {
        DrawerPlayerIdentifier = drawerPlayerIdentifier;
        TargetPlayerIdentifier = targetPlayerIdentifier;
        StrokeIdentifier = strokeIdentifier;
        ChunkSequence = chunkSequence;
        Flags = flags;
        Color = color;
        BrushSize = brushSize;
        Points = points ?? Array.Empty<DrawPoint>();
    }

    /// <summary>붓질을 한 사람입니다. <b>내 PlayerId면 내 echo이므로 무시합니다</b> —
    /// 이미 로컬에 그려져 있고, 다시 그리면 같은 선이 두 번 쌓입니다.</summary>
    public ulong DrawerPlayerIdentifier { get; }

    /// <summary>이 붓질이 올라간 캔버스의 주인입니다. 어느 이젤에 그릴지 정합니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    public ulong StrokeIdentifier { get; }
    public uint ChunkSequence { get; }
    public DrawStrokeFlags Flags { get; }
    public uint Color { get; }
    public ushort BrushSize { get; }
    public IReadOnlyList<DrawPoint> Points { get; }

    /// <summary>헤더를 뺀 고정부 크기입니다(작성자 8바이트가 더 붙습니다).</summary>
    public const int PrefixBodySize = 8 + DrawStrokeChunkRequest.PrefixBodySize;
}

// ---------------------------------------------------------------- 코덱

public sealed class DrawStrokeChunkRequestCodec : IPayloadCodec<DrawStrokeChunkRequest>
{
    public byte[] Encode(DrawStrokeChunkRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        if (message.Points.Count > DrawStrokeChunkRequest.MaximumPointCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(message),
                $"한 조각에 점 {message.Points.Count}개는 상한 " +
                $"{DrawStrokeChunkRequest.MaximumPointCount}개를 넘습니다.");
        }

        PacketWriter writer = new PacketWriter(
            DrawStrokeChunkRequest.PrefixBodySize + message.Points.Count * DrawPoint.Size);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        writer.WriteUInt64(message.StrokeIdentifier);
        writer.WriteUInt32(message.ChunkSequence);
        writer.WriteUInt8((byte)message.Flags);
        writer.WriteUInt32(message.Color);
        writer.WriteUInt16(message.BrushSize);
        writer.WriteUInt8((byte)message.Points.Count);
        for (int i = 0; i < message.Points.Count; i++)
        {
            writer.WriteUInt16(message.Points[i].X);
            writer.WriteUInt16(message.Points[i].Y);
        }

        return writer.ToArray();
    }

    public DrawStrokeChunkRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong target = reader.ReadUInt64();
        ulong stroke = reader.ReadUInt64();
        uint sequence = reader.ReadUInt32();
        DrawStrokeFlags flags = (DrawStrokeFlags)reader.ReadUInt8();
        uint color = reader.ReadUInt32();
        ushort brush = reader.ReadUInt16();
        DrawPoint[] points = DrawStrokeCodecUtility.ReadPoints(ref reader);
        reader.EnsureFullyConsumed(nameof(DrawStrokeChunkRequest));

        return new DrawStrokeChunkRequest(
            target, stroke, sequence, flags, color, brush, points);
    }
}

public sealed class DrawStrokeChunkNotificationCodec : IPayloadCodec<DrawStrokeChunkNotification>
{
    public byte[] Encode(DrawStrokeChunkNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(
            DrawStrokeChunkNotification.PrefixBodySize + message.Points.Count * DrawPoint.Size);
        writer.WriteUInt64(message.DrawerPlayerIdentifier);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        writer.WriteUInt64(message.StrokeIdentifier);
        writer.WriteUInt32(message.ChunkSequence);
        writer.WriteUInt8((byte)message.Flags);
        writer.WriteUInt32(message.Color);
        writer.WriteUInt16(message.BrushSize);
        writer.WriteUInt8((byte)message.Points.Count);
        for (int i = 0; i < message.Points.Count; i++)
        {
            writer.WriteUInt16(message.Points[i].X);
            writer.WriteUInt16(message.Points[i].Y);
        }

        return writer.ToArray();
    }

    public DrawStrokeChunkNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong drawer = reader.ReadUInt64();
        ulong target = reader.ReadUInt64();
        ulong stroke = reader.ReadUInt64();
        uint sequence = reader.ReadUInt32();
        DrawStrokeFlags flags = (DrawStrokeFlags)reader.ReadUInt8();
        uint color = reader.ReadUInt32();
        ushort brush = reader.ReadUInt16();
        DrawPoint[] points = DrawStrokeCodecUtility.ReadPoints(ref reader);
        reader.EnsureFullyConsumed(nameof(DrawStrokeChunkNotification));

        // 작성자·대상이 0인 것은 <b>프레이밍이 아니라 내용</b>의 문제입니다. 여기서
        // 던지면 Pump가 프로토콜 위반으로 보고 <b>연결을 끊습니다</b>
        // (TcpNetworkClient.Pump의 catch → HandleClosed). 붓질 한 조각 때문에 세션이
        // 죽으면 호스트가 시뮬레이션을 멈춰 방 전체가 얼어붙습니다. 길이는 바로 위
        // EnsureFullyConsumed가 이미 보장했으므로 스트림 동기는 안전합니다. 값이
        // 이상하면 수신 측(DrawStrokeSync.OnChunk)이 조용히 버립니다.

        return new DrawStrokeChunkNotification(
            drawer, target, stroke, sequence, flags, color, brush, points);
    }
}

internal static class DrawStrokeCodecUtility
{
    /// <summary>
    /// <c>PointCount</c>와 이어지는 점들을 읽습니다.
    ///
    /// 상한을 넘는 개수는 <b>프로토콜 위반으로 거부</b>합니다. 그대로 읽으면 남은 payload를
    /// 넘겨 읽거나, 상한을 믿고 잡아 둔 버퍼를 넘칩니다.
    /// </summary>
    public static DrawPoint[] ReadPoints(ref PacketReader reader)
    {
        byte count = reader.ReadUInt8();
        if (count > DrawStrokeChunkRequest.MaximumPointCount)
        {
            throw new ProtocolViolationException(
                $"붓질 조각의 점이 {count}개입니다. 상한은 " +
                $"{DrawStrokeChunkRequest.MaximumPointCount}개입니다.");
        }

        DrawPoint[] points = new DrawPoint[count];
        for (int i = 0; i < count; i++)
        {
            points[i] = new DrawPoint(reader.ReadUInt16(), reader.ReadUInt16());
        }

        return points;
    }
}

// ------------------------------------------------------- Clear (2102 / 2103)

/// <summary>
/// 한 캐버스를 통째로 비웁니다. 서버 <c>C2SDrawClearRequestPacket</c>(12바이트
/// = 헤더 4 + PlayerId 8)와 같습니다.
/// </summary>
public sealed class DrawClearRequest : INetworkMessage
{
    public DrawClearRequest(ulong targetPlayerIdentifier) =>
        TargetPlayerIdentifier = targetPlayerIdentifier;

    /// <summary>비울 캐버스의 주인입니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    public const int BodySize = 8;
}

/// <summary>
/// 누군가가 캐버스를 비웠습니다. 서버는 <b>지운 사람을 중계에서 뺀다는 점이</b>
/// 2101과 같습니다(<c>roomPlayerId == clearPlayerId</c> continue).
/// </summary>
public sealed class DrawClearNotification : INetworkMessage
{
    public DrawClearNotification(ulong clearPlayerIdentifier, ulong targetPlayerIdentifier)
    {
        ClearPlayerIdentifier = clearPlayerIdentifier;
        TargetPlayerIdentifier = targetPlayerIdentifier;
    }

    /// <summary>캐버스를 비운 사람입니다.</summary>
    public ulong ClearPlayerIdentifier { get; }

    /// <summary>비워진 캐버스의 주인입니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    public const int BodySize = 16;
}

public sealed class DrawClearRequestCodec : IPayloadCodec<DrawClearRequest>
{
    public byte[] Encode(DrawClearRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(DrawClearRequest.BodySize);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        return writer.ToArray();
    }

    public DrawClearRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong target = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(DrawClearRequest));
        return new DrawClearRequest(target);
    }
}

public sealed class DrawClearNotificationCodec : IPayloadCodec<DrawClearNotification>
{
    public byte[] Encode(DrawClearNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(DrawClearNotification.BodySize);
        writer.WriteUInt64(message.ClearPlayerIdentifier);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        return writer.ToArray();
    }

    // 값이 0인 경우를 예외로 만들지 않는 이유는 위 DrawStrokeChunkNotificationCodec의
    // 주석과 같습니다 — 역직렬화 예외는 세션 종료로 이어집니다.
    public DrawClearNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong clearer = reader.ReadUInt64();
        ulong target = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(DrawClearNotification));
        return new DrawClearNotification(clearer, target);
    }
}

// ------------------------------------------------------- Undo (2104 / 2105)

/// <summary>
/// 내가 이 캐버스에 그린 마지막 붓질을 무릅니다. 서버
/// <c>C2SDrawUndoRequestPacket</c>(12B = 헤더 4 + PlayerId 8)과 같습니다.
/// </summary>
public sealed class DrawUndoRequest : INetworkMessage
{
    public DrawUndoRequest(ulong targetPlayerIdentifier) =>
        TargetPlayerIdentifier = targetPlayerIdentifier;

    /// <summary>무를 붓질이 올라있는 캐버스의 주인입니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    public const int BodySize = 8;
}

/// <summary>
/// 누군가가 붓질을 무름습니다.
///
/// <b>요청한 사람에게도 옵니다</b> — 붓질(2101)은 작성자를 중계에서 뺀다는 점과
/// 다릅니다(<c>DrawHandler::HandleDrawUndo</c>에는 요청자 제외가 없습니다).
/// 그래서 무르기는 <b>서버가 확정해 돌려줄 때 한 번만</b> 적용해야 합니다.
/// 로컬에서 먼저 지우고 이것까지 적용하면 두 번 지워집니다.
/// </summary>
public sealed class DrawUndoNotification : INetworkMessage
{
    public DrawUndoNotification(
        ulong undoPlayerIdentifier, ulong targetPlayerIdentifier, ulong strokeIdentifier)
    {
        UndoPlayerIdentifier = undoPlayerIdentifier;
        TargetPlayerIdentifier = targetPlayerIdentifier;
        StrokeIdentifier = strokeIdentifier;
    }

    /// <summary>무른 사람입니다. 그 사람이 그린 붓질만 지워집니다.</summary>
    public ulong UndoPlayerIdentifier { get; }

    /// <summary>붓질이 올라있던 캐버스의 주인입니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    /// <summary>서버가 실제로 지운 붓질의 번호입니다.</summary>
    public ulong StrokeIdentifier { get; }

    /// <summary>헤더를 뷄 크기입니다. 서버 구조체 28 = 헤더 4 + 24.</summary>
    public const int BodySize = 8 + 8 + 8;
}

public sealed class DrawUndoRequestCodec : IPayloadCodec<DrawUndoRequest>
{
    public byte[] Encode(DrawUndoRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(DrawUndoRequest.BodySize);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        return writer.ToArray();
    }

    public DrawUndoRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong target = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(DrawUndoRequest));
        return new DrawUndoRequest(target);
    }
}

public sealed class DrawUndoNotificationCodec : IPayloadCodec<DrawUndoNotification>
{
    public byte[] Encode(DrawUndoNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(DrawUndoNotification.BodySize);
        writer.WriteUInt64(message.UndoPlayerIdentifier);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        writer.WriteUInt64(message.StrokeIdentifier);
        return writer.ToArray();
    }

    // 값 검사로 예외를 던지지 않는 이유는 위
    // DrawStrokeChunkNotificationCodec의 주석과 같습니다.
    public DrawUndoNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong undoPlayer = reader.ReadUInt64();
        ulong target = reader.ReadUInt64();
        ulong stroke = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(DrawUndoNotification));
        return new DrawUndoNotification(undoPlayer, target, stroke);
    }
}
