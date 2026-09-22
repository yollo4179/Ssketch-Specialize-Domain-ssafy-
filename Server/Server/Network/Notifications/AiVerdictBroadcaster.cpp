#include "pch.h"

#include "Network/Notifications/AiVerdictBroadcaster.h"
#include "Network/Packet/PacketUtils.h"

#include "Model/Room/Room.h"
#include "Session/SessionManager.h"

std::vector<BYTE> AiVerdictBroadcaster::BuildVerdict(
	uint32 gameLoopId,
	uint8 currentRound,
	uint32 revision,
	const std::vector<AiVerdictRecord>& verdicts
)
{
	if (gameLoopId == 0 || currentRound == 0)
		return {};

	if (verdicts.empty() || verdicts.size() > AiVerdictPacket::MaximumVerdictCount)
		return {};

	AiVerdictPacket::S2CAiVerdictNotificationPrefix notification{};

	notification.GameLoopId = gameLoopId;
	notification.CurrentRound = currentRound;
	notification.VerdictCount = static_cast<uint8>(verdicts.size());
	notification.Revision = revision;

	std::vector<BYTE> bytes;

	PacketUtils::Append(bytes, notification);

	for (const AiVerdictRecord& verdict : verdicts)
	{
		if (verdict.TargetPlayerIdentifier == InvalidPlayerId)
			return {};

		if (verdict.Score > AiVerdictPacket::MaximumScore)
			return {};

		if (verdict.Comment.size() > AiVerdictPacket::MaximumCommentByteLength)
			return {};

		if (verdict.Seen.size() > AiVerdictPacket::MaximumSeenByteLength)
			return {};

		AiVerdictPacket::AiVerdictEntryPrefix entryPrefix{};

		entryPrefix.TargetPlayerIdentifier = verdict.TargetPlayerIdentifier;
		entryPrefix.Score = verdict.Score;
		entryPrefix.Flags = verdict.Matched ? AiVerdictPacket::FlagMatched : 0;
		entryPrefix.JudgeSourceValue = static_cast<uint8>(verdict.Source);
		entryPrefix.Reserved = 0;
		entryPrefix.CommentByteLength = static_cast<uint16>(verdict.Comment.size());
		entryPrefix.SeenByteLength = static_cast<uint16>(verdict.Seen.size());

		PacketUtils::Append(bytes, entryPrefix);

		// 길이 필드 둘이 본문보다 앞에 모여 있습니다. 순서를 지켜야 합니다.
		if (verdict.Comment.empty() == false)
			PacketUtils::Append(bytes, verdict.Comment);

		if (verdict.Seen.empty() == false)
			PacketUtils::Append(bytes, verdict.Seen);
	}

	auto* prefix =
		reinterpret_cast<AiVerdictPacket::S2CAiVerdictNotificationPrefix*>(bytes.data());

	PacketUtils::SetHeader(
		prefix->Header,
		PacketIdentifier::S2CAiVerdictNotification,
		bytes.size()
	);

	return bytes;
}

void AiVerdictBroadcaster::BroadcastVerdict(
	SessionManager& sessionManager,
	const Room& room,
	uint32 gameLoopId,
	uint8 currentRound,
	uint32 revision,
	const std::vector<AiVerdictRecord>& verdicts
)
{
	const auto bytes = BuildVerdict(gameLoopId, currentRound, revision, verdicts);

	if (bytes.empty())
		return;

	// 호스트도 함께 받습니다 - 호스트만 다른 값을 들고 있지 않게 됩니다.
	for (const PlayerId playerId : room.GetPlayerIds())
	{
		const auto session = sessionManager.FindByPlayerId(playerId);

		if (session == nullptr)
			continue;

		PacketUtils::SendBytes(*session, bytes);
	}
}
