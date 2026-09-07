#pragma once

#include "Model/Room/RoomTypes.h"
#include "Network/Packet/TCPPacketHeader.h"
#include "Network/Packet/UDPPacketHeader.h"
#include "Types.h"

#include <bit>
#include <cstddef>
#include <limits>

// feature/client-host의 실제 codec 계약입니다. v3 패키지의 권위/검증 원칙은 유지하되,
// proposal 번호/폭 대신 저장소 표준(TCP 4B, UDP 8B, RoomId u64, EntityId u16)을 씁니다.
class HostAuthorityPacket final
{
public:
	inline static constexpr uint8 MaximumInputCommandsPerBatch = 8;
	inline static constexpr uint8 MaximumSnapshotParts = 32;
	inline static constexpr uint8 MaximumCharactersPerRoom = 6;
	inline static constexpr uint16 KnownHeldButtons = 0x0003;
	inline static constexpr uint16 KnownPressedButtons = 0x0003;
	inline static constexpr uint16 FirePressedButton = 0x0002;
	inline static constexpr uint8 KnownCharacterStateFlags = 0x03;
	inline static constexpr uint16 ProtocolVersion = 3;
	inline static constexpr uint16 SchemaVersion = 1;
	// 아래 canonical descriptor의 SHA-256 첫 8B를 little-endian uint64로 읽은 값입니다.
	// SSketchHostAuthority/v3-adapted;TCP=u16-size,u16-id;UDP=TCP,u32-seq;
	// RoomId=u64;EntityId=u16;Input=3200,3201,22;Snapshot=3202,3203,51;
	// Common=7000-7002,7020-7023,7040-7043,7060-7063;Control=9101-9107
	inline static constexpr uint64 SchemaHash = 0x8B7E9F8D5769BD1Dull;
	inline static constexpr uint16 SimulationHz = 60;
	inline static constexpr uint16 InputSendHz = 30;
	inline static constexpr uint16 SnapshotHz = 30;
	inline static constexpr EntityId DynamicEntityBase =
		static_cast<EntityId>(DynamicEntityIdBase);
	// 정적 콘텐츠 manifest가 확정되기 전의 명시적 개발 값입니다. Ready 요청도 같은
	// 값을 보내야 하며, 실제 맵/아이템 hash가 정해지면 양쪽에서 함께 교체합니다.
	inline static constexpr uint64 ContentHash = 0;

	enum class InteractionTargetKind : uint8
	{
		Player = 0,
		WorldObject = 1
	};

	enum class CharacterActionState : uint8
	{
		None = 0,
		Interact = 1,
		Emote = 2
	};

	enum class GamePhase : uint8
	{
		Loading = 0,
		BaselineReady = 1,
		Countdown = 2,
		Playing = 3,
		Result = 4,
		Teardown = 5
	};

	enum class SimulationEndReason : uint16
	{
		HostLeft = 1,
		HostStalled = 2,
		ProtocolFailure = 3,
		Normal = 4
	};

	enum class MembershipState : uint8
	{
		Joined = 0,
		Disconnected = 1,
		Resumed = 2
	};

#pragma pack(push, 1)
	struct WorldContext
	{
		RoomId RoomIdentifier;
		uint32 WorldEpoch;
		uint32 AuthorityEpoch;
	};

	struct InputCommand
	{
		uint32 InputTick;
		int8 MoveX;
		int8 MoveZ;
		uint16 AimYaw;
		int16 AimPitch;
		uint16 HeldButtons;
		uint16 PressedButtons;
		uint32 ShotIdentifier;
		uint32 ViewTick;
	};

	struct C2SPlayerInputBatchPrefix
	{
		UDPPacketHeader Header;
		WorldContext Context;
		EntityId ActorEntityIdentifier;
		uint8 CommandCount;
	};

	struct CharacterStateRecord
	{
		EntityId EntityIdentifier;
		uint32 StateRevision;
		uint32 LastResolvedInputTick;
		float PositionX;
		float PositionY;
		float PositionZ;
		float VisualYaw;
		float MotorVelocityX;
		float MotorVelocityY;
		float MotorVelocityZ;
		float ExternalVelocityX;
		float ExternalVelocityY;
		float ExternalVelocityZ;
		uint8 Flags;
	};

	struct C2SHostWorldSnapshotPrefix
	{
		UDPPacketHeader Header;
		WorldContext Context;
		uint32 SnapshotIdentifier;
		uint32 HostTick;
		uint8 PartIndex;
		uint8 PartCount;
		uint8 CharacterCount;
	};

	struct C2SCharacterInteractionRequestPacket
	{
		TCPPacketHeader Header;
		InteractionTargetKind TargetKind;
		PlayerId TargetIdentifier;
		CharacterActionState Action;
	};

	struct S2CCharacterInteractionResponsePacket
	{
		TCPPacketHeader Header;
		uint16 Result;
		CharacterActionState Action;
	};

	struct S2CCharacterInteractionNotificationPacket
	{
		TCPPacketHeader Header;
		EntityId ActorEntityIdentifier;
		InteractionTargetKind TargetKind;
		PlayerId TargetIdentifier;
		CharacterActionState Action;
	};

	struct ObjectSpawnRecord
	{
		EntityId EntityIdentifier;
		uint32 PrefabDefinitionIdentifier;
		uint32 SpawnRevision;
		float PositionX;
		float PositionY;
		float PositionZ;
		float RotationX;
		float RotationY;
		float RotationZ;
		float RotationW;
		EntityId OwnerEntityIdentifier;
	};

