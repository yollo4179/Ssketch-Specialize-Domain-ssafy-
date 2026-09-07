#include "pch.h"

#include "Handler/Room/RoomHandler.h"

#include "Model/Player/Player.h"
#include "Model/Player/PlayerManager.h"
#include "Model/Room/Room.h"
#include "Model/Room/RoomManager.h"
#include "Session/ClientSession.h"
#include "Session/SessionManager.h"
#include "Handler/Utils/PacketUtils.h"
#include "Handler/Utils/StringUtils.h"
#include "Handler/HostAuthority/HostAuthorityHandler.h"
#include "Utils/UUIDUtils.h"
#include "Network/UDP/UdpService.h"

#include <algorithm>
#include <limits>

namespace
{
    std::string MakeRoomLogMessage(PlayerId playerId, RoomId roomId)
    {
        return "player_id=" + std::to_string(playerId) +
            " room_id=" + std::to_string(roomId);
    }

    void LogRoomSuccess(
        std::string_view event,
        PlayerId playerId,
        RoomId roomId,
        const std::string& details = {})
    {
        std::string message;        
        if (details.empty() == false)
            message = details + " ";
        message += MakeRoomLogMessage(playerId, roomId);

        LogManager::ChannelInfo("room", event, message);
    }

    void LogRoomFailure(
        std::string_view event,
        PlayerId playerId,
        RoomId roomId,
        PacketResultCode result,
        const std::string& details = {})
    {
        std::string message = MakeRoomLogMessage(playerId, roomId) +
            " result_code=" + std::to_string(static_cast<uint16>(result));
        if (details.empty() == false)
            message += " " + details;

        LogManager::ChannelWarn("room", event, message);
    }

    std::string MakePlayerActionMessage(
        const std::shared_ptr<Player>& player,
        std::string_view action)
    {
        std::string nickname = "unknown";
        if (player != nullptr)
        {
            std::string encodedNickname;
            if (StringUtils::EncodeUtf8(player->GetNickname(), encodedNickname))
                nickname = std::move(encodedNickname);
        }

        return "\"" + nickname + "\" 님이 " + std::string(action);
    }
    //방 설정 결과를 패킷 결과 코드로 변환합니다.
    PacketResultCode ToPacketResult(SettingRoomResult result)
    {
        switch (result)
        {
        case SettingRoomResult::Success: return PacketResultCode::Success;
        case SettingRoomResult::EmptyRoomTitle: return PacketResultCode::EmptyRoomTitle;
        case SettingRoomResult::RoomTitleTooLong: return PacketResultCode::RoomTitleTooLong;
        case SettingRoomResult::InvalidRoomTitleCharacter: return PacketResultCode::InvalidRoomTitleCharacter;
        case SettingRoomResult::PasswordRequired: return PacketResultCode::PasswordRequired;
        case SettingRoomResult::PasswordTooLong: return PacketResultCode::PasswordTooLong;
        case SettingRoomResult::InvalidPasswordCharacter: return PacketResultCode::InvalidPasswordCharacter;
        case SettingRoomResult::PublicRoomPasswordNotAllowed: return PacketResultCode::PublicRoomPasswordNotAllowed;
        }
        return PacketResultCode::InternalError;
    }
    //방 참가 결과를 패킷 결과 코드로 변환합니다.
    PacketResultCode ToPacketResult(JoinRoomResult result)
    {
        switch (result)
        {
        case JoinRoomResult::Success: return PacketResultCode::Success;
        case JoinRoomResult::AlreadyJoined: return PacketResultCode::AlreadyInRoom;
        case JoinRoomResult::RoomFull: return PacketResultCode::RoomFull;
        case JoinRoomResult::PasswordMismatch: return PacketResultCode::PasswordMismatch;
        case JoinRoomResult::RoomClosing: return PacketResultCode::InvalidState;
        case JoinRoomResult::InvalidPlayer: return PacketResultCode::InvalidState;
        }
        return PacketResultCode::InternalError;
    }
    //세션에 연결된 플레이어를 가져옵니다.
    std::shared_ptr<Player> GetPlayer(ClientSession& session)
    {
        return session.GetPlayer();
    }
    //플레이어가 현재 속해 있는 방을 가져옵니다.
    std::shared_ptr<Room> GetCurrentRoom(const std::shared_ptr<Player>& player)
    {
        //플레이어가 없거나 방에 속해 있지 않으면 방을 찾지 않습니다.
        if (player == nullptr || player->GetNowRoomId() == InvalidRoomId)
            return nullptr;
        //플레이어가 저장하고 있는 방 번호로 방을 찾습니다.
        return RoomManager::GetInstance()->FindRoom(player->GetNowRoomId());
    }

    //고정 크기 패킷을 지정한 플레이어들에게 보냅니다.
    template <typename Packet>
    void BroadcastFixed(
        ClientSession& sourceSession,
        const std::vector<PlayerId>& playerIds,
        PlayerId excludedPlayerId,
        PacketIdentifier identifier,
        const Packet& packet)
    {
        SessionManager& sessionManager = sourceSession.GetSessionManager();
        //제외할 플레이어를 빼고 접속 중인 세션을 찾습니다.
        for (const PlayerId playerId : playerIds)
        {

            if (playerId == excludedPlayerId)
                continue;

            const auto targetSession = sessionManager.FindByPlayerId(playerId);
            //대상 플레이어의 세션이 남아 있는 경우에만 패킷을 보냅니다.
            if (targetSession != nullptr)
                PacketUtils::SendFixed(*targetSession, identifier, packet);
        }
    }

