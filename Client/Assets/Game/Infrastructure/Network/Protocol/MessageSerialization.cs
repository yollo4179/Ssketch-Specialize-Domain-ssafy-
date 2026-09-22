using System;
using System.Collections.Generic;

[Flags]
public enum NetworkMessageTransport
{
    None = 0,
    Tcp = 1 << 0,
    Udp = 1 << 1,
    All = Tcp | Udp
}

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
    bool IsAllowed(Type type, NetworkMessageTransport transport);
    bool IsAllowed(PacketId id, NetworkMessageTransport transport);
}

public sealed class MessageRegistry : IMessageRegistry
{
    private readonly Dictionary<Type, PacketId> _idsByType = new();
    private readonly Dictionary<Type, Func<INetworkMessage, byte[]>> _encodersByType = new();
    private readonly Dictionary<PacketId, Func<ReadOnlyMemory<byte>, INetworkMessage>> _decodersById = new();
    private readonly Dictionary<Type, NetworkMessageTransport> _transportsByType = new();
    private readonly Dictionary<PacketId, NetworkMessageTransport> _transportsById = new();

    public MessageRegistry Register<TMessage>(PacketId id, IPayloadCodec<TMessage> codec,
        NetworkMessageTransport allowedTransports)
        where TMessage : class, INetworkMessage
    {
        if (codec == null) throw new ArgumentNullException(nameof(codec));
        if (allowedTransports == NetworkMessageTransport.None ||
            (allowedTransports & ~NetworkMessageTransport.All) != 0)
            throw new ArgumentOutOfRangeException(nameof(allowedTransports),
                "At least one known transport must be allowed.");
        Type type = typeof(TMessage);
        if (_idsByType.ContainsKey(type)) throw new InvalidOperationException($"Message type already registered: {type.Name}");
        if (_decodersById.ContainsKey(id)) throw new InvalidOperationException($"Packet id already registered: {id}");
        _idsByType.Add(type, id);
        _encodersByType.Add(type, message => codec.Encode((TMessage)message));
        _decodersById.Add(id, payload => codec.Decode(payload));
        _transportsByType.Add(type, allowedTransports);
        _transportsById.Add(id, allowedTransports);
        return this;
    }

    public PacketId GetId<TMessage>() where TMessage : INetworkMessage => GetId(typeof(TMessage));
    public PacketId GetId(Type type) => _idsByType.TryGetValue(type, out PacketId id)
        ? id : throw new InvalidOperationException($"Unregistered message type: {type.Name}");

    public bool IsRegistered(PacketId id) => _decodersById.ContainsKey(id);

    public bool IsAllowed(Type type, NetworkMessageTransport transport) =>
        type != null && _transportsByType.TryGetValue(type, out NetworkMessageTransport allowed) &&
        (allowed & transport) == transport;

    public bool IsAllowed(PacketId id, NetworkMessageTransport transport) =>
        _transportsById.TryGetValue(id, out NetworkMessageTransport allowed) &&
        (allowed & transport) == transport;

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
    /// 현재 서버 패킷과 클라이언트가 선행 정의한 host-authority 패킷을 등록합니다.
    /// C2S는 인코딩, S2C·Broad는 디코딩 경로로 쓰이지만 코덱은 양방향을 모두 구현하므로
    /// 바이트 고정 벡터로 왕복 검증할 수 있습니다.
    /// </summary>
    public static MessageRegistry CreateDefault() => new MessageRegistry()
        .Register(PacketId.DrawStrokeChunkRequest, new DrawStrokeChunkRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.DrawStrokeChunkNotification, new DrawStrokeChunkNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.DrawClearRequest, new DrawClearRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.DrawClearNotification, new DrawClearNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.DrawUndoRequest, new DrawUndoRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.DrawUndoNotification, new DrawUndoNotificationCodec(), NetworkMessageTransport.Tcp)
        // 서버가 자기 스케줄러로 페이즈를 돌리고 알립니다(2026-09-11 pull).
        .Register(PacketId.GamePhaseUpdateNotification,
            new GamePhaseUpdateNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.HostWorldTransactionRequest, new DrawingControlCodec<HostWorldTransactionRequest>(), NetworkMessageTransport.Tcp)
        .Register(PacketId.WorldCommandResponse, new DrawingControlCodec<WorldCommandResponse>(), NetworkMessageTransport.Tcp)
        .Register(PacketId.HostCommandResultRequest, new DrawingControlCodec<HostCommandResultRequest>(), NetworkMessageTransport.Tcp)
        .Register(PacketId.ProtocolCapabilityRequest, new DrawingControlCodec<ProtocolCapabilityRequest>(), NetworkMessageTransport.Tcp)
        .Register(PacketId.ProtocolCapabilityResponse, new DrawingControlCodec<ProtocolCapabilityResponse>(), NetworkMessageTransport.Tcp)
        // 그림 소유권. 헤더가 4바이트라 위 2404~2409 계열(8바이트)과 배치가 다릅니다.
        .Register(PacketId.ArtworkHouseEntryRequest,
            new ArtworkHouseEntryRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.ArtworkOwnershipNotification,
            new ArtworkOwnershipNotificationCodec(), NetworkMessageTransport.Tcp)
        // 연결 관리
        .Register(PacketId.HeartbeatRequest, new HeartbeatRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.HeartbeatResponse, new HeartbeatResponseCodec(), NetworkMessageTransport.Tcp)

