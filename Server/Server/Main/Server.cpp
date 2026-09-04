#include "pch.h"
#include <iostream>
#include "CorePch.h"

#include "Network/Socket/SocketUtils.h"
#include "Network/Iocp/IocpCore.h"
#include "Network/Listener/Listener.h"

#include "Session/SessionManager.h"
#include "Session/ClientSession.h"
#include "Network/Buffer/SendBuffer.h"
#include "Network/UDP/UdpService.h"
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
    // TCP SessionManager는 그대로 유지하고 UDP endpoint와 이동 상태만 전용 서비스가 처리합니다.
    auto udpService = std::make_shared<UdpService>(iocpCore, sessionManager);
    if (udpService->Start() == false)
    {
        LogManager::Error(
            "udp_service_start_failed",
            "port=" + std::to_string(UdpService::DefaultPort));
        SocketUtils::Clear();
        LogManager::Shutdown();
        return 1;
    }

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

    // WaitingRoom을 포함한 활성 Room의 최신 상태를 약 30Hz로 중계합니다.
    scheduler.ScheduleEvery(
        std::chrono::milliseconds(33),
        [weakUdpService = std::weak_ptr<UdpService>(udpService)]()
        {
            if (const auto service = weakUdpService.lock())
                service->BroadcastRoomSnapshots();
        });

    /*------------------------
            Listener
    ------------------------*/
    Listener listener(
        iocpCore,
        [&sessionManager,
        &playerManager,
        udpService
        ]()->SessionRef
        {
            return std::make_shared<ClientSession>(
                sessionManager,
                playerManager,
                *udpService);
        }
    );
    if (listener.Start(10'000) == false)
    {
        LogManager::Error(
            "listener_start_failed",
            "port=10000");

        udpService->Stop();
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
        "tcp_port=10000 udp_port=" +
        std::to_string(UdpService::DefaultPort));

    /*--------------------------------
                Main Wait
    --------------------------------*/

    for (std::thread& worker : workers)
    {
        if (worker.joinable())
            worker.join();
    }

}
