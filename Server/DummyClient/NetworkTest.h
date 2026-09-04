#pragma once

#include<WinSock2.h>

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





void HeartbeatLoop(SOCKET socket);