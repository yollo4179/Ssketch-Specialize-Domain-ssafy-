using System;
using System.Collections.Generic;

/*
 * 서버 Packets/Login/LoginPacket.h, Packets/Room/RoomPacket.h와 1:1 대응하는 본문 코덱입니다.
 *
 * 각 코덱이 다루는 것은 헤더 8바이트를 제외한 본문이므로,
 * 서버 static_assert의 구조체 크기에서 8을 뺀 값이 고정부 크기가 됩니다.
 * 예) S2CRoomJoinResponsePrefix == 32  ->  고정부 24 bytes + 제목 + 참가자 목록
 *
 * 모든 정수는 Little Endian입니다 (CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md 1절).
 */

// ---------------------------------------------------------------- C2S

public sealed class LoginRequestCodec : IPayloadCodec<LoginRequest>
{
    public byte[] Encode(LoginRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter();
        writer.WriteUtf8WithLength(message.Nickname,
            LobbyProtocolLimits.MaximumNicknameBytes, nameof(message.Nickname));
        return writer.ToArray();
    }

    public LoginRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        string nickname = reader.ReadUtf8WithLength();
        reader.EnsureFullyConsumed(nameof(LoginRequest));
        return new LoginRequest(nickname);
    }
}

public sealed class RoomListRequestCodec : IPayloadCodec<RoomListRequest>
{
    public byte[] Encode(RoomListRequest message) => Array.Empty<byte>();

    public RoomListRequest Decode(ReadOnlyMemory<byte> payload)
    {
        new PacketReader(payload.Span).EnsureFullyConsumed(nameof(RoomListRequest));
        return new RoomListRequest();
    }
}

public sealed class RoomCreateRequestCodec : IPayloadCodec<RoomCreateRequest>
{
    public byte[] Encode(RoomCreateRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));

        // 길이 필드 2개가 문자열 본문보다 앞에 모여 있는 구조라 먼저 인코딩해 둔다.
        byte[] title = PacketWriter.Utf8Bytes(message.RoomTitle,
            LobbyProtocolLimits.MaximumRoomTitleBytes, nameof(message.RoomTitle));
        byte[] password = PacketWriter.Utf8Bytes(message.Password,
            LobbyProtocolLimits.MaximumPasswordBytes, nameof(message.Password));

        PacketWriter writer = new PacketWriter();
        writer.WriteUInt8(message.MaximumPlayers);
        writer.WriteUInt8(message.MaxDay);
        writer.WriteBoolean(message.IsPrivateRoom);
        writer.WriteUInt8((byte)title.Length);
        writer.WriteUInt8((byte)password.Length);
        writer.WriteUInt8(message.IsAiEvaluatorEnabled ? RoomCreateOptions.AiEvaluator : (byte)0);
        writer.WriteRaw(title);
        writer.WriteRaw(password);
        return writer.ToArray();
    }

    public RoomCreateRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        byte maximumPlayers = reader.ReadUInt8();
        byte maxDay = reader.ReadUInt8();
        bool isPrivate = reader.ReadBoolean();
        int titleLength = reader.ReadUInt8();
        int passwordLength = reader.ReadUInt8();
        byte options = reader.ReadUInt8();
        if ((options & ~RoomCreateOptions.KnownBits) != 0)
            throw new ProtocolViolationException($"RoomCreateRequest has unknown option bits: 0x{options:X2}");
        string title = reader.ReadUtf8(titleLength);
        string password = reader.ReadUtf8(passwordLength);
        reader.EnsureFullyConsumed(nameof(RoomCreateRequest));
        return new RoomCreateRequest(maximumPlayers, maxDay, isPrivate, title, password,
            (options & RoomCreateOptions.AiEvaluator) != 0);
    }
}

public sealed class RoomJoinRequestCodec : IPayloadCodec<RoomJoinRequest>
{
    public byte[] Encode(RoomJoinRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter();
        writer.WriteUInt64(message.RoomIdentifier);
        writer.WriteUtf8WithLength(message.Password,
            LobbyProtocolLimits.MaximumPasswordBytes, nameof(message.Password));
        return writer.ToArray();
    }

    public RoomJoinRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong roomIdentifier = reader.ReadUInt64();
        string password = reader.ReadUtf8WithLength();
        reader.EnsureFullyConsumed(nameof(RoomJoinRequest));
        return new RoomJoinRequest(roomIdentifier, password);
    }
}

