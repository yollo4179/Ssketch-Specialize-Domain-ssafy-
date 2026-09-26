#include "pch.h"

#include "Session/ClientSession.h"
#include "Session/SessionManager.h"

#include "Handler/Evaluation/AiVerdictHandler.h"

#include "Network/Notifications/AiVerdictBroadcaster.h"

#include "Model/Room/Room.h"
#include "Model/Room/Managers/RoomManager.h"
#include "Model/Player/Player.h"

#include <atomic>
#include <cstring>
#include <string>
#include <unordered_set>
#include <vector>

namespace
{
	// revision 은 단조 증가만 하면 됩니다 - 받는 쪽은 같은 라운드 안에서 앞뒤만
	// 가립니다. 방마다 상태를 들지 않으려고 전역 카운터를 씁니다(Room 을 건드리지
	// 않기 위한 선택입니다).
	std::atomic<uint32> g_verdictRevision{ 0 };

	bool ParseVerdicts(
		const AiVerdictPacket::C2SHostAiVerdictRequestPrefix& request,
		PacketBytes payload,
		std::vector<AiVerdictRecord>& verdicts
	)
	{
		if (request.VerdictCount == 0 ||
			request.VerdictCount > AiVerdictPacket::MaximumVerdictCount)
			return false;

		verdicts.clear();
		verdicts.reserve(request.VerdictCount);

		std::unordered_set<PlayerId> seenTargets;

		size_t offset = 0;

		for (uint8 index = 0; index < request.VerdictCount; ++index)
		{
			if (offset + sizeof(AiVerdictPacket::AiVerdictEntryPrefix) > payload.size())
				return false;

			AiVerdictPacket::AiVerdictEntryPrefix entryPrefix{};

			std::memcpy(&entryPrefix, payload.data() + offset, sizeof(entryPrefix));

			offset += sizeof(entryPrefix);

			if (entryPrefix.TargetPlayerIdentifier == InvalidPlayerId)
				return false;

			if (entryPrefix.Score > AiVerdictPacket::MaximumScore)
				return false;

			// 정의되지 않은 비트가 서 있으면 거부합니다.
			if ((entryPrefix.Flags & ~AiVerdictPacket::KnownFlags) != 0)
				return false;

			if (entryPrefix.Reserved != 0)
				return false;

			if (entryPrefix.JudgeSourceValue > AiVerdictPacket::MaximumJudgeSource)
				return false;

			if (entryPrefix.CommentByteLength > AiVerdictPacket::MaximumCommentByteLength)
				return false;

			if (entryPrefix.SeenByteLength > AiVerdictPacket::MaximumSeenByteLength)
				return false;

			const size_t textBytes =
				static_cast<size_t>(entryPrefix.CommentByteLength) +
				static_cast<size_t>(entryPrefix.SeenByteLength);

			if (offset + textBytes > payload.size())
				return false;

			// 한 패킷에 같은 그림이 두 번 오면 거부합니다.
			if (seenTargets.insert(entryPrefix.TargetPlayerIdentifier).second == false)
				return false;

			AiVerdictRecord verdict{};

			verdict.TargetPlayerIdentifier = entryPrefix.TargetPlayerIdentifier;
			verdict.Score = entryPrefix.Score;
			verdict.Matched =
				(entryPrefix.Flags & AiVerdictPacket::FlagMatched) != 0;
			verdict.Source =
				static_cast<AiVerdictPacket::JudgeSource>(entryPrefix.JudgeSourceValue);

			if (entryPrefix.CommentByteLength > 0)
			{
				verdict.Comment.assign(
					reinterpret_cast<const char*>(payload.data() + offset),
					entryPrefix.CommentByteLength);

				offset += entryPrefix.CommentByteLength;
			}

			if (entryPrefix.SeenByteLength > 0)
			{
				verdict.Seen.assign(
					reinterpret_cast<const char*>(payload.data() + offset),
					entryPrefix.SeenByteLength);

				offset += entryPrefix.SeenByteLength;
			}

			verdicts.push_back(std::move(verdict));
		}

		// 선언한 길이의 합이 실제 payload 와 맞아야 합니다. 남거나 모자라면 거부합니다.
		return offset == payload.size();
	}

}

bool AiVerdictHandler::HandleHostAiVerdictRequest(
	ClientSession& session,
	const AiVerdictPacket::C2SHostAiVerdictRequestPrefix& request,
	PacketBytes payload
)
{
	if (request.GameLoopId == 0 || request.CurrentRound == 0)
		return false;

	std::vector<AiVerdictRecord> verdicts;

	if (ParseVerdicts(request, payload, verdicts) == false)
		return false;

	const auto player = session.GetPlayer();

	if (player == nullptr)
		return false;

	const PlayerId senderPlayerId = session.GetPlayerId();

	if (senderPlayerId == InvalidPlayerId)
		return false;

	const RoomId roomId = player->GetNowRoomId();

	if (roomId == InvalidRoomId)
		return false;

	const auto room = RoomManager::GetInstance()->FindRoom(roomId);

	if (room == nullptr)
		return false;

	auto sessionRef = std::static_pointer_cast<ClientSession>(session.shared_from_this());

	return room->PushJob(
		[
			room,
			sessionRef,
			player,
			roomId,
			senderPlayerId,
			gameLoopId = request.GameLoopId,
			currentRound = request.CurrentRound,
			verdicts = std::move(verdicts)
		]() mutable
		{
			if (player->GetNowRoomId() != roomId)
				return;

			// **호스트만 보낼 수 있습니다.** 2303/2400 과 같은 규칙입니다. 아무나
			// 점수를 밀어 넣을 수 있으면 순위를 마음대로 바꿀 수 있습니다.
			if (room->GetHostPlayerId() != senderPlayerId)
			{
				LogManager::ChannelWarn("evaluation", "ai_verdict_not_host",
					"room_id=" + std::to_string(roomId) +
					" player_id=" + std::to_string(senderPlayerId));
				return;
			}

			// 방에 없는 사람(판정하는 사이 나간 사람)의 그림 판정은 빼고 나머지만
			// 받습니다. 한 명이 나갔다고 묶음 전체를 버리면 남은 사람 모두의 AI 점수가
			// 사라집니다. 뺀 판정은 방송에도 싣지 않으므로, 화면에 보이는 AI 점수와
			// 평균에 들어간 AI 점수는 계속 같습니다.
			std::vector<AiVerdictRecord> accepted;
			accepted.reserve(verdicts.size());
			for (AiVerdictRecord& verdict : verdicts)
			{
				if (room->Contains(verdict.TargetPlayerIdentifier) == false)
				{
					LogManager::ChannelWarn("evaluation", "ai_verdict_unknown_target",
						"room_id=" + std::to_string(roomId) +
						" target_player_id=" +
						std::to_string(verdict.TargetPlayerIdentifier));
					continue;
				}
				accepted.push_back(std::move(verdict));
			}

			if (accepted.empty())
				return;

			// AI 는 평가자 한 명으로 평균에 들어갑니다. 그림 ID 는 그린 사람의
			// PlayerId 입니다(DrawingState::CreateArtworkSnapshots). 평균이 이미
			// 확정됐거나 라운드가 다르면 받지 않고, 받지 않은 점수는 방송하지도
			// 않습니다 - 화면에 보인 AI 점수가 평균에 없는 일이 생기지 않게 합니다.
			std::vector<AiEvaluationEntry> entries;
			entries.reserve(accepted.size());
			for (const AiVerdictRecord& verdict : accepted)
			{
				AiEvaluationEntry entry{};
				entry.ArtworkIdentifier = verdict.TargetPlayerIdentifier;
				entry.HalfPointScore = verdict.Score;
				entries.push_back(entry);
			}

			if (room->SubmitAiEvaluation(senderPlayerId, gameLoopId, currentRound, entries) == false)
			{
				LogManager::ChannelWarn("evaluation", "ai_verdict_rejected",
					"room_id=" + std::to_string(roomId) +
					" loop=" + std::to_string(gameLoopId) +
					" round=" + std::to_string(currentRound) +
					" count=" + std::to_string(entries.size()));
				return;
			}

			const uint32 revision = g_verdictRevision.fetch_add(1) + 1;

			AiVerdictBroadcaster::BroadcastVerdict(
				sessionRef->GetSessionManager(),
				*room,
				gameLoopId,
				currentRound,
				revision,
				accepted);

			LogManager::ChannelInfo("evaluation", "ai_verdict_broadcast",
				"room_id=" + std::to_string(roomId) +
				" loop=" + std::to_string(gameLoopId) +
				" round=" + std::to_string(currentRound) +
				" revision=" + std::to_string(revision) +
				" count=" + std::to_string(accepted.size()));
		}
	);
}
