#include "pch.h"

#include <iostream>

#include "SocketUtils.h"
#include "PacketParser.h"

#include <array>

int main()
{
    if (SocketUtils::Init() == false)
        return 0;

    SOCKET socket = ::socket(
        AF_INET,
        SOCK_STREAM,
        IPPROTO_TCP
    );

    if (socket == INVALID_SOCKET)
    {
        std::cout
            << "Socket Create Failed : "
            << ::WSAGetLastError()
            << std::endl;

        SocketUtils::Clear();
        return 0;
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
        return 0;
    }

    std::cout
        << "Connected"
        << std::endl;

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
    }
    else
    {
        std::cout
            << "Send : "
            << sendResult
            << " bytes"
            << std::endl;
    }

    PacketParser packetParser;
    std::array<char, PacketParser::MaxPacketSize> recvBuffer{};

    while (true)
    {
        const int32 recvResult = ::recv(
            socket,
            recvBuffer.data(),
            static_cast<int32>(recvBuffer.size()),
            0
        );

        if (recvResult == 0)
        {
            std::cout
                << "Disconnected From Server"
                << std::endl;
            break;
        }

        if (recvResult == SOCKET_ERROR)
        {
            std::cout
                << "Recv Failed : "
                << ::WSAGetLastError()
                << std::endl;
            break;
        }

        if (packetParser.Push(recvBuffer.data(), static_cast<uint32>(recvResult)) == false)
        {
            std::cout
                << "Packet Parse Failed"
                << std::endl;
            break;
        }
    }

    ::closesocket(socket);

    SocketUtils::Clear();

    return 0;
}