public sealed class RoomLeaveRequestCodec : IPayloadCodec<RoomLeaveRequest>
{
    public byte[] Encode(RoomLeaveRequest message) => Array.Empty<byte>();

    public RoomLeaveRequest Decode(ReadOnlyMemory<byte> payload)
    {
        new PacketReader(payload.Span).EnsureFullyConsumed(nameof(RoomLeaveRequest));
        return new RoomLeaveRequest();
    }
}

public sealed class GameReadyRequestCodec : IPayloadCodec<GameReadyRequest>
{
    public byte[] Encode(GameReadyRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(1);
        writer.WriteBoolean(message.IsReady);
        return writer.ToArray();
    }

    public GameReadyRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        bool isReady = reader.ReadBoolean();
        reader.EnsureFullyConsumed(nameof(GameReadyRequest));
        return new GameReadyRequest(isReady);
    }
}

public sealed class PlayerKickRequestCodec : IPayloadCodec<PlayerKickRequest>
{
    public byte[] Encode(PlayerKickRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(8);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        return writer.ToArray();
    }

    public PlayerKickRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong target = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(PlayerKickRequest));
        return new PlayerKickRequest(target);
    }
}

public sealed class GameStartRequestCodec : IPayloadCodec<GameStartRequest>
{
    public byte[] Encode(GameStartRequest message) => Array.Empty<byte>();

    public GameStartRequest Decode(ReadOnlyMemory<byte> payload)
    {
        new PacketReader(payload.Span).EnsureFullyConsumed(nameof(GameStartRequest));
        return new GameStartRequest();
    }
}

public sealed class RoomFindByCodeRequestCodec : IPayloadCodec<RoomFindByCodeRequest>
{
    public byte[] Encode(RoomFindByCodeRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(4);
        writer.WriteUInt32(message.RoomCode);
        return writer.ToArray();
    }

    public RoomFindByCodeRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        uint roomCode = reader.ReadUInt32();
        reader.EnsureFullyConsumed(nameof(RoomFindByCodeRequest));
        return new RoomFindByCodeRequest(roomCode);
    }
}

public sealed class PlayerSkinChangeRequestCodec : IPayloadCodec<PlayerSkinChangeRequest>
{
    public byte[] Encode(PlayerSkinChangeRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(4);
        writer.WriteUInt32(message.SkinIdentifier);
        return writer.ToArray();
    }

    public PlayerSkinChangeRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        uint skin = reader.ReadUInt32();
        reader.EnsureFullyConsumed(nameof(PlayerSkinChangeRequest));
        return new PlayerSkinChangeRequest(skin);
    }
}

// ---------------------------------------------------------------- S2C

public sealed class LoginResponseCodec : IPayloadCodec<LoginResponse>
{
    public byte[] Encode(LoginResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(10);
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt64(message.PlayerIdentifier);
        return writer.ToArray();
    }

    public LoginResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        ulong playerIdentifier = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(LoginResponse));
        return new LoginResponse(result, playerIdentifier);
    }
}

public sealed class RoomListResponseCodec : IPayloadCodec<RoomListResponse>
{
    public byte[] Encode(RoomListResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        IReadOnlyList<RoomSummary> rooms = message.Rooms ?? Array.Empty<RoomSummary>();
        PacketWriter writer = new PacketWriter();
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt16((ushort)rooms.Count);
        for (int i = 0; i < rooms.Count; i++)
        {
            RoomSummary room = rooms[i];
            writer.WriteUInt64(room.RoomIdentifier);
            writer.WriteUInt32(room.RoomCode);
            writer.WriteUInt8((byte)room.State);
            writer.WriteUInt8(room.PlayerCount);
            writer.WriteUInt8(room.MaximumPlayers);
            writer.WriteUInt8(room.MaxDay);
            writer.WriteBoolean(room.IsPrivateRoom);
            writer.WriteUtf8WithLength(room.RoomTitle,
                LobbyProtocolLimits.MaximumRoomTitleBytes, nameof(room.RoomTitle));
            writer.WriteUtf8WithLength(room.HostNickname,
                LobbyProtocolLimits.MaximumNicknameBytes, nameof(room.HostNickname));
        }
        return writer.ToArray();
    }

