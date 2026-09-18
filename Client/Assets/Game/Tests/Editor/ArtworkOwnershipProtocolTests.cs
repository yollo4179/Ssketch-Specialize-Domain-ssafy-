using System;
using NUnit.Framework;

/// <summary>
/// 그림 소유권 wire 계약(2414 / 2415) 회귀 테스트입니다.
/// </summary>
/// <remarks>
/// <b>이쪽은 서버가 먼저 있습니다.</b> 2404~2407처럼 클라이언트가 제안한 것이 아니라,
/// 역할 A 의 C++ 서버가 이미 구현해 둔 구조체(<c>HostAuthorityPacket.h</c>)에 우리가
/// 맞추는 것입니다. 그래서 여기서 고정하는 것은 "우리 제안"이 아니라 <b>서버가 실제로
/// 읽는 배치</b>이며, 어긋나면 서버가 조용히 버립니다 — 로그도 우리 쪽엔 안 남습니다.
///
/// 길이는 서버 <c>static_assert</c> 에서 그대로 옵니다.
/// 35B 요청 - 4B 헤더 = 31B, 10B 프리픽스 - 4B 헤더 = 6B, 레코드 40B.
/// </remarks>
public sealed class ArtworkOwnershipProtocolTests
{
    private MessageRegistry _registry;

    [SetUp]
    public void SetUp() => _registry = MessageRegistry.CreateDefault();

    private static readonly HostWorldContext World = new HostWorldContext(7u, 3u, 2u);

    // ----------------------------------------------------------- 번호·전송

    [Test]
    public void 번호는_서버_PacketIdentifier와_같다()
    {
        Assert.AreEqual(2414, (int)PacketId.ArtworkHouseEntryRequest);
        Assert.AreEqual(2415, (int)PacketId.ArtworkOwnershipNotification);
    }

    [Test]
    public void 둘_다_TCP로_등록된다()
    {
        Assert.IsTrue(_registry.IsRegistered(PacketId.ArtworkHouseEntryRequest));
        Assert.IsTrue(_registry.IsRegistered(PacketId.ArtworkOwnershipNotification));
    }

    // ------------------------------------------------------------- 2414

    [Test]
    public void 집_출입_요청은_31바이트다()
    {
        byte[] payload = new ArtworkHouseEntryRequestCodec().Encode(
            new ArtworkHouseEntryRequest(World, 11u, 2, 1042, 900000000000001UL, 5u));

        Assert.AreEqual(31, payload.Length);
    }

    [Test]
    public void 집_출입_요청은_왕복해도_같다()
    {
        ArtworkHouseEntryRequestCodec codec = new ArtworkHouseEntryRequestCodec();
        ArtworkHouseEntryRequest sent =
            new ArtworkHouseEntryRequest(World, 11u, 2, 1042, 900000000000001UL, 5u);

        ArtworkHouseEntryRequest received = codec.Decode(codec.Encode(sent));

        Assert.AreEqual(World, received.World);
        Assert.AreEqual(11u, received.GameLoopIdentifier);
        Assert.AreEqual(2, received.Round);
        Assert.AreEqual(1042, received.ObjectEntityIdentifier);
        Assert.AreEqual(900000000000001UL, received.HouseOwnerPlayerIdentifier);
        Assert.AreEqual(5u, received.Sequence);
    }

    /// <summary>
    /// 필드 순서가 서버 구조체와 같은지 바이트로 확인합니다.
    /// </summary>
    /// <remarks>
    /// 왕복 테스트만으로는 <b>우리끼리 일관된 오답</b>을 못 잡습니다 — 두 필드의 순서를
    /// 나란히 바꿔 써도 인코딩·디코딩이 같이 틀려 통과합니다.
    /// </remarks>
    [Test]
    public void 집_출입_요청의_필드_순서가_서버와_같다()
    {
        byte[] payload = new ArtworkHouseEntryRequestCodec().Encode(
            new ArtworkHouseEntryRequest(
                new HostWorldContext(0x11111111u, 0x22222222u, 0x33333333u),
                0x44444444u, 0x55, 0x6666, 0x7777777777777777UL, 0x88888888u));

        // WorldContext 12B
        Assert.AreEqual(0x11, payload[0], "RoomIdentifier");
        Assert.AreEqual(0x22, payload[4], "WorldEpoch");
        Assert.AreEqual(0x33, payload[8], "AuthorityEpoch");
        // GameLoopId 4B, Round 1B, ObjectEntityId 2B, HouseOwner 8B, Sequence 4B
        Assert.AreEqual(0x44, payload[12], "GameLoopIdentifier");
        Assert.AreEqual(0x55, payload[16], "Round");
        Assert.AreEqual(0x66, payload[17], "ObjectEntityIdentifier");
        Assert.AreEqual(0x77, payload[19], "HouseOwnerPlayerIdentifier");
        Assert.AreEqual(0x88, payload[27], "Sequence");
    }

    [Test]
    public void 집_밖으로_나감은_집주인_0으로_보낸다()
    {
        ArtworkHouseEntryRequestCodec codec = new ArtworkHouseEntryRequestCodec();

        ArtworkHouseEntryRequest received = codec.Decode(codec.Encode(
            new ArtworkHouseEntryRequest(World, 11u, 2, 1042, 0UL, 6u)));

        Assert.AreEqual(0UL, received.HouseOwnerPlayerIdentifier);
    }

