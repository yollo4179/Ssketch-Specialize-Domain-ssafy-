using System;
using System.Collections.Generic;

/*
 * 낮 페이즈 그리기 전용 패킷입니다 (2100~2105 Day Phase / Drawing).
 *
 * 이 파일은 C++ 서버의 `Server/Server/Packets/Draw/DrawPacket.h` 를 그대로 옮긴 것입니다.
 * 서버 구조체가 `#pragma pack(1)` 이라 아래 필드 순서가 곧 바이트 순서이고, 헤더는
 * 4바이트입니다 — 호스트 권위 계열(2500·2600·2707)의 8바이트 헤더가 아닙니다.
 *
 * <b>왜 호스트 권위 캔버스를 버렸는가.</b> 예전 클라이언트는 같은 2100~2105 번호를
 * 리스(lease)·리비전·요청응답 상관을 갖춘 C2H/H2C 캔버스 명령으로 썼는데, 서버가 같은
 * 번호를 C2S 중계(스트로크 청크·클리어·되돌리기)로 구현해 병합했습니다. 번호가 같고
 * 뜻이 달라 그대로 두면 서로를 오독합니다. 팀 관례가 서버 쪽이라
 * (`EVALUATION_ROUND_CONTRACT.md` 가 평가 설계를 "드로잉 2100/2101 과 같은 관례"로
 * 적었습니다) 클라이언트를 서버에 맞췄습니다.
 *
 * 그 결과 <b>그림의 권위가 Unity 호스트에서 C++ 서버로 옮겨갑니다.</b> 리스가 사라지고
 * 서버의 `Room::CanDraw(그린사람, 대상)` 이 허가를 대신하며, 순서는 서버가 중계하는
 * 순서가 진실입니다. 클라이언트는 보내고, 받은 것을 그립니다.
 *
 * <b>캔버스를 사람으로 지목합니다.</b> 예전 `CanvasId`(uint32) 대신 그림 주인의
 * PlayerId 를 씁니다 — 한 사람당 그림 한 점이고, 서버 Room 이 사람 단위로 판정합니다.
 */

/// <summary>
/// 붓질 한 번의 시작·끝을 표시합니다. 서버 <c>DrawPacket::StrokeFlags</c> 와 같은 값입니다.
/// </summary>
/// <remarks>
/// 서버가 <c>Begin|End</c> 밖의 비트를 받으면 패킷 전체를 거부합니다
/// (<c>DrawHandler.cpp</c>). 그래서 남는 6비트를 클라이언트 용도로 빌려 쓸 수 없습니다.
/// </remarks>
[Flags]
public enum DrawStrokeFlags : byte
{
    None = 0,
    Begin = 1 << 0,
    End = 1 << 1,
}

/// <summary>
/// 캔버스 위의 점 하나입니다. 서버 <c>DrawPacket::DrawPoint</c> — 정규화된 uint16 두 개입니다.
/// </summary>
/// <remarks>
/// <para>
/// 클라이언트 내부는 UV(0~1) 실수로 그림을 들고 다니는데(<see cref="PaintStroke"/>),
/// 와이어에서는 0~65535 정수로 바뀝니다. 캔버스 텍스처가 4096픽셀이어도 눈금이
/// 16배 촘촘해 반올림이 보이지 않습니다.
/// </para>
/// <para>
/// UV 를 <b>0~1 로 자른 뒤</b> 변환합니다. 자르지 않으면 음수 UV 가 uint16 으로 감기면서
/// 캔버스 반대편에 점이 찍히고, 그 증상은 "가끔 선이 화면을 가로지른다"로 나타나
/// 원인을 찾기 어렵습니다.
/// </para>
/// </remarks>
public readonly struct DrawWirePoint
{
    public DrawWirePoint(ushort x, ushort y)
    {
        X = x;
        Y = y;
    }

    public ushort X { get; }
    public ushort Y { get; }

    /// <summary>서버 구조체 크기입니다.</summary>
    public const int Size = 4;

    private const float Scale = 65535f;

    public static DrawWirePoint FromUv(float u, float v)
    {
        return new DrawWirePoint(Quantize(u), Quantize(v));
    }

    public float U => X / Scale;
    public float V => Y / Scale;

    private static ushort Quantize(float value)
    {
        if (float.IsNaN(value))
        {
            return 0;
        }

        if (value <= 0f)
        {
            return 0;
        }

        if (value >= 1f)
        {
            return ushort.MaxValue;
        }

        return (ushort)(value * Scale + 0.5f);
    }
}

