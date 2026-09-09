using System;
using System.Buffers.Binary;
using System.Text;

/// <summary>
/// 패킷 본문(헤더 제외)을 Little Endian으로 읽는 커서입니다.
/// 길이 접두 UTF-8 문자열이 반복되는 RoomList/RoomJoin 응답에서
/// offset을 손으로 계산하지 않기 위한 것입니다.
/// </summary>
public ref struct PacketReader
{
    private readonly ReadOnlySpan<byte> _bytes;
    private int _offset;

    public PacketReader(ReadOnlySpan<byte> bytes)
    {
        _bytes = bytes;
        _offset = 0;
    }

    public int Remaining => _bytes.Length - _offset;

    public byte ReadUInt8()
    {
        ReadOnlySpan<byte> slice = Take(1);
        return slice[0];
    }

    /// <summary>서버 계약상 <c>uint8</c> 논리값은 0과 1만 유효합니다.</summary>
    public bool ReadBoolean()
    {
        byte value = ReadUInt8();
        if (value > 1)
            throw new ProtocolViolationException($"Boolean field must be 0 or 1, but was {value}.");
        return value == 1;
    }

    public ushort ReadUInt16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

    /// <summary>
    /// 부호 있는 8비트입니다. 통신 설계 표준안의 <c>InputCommand.moveX/moveZ</c>가 씁니다.
    /// </summary>
    public sbyte ReadInt8() => unchecked((sbyte)ReadUInt8());

    /// <summary>
    /// 부호 있는 16비트입니다. 표준안의 <c>InputCommand.aimPitch</c>가 씁니다.
    /// </summary>
    public short ReadInt16() => unchecked((short)ReadUInt16());

    /// <summary>
    /// 길이만 알고 내용은 해석하지 않는 구간을 그대로 떠냅니다.
    /// </summary>
    /// <remarks>
    /// 모르는 종류의 변경 레코드를 정확히 건너뛰거나, 해석을 아는 계층에 넘기기 위한
    /// 것입니다. 길이 검증은 <see cref="Take"/>가 이미 하므로 잘린 payload는 여기서
    /// 프로토콜 위반이 됩니다.
    /// </remarks>
    public byte[] ReadBytes(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        return count == 0 ? Array.Empty<byte>() : Take(count).ToArray();
    }

    public uint ReadUInt32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));

    public ulong ReadUInt64() => BinaryPrimitives.ReadUInt64LittleEndian(Take(8));

    /// <summary>
    /// IEEE 754 single을 Little Endian으로 읽습니다.
    ///
    /// <c>BinaryPrimitives.ReadSingleLittleEndian</c>은 .NET 5부터라 이 프로젝트의
    /// .NET Standard 2.1에는 없습니다. uint32로 읽어 bit를 재해석합니다.
    /// </summary>
    public float ReadSingle() => BitConverter.Int32BitsToSingle(unchecked((int)ReadUInt32()));

    /// <summary>
    /// 유한한 float만 허용합니다.
    ///
    /// NaN이나 Infinity가 위치·속도에 한 번 들어가면 Transform 전체가 오염되고
    /// 그 뒤로는 무엇을 대입해도 돌아오지 않습니다. 화면에서 캐릭터가 사라진 뒤
    /// 원인을 찾는 것보다 wire 경계에서 막는 편이 훨씬 쌉니다.
    /// </summary>
    public float ReadFiniteSingle(string fieldName)
    {
        float value = ReadSingle();
        if (float.IsNaN(value) || float.IsInfinity(value))
            throw new ProtocolViolationException(
                $"{fieldName} must be a finite number, but was {value}.");
        return value;
    }

    public PacketResultCode ReadResultCode() => (PacketResultCode)ReadUInt16();

    public RoomState ReadRoomState()
    {
        byte value = ReadUInt8();
        if (value > (byte)RoomState.Finished)
            throw new ProtocolViolationException($"Unknown RoomState: {value}.");
        return (RoomState)value;
    }

    public LeaveReasonCode ReadLeaveReason()
    {
        ushort value = ReadUInt16();
        if (value > (ushort)LeaveReasonCode.HostLeft)
            throw new ProtocolViolationException($"Unknown LeaveReasonCode: {value}.");
        return (LeaveReasonCode)value;
    }

    /// <summary>
    /// 선행 <c>uint8</c> 길이만큼의 UTF-8 문자열을 읽습니다.
    /// 길이 필드는 문자 수가 아니라 byte 수입니다.
    /// </summary>
    public string ReadUtf8WithLength() => ReadUtf8(ReadUInt8());

    /// <summary>
    /// 이미 읽어 둔 길이만큼 UTF-8 문자열을 읽습니다.
    /// RoomCreate 요청처럼 길이 필드가 문자열 본문보다 앞에 모여 있는 구조에 씁니다.
    /// </summary>
    public string ReadUtf8(int length)
    {
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        if (length == 0) return string.Empty;
        ReadOnlySpan<byte> slice = Take(length);
        try
        {
            return StrictUtf8.GetString(slice);
        }
        catch (DecoderFallbackException exception)
        {
            throw new ProtocolViolationException("String payload is not valid UTF-8.", exception);
        }
    }

    /// <summary>본문을 정확히 모두 소비했는지 확인합니다. 남으면 계약 위반입니다.</summary>
    public void EnsureFullyConsumed(string packetName)
    {
        if (Remaining != 0)
            throw new ProtocolViolationException(
                $"{packetName} has {Remaining} trailing byte(s).");
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        if (_offset + count > _bytes.Length)
            throw new ProtocolViolationException(
                $"Packet payload is truncated: needed {count} byte(s), {Remaining} remaining.");
        ReadOnlySpan<byte> slice = _bytes.Slice(_offset, count);
        _offset += count;
        return slice;
    }

    internal static readonly UTF8Encoding StrictUtf8 =
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
}