    public RoomListResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        int roomCount = reader.ReadUInt16();
        List<RoomSummary> rooms = new List<RoomSummary>(roomCount);
        for (int i = 0; i < roomCount; i++)
        {
            ulong roomIdentifier = reader.ReadUInt64();
            uint roomCode = reader.ReadUInt32();
            RoomState state = reader.ReadRoomState();
            byte playerCount = reader.ReadUInt8();
            byte maximumPlayers = reader.ReadUInt8();
            byte maxDay = reader.ReadUInt8();
            bool isPrivate = reader.ReadBoolean();
            string title = reader.ReadUtf8WithLength();
            string hostNickname = reader.ReadUtf8WithLength();
            rooms.Add(new RoomSummary(roomIdentifier, state, playerCount,
                maximumPlayers, maxDay, isPrivate, title, hostNickname, roomCode));
        }
        reader.EnsureFullyConsumed(nameof(RoomListResponse));
        return new RoomListResponse(result, rooms);
    }
}

public sealed class RoomCreateResponseCodec : IPayloadCodec<RoomCreateResponse>
{
    public byte[] Encode(RoomCreateResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(16);
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt64(message.RoomIdentifier);
        writer.WriteUInt16(message.CreatorEntityIdentifier);
        writer.WriteUInt32(message.RoomCode);
        return writer.ToArray();
    }

    public RoomCreateResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        ulong roomIdentifier = reader.ReadUInt64();
        ushort creatorEntityIdentifier = reader.ReadUInt16();
        uint roomCode = reader.ReadUInt32();
        reader.EnsureFullyConsumed(nameof(RoomCreateResponse));
        return new RoomCreateResponse(
            result, roomIdentifier, creatorEntityIdentifier, roomCode);
    }
}

public sealed class RoomJoinResponseCodec : IPayloadCodec<RoomJoinResponse>
{
    public byte[] Encode(RoomJoinResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        IReadOnlyList<PlayerSummary> players = message.Players ?? Array.Empty<PlayerSummary>();
        byte[] title = PacketWriter.Utf8Bytes(message.RoomTitle,
            LobbyProtocolLimits.MaximumRoomTitleBytes, nameof(message.RoomTitle));

        PacketWriter writer = new PacketWriter();
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt64(message.RoomIdentifier);
        writer.WriteUInt64(message.HostPlayerIdentifier);
        writer.WriteUInt8(message.MaximumPlayers);
        writer.WriteUInt8(message.PlayerCount);
        writer.WriteUInt8((byte)message.State);
        writer.WriteUInt8(message.MaxDay);
        writer.WriteBoolean(message.IsPrivateRoom);
        writer.WriteUInt8((byte)title.Length);
        writer.WriteRaw(title);
        for (int i = 0; i < players.Count; i++)
        {
            PlayerSummary player = players[i];
            writer.WriteUInt64(player.PlayerIdentifier);
            writer.WriteUInt16(player.EntityIdentifier);
            writer.WriteBoolean(player.IsReady);
            writer.WriteUInt32(player.SkinIdentifier);
            writer.WriteUtf8WithLength(player.Nickname,
                LobbyProtocolLimits.MaximumNicknameBytes, nameof(player.Nickname));
        }
        return writer.ToArray();
    }

    public RoomJoinResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        ulong roomIdentifier = reader.ReadUInt64();
        ulong hostPlayerIdentifier = reader.ReadUInt64();
        byte maximumPlayers = reader.ReadUInt8();
        byte playerCount = reader.ReadUInt8();
        RoomState state = reader.ReadRoomState();
        byte maxDay = reader.ReadUInt8();
        bool isPrivate = reader.ReadBoolean();
        int titleLength = reader.ReadUInt8();

        // 실패 응답은 고정부만 오고 가변 payload가 붙지 않는다.
        if (result != PacketResultCode.Success)
        {
            reader.EnsureFullyConsumed(nameof(RoomJoinResponse));
            return new RoomJoinResponse(result, roomIdentifier, hostPlayerIdentifier,
                maximumPlayers, playerCount, state, maxDay, isPrivate,
                string.Empty, Array.Empty<PlayerSummary>());
        }

