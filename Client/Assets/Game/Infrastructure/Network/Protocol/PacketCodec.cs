using System;
using System.Buffers.Binary;

/// <summary>
/// TCP 바이트 스트림 &lt;-&gt; <see cref="PacketEnvelope"/> 프레이밍입니다.
/// 서버 <c>PacketHeader.h</c>와 동일하게 Little Endian 8바이트 헤더를 쓰고,
/// <c>size</c>는 헤더를 포함한 전체 패킷 크기입니다.
/// </summary>
public interface IPacketEncoder { byte[] Encode(PacketEnvelope packet); }

public interface IPacketDecoder
{
    void Append(ReadOnlySpan<byte> bytes);
    bool TryRead(out PacketEnvelope packet);
    void Reset();
}

public sealed class PacketEncoder : IPacketEncoder
{
    private readonly NetworkLimits _limits;

    public PacketEncoder(NetworkLimits limits = null) =>
        _limits = limits ?? NetworkLimits.Default;

    public byte[] Encode(PacketEnvelope packet)
    {
        if (packet == null) throw new ArgumentNullException(nameof(packet));
        if (packet.Payload.Length > _limits.MaxPayloadSize)
            throw new ProtocolViolationException(
                $"Payload is {packet.Payload.Length} bytes but the limit is {_limits.MaxPayloadSize}.");

        int totalSize = PacketHeader.Size + packet.Payload.Length;
        if (totalSize > PacketHeader.MaxPacketSize)
            throw new ProtocolViolationException(
                $"Packet is {totalSize} bytes but the wire limit is {PacketHeader.MaxPacketSize}.");

        byte[] frame = new byte[totalSize];
        Span<byte> header = frame.AsSpan(0, PacketHeader.Size);
        BinaryPrimitives.WriteUInt16LittleEndian(header.Slice(0, 2), (ushort)totalSize);
        BinaryPrimitives.WriteUInt16LittleEndian(header.Slice(2, 2), (ushort)packet.PacketId);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(4, 4), packet.Sequence);
        packet.Payload.AsSpan().CopyTo(frame.AsSpan(PacketHeader.Size));
        return frame;
    }
}

public sealed class PacketDecoder : IPacketDecoder
{
    private readonly NetworkLimits _limits;
    private byte[] _buffer;
    private int _count;

    public PacketDecoder(NetworkLimits limits = null)
    {
        _limits = limits ?? NetworkLimits.Default;
        _buffer = new byte[Math.Min(4096, _limits.MaxBufferedBytes)];
    }

    public void Append(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0) return;
        if (_count + bytes.Length > _limits.MaxBufferedBytes)
            throw new ProtocolViolationException("Receive buffer limit exceeded.");
        EnsureCapacity(_count + bytes.Length);
        bytes.CopyTo(_buffer.AsSpan(_count));
        _count += bytes.Length;
    }

    /// <remarks>
    /// 프레이밍만 담당하며 <see cref="PacketId"/>가 알려진 값인지는 검사하지 않습니다.
    /// 서버가 새 패킷을 추가했을 때 세션을 끊지 않고 상위에서 건너뛸 수 있게 하기 위한 것입니다.
    /// </remarks>
    public bool TryRead(out PacketEnvelope packet)
    {
        packet = null;
        if (_count < PacketHeader.Size) return false;

        ReadOnlySpan<byte> header = _buffer.AsSpan(0, PacketHeader.Size);
        int totalSize = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(0, 2));
        ushort rawPacketId = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(2, 2));
        uint sequence = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(4, 4));

        // size가 헤더보다 작으면 커서를 전진시킬 수 없어 스트림 동기를 영원히 잃는다.
        if (totalSize < PacketHeader.Size)
            throw new ProtocolViolationException(
                $"Packet size field is {totalSize}, which is smaller than the {PacketHeader.Size}-byte header.");

        int payloadLength = totalSize - PacketHeader.Size;
        if (payloadLength > _limits.MaxPayloadSize)
            throw new ProtocolViolationException(
                $"Declared payload is {payloadLength} bytes but the limit is {_limits.MaxPayloadSize}.");

        if (_count < totalSize) return false;

        byte[] payload = new byte[payloadLength];
        if (payloadLength > 0)
            Buffer.BlockCopy(_buffer, PacketHeader.Size, payload, 0, payloadLength);

        int remaining = _count - totalSize;
        if (remaining > 0) Buffer.BlockCopy(_buffer, totalSize, _buffer, 0, remaining);
        _count = remaining;

        packet = new PacketEnvelope((PacketId)rawPacketId, payload, sequence);
        return true;
    }

    public void Reset() => _count = 0;

    private void EnsureCapacity(int required)
    {
        if (required <= _buffer.Length) return;
        int size = _buffer.Length;
        while (size < required) size = Math.Min(_limits.MaxBufferedBytes, size * 2);
        Array.Resize(ref _buffer, size);
    }
}
