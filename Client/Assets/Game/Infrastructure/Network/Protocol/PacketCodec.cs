using System;
using System.Buffers.Binary;

/// <summary>
/// TCP 패킷 <-> 애플리케이션 메시지 형태로 변환합니다.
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
            throw new ProtocolViolationException("Payload limit exceeded.");
        byte[] frame = new byte[PacketHeader.Size + packet.Payload.Length];
        Span<byte> header = frame.AsSpan(0, PacketHeader.Size);
        BinaryPrimitives.WriteUInt32BigEndian(header.Slice(0, 4), PacketHeader.ExpectedMagic);
        BinaryPrimitives.WriteUInt16BigEndian(header.Slice(4, 2), PacketHeader.CurrentVersion);
        BinaryPrimitives.WriteUInt16BigEndian(header.Slice(6, 2), (ushort)packet.Flags);
        BinaryPrimitives.WriteUInt32BigEndian(header.Slice(8, 4), (uint)packet.MessageId);
        BinaryPrimitives.WriteUInt32BigEndian(header.Slice(12, 4), (uint)packet.Payload.Length);
        BinaryPrimitives.WriteUInt32BigEndian(header.Slice(16, 4), packet.RequestId);
        BinaryPrimitives.WriteUInt32BigEndian(header.Slice(20, 4), packet.Sequence);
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

    public bool TryRead(out PacketEnvelope packet)
    {
        packet = null;
        if (_count < PacketHeader.Size) return false;

        ReadOnlySpan<byte> header = _buffer.AsSpan(0, PacketHeader.Size);
        uint magic = BinaryPrimitives.ReadUInt32BigEndian(header.Slice(0, 4));
        ushort version = BinaryPrimitives.ReadUInt16BigEndian(header.Slice(4, 2));
        PacketFlags flags = (PacketFlags)BinaryPrimitives.ReadUInt16BigEndian(header.Slice(6, 2));
        uint rawMessageId = BinaryPrimitives.ReadUInt32BigEndian(header.Slice(8, 4));
        uint payloadLength = BinaryPrimitives.ReadUInt32BigEndian(header.Slice(12, 4));
        uint requestId = BinaryPrimitives.ReadUInt32BigEndian(header.Slice(16, 4));
        uint sequence = BinaryPrimitives.ReadUInt32BigEndian(header.Slice(20, 4));

        if (magic != PacketHeader.ExpectedMagic) throw new ProtocolViolationException("Invalid packet magic.");
        if (version != PacketHeader.CurrentVersion) throw new ProtocolViolationException("Unsupported protocol version.");
        const PacketFlags known = PacketFlags.Response | PacketFlags.Error | PacketFlags.Compressed;
        if ((flags & ~known) != 0) throw new ProtocolViolationException("Unknown packet flags.");
        if ((flags & PacketFlags.Compressed) != 0) throw new ProtocolViolationException("Compressed packets are not supported.");
        if (!Enum.IsDefined(typeof(MessageId), rawMessageId)) throw new ProtocolViolationException("Unknown message id.");
        if (payloadLength > _limits.MaxPayloadSize) throw new ProtocolViolationException("Payload limit exceeded.");

        int frameLength = checked(PacketHeader.Size + (int)payloadLength);
        if (_count < frameLength) return false;
        byte[] payload = new byte[(int)payloadLength];
        if (payload.Length > 0)
            Buffer.BlockCopy(_buffer, PacketHeader.Size, payload, 0, payload.Length);
        int remaining = _count - frameLength;
        if (remaining > 0) Buffer.BlockCopy(_buffer, frameLength, _buffer, 0, remaining);
        _count = remaining;
        packet = new PacketEnvelope(flags, (MessageId)rawMessageId, payload, requestId, sequence);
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