// ---------------------------------------------------------------- C2S (2100)

/// <summary>
/// 붓질의 한 조각을 보냅니다. 점이 64개를 넘으면 여러 번에 나눠 보냅니다.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ChunkSequence"/> 는 0부터 1씩 오릅니다. 서버가 순서를 검증해
/// (`Room::AppendDrawChunk`) 건너뛴 조각을 버리므로, 보내는 쪽이 번호를 비우면 그 뒤가
/// 통째로 사라집니다.
/// </para>
/// <para>
/// <b>지우개는 별도 필드가 없습니다.</b> 캔버스 바탕색으로 칠하는 스트로크로 보냅니다 —
/// 로컬 렌더러도 지우개를 <c>CanvasBaseColor</c> 로 칠하므로
/// (<c>PaintingSurface.RenderStroke</c>) 결과가 같습니다.
/// </para>
/// </remarks>
public sealed class DrawStrokeChunkRequest : INetworkMessage
{
    public DrawStrokeChunkRequest(
        ulong targetPlayerIdentifier,
        ulong strokeIdentifier,
        uint chunkSequence,
        DrawStrokeFlags flags,
        uint color,
        ushort brushSize,
        IReadOnlyList<DrawWirePoint> points)
    {
        TargetPlayerIdentifier = targetPlayerIdentifier;
        StrokeIdentifier = strokeIdentifier;
        ChunkSequence = chunkSequence;
        Flags = flags;
        Color = color;
        BrushSize = brushSize;
        Points = points ?? throw new ArgumentNullException(nameof(points));
    }

    /// <summary>그림 주인의 PlayerId 입니다. 남의 그림이면 서버가 훼손 허가를 따로 봅니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    /// <summary>붓질 하나를 가리키는 번호입니다. 0은 서버가 거부합니다.</summary>
    public ulong StrokeIdentifier { get; }

    /// <summary>같은 붓질 안에서 0부터 1씩 오르는 조각 번호입니다.</summary>
    public uint ChunkSequence { get; }

    public DrawStrokeFlags Flags { get; }

    /// <summary>RGBA8888 (0xRRGGBBAA) 입니다. 팔레트 인덱스가 아니라 풀린 색입니다.</summary>
    public uint Color { get; }

    /// <summary>UV 굵기를 65535 눈금으로 정규화한 값입니다. 0은 서버가 거부합니다.</summary>
    public ushort BrushSize { get; }

    public IReadOnlyList<DrawWirePoint> Points { get; }

    /// <summary>한 조각에 담을 수 있는 점 수입니다. 서버 <c>MaximumPointCount</c> 와 같습니다.</summary>
    public const int MaximumPointCount = 64;

    /// <summary>점을 뺀 본문 크기입니다(헤더 4바이트 제외).</summary>
    public const int PrefixBodySize = 28;
}

// ---------------------------------------------------------------- S2C (2101)

