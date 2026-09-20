#pragma once

#include "Model/Room/Types/RoomTypes.h"

enum class GameLoopPhase : uint8 
{ 
	Daytime =			0,
	Night =				1,
	Dawn =				2,
	EvaluationResult =	3,
	Deathmatch = 4
};

enum class GameLoopStatus : uint8
{
	Idle =			0,
	Running =		1,
	Transition =	2,
	Finished =		3 
};

enum class GameLoopPhaseEndReason : uint8
{ 
	TimerExpired =		0,
	AllPlayersReady =	1,
	DebugSkip =			2,
	MatchAborted =		3 
};

enum class GameLoopEndReason : uint8 
{ 
	Completed =		0,
	HostLeft =		1,
	HostStalled =	2,
	ServerError =	3, 
	Aborted =		4 
};

enum class GameLoopTransitionStep : uint8 
{
	None =				0, 
	ClosingInput =		1, 
	FlushingDrawing =	2,
	SealingCanvas =		3,
	MovingHome =		4, 
	WaitingClients =	5,
	Completed =			6 
};

struct GameLoopState
{
	uint32 GameLoopId = 0;
	uint32 Revision = 0;
	GameLoopPhase Phase = GameLoopPhase::Daytime;
	GameLoopStatus Status = GameLoopStatus::Idle;
	uint8 CurrentRound = 1;
	uint8 TotalRounds = 3;
	uint32 PhaseStartServerTimeMs = 0;
	uint32 PhaseEndServerTimeMs = 0;
};

// Definition IDs are shared with the client catalog; 0 is reserved for no item.
// The range is "how many items are implemented". The client catalog is ordered so that
// implemented items come first, so granting past this point would make the client
// substitute something else — which silently skews the uniform draw above.
//
// Keep in sync with WeaponCatalog.asset's order:
//   1 bat, 2 pistol, 3 rocket launcher, 4 stun gun, 5 flashbang, 6 smoke grenade,
//   7 taser (planned), 8~11 unimplemented, 12~21 demo variants, 22~24 traps (unused).
inline constexpr uint32 MinimumNightItemDefinitionId = 1;
inline constexpr uint32 MaximumNightItemDefinitionId = 6;

struct NightItemGrant
{
	uint32 GameLoopId = 0;
	uint8 Round = 0;
	PlayerId PlayerIdentifier = InvalidPlayerId;
	uint32 ItemDefinitionId = 0;
};

