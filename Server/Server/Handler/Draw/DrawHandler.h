#pragma once

#include "Packets/PacketTypes.h"
#include "Packets/Draw/DrawPacket.h"

class ClientSession;

class DrawHandler final
{
public:
	static bool HandleDrawStrokeChunk(
		ClientSession& session,
		const DrawPacket::C2SDrawStrokeChunkRequestPrefix& packet,
		PacketBytes payload
	);

	static bool HandleDrawClear(
		ClientSession& session,
		const DrawPacket::C2SDrawClearRequestPacket& packet
	);

	static bool HandleDrawUndo(
		ClientSession& session,
		const DrawPacket::C2SDrawUndoRequestPacket& packet
	);

private:
	DrawHandler() = delete;
};

