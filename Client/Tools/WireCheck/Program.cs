using System;
using System.Collections.Generic;

// 서버 RoomPacket.h / LoginPacket.h의 static_assert 크기와
// 클라이언트 코덱이 실제로 만들어내는 프레임 크기가 일치하는지 검증한다.
// 가변 문자열은 빈 값으로 두어 고정 Prefix 크기만 남긴다.
internal static class Program
{
    private static int _failures;
    private static readonly MessageRegistry Registry = MessageRegistry.CreateDefault();
    private static readonly PacketEncoder Encoder = new PacketEncoder();

    private static int Main()
    {
        // ---- 고정 크기 패킷 (서버 static_assert 값과 그대로 비교)
        Frame("LoginRequest(empty)", new LoginRequest(string.Empty), 5);
        Frame("LoginResponse", new LoginResponse(PacketResultCode.Success, 7UL), 14);
        Frame("HeartbeatRequest", new HeartbeatRequest(), 4);
        Frame("HeartbeatResponse", new HeartbeatResponse(), 4);
        Frame("RoomListRequest", new RoomListRequest(), 4);
        Frame("RoomListResponse(0 rooms)", new RoomListResponse(PacketResultCode.Success, new List<RoomSummary>()), 8);
        Frame("RoomCreateRequest(empty)", new RoomCreateRequest(6, 0, false, string.Empty, string.Empty), 9);
        Frame("RoomCreateResponse", new RoomCreateResponse(PacketResultCode.Success, 3UL, 1), 16);
        Frame("RoomJoinRequest(empty pw)", new RoomJoinRequest(3UL, string.Empty), 13);
        Frame("RoomJoinResponse(0 players)", new RoomJoinResponse(PacketResultCode.Success, 3UL, 7UL, 6, 0,
            RoomState.Waiting, 0, false, string.Empty, new List<PlayerSummary>()), 28);
        Frame("RoomJoinNotification(empty nick)",
            new RoomJoinNotification(7UL, 1, false, 0u, string.Empty), 20);
        Frame("RoomLeaveRequest", new RoomLeaveRequest(), 4);
        Frame("RoomLeaveResponse", new RoomLeaveResponse(PacketResultCode.Success), 6);
        Frame("RoomLeaveNotification", new RoomLeaveNotification(7UL, LeaveReasonCode.SelfLeave), 14);
        Frame("RoomDeletedNotification", new RoomDeletedNotification(3UL, LeaveReasonCode.RoomClosed), 14);
        Frame("GameReadyRequest", new GameReadyRequest(true), 5);
        Frame("GameReadyResponse", new GameReadyResponse(PacketResultCode.Success, true), 7);
        Frame("GameReadyNotification", new GameReadyNotification(7UL, true), 13);
        Frame("PlayerKickRequest", new PlayerKickRequest(9UL), 12);
        Frame("PlayerKickResponse", new PlayerKickResponse(PacketResultCode.Success, 9UL), 14);
        Frame("PlayerKickNotification", new PlayerKickNotification(9UL, 7UL, LeaveReasonCode.Kicked), 22);
        Frame("GameStartRequest", new GameStartRequest(), 4);
        Frame("GameStartResponse", new GameStartResponse(PacketResultCode.Success), 6);
        Frame("GameStartNotification", new GameStartNotification(1000u, 42u, 2), 14);
        Frame("PlayerSkinChangeRequest", new PlayerSkinChangeRequest(5u), 8);
        Frame("PlayerSkinChangeResponse", new PlayerSkinChangeResponse(PacketResultCode.Success, 5u), 10);
        Frame("PlayerSkinChangeNotification", new PlayerSkinChangeNotification(7UL, 5u), 16);
        Frame("HostChangedNotification", new HostChangedNotification(7UL), 12);

        // ---- 인라인 엔트리 크기
        // RoomList 항목에는 RoomSummaryPrefix(14) 뒤에 방 제목과
        // HostNicknameByteLength(1)가 항상 붙는다. 두 문자열이 비어도 길이 1 byte는 남는다.
        Frame("RoomListResponse(1 room, empty title)",
            new RoomListResponse(PacketResultCode.Success, new List<RoomSummary>
                { new RoomSummary(1UL, RoomState.Waiting, 1, 6, 0, false, string.Empty) }), 8 + 14 + 1);
        Frame("RoomJoinResponse(1 player, empty nick)",
            new RoomJoinResponse(PacketResultCode.Success, 3UL, 7UL, 6, 1, RoomState.Waiting, 0, false,
                string.Empty,
                new List<PlayerSummary> { new PlayerSummary(7UL, 1, false, 0u, string.Empty) }),
            28 + 16);

        // ---- 헤더가 Little Endian인지 바이트로 직접 확인
        //      RoomListRequest(1002 = 0x03EA) -> 04 00 EA 03
        byte[] header = Encoder.Encode(new PacketEnvelope(PacketId.RoomListRequest, Array.Empty<byte>(), 1u));
        Expect("header little-endian", Hex(header), "04-00-EA-03");
        byte[] heartbeatRequest = Encoder.Encode(new PacketEnvelope(
            PacketId.HeartbeatRequest, Registry.Serialize(new HeartbeatRequest()), 0u));
        byte[] heartbeatResponse = Encoder.Encode(new PacketEnvelope(
            PacketId.HeartbeatResponse, Registry.Serialize(new HeartbeatResponse()), 0u));
        Expect("heartbeat request golden", Hex(heartbeatRequest), "04-00-86-03");
        Expect("heartbeat response golden", Hex(heartbeatResponse), "04-00-87-03");

        // ---- 한글 왕복 (방 제목 20자 = UTF-8 60바이트 상한)
        string koreanTitle = new string('가', 20);
        RoomCreateRequest korean = new RoomCreateRequest(6, 0, true, koreanTitle, "pw12");
        byte[] koreanFrame = Encoder.Encode(new PacketEnvelope(
            PacketId.RoomCreateRequest, Registry.Serialize(korean), 1u));
        Expect("korean room title frame size", koreanFrame.Length.ToString(), (9 + 60 + 4).ToString());

        RoomCreateRequest koreanBack = (RoomCreateRequest)RoundTrip(PacketId.RoomCreateRequest, korean);
        Expect("korean title round-trip", koreanBack.RoomTitle, koreanTitle);
        Expect("korean password round-trip", koreanBack.Password, "pw12");
        Expect("korean isPrivate round-trip", koreanBack.IsPrivateRoom.ToString(), "True");

        // ---- 값 왕복 (필드 순서가 어긋나면 여기서 깨진다)
        RoomJoinResponse join = (RoomJoinResponse)RoundTrip(PacketId.RoomJoinResponse,
            new RoomJoinResponse(PacketResultCode.Success, 0x1122334455667788UL, 0x99UL, 6, 2,
                RoomState.Playing, 3, true, "Lobby A", new List<PlayerSummary>
                {
                    new PlayerSummary(0xAAUL, 1, true, 11u, "가나다"),
                    new PlayerSummary(0xBBUL, 2, false, 22u, "Bob")
                }));
        Expect("join.RoomIdentifier", join.RoomIdentifier.ToString("X"), "1122334455667788");
        Expect("join.State", join.State.ToString(), "Playing");
        Expect("join.GameModeIdentifier", join.GameModeIdentifier.ToString(), "3");
        Expect("join.IsPrivateRoom", join.IsPrivateRoom.ToString(), "True");
        Expect("join.RoomTitle", join.RoomTitle, "Lobby A");
        Expect("join.Players[0].Nickname", join.Players[0].Nickname, "가나다");
        Expect("join.Players[0].SkinIdentifier", join.Players[0].SkinIdentifier.ToString(), "11");
        Expect("join.Players[1].IsReady", join.Players[1].IsReady.ToString(), "False");

        // ---- 스트림 분할 수신에서도 프레이밍이 유지되는지 (TCP는 경계를 보장하지 않는다)
        PacketDecoder decoder = new PacketDecoder();
        byte[] a = Encoder.Encode(new PacketEnvelope(PacketId.GameStartRequest, Array.Empty<byte>(), 5u));
        byte[] b = Encoder.Encode(new PacketEnvelope(PacketId.RoomLeaveRequest, Array.Empty<byte>(), 6u));
        byte[] stream = new byte[a.Length + b.Length];
        Buffer.BlockCopy(a, 0, stream, 0, a.Length);
        Buffer.BlockCopy(b, 0, stream, a.Length, b.Length);
        decoder.Append(stream.AsSpan(0, 3));                      // 헤더 도중에 끊김
        Expect("partial header yields nothing", decoder.TryRead(out _).ToString(), "False");
        decoder.Append(stream.AsSpan(3, stream.Length - 3));
        decoder.TryRead(out PacketEnvelope first);
        decoder.TryRead(out PacketEnvelope second);
        Expect("split stream packet 1", first.PacketId + "/" + first.Sequence, "GameStartRequest/0");
        Expect("split stream packet 2", second.PacketId + "/" + second.Sequence, "RoomLeaveRequest/0");
        Expect("stream drained", decoder.TryRead(out _).ToString(), "False");

        // ---- 상한 초과는 잘라내지 않고 거부해야 한다 (한글 경계가 깨지면 서버가 InvalidPacket)
        try
        {
            Registry.Serialize(new RoomCreateRequest(6, 0, false, new string('가', 21), string.Empty));
            Fail("oversized title", "no exception", "ArgumentException");
        }
        catch (Exception exception) when (exception is ArgumentException || exception.InnerException is ArgumentException)
        {
            Pass("oversized title rejected");
        }

        Console.WriteLine();
        try { DrawingChecks.Run().GetAwaiter().GetResult(); }
        catch (Exception error) { Console.WriteLine(error); _failures++; }
        Console.WriteLine(_failures == 0 ? "ALL CHECKS PASSED" : $"{_failures} CHECK(S) FAILED");
        return _failures == 0 ? 0 : 1;
    }

