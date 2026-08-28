#include "pch.h"
#include <iostream>
#include "CorePch.h"


#include "SocketUtils.h"
#include "IocpCore.h"
#include "Listener.h"

#include "SessionManager.h"
#include "ClientSession.h"
#include "SendBuffer.h"

int main()
{
        
if (SocketUtils::Init() == false)
        return 0;

    IocpCore iocpCore;

    SessionManager sessionManager;

    Listener listener(
        iocpCore,
        [&sessionManager]()->SessionRef
        {
            return std::make_shared<ClientSession>(sessionManager);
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