    //플레이어 요약 정보와 닉네임을 전송할 바이트 배열에 추가합니다.
    bool AppendPlayerSummary(
        ClientSession& sourceSession,
        std::vector<BYTE>& bytes,
        const std::shared_ptr<Room>& room,
        PlayerId playerId)
    {
        //플레이어 번호로 세션과 플레이어 정보를 찾습니다.
        const auto playerSession = sourceSession.GetSessionManager().FindByPlayerId(playerId);
        const auto player = playerSession == nullptr ? nullptr : playerSession->GetPlayer();
        if (player == nullptr)
            return false;

        //닉네임을 UTF-8로 변환하고 최대 바이트 길이를 확인합니다.
        std::string nickname;
        if (StringUtils::EncodeUtf8(player->GetNickname(), nickname) == false ||
            nickname.size() > RoomPacket::MaximumNicknameBytes)
            return false;
        //플레이어·Entity 번호, 준비 상태, 스킨 번호와 닉네임 길이를 설정합니다.
        RoomPacket::PlayerSummaryPrefix summary{};
        summary.PlayerIdentifier = playerId;
        summary.EntityIdentifier = room->GetEntityId(playerId);
        if (summary.EntityIdentifier == InvalidEntityId)
            return false;
        summary.IsReady = room->IsReady(playerId) ? 1 : 0;
        summary.SkinIdentifier = player->GetSkinIdentifier();
        summary.NicknameByteLength = static_cast<uint8>(nickname.size());
        //요약 정보 뒤에 가변 길이 닉네임을 추가합니다.
        PacketUtils::Append(bytes, summary);
        PacketUtils::Append(bytes, nickname);
        return true;
    }
    //방 생성 요청에 대한 결과를 보냅니다.
    void SendCreateResponse(
        ClientSession& session,
        PacketResultCode result, //방 생성 처리 결과입니다.
        RoomId roomId = InvalidRoomId,
        EntityId entityId = InvalidEntityId)
    {
        //방 생성 결과와 생성된 방·캐릭터 Entity 번호를 응답 패킷에 설정합니다.
        RoomPacket::S2CRoomCreateResponsePacket response{};
        response.Result = result;
        response.RoomIdentifier = roomId;
        response.CreatorEntityIdentifier = entityId;

        //완성된 고정 크기 응답 패킷을 보냅니다.
        PacketUtils::SendFixed(
            session,
            PacketIdentifier::S2CRoomCreateResponse,
            response);
    }

    //방 참가 요청에 대한 결과를 보냅니다.
    // (내가 방에 참가한 다른 플레이어들의 정보를 받습니다./브로드캐스트는 이후에 처리)
    void SendJoinResponse(
        ClientSession& session,
        PacketResultCode result, //방 참가 처리 결과입니다.
        const std::shared_ptr<Room>& room = nullptr)
    {
        //방 참가 응답의 고정 영역과 전송할 바이트 배열을 준비합니다.
        RoomPacket::S2CRoomJoinResponsePrefix response{};
        response.Result = result;
        std::vector<BYTE> bytes;

        //참가에 성공한 경우 방 정보와 참가 플레이어 정보를 함께 보냅니다.
        if (result == PacketResultCode::Success && room != nullptr)
        {
            //방 제목을 UTF-8로 변환합니다.
            std::string roomTitle;

            //변환에 실패했거나 최대 바이트 길이를 넘은 경우 오류 결과를 보냅니다.
            if (StringUtils::EncodeUtf8(room->GetRoomTitle(), roomTitle) == false ||
                roomTitle.size() > RoomPacket::MaximumRoomTitleBytes)
            {
                SendJoinResponse(session, PacketResultCode::InternalError);
                return;
            }

            //방에 참가한 플레이어 번호를 가져옵니다.
            const std::vector<PlayerId> playerIds = room->GetPlayerIds();

            //방 정보를 응답의 고정 영역에 설정합니다.
            response.RoomIdentifier = room->GetRoomId();
            response.HostPlayerIdentifier = room->GetHostPlayerId();
            response.MaximumPlayers = static_cast<uint8>(room->GetMaxPlayerCount());
            response.PlayerCount = static_cast<uint8>(playerIds.size());
            response.State = room->GetState();
            response.GameModeIdentifier = room->GetGameModeIdentifier();
            response.IsPrivateRoom = room->IsPrivate() ? 1 : 0;
            response.RoomTitleByteLength = static_cast<uint8>(roomTitle.size());

            //고정 영역 뒤에 가변 길이 방 제목을 추가합니다.
            PacketUtils::Append(bytes, response);
            PacketUtils::Append(bytes, roomTitle);

            //방에 참가한 각 플레이어의 요약 정보를 추가합니다.
            for (const PlayerId playerId : playerIds)
            {
                if (AppendPlayerSummary(session, bytes, room, playerId) == false)
                {
                    SendJoinResponse(session, PacketResultCode::InternalError);
                    return;
                }
            }
        }
        else
        {
            //참가에 실패했거나 방 정보가 없는 경우에는 처리 결과가 담긴 고정 영역만 추가합니다.
            PacketUtils::Append(bytes, response);
        }

        //패킷 크기가 헤더에 저장할 수 있는 범위를 넘으면 오류 결과를 보냅니다.
        if (bytes.size() > std::numeric_limits<uint16>::max())
        {
            SendJoinResponse(session, PacketResultCode::InternalError);
            return;
        }

        //패킷 헤더를 설정한 후 완성된 응답 패킷을 보냅니다.
        auto* prefix = reinterpret_cast<RoomPacket::S2CRoomJoinResponsePrefix*>(bytes.data());
        PacketUtils::SetHeader(
            prefix->Header,
            PacketIdentifier::S2CRoomJoinResponse,
            bytes.size());
        PacketUtils::SendBytes(session, bytes);
    }

    //새 플레이어의 방 참가 정보를 기존 참가자들에게 알립니다.
    void BroadcastJoin(
        ClientSession& sourceSession,//참가자
        const std::shared_ptr<Room>& room,
        const std::shared_ptr<Player>& player)
    {
        //새로 참가한 플레이어의 닉네임을 UTF-8로 변환합니다.
        std::string nickname;
        if (StringUtils::EncodeUtf8(player->GetNickname(), nickname) == false ||
            nickname.size() > RoomPacket::MaximumNicknameBytes)
            return;

        //참가한 플레이어와 새 Entity의 요약 정보로 알림 패킷을 구성합니다.
        RoomPacket::BroadRoomJoinNotificationPrefix notification{};
        notification.PlayerIdentifier = player->GetPlayerId();
        notification.EntityIdentifier = room->GetEntityId(player->GetPlayerId());
        if (notification.EntityIdentifier == InvalidEntityId)
            return;
        notification.IsReady = room->IsReady(player->GetPlayerId()) ? 1 : 0;
        notification.SkinIdentifier = player->GetSkinIdentifier();
        notification.NicknameByteLength = static_cast<uint8>(nickname.size());

        //고정 영역 뒤에 가변 길이 닉네임을 추가하고 헤더를 설정합니다.
        std::vector<BYTE> bytes;
        PacketUtils::Append(bytes, notification);
        PacketUtils::Append(bytes, nickname);
        auto* prefix = reinterpret_cast<RoomPacket::BroadRoomJoinNotificationPrefix*>(bytes.data());
        PacketUtils::SetHeader(
            prefix->Header,
            PacketIdentifier::S2CRoomJoinNotification,
            bytes.size());

        //새로 참가한 플레이어를 제외한 기존 참가자들에게 알림을 보냅니다.
        for (const PlayerId playerId : room->GetPlayerIds())
        {
            if (playerId == player->GetPlayerId())
                continue;
            const auto targetSession = sourceSession.GetSessionManager().FindByPlayerId(playerId);
            if (targetSession != nullptr)
                PacketUtils::SendBytes(*targetSession, bytes);
        }
    }