        string title = reader.ReadUtf8(titleLength);
        List<PlayerSummary> players = new List<PlayerSummary>(playerCount);
        for (int i = 0; i < playerCount; i++)
        {
            ulong playerIdentifier = reader.ReadUInt64();
            ushort entityIdentifier = reader.ReadUInt16();
            bool isReady = reader.ReadBoolean();
            uint skin = reader.ReadUInt32();
            string nickname = reader.ReadUtf8WithLength();
            players.Add(new PlayerSummary(
                playerIdentifier, entityIdentifier, isReady, skin, nickname));
        }
        reader.EnsureFullyConsumed(nameof(RoomJoinResponse));
        return new RoomJoinResponse(result, roomIdentifier, hostPlayerIdentifier,
            maximumPlayers, playerCount, state, maxDay, isPrivate, title, players);
    }
}

public sealed class RoomLeaveResponseCodec : IPayloadCodec<RoomLeaveResponse>
{
    public byte[] Encode(RoomLeaveResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(2);
        writer.WriteUInt16((ushort)message.Result);
        return writer.ToArray();
    }

    public RoomLeaveResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        reader.EnsureFullyConsumed(nameof(RoomLeaveResponse));
        return new RoomLeaveResponse(result);
    }
}

public sealed class GameReadyResponseCodec : IPayloadCodec<GameReadyResponse>
{
    public byte[] Encode(GameReadyResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(3);
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteBoolean(message.IsReady);
        return writer.ToArray();
    }

    public GameReadyResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        bool isReady = reader.ReadBoolean();
        reader.EnsureFullyConsumed(nameof(GameReadyResponse));
        return new GameReadyResponse(result, isReady);
    }
}

public sealed class PlayerKickResponseCodec : IPayloadCodec<PlayerKickResponse>
{
    public byte[] Encode(PlayerKickResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(10);
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        return writer.ToArray();
    }

    public PlayerKickResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        ulong target = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(PlayerKickResponse));
        return new PlayerKickResponse(result, target);
    }
}

public sealed class GameStartResponseCodec : IPayloadCodec<GameStartResponse>
{
    public byte[] Encode(GameStartResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(2);
        writer.WriteUInt16((ushort)message.Result);
        return writer.ToArray();
    }

    public GameStartResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        reader.EnsureFullyConsumed(nameof(GameStartResponse));
        return new GameStartResponse(result);
    }
}

public sealed class RoomFindByCodeResponseCodec : IPayloadCodec<RoomFindByCodeResponse>
{
    public byte[] Encode(RoomFindByCodeResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(10);
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt64(message.RoomIdentifier);
        return writer.ToArray();
    }

    public RoomFindByCodeResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        ulong roomIdentifier = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(RoomFindByCodeResponse));
        return new RoomFindByCodeResponse(result, roomIdentifier);
    }
}

public sealed class PlayerSkinChangeResponseCodec : IPayloadCodec<PlayerSkinChangeResponse>
{
    public byte[] Encode(PlayerSkinChangeResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(6);
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt32(message.SkinIdentifier);
        return writer.ToArray();
    }

    public PlayerSkinChangeResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        uint skin = reader.ReadUInt32();
        reader.EnsureFullyConsumed(nameof(PlayerSkinChangeResponse));
        return new PlayerSkinChangeResponse(result, skin);
    }
}

// ---------------------------------------------------------------- Broad

public sealed class RoomJoinNotificationCodec : IPayloadCodec<RoomJoinNotification>
{
    public byte[] Encode(RoomJoinNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter();
        writer.WriteUInt64(message.PlayerIdentifier);
        writer.WriteUInt16(message.EntityIdentifier);
        writer.WriteBoolean(message.IsReady);
        writer.WriteUInt32(message.SkinIdentifier);
        writer.WriteUtf8WithLength(message.Nickname,
            LobbyProtocolLimits.MaximumNicknameBytes, nameof(message.Nickname));
        return writer.ToArray();
    }

    public RoomJoinNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong playerIdentifier = reader.ReadUInt64();
        ushort entityIdentifier = reader.ReadUInt16();
        bool isReady = reader.ReadBoolean();
        uint skin = reader.ReadUInt32();
        string nickname = reader.ReadUtf8WithLength();
        reader.EnsureFullyConsumed(nameof(RoomJoinNotification));
        return new RoomJoinNotification(
            playerIdentifier, entityIdentifier, isReady, skin, nickname);
    }
}