/// <summary>
/// 누군가의 붓질 조각이 방 전체에 중계됐습니다.
/// </summary>
/// <remarks>
/// 보낸 사람에게는 오지 않습니다 — 서버가 그린 사람을 중계에서 빼기 때문입니다
/// (<c>DrawHandler.cpp</c>). 그래서 내 붓질은 로컬 미리보기가 그대로 확정본이 됩니다.
/// </remarks>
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
        IReadOnlyList<DrawWirePoint> points)
    {
        DrawerPlayerIdentifier = drawerPlayerIdentifier;
        TargetPlayerIdentifier = targetPlayerIdentifier;
        StrokeIdentifier = strokeIdentifier;
        ChunkSequence = chunkSequence;
        Flags = flags;
        Color = color;
        BrushSize = brushSize;
        Points = points ?? throw new ArgumentNullException(nameof(points));
    }

    /// <summary>붓질을 한 사람입니다. 되돌리기 권한이 이 값으로 갈립니다.</summary>
    public ulong DrawerPlayerIdentifier { get; }

    /// <summary>그림 주인입니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    public ulong StrokeIdentifier { get; }
    public uint ChunkSequence { get; }
    public DrawStrokeFlags Flags { get; }
    public uint Color { get; }
    public ushort BrushSize { get; }
    public IReadOnlyList<DrawWirePoint> Points { get; }

    /// <summary>점을 뺀 본문 크기입니다(헤더 4바이트 제외).</summary>
    public const int PrefixBodySize = 36;
}

// ---------------------------------------------------------------- C2S (2102)

/// <summary>그림 한 점을 통째로 지웁니다.</summary>
public sealed class DrawClearRequest : INetworkMessage
{
    public DrawClearRequest(ulong targetPlayerIdentifier)
    {
        TargetPlayerIdentifier = targetPlayerIdentifier;
    }

    public ulong TargetPlayerIdentifier { get; }

    /// <summary>본문 크기입니다(헤더 4바이트 제외).</summary>
    public const int BodySize = 8;
}

// ---------------------------------------------------------------- S2C (2103)

/// <summary>그림 한 점이 지워졌습니다.</summary>
public sealed class DrawClearNotification : INetworkMessage
{
    public DrawClearNotification(ulong clearPlayerIdentifier, ulong targetPlayerIdentifier)
    {
        ClearPlayerIdentifier = clearPlayerIdentifier;
        TargetPlayerIdentifier = targetPlayerIdentifier;
    }

    /// <summary>지운 사람입니다.</summary>
    public ulong ClearPlayerIdentifier { get; }

    /// <summary>지워진 그림의 주인입니다.</summary>
    public ulong TargetPlayerIdentifier { get; }

    /// <summary>본문 크기입니다(헤더 4바이트 제외).</summary>
    public const int BodySize = 16;
}

// ---------------------------------------------------------------- C2S (2104)

/// <summary>마지막 붓질을 되돌립니다. 어느 붓질인지는 서버가 고릅니다.</summary>
/// <remarks>
/// 클라이언트가 스트로크 번호를 지목하지 않습니다. 서버가 자기 장부에서 되돌릴 것을
/// 골라 <see cref="DrawUndoNotification"/> 로 알려 주므로, 화면에 아직 도착하지 않은
/// 붓질을 지목해 엇갈릴 일이 없습니다.
/// </remarks>
public sealed class DrawUndoRequest : INetworkMessage
{
    public DrawUndoRequest(ulong targetPlayerIdentifier)
    {
        TargetPlayerIdentifier = targetPlayerIdentifier;
    }

    public ulong TargetPlayerIdentifier { get; }

    /// <summary>본문 크기입니다(헤더 4바이트 제외).</summary>
    public const int BodySize = 8;
}

// ---------------------------------------------------------------- S2C (2105)

/// <summary>붓질 하나가 되돌려졌습니다.</summary>
public sealed class DrawUndoNotification : INetworkMessage
{
    public DrawUndoNotification(
        ulong undoPlayerIdentifier,
        ulong targetPlayerIdentifier,
        ulong strokeIdentifier)
    {
        UndoPlayerIdentifier = undoPlayerIdentifier;
        TargetPlayerIdentifier = targetPlayerIdentifier;
        StrokeIdentifier = strokeIdentifier;
    }

