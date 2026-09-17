#include "pch.h"

#include "Session/ClientSession.h"

#include "Handler/Evaluation/EvaluationHandler.h"

#include "Packets/Evaluation/EvaluationPacket.h"

#include "Model/Room/Room.h"
#include "Model/Room/Managers/RoomManager.h"
#include "Model/Player/Player.h"

#include <cstring>
#include <vector>

namespace
{
	bool ParseEvaluationEntries(
		const EvaluationPacket::C2SEvaluationSubmitRequestPrefix& request,
		PacketBytes payload,
		std::vector<EvaluationEntry>& evaluations
	)
	{
		if (request.EvaluationCount > EvaluationPacket::MaximumEvaluationCount)
			return false;

		evaluations.clear();

		evaluations.reserve(request.EvaluationCount);

		size_t offset = 0;

		for (uint8 index = 0;index < request.EvaluationCount;++index)
		{
			if (offset + sizeof(EvaluationPacket::EvaluationEntryPrefix) > payload.size())
				return false;

			EvaluationPacket::EvaluationEntryPrefix entryPrefix{};

			std::memcpy(
				&entryPrefix,
				payload.data() + offset,
				sizeof(entryPrefix)
			);

			offset += sizeof(entryPrefix);

			if (entryPrefix.CommentByteLength > EvaluationPacket::MaximumCommentByteLength)
				return false;

			if (offset + entryPrefix.CommentByteLength > payload.size())
				return false;

			std::string comment;

			if (entryPrefix.CommentByteLength > 0)
			{
				comment.assign(
					reinterpret_cast<const char*>(payload.data() + offset),
					entryPrefix.CommentByteLength
				);

				offset += entryPrefix.CommentByteLength;
			}

			EvaluationEntry evaluation{};

			evaluation.ArtworkIdentifier = entryPrefix.ArtworkIdentifier;
			evaluation.Score = entryPrefix.Score;
			evaluation.Comment = std::move(comment);
			evaluations.push_back(std::move(evaluation));
		}
		return offset == payload.size();
	}
}

bool EvaluationHandler::HandleDeathmatchResult(ClientSession& session,
    const EvaluationPacket::C2SDeathmatchResultRequestPrefix& request, PacketBytes payload)
{
    if (request.GameLoopId == 0 || request.PlayerCount < 2 ||
        request.PlayerCount > MaxRoomPlayerCount ||
        payload.size() != request.PlayerCount * sizeof(PlayerId))
        return false;
    const auto player = session.GetPlayer();
    if (!player) return false;
    const auto room = RoomManager::GetInstance()->FindRoom(player->GetNowRoomId());
    if (!room) return false;
    std::vector<PlayerId> order(request.PlayerCount);
    std::memcpy(order.data(), payload.data(), payload.size());
    return room->PushJob([room, host = session.GetPlayerId(), loop = request.GameLoopId,
        order = std::move(order)]() {
        if (!room->SubmitDeathmatchResult(host, loop, order))
            LogManager::ChannelWarn("game_loop", "deathmatch_result_rejected",
                "loop=" + std::to_string(loop) + " player_id=" + std::to_string(host));
    });
}

bool EvaluationHandler::HandleEvaluationSubmitRequest(
	ClientSession& session,
	const EvaluationPacket::C2SEvaluationSubmitRequestPrefix& request,
	PacketBytes payload
)
{
	std::vector<EvaluationEntry> evaluations;

	if (ParseEvaluationEntries(request, payload, evaluations) == false)
		return false;

	const auto player = session.GetPlayer();

	if (player == nullptr)
		return false;

	const PlayerId evaluatorPlayerId= session.GetPlayerId();

	if (evaluatorPlayerId == InvalidPlayerId)
		return false;

	const RoomId roomId = player->GetNowRoomId();

	if (roomId == InvalidRoomId)
		return false;

	const auto room = RoomManager::GetInstance()->FindRoom(roomId);

	if (room == nullptr)
		return false;

	return room->PushJob(
		[
			room,
			evaluatorPlayerId,
			gameLoopId = request.GameLoopId,
			currentRound = request.CurrentRound,
			evaluations = std::move(evaluations)
		]() mutable
		{
			room->SubmitEvaluation(
				evaluatorPlayerId,
				gameLoopId,
				currentRound,
				evaluations
			);
		}
	);
}