    //플레이어를 방에서 퇴장시키고 필요한 응답과 알림을 보냅니다.
/*    bool LeaveRoom(
        ClientSession& session,
        const std::shared_ptr<Player>& player,
        RoomPacket::LeaveReasonCode reason,
        bool sendResponse)
    {
        //플레이어가 저장하고 있는 방 번호로 현재 방을 찾습니다.
        const PlayerId playerId = player->GetPlayerId();
        const RoomId roomId = player->GetNowRoomId();
        const auto room = RoomManager::GetInstance()->FindRoom(roomId);
        session.GetUdpService().RemoveByPlayerId(playerId);

        //방이 없거나 방의 참가자 목록에 없으면 플레이어의 방 정보만 정리합니다.
        if (room == nullptr || room->Contains(player->GetPlayerId()) == false)
        {
            player->LeaveRoom(roomId);
            //클라이언트 요청으로 호출된 경우에는 실패 응답을 보냅니다.
            if (sendResponse)
            {
                RoomPacket::S2CRoomLeaveResponsePacket response{};
                response.Result = PacketResultCode::NotInRoom;
                PacketUtils::SendFixed(
                    session,
                    PacketIdentifier::S2CRoomLeaveResponse,
                    response);
            }
            LogRoomFailure(
                "room_leave_failed",
                playerId,
                roomId,
                PacketResultCode::NotInRoom,
                "reason_code=" + std::to_string(static_cast<uint16>(reason)));
            return false;
        }

        //퇴장 전 방장 번호를 저장한 후 방의 참가자 목록에서 제거합니다.
        const PlayerId oldHostPlayerId = room->GetHostPlayerId();
        if (room->Leave(player->GetPlayerId()) != LeaveRoomResult::Success)
        {
            LogRoomFailure(
                "room_leave_failed",
                playerId,
                roomId,
                PacketResultCode::InternalError,
                "reason_code=" + std::to_string(static_cast<uint16>(reason)));
            return false;
        }

        //플레이어가 저장하고 있는 현재 방 정보도 초기화합니다.
        player->LeaveRoom(roomId);

        //클라이언트 요청으로 호출된 경우에는 성공 응답을 보냅니다.
        if (sendResponse)
        {
            RoomPacket::S2CRoomLeaveResponsePacket response{};
            response.Result = PacketResultCode::Success;
            PacketUtils::SendFixed(
                session,
                PacketIdentifier::S2CRoomLeaveResponse,
                response);
        }

        //남아 있는 참가자들에게 플레이어의 퇴장 사유를 알립니다.
        RoomPacket::BroadRoomLeaveNotificationPacket leaveNotification{};
        leaveNotification.PlayerIdentifier = player->GetPlayerId();
        leaveNotification.ReasonCode = reason;
        const std::vector<PlayerId> remainingPlayers = room->GetPlayerIds();
        LogRoomSuccess(
            "room_left",
            playerId,
            roomId,
            MakePlayerActionMessage(player, "퇴장하셨습니다.") +
            " reason_code=" + std::to_string(static_cast<uint16>(reason)) +
            " remaining_players=" + std::to_string(remainingPlayers.size()));
        BroadcastFixed(
            session,
            remainingPlayers,
            InvalidPlayerId,
            PacketIdentifier::S2CRoomLeaveNotification,
            leaveNotification);

        //남은 참가자가 없으면 빈 방을 제거하고 방 삭제를 알립니다.
        if (remainingPlayers.empty())
        {
            if (RoomManager::GetInstance()->RemoveRoomIfEmpty(roomId))
            {
                LogRoomSuccess(
                    "room_deleted",
                    playerId,
                    roomId,
                    "reason_code=" + std::to_string(static_cast<uint16>(reason)));
            }
            else
            {
                LogRoomFailure(
                    "room_delete_failed",
                    playerId,
                    roomId,
                    PacketResultCode::InternalError,
                    "reason_code=" + std::to_string(static_cast<uint16>(reason)));
            }
            RoomPacket::BroadRoomDeletedNotificationPacket deletedNotification{};
            deletedNotification.RoomIdentifier = roomId;
            deletedNotification.ReasonCode = reason;
            PacketUtils::SendFixed(
                session,
                PacketIdentifier::S2CRoomDeletedNotification,
                deletedNotification);
        }
        //방장이 변경된 경우에는 남은 참가자들에게 새로운 방장을 알립니다.
        else if (oldHostPlayerId != room->GetHostPlayerId())
        {
            RoomPacket::BroadHostChangedNotificationPacket hostNotification{};
            hostNotification.NewHostPlayerIdentifier = room->GetHostPlayerId();
            BroadcastFixed(
                session,
                remainingPlayers,
                InvalidPlayerId,
                PacketIdentifier::S2CHostChangedNotification,
                hostNotification);
        }

        return true;
    }*/
    void EnqueueLeaveRoom(
        ClientSession& session,
        const std::shared_ptr<Player>& player,
        RoomPacket::LeaveReasonCode reason,
        bool sendResponse
    )
    {

        if (player == nullptr)
            return;

        const PlayerId playerId = player->GetPlayerId();

        const RoomId roomId = player->GetNowRoomId();

        const auto room = RoomManager::GetInstance()->FindRoom(roomId);

        auto sessionRef = std::static_pointer_cast<ClientSession>(session.shared_from_this());
    
        if (room == nullptr)
        {
            sessionRef->GetUdpService().RemoveByPlayerId(playerId);
            
            if (player->GetNowRoomId() == roomId)
                player->LeaveRoom(roomId);

            if (sendResponse)
            {
                RoomPacket::S2CRoomLeaveResponsePacket response{};
                response.Result = PacketResultCode::NotInRoom;

                PacketUtils::SendFixed(
                    *sessionRef,
                    PacketIdentifier::S2CRoomLeaveResponse,
                    response
                );
            }

            LogRoomFailure(
                "room_leave_failed",
                playerId,
                roomId,
                PacketResultCode::NotInRoom,
                "reason_code=" +
                std::to_string(static_cast<int16>(reason))
            );
            return;
        
        }

        room->PushJob(
            [
                room,
                sessionRef,
                player,
                playerId,
                roomId,
                reason,
                sendResponse
            ]()
            {

                /*----------------
                    Validation
                ------------------*/
                
                if (room->Contains(playerId) == false)
                {
                    sessionRef->GetUdpService().RemoveByPlayerId(playerId);
                
                    if (player->GetNowRoomId() == roomId)
                        player->LeaveRoom(roomId);


                    if (sendResponse)
                    {
                        RoomPacket::S2CRoomLeaveResponsePacket response{};

                        response.Result = PacketResultCode::NotInRoom;

                        PacketUtils::SendFixed(
                            *sessionRef,
                            PacketIdentifier::S2CRoomLeaveResponse,
                            response
                        );
                    }

                    LogRoomFailure(
                        "room_leave_failed",
                        playerId,
                        roomId,
                        PacketResultCode::NotInRoom,
                        "reason_code=" +
                        std::to_string(static_cast<uint16>(reason))
                    );

                    return;
                }

                /*--------------------
                       Room Leave
                --------------------*/

                const PlayerId oldHostPlayerId = room->GetHostPlayerId();

                // 게임 중 물리 권위 호스트가 떠나는 경우에는 로비 방장 승계보다 먼저
                // 현재 epoch를 fence하고 남은 참가자에게 teardown을 알립니다.
                if (oldHostPlayerId == playerId)
                {
                    HostAuthorityHandler::HandleAuthorityHostDeparture(
                        *sessionRef,
                        room,
                        playerId);
                }
                else
                {
                    HostAuthorityHandler::SendMembershipDeparture(
                        *sessionRef,
                        room,
                        playerId);
                }

                if (room->Leave(playerId) != LeaveRoomResult::Success)
                {
                    if (sendResponse)
                    {
                        RoomPacket::S2CRoomLeaveResponsePacket response{};

                        response.Result = PacketResultCode::InternalError;

                        PacketUtils::SendFixed(
                            *sessionRef,
                            PacketIdentifier::S2CRoomLeaveResponse,
                            response
                        );
                    }

                    LogRoomFailure(
                        "room_leave_failed",
                        playerId,
                        roomId,
                        PacketResultCode::InternalError,
                        "reason_code=" +
                        std::to_string(
                            static_cast<uint16>(reason))
                    );

                    return;
                }


                /*-----------------------------
                        Player/UDP
                ----------------------------*/

                player->LeaveRoom(roomId);

                sessionRef->GetUdpService().RemoveByPlayerId(playerId);
            
                /*------------------------
                        response
                ------------------------*/

                if (sendResponse)
                {
                    RoomPacket::S2CRoomLeaveResponsePacket response{};

                    response.Result = PacketResultCode::Success;

                    PacketUtils::SendFixed(
                        *sessionRef,
                        PacketIdentifier::S2CRoomLeaveResponse,
                        response
                    );
                }


                /*----------------------------
                        Broadcast
                ----------------------------*/

                const std::vector<PlayerId> remainingPlayers = room->GetPlayerIds();

                LogRoomSuccess(
                    "room_left",
                    playerId,
                    roomId,
                    MakePlayerActionMessage(
                        player,
                        "퇴장하셨습니다.") +
                    " reason_code=" +
                    std::to_string(
                        static_cast<uint16>(reason)) +
                    " remaining_players=" +
                    std::to_string(
                        remainingPlayers.size())
                );

                RoomPacket::BroadRoomLeaveNotificationPacket leaveNotification{};

                leaveNotification.PlayerIdentifier = playerId;

                leaveNotification.ReasonCode = reason;

                BroadcastFixed(
                    *sessionRef,
                    remainingPlayers,
                    InvalidPlayerId,
                    PacketIdentifier::S2CRoomLeaveNotification,
                    leaveNotification
                );

                /*---------------------------
                        Empty Room
                --------------------------*/
                
                if (remainingPlayers.empty())
                {
                    if (RoomManager::GetInstance()->RemoveRoomIfEmpty(roomId))
                    {
                        LogRoomSuccess(
                            "room_deleted",
                            playerId,
                            roomId,
                            "reason_code=" +
                            std::to_string(static_cast<uint16>(reason))
                        );
                    }
                    else
                    {
                        LogRoomFailure(
                            "room_delete_failed",
                            playerId,
                            roomId,
                            PacketResultCode::InternalError,
                            "reason_code=" +
                            std::to_string(
                                static_cast<uint16>(reason))
                        );
                    }

                    if (sendResponse)
                    {
                        RoomPacket::BroadRoomDeletedNotificationPacket deletedNotification{};

                        deletedNotification.RoomIdentifier = roomId;

                        deletedNotification.ReasonCode = reason;

                        PacketUtils::SendFixed(
                            *sessionRef,
                            PacketIdentifier::S2CRoomDeletedNotification,
                            deletedNotification
                        );
                    }
                    return;
                }

                /*-------------------------------
                           Host Change
                -------------------------------*/

                const PlayerId newHostPlayerId = room->GetHostPlayerId();

                if (oldHostPlayerId != newHostPlayerId)
                {
                    RoomPacket::BroadHostChangedNotificationPacket hostNotification{};

                    hostNotification.NewHostPlayerIdentifier = newHostPlayerId;

                    BroadcastFixed(
                        *sessionRef,
                        remainingPlayers,
                        InvalidPlayerId,
                        PacketIdentifier::S2CHostChangedNotification,
                        hostNotification
                    );
                }
            }
            );
    }
}