        .Register(PacketId.ChatRequest, new ChatRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.VoiceTokenRequest, new VoiceTokenRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.VoiceMemberListRequest,
            new VoiceMemberListRequestCodec(), NetworkMessageTransport.Tcp)

        // C2S
        .Register(PacketId.LoginRequest, new LoginRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomListRequest, new RoomListRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomCreateRequest, new RoomCreateRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomJoinRequest, new RoomJoinRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomLeaveRequest, new RoomLeaveRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GameReadyRequest, new GameReadyRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.PlayerKickRequest, new PlayerKickRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GameStartRequest, new GameStartRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.PlayerSkinChangeRequest, new PlayerSkinChangeRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomFindByCodeRequest, new RoomFindByCodeRequestCodec(), NetworkMessageTransport.Tcp)

        // S2C
        .Register(PacketId.LoginResponse, new LoginResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomListResponse, new RoomListResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomCreateResponse, new RoomCreateResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomJoinResponse, new RoomJoinResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomLeaveResponse, new RoomLeaveResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GameReadyResponse, new GameReadyResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.PlayerKickResponse, new PlayerKickResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GameStartResponse, new GameStartResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.PlayerSkinChangeResponse, new PlayerSkinChangeResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomFindByCodeResponse, new RoomFindByCodeResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.VoiceTokenResponse, new VoiceTokenResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.VoiceMemberListResponse,
            new VoiceMemberListResponseCodec(), NetworkMessageTransport.Tcp)

        // Broad
        .Register(PacketId.RoomJoinNotification, new RoomJoinNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomLeaveNotification, new RoomLeaveNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.RoomDeletedNotification, new RoomDeletedNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GameReadyNotification, new GameReadyNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.PlayerKickNotification, new PlayerKickNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GameStartNotification, new GameStartNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.HostChangedNotification, new HostChangedNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.PlayerSkinChangeNotification, new PlayerSkinChangeNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.ChatNotification, new ChatNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.VoiceIdentityNotification,
            new VoiceIdentityNotificationCodec(), NetworkMessageTransport.Tcp)

        // 구형 3003 좌표 업로드/3004 snapshot은 의도적으로 등록하지 않습니다.
        // enum과 codec은 과거 캡처 회귀 테스트용일 뿐, 인게임 송수신은 2000~2003입니다.
        // 상호작용 — 공유 상태를 바꾸므로 TCP입니다. 연출은 승인 뒤 UDP ActionState로 흐릅니다.
        .Register(PacketId.SubmitReviewRequest,
            new SubmitReviewRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.EvaluationResultNotification,
            new EvaluationResultNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.HostAiVerdictRequest,
            new HostAiVerdictRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.AiVerdictNotification,
            new AiVerdictNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.MatchRankingNotification,
            new MatchRankingNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.DeathmatchResultRequest,
            new DeathmatchResultRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.CharacterInteractionRequest,
            new CharacterInteractionRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.CharacterInteractionResponse,
            new CharacterInteractionResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.CharacterInteractionNotification,
            new CharacterInteractionNotificationCodec(), NetworkMessageTransport.Tcp)

        // ------------------------------------------------ 호스트 권위 (통신 설계 표준안 v3)
        //
        // Unity 한 실행 파일이 일반 참가자와 권위 호스트 역할을 모두 할 수 있으므로
        // C2S(2000/2002), S2C(2001/2003)를 전부 등록합니다. 실제 역할
        // 제한은 HostAuthorityWorldBridge와 서버의 세션/epoch 검증에서 적용합니다.

