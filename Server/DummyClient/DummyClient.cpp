#include "pch.h"

#include <iostream>

#include "Network/Socket/SocketUtils.h"
#include "NetworkTest.h"

int main()
{
    if (SocketUtils::Init() == false)
        return 1;

    SOCKET socket = INVALID_SOCKET;

    if (ConnectTest(socket) == false)
    {
        SocketUtils::Clear();
        return 1;
    }

    /*-----------------------------
            Test Code Space
    -----------------------------*/

    if (LoginTest(socket) == false)
    {
        std::cout
            << "Login Test Failed"
            << std::endl;
    }

    /*-----------------------------
            Test Code Space
    -----------------------------*/

    std::cin.get();
    if (socket != INVALID_SOCKET)
    {
        ::closesocket(socket);
        socket = INVALID_SOCKET;
    }

    SocketUtils::Clear();

    return 0;
}