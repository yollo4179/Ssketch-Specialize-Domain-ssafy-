#include "pch.h"

#include <iostream>

#include "Network/Socket/SocketUtils.h"
#include "NetworkTest.h"

int main()
{
    if (SocketUtils::Init() == false)
        return 1;

  /*  SOCKET socket = INVALID_SOCKET;

    if (ConnectTest(socket) == false)
    {
        SocketUtils::Clear();
        return 1;
    }*/
   
    /*-----------------------------
            Test Code Space
    -----------------------------*/
    
    //PacketBoundaryTest(socket);
    SessionManagerTest();
    /*---------------------------
            Test Code Space
    -----------------------------*/
    //::closesocket(socket);

    SocketUtils::Clear();

    return 0;
}