using System;
using NUnit.Framework;

/// <summary>
/// <c>TCPNetworkStructure.md</c> §16.1이 요구하는 <see cref="PacketDecoder"/> 필수 케이스입니다.
/// TCP는 "보낸 단위"가 아니라 "바이트 흐름"이라, 이 경계 처리가 틀리면 서버와 붙는 순간
/// 재현 어려운 버그가 됩니다.
/// </summary>
public sealed class PacketDecoderTests
{
    private static byte[] Frame(ushort packetId, uint sequence, params byte[] payload)
    {
        payload = payload ?? Array.Empty<byte>();
        byte[] frame = new byte[PacketHeader.Size + payload.Length];
        frame[0] = (byte)(frame.Length & 0xFF);
        frame[1] = (byte)((frame.Length >> 8) & 0xFF);
        frame[2] = (byte)(packetId & 0xFF);
        frame[3] = (byte)((packetId >> 8) & 0xFF);
        frame[4] = (byte)(sequence & 0xFF);
        frame[5] = (byte)((sequence >> 8) & 0xFF);
        frame[6] = (byte)((sequence >> 16) & 0xFF);
        frame[7] = (byte)((sequence >> 24) & 0xFF);
        Buffer.BlockCopy(payload, 0, frame, PacketHeader.Size, payload.Length);
        return frame;
    }

    [Test]
    public void 헤더가_1바이트씩_들어와도_완성될_때까지_소비하지_않는다()
    {
        byte[] frame = Frame(900, 1u, 1, 2, 3);
        PacketDecoder decoder = new PacketDecoder();

        for (int i = 0; i < frame.Length - 1; i++)
        {
            decoder.Append(new ReadOnlySpan<byte>(frame, i, 1));
            Assert.IsFalse(decoder.TryRead(out _), $"{i + 1}바이트에서 프레임을 만들었다.");
        }

        decoder.Append(new ReadOnlySpan<byte>(frame, frame.Length - 1, 1));
        Assert.IsTrue(decoder.TryRead(out PacketEnvelope packet));
        Assert.AreEqual(3, packet.Payload.Length);
    }

    [Test]
    public void payload가_여러_read에_나뉘어_와도_복원된다()
    {
        byte[] frame = Frame(901, 7u, 10, 20, 30, 40, 50);
        PacketDecoder decoder = new PacketDecoder();

        decoder.Append(new ReadOnlySpan<byte>(frame, 0, PacketHeader.Size + 2));
        Assert.IsFalse(decoder.TryRead(out _));

        decoder.Append(new ReadOnlySpan<byte>(frame, PacketHeader.Size + 2, 3));
        Assert.IsTrue(decoder.TryRead(out PacketEnvelope packet));
        CollectionAssert.AreEqual(new byte[] { 10, 20, 30, 40, 50 }, packet.Payload);
        Assert.AreEqual(7u, packet.Sequence);
    }

    [Test]
    public void 여러_프레임이_한_read에_합쳐져_와도_순서대로_분리된다()
    {
        byte[] first = Frame(1002, 1u);
        byte[] second = Frame(1010, 2u, 1);
        byte[] third = Frame(1016, 3u);
        byte[] merged = Concat(first, second, third);

        PacketDecoder decoder = new PacketDecoder();
        decoder.Append(merged);

        Assert.IsTrue(decoder.TryRead(out PacketEnvelope a));
        Assert.IsTrue(decoder.TryRead(out PacketEnvelope b));
        Assert.IsTrue(decoder.TryRead(out PacketEnvelope c));
        Assert.IsFalse(decoder.TryRead(out _));

        Assert.AreEqual(1002, (ushort)a.PacketId);
        Assert.AreEqual(1010, (ushort)b.PacketId);
        Assert.AreEqual(1016, (ushort)c.PacketId);
    }

    [Test]
    public void 한_프레임_끝과_다음_프레임_일부가_같이_와도_남은_바이트를_보존한다()
    {
        byte[] first = Frame(900, 1u, 9, 9);
        byte[] second = Frame(901, 2u, 7);

        PacketDecoder decoder = new PacketDecoder();

        // 첫 프레임 전체 + 두 번째 프레임의 앞 3바이트만 도착.
        decoder.Append(Concat(first, new ReadOnlySpan<byte>(second, 0, 3).ToArray()));

        Assert.IsTrue(decoder.TryRead(out PacketEnvelope a));
        Assert.AreEqual(900, (ushort)a.PacketId);
        Assert.IsFalse(decoder.TryRead(out _), "두 번째 프레임은 아직 완성되지 않았다.");

        decoder.Append(new ReadOnlySpan<byte>(second, 3, second.Length - 3));
        Assert.IsTrue(decoder.TryRead(out PacketEnvelope b));
        Assert.AreEqual(901, (ushort)b.PacketId);
        CollectionAssert.AreEqual(new byte[] { 7 }, b.Payload);
    }

    [Test]
    public void payload_길이가_0이어도_프레임이_된다()
    {
        PacketDecoder decoder = new PacketDecoder();
        decoder.Append(Frame(1002, 5u));

        Assert.IsTrue(decoder.TryRead(out PacketEnvelope packet));
        Assert.AreEqual(0, packet.Payload.Length);
        Assert.AreEqual(5u, packet.Sequence);
    }

    [Test]
    public void size가_헤더보다_작으면_프로토콜_위반이다()
    {
        // 전진할 크기를 모르면 스트림 동기를 영원히 잃으므로 반드시 끊어야 한다.
        PacketDecoder decoder = new PacketDecoder();
        decoder.Append(new byte[] { 0x05, 0x00, 0x84, 0x03, 0x01, 0x00, 0x00, 0x00 });

        Assert.Throws<ProtocolViolationException>(() => decoder.TryRead(out _));
    }

    [Test]
    public void 선언된_payload가_한계를_넘으면_프로토콜_위반이다()
    {
        NetworkLimits limits = new NetworkLimits(16, 4096);
        PacketDecoder decoder = new PacketDecoder(limits);

        // size = 8 + 32 로 선언(한계 16 초과). 실제 바이트가 다 오지 않아도 즉시 거절해야 한다.
        decoder.Append(new byte[] { 40, 0x00, 0x84, 0x03, 0x01, 0x00, 0x00, 0x00 });

        Assert.Throws<ProtocolViolationException>(() => decoder.TryRead(out _));
    }

    [Test]
    public void 수신_버퍼_한계를_넘으면_프로토콜_위반이다()
    {
        NetworkLimits limits = new NetworkLimits(64, 128);
        PacketDecoder decoder = new PacketDecoder(limits);

        Assert.Throws<ProtocolViolationException>(() => decoder.Append(new byte[200]));
    }

    [Test]
    public void 모르는_packetId도_프레이밍은_통과시킨다()
    {
        // 디코더는 프레이밍만 담당한다. 알 수 없는 번호를 버리는 판단은 상위(TcpNetworkClient)가 한다.
        PacketDecoder decoder = new PacketDecoder();
        decoder.Append(Frame(60000, 1u, 1, 2));

        Assert.IsTrue(decoder.TryRead(out PacketEnvelope packet));
        Assert.AreEqual(60000, (ushort)packet.PacketId);
    }

    [Test]
    public void Reset은_덜_받은_바이트를_버린다()
    {
        byte[] frame = Frame(900, 1u, 1, 2, 3);
        PacketDecoder decoder = new PacketDecoder();

        decoder.Append(new ReadOnlySpan<byte>(frame, 0, 5));
        decoder.Reset();

        // 재연결 시 이전 연결의 잔여 바이트가 새 스트림에 섞이면 안 된다.
        decoder.Append(frame);
        Assert.IsTrue(decoder.TryRead(out PacketEnvelope packet));
        Assert.AreEqual(3, packet.Payload.Length);
        Assert.IsFalse(decoder.TryRead(out _));
    }

    private static byte[] Concat(params byte[][] parts)
    {
        int total = 0;
        foreach (byte[] part in parts) total += part.Length;
        byte[] result = new byte[total];
        int offset = 0;
        foreach (byte[] part in parts)
        {
            Buffer.BlockCopy(part, 0, result, offset, part.Length);
            offset += part.Length;
        }

        return result;
    }
}