    // ------------------------------------------------------------- 2415

    [Test]
    public void 소유권_알림은_6더하기_40곱하기N_바이트다()
    {
        ArtworkOwnershipNotificationCodec codec = new ArtworkOwnershipNotificationCodec();

        Assert.AreEqual(6, codec.Encode(
            new ArtworkOwnershipNotification(1u, 0, Array.Empty<ArtworkOwnershipRecord>())).Length);

        Assert.AreEqual(6 + 40, codec.Encode(new ArtworkOwnershipNotification(
            1u, 0, new[] { new ArtworkOwnershipRecord(1UL, 2UL, 3UL, 4UL, 5UL) })).Length);

        Assert.AreEqual(6 + 40 * 4, codec.Encode(new ArtworkOwnershipNotification(
            1u, 0, new[]
            {
                new ArtworkOwnershipRecord(1UL, 2UL, 3UL, 4UL, 5UL),
                new ArtworkOwnershipRecord(6UL, 7UL, 8UL, 9UL, 10UL),
                new ArtworkOwnershipRecord(11UL, 12UL, 13UL, 14UL, 15UL),
                new ArtworkOwnershipRecord(16UL, 17UL, 18UL, 19UL, 20UL),
            })).Length);
    }

    [Test]
    public void 소유권_알림은_왕복해도_같다()
    {
        ArtworkOwnershipNotificationCodec codec = new ArtworkOwnershipNotificationCodec();
        ArtworkOwnershipNotification sent = new ArtworkOwnershipNotification(
            42u, 3, new[]
            {
                new ArtworkOwnershipRecord(1000UL, 11UL, 22UL, 22UL, 0UL),
                new ArtworkOwnershipRecord(1001UL, 22UL, 11UL, 0UL, 11UL),
            });

        ArtworkOwnershipNotification received = codec.Decode(codec.Encode(sent));

        Assert.AreEqual(42u, received.GameLoopIdentifier);
        Assert.AreEqual(3, received.Round);
        Assert.AreEqual(2, received.Artworks.Count);

        Assert.AreEqual(1000UL, received.Artworks[0].ArtworkIdentifier);
        Assert.AreEqual(11UL, received.Artworks[0].OriginalOwnerPlayerIdentifier);
        Assert.AreEqual(22UL, received.Artworks[0].CurrentOwnerPlayerIdentifier);
        Assert.AreEqual(22UL, received.Artworks[0].CarrierPlayerIdentifier);
        Assert.AreEqual(0UL, received.Artworks[0].CurrentHouseOwnerPlayerIdentifier);

        Assert.AreEqual(1001UL, received.Artworks[1].ArtworkIdentifier);
        Assert.AreEqual(11UL, received.Artworks[1].CurrentOwnerPlayerIdentifier);
        Assert.AreEqual(0UL, received.Artworks[1].CarrierPlayerIdentifier);
        Assert.AreEqual(11UL, received.Artworks[1].CurrentHouseOwnerPlayerIdentifier);
    }

    [Test]
    public void 소유권_레코드의_필드_순서가_서버와_같다()
    {
        byte[] payload = new ArtworkOwnershipNotificationCodec().Encode(
            new ArtworkOwnershipNotification(0u, 0, new[]
            {
                new ArtworkOwnershipRecord(
                    0x1111111111111111UL, 0x2222222222222222UL, 0x3333333333333333UL,
                    0x4444444444444444UL, 0x5555555555555555UL),
            }));

        Assert.AreEqual(0x11, payload[6], "ArtworkIdentifier");
        Assert.AreEqual(0x22, payload[14], "OriginalOwner");
        Assert.AreEqual(0x33, payload[22], "CurrentOwner");
        Assert.AreEqual(0x44, payload[30], "Carrier");
        Assert.AreEqual(0x55, payload[38], "CurrentHouseOwner");
    }

    [Test]
    public void 레코드가_모자라면_반쪽으로_받지_않고_던진다()
    {
        ArtworkOwnershipNotificationCodec codec = new ArtworkOwnershipNotificationCodec();
        byte[] full = codec.Encode(new ArtworkOwnershipNotification(
            1u, 0, new[] { new ArtworkOwnershipRecord(1UL, 2UL, 3UL, 4UL, 5UL) }));

        byte[] truncated = new byte[full.Length - 8];
        Array.Copy(full, truncated, truncated.Length);

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(truncated));
    }

    [Test]
    public void 방_정원을_넘는_레코드는_보내지_않는다()
    {
        ArtworkOwnershipRecord[] tooMany = new ArtworkOwnershipRecord[5];
        for (int index = 0; index < tooMany.Length; index++)
        {
            tooMany[index] = new ArtworkOwnershipRecord((ulong)index, 0UL, 0UL, 0UL, 0UL);
        }

        Assert.Throws<ProtocolViolationException>(() =>
            new ArtworkOwnershipNotificationCodec().Encode(
                new ArtworkOwnershipNotification(1u, 0, tooMany)));
    }
}
