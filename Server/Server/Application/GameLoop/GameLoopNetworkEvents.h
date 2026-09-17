#pragma once

#include "Model/Room/Services/GameLoop/GameLoopEvents.h"
#include <memory>

class Room;
class SessionManager;

// Application adapter: domain events -> existing wire-format broadcasts and completion flow.
class GameLoopNetworkEvents final : public IGameLoopEventSink
{
public:
    GameLoopNetworkEvents(std::weak_ptr<Room> room, SessionManager& sessions);
    void Publish(const GameLoopEvent& event) override;

private:
    std::weak_ptr<Room> _room;
    SessionManager& _sessions; // Server-wide lifetime, as with ClientSession's SessionManager reference.
};
