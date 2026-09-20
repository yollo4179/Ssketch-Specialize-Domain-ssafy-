using System;
using System.Collections.Generic;

/*
 * 그림 소유권(2414 / 2415) 페이로드입니다.
 *
 * 와이어 규격의 근거는 서버(역할 A)의 HostAuthorityPacket.h 에 있는 pack(1) 구조체와
 * static_assert 크기입니다. 자세한 배치와 서버가 요청을 받아들이는 조건은
 * Client/Docs/ARTWORK_OWNERSHIP_IMPLEMENTATION_PLAN.md 를 보십시오.
 *
 * 헤더가 4바이트 TCPPacketHeader 입니다 — 2404~2409 의 8바이트 HostTCPPacketHeader 가
 * 아닙니다. 같은 2400번대인데 다르므로 그쪽 코덱을 베껴 쓰지 마십시오.
 */

/// <summary>
/// 2414 — 그림이 어느 집에 들어갔는지(또는 나갔는지) 호스트가 서버에 알립니다.
/// </summary>
/// <remarks>
/// <b>호스트만 보냅니다.</b> 서버가 현재 호스트가 보낸 것만 받아들이므로 게스트가
/// 보내면 조용히 버려집니다. 호스트의 씬에는 모든 참가자와 그들이 든 그림이 있으므로
/// 호스트 하나로 전원분을 관측할 수 있습니다.
///
/// <b>나감도 보냅니다.</b> <see cref="HouseOwnerPlayerIdentifier"/> 0 이 "집 밖"입니다.
/// 들어감만 보내면 훔쳐 온 그림을 다시 들고 나가도 서버는 계속 그 집에 있다고 믿습니다.
/// </remarks>
public sealed class ArtworkHouseEntryRequest : INetworkMessage
{
    public ArtworkHouseEntryRequest(
        HostWorldContext world,
        uint gameLoopIdentifier,
        byte round,
        ushort objectEntityIdentifier,
        ulong houseOwnerPlayerIdentifier,
        uint sequence)
    {
        World = world;
        GameLoopIdentifier = gameLoopIdentifier;
        Round = round;
        ObjectEntityIdentifier = objectEntityIdentifier;
        HouseOwnerPlayerIdentifier = houseOwnerPlayerIdentifier;
        Sequence = sequence;
    }

    public HostWorldContext World { get; }

    public uint GameLoopIdentifier { get; }

    public byte Round { get; }

    /// <summary>그림 오브젝트의 EntityId 입니다.</summary>
    public ushort ObjectEntityIdentifier { get; }

    /// <summary>들어간 집 주인의 PlayerId 입니다. <b>0이면 집 밖으로 나갔다</b>는 뜻입니다.</summary>
    public ulong HouseOwnerPlayerIdentifier { get; }

    /// <summary>
    /// 이 그림에 대한 출입 순번입니다. 0은 서버가 거부합니다.
    /// </summary>
    /// <remarks>
    /// <b>그림마다 따로 셉니다.</b> 서버 비교가 오브젝트별이라, 전역 카운터를 쓰면
    /// A그림이 5를 쓴 뒤 B그림이 3을 보낼 때 B가 버려집니다.
    /// </remarks>
    public uint Sequence { get; }
}

/// <summary>그림 한 점의 소유권입니다. 전부 PlayerId 이며 0은 "없음"입니다.</summary>
public readonly struct ArtworkOwnershipRecord
{
    public ArtworkOwnershipRecord(
        ulong artworkIdentifier,
        ulong originalOwnerPlayerIdentifier,
        ulong currentOwnerPlayerIdentifier,
        ulong carrierPlayerIdentifier,
        ulong currentHouseOwnerPlayerIdentifier)
    {
        ArtworkIdentifier = artworkIdentifier;
        OriginalOwnerPlayerIdentifier = originalOwnerPlayerIdentifier;
        CurrentOwnerPlayerIdentifier = currentOwnerPlayerIdentifier;
        CarrierPlayerIdentifier = carrierPlayerIdentifier;
        CurrentHouseOwnerPlayerIdentifier = currentHouseOwnerPlayerIdentifier;
    }

    public ulong ArtworkIdentifier { get; }

    /// <summary>그린 사람입니다. 훔쳐 가도 바뀌지 않습니다.</summary>
    public ulong OriginalOwnerPlayerIdentifier { get; }

    /// <summary>점수가 귀속되는 사람입니다. <b>남의 집에 들어가면 그 집 주인으로 바뀝니다.</b></summary>
    public ulong CurrentOwnerPlayerIdentifier { get; }

    /// <summary>지금 들고 있는 사람입니다. 0이면 아무도 안 들고 있습니다.</summary>
    public ulong CarrierPlayerIdentifier { get; }

    /// <summary>지금 놓여 있는 집의 주인입니다. 0이면 집 밖입니다.</summary>
    public ulong CurrentHouseOwnerPlayerIdentifier { get; }
}

/// <summary>2415 — 서버가 확정한 그림 소유권 전체입니다. 방 전원이 받습니다.</summary>
/// <remarks>
/// 변화분이 아니라 <b>매번 전체</b>가 옵니다. 받는 쪽은 표를 통째로 갈아 끼우면
/// 됩니다 — 놓친 알림을 메울 필요가 없습니다.
/// </remarks>
public sealed class ArtworkOwnershipNotification : INetworkMessage
{
    public ArtworkOwnershipNotification(
        uint gameLoopIdentifier, byte round, IReadOnlyList<ArtworkOwnershipRecord> artworks)
    {
        GameLoopIdentifier = gameLoopIdentifier;
        Round = round;
        Artworks = artworks ?? Array.Empty<ArtworkOwnershipRecord>();
    }

    public uint GameLoopIdentifier { get; }

    public byte Round { get; }

    public IReadOnlyList<ArtworkOwnershipRecord> Artworks { get; }
}

public sealed class ArtworkHouseEntryRequestCodec : IPayloadCodec<ArtworkHouseEntryRequest>
{
    /// <summary>헤더를 뺀 본문 길이입니다(서버 구조체 35바이트 - 4바이트 헤더).</summary>
    internal const int PayloadBytes = 31;

    public byte[] Encode(ArtworkHouseEntryRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        PacketWriter writer = new PacketWriter(PayloadBytes);
        DrawingWire.WriteWorld(writer, message.World);
        writer.WriteUInt32(message.GameLoopIdentifier);
        writer.WriteUInt8(message.Round);
        writer.WriteUInt16(message.ObjectEntityIdentifier);
        writer.WriteUInt64(message.HouseOwnerPlayerIdentifier);
        writer.WriteUInt32(message.Sequence);
        return writer.ToArray();
    }

    public ArtworkHouseEntryRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        HostWorldContext world = DrawingWire.ReadWorld(ref reader);
        return new ArtworkHouseEntryRequest(
            world,
            reader.ReadUInt32(),
            reader.ReadUInt8(),
            reader.ReadUInt16(),
            reader.ReadUInt64(),
            reader.ReadUInt32());
    }
}

public sealed class ArtworkOwnershipNotificationCodec : IPayloadCodec<ArtworkOwnershipNotification>
{
    internal const int PrefixBytes = 6;
    internal const int RecordBytes = 40;

    /// <summary>한 방의 최대 인원입니다. 서버도 이 수를 넘으면 아예 보내지 않습니다.</summary>
    internal const int MaximumArtworks = 4;

    public byte[] Encode(ArtworkOwnershipNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        if (message.Artworks.Count > MaximumArtworks)
        {
            throw new ProtocolViolationException(
                "Artwork ownership record count exceeds room capacity.");
        }

        PacketWriter writer = new PacketWriter(PrefixBytes + message.Artworks.Count * RecordBytes);
        writer.WriteUInt32(message.GameLoopIdentifier);
        writer.WriteUInt8(message.Round);
        writer.WriteUInt8((byte)message.Artworks.Count);

        for (int index = 0; index < message.Artworks.Count; index++)
        {
            ArtworkOwnershipRecord record = message.Artworks[index];
            writer.WriteUInt64(record.ArtworkIdentifier);
            writer.WriteUInt64(record.OriginalOwnerPlayerIdentifier);
            writer.WriteUInt64(record.CurrentOwnerPlayerIdentifier);
            writer.WriteUInt64(record.CarrierPlayerIdentifier);
            writer.WriteUInt64(record.CurrentHouseOwnerPlayerIdentifier);
        }

        return writer.ToArray();
    }

    public ArtworkOwnershipNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        uint gameLoopIdentifier = reader.ReadUInt32();
        byte round = reader.ReadUInt8();
        byte count = reader.ReadUInt8();

        // 길이를 먼저 확인합니다. 모자란 채로 읽으면 PacketReader 가 중간에 던져
        // 앞부분만 반영된 반쪽 알림이 남습니다.
        if (reader.Remaining < count * RecordBytes)
        {
            throw new ProtocolViolationException("Truncated artwork ownership payload.");
        }

        ArtworkOwnershipRecord[] artworks = new ArtworkOwnershipRecord[count];
        for (int index = 0; index < count; index++)
        {
            artworks[index] = new ArtworkOwnershipRecord(
                reader.ReadUInt64(),
                reader.ReadUInt64(),
                reader.ReadUInt64(),
                reader.ReadUInt64(),
                reader.ReadUInt64());
        }

        return new ArtworkOwnershipNotification(gameLoopIdentifier, round, artworks);
    }
}