//클라이언트 연결 종료를 방 퇴장 상태에 반영합니다.
void RoomHandler::HandleDisconnect(
    ClientSession& session
)
{
    //연결이 끊긴 플레이어가 방에 있으면 별도 응답 없이 퇴장 처리합니다.
    const auto player = GetPlayer(session);
    if (player == nullptr || player->IsInRoom() == false)
        return;

    EnqueueLeaveRoom(
        session,
        player, 
        RoomPacket::LeaveReasonCode::Disconnected,
        false
    );
}

//방 생성 요청을 검증하고 새로운 방을 만듭니다.
bool RoomHandler::HandleRoomCreateRequest(
    ClientSession& session,
    const RoomPacket::C2SRoomCreateRequestPrefix& packet,
    PacketBytes payload)
{
    //요청을 보낸 세션에 플레이어가 연결되어 있는지 확인합니다.
    const auto player = GetPlayer(session);
    const PlayerId playerId = player == nullptr ? InvalidPlayerId : player->GetPlayerId();
    if (player == nullptr)
    {
        SendCreateResponse(session, PacketResultCode::InvalidState);
        LogRoomFailure(
            "room_create_failed",
            playerId,
            InvalidRoomId,
            PacketResultCode::InvalidState);
        return true;
    }

    //방 제목과 비밀번호 길이, 가변 데이터 크기, 공개 여부 값을 검사합니다.
    const size_t titleLength = packet.RoomTitleByteLength;
    const size_t passwordLength = packet.PasswordByteLength;
    if (titleLength > RoomPacket::MaximumRoomTitleBytes ||
        passwordLength > RoomPacket::MaximumPasswordBytes ||
        payload.size() != titleLength + passwordLength ||
        packet.IsPrivateRoom > 1)
    {
        SendCreateResponse(session, PacketResultCode::InvalidPacket);
        LogRoomFailure(
            "room_create_failed",
            playerId,
            InvalidRoomId,
            PacketResultCode::InvalidPacket);
        return true;
    }

    //가변 데이터에서 방 제목과 비밀번호를 나누어 UTF-16으로 변환합니다.
    std::wstring roomTitle;
    std::wstring password;
    if (StringUtils::DecodeUtf8(payload.first(titleLength), roomTitle) == false ||
        StringUtils::DecodeUtf8(payload.subspan(titleLength), password) == false)
    {
        SendCreateResponse(session, PacketResultCode::InvalidPacket);
        LogRoomFailure(
            "room_create_failed",
            playerId,
            InvalidRoomId,
            PacketResultCode::InvalidPacket);
        return true;
    }

    //이미 다른 방에 들어가 있는 플레이어는 방을 만들 수 없습니다.
    if (player->IsInRoom())
    {
        SendCreateResponse(session, PacketResultCode::AlreadyInRoom);
        LogRoomFailure(
            "room_create_failed",
            playerId,
            player->GetNowRoomId(),
            PacketResultCode::AlreadyInRoom);
        return true;
    }

    //방 제목의 길이와 사용할 수 없는 문자가 포함되어 있는지 검사합니다.
    const SettingRoomResult titleResult = Room::ValidateRoomTitle(roomTitle);
    if (titleResult != SettingRoomResult::Success)
    {
        const PacketResultCode result = ToPacketResult(titleResult);
        SendCreateResponse(session, result);
        LogRoomFailure(
            "room_create_failed",
            playerId,
            InvalidRoomId,
            result);
        return true;
    }

    //비공개 방은 비밀번호를 검사하고 공개 방은 비밀번호 입력을 허용하지 않습니다.
    const bool isPrivate = packet.IsPrivateRoom != 0;
    if (isPrivate)
    {
        const SettingRoomResult passwordResult = Room::ValidatePassword(password);
        if (passwordResult != SettingRoomResult::Success)
        {
            const PacketResultCode result = ToPacketResult(passwordResult);
            SendCreateResponse(session, result);
            LogRoomFailure(
                "room_create_failed",
                playerId,
                InvalidRoomId,
                result);
            return true;
        }
    }
    else if (password.empty() == false)
    {
        SendCreateResponse(session, PacketResultCode::PublicRoomPasswordNotAllowed);
        LogRoomFailure(
            "room_create_failed",
            playerId,
            InvalidRoomId,
            PacketResultCode::PublicRoomPasswordNotAllowed);
        return true;
    }

    //검사가 끝난 방 설정과 요청한 플레이어를 방장으로 사용해서 방을 만듭니다.
    const auto room = RoomManager::GetInstance()->CreateRoom(
        roomTitle,
        packet.MaximumPlayers,
        packet.GameModeIdentifier,
        isPrivate,
        password,
        player->GetPlayerId());
    //방 설정이 유효하지 않아 생성하지 못한 경우 실패 결과를 보냅니다.
    if (room == nullptr)
    {
        SendCreateResponse(session, PacketResultCode::InvalidPacket);
        LogRoomFailure(
            "room_create_failed",
            playerId,
            InvalidRoomId,
            PacketResultCode::InvalidPacket);
        return true;
    }

    //플레이어의 현재 방 정보를 갱신하고 실패하면 생성한 방을 제거합니다.
    if (player->EnterRoom(room->GetRoomId()) != PlayerRoomResult::Success)
    {
        RoomManager::GetInstance()->RemoveRoom(room->GetRoomId());
        SendCreateResponse(session, PacketResultCode::AlreadyInRoom);
        LogRoomFailure(
            "room_create_failed",
            playerId,
            room->GetRoomId(),
            PacketResultCode::AlreadyInRoom);
        return true;
    }

    const EntityId entityId = room->GetEntityId(playerId);
    if (entityId == InvalidEntityId)
    {
        player->LeaveRoom(room->GetRoomId());
        RoomManager::GetInstance()->RemoveRoom(room->GetRoomId());
        SendCreateResponse(session, PacketResultCode::InternalError);
        LogRoomFailure(
            "room_create_failed",
            playerId,
            room->GetRoomId(),
            PacketResultCode::InternalError,
            "entity_id_allocation_failed");
        return true;
    }

    //생성된 방 번호와 서버가 할당한 캐릭터 Entity 번호를 함께 보냅니다.
    LogRoomSuccess(
        "room_created",
        playerId,
        room->GetRoomId(),
        MakePlayerActionMessage(player, "방을 생성했습니다.") +
        " maximum_players=" + std::to_string(packet.MaximumPlayers) +
        " game_mode=" + std::to_string(packet.GameModeIdentifier) +
        " is_private=" + std::to_string(packet.IsPrivateRoom));
    SendCreateResponse(
        session,
        PacketResultCode::Success,
        room->GetRoomId(),
        entityId);
    return true;
}

