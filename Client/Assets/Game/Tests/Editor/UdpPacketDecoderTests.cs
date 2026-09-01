using System;
using NUnit.Framework;

public sealed class UdpPacketDecoderTests
{
    private static byte[] Frame(ushort packetId, uint sequence, params byte[] payload)
    {
        payload = payload ?? Array.Empty<byte>();
        byte[] frame = new byte[PacketHeader.Size + payload.Length];
        frame[0] = (byte)frame.Length;
        frame[1] = (byte)(frame.Length >> 8);
        frame[2] = (byte)packetId;
        frame[3] = (byte)(packetId >> 8);
        frame[4] = (byte)sequence;
        frame[5] = (byte)(sequence >> 8);
        frame[6] = (byte)(sequence >> 16);
        frame[7] = (byte)(sequence >> 24);
        Buffer.BlockCopy(payload, 0, frame, PacketHeader.Size, payload.Length);
        return frame;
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
}
