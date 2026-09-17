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
