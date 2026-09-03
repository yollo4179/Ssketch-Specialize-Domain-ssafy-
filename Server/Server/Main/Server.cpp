#include "pch.h"
#include <iostream>
#include "CorePch.h"

#include "Network/Socket/SocketUtils.h"
#include "Network/Iocp/IocpCore.h"
#include "Network/Listener/Listener.h"

#include "Session/SessionManager.h"
#include "Session/ClientSession.h"
#include "Network/Buffer/SendBuffer.h"
#include "Model/Player/PlayerManager.h"
#include "Threading/Scheduler/Scheduler.h"

#include "Handler/Heartbeat/HeartbeatHandler.h"

int main()
{

    /*------------------- 
            Log init
    --------------------*/
    //서버가 사용하는 중앙 로그를 가장 먼저 초기화
    LogConfig logConfig{};
    logConfig.directory = std::filesystem::path("Utils") / "logs";
    logConfig.level = LogLevel::Debug;
    if (!LogManager::Init(logConfig))
        return 1;

    //방 이벤트는 별도 파일과 중앙 server.log에 같이 기록
    if (!LogManager::RegisterChannel({
        .name = "room",
        .fileName = "room-events.log",
        .mirrorToSystem = true,
        .consoleEnabled = true }))
    {
        LogManager::Error(
            "log_channel_registration_failed",
            "channel=room");
        LogManager::Shutdown();
        return 1;
    }


    /*-------------------------
            Socket Init
    -------------------------*/
    if (SocketUtils::Init() == false)
    {
        LogManager::Error(
            "socket_initialization_failed",
            "WSAStartup failed");
        LogManager::Shutdown();
        return 1;
    }

    /*-------------------------
            Iocp Core
    -------------------------*/
    IocpCore iocpCore;

    SessionManager sessionManager;
    PlayerManager playerManager;

    Scheduler scheduler;

    scheduler.Start();

    scheduler.ScheduleEvery(
        std::chrono::seconds(5),
        [&sessionManager]()
        {
            HeartbeatHandler::Tick(
                sessionManager
            );
        }
    );


    /*------------------------
            Listener
    ------------------------*/
    Listener listener(
        iocpCore,
        [&sessionManager,
        &playerManager
        ]()->SessionRef
        {
            return std::make_shared<ClientSession>(
                sessionManager,
                playerManager);
        }
    );
    if (listener.Start(10'000) == false)
    {
        LogManager::Error(
            "listener_start_failed",
            "port=10000");

        SocketUtils::Clear();
        LogManager::Shutdown();
        return 1;
    }


    /*--------------------------------
            IOCP Workers
    -------------------------------*/
    
    const uint32 workerCount = std::max(1u, std::thread::hardware_concurrency());

    LogManager::Info("iocp_workers_start", "worker_count=" + std::to_string(workerCount));

    std::vector<std::thread> workers;
    workers.reserve(workerCount);
    
    for (uint32 i = 0;i < workerCount;++i)
    {
        workers.emplace_back(
            [&iocpCore, i]()
            {
                LogManager::Info(
                    "iocp_worker_started",
                    "worker_index=" +
                    std::to_string(i) +
                    " thread_id=" +
                    std::to_string(::GetCurrentThreadId())
                );


                while (iocpCore.Dispatch(INFINITE))
                {

                }

                LogManager::Info(
                    "iocp_worker_stopped",
                    "worker_index=" +
                    std::to_string(i) +
                    " thread_id=" +
                    std::to_string(::GetCurrentThreadId())
                );
            }
        );
    }
    LogManager::Info(
        "server_started",
        "port=10000");
    /*--------------------------------
                Main Wait
    --------------------------------*/

    for (std::thread& worker : workers)
    {
        if (worker.joinable())
            worker.join();
    }

}
