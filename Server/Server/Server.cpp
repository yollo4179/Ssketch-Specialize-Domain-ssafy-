#include "pch.h"
#include <iostream>
#include "CorePch.h"

#include "SocketUtils.h"
#include "IocpCore.h"
#include "Listener.h"

#include "ClientSession.h"

int main()
{

	/* For Debug Memory Leak Check*/
    _CrtSetDbgFlag(_CRTDBG_ALLOC_MEM_DF | _CRTDBG_LEAK_CHECK_DF);
	int* 다들화이팅 = new int[10];

    if (SocketUtils::Init() == false)
        return 0;

    IocpCore iocpCore;

    Listener listener(
        iocpCore,
        []()->SessionRef
        {
            return std::make_shared<ClientSession>();
        }
    );

    if (listener.Start(10'000) == false)
    {
        std::cout
            << "Listener Start Failed"
            << std::endl;

        SocketUtils::Clear();
        return 0;
    }

    std::cout
        << "Server Start"
        << std::endl;

    while (true)
    {
        iocpCore.Dispatch(INFINITE);
    }


}
