#pragma once

#include "Types.h"

#include "Packets/PacketTypes.h"

#include "Packets/Evaluation/EvaluationPacket.h"

#include <vector>

class ClientSession;
class Room;
class SessionManager;

struct EvaluationEntry;
struct RoundEvaluationResult;

class EvaluationHandler final
{
public:
	static bool HandleEvaluationSubmitRequest(
		ClientSession& session,
		const EvaluationPacket::C2SEvaluationSubmitRequestPrefix& request,
		PacketBytes payload
	);

	static void BroadcastEvaluationResult(
		SessionManager& sessionManager,
		Room& room,
		const RoundEvaluationResult& result
	);

private:
	EvaluationHandler() = delete;
};