using System;
using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// Wire 계약(<c>PACKET_SPEC.md</c>) 회귀 테스트입니다.
///
/// 여기서 검증하는 것은 "코드가 스스로 왕복되는가"가 아니라 <b>바이트가 명세와 같은가</b>입니다.
/// 왕복 테스트만 있으면 클라이언트가 혼자 틀린 규격으로 일관되게 동작해도 통과하기 때문에,
/// C++ 서버와 맞춰야 하는 값은 전부 <b>고정 바이트 배열(golden vector)</b>로 못박습니다.
/// 이 파일의 기대값과 <c>PACKET_SPEC.md</c> §6은 항상 같아야 합니다.
///
/// 이 파일은 asmdef 없이 <c>Tests/Editor</c>에 있으므로 Assembly-CSharp-Editor로 컴파일되고,
/// 그래서 asmdef가 참조할 수 없는 Assembly-CSharp(게임 코드)에 접근할 수 있습니다.
/// </summary>
public sealed class PacketGoldenTests
{
    private MessageRegistry _registry;
    private PacketEncoder _encoder;

    [SetUp]
    public void SetUp()
    {
        _registry = MessageRegistry.CreateDefault();
        _encoder = new PacketEncoder(NetworkLimits.Default);
    }

    // ------------------------------------------------------------------ 헤더

    [Test]
    public void 헤더는_8바이트이고_size는_헤더를_포함한다()
    {
        Assert.AreEqual(4, PacketHeader.Size);

        byte[] frame = Frame(new RoomListRequest(), 1u);

        Assert.AreEqual(4, frame.Length);
        Assert.AreEqual(4, ReadUInt16(frame, 0), "size는 헤더를 포함한 전체 크기여야 한다.");
    }

    [Test]
    public void 모든_정수는_리틀엔디언이다()
    {
        // packetId 1002 = 0x03EA -> EA 03 순서로 나와야 리틀엔디언이다.
        byte[] frame = Frame(new RoomListRequest(), 1u);

        Assert.AreEqual(0xEA, frame[2]);
        Assert.AreEqual(0x03, frame[3]);
    }

    [Test]
    public void 브로드캐스트_sequence는_0이다()
    {
        byte[] frame = Frame(new GameStartNotification(1000u, 0x12345678u, 3), 0u);

        // 명세 §4(1018): tick(4) + seed(4) + sceneIdentifier(uint16 2) = 10바이트.
        // 기대값이 9였던 것은 sceneIdentifier를 uint8로 보던 때의 잔재다.
        Assert.AreEqual(PacketHeader.Size + 10, frame.Length);
    }

    // ------------------------------------------------- Golden vectors (§6)

    [Test]
    public void Golden_RoomListRequest()
    {
        AssertBytes("04 00 EA 03", new RoomListRequest(), 1u);
    }

    [Test]
    public void Golden_HeartbeatRequest()
    {
        AssertBytes("04 00 86 03", new HeartbeatRequest(), 0u);
    }

    [Test]
    public void Golden_HeartbeatResponse()
    {
        AssertBytes("04 00 87 03", new HeartbeatResponse(), 0u);
    }

    [Test]
    public void Golden_LoginRequest_한글닉네임()
    {
        AssertBytes(
            "0E 00 84 03 09 EC 8A A5 EC BA 90 EC B9 AD",
            new LoginRequest("슥캐칭"), 2u);
    }

    [Test]
    public void Golden_LoginResponse()
    {
        AssertBytes(
            "0E 00 85 03 00 00 2A 00 00 00 00 00 00 00",
            new LoginResponse(PacketResultCode.Success, 42UL), 2u);
    }

    [Test]
    public void Golden_RoomCreateRequest()
    {
        AssertBytes(
            "1D 00 E8 03 04 03 01 0D 06 00 ED 85 8C EC 8A A4 ED 8A B8 20 " +
            "EB B0 A9 61 62 63 31 32 33",
            new RoomCreateRequest(4, 3, true, "테스트 방", "abc123"), 3u);
    }

    [Test]
    public void Golden_RoomCreateRequest_인공지능평가자켜짐()
    {
        // roomOptions bit0 = 인공지능 평가자. 공개 방, 제목 "방", 비밀번호 없음.
        AssertBytes(
            "0D 00 E8 03 04 03 00 03 00 01 EB B0 A9",
            new RoomCreateRequest(4, 3, false, "방", string.Empty, isAiEvaluatorEnabled: true), 3u);

        var codec = new RoomCreateRequestCodec();
        Assert.IsTrue(codec.Decode(new byte[] { 4, 3, 0, 3, 0, 1, 0xEB, 0xB0, 0xA9 }).IsAiEvaluatorEnabled);
        Assert.IsFalse(codec.Decode(new byte[] { 4, 3, 0, 3, 0, 0, 0xEB, 0xB0, 0xA9 }).IsAiEvaluatorEnabled);
        // 정의되지 않은 옵션 비트는 거부합니다(서버와 같은 규칙).
        Assert.Throws<ProtocolViolationException>(() =>
            codec.Decode(new byte[] { 4, 3, 0, 3, 0, 2, 0xEB, 0xB0, 0xA9 }));
    }

    [Test]
    public void Golden_RoomCreateResponse_생성자Entity와방코드포함()
    {
        // 방 코드 123456 = 0x0001E240 → little endian 40 E2 01 00
        AssertBytes(
            "14 00 E9 03 00 00 01 00 00 00 00 00 00 00 01 00 40 E2 01 00",
            new RoomCreateResponse(PacketResultCode.Success, 1UL, 1, 123456u), 3u);
    }

    [Test]
    public void Golden_RoomJoinRequest()
    {
        AssertBytes(
            "13 00 EC 03 15 81 E9 7D F4 10 22 11 06 61 62 63 31 32 33",
            new RoomJoinRequest(1234567890123456789UL, "abc123"), 4u);
    }

    [Test]
    public void Golden_GameReadyRequest()
    {
        AssertBytes("05 00 F2 03 01", new GameReadyRequest(true), 5u);
    }

    [Test]
    public void Golden_PlayerSkinChangeRequest()
    {
        AssertBytes("08 00 FB 03 07 00 00 00",
            new PlayerSkinChangeRequest(7u), 6u);
    }

    [Test]
    public void Golden_RoomFindByCodeRequest()
    {
        // size 8 = 헤더 4 + payload 4, packetId 1024 = 0x0400,
        // roomCode 123456 = 0x0001E240 리틀엔디언.
        AssertBytes("08 00 00 04 40 E2 01 00",
            new RoomFindByCodeRequest(123456u), 9u);
    }

    [Test]
    public void Golden_RoomFindByCodeResponse()
    {
        // size 14 = 헤더 4 + payload 10(result 2 + roomIdentifier 8), packetId 1025 = 0x0401.
        AssertBytes("0E 00 01 04 00 00 2A 00 00 00 00 00 00 00",
            new RoomFindByCodeResponse(PacketResultCode.Success, 42UL), 9u);
    }

    [Test]
    public void Golden_RoomFindByCodeResponse_없는_코드()
    {
        // 코드에 해당하는 방이 없으면 RoomNotFound(10)과 InvalidRoomId(0)이다.
        AssertBytes("0E 00 01 04 0A 00 00 00 00 00 00 00 00 00",
            new RoomFindByCodeResponse(PacketResultCode.RoomNotFound, 0UL), 9u);
    }

    [Test]
    public void Golden_GameStartNotification()
    {
        AssertBytes("0E 00 FA 03 E8 03 00 00 78 56 34 12 03 00",
            new GameStartNotification(1000u, 0x12345678u, 3), 0u);
    }

    [Test]
    public void Golden_RoomListResponse_방2개()
    {
        List<RoomSummary> rooms = new List<RoomSummary>
        {
            new RoomSummary(1UL, RoomState.Waiting, 2, 4, 3, false, "AB", "호스트",
                123456u),
            new RoomSummary(2UL, RoomState.Playing, 4, 4, 5, true, "가", "H",
                987654u),
        };

        // 방 코드는 roomIdentifier 바로 뒤 4바이트다 (PACKET_SPEC.md §1003).
        // 123456 = 0x0001E240 → 40 E2 01 00 / 987654 = 0x000F1206 → 06 12 0F 00
        AssertBytes(
            "3D 00 EB 03 00 00 02 00 " +
            "01 00 00 00 00 00 00 00 40 E2 01 00 00 02 04 03 " +
            "00 02 41 42 09 ED 98 B8 EC 8A A4 ED 8A B8 " +
            "02 00 00 00 00 00 00 00 06 12 0F 00 02 04 04 05 01 03 EA B0 80 01 48",
            new RoomListResponse(PacketResultCode.Success, rooms), 1u);
    }

    [Test]
    public void RoomListResponse_방장닉네임을_왕복한다()
    {
        RoomListResponse original = new RoomListResponse(
            PacketResultCode.Success,
            new List<RoomSummary>
            {
                new RoomSummary(7UL, RoomState.Waiting, 1, 6, 5, true,
                    "비밀방", "방장닉네임")
            });

        byte[] payload = _registry.Serialize(original);
        RoomListResponse restored =
            (RoomListResponse)_registry.Deserialize(PacketId.RoomListResponse, payload);

        Assert.AreEqual(1, restored.Rooms.Count);
        Assert.AreEqual("방장닉네임", restored.Rooms[0].HostNickname);
    }

    [Test]
    public void Golden_RoomJoinResponse_성공_참가자2명()
    {
        List<PlayerSummary> players = new List<PlayerSummary>
        {
            new PlayerSummary(42UL, 1, true, 7u, "가"),
            new PlayerSummary(43UL, 2, false, 0u, "B"),
        };

        AssertBytes(
            "42 00 ED 03 00 00 01 00 00 00 00 00 00 00 2A 00 00 00 00 00 " +
            "00 00 04 02 00 03 00 02 41 42 2A 00 00 00 00 00 00 00 01 00 01 07 00 00 00 03 " +
            "EA B0 80 2B 00 00 00 00 00 00 00 02 00 00 00 00 00 00 01 42",
            new RoomJoinResponse(PacketResultCode.Success, 1UL, 42UL, 4, 2,
                RoomState.Waiting, 3, false, "AB", players), 4u);
    }

    [Test]
    public void Golden_RoomJoinResponse_실패는_고정부만_온다()
    {
        // PACKET_SPEC.md §1.6 — 실패 응답은 가변 payload를 붙이지 않고 길이 필드를 0으로 둔다.
        AssertBytes(
            "1C 00 ED 03 0B 00 01 00 00 00 00 00 00 00 00 00 00 00 00 00 " +
            "00 00 04 00 00 00 00 00",
            new RoomJoinResponse(PacketResultCode.RoomFull, 1UL, 0UL, 4, 0,
                RoomState.Waiting, 0, false, string.Empty, Array.Empty<PlayerSummary>()), 5u);
    }

    [Test]
    public void Golden_RoomJoinNotification()
    {
        AssertBytes(
            "15 00 EE 03 2B 00 00 00 00 00 00 00 02 00 00 00 00 00 00 01 42",
            new RoomJoinNotification(43UL, 2, false, 0u, "B"), 0u);
    }

    // ------------------------------------------------------------- 문자열

    [Test]
    public void 문자열_길이는_글자수가_아니라_UTF8_바이트수다()
    {
        byte[] frame = Frame(new LoginRequest("슥캐칭"), 1u);

        // 3글자지만 UTF-8로는 9바이트다.
        Assert.AreEqual(9, frame[PacketHeader.Size], "길이 필드가 글자 수로 기록되었다.");
        Assert.AreEqual(PacketHeader.Size + 1 + 9, frame.Length);
    }

    [Test]
    public void 빈_문자열은_길이0이고_본문이_없다()
    {
        byte[] frame = Frame(new RoomJoinRequest(1UL, string.Empty), 1u);

        Assert.AreEqual(PacketHeader.Size + 8 + 1, frame.Length);
        Assert.AreEqual(0, frame[PacketHeader.Size + 8]);
    }

    [Test]
    public void 닉네임이_최대_바이트를_넘으면_인코딩이_거부된다()
    {
        // 한글 21자 = 63 bytes > 60
        string tooLong = new string('가', 21);
        Assert.Throws<ArgumentException>(
            () => _registry.Serialize(new LoginRequest(tooLong)));
    }

    // ------------------------------------------------------ 스트림 프레이밍

