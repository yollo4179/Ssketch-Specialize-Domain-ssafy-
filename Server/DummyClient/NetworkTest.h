#pragma once

#include<WinSock2.h>

bool ConnectTest(SOCKET& socket);
bool SendRecvTest(SOCKET Socket);
bool PacketBoundaryTest(SOCKET socket);
bool LoginTest(SOCKET socket);
bool SessionManagerTest();

/*---------------------
		Room
---------------------*/
bool RoomCreateTest(SOCKET socket);
void HeartbeatLoop(SOCKET socket);