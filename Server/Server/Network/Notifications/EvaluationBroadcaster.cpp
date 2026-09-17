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

std::vector<BYTE> EvaluationBroadcaster::BuildMatchRanking(const MatchRankingResult& result)
{
    if (result.GameLoopId == 0 || result.Status == MatchRankingStatus::None ||
        result.Entries.empty() || result.Entries.size() > MaxRoomPlayerCount ||
        result.DeathmatchPlayers.size() > result.Entries.size())
        return {};
    EvaluationPacket::S2CMatchRankingNotificationPrefix prefix{};
    prefix.GameLoopId = result.GameLoopId;
    prefix.Status = static_cast<uint8>(result.Status);
    prefix.EntryCount = static_cast<uint8>(result.Entries.size());
    prefix.DeathmatchPlayerCount = static_cast<uint8>(result.DeathmatchPlayers.size());
    const auto size = sizeof(prefix) + result.Entries.size() * sizeof(EvaluationPacket::MatchRankingEntryRecord)
        + result.DeathmatchPlayers.size() * sizeof(PlayerId);
    PacketUtils::SetHeader(prefix.Header, PacketIdentifier::S2CMatchRankingNotification, size);
    std::vector<BYTE> bytes;
    PacketUtils::Append(bytes, prefix);
    for (const auto& entry : result.Entries)
        PacketUtils::Append(bytes, EvaluationPacket::MatchRankingEntryRecord{
            entry.PlayerIdentifier, entry.TotalScore, entry.Rank});
    for (const auto player : result.DeathmatchPlayers)
        PacketUtils::Append(bytes, player);
    return bytes;
}

void EvaluationBroadcaster::BroadcastMatchRanking(
    SessionManager& sessions, const Room& room, const MatchRankingResult& result)
{
    const auto bytes = BuildMatchRanking(result);
    if (bytes.empty()) return;
    for (const auto player : room.GetPlayerIds())
        if (const auto session = sessions.FindByPlayerId(player))
            PacketUtils::SendBytes(*session, bytes);
    LogManager::ChannelInfo("game_loop", "match_ranking_2302",
        "loop=" + std::to_string(result.GameLoopId) + " status=" +
        std::to_string(static_cast<uint8>(result.Status)) + " entries=" +
        std::to_string(result.Entries.size()) + " deathmatch_players=" +
        std::to_string(result.DeathmatchPlayers.size()));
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
