public sealed class NetworkDebugCategorizer
{
    public NetworkDebugDomain GetDomain(PacketId packetId)
    {
        switch (packetId)
        {
            case PacketId.DrawStrokeChunkRequest:
            case PacketId.DrawStrokeChunkNotification:
            case PacketId.DrawClearRequest:
            case PacketId.DrawClearNotification:
            case PacketId.DrawUndoRequest:
            case PacketId.DrawUndoNotification:
                return NetworkDebugDomain.Drawing;
            case PacketId.C2HAttackResultRequest:
            case PacketId.AttackResultNotification:
            case PacketId.HostWorldTransactionRequest:
            case PacketId.WorldCommandResponse:
            case PacketId.HostCommandResultRequest:
            case PacketId.ProtocolCapabilityRequest:
            case PacketId.ProtocolCapabilityResponse:
            case PacketId.GamePhaseUpdateNotification:
            case PacketId.GameLoopStartNotification:
            case PacketId.GameLoopEndNotification:
            case PacketId.GameRoundStartNotification:
            case PacketId.GameRoundEndNotification:
            case PacketId.GamePhaseStartNotification:
            case PacketId.GamePhaseEndNotification:
            case PacketId.GamePhaseTransitionNotification:
            case PacketId.GamePhaseTransitionReadyRequest:
            case PacketId.GamePhaseTransitionReadyNotification:
                return NetworkDebugDomain.GameFlow;
            case PacketId.HeartbeatRequest:
            case PacketId.HeartbeatResponse:
                return NetworkDebugDomain.System;
            case PacketId.LoginRequest:
            case PacketId.LoginResponse:
                return NetworkDebugDomain.Authentication;
            case PacketId.RoomListRequest:
            case PacketId.RoomListResponse:
                return NetworkDebugDomain.Lobby;
            case PacketId.RoomCreateRequest:
            case PacketId.RoomCreateResponse:
            case PacketId.RoomJoinRequest:
            case PacketId.RoomJoinResponse:
            case PacketId.RoomLeaveRequest:
            case PacketId.RoomLeaveResponse:
            case PacketId.RoomJoinNotification:
            case PacketId.RoomLeaveNotification:
            case PacketId.RoomDeletedNotification:
            case PacketId.GameReadyRequest:
            case PacketId.GameReadyResponse:
            case PacketId.GameReadyNotification:
            case PacketId.PlayerKickRequest:
            case PacketId.PlayerKickResponse:
            case PacketId.PlayerKickNotification:
            case PacketId.GameStartRequest:
            case PacketId.GameStartResponse:
            case PacketId.GameStartNotification:
            case PacketId.HostChangedNotification:
            case PacketId.PlayerSkinChangeRequest:
            case PacketId.PlayerSkinChangeResponse:
            case PacketId.PlayerSkinChangeNotification:
                return NetworkDebugDomain.Room;
            case PacketId.UpdateCharacterStateRequest:
            case PacketId.RoomCharacterSnapshotNotification:
            // 호스트 권위 경로의 입력·스냅샷도 같은 30Hz 고빈도라 같은 도메인입니다.
            case PacketId.PlayerInputBatchRequest:
            case PacketId.WorldSnapshotNotification:
            // 시계 왕복은 1Hz지만 이동 tick의 시간축을 맞추는 값이라 여기서 함께 봅니다.
            case PacketId.HostClockProbeRequest:
            case PacketId.HostClockProbeNotification:
            case PacketId.HostClockReplyRequest:
            case PacketId.HostClockProbeResponse:
                return NetworkDebugDomain.PlayerMovement;
            // 권위 세대와 시뮬레이션 시작/종료는 사람이 읽어야 하는 드문 제어 패킷입니다.
            case PacketId.AuthorityContextNotification:
            case PacketId.SimulationReadyRequest:
            case PacketId.SimulationStartedNotification:
            case PacketId.SimulationEndedNotification:
            case PacketId.HostGameLifecycleRequest:
            case PacketId.GameLifecycleNotification:
            case PacketId.GameLifecycleReadyRequest:
            case PacketId.GameLifecycleReadyNotification:
                return NetworkDebugDomain.System;
            // 확정 트랜잭션에는 발사·넉백·상태 효과가 실립니다.
            case PacketId.WorldTransactionNotification:
                return NetworkDebugDomain.Combat;
            // 상호작용은 30Hz가 아니라 사람이 누를 때만 오므로 PlayerMovement의
            // 고빈도 필터에 걸리지 않게 별도 도메인으로 둡니다.
            case PacketId.CharacterInteractionRequest:
            case PacketId.CharacterInteractionResponse:
            case PacketId.CharacterInteractionNotification:
                return NetworkDebugDomain.Combat;
            // 공용 오브젝트는 그림 소유권이 핵심이라 Drawing 도메인으로 분류합니다.
            case PacketId.ObjectInteractionRequest:
            case PacketId.HostObjectInteractionNotification:
            case PacketId.HostObjectInteractionResultRequest:
            case PacketId.ObjectInteractionResponse:
            case PacketId.HostObjectStateCommitRequest:
            case PacketId.ObjectStateCommitNotification:
                return NetworkDebugDomain.Drawing;
            default:
                return NetworkDebugDomain.Unknown;
        }
    }
}
