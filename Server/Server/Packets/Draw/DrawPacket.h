#pragma once

#include "Network/Packet/TCPPacketHeader.h"
#include "Model/Room/Types/RoomTypes.h"
#include "Types.h"

class DrawPacket final
{
public:
	inline static constexpr uint8 MaximumPointCount = 64;

	enum class StrokeFlags :uint8
	{
		None =				0,
		Begin =				1 << 0,
		End =				1 << 1,
	};
#pragma pack(push,1)

	struct DrawPoint //normalized uint16 0~65'535
	{
		uint16				X;
		uint16				Y;
	};

	struct C2SDrawStrokeChunkRequestPrefix
	{
		TCPPacketHeader		Header;

		PlayerId			TargetPlayerIdentifier;

		uint64				StrokeIdentifier;
		uint32				ChunkSequence;

		StrokeFlags			Flags;
		uint32				Color; // RGBA8888: 0XRRGGBBAA
		uint16				BrushSize;

		uint8				PointCount;
	};

	struct S2CDrawStrokeChunkNotificationPrefix
	{
		TCPPacketHeader		Header;

		PlayerId			DrawerPlayerIdentifier;
		PlayerId			TargetPlayerIdentifier;

		uint64				StrokeIdentifier;
		uint32				ChunkSequence;

		StrokeFlags			Flags;
		uint32				Color;//RGBA8888: 0xRRGGBBAA
		uint16				BrushSize;

		uint8				PointCount;
	};

public:
	struct C2SDrawClearRequestPacket
	{
		TCPPacketHeader		Header;

		PlayerId			TargetPlayerIdentifier;

	};

	struct S2CDrawClearNotificationPacket
	{
		TCPPacketHeader		Header;

		PlayerId			ClearPlayerIdentifier;
		PlayerId			TargetPlayerIdentifier;
	};
public:
	struct C2SDrawUndoRequestPacket
	{
		TCPPacketHeader Header;

		PlayerId TargetPlayerIdentifier;
	};

	struct S2CDrawUndoNotificationPacket
	{
		TCPPacketHeader Header;

		PlayerId UndoPlayerIdentifier;
		PlayerId TargetPlayerIdentifier;

		uint64 StrokeIdentifier;
	};


#pragma pack(pop)

private:
	DrawPacket() = delete;
};


static_assert(sizeof(DrawPacket::StrokeFlags) == 1);
static_assert(sizeof(DrawPacket::DrawPoint) == 4);
static_assert(sizeof(DrawPacket::C2SDrawStrokeChunkRequestPrefix) == 32);
static_assert(sizeof(DrawPacket::S2CDrawStrokeChunkNotificationPrefix) == 40);
static_assert(sizeof(DrawPacket::C2SDrawClearRequestPacket) == 12);
static_assert(sizeof(DrawPacket::S2CDrawClearNotificationPacket) == 20);
static_assert(sizeof(DrawPacket::C2SDrawUndoRequestPacket) == 12);
static_assert(sizeof(DrawPacket::S2CDrawUndoNotificationPacket) == 28);