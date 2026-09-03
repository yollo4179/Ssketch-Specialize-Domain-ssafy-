using System;
using NUnit.Framework;

/// <summary>
/// UDP wire 프레이밍 고정 테스트입니다.
///
/// 이 파일이 지키는 계약: UDP 헤더는 <b>8바이트</b>(size u16 / packetId u16 / sequence u32)이고
/// TCP 헤더 4바이트와 다릅니다. 인코더와 디코더가 같은 크기를 써야 하며, 그렇지 않으면
/// payload가 4바이트 밀린 채 codec으로 넘어가 원인을 찾기 어려운 형태로 깨집니다.
/// </summary>
public sealed class UdpPacketDecoderTests
{
    private static byte[] Frame(ushort packetId, uint sequence, params byte[] payload)
    {
        payload = payload ?? Array.Empty<byte>();
        byte[] frame = new byte[UdpPacketHeader.Size + payload.Length];
        frame[0] = (byte)frame.Length;
        frame[1] = (byte)(frame.Length >> 8);
        frame[2] = (byte)packetId;
        frame[3] = (byte)(packetId >> 8);
        frame[4] = (byte)sequence;
        frame[5] = (byte)(sequence >> 8);
        frame[6] = (byte)(sequence >> 16);
        frame[7] = (byte)(sequence >> 24);
        Buffer.BlockCopy(payload, 0, frame, UdpPacketHeader.Size, payload.Length);
        return frame;
    }

    /// <summary>
    /// 두 헤더를 "통일"하려는 시도를 막는 방어선입니다. UDP 코드가 실수로
    /// <see cref="PacketHeader.Size"/>를 쓰면 payload가 sequence 4바이트만큼 밀립니다.
    /// </summary>
    [Test]
    public void UdpHeaderIsEightBytesAndTcpHeaderStaysFour()
    {
        Assert.AreEqual(8, UdpPacketHeader.Size);
        Assert.AreEqual(4, PacketHeader.Size);
        Assert.AreEqual(1192, UdpPacketHeader.RecommendedMaxPayloadSize);
    }

    [Test]
    public void OneDatagramProducesOnePacket()
    {
        UdpPacketDecoder decoder = new();
        decoder.Append(Frame(1002, 7, 1, 2, 3));

        Assert.IsTrue(decoder.TryRead(out PacketEnvelope packet));
        Assert.AreEqual((ushort)1002, (ushort)packet.PacketId);
        Assert.AreEqual(7u, packet.Sequence);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, packet.Payload);
        Assert.IsFalse(decoder.TryRead(out _));
    }

    [Test]
    public void TruncatedDatagramIsRejectedInsteadOfBeingJoinedWithNextDatagram()
    {
        UdpPacketDecoder decoder = new();
        byte[] frame = Frame(1002, 1, 1, 2, 3);

        Assert.Throws<ProtocolViolationException>(() =>
            decoder.Append(new ReadOnlySpan<byte>(frame, 0, frame.Length - 1)));
    }

    [Test]
    public void DatagramContainingTwoFramesIsRejected()
    {
        byte[] first = Frame(1002, 1);
        byte[] second = Frame(1010, 2);
        byte[] merged = new byte[first.Length + second.Length];
        Buffer.BlockCopy(first, 0, merged, 0, first.Length);
        Buffer.BlockCopy(second, 0, merged, first.Length, second.Length);

        UdpPacketDecoder decoder = new();
        Assert.Throws<ProtocolViolationException>(() => decoder.Append(merged));
    }

    [Test]
    public void DatagramBelowHeaderSizeIsRejected()
    {
        UdpPacketDecoder decoder = new();
        Assert.Throws<ProtocolViolationException>(() => decoder.Append(new byte[7]));
    }

    [Test]
    public void PayloadLimitIsEnforced()
    {
        UdpPacketDecoder decoder = new(new NetworkLimits(2, 10));
        Assert.Throws<ProtocolViolationException>(() => decoder.Append(Frame(1002, 1, 1, 2, 3)));
    }

    // ------------------------------------------------------------ Encoder

    /// <summary>
    /// C++ 서버가 바이트만 보고 구현할 수 있도록 헤더 배치를 고정합니다.
    /// </summary>
    [Test]
    public void EncoderWritesSizeIdSequenceInLittleEndian()
    {
        byte[] frame = new UdpPacketEncoder().Encode(
            new PacketEnvelope((PacketId)3003, new byte[] { 0xAA, 0xBB, 0xCC }, 0x11223344u));

        Assert.AreEqual(UdpPacketHeader.Size + 3, frame.Length);
        CollectionAssert.AreEqual(
            new byte[]
            {
                0x0B, 0x00,             // size  = 11
                0xBB, 0x0B,             // id    = 3003
                0x44, 0x33, 0x22, 0x11, // seq   = 0x11223344
                0xAA, 0xBB, 0xCC
            },
            frame);
    }

    /// <summary>
    /// 예전 구현은 인코더가 4바이트 헤더를, 디코더가 8바이트 헤더를 가정해서 sequence가
    /// payload 앞에 섞여 들어갔습니다. 이 왕복이 그 회귀를 막습니다.
    /// </summary>
    [Test]
    public void EncoderAndDecoderRoundTrip()
    {
        byte[] payload = { 9, 8, 7, 6, 5 };
        byte[] frame = new UdpPacketEncoder().Encode(
            new PacketEnvelope(PacketId.RoomListRequest, payload, 4242u));

        UdpPacketDecoder decoder = new();
        decoder.Append(frame);

        Assert.IsTrue(decoder.TryRead(out PacketEnvelope packet));
        Assert.AreEqual(PacketId.RoomListRequest, packet.PacketId);
        Assert.AreEqual(4242u, packet.Sequence);
        CollectionAssert.AreEqual(payload, packet.Payload);
    }

    [TestCase(0u)]
    [TestCase(1u)]
    [TestCase(uint.MaxValue)]
    public void SequenceSurvivesTheWire(uint sequence)
    {
        byte[] frame = new UdpPacketEncoder().Encode(
            new PacketEnvelope((PacketId)3004, new byte[] { 1 }, sequence));

        UdpPacketDecoder decoder = new();
        decoder.Append(frame);

        Assert.IsTrue(decoder.TryRead(out PacketEnvelope packet));
        Assert.AreEqual(sequence, packet.Sequence);
    }

    /// <summary>
    /// 헤더만 있는 datagram과 4바이트 미만 payload는 예전 구현이
    /// <see cref="ArgumentOutOfRangeException"/>으로 터지던 경로입니다.
    /// </summary>
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(3)]
    public void ShortPayloadsRoundTrip(int payloadLength)
    {
        byte[] payload = new byte[payloadLength];
        for (int i = 0; i < payloadLength; i++) payload[i] = (byte)(i + 1);

        byte[] frame = new UdpPacketEncoder().Encode(
            new PacketEnvelope((PacketId)3003, payload, 1u));
        Assert.AreEqual(UdpPacketHeader.Size + payloadLength, frame.Length);

        UdpPacketDecoder decoder = new();
        decoder.Append(frame);

        Assert.IsTrue(decoder.TryRead(out PacketEnvelope packet));
        CollectionAssert.AreEqual(payload, packet.Payload);
    }

    [Test]
    public void EncoderEnforcesPayloadLimit()
    {
        UdpPacketEncoder encoder = new(new NetworkLimits(2, 10));

        Assert.Throws<ProtocolViolationException>(() =>
            encoder.Encode(new PacketEnvelope((PacketId)3003, new byte[3], 1u)));
    }
}