    public ulong UndoPlayerIdentifier { get; }
    public ulong TargetPlayerIdentifier { get; }

    /// <summary>사라질 붓질입니다.</summary>
    public ulong StrokeIdentifier { get; }

    /// <summary>본문 크기입니다(헤더 4바이트 제외).</summary>
    public const int BodySize = 24;
}

// ---------------------------------------------------------------- 코덱

public sealed class DrawStrokeChunkRequestCodec : IPayloadCodec<DrawStrokeChunkRequest>
{
    public byte[] Encode(DrawStrokeChunkRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        DrawingWireGuard.ValidateChunk(
            message.TargetPlayerIdentifier, message.StrokeIdentifier,
            message.Flags, message.BrushSize, message.Points.Count);

        PacketWriter writer = new PacketWriter(
            DrawStrokeChunkRequest.PrefixBodySize + message.Points.Count * DrawWirePoint.Size);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        writer.WriteUInt64(message.StrokeIdentifier);
        writer.WriteUInt32(message.ChunkSequence);
        writer.WriteUInt8((byte)message.Flags);
        writer.WriteUInt32(message.Color);
        writer.WriteUInt16(message.BrushSize);
        writer.WriteUInt8((byte)message.Points.Count);
        DrawingWireGuard.WritePoints(writer, message.Points);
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
        ushort brushSize = reader.ReadUInt16();
        byte pointCount = reader.ReadUInt8();

        // 점을 읽기 전에 검사합니다. 뒤로 미루면 잘못된 pointCount 가 truncation 이나
        // trailing byte 로 먼저 터져 진짜 원인을 가립니다.
        DrawingWireGuard.ValidateChunk(target, stroke, flags, brushSize, pointCount);
        DrawWirePoint[] points = DrawingWireGuard.ReadPoints(ref reader, pointCount);
        reader.EnsureFullyConsumed(nameof(DrawStrokeChunkRequest));

        return new DrawStrokeChunkRequest(target, stroke, sequence, flags, color, brushSize, points);
    }
}

public sealed class DrawStrokeChunkNotificationCodec : IPayloadCodec<DrawStrokeChunkNotification>
{
    public byte[] Encode(DrawStrokeChunkNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        DrawingWireGuard.ValidateChunk(
            message.TargetPlayerIdentifier, message.StrokeIdentifier,
            message.Flags, message.BrushSize, message.Points.Count);

        PacketWriter writer = new PacketWriter(
            DrawStrokeChunkNotification.PrefixBodySize + message.Points.Count * DrawWirePoint.Size);
        writer.WriteUInt64(message.DrawerPlayerIdentifier);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        writer.WriteUInt64(message.StrokeIdentifier);
        writer.WriteUInt32(message.ChunkSequence);
        writer.WriteUInt8((byte)message.Flags);
        writer.WriteUInt32(message.Color);
        writer.WriteUInt16(message.BrushSize);
        writer.WriteUInt8((byte)message.Points.Count);
        DrawingWireGuard.WritePoints(writer, message.Points);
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
        ushort brushSize = reader.ReadUInt16();
        byte pointCount = reader.ReadUInt8();

        if (drawer == 0)
        {
            throw new ProtocolViolationException("붓질을 한 사람이 0입니다.");
        }

        // 점을 읽기 전에 검사합니다. 뒤로 미루면 잘못된 pointCount 가 truncation 이나
        // trailing byte 로 먼저 터져 진짜 원인을 가립니다.
        DrawingWireGuard.ValidateChunk(target, stroke, flags, brushSize, pointCount);
        DrawWirePoint[] points = DrawingWireGuard.ReadPoints(ref reader, pointCount);
        reader.EnsureFullyConsumed(nameof(DrawStrokeChunkNotification));

        return new DrawStrokeChunkNotification(
            drawer, target, stroke, sequence, flags, color, brushSize, points);
    }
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