    private static INetworkMessage RoundTrip(PacketId id, INetworkMessage message)
    {
        byte[] frame = Encoder.Encode(new PacketEnvelope(id, Registry.Serialize(message), 1u));
        PacketDecoder decoder = new PacketDecoder();
        decoder.Append(frame);
        decoder.TryRead(out PacketEnvelope envelope);
        return Registry.Deserialize(envelope.PacketId, envelope.Payload);
    }

    private static void Frame(string name, INetworkMessage message, int expectedTotalBytes)
    {
        try
        {
            PacketId id = Registry.GetId(message.GetType());
            byte[] frame = Encoder.Encode(new PacketEnvelope(id, Registry.Serialize(message), 1u));
            Expect(name, frame.Length.ToString(), expectedTotalBytes.ToString());
        }
        catch (Exception exception)
        {
            Fail(name, exception.GetType().Name + ": " + exception.Message, expectedTotalBytes + " bytes");
        }
    }

    private static string Hex(byte[] bytes) => BitConverter.ToString(bytes);

    private static void Expect(string name, string actual, string expected)
    {
        if (actual == expected) Pass(name);
        else Fail(name, actual, expected);
    }

    private static void Pass(string name) => Console.WriteLine($"  ok   {name}");

    private static void Fail(string name, string actual, string expected)
    {
        _failures++;
        Console.WriteLine($"  FAIL {name}: got {actual}, expected {expected}");
    }
}