        // 입력과 스냅샷은 최신 값이 이전 값을 대체하고 일부 유실이 허용되므로 UDP입니다.
        .Register(PacketId.PlayerInputBatchRequest,
            new PlayerInputBatchRequestCodec(), NetworkMessageTransport.Udp)
        .Register(PacketId.PlayerInputBatchNotification,
            new PlayerInputBatchNotificationCodec(), NetworkMessageTransport.Udp)
        .Register(PacketId.HostWorldSnapshotRequest,
            new HostWorldSnapshotRequestCodec(), NetworkMessageTransport.Udp)
        .Register(PacketId.WorldSnapshotNotification,
            new WorldSnapshotNotificationCodec(), NetworkMessageTransport.Udp)

        // 시계 왕복도 UDP입니다. TCP로 재면 재전송 대기가 그대로 측정 오차가 됩니다.
        .Register(PacketId.HostClockProbeRequest,
            new HostClockProbeRequestCodec(), NetworkMessageTransport.Udp)
        .Register(PacketId.HostClockProbeNotification,
            new HostClockProbeNotificationCodec(), NetworkMessageTransport.Udp)
        .Register(PacketId.HostClockReplyRequest,
            new HostClockReplyRequestCodec(), NetworkMessageTransport.Udp)
        .Register(PacketId.HostClockProbeResponse,
            new HostClockProbeResponseCodec(), NetworkMessageTransport.Udp)

        // 생명주기와 확정 트랜잭션은 한 건이라도 유실되면 상태가 어긋나므로 TCP입니다.
        .Register(PacketId.AuthorityContextNotification,
            new AuthorityContextNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.SimulationReadyRequest,
            new SimulationReadyRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.HostMigrationSeedNotification,
            new HostMigrationSeedNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.HostMigrationReadyRequest,
            new HostMigrationReadyRequestCodec(), NetworkMessageTransport.Tcp)
        // 구독자가 아직 없어도 등록은 필요합니다 — 등록되지 않은 번호는 Pump가
        // "Unhandled packet"으로 세고, 한 연결에 64번 쌓이면 연결을 끊습니다.
        .Register(PacketId.MembershipChangeNotification,
            new MembershipChangeNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.SimulationStartedNotification,
            new SimulationStartedNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.SimulationEndedNotification,
            new SimulationEndedNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.WorldTransactionNotification,
            new WorldTransactionNotificationCodec(), NetworkMessageTransport.Tcp)

        // 공용 오브젝트 — 호스트가 생성/삭제를 확정한 뒤 일반 참가자가 요청합니다.
        .Register(PacketId.HostObjectSpawnRequest,
            new HostObjectSpawnRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.ObjectSpawnNotification,
            new ObjectSpawnNotificationCodec(), NetworkMessageTransport.Tcp)

        // 일반 참가자는 요청만 하고, 호스트가 결과와 확정 상태를 보냅니다.
        .Register(PacketId.ObjectInteractionRequest,
            new ObjectInteractionRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.HostObjectInteractionNotification,
            new HostObjectInteractionNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.HostObjectInteractionResultRequest,
            new HostObjectInteractionResultRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.ObjectInteractionResponse,
            new ObjectInteractionResponseCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.HostObjectStateCommitRequest,
            new HostObjectStateCommitRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.ObjectStateCommitNotification,
            new ObjectStateCommitNotificationCodec(), NetworkMessageTransport.Tcp)

        // v4.1 공격 확정은 구형 WorldCommand(2707/2708)를 대체합니다.
        .Register(PacketId.C2HAttackResultRequest,
            new C2HAttackResultRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.AttackResultNotification,
            new AttackResultNotificationCodec(), NetworkMessageTransport.Tcp)

        .Register(PacketId.NightItemGrantedNotification,
            new NightItemGrantedNotificationCodec(), NetworkMessageTransport.Tcp)

        // Server authoritative GameLoop (2900~2999)
        .Register(PacketId.GameLoopStartNotification,
            new GameLoopStartNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GameLoopEndNotification,
            new GameLoopEndNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GameRoundStartNotification,
            new GameRoundStartNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GameRoundEndNotification,
            new GameRoundEndNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GamePhaseStartNotification,
            new GamePhaseStartNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GamePhaseEndNotification,
            new GamePhaseEndNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GamePhaseTransitionNotification,
            new GamePhaseTransitionNotificationCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GamePhaseTransitionReadyRequest,
            new GamePhaseTransitionReadyRequestCodec(), NetworkMessageTransport.Tcp)
        .Register(PacketId.GamePhaseTransitionReadyNotification,
            new GamePhaseTransitionReadyNotificationCodec(), NetworkMessageTransport.Tcp);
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