        if (target == 0)
        {
            throw new ProtocolViolationException("지울 그림의 주인이 0입니다.");
        }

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

    public DrawClearNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong clearer = reader.ReadUInt64();
        ulong target = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(DrawClearNotification));

        if (clearer == 0 || target == 0)
        {
            throw new ProtocolViolationException("지우기 알림의 사람이 0입니다.");
        }

        return new DrawClearNotification(clearer, target);
    }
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

        if (target == 0)
        {
            throw new ProtocolViolationException("되돌릴 그림의 주인이 0입니다.");
        }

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

    public DrawUndoNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong undoPlayer = reader.ReadUInt64();
        ulong target = reader.ReadUInt64();
        ulong stroke = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(DrawUndoNotification));

        if (undoPlayer == 0 || target == 0)
        {
            throw new ProtocolViolationException("되돌리기 알림의 사람이 0입니다.");
        }

        if (stroke == 0)
        {
            throw new ProtocolViolationException("되돌릴 붓질 번호가 0입니다.");
        }

        return new DrawUndoNotification(undoPlayer, target, stroke);
    }
}

/// <summary>
/// 청크 패킷의 공통 검사입니다. 서버 <c>DrawHandler::HandleDrawStrokeChunk</c> 가
/// 거부하는 조합을 보내는 쪽에서 먼저 막습니다.
/// </summary>
/// <remarks>
/// 서버는 잘못된 청크를 <b>조용히 버립니다</b>(`return false`). 그래서 클라이언트가
/// 거르지 않으면 "선이 가끔 안 그려진다"로만 드러나고 원인이 남지 않습니다.
/// </remarks>
internal static class DrawingWireGuard
{
    internal static void ValidateChunk(
        ulong target, ulong stroke, DrawStrokeFlags flags, ushort brushSize, int pointCount)
    {
        if (target == 0)
        {
            throw new ProtocolViolationException("그림 주인이 0입니다.");
        }

        if (stroke == 0)
        {
            throw new ProtocolViolationException("붓질 번호가 0입니다.");
        }

        if ((flags & ~(DrawStrokeFlags.Begin | DrawStrokeFlags.End)) != 0)
        {
            throw new ProtocolViolationException($"서버가 모르는 붓질 플래그 {(byte)flags} 입니다.");
        }

        if (brushSize == 0)
        {
            throw new ProtocolViolationException("붓 굵기가 0입니다.");
        }

        if (pointCount == 0 || pointCount > DrawStrokeChunkRequest.MaximumPointCount)
        {
            throw new ProtocolViolationException(
                $"한 조각의 점 수 {pointCount} 가 1~{DrawStrokeChunkRequest.MaximumPointCount} 밖입니다.");
        }
    }

    internal static void WritePoints(PacketWriter writer, IReadOnlyList<DrawWirePoint> points)
    {
        for (int index = 0; index < points.Count; index++)
        {
            writer.WriteUInt16(points[index].X);
            writer.WriteUInt16(points[index].Y);
        }
    }

    /// <remarks>
    /// <b><see cref="PacketReader"/> 는 <c>ref struct</c> 라 반드시 <c>ref</c> 로 받습니다.</b>
    /// 값으로 받으면 사본에서 읽어 호출자의 리더가 전진하지 않고, 그 증상은 바로 뒤
    /// <c>EnsureFullyConsumed</c> 에서 "trailing byte" 로만 드러나 원인을 가립니다.
    /// </remarks>
    internal static DrawWirePoint[] ReadPoints(ref PacketReader reader, byte pointCount)
    {
        DrawWirePoint[] points = new DrawWirePoint[pointCount];
        for (int index = 0; index < pointCount; index++)
        {
            ushort x = reader.ReadUInt16();
            ushort y = reader.ReadUInt16();
            points[index] = new DrawWirePoint(x, y);
        }

        return points;
    }
}
