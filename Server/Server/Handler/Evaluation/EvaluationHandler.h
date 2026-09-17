#pragma once

#include "Types.h"

#include "Packets/PacketTypes.h"

#include "Packets/Evaluation/EvaluationPacket.h"

#include <vector>

class ClientSession;

struct EvaluationEntry;

class EvaluationHandler final
{
public:
	static bool HandleDeathmatchResult(ClientSession& session,
		const EvaluationPacket::C2SDeathmatchResultRequestPrefix& request, PacketBytes payload);
	static bool HandleEvaluationSubmitRequest(
		ClientSession& session,
		const EvaluationPacket::C2SEvaluationSubmitRequestPrefix& request,
		PacketBytes payload
	);

private:
	EvaluationHandler() = delete;
};
