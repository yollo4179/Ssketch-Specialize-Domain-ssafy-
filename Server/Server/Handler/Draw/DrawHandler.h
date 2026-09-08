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

private:
	DrawHandler() = delete;
};

