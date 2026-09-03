using System;
using System.Buffers.Binary;

/// <summary>
/// UDP datagram 하나를 wire packet 하나로 복원합니다. Datagram 경계는 합치거나 나누지 않습니다.
/// 헤더는 8바이트(<see cref="UdpPacketHeader"/>)이며 TCP의 4바이트 헤더와 다릅니다.
/// </summary>
public sealed class UdpPacketDecoder : IPacketDecoder
{
    private readonly NetworkLimits _limits;
    private PacketEnvelope _pending;

    public UdpPacketDecoder(NetworkLimits limits = null) =>
        _limits = limits ?? NetworkLimits.Default;

    public void Append(ReadOnlySpan<byte> datagram)
    {
        if (_pending != null)
            throw new ProtocolViolationException("The previous UDP datagram has not been consumed.");
        if (datagram.Length < UdpPacketHeader.Size)
            throw new ProtocolViolationException(
                $"UDP datagram is {datagram.Length} bytes, smaller than the {UdpPacketHeader.Size}-byte header.");

        int declaredSize = BinaryPrimitives.ReadUInt16LittleEndian(datagram.Slice(0, 2));
        if (declaredSize != datagram.Length)
            throw new ProtocolViolationException(
                $"UDP datagram length is {datagram.Length}, but its packet size field is {declaredSize}.");

        int payloadLength = declaredSize - UdpPacketHeader.Size;
        if (payloadLength > _limits.MaxPayloadSize)
            throw new ProtocolViolationException(
                $"Declared payload is {payloadLength} bytes but the limit is {_limits.MaxPayloadSize}.");

        PacketId packetId = (PacketId)BinaryPrimitives.ReadUInt16LittleEndian(datagram.Slice(2, 2));
        uint sequence = BinaryPrimitives.ReadUInt32LittleEndian(datagram.Slice(4, 4));
        _pending = new PacketEnvelope(packetId, datagram.Slice(UdpPacketHeader.Size).ToArray(), sequence);
    }

    public bool TryRead(out PacketEnvelope packet)
    {
        packet = _pending;
        _pending = null;
        return packet != null;
    }

    public void Reset() => _pending = null;
}
