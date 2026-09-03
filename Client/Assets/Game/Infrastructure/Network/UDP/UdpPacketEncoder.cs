using System;
using System.Buffers.Binary;

/// <summary>
/// UDP datagram 하나를 wire packet 하나로 기록합니다.
///
/// TCP <see cref="PacketEncoder"/>와 헤더가 다릅니다. TCP는 스트림을 프레이밍하기 위한
/// <c>size</c>/<c>packetId</c> 4바이트만 쓰지만, UDP는 datagram 경계가 이미 보존되므로
/// 그 자리를 <c>sequence</c>에 내줍니다. sequence는 수신 측이 codec을 태우기 <b>전에</b>
/// 구형·중복 datagram을 버릴 수 있게 하는 유일한 근거입니다
/// (<c>UDPNetworkStructure.md</c> §4).
/// </summary>
public sealed class UdpPacketEncoder : IPacketEncoder
{
    private readonly NetworkLimits _limits;

    public UdpPacketEncoder(NetworkLimits limits = null) =>
        _limits = limits ?? NetworkLimits.Default;

    public byte[] Encode(PacketEnvelope packet)
    {
        if (packet == null) throw new ArgumentNullException(nameof(packet));
        if (packet.Payload.Length > _limits.MaxPayloadSize)
            throw new ProtocolViolationException(
                $"Payload is {packet.Payload.Length} bytes but the limit is {_limits.MaxPayloadSize}.");

        int totalSize = UdpPacketHeader.Size + packet.Payload.Length;

        // NetworkLimits는 TCP 헤더(4바이트) 기준으로 payload 상한을 검사하므로, 8바이트
        // 헤더를 더하면 uint16 상한을 넘을 수 있다. 여기서 한 번 더 막는다.
        if (totalSize > UdpPacketHeader.MaxPacketSize)
            throw new ProtocolViolationException(
                $"Datagram is {totalSize} bytes but the wire limit is {UdpPacketHeader.MaxPacketSize}.");

        byte[] frame = new byte[totalSize];
        Span<byte> header = frame.AsSpan(0, UdpPacketHeader.Size);
        BinaryPrimitives.WriteUInt16LittleEndian(header.Slice(0, 2), (ushort)totalSize);
        BinaryPrimitives.WriteUInt16LittleEndian(header.Slice(2, 2), (ushort)packet.PacketId);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(4, 4), packet.Sequence);
        packet.Payload.AsSpan().CopyTo(frame.AsSpan(UdpPacketHeader.Size));
        return frame;
    }
}
