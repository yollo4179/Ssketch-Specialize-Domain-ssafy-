#include "pch.h"

#include "Handler/Draw/DrawHandler.h"

#include "Model/Player/Player.h"
#include "Model/Room/Room.h"

#include "Model/Room/Managers/RoomManager.h"

#include "Model/Draw/DrawingTypes.h"

#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

#include "Handler/Utils/PacketUtils.h"

#include <cstring>
#include <vector>

bool DrawHandler::HandleDrawStrokeChunk(
	ClientSession& session,
	const DrawPacket::C2SDrawStrokeChunkRequestPrefix& packet,
	PacketBytes payload
)
{
	if (packet.PointCount == 0 || packet.PointCount > DrawPacket::MaximumPointCount)
		return false;

	const size_t expectedPayloadSize = static_cast<size_t>(packet.PointCount) * sizeof(DrawPacket::DrawPoint);

	if (payload.size() != expectedPayloadSize)
		return false;

	constexpr uint8 allowedFlags =
		static_cast<uint8>(DrawPacket::StrokeFlags::Begin) |
		static_cast<uint8>(DrawPacket::StrokeFlags::End);

	const uint8 flagsValue = static_cast<uint8>(packet.Flags);

	if ((flagsValue & ~allowedFlags) != 0)
		return false;

	if (packet.TargetPlayerIdentifier == InvalidPlayerId)
		return false;

	if (packet.StrokeIdentifier == 0)
		return false;

	if (packet.BrushSize == 0)//brushsize 최대크기 정해지면 검증
		return false;

	const auto player = session.GetPlayer();

	if (player == nullptr || player->IsInRoom() == false)
		return true;

	const PlayerId drawerPlayerId = player->GetPlayerId();

	const RoomId roomId = player->GetNowRoomId();

	const auto room = RoomManager::GetInstance()->FindRoom(roomId);

	if (room == nullptr)
		return true;

	std::vector<DrawPacket::DrawPoint> points(packet.PointCount);

	std::memcpy(
		points.data(),
		payload.data(),
		expectedPayloadSize
	);

	const PlayerId targetPlayerId = packet.TargetPlayerIdentifier;
	const uint64 strokeIdentifier = packet.StrokeIdentifier;
	const uint32 chunkSequence = packet.ChunkSequence;
	const DrawPacket::StrokeFlags flags = packet.Flags;
	const uint32 color = packet.Color;
	const uint16 brushSize = packet.BrushSize;

	auto sessionRef = std::static_pointer_cast<ClientSession>(session.shared_from_this());

	room->PushJob(
		[
			room,
			sessionRef,
			player,
			drawerPlayerId,
			targetPlayerId,
			roomId,
			strokeIdentifier,
			chunkSequence,
			flags,
			color,
			brushSize,
			points = std::move(points)
		]()
		{
			if (player->GetNowRoomId() != roomId || room->Contains(drawerPlayerId) == false)
				return;

			if (room->Contains(targetPlayerId) == false)
				return;
			

			/*-------------------------------------
			
							Phase 검증
				평가 페이즈만 막으면 될것같음
				0:Day,Night, 1:Dawn
			
			--------------------------------------*/

			/*-------------------------------------
						Packet->Model
			-------------------------------------*/
			std::vector<DrawingPoint> drawingPoints;

			drawingPoints.reserve(points.size());

			for (const auto& point : points)
			{
				drawingPoints.push_back(
					DrawingPoint
					{
						point.X,
						point.Y
					}
				);
			}

			const uint8 flagsValue = static_cast<uint8>(flags);

			const bool isBegin = (flagsValue & static_cast<uint8>(DrawPacket::StrokeFlags::Begin)) != 0;
			
			const bool isEnd = (flagsValue & static_cast<uint8>(DrawPacket::StrokeFlags::End)) != 0;

			if (room->AppendDrawChunk(
				drawerPlayerId,
				targetPlayerId,
				strokeIdentifier,
				chunkSequence,
				isBegin,
				isEnd,
				color,
				brushSize,
				drawingPoints) == false)
			{
				return;
			}

			DrawPacket::S2CDrawStrokeChunkNotificationPrefix notification{};

			notification.DrawerPlayerIdentifier = drawerPlayerId;
			notification.TargetPlayerIdentifier = targetPlayerId;
			notification.StrokeIdentifier = strokeIdentifier;
			notification.ChunkSequence = chunkSequence;
			notification.Flags = flags;
			notification.Color = color;
			notification.BrushSize = brushSize;
			notification.PointCount = static_cast<uint8>(points.size());


			std::vector<BYTE> bytes;

			bytes.reserve(
				sizeof(notification) +
				points.size() *
				sizeof(DrawPacket::DrawPoint)
			);

			PacketUtils::Append(
				bytes,
				notification
			);

			for (const auto& point : points)
			{
				PacketUtils::Append(
					bytes,
					point
				);
			}
			auto* prefix =
				reinterpret_cast<DrawPacket::S2CDrawStrokeChunkNotificationPrefix*>(bytes.data());
			
			PacketUtils::SetHeader(
				prefix->Header,
				PacketIdentifier::S2CDrawStrokeChunkNotification,
				bytes.size()
			);
			

			SessionManager& sessionManager = sessionRef->GetSessionManager();

			for (const PlayerId roomPlayerId : room->GetPlayerIds())
			{
				if (roomPlayerId == drawerPlayerId)
					continue;

				const auto targetSession =
					sessionManager.FindByPlayerId(roomPlayerId);

				if (targetSession == nullptr)
					continue;

				PacketUtils::SendBytes(
					*targetSession,
					bytes
				);
			}
		}
	);

	return true;
}