public sealed class RoomLeaveNotificationCodec : IPayloadCodec<RoomLeaveNotification>
{
    public byte[] Encode(RoomLeaveNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(10);
        writer.WriteUInt64(message.PlayerIdentifier);
        writer.WriteUInt16((ushort)message.ReasonCode);
        return writer.ToArray();
    }

    public RoomLeaveNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong playerIdentifier = reader.ReadUInt64();
        LeaveReasonCode reason = reader.ReadLeaveReason();
        reader.EnsureFullyConsumed(nameof(RoomLeaveNotification));
        return new RoomLeaveNotification(playerIdentifier, reason);
    }
}

public sealed class RoomDeletedNotificationCodec : IPayloadCodec<RoomDeletedNotification>
{
    public byte[] Encode(RoomDeletedNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(10);
        writer.WriteUInt64(message.RoomIdentifier);
        writer.WriteUInt16((ushort)message.ReasonCode);
        return writer.ToArray();
    }

    public RoomDeletedNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong roomIdentifier = reader.ReadUInt64();
        LeaveReasonCode reason = reader.ReadLeaveReason();
        reader.EnsureFullyConsumed(nameof(RoomDeletedNotification));
        return new RoomDeletedNotification(roomIdentifier, reason);
    }
}

public sealed class GameReadyNotificationCodec : IPayloadCodec<GameReadyNotification>
{
    public byte[] Encode(GameReadyNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(9);
        writer.WriteUInt64(message.PlayerIdentifier);
        writer.WriteBoolean(message.IsReady);
        return writer.ToArray();
    }

    public GameReadyNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong playerIdentifier = reader.ReadUInt64();
        bool isReady = reader.ReadBoolean();
        reader.EnsureFullyConsumed(nameof(GameReadyNotification));
        return new GameReadyNotification(playerIdentifier, isReady);
    }
}

public sealed class PlayerKickNotificationCodec : IPayloadCodec<PlayerKickNotification>
{
    public byte[] Encode(PlayerKickNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(18);
        writer.WriteUInt64(message.TargetPlayerIdentifier);
        writer.WriteUInt64(message.HostPlayerIdentifier);
        writer.WriteUInt16((ushort)message.ReasonCode);
        return writer.ToArray();
    }

    public PlayerKickNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong target = reader.ReadUInt64();
        ulong host = reader.ReadUInt64();
        LeaveReasonCode reason = reader.ReadLeaveReason();
        reader.EnsureFullyConsumed(nameof(PlayerKickNotification));
        return new PlayerKickNotification(target, host, reason);
    }
}

public sealed class GameStartNotificationCodec : IPayloadCodec<GameStartNotification>
{
    public byte[] Encode(GameStartNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(10);
        writer.WriteUInt32(message.StartServerTick);
        writer.WriteUInt32(message.RandomSeed);
        writer.WriteUInt16(message.SceneIdentifier);
        return writer.ToArray();
    }

    public GameStartNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        uint tick = reader.ReadUInt32();
        uint seed = reader.ReadUInt32();
        ushort sceneIdentifier = reader.ReadUInt16();
        reader.EnsureFullyConsumed(nameof(GameStartNotification));
        return new GameStartNotification(tick, seed, sceneIdentifier);
    }
}

public sealed class HostChangedNotificationCodec : IPayloadCodec<HostChangedNotification>
{
    public byte[] Encode(HostChangedNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(8);
        writer.WriteUInt64(message.NewHostPlayerIdentifier);
        return writer.ToArray();
    }

    public HostChangedNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong newHost = reader.ReadUInt64();
        reader.EnsureFullyConsumed(nameof(HostChangedNotification));
        return new HostChangedNotification(newHost);
    }
}

public sealed class PlayerSkinChangeNotificationCodec : IPayloadCodec<PlayerSkinChangeNotification>
{
    public byte[] Encode(PlayerSkinChangeNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(12);
        writer.WriteUInt64(message.PlayerIdentifier);
        writer.WriteUInt32(message.SkinIdentifier);
        return writer.ToArray();
    }

    public PlayerSkinChangeNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong playerIdentifier = reader.ReadUInt64();
        uint skin = reader.ReadUInt32();
        reader.EnsureFullyConsumed(nameof(PlayerSkinChangeNotification));
        return new PlayerSkinChangeNotification(playerIdentifier, skin);
    }
}