    [Test]
    public void 한바이트씩_도착해도_한_패킷으로_복원된다()
    {
        byte[] frame = Frame(new LoginRequest("슥캐칭"), 7u);
        PacketDecoder decoder = new PacketDecoder(NetworkLimits.Default);

        for (int i = 0; i < frame.Length - 1; i++)
        {
            decoder.Append(new ReadOnlySpan<byte>(frame, i, 1));
            Assert.IsFalse(decoder.TryRead(out _), $"{i + 1}바이트만 받고 패킷을 만들었다.");
        }

        decoder.Append(new ReadOnlySpan<byte>(frame, frame.Length - 1, 1));
        Assert.IsTrue(decoder.TryRead(out PacketEnvelope packet));
        Assert.AreEqual(PacketId.LoginRequest, packet.PacketId);
        Assert.AreEqual(0u, packet.Sequence);

        LoginRequest decoded = (LoginRequest)_registry.Deserialize(packet.PacketId, packet.Payload);
        Assert.AreEqual("슥캐칭", decoded.Nickname);
    }

    [Test]
    public void 여러_패킷이_한번에_도착해도_순서대로_분리된다()
    {
        byte[] first = Frame(new RoomListRequest(), 1u);
        byte[] second = Frame(new GameReadyRequest(true), 2u);
        byte[] third = Frame(new LoginRequest("가"), 3u);

        byte[] merged = new byte[first.Length + second.Length + third.Length];
        Buffer.BlockCopy(first, 0, merged, 0, first.Length);
        Buffer.BlockCopy(second, 0, merged, first.Length, second.Length);
        Buffer.BlockCopy(third, 0, merged, first.Length + second.Length, third.Length);

        PacketDecoder decoder = new PacketDecoder(NetworkLimits.Default);
        decoder.Append(merged);

        Assert.IsTrue(decoder.TryRead(out PacketEnvelope a));
        Assert.IsTrue(decoder.TryRead(out PacketEnvelope b));
        Assert.IsTrue(decoder.TryRead(out PacketEnvelope c));
        Assert.IsFalse(decoder.TryRead(out _));

        Assert.AreEqual(PacketId.RoomListRequest, a.PacketId);
        Assert.AreEqual(PacketId.GameReadyRequest, b.PacketId);
        Assert.AreEqual(PacketId.LoginRequest, c.PacketId);
        Assert.AreEqual(0u, c.Sequence);
    }

    [Test]
    public void size가_헤더보다_작으면_프로토콜_오류다()
    {
        byte[] broken = { 0x03, 0x00, 0xEA, 0x03, 0x01, 0x00, 0x00, 0x00 };
        PacketDecoder decoder = new PacketDecoder(NetworkLimits.Default);
        decoder.Append(broken);

        Assert.Throws<ProtocolViolationException>(() => decoder.TryRead(out _));
    }

    [Test]
    public void 등록되지_않은_패킷번호는_연결을_끊지_않는다()
    {
        // 서버가 새 패킷을 먼저 추가해도 클라이언트 세션이 죽으면 안 된다(PACKET_SPEC.md §1.5).
        Assert.IsFalse(_registry.IsRegistered((PacketId)9999));
    }

    [Test]
    public void 기본_registry의_TCP_계약은_UDP에서_허용되지_않는다()
    {
        Assert.IsTrue(_registry.IsAllowed(typeof(LoginRequest), NetworkMessageTransport.Tcp));
        Assert.IsTrue(_registry.IsAllowed(PacketId.RoomJoinNotification, NetworkMessageTransport.Tcp));
        Assert.IsFalse(_registry.IsAllowed(typeof(LoginRequest), NetworkMessageTransport.Udp));
        Assert.IsFalse(_registry.IsAllowed(PacketId.RoomJoinNotification, NetworkMessageTransport.Udp));
    }

    [Test]
    public void 등록되지_않은_타입과_ID는_어느_transport에도_허용되지_않는다()
    {
        Assert.IsFalse(_registry.IsAllowed(typeof(PacketGoldenTests), NetworkMessageTransport.Tcp));
        Assert.IsFalse(_registry.IsAllowed((PacketId)9999, NetworkMessageTransport.Udp));
    }

    // ------------------------------------------------------------ 왕복 전수

