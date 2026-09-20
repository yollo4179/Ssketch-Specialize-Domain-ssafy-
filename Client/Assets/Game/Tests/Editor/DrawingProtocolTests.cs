using System;
using NUnit.Framework;

/// <summary>
/// 그리기 wire 계약(2100~2105) 회귀 테스트입니다.
///
/// C++ 서버 <c>Server/Server/Packets/Draw/DrawPacket.h</c> 의 구조체와 바이트 단위로
/// 같은지 고정합니다. 그쪽은 <c>#pragma pack(1)</c> 에 <c>static_assert</c> 로 크기를
/// 박아 두었으므로, 여기 기대값이 그 숫자에서 헤더 4바이트를 뺀 것과 맞아야 합니다.
/// </summary>
public sealed class DrawingProtocolTests
{
    private MessageRegistry _registry;

    [SetUp]
    public void SetUp() => _registry = MessageRegistry.CreateDefault();

    [Test]
    public void 번호는_낮_페이즈인_2100번대다()
    {
        Assert.AreEqual(2100, (ushort)PacketId.DrawStrokeChunkRequest);
        Assert.AreEqual(2101, (ushort)PacketId.DrawStrokeChunkNotification);
        Assert.AreEqual(2102, (ushort)PacketId.DrawClearRequest);
        Assert.AreEqual(2103, (ushort)PacketId.DrawClearNotification);
        Assert.AreEqual(2104, (ushort)PacketId.DrawUndoRequest);
        Assert.AreEqual(2105, (ushort)PacketId.DrawUndoNotification);
    }

    /// <summary>
    /// 붓질이 유실되면 그림에 구멍이 남고, 서버가 조각 순서를 검증하므로 그 뒤가 통째로
    /// 버려집니다. UDP로 새어 나가면 안 됩니다.
    /// </summary>
    [Test]
    public void 그리기는_TCP에서만_허용된다()
    {
        Assert.IsTrue(_registry.IsAllowed(PacketId.DrawStrokeChunkRequest, NetworkMessageTransport.Tcp));
        Assert.IsFalse(_registry.IsAllowed(PacketId.DrawStrokeChunkRequest, NetworkMessageTransport.Udp));
        Assert.IsFalse(_registry.IsAllowed(PacketId.DrawUndoNotification, NetworkMessageTransport.Udp));
    }

    /// <summary>
    /// 서버 <c>static_assert</c> 값에서 헤더 4바이트를 뺀 크기입니다. 프리픽스가 한 바이트라도
    /// 어긋나면 <c>pointCount</c> 자리에 엉뚱한 값이 읽혀 패킷 전체가 버려집니다.
    /// </summary>
    [Test]
    public void 본문_크기가_서버_구조체와_같다()
    {
        Assert.AreEqual(32 - 4, DrawStrokeChunkRequest.PrefixBodySize);
        Assert.AreEqual(40 - 4, DrawStrokeChunkNotification.PrefixBodySize);
        Assert.AreEqual(12 - 4, DrawClearRequest.BodySize);
        Assert.AreEqual(20 - 4, DrawClearNotification.BodySize);
        Assert.AreEqual(12 - 4, DrawUndoRequest.BodySize);
        Assert.AreEqual(28 - 4, DrawUndoNotification.BodySize);
    }

    /// <summary>
    /// 그리기는 호스트 권위 계열이 아니라 서버 중계라 <b>4바이트 헤더</b>입니다. 예전
    /// 클라이언트가 이 번호대를 8바이트로 취급했고, 그대로 두면 프리픽스가 밀립니다.
    /// </summary>
    [Test]
    public void 헤더는_4바이트다()
    {
        Assert.AreEqual(4, HostDrawingProtocol.HeaderSize(PacketId.DrawStrokeChunkRequest));
        Assert.AreEqual(4, HostDrawingProtocol.HeaderSize(PacketId.DrawStrokeChunkNotification));
        Assert.AreEqual(4, HostDrawingProtocol.HeaderSize(PacketId.DrawUndoNotification));

        // 호스트 권위 계열은 그대로 8바이트입니다 — 함께 밀려나지 않았는지 봅니다.
        Assert.AreEqual(8, HostDrawingProtocol.HeaderSize(PacketId.AuthorityContextNotification));
        Assert.AreEqual(8, HostDrawingProtocol.HeaderSize(PacketId.HostMigrationSeedNotification));
        Assert.AreEqual(8, HostDrawingProtocol.HeaderSize(PacketId.HostMigrationReadyRequest));
    }