/// <summary>패킷 본문(헤더 제외)을 Little Endian으로 쓰는 버퍼입니다.</summary>
public sealed class PacketWriter
{
    private byte[] _buffer;
    private int _count;

    public PacketWriter(int capacity = 64)
    {
        if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        _buffer = new byte[Math.Max(capacity, 8)];
    }

    public int Length => _count;

    public void WriteUInt8(byte value) => Advance(1)[0] = value;

    public void WriteBoolean(bool value) => WriteUInt8(value ? (byte)1 : (byte)0);

    public void WriteUInt16(ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(Advance(2), value);

    /// <summary>부호 있는 8비트입니다 (표준안 <c>InputCommand.moveX/moveZ</c>).</summary>
    public void WriteInt8(sbyte value) => WriteUInt8(unchecked((byte)value));

    /// <summary>부호 있는 16비트입니다 (표준안 <c>InputCommand.aimPitch</c>).</summary>
    public void WriteInt16(short value) => WriteUInt16(unchecked((ushort)value));

    public void WriteUInt32(uint value) => BinaryPrimitives.WriteUInt32LittleEndian(Advance(4), value);

    public void WriteUInt64(ulong value) => BinaryPrimitives.WriteUInt64LittleEndian(Advance(8), value);

    /// <summary>IEEE 754 single을 Little Endian으로 씁니다.</summary>
    public void WriteSingle(float value) =>
        WriteUInt32(unchecked((uint)BitConverter.SingleToInt32Bits(value)));

    /// <summary>
    /// UTF-8로 인코딩한 뒤 <c>uint8</c> byte 길이를 앞에 붙여 씁니다.
    /// <paramref name="maximumBytes"/>를 넘으면 잘라내지 않고 예외를 던집니다 —
    /// 잘라내면 한글 경계가 깨져 서버가 <c>InvalidPacket</c>으로 끊습니다.
    /// </summary>
    public void WriteUtf8WithLength(string value, int maximumBytes, string fieldName)
    {
        if (maximumBytes < 0 || maximumBytes > byte.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(maximumBytes));

        byte[] bytes = Utf8Bytes(value, maximumBytes, fieldName);
        WriteUInt8((byte)bytes.Length);
        WriteRaw(bytes);
    }

    /// <summary>
    /// 문자열을 UTF-8로 인코딩해 길이 검증까지 마친 byte 배열을 돌려줍니다.
    /// 길이 필드가 본문보다 앞에 모여 있는 구조(RoomCreate 요청)에서
    /// 길이를 먼저 쓰고 본문을 나중에 쓰기 위한 것입니다.
    /// </summary>
    public static byte[] Utf8Bytes(string value, int maximumBytes, string fieldName)
    {
        value = value ?? string.Empty;
        byte[] bytes = PacketReader.StrictUtf8.GetBytes(value);
        if (bytes.Length > maximumBytes)
            throw new ArgumentException(
                $"{fieldName} is {bytes.Length} UTF-8 bytes but the limit is {maximumBytes}.", nameof(value));
        return bytes;
    }

    public void WriteRaw(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0) return;
        bytes.CopyTo(Advance(bytes.Length));
    }

    public byte[] ToArray()
    {
        byte[] result = new byte[_count];
        Buffer.BlockCopy(_buffer, 0, result, 0, _count);
        return result;
    }

    private Span<byte> Advance(int count)
    {
        EnsureCapacity(_count + count);
        Span<byte> slice = _buffer.AsSpan(_count, count);
        _count += count;
        return slice;
    }

    private void EnsureCapacity(int required)
    {
        if (required <= _buffer.Length) return;
        int size = _buffer.Length;
        while (size < required) size *= 2;
        Array.Resize(ref _buffer, size);
    }
}