//현재 생성되어 있는 방 목록을 만들어 요청한 클라이언트에게 보냅니다.
bool RoomHandler::HandleRoomListRequest(
    ClientSession& session,
    const RoomPacket::C2SRoomListRequestPacket& packet)
{
    //방 목록 요청 패킷에는 별도로 사용할 값이 없습니다.
    static_cast<void>(packet);

    //성공 결과가 들어 있는 응답 고정 영역을 먼저 추가합니다.
    RoomPacket::S2CRoomListResponsePrefix response{};
    response.Result = PacketResultCode::Success;
    std::vector<BYTE> bytes;
    PacketUtils::Append(bytes, response);

    //현재 생성되어 있는 방을 가져와 방 번호 순서로 정렬합니다.
    auto rooms = RoomManager::GetInstance()->GetRooms();
    std::sort(rooms.begin(), rooms.end(), [](const auto& left, const auto& right)
    {
        return left->GetRoomId() < right->GetRoomId();
    });

    //각 방의 요약 정보와 가변 길이 방 제목을 차례대로 추가합니다.
    uint16 roomCount = 0;
    for (const auto& room : rooms)
    {
        //유효하지 않거나 제목·방장 닉네임을 UTF-8로 변환할 수 없는 방은 목록에서 제외합니다.
        std::string title;
        std::string hostNickname;
        const auto host = room == nullptr
            ? nullptr
            : session.GetPlayerManager().FindPlayer(room->GetHostPlayerId());
        if (room == nullptr ||
            host == nullptr ||
            StringUtils::EncodeUtf8(room->GetRoomTitle(), title) == false ||
            title.size() > RoomPacket::MaximumRoomTitleBytes ||
            StringUtils::EncodeUtf8(host->GetNickname(), hostNickname) == false ||
            hostNickname.empty() ||
            hostNickname.size() > RoomPacket::MaximumNicknameBytes)
            continue;

        //패킷 크기나 방 개수가 헤더에 저장할 수 있는 범위를 넘지 않게 합니다.
        const size_t entrySize = sizeof(RoomPacket::RoomSummaryPrefix) +
            title.size() + sizeof(uint8) + hostNickname.size();
        if (bytes.size() + entrySize > std::numeric_limits<uint16>::max() ||
            roomCount == std::numeric_limits<uint16>::max())
            break;

        //방 번호, 상태, 인원, 게임 모드와 공개 여부를 요약 정보에 설정합니다.
        RoomPacket::RoomSummaryPrefix summary{};
        summary.RoomIdentifier = room->GetRoomId();
        summary.State = room->GetState();
        summary.PlayerCount = static_cast<uint8>(room->GetPlayerCount());
        summary.MaximumPlayers = static_cast<uint8>(room->GetMaxPlayerCount());
        summary.GameModeIdentifier = room->GetGameModeIdentifier();
        summary.IsPrivateRoom = room->IsPrivate() ? 1 : 0;
        summary.RoomTitleByteLength = static_cast<uint8>(title.size());
        PacketUtils::Append(bytes, summary);
        PacketUtils::Append(bytes, title);
        PacketUtils::Append(bytes, static_cast<uint8>(hostNickname.size()));
        PacketUtils::Append(bytes, hostNickname);
        ++roomCount;
    }

    //추가된 방 개수와 전체 패킷 크기를 설정한 후 목록 응답을 보냅니다.
    auto* prefix = reinterpret_cast<RoomPacket::S2CRoomListResponsePrefix*>(bytes.data());
    prefix->RoomCount = roomCount;
    PacketUtils::SetHeader(
        prefix->Header,
        PacketIdentifier::S2CRoomListResponse,
        bytes.size());
    PacketUtils::SendBytes(session, bytes);
    return true;
}

//방 참가 요청을 검증하고 플레이어를 요청한 방에 참가시킵니다.
bool RoomHandler::HandleRoomJoinRequest(
    ClientSession& session,
    const RoomPacket::C2SRoomJoinRequestPrefix& packet,
    PacketBytes payload)
{
    //요청을 보낸 세션에 플레이어가 연결되어 있는지 확인합니다.
    const auto player = GetPlayer(session);
    const PlayerId playerId = player == nullptr ? InvalidPlayerId : player->GetPlayerId();
    if (player == nullptr)
    {
        SendJoinResponse(session, PacketResultCode::InvalidState);
        LogRoomFailure(
            "room_join_failed",
            playerId,
            packet.RoomIdentifier,
            PacketResultCode::InvalidState);
        return true;
    }

    //비밀번호 길이와 실제 가변 데이터 크기가 일치하는지 확인합니다.
    if (packet.PasswordByteLength > RoomPacket::MaximumPasswordBytes ||
        payload.size() != packet.PasswordByteLength)
    {
        SendJoinResponse(session, PacketResultCode::InvalidPacket);
        LogRoomFailure(
            "room_join_failed",
            playerId,
            packet.RoomIdentifier,
            PacketResultCode::InvalidPacket);
        return true;
    }

    //요청에 들어 있는 UTF-8 비밀번호를 UTF-16으로 변환합니다.
    std::wstring password;
    if (StringUtils::DecodeUtf8(payload, password) == false)
    {
        SendJoinResponse(session, PacketResultCode::InvalidPacket);
        LogRoomFailure(
            "room_join_failed",
            playerId,
            packet.RoomIdentifier,
            PacketResultCode::InvalidPacket);
        return true;
    }

    //이미 다른 방에 들어가 있는 플레이어는 참가할 수 없습니다.
    if (player->IsInRoom())
    {
        SendJoinResponse(session, PacketResultCode::AlreadyInRoom);
        LogRoomFailure(
            "room_join_failed",
            playerId,
            player->GetNowRoomId(),
            PacketResultCode::AlreadyInRoom,
            "requested_room_id=" + std::to_string(packet.RoomIdentifier));
        return true;
    }

    //요청한 방 번호로 참가할 방을 찾습니다.
    const auto room = RoomManager::GetInstance()->FindRoom(packet.RoomIdentifier);
    if (room == nullptr)
    {
        SendJoinResponse(session, PacketResultCode::RoomNotFound);
        LogRoomFailure(
            "room_join_failed",
            playerId,
            packet.RoomIdentifier,
            PacketResultCode::RoomNotFound);
        return true;
    }

    //방의 상태, 정원과 비밀번호를 확인하고 참가자 목록에 플레이어를 추가합니다.
    const JoinRoomResult joinResult = room->Enter(player->GetPlayerId(), password);
    if (joinResult != JoinRoomResult::Success)
    {
        const PacketResultCode result = ToPacketResult(joinResult);
        SendJoinResponse(session, result);
        LogRoomFailure(
            "room_join_failed",
            playerId,
            room->GetRoomId(),
            result);
        return true;
    }

    //플레이어의 현재 방 정보를 갱신하고 실패하면 방 참가를 되돌립니다.
    if (player->EnterRoom(room->GetRoomId()) != PlayerRoomResult::Success)
    {
        room->Leave(player->GetPlayerId());
        SendJoinResponse(session, PacketResultCode::AlreadyInRoom);
        LogRoomFailure(
            "room_join_failed",
            playerId,
            room->GetRoomId(),
            PacketResultCode::AlreadyInRoom);
        return true;
    }

    //참가한 플레이어에게 방 정보를 보내고 기존 참가자들에게 참가 사실을 알립니다.
    LogRoomSuccess(
        "room_joined",
        playerId,
        room->GetRoomId(),
        MakePlayerActionMessage(player, "입장하셨습니다.") +
        " player_count=" + std::to_string(room->GetPlayerCount()));
    SendJoinResponse(session, PacketResultCode::Success, room);
    BroadcastJoin(session, room, player);
    return true;
}

//방 퇴장 요청을 처리하고 남은 참가자들에게 결과를 알립니다.
bool RoomHandler::HandleRoomLeaveRequest(
    ClientSession& session,
    const RoomPacket::C2SRoomLeaveRequestPacket& packet)
{
    //방 퇴장 요청 패킷에는 별도로 사용할 값이 없습니다.
    static_cast<void>(packet);

    //플레이어가 방에 들어가 있지 않으면 실패 결과를 보냅니다.
    const auto player = GetPlayer(session);
    if (player == nullptr || player->IsInRoom() == false)
    {
        RoomPacket::S2CRoomLeaveResponsePacket response{};
        response.Result = PacketResultCode::NotInRoom;
        PacketUtils::SendFixed(
            session,
            PacketIdentifier::S2CRoomLeaveResponse,
            response);
        LogRoomFailure(
            "room_leave_failed",
            player == nullptr ? InvalidPlayerId : player->GetPlayerId(),
            player == nullptr ? InvalidRoomId : player->GetNowRoomId(),
            PacketResultCode::NotInRoom,
            "reason_code=" + std::to_string(static_cast<uint16>(
                RoomPacket::LeaveReasonCode::SelfLeave)));
        return true;
    }

    //직접 퇴장한 사유로 방에서 제거하고 요청 결과를 보냅니다.
    EnqueueLeaveRoom(session, player, RoomPacket::LeaveReasonCode::SelfLeave, true);
    return true;
}

