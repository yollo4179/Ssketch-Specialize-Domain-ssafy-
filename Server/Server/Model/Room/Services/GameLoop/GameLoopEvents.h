#pragma once

#include "Model/Room/Types/GameLoopTypes.h"
#include "Model/Evaluation/EvaluationTypes.h"
#include <variant>

// Domain snapshots, independent of packet layouts, sessions, and transport.
struct GameLoopStarted { GameLoopState State; };
struct GameRoundStarted { GameLoopState State; };
struct GameRoundEnded { GameLoopState State; };
struct GamePhaseStarted { GameLoopState State; };
struct NightItemsGranted { std::vector<NightItemGrant> Grants; };
struct GamePhaseEnded { GameLoopState State; GameLoopPhaseEndReason Reason; };
struct GameLoopEnded { GameLoopState State; GameLoopEndReason Reason; };
struct GamePhaseTransitionStarted
{
    GameLoopState State;
    uint32 TransitionId;
    GameLoopPhase NextPhase;
    GameLoopTransitionStep Step;
};
struct GamePhaseTransitionReady
{
    GameLoopState State;
    uint32 TransitionId;
    PlayerId PlayerIdentifier;
    uint8 ReadyPlayerCount;
};
struct EvaluationRoundFinalized { RoundEvaluationResult Result; };
struct MatchCompleted { HostAuthorityEndedInfo EndedInfo; };
struct MatchRankingPublished { MatchRankingResult Result; };
struct ArtworkOwnershipPublished
{
    uint32 GameLoopId;
    uint8 Round;
    std::vector<ArtworkOwnershipState> Artworks;
};

using GameLoopEvent = std::variant<GameLoopStarted, GameRoundStarted, GameRoundEnded,
    GamePhaseStarted, GamePhaseEnded, GameLoopEnded, GamePhaseTransitionStarted,
    GamePhaseTransitionReady, EvaluationRoundFinalized, MatchCompleted, MatchRankingPublished,
    ArtworkOwnershipPublished, NightItemsGranted>;

class IGameLoopEventSink
{
public:
    virtual ~IGameLoopEventSink() = default;
    // Synchronous on the room queue, outside the service mutex. Retain a copy if needed.
    // Implementations must not re-enter game-loop mutations or strongly own the room.
    virtual void Publish(const GameLoopEvent& event) = 0;
};