    [Test]
    public void _2100_골든벡터()
    {
        byte[] body = new DrawStrokeChunkRequestCodec().Encode(
            new DrawStrokeChunkRequest(
                targetPlayerIdentifier: 0x1122334455667788UL,
                strokeIdentifier: 0x99AABBCCDDEEFF00UL,
                chunkSequence: 0x01020304,
                flags: DrawStrokeFlags.Begin | DrawStrokeFlags.End,
                color: 0xFF8800CC,
                brushSize: 0x1234,
                points: new[] { new DrawWirePoint(0x1111, 0x2222), new DrawWirePoint(0xFFFF, 0) }));

        Assert.AreEqual(DrawStrokeChunkRequest.PrefixBodySize + 2 * DrawWirePoint.Size, body.Length);
        CollectionAssert.AreEqual(new byte[]
        {
            0x88, 0x77, 0x66, 0x55, 0x44, 0x33, 0x22, 0x11, // targetPlayerIdentifier
            0x00, 0xFF, 0xEE, 0xDD, 0xCC, 0xBB, 0xAA, 0x99, // strokeIdentifier
            0x04, 0x03, 0x02, 0x01,                         // chunkSequence
            0x03,                                           // flags = Begin|End
            0xCC, 0x00, 0x88, 0xFF,                         // color
            0x34, 0x12,                                     // brushSize
            0x02,                                           // pointCount
            0x11, 0x11, 0x22, 0x22,                         // point 0
            0xFF, 0xFF, 0x00, 0x00,                         // point 1
        }, body);
    }

    /// <summary>
    /// 점을 실은 2100 을 왕복시킵니다.
    /// </summary>
    /// <remarks>
    /// 골든벡터는 <c>Encode</c> 만 보므로 디코드가 리더를 얼마나 전진시켰는지는 드러나지
    /// 않습니다. <see cref="PacketReader"/> 가 <c>ref struct</c> 라, 점을 읽는 도우미를
    /// <c>ref</c> 없이 부르면 사본에서 읽어 <b>본문은 맞는데 리더만 제자리</b>인 상태가
    /// 됩니다. 그 구멍을 이 왕복이 막습니다.
    /// </remarks>
    [Test]
    public void _2100_은_점을_실어도_왕복한다()
    {
        var codec = new DrawStrokeChunkRequestCodec();
        var points = new[]
        {
            new DrawWirePoint(0, 0),
            new DrawWirePoint(0x1234, 0x5678),
            new DrawWirePoint(ushort.MaxValue, ushort.MaxValue),
        };

        DrawStrokeChunkRequest decoded = codec.Decode(codec.Encode(
            new DrawStrokeChunkRequest(21, 22, 23, DrawStrokeFlags.Begin, 0xAABBCCDD, 9, points)));

        Assert.AreEqual(21UL, decoded.TargetPlayerIdentifier);
        Assert.AreEqual(22UL, decoded.StrokeIdentifier);
        Assert.AreEqual(23U, decoded.ChunkSequence);
        Assert.AreEqual(DrawStrokeFlags.Begin, decoded.Flags);
        Assert.AreEqual(0xAABBCCDDU, decoded.Color);
        Assert.AreEqual((ushort)9, decoded.BrushSize);

        Assert.AreEqual(points.Length, decoded.Points.Count);
        for (int index = 0; index < points.Length; index++)
        {
            Assert.AreEqual(points[index].X, decoded.Points[index].X, $"{index}번 점의 X");
            Assert.AreEqual(points[index].Y, decoded.Points[index].Y, $"{index}번 점의 Y");
        }
    }

    /// <summary>
    /// 64개를 꽉 채운 조각입니다. 서버 <c>MaximumPointCount</c> 경계이고, 한 조각이
    /// 가장 길어지는 경우라 프리픽스와 점 배열의 경계가 어긋나면 여기서 드러납니다.
    /// </summary>
    [Test]
    public void 한_조각을_꽉_채워도_왕복한다()
    {
        var points = new DrawWirePoint[DrawStrokeChunkRequest.MaximumPointCount];
        for (int index = 0; index < points.Length; index++)
            points[index] = new DrawWirePoint((ushort)(index * 1000), (ushort)(index * 7));

        var codec = new DrawStrokeChunkRequestCodec();
        byte[] body = codec.Encode(
            new DrawStrokeChunkRequest(1, 1, 0, DrawStrokeFlags.End, 0, 1, points));

        Assert.AreEqual(
            DrawStrokeChunkRequest.PrefixBodySize + points.Length * DrawWirePoint.Size, body.Length);

        DrawStrokeChunkRequest decoded = codec.Decode(body);
        Assert.AreEqual(points.Length, decoded.Points.Count);
        Assert.AreEqual(points[63].X, decoded.Points[63].X);
        Assert.AreEqual(points[63].Y, decoded.Points[63].Y);
    }