//게스트의 게임 준비 상태를 변경하고 다른 참가자들에게 알립니다.
/*bool RoomHandler::HandleGameReadyRequest(
    ClientSession& session,
    const RoomPacket::C2SGameReadyRequestPacket& packet)
{
    //요청한 준비 상태를 응답에 담고 플레이어의 현재 방을 찾습니다.
    RoomPacket::S2CGameReadyResponsePacket response{};
    response.IsReady = packet.IsReady;
    const auto player = GetPlayer(session);
    const auto room = GetCurrentRoom(player);

    //준비 값, 방 참가 여부, 방장 여부와 방의 현재 상태를 확인합니다.
    if (packet.IsReady > 1)
        response.Result = PacketResultCode::InvalidPacket;
    else if (player == nullptr || room == nullptr)
        response.Result = PacketResultCode::NotInRoom;
    else if (room->GetHostPlayerId() == player->GetPlayerId())
        response.Result = PacketResultCode::InvalidState;
    else if (room->SetReady(player->GetPlayerId(), packet.IsReady != 0) == false)
        response.Result = PacketResultCode::InvalidState;
    else
        response.Result = PacketResultCode::Success;

    //요청한 플레이어에게 준비 상태 변경 결과를 보냅니다.
    PacketUtils::SendFixed(
        session,
        PacketIdentifier::S2CGameReadyResponse,
        response);

    //변경에 성공하면 요청자를 제외한 참가자들에게 새로운 준비 상태를 알립니다.
    if (response.Result == PacketResultCode::Success)
    {
        RoomPacket::BroadGameReadyNotificationPacket notification{};
        notification.PlayerIdentifier = player->GetPlayerId();
        notification.IsReady = packet.IsReady;
        BroadcastFixed(
            session,
            room->GetPlayerIds(),
            player->GetPlayerId(),
            PacketIdentifier::S2CGameReadyNotification,
            notification);
    }
    return true;
}*/
bool RoomHandler::HandleGameReadyRequest(
    ClientSession& session,
    const RoomPacket::C2SGameReadyRequestPacket& packet
)
{
    /*--------------------------
          Packet Validation
    --------------------------*/

    if (packet.IsReady > 1)
    {
        RoomPacket::S2CGameReadyResponsePacket response{};

        response.IsReady = packet.IsReady;

        response.Result = PacketResultCode::InvalidPacket;

        PacketUtils::SendFixed(
            session,
            PacketIdentifier::S2CGameReadyResponse,
            response
        );
        return true;
    }

    const auto player = GetPlayer(session);

    const auto room = GetCurrentRoom(player);

    if (player == nullptr || room == nullptr)
    {
        RoomPacket::S2CGameReadyResponsePacket response{};

        response.IsReady = packet.IsReady;
        response.Result = PacketResultCode::NotInRoom;

        PacketUtils::SendFixed(
            session,
            PacketIdentifier::S2CGameReadyResponse,
            response
        );
        return true;
    }

    const PlayerId playerId = player->GetPlayerId();

    const uint8 isReady = packet.IsReady;

    auto sessionRef = std::static_pointer_cast<ClientSession>(session.shared_from_this());

    /*--------------------------------------
                    Room Job
    ---------------------------------------*/

    room->PushJob(
        [
            room,
            sessionRef,
            playerId,
            isReady
        ]()
        {
            RoomPacket::S2CGameReadyResponsePacket response{};

            response.IsReady = isReady;

            if (room->SetReady(playerId, isReady != 0))
            {
                response.Result = PacketResultCode::Success;
            }
            else
            {
                response.Result = PacketResultCode::InvalidState;
            }

            PacketUtils::SendFixed(
                *sessionRef,
                PacketIdentifier::S2CGameReadyResponse,
                response
            );

            if (response.Result != PacketResultCode::Success)
                return;

            RoomPacket::BroadGameReadyNotificationPacket notification{};

            notification.PlayerIdentifier = playerId;

            notification.IsReady = isReady;

            BroadcastFixed(
                *sessionRef,
                room->GetPlayerIds(),
                playerId,
                PacketIdentifier::S2CGameReadyNotification,
                notification
            );
        });
    return true;
}


//방장의 플레이어 강퇴 요청을 처리하고 참가자들에게 결과를 알립니다.
bool RoomHandler::HandlePlayerKickRequest(
    ClientSession& session,
    const RoomPacket::C2SPlayerKickRequestPacket& packet)
{
    //강퇴할 플레이어 번호를 응답에 담고 요청자의 현재 방을 찾습니다.
    RoomPacket::S2CPlayerKickResponsePacket response{};
    response.TargetPlayerIdentifier = packet.TargetPlayerIdentifier;
    const auto hostPlayer = GetPlayer(session);
    const auto room = GetCurrentRoom(hostPlayer);

    //방 참가 여부와 방장 권한을 확인하고 강퇴 대상을 검사합니다.
    if (hostPlayer == nullptr || room == nullptr)
        response.Result = PacketResultCode::NotInRoom;
    else if (room->GetHostPlayerId() != hostPlayer->GetPlayerId())
        response.Result = PacketResultCode::NotRoomHost;
    else if (room->GetState() != RoomState::Waiting)
        response.Result = PacketResultCode::InvalidState;
    else if (packet.TargetPlayerIdentifier == hostPlayer->GetPlayerId() ||
        room->Contains(packet.TargetPlayerIdentifier) == false)
        response.Result = PacketResultCode::InvalidState;
    else
        response.Result = PacketResultCode::Success;

    //강퇴 대상의 세션과 플레이어를 찾고 방의 참가자 목록에서 제거합니다.
    ClientSessionRef targetSession;
    std::shared_ptr<Player> targetPlayer;
    if (response.Result == PacketResultCode::Success)
    {
        targetSession = session.GetSessionManager().FindByPlayerId(packet.TargetPlayerIdentifier);
        targetPlayer = targetSession == nullptr ? nullptr : targetSession->GetPlayer();
        if (room->Leave(packet.TargetPlayerIdentifier) != LeaveRoomResult::Success)
            response.Result = PacketResultCode::InvalidState;
        else if (targetPlayer != nullptr)
            targetPlayer->LeaveRoom(room->GetRoomId());
        if (response.Result == PacketResultCode::Success)
            session.GetUdpService().RemoveByPlayerId(packet.TargetPlayerIdentifier);
    }

    //요청한 방장에게 강퇴 처리 결과를 보냅니다.
    PacketUtils::SendFixed(
        session,
        PacketIdentifier::S2CPlayerKickResponse,
        response);

    //강퇴에 성공하면 남은 참가자와 강퇴된 플레이어에게 결과를 알립니다.
    if (response.Result == PacketResultCode::Success)
    {
        LogRoomSuccess(
            "room_left",
            packet.TargetPlayerIdentifier,
            room->GetRoomId(),
            MakePlayerActionMessage(targetPlayer, "퇴장하셨습니다.") +
            " reason_code=" + std::to_string(static_cast<uint16>(
                RoomPacket::LeaveReasonCode::Kicked)) +
            " kicked_by=" + std::to_string(hostPlayer->GetPlayerId()) +
            " remaining_players=" + std::to_string(room->GetPlayerCount()));

        RoomPacket::BroadPlayerKickNotificationPacket notification{};
        notification.TargetPlayerIdentifier = packet.TargetPlayerIdentifier;
        notification.HostPlayerIdentifier = hostPlayer->GetPlayerId();
        notification.ReasonCode = RoomPacket::LeaveReasonCode::Kicked;
        BroadcastFixed(
            session,
            room->GetPlayerIds(),
            InvalidPlayerId,
            PacketIdentifier::S2CPlayerKickNotification,
            notification);
        if (targetSession != nullptr)
            PacketUtils::SendFixed(
                *targetSession,
                PacketIdentifier::S2CPlayerKickNotification,
                notification);
    }
    return true;
}