    [Test]
    public void 등록된_모든_패킷이_왕복한다()
    {
        INetworkMessage[] messages =
        {
            new HeartbeatRequest(),
            new HeartbeatResponse(),
            new LoginRequest("가나다"),
            new LoginResponse(PacketResultCode.Success, 1UL),
            new RoomListRequest(),
            new RoomListResponse(PacketResultCode.Success,
                new List<RoomSummary> { new RoomSummary(1UL, RoomState.Waiting, 1, 4, 0, false, "방", "나") }),
            new RoomCreateRequest(4, 0, false, "방", string.Empty),
            new RoomCreateResponse(PacketResultCode.Success, 1UL, 1),
            new RoomJoinRequest(1UL, "pw1"),
            new RoomJoinResponse(PacketResultCode.Success, 1UL, 1UL, 4, 1,
                RoomState.Waiting, 0, false, "방",
                new List<PlayerSummary> { new PlayerSummary(1UL, 1, false, 0u, "나") }),
            new RoomJoinNotification(2UL, 2, false, 0u, "나"),
            new RoomLeaveRequest(),
            new RoomLeaveResponse(PacketResultCode.Success),
            new RoomLeaveNotification(2UL, LeaveReasonCode.SelfLeave),
            new RoomDeletedNotification(1UL, LeaveReasonCode.RoomClosed),
            new GameReadyRequest(true),
            new GameReadyResponse(PacketResultCode.Success, true),
            new GameReadyNotification(2UL, true),
            new PlayerKickRequest(2UL),
            new PlayerKickResponse(PacketResultCode.Success, 2UL),
            new PlayerKickNotification(2UL, 1UL, LeaveReasonCode.Kicked),
            new GameStartRequest(),
            new GameStartResponse(PacketResultCode.Success),
            new GameStartNotification(1u, 2u, 3),
            new PlayerSkinChangeRequest(1u),
            new PlayerSkinChangeResponse(PacketResultCode.Success, 1u),
            new PlayerSkinChangeNotification(2UL, 1u),
            new HostChangedNotification(2UL),
        };

        foreach (INetworkMessage message in messages)
        {
            PacketId id = _registry.GetId(message.GetType());
            byte[] frame = _encoder.Encode(
                new PacketEnvelope(id, _registry.Serialize(message), 1u));

            PacketDecoder decoder = new PacketDecoder(NetworkLimits.Default);
            decoder.Append(frame);

            Assert.IsTrue(decoder.TryRead(out PacketEnvelope envelope), message.GetType().Name);
            Assert.AreEqual(frame.Length, ReadUInt16(frame, 0), message.GetType().Name + ": size 불일치");

            INetworkMessage restored = _registry.Deserialize(envelope.PacketId, envelope.Payload);
            Assert.AreEqual(message.GetType(), restored.GetType());
        }
    }

    // ------------------------------------------------------------------ 도구

    private byte[] Frame(INetworkMessage message, uint sequence)
    {
        PacketId id = _registry.GetId(message.GetType());
        return _encoder.Encode(new PacketEnvelope(id, _registry.Serialize(message), sequence));
    }

    private void AssertBytes(string expectedHex, INetworkMessage message, uint sequence)
    {
        byte[] expected = ParseHex(expectedHex);
        byte[] actual = Frame(message, sequence);

        Assert.AreEqual(ToHex(expected), ToHex(actual),
            message.GetType().Name + " 의 바이트가 PACKET_SPEC.md §6과 다르다.");
    }

    private static byte[] ParseHex(string hex)
    {
        string[] tokens = hex.Split(new[] { ' ', '\n', '\r', '\t' },
            StringSplitOptions.RemoveEmptyEntries);
        byte[] bytes = new byte[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
        {
            bytes[i] = Convert.ToByte(tokens[i], 16);
        }

        return bytes;
    }

    private static string ToHex(byte[] bytes)
    {
        string[] parts = new string[bytes.Length];
        for (int i = 0; i < bytes.Length; i++)
        {
            parts[i] = bytes[i].ToString("X2");
        }

        return string.Join(" ", parts);
    }

    private static ushort ReadUInt16(byte[] bytes, int offset) =>
        (ushort)(bytes[offset] | (bytes[offset + 1] << 8));

    private static uint ReadUInt32(byte[] bytes, int offset) =>
        (uint)(bytes[offset]
            | (bytes[offset + 1] << 8)
            | (bytes[offset + 2] << 16)
            | (bytes[offset + 3] << 24));
}
