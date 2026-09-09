#pragma once

#include "Model/Room/Types/RoomTypes.h"
#include "Types.h"

// Room이 Entity별로 보관하고 3004 snapshot에 복사하는 최신 캐릭터 상태입니다.
struct CharacterState
{
	EntityId EntityIdentifier = InvalidEntityId;
	uint32 ClientTick = 0;
	float PositionX = 0.0f;
	float PositionY = 0.0f;
	float PositionZ = 0.0f;
	float Yaw = 0.0f;
	float VelocityX = 0.0f;
	float VelocityY = 0.0f;
	float VelocityZ = 0.0f;
	uint16 StateFlags = 0;
	uint8 ActionState = 0;
	uint16 ActionSequence = 0;
	uint32 ActionStartTick = 0;
};