//방장의 게임 시작 요청을 검증하고 방을 로딩 상태로 변경합니다.
bool RoomHandler::HandleGameStartRequest(
    ClientSession& session,
    const RoomPacket::C2SGameStartRequestPacket& packet)
{
    //게임 시작 요청 패킷에는 별도로 사용할 값이 없습니다.
    static_cast<void>(packet);

    //요청한 플레이어와 현재 방을 가져옵니다.
    RoomPacket::S2CGameStartResponsePacket response{};
    uint32 gameRandomSeed = 0;
    const auto player = GetPlayer(session);
    const auto room = GetCurrentRoom(player);

    //방 참가 여부, 방장 권한, 방 상태와 모든 게스트의 준비 상태를 확인합니다.
    if (player == nullptr || room == nullptr)
        response.Result = PacketResultCode::NotInRoom;
    else if (room->GetHostPlayerId() != player->GetPlayerId())
        response.Result = PacketResultCode::NotRoomHost;
    else if (room->GetState() != RoomState::Waiting || room->AreAllGuestsReady() == false)
        response.Result = PacketResultCode::InvalidState;
    else
    {
        gameRandomSeed = static_cast<uint32>(UUIDUtils::FetchUUID());
		const std::vector<PlayerId> gamePlayerIds = room->GetPlayerIds();

        // 참가자 전원이 정확히 같은 schema를 협상한 방만 새 경로를 활성화합니다.
        // 하나라도 미협상 상태면 기존 3003/3004 경로로 시작해 구형 클라이언트를
        // 중간 상태에 빠뜨리지 않습니다.
        bool allSupportHostAuthority = true;
        for (const PlayerId roomPlayerId : gamePlayerIds)
        {
            const auto roomSession =
                session.GetSessionManager().FindByPlayerId(roomPlayerId);
            if (roomSession == nullptr || roomSession->IsConnected() == false ||
                roomSession->HasHostAuthorityCapability() == false)
            {
                allSupportHostAuthority = false;
                break;
            }
        }

        if (allSupportHostAuthority)
        {
            HostAuthorityWorldContext authorityContext{};
            if (room->StartHostAuthority(
                HostAuthorityPacket::ContentHash,
                gameRandomSeed,
                gamePlayerIds,
                authorityContext) == false)
            {
                response.Result = PacketResultCode::InvalidState;
            }
            else
            {
                response.Result = PacketResultCode::Success;
            }
        }
        else
        {
            response.Result = room->StartLegacyGame(gamePlayerIds)
                ? PacketResultCode::Success
                : PacketResultCode::InvalidState;
        }
    }

    //요청한 방장에게 게임 시작 처리 결과를 보냅니다.
    PacketUtils::SendFixed(
        session,
        PacketIdentifier::S2CGameStartResponse,
        response);

    //시작에 성공하면 시작 서버 틱과 랜덤 시드를 모든 참가자에게 알립니다.
    if (response.Result == PacketResultCode::Success)
    {
        RoomPacket::BroadGameStartNotificationPacket notification{};
        notification.StartServerTick = GetTickCount();
        notification.RandomSeed = gameRandomSeed;
        notification.SceneIdentifier = room->GetGameModeIdentifier();
        BroadcastFixed(
            session,
            room->GetPlayerIds(),
            InvalidPlayerId,
            PacketIdentifier::S2CGameStartNotification,
            notification);

        if (room->IsHostAuthorityActive())
            HostAuthorityHandler::SendAuthorityContextNotifications(session, room);
    }
    return true;
}

//플레이어의 스킨을 변경하고 다른 참가자들에게 알립니다.
bool RoomHandler::HandlePlayerSkinChangeRequest(
    ClientSession& session,
    const RoomPacket::C2SPlayerSkinChangeRequestPacket& packet)
{
    //요청한 스킨 번호를 응답에 담고 플레이어의 현재 방을 찾습니다.
    RoomPacket::S2CPlayerSkinChangeResponsePacket response{};
    response.SkinIdentifier = packet.SkinIdentifier;
    const auto player = GetPlayer(session);
    const auto room = GetCurrentRoom(player);

    //방에 참가한 플레이어만 스킨을 변경할 수 있습니다.
    if (player == nullptr || room == nullptr)
        response.Result = PacketResultCode::NotInRoom;
    else
    {
        player->ChangeSkin(packet.SkinIdentifier);
        response.Result = PacketResultCode::Success;
    }

    //요청한 플레이어에게 스킨 변경 결과를 보냅니다.
    PacketUtils::SendFixed(
        session,
        PacketIdentifier::S2CPlayerSkinChangeResponse,
        response);

    //변경에 성공하면 요청자를 제외한 참가자들에게 새로운 스킨을 알립니다.
    if (response.Result == PacketResultCode::Success)
    {
        RoomPacket::BroadPlayerSkinChangeNotificationPacket notification{};
        notification.PlayerIdentifier = player->GetPlayerId();
        notification.SkinIdentifier = player->GetSkinIdentifier();
        BroadcastFixed(
            session,
            room->GetPlayerIds(),
            player->GetPlayerId(),
            PacketIdentifier::S2CPlayerSkinChangeNotification,
            notification);
    }
    return true;
}
