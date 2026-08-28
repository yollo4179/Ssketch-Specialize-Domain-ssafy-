using System;
using System.Collections.Generic;

public interface IMessageRegistry
{
    PacketId GetId<TMessage>() where TMessage : INetworkMessage;
    PacketId GetId(Type type);
    byte[] Serialize(INetworkMessage message);
    INetworkMessage Deserialize(PacketId id, ReadOnlySpan<byte> payload);

    /// <summary>
    /// 등록되지 않은 패킷 번호를 만나면 예외 대신 <c>false</c>를 돌려줍니다.
    /// 서버가 새 패킷을 추가했을 때 클라이언트 세션이 끊기지 않게 하기 위한 것입니다.
    /// </summary>
    bool IsRegistered(PacketId id);
}

public sealed class MessageRegistry : IMessageRegistry
{
    private readonly Dictionary<Type, PacketId> _idsByType = new();
    private readonly Dictionary<Type, Func<INetworkMessage, byte[]>> _encodersByType = new();
    private readonly Dictionary<PacketId, Func<ReadOnlyMemory<byte>, INetworkMessage>> _decodersById = new();

    public MessageRegistry Register<TMessage>(PacketId id, IPayloadCodec<TMessage> codec)
        where TMessage : class, INetworkMessage
    {
        if (codec == null) throw new ArgumentNullException(nameof(codec));
        Type type = typeof(TMessage);
        if (_idsByType.ContainsKey(type)) throw new InvalidOperationException($"Message type already registered: {type.Name}");
        if (_decodersById.ContainsKey(id)) throw new InvalidOperationException($"Packet id already registered: {id}");
        _idsByType.Add(type, id);
        _encodersByType.Add(type, message => codec.Encode((TMessage)message));
        _decodersById.Add(id, payload => codec.Decode(payload));
        return this;
    }

    public PacketId GetId<TMessage>() where TMessage : INetworkMessage => GetId(typeof(TMessage));
    public PacketId GetId(Type type) => _idsByType.TryGetValue(type, out PacketId id)
        ? id : throw new InvalidOperationException($"Unregistered message type: {type.Name}");

    public bool IsRegistered(PacketId id) => _decodersById.ContainsKey(id);

    public byte[] Serialize(INetworkMessage message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        Type type = message.GetType();
        if (!_encodersByType.TryGetValue(type, out Func<INetworkMessage, byte[]> encode))
            throw new InvalidOperationException($"Unregistered message type: {type.Name}");
        return encode(message);
    }

    public INetworkMessage Deserialize(PacketId id, ReadOnlySpan<byte> payload)
    {
        if (!_decodersById.TryGetValue(id, out Func<ReadOnlyMemory<byte>, INetworkMessage> decode))
            throw new ProtocolViolationException($"Unregistered packet id: {id}");
        return decode(payload.ToArray());
    }

    /// <summary>
    /// 서버 <c>PacketIdentifier.h</c>에 정의된 패킷 전체를 등록합니다.
    /// C2S는 인코딩, S2C·Broad는 디코딩 경로로 쓰이지만 코덱은 양방향을 모두 구현하므로
    /// 바이트 고정 벡터로 왕복 검증할 수 있습니다.
    /// </summary>
    public static MessageRegistry CreateDefault() => new MessageRegistry()
        // 서버 계약에 없는 임시 에코 테스트 패킷입니다. Login/Room 흐름이 붙으면 제거합니다.
        .Register(PacketId.LegacyExamplePayload, new ExamplePayloadCodec())

        // C2S
        .Register(PacketId.LoginRequest, new LoginRequestCodec())
        .Register(PacketId.RoomListRequest, new RoomListRequestCodec())
        .Register(PacketId.RoomCreateRequest, new RoomCreateRequestCodec())
        .Register(PacketId.RoomJoinRequest, new RoomJoinRequestCodec())
        .Register(PacketId.RoomLeaveRequest, new RoomLeaveRequestCodec())
        .Register(PacketId.GameReadyRequest, new GameReadyRequestCodec())
        .Register(PacketId.PlayerKickRequest, new PlayerKickRequestCodec())
        .Register(PacketId.GameStartRequest, new GameStartRequestCodec())
        .Register(PacketId.PlayerSkinChangeRequest, new PlayerSkinChangeRequestCodec())

        // S2C
        .Register(PacketId.LoginResponse, new LoginResponseCodec())
        .Register(PacketId.RoomListResponse, new RoomListResponseCodec())
        .Register(PacketId.RoomCreateResponse, new RoomCreateResponseCodec())
        .Register(PacketId.RoomJoinResponse, new RoomJoinResponseCodec())
        .Register(PacketId.RoomLeaveResponse, new RoomLeaveResponseCodec())
        .Register(PacketId.GameReadyResponse, new GameReadyResponseCodec())
        .Register(PacketId.PlayerKickResponse, new PlayerKickResponseCodec())
        .Register(PacketId.GameStartResponse, new GameStartResponseCodec())
        .Register(PacketId.PlayerSkinChangeResponse, new PlayerSkinChangeResponseCodec())

        // Broad
        .Register(PacketId.RoomJoinNotification, new RoomJoinNotificationCodec())
        .Register(PacketId.RoomLeaveNotification, new RoomLeaveNotificationCodec())
        .Register(PacketId.RoomDeletedNotification, new RoomDeletedNotificationCodec())
        .Register(PacketId.GameReadyNotification, new GameReadyNotificationCodec())
        .Register(PacketId.PlayerKickNotification, new PlayerKickNotificationCodec())
        .Register(PacketId.GameStartNotification, new GameStartNotificationCodec())
        .Register(PacketId.HostChangedNotification, new HostChangedNotificationCodec())
        .Register(PacketId.PlayerSkinChangeNotification, new PlayerSkinChangeNotificationCodec());
}

public interface IMessageSerializer
{
    byte[] Serialize<TMessage>(TMessage message) where TMessage : INetworkMessage;
    INetworkMessage Deserialize(PacketId id, ReadOnlySpan<byte> payload);
}

public sealed class BinaryMessageSerializer : IMessageSerializer
{
    private readonly IMessageRegistry _registry;

    public BinaryMessageSerializer(IMessageRegistry registry) =>
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));

    public byte[] Serialize<TMessage>(TMessage message) where TMessage : INetworkMessage
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        try { return _registry.Serialize(message); }
        catch (NetworkException) { throw; }
        catch (Exception exception)
        {
            throw new NetworkException(new NetworkError(NetworkErrorKind.SerializationFailure,
                $"Failed to serialize {message.GetType().Name}.", exception));
        }
    }

    public INetworkMessage Deserialize(PacketId id, ReadOnlySpan<byte> payload)
    {
        try { return _registry.Deserialize(id, payload); }
        catch (NetworkException) { throw; }
        catch (Exception exception)
        {
            throw new NetworkException(new NetworkError(NetworkErrorKind.SerializationFailure,
                $"Failed to deserialize {id}.", exception));
        }
    }
}