	struct HostObjectSpawnPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		ObjectSpawnRecord Record;
	};

	struct ObjectDespawnRecord
	{
		EntityId EntityIdentifier;
		uint32 StateRevision;
		uint16 Reason;
		uint32 HostTick;
	};

	struct HostObjectDespawnPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		ObjectDespawnRecord Record;
	};

	struct StateEffectRecord
	{
		uint32 EffectInstanceIdentifier;
		EntityId TargetEntityIdentifier;
		uint16 DefinitionIdentifier;
		uint32 StartTick;
		uint32 EndTick;
		EntityId SourceEntityIdentifier;
	};

	struct HostStateEffectApplyPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		StateEffectRecord Record;
	};

	struct StateEffectRemovalRecord
	{
		uint32 EffectInstanceIdentifier;
		EntityId TargetEntityIdentifier;
		uint32 EndTick;
		uint16 Reason;
	};

	struct HostStateEffectRemovePacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		StateEffectRemovalRecord Record;
	};

	struct GameLifecycleRecord
	{
		uint32 LifecycleRevision;
		GamePhase Phase;
		uint32 EffectiveTick;
		uint32 RandomSeed;
	};

	struct HostGameLifecyclePacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		GameLifecycleRecord Record;
	};

	struct C2SGameLifecycleReadyPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		uint32 LifecycleRevision;
		uint32 BaselineRevision;
		uint8 IsReady;
	};

	struct S2CGameLifecycleReadyNotificationPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		EntityId ActorEntityIdentifier;
		uint32 LifecycleRevision;
		uint32 BaselineRevision;
		uint8 IsReady;
	};

	struct C2SProtocolCapabilityRequestPacket
	{
		TCPPacketHeader Header;
		uint16 RequestedProtocolVersion;
		uint16 RequestedSchemaVersion;
		uint64 RequestedSchemaHash;
	};

	struct S2CProtocolCapabilityResponsePacket
	{
		TCPPacketHeader Header;
		uint16 Result;
		uint16 NegotiatedProtocolVersion;
		uint16 NegotiatedSchemaVersion;
		uint64 NegotiatedSchemaHash;
	};

	struct S2CAuthorityContextNotificationPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		PlayerId HostPlayerIdentifier;
		EntityId SelfEntityIdentifier;
		uint16 SimulationFrequency;
		uint16 InputSendFrequency;
		uint16 SnapshotFrequency;
		EntityId DynamicEntityIdentifierBase;
		uint64 ContentHash;
		uint8 MaximumPlayers;
	};

	struct C2SSimulationReadyRequestPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		uint64 ContentHash;
	};

	struct S2CSimulationStartedNotificationPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		uint32 StartHostTick;
		uint32 RandomSeed;
	};

	struct S2CSimulationEndedNotificationPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		SimulationEndReason Reason;
	};

	struct S2CMembershipChangeNotificationPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		EntityId ActorEntityIdentifier;
		PlayerId PlayerIdentifier;
		MembershipState State;
		uint64 IngressOrder;
	};
#pragma pack(pop)

private:
	HostAuthorityPacket() = delete;
};

static_assert(std::endian::native == std::endian::little);
static_assert(sizeof(float) == 4 && std::numeric_limits<float>::is_iec559);
static_assert(sizeof(HostAuthorityPacket::WorldContext) == 16);
static_assert(sizeof(HostAuthorityPacket::InputCommand) == 22);
static_assert(sizeof(HostAuthorityPacket::C2SPlayerInputBatchPrefix) == 27);
static_assert(sizeof(HostAuthorityPacket::CharacterStateRecord) == 51);
static_assert(sizeof(HostAuthorityPacket::C2SHostWorldSnapshotPrefix) == 35);
static_assert(sizeof(HostAuthorityPacket::C2SCharacterInteractionRequestPacket) == 14);
static_assert(sizeof(HostAuthorityPacket::S2CCharacterInteractionResponsePacket) == 7);
static_assert(sizeof(HostAuthorityPacket::S2CCharacterInteractionNotificationPacket) == 16);
static_assert(sizeof(HostAuthorityPacket::ObjectSpawnRecord) == 40);
static_assert(sizeof(HostAuthorityPacket::HostObjectSpawnPacket) == 60);
static_assert(sizeof(HostAuthorityPacket::ObjectDespawnRecord) == 12);
static_assert(sizeof(HostAuthorityPacket::HostObjectDespawnPacket) == 32);
static_assert(sizeof(HostAuthorityPacket::StateEffectRecord) == 18);
static_assert(sizeof(HostAuthorityPacket::HostStateEffectApplyPacket) == 38);
static_assert(sizeof(HostAuthorityPacket::StateEffectRemovalRecord) == 12);
static_assert(sizeof(HostAuthorityPacket::HostStateEffectRemovePacket) == 32);
static_assert(sizeof(HostAuthorityPacket::GameLifecycleRecord) == 13);
static_assert(sizeof(HostAuthorityPacket::HostGameLifecyclePacket) == 33);
static_assert(sizeof(HostAuthorityPacket::C2SGameLifecycleReadyPacket) == 29);
static_assert(sizeof(HostAuthorityPacket::S2CGameLifecycleReadyNotificationPacket) == 31);
static_assert(sizeof(HostAuthorityPacket::C2SProtocolCapabilityRequestPacket) == 16);
static_assert(sizeof(HostAuthorityPacket::S2CProtocolCapabilityResponsePacket) == 18);
static_assert(sizeof(HostAuthorityPacket::S2CAuthorityContextNotificationPacket) == 47);
static_assert(sizeof(HostAuthorityPacket::C2SSimulationReadyRequestPacket) == 28);
static_assert(sizeof(HostAuthorityPacket::S2CSimulationStartedNotificationPacket) == 28);
static_assert(sizeof(HostAuthorityPacket::S2CSimulationEndedNotificationPacket) == 22);
static_assert(sizeof(HostAuthorityPacket::S2CMembershipChangeNotificationPacket) == 39);