    [Test]
    public void _2101_은_그린_사람이_앞에_붙는다()
    {
        var codec = new DrawStrokeChunkNotificationCodec();
        byte[] body = codec.Encode(new DrawStrokeChunkNotification(
            drawerPlayerIdentifier: 7, targetPlayerIdentifier: 9, strokeIdentifier: 11,
            chunkSequence: 0, flags: DrawStrokeFlags.Begin, color: 0x11223344, brushSize: 5,
            points: new[] { new DrawWirePoint(1, 2) }));

        Assert.AreEqual(DrawStrokeChunkNotification.PrefixBodySize + DrawWirePoint.Size, body.Length);
        Assert.AreEqual(7, BitConverter.ToUInt64(body, 0));
        Assert.AreEqual(9, BitConverter.ToUInt64(body, 8));

        DrawStrokeChunkNotification decoded = codec.Decode(body);
        Assert.AreEqual(7UL, decoded.DrawerPlayerIdentifier);
        Assert.AreEqual(9UL, decoded.TargetPlayerIdentifier);
        Assert.AreEqual(11UL, decoded.StrokeIdentifier);
        Assert.AreEqual(0x11223344U, decoded.Color);
        Assert.AreEqual(1, decoded.Points.Count);
        Assert.AreEqual(1, decoded.Points[0].X);
        Assert.AreEqual(2, decoded.Points[0].Y);
    }

    [Test]
    public void _2105_왕복()
    {
        var codec = new DrawUndoNotificationCodec();
        DrawUndoNotification decoded = codec.Decode(
            codec.Encode(new DrawUndoNotification(3, 4, 5)));

        Assert.AreEqual(3UL, decoded.UndoPlayerIdentifier);
        Assert.AreEqual(4UL, decoded.TargetPlayerIdentifier);
        Assert.AreEqual(5UL, decoded.StrokeIdentifier);
    }

    /// <summary>
    /// 서버가 거부하는 조합(<c>DrawHandler::HandleDrawStrokeChunk</c>)을 보내는 쪽에서
    /// 먼저 막는지 봅니다. 서버는 잘못된 청크를 조용히 버리므로, 여기서 거르지 않으면
    /// "선이 가끔 안 그려진다"로만 드러나고 원인이 남지 않습니다.
    /// </summary>
    [TestCase(0UL, 1UL, (byte)1, (ushort)5, 1, TestName = "그림 주인이 0")]
    [TestCase(1UL, 0UL, (byte)1, (ushort)5, 1, TestName = "붓질 번호가 0")]
    [TestCase(1UL, 1UL, (byte)4, (ushort)5, 1, TestName = "서버가 모르는 플래그")]
    [TestCase(1UL, 1UL, (byte)1, (ushort)0, 1, TestName = "붓 굵기가 0")]
    [TestCase(1UL, 1UL, (byte)1, (ushort)5, 0, TestName = "점이 없는 조각")]
    [TestCase(1UL, 1UL, (byte)1, (ushort)5, 65, TestName = "점이 64개를 넘음")]
    public void 서버가_거부할_조각은_보내기_전에_막는다(
        ulong target, ulong stroke, byte flags, ushort brushSize, int pointCount)
    {
        var points = new DrawWirePoint[pointCount];
        Assert.Throws<ProtocolViolationException>(() =>
            new DrawStrokeChunkRequestCodec().Encode(new DrawStrokeChunkRequest(
                target, stroke, 0, (DrawStrokeFlags)flags, 0xFFFFFFFF, brushSize, points)));
    }

    /// <summary>
    /// UV 를 0~1 로 자른 뒤 변환하는지 봅니다. 자르지 않으면 음수 UV 가 uint16 으로 감기면서
    /// 캔버스 반대편에 점이 찍히고, 증상이 "가끔 선이 화면을 가로지른다"로 나타납니다.
    /// </summary>
    [Test]
    public void 캔버스_밖_좌표는_가장자리로_잘린다()
    {
        Assert.AreEqual(0, DrawWirePoint.FromUv(-3f, 0.5f).X);
        Assert.AreEqual(ushort.MaxValue, DrawWirePoint.FromUv(9f, 0.5f).X);
        Assert.AreEqual(0, DrawWirePoint.FromUv(float.NaN, 0f).X);
        Assert.AreEqual(ushort.MaxValue, DrawWirePoint.FromUv(1f, 1f).Y);
    }

    [Test]
    public void 좌표는_왕복해도_같은_자리다()
    {
        DrawWirePoint point = DrawWirePoint.FromUv(0.25f, 0.75f);
        Assert.AreEqual(0.25f, point.U, 0.0001f);
        Assert.AreEqual(0.75f, point.V, 0.0001f);
    }
}
