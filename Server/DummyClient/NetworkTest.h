#pragma once

#include <WinSock2.h>
#include <vector>

#include "Model/Player/Player.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Packets/Draw/DrawPacket.h"


bool ConnectTest(SOCKET& socket);
bool SendRecvTest(SOCKET Socket);
bool PacketBoundaryTest(SOCKET socket);
bool SendConnectRequest(SOCKET socket);
bool SessionManagerTest();

/*---------------------
		Room
---------------------*/
bool SendRoomCreateRequest(SOCKET socket);
bool SendRoomListRequest(SOCKET sokcet);
bool SendRoomJoinRequest(
	SOCKET socket,
	RoomId roomId,
	const std::string& password);

bool SendRoomFindByCodeRequest(
	SOCKET socket,
	uint32 roomCode);
/*------------------------
		Heartbeat
--------------------------*/
void HeartbeatLoop(SOCKET socket);


/*------------------------
			Draw
--------------------------*/
bool SendDrawStrokeChunkRequest(
	SOCKET socket,
	PlayerId targetPlayerId,
	uint64 strokeIdentifier,
	uint32 chunkSequence,
	DrawPacket::StrokeFlags flags,
	uint32 color,
	uint16 brushSize,
	const std::vector<DrawPacket::DrawPoint>& points);

bool SendDrawStrokeStorageTest(
	SOCKET socket,
	PlayerId targetPlayerId);

bool SendDrawClearRequest(
	SOCKET socket,
	PlayerId targetPlayerId);

bool SendDrawClearStorageTest(
	SOCKET socket,
	PlayerId targetPlayerId);


/*------------------------
			Undo
--------------------------*/
bool SendDrawUndoRequest(
	SOCKET socket,
	PlayerId targetPlayerId);

bool SendDrawUndoTest(
	SOCKET socket,
	PlayerId targetPlayerId);

bool SendDrawChunkSequenceTest(
    SOCKET socket,
    PlayerId targetPlayerId);




bool SendProtocolCapabilityTest(
	SOCKET socket);
bool SendGameReadyTest(
	SOCKET socket,
	bool isReady);

bool SendGameStartTest(
	SOCKET socket);