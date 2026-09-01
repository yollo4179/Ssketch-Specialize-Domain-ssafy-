#include "pch.h"

#include <iostream>

#include "Network/Socket/SocketUtils.h"

bool ConnectTest(SOCKET& socket)
{ 

    socket = SocketUtils::CreateSocket();

    if (socket == INVALID_SOCKET)
    {
        std::cout
            << "Socket Create Failed : "
            << ::WSAGetLastError()
            << std::endl;

        return false;
    }

    sockaddr_in serverAddr{};

    serverAddr.sin_family = AF_INET;
    serverAddr.sin_port = ::htons(10'000);

    ::inet_pton(
        AF_INET,
        "127.0.0.1",
        &serverAddr.sin_addr
    );

    const int32 result = ::connect(
        socket,
        reinterpret_cast<sockaddr*>(&serverAddr),
        sizeof(serverAddr)
    );

    if (result == SOCKET_ERROR)
    {
        std::cout
            << "Connect Failed : "
            << ::WSAGetLastError()
            << std::endl;

        ::closesocket(socket);
        SocketUtils::Clear();
        return false;
    }

    std::cout
        << "Connected"
        << std::endl;
    return true;
}