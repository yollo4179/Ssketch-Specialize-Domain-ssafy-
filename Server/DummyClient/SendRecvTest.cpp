#include "pch.h"

#include "Network/Socket/SocketUtils.h"


bool SendRecvTest(SOCKET socket)
{
    //================================
    //Send
    //================================
    const char message[] = "Hello";

    const int32 sendResult = ::send(
        socket,
        message,
        5,
        0
    );

    if (sendResult == SOCKET_ERROR)
    {
        std::cout
            << "Send Failed : "
            << ::WSAGetLastError()
            << std::endl;
        return false;
    }
    else
    {
        std::cout
            << "Send : "
            << sendResult
            << " bytes"
            << std::endl;
    }



    //=============================
    //Recv
    //==============================
    char recvBuffer[1024]{};

    const int32 recvResult = ::recv(
        socket,
        recvBuffer,
        sizeof(recvBuffer),
        0
    );

    if (recvResult == SOCKET_ERROR)
    {
        std::cout
            << "Recv Failed : "
            << ::WSAGetLastError()
            << std::endl;
    }
    else if (recvResult == 0)
    {
        std::cout
            << "Server Disconnected"
            << std::endl;
    }
    else
    {
        std::cout
            << "Recv : "
            << recvResult
            << " bytes"
            << std::endl;

        std::cout
            << "Message : "
            << std::string(recvBuffer, recvResult)
            << std::endl;
    }
    return true;
}