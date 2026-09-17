#include "pch.h"
#include "Network/Notifications/EvaluationBroadcaster.h"
#include "Network/Packet/PacketUtils.h"
#include "Packets/Evaluation/EvaluationPacket.h"
#include "Model/Room/Room.h"
#include "Session/SessionManager.h"

std::vector<BYTE> EvaluationBroadcaster::BuildResult(const RoundEvaluationResult& result)
{
	if (result.ArtworkResults.size() > EvaluationPacket::MaximumEvaluationCount)
		return {};

	EvaluationPacket::S2CEvaluationResultNotificationPrefix notification{};

	notification.GameLoopId = result.GameLoopId;
	notification.CurrentRound = result.Round;
	notification.ArtworkResultCount = static_cast<uint8>(result.ArtworkResults.size());

	std::vector<BYTE> bytes;

	PacketUtils::Append(bytes, notification);

	for (const ArtworkEvaluationResult& artworkResult : result.ArtworkResults)
	{
		EvaluationPacket::ArtworkEvaluationResultPrefix artworkPrefix{};

		artworkPrefix.ArtworkIdentifier = artworkResult.ArtworkIdentifier;
		artworkPrefix.AverageScore = artworkResult.AverageScore;

		uint8 commentCount = 0;

		for (const std::string& comment : artworkResult.Comments)
		{
			if (comment.empty())
				continue;

			if (comment.size() > EvaluationPacket::MaximumCommentByteLength)
				continue;

			++commentCount;
		}

		artworkPrefix.CommentCount = commentCount;

		PacketUtils::Append(bytes, artworkPrefix);

		for (const std::string& comment : artworkResult.Comments)
		{
			if (comment.empty())
				continue;

			if (comment.size() > EvaluationPacket::MaximumCommentByteLength)
				continue;

			EvaluationPacket::CommentPrefix commentPrefix{};

			commentPrefix.CommentByteLength = static_cast<uint16>(comment.size());

			PacketUtils::Append(bytes, commentPrefix);

			PacketUtils::Append(bytes, comment);
		}
	}

	auto* prefix = reinterpret_cast<EvaluationPacket::S2CEvaluationResultNotificationPrefix*>(bytes.data());

	PacketUtils::SetHeader(
		prefix->Header,
		PacketIdentifier::S2CEvaluationResultNotification,
		bytes.size()
	);

	return bytes;
}

void EvaluationBroadcaster::BroadcastEvaluationResult(
    SessionManager& sessionManager, const Room& room, const RoundEvaluationResult& result)
{
    const auto bytes = BuildResult(result);
    if (bytes.empty())
        return;
	for (const PlayerId playerId : room.GetPlayerIds())
	{
		const auto session = sessionManager.FindByPlayerId(playerId);

		if (session == nullptr)
			continue;

		PacketUtils::SendBytes(
			*session,
			bytes
		);
	}
}