bool DrawHandler::HandleDrawClear(
	ClientSession& session,
	const DrawPacket::C2SDrawClearRequestPacket& packet
)
{
	if (packet.TargetPlayerIdentifier == InvalidPlayerId)
		return false;

	const auto player = session.GetPlayer();

	if (player == nullptr || player->IsInRoom() == false)
		return true;

	const PlayerId clearPlayerId = player->GetPlayerId();
	const PlayerId targetPlayerId = packet.TargetPlayerIdentifier;
	const RoomId roomId = player->GetNowRoomId();
	const auto room = RoomManager::GetInstance()->FindRoom(roomId);

	if (room == nullptr)
		return true;

	auto sessionRef = std::static_pointer_cast<ClientSession>(session.shared_from_this());

	room->PushJob(
		[
			room,
			sessionRef,
			player,
			clearPlayerId,
			targetPlayerId,
			roomId
		]()
		{


			/*------------------------------
						validation
			-----------------------------*/

			if (player->GetNowRoomId() != roomId || room->Contains(clearPlayerId) == false)
				return;

			if (room->Contains(targetPlayerId) == false)
				return;

			/*------------------------

					Phase 제약

			-------------------------*/


			/*----------------------
					Model
			--------------------*/
			if (room->ClearDrawingBoard(targetPlayerId) == false)
				return;

			/*----------------------------
						Notification
			---------------------------*/

			DrawPacket::S2CDrawClearNotificationPacket notification{};

			notification.ClearPlayerIdentifier = clearPlayerId;
			notification.TargetPlayerIdentifier = targetPlayerId;

			/*-------------------------
					Broadcast
			--------------------------*/

			SessionManager& sessionManager = sessionRef->GetSessionManager();

			for (const PlayerId roomPlayerId : room->GetPlayerIds())
			{
				if (roomPlayerId == clearPlayerId)
					continue;

				const auto targetSession = sessionManager.FindByPlayerId(roomPlayerId);

				if (targetSession == nullptr)
					continue;

				PacketUtils::SendFixed(
					*targetSession,
					PacketIdentifier::S2CDrawClearNotification,
					notification
				);
			}
		}
	);
	return true;
}

bool DrawHandler::HandleDrawUndo(
	ClientSession& session,
	const DrawPacket::C2SDrawUndoRequestPacket& packet
)
{
	if (packet.TargetPlayerIdentifier == InvalidPlayerId)
		return false;

	const auto player = session.GetPlayer();

	if (player == nullptr || player->IsInRoom() == false)
		return true;

	const PlayerId undoPlayerId = player->GetPlayerId();
	const PlayerId targetPlayerId = packet.TargetPlayerIdentifier;
	const RoomId roomId = player->GetNowRoomId();
	const auto room = RoomManager::GetInstance()->FindRoom(roomId);

	if (room == nullptr)
		return true;

	auto sessionRef = std::static_pointer_cast<ClientSession>(session.shared_from_this());

	room->PushJob(
		[
			room,
			sessionRef,
			player,
			undoPlayerId,
			targetPlayerId,
			roomId
		]() {

			/*----------------------------
					Validation
			----------------------------*/
			if (player->GetNowRoomId() != roomId || room->Contains(undoPlayerId) == false)
				return;

			if (room->Contains((targetPlayerId) == false))
				return;


			/*----------------------------
					Phase
					전환 규칙
			----------------------------*/

			/*------------------------------
						Undo
			-------------------------------*/

			uint64 removedStrokeIdentifier = 0;

			if (room->UndoLastDrawStroke(
				undoPlayerId,
				targetPlayerId,
				removedStrokeIdentifier) == false
				)
			{
				return;
			}

			DrawPacket::S2CDrawUndoNotificationPacket notification{};

			notification.UndoPlayerIdentifier = undoPlayerId;
			notification.TargetPlayerIdentifier = targetPlayerId;
			notification.StrokeIdentifier = removedStrokeIdentifier;

			SessionManager& sessionManager = sessionRef->GetSessionManager();

			for (const PlayerId roomPlayerId : room->GetPlayerIds())
			{
				const auto targetSession = sessionManager.FindByPlayerId(roomPlayerId);

				if (targetSession == nullptr)
					continue;

				PacketUtils::SendFixed(
					*targetSession,
					PacketIdentifier::S2CDrawUndoNotification,
					notification
				);
			}

		}
	);
	return true;
}
