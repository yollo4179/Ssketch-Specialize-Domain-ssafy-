#pragma once

#include "Model/Room/Types/RoomTypes.h"
#include "Network/Packet/TCPPacketHeader.h"
#include "Network/Packet/UDPPacketHeader.h"
#include "Types.h"

#include <bit>
#include <cstddef>
#include <limits>

// 호스트 권위 wire 계약입니다.
//
// 핵심 신뢰 경계:
// - 참가자는 2000로 "입력"만 보낼 수 있고 좌표를 확정하지 못합니다.
// - 서버는 세션의 actor를 붙여 2001를 현재 Unity 호스트 한 명에게만 전달합니다.
// - 호스트만 2002 확정 상태를 만들며, 서버 검증을 통과한 상태만 2003가 됩니다.
// - WorldContext 세 값은 이전 게임/이전 호스트의 늦은 패킷을 차단하는 epoch fence입니다.
//
// 2000~2003 UDP와 2500~2504 TCP는 v3 표준안의 8B header/필드 폭을 그대로 사용합니다.
// 기존 2700번대 TCP 구조체는 저장소의 일반 TCP header(4B)를 유지합니다.
class HostAuthorityPacket final
{
public:
	inline static constexpr uint32 PaintingPrefabDefinitionIdentifier = 646;
	inline static constexpr uint8 MaximumInputCommandsPerBatch = 8;
	inline static constexpr uint8 MaximumSnapshotParts = 32;
	inline static constexpr uint8 MaximumCharactersPerRoom = 4;
	// bit0 Sprint, bit1 InteractHold, bit2 Aiming(조준 중).
	// Aiming이 서 있는 tick에서 호스트는 캐릭터가 이동 방향이 아니라 aimYaw를
	// 보도록 확정합니다. 조준 여부는 클라이언트의 로컬 카메라 상태라 서버도 호스트도
	// 독자적으로 알 수 없으므로 입력에 실려 옵니다(PACKET_SPEC.md §9.4).
	inline static constexpr uint16 KnownHeldButtons = 0x0007;
	inline static constexpr uint16 KnownPressedButtons = 0x0003;
	inline static constexpr uint16 FirePressedButton = 0x0002;
	inline static constexpr uint16 KnownCharacterStateFlags = 0x007F;
	inline static constexpr uint16 KnownBodyStateFlags = 0x0007;
	inline static constexpr uint16 ProtocolVersion = 4;
	inline static constexpr uint16 SchemaVersion = 3;
	// 클라이언트/서버가 같은 고정 크기 schema로 빌드됐는지 2500에서 비교합니다.
	// 값이 다르면 게임을 시작하지 않으며, 부분 호환으로 억지 진행하지 않습니다.
	inline static constexpr uint64 SchemaHash = 0x53534B4452370004ull;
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

	enum class ObjectAction : uint8
	{
		PickupWeapon = 0, EquipWeapon = 1, UnequipWeapon = 2, DropWeapon = 3,
		BeginCarryPainting = 4, CancelCarryPainting = 5,
		PickupDroppedPainting = 6, DropPainting = 7, PlacePainting = 8
	};

	enum class ObjectResultCode : uint16
	{
		Success = 0, Pending = 1, Rejected = 2, RevisionMismatch = 3,
		SlotOccupied = 4, InvalidState = 5, Cancelled = 6, Expired = 7
	};

	enum class ObjectMode : uint8
	{
		WorldDynamic = 0, WorldStatic = 1, OwnedHidden = 2,
		Equipped = 3, Carried = 4, Placed = 5
	};

	enum class ObjectChangeKind : uint16
	{
		ObjectState = 1, EquipmentState = 2, InventoryState = 3
	};

	enum class AttackChangeKind : uint16
	{
		AttackResult = 1
	};

	enum class AttackMode : uint8
	{
		Melee = 0, Hitscan = 1
	};

	enum class AttackOutcome : uint8
	{
		Rejected = 0, Miss = 1, World = 2, Entity = 3
	};

	enum class WorldChangeKind : uint16
	{
		Phase = 10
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

	enum class MigrationRestoreDisposition : uint8
	{
		SeedApplied = 1,
		SpawnFallback = 2
	};

#pragma pack(push, 1)
	struct WorldContext
	{
		// RoomIdentifier만 같아서는 부족합니다. 방을 재사용하거나 호스트가 교체되면
		// epoch도 바뀌므로, 세 값이 전부 일치하는 패킷만 현재 월드에 적용합니다.
		uint32 RoomIdentifier;
		uint32 WorldEpoch;
		uint32 AuthorityEpoch;
	};
	//RoomIdentifier; 어느 방에 속해있는지에 대한 식별자
	// 그 방의 몇 번째 월드/게임 세션인가 - 몇번 반복했지?
	//AuthorityEpoch; 현재 호스트가 몇 번째 권위자인지 - 호스트가 바뀌면 증가

	struct HostTCPPacketHeader
	{
		// 9100번대 control plane 전용 8B TCP header입니다. sequence는 요청/응답
		// 상관관계에 쓰며 payload 구조체에는 중복 requestId를 넣지 않습니다.
		uint16 size;
		uint16 packetId;
		uint32 sequence;
	};
	//Sequence는 검증용임니다. TCP는 순서 보장과 재전송을 제공하므로, 패킷이 유실되거나 중복되면 안되니까.

	struct InputCommand
	{
		// 카메라 기준 입력은 클라이언트에서 월드 기준 int8 축으로 바꿉니다.
		// input tick 중복/역전은 Unity 호스트의 HostInputBuffer가 최종 제거합니다.
		uint32 InputTick;
		int8 MoveX;
		int8 MoveZ;
		uint16 AimYaw;
		int16 AimPitch;
		uint16 HeldButtons;
		uint16 PressedButtons;
		uint32 ShotIdentifier;
		uint32 ViewTick;
		// TCP 장비 확정보다 UDP Fire가 먼저 도착해도 어떤 revision으로 쐈는지
		// 검증할 수 있도록 발사 입력에 장비 fence를 함께 싣습니다.
		uint32 EquippedObjectEntityIdentifier;
		uint32 EquipmentRevision;
		// 조준선이 나가는 원점의 캐릭터 기준 오프셋(cm, 월드 축).
		// aimYaw/aimPitch는 방향만 주므로 이것이 없으면 호스트가 원점을 눈높이로
		// 가정해야 합니다. 견착 카메라는 어깨 너머로 비껴 있어 두 시선이 평행해지고,
		// 평행선은 만나지 않으므로 탄착이 조준선에서 일정하게 빗나갑니다.
		int16 ViewOriginX;
		int16 ViewOriginY;
		int16 ViewOriginZ;
	};
	//ShotIdentifier: 의미있는 발사시에만 증가(유효한 클라의 발사를 식별)
	//hostTick: 호스트가 권위 있게 부여하는 월드 시뮬레이션 시간축
	//스냅샷 도착: 로컬틱= 호스트 틱 , 매틱 버퍼에 입력 (push) + (++localtick)

	struct C2SPlayerInputBatchPrefix
	{
		// 2000과 2001가 공유하는 고정 prefix입니다. C2S의 Actor 값은 주장일 뿐이며,
		// 서rmfja 합된 세션 EntityId와 일치시킨 뒤에만 중계합니다.
		UDPPacketHeader Header;
		WorldContext Context;
		uint32 ActorEntityIdentifier;
		uint8 CommandCount;
	};
	//

	struct CharacterStateRecord
	{
		// Unity 호스트가 CharacterMotor/충돌을 한 tick 처리한 결과입니다.
		// LastResolvedInputTick은 게스트가 어느 입력까지 버릴지 결정하는 ACK 역할도 합니다.
		uint32 EntityIdentifier;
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
		uint16 Flags;
		uint8 MovementMode;
		uint16 MoveSpeedRateBasisPoints;
		uint32 StunUntilTick;
		uint32 NextJumpTick;
		uint32 JumpBufferUntilTick;
		uint32 CoyoteUntilTick;
		uint16 ActionIdentifier;
		uint32 ActionSequence;
		uint32 ActionStartTick;
		uint32 LastEffectIdentifier;
		uint32 CarriedPaintingEntityIdentifier;
	};
	//StunUntilTick 이틱 전까지는 기절
	// MovementMode: 현재 이동 상태입니다. 예: 걷기, 달리기, 점프, 낙하, 기절, 넉백.
	//NextJumpTick: 다음 점프가 허용되는 가장 이른 틱입니다  점프 쿨다운 또는 연속 점프 방지
	//JumpBufferUntilTick: 착지 직전에 눌린 점프를 잠시 기억하는 마감 틱입니다.
	//CoyoteUntilTick: 발판에서 떨어진 직후에도 점프를 잠시 허용하는 마감 틱입니다.
	//ActionIdentifier: 현재 실행 중인 액션 종류 ID입니다. 예: 공격, 재장전, 상호작용, 그림 들기.
	// ActionSequence: 같은 액션의 시작·취소·완료 순서를 구분하는 증가 번호입니다.
	// ActionStartTick: 현재 액션이 시작된 서버 틱입니다.
	//CarriedPaintingEntityIdentifier: 들고 있는 그림 오브젝트의 엔티티 ID

	struct BodyStateRecord
	{
		// 캐릭터 외 동적 Rigidbody의 확정 상태입니다. 생성/삭제 자체는 Common 대역의
		// 신뢰성 있는 TCP 이벤트가 담당하고, 이 레코드는 연속 물리 상태만 운반합니다.
		uint32 EntityIdentifier;
		uint32 StateRevision;
		float PositionX;
		float PositionY;
		float PositionZ;
		float RotationX;
		float RotationY;
		float RotationZ;
		float RotationW;
		float LinearVelocityX;
		float LinearVelocityY;
		float LinearVelocityZ;
		float AngularVelocityX;
		float AngularVelocityY;
		float AngularVelocityZ;
		uint16 Flags;
	};

	struct C2SHostWorldSnapshotPrefix
	{
		// 2002과 2003가 공유하는 prefix입니다. 서버는 발신자가 현재 호스트인지와
		// WorldContext/단조 snapshot을 확인하지만 물리적으로 타당한 좌표인지는 재계산하지 않습니다.
		UDPPacketHeader Header;
		WorldContext Context;
		uint32 SnapshotIdentifier;
		uint32 HostTick;
		uint32 EventWatermark;
		uint8 PartIndex;
		uint8 PartCount;
		uint8 CharacterCount;
		uint8 BodyCount;
	};
	

	struct HostClockProbePacket
	{
		// 2505와 2506은 C2S→S2C 경로이며 header의 packetId만 다르고 payload를 보존합니다.
		UDPPacketHeader Header;
		WorldContext Context;
		uint32 ProbeIdentifier;
		uint32 ActorEntityIdentifier;
		uint64 ClientSendMicroseconds;
	};

	struct HostClockReplyPacket
	{
		// 2507과 2508은 C2S→S2C 경로이며 같은 측정값을 사용합니다. 서버는 시각을 만들지
		// 않고 현재 권위 호스트가 보낸 값인지와 요청 actor의 목적지만 검증합니다.
		UDPPacketHeader Header;
		WorldContext Context;
		uint32 ProbeIdentifier;
		uint32 ActorEntityIdentifier;
		uint64 ClientSendMicroseconds;
		uint64 HostReceiveMicroseconds;
		uint64 HostSendMicroseconds;
		uint32 HostTick;
		uint64 HostTickEndMicroseconds;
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

	struct C2SProtocolCapabilityRequestPacket
	{
		// 2500 C2S: 방 입장 후가 아니라 TCP 연결 직후 협상합니다. 그래야 GameStart가
		// 모든 참가자의 v3 지원 여부를 확인한 뒤 권위 월드를 열 수 있습니다.
		HostTCPPacketHeader Header;
		uint16 RequestedProtocolVersion;
		uint16 RequestedSchemaVersion;
		uint64 RequestedSchemaHash;
	};

	struct S2CProtocolCapabilityResponsePacket
	{
		HostTCPPacketHeader Header;
		uint16 Result;
		uint16 NegotiatedProtocolVersion;
		uint16 NegotiatedSchemaVersion;
		uint64 NegotiatedSchemaHash;
	};

	struct S2CAuthorityContextNotificationPacket
	{
		// 2502 S2C: 누가 호스트인지, 나는 어떤 Entity인지, 몇 Hz로 입력/상태를
		// 처리할지를 한 번에 고정합니다. 이 메시지 전에는 2000을 보내면 안 됩니다.
		HostTCPPacketHeader Header;
		WorldContext Context;
		uint32 HostPlayerIdentifier;
		uint32 SelfEntityIdentifier;
		uint16 SimulationFrequency;
		uint16 InputSendFrequency;
		uint16 SnapshotFrequency;
		uint32 DynamicEntityIdentifierBase;
		uint64 ContentHash;
		uint8 MaximumPlayers;
	};

	struct C2SSimulationReadyRequestPacket
	{
		HostTCPPacketHeader Header;
		WorldContext Context;
		uint64 ContentHash;
	};

	struct S2CHostMigrationSeedNotificationPrefix
	{
		HostTCPPacketHeader Header;
		WorldContext Context;
		uint64 MigrationIdentifier;
		uint8 HasSeed;
		uint8 CharacterCount;
	};

	struct HostMigrationCharacterSeedRecord
	{
		uint32 EntityIdentifier;
		float PositionX;
		float PositionY;
		float PositionZ;
		float VisualYaw;
	};

	struct C2SHostMigrationReadyRequestPacket
	{
		HostTCPPacketHeader Header;
		WorldContext Context;
		uint64 MigrationIdentifier;
		MigrationRestoreDisposition Disposition;
	};

	struct S2CSimulationStartedNotificationPacket
	{
		HostTCPPacketHeader Header;
		WorldContext Context;
		uint32 StartHostTick;
		uint32 RandomSeed;
	};

	struct S2CSimulationEndedNotificationPacket
	{
		HostTCPPacketHeader Header;
		WorldContext Context;
		SimulationEndReason Reason;
	};

	struct S2CMembershipChangeNotificationPacket
	{
		HostTCPPacketHeader Header;
		WorldContext Context;
		uint32 ActorEntityIdentifier;
		uint32 PlayerIdentifier;
		MembershipState State;
		uint64 IngressOrder;
	};
	struct C2SObjectInteractionRequestPacket
	{
		HostTCPPacketHeader Header; WorldContext Context; uint64 RequestIdentifier;
		uint32 InputTick; ObjectAction Action; uint32 ObjectEntityIdentifier;
		uint32 ExpectedObjectRevision; uint32 ExpectedEquipmentRevision;
		uint32 TargetEntityIdentifier; uint32 PlacementSlotIdentifier; uint64 AttemptIdentifier;
	};

	struct S2CHostObjectInteractionNotificationPacket
	{
		HostTCPPacketHeader Header; WorldContext Context; uint64 RequestIdentifier;
		uint32 InputTick; ObjectAction Action; uint32 ObjectEntityIdentifier;
		uint32 ExpectedObjectRevision; uint32 ExpectedEquipmentRevision;
		uint32 TargetEntityIdentifier; uint32 PlacementSlotIdentifier; uint64 AttemptIdentifier;
		uint32 ActorEntityIdentifier; uint64 IngressOrder;
	};

	struct C2SHostObjectInteractionResultRequestPacket
	{
		HostTCPPacketHeader Header; WorldContext Context; uint64 RequestIdentifier;
		uint32 ActorEntityIdentifier; ObjectResultCode Result; uint32 CommittedSequence;
		uint64 AttemptIdentifier; uint32 HostTick;
	};

	struct S2CObjectInteractionResponsePacket
	{
		HostTCPPacketHeader Header; WorldContext Context; uint64 RequestIdentifier;
		uint32 ActorEntityIdentifier; ObjectResultCode Result; uint32 CommittedSequence;
		uint64 AttemptIdentifier; uint32 HostTick;
	};

	struct C2SHostObjectStateCommitRequestPrefix
	{
		HostTCPPacketHeader Header; WorldContext Context; uint32 CommitSequence;
		uint32 HostTick; uint32 ActorEntityIdentifier; uint64 RequestIdentifier;
		uint16 ChangeCount; uint16 PayloadBytes;
	};

	struct ObjectChangeHeader
	{
		ObjectChangeKind Kind; uint16 PayloadBytes; uint32 AudienceEntityIdentifier;
	};

	struct ObjectStateRecord
	{
		uint32 ObjectEntityIdentifier; uint32 ObjectRevision; uint32 DefinitionIdentifier;
		uint8 ObjectKind; ObjectMode Mode; uint32 HolderEntityIdentifier;
		uint16 AttachmentIdentifier; uint16 RoundIndex; uint32 PaintingIdentifier;
		uint32 CanvasIdentifier; uint32 CanvasRevision;
		float PositionX; float PositionY; float PositionZ;
		float RotationX; float RotationY; float RotationZ; float RotationW;
		float LinearVelocityX; float LinearVelocityY; float LinearVelocityZ;
		float AngularVelocityX; float AngularVelocityY; float AngularVelocityZ;
	};
	struct C2SArtworkHouseEntryPacket
	{
		TCPPacketHeader Header;
		WorldContext Context;
		uint32 GameLoopId;
		uint8 Round;
		EntityId ObjectEntityIdentifier;
		PlayerId HouseOwnerPlayerIdentifier;
		// House owner 0 means outside. Sequence orders both entry and exit events.
		uint32 Sequence;
	};
	struct S2CArtworkOwnershipPrefix
	{
		TCPPacketHeader Header;
		uint32 GameLoopId;
		uint8 Round;
		uint8 ArtworkCount;
	};
	struct ArtworkOwnershipRecord
	{
		uint64 ArtworkIdentifier;
		PlayerId OriginalOwner;
		PlayerId CurrentOwner;
		PlayerId Carrier;
		PlayerId CurrentHouseOwner;
	};

	struct EquipmentStateRecord
	{
		uint32 ActorEntityIdentifier; uint32 EquipmentRevision;
		uint32 EquippedObjectEntityIdentifier; uint32 CarriedPaintingEntityIdentifier;
	};

	struct InventoryStateRecord
	{
		uint32 ActorEntityIdentifier; uint32 InventoryRevision;
		uint32 OwnedWeaponEntityIdentifier; uint32 CooldownUntilTick;
	};

	struct C2HAttackResultRequestPrefix
	{
		HostTCPPacketHeader Header; WorldContext Context; uint32 CommitSequence;
		uint32 HostTick; uint32 ActorEntityIdentifier; uint64 RequestIdentifier;
		uint16 ChangeCount; uint16 PayloadBytes;
	};

	struct AttackChangeHeader
	{
		AttackChangeKind Kind; uint16 PayloadBytes; uint32 AudienceEntityIdentifier;
	};

	struct AttackResultRecord
	{
		uint32 ActorEntityIdentifier;
		uint32 ShotIdentifier;
		uint32 InputTick;
		uint32 WeaponEntityIdentifier;
		uint32 WeaponDefinitionIdentifier;
		AttackMode Mode;
		AttackOutcome Outcome;
		ObjectResultCode Result;
		uint32 TargetEntityIdentifier;
		float OriginX; float OriginY; float OriginZ;
		float EndPointX; float EndPointY; float EndPointZ;
		float HitNormalX; float HitNormalY; float HitNormalZ;
		uint16 SurfaceIdentifier;
		uint16 EffectDefinitionIdentifier;
		uint32 EffectSeed;
	};

	struct C2HWorldTransactionRequestPrefix
	{
		HostTCPPacketHeader Header;
		WorldContext Context;
		uint32 EventSequence;
		uint32 HostTick;
		uint32 ActorEntityIdentifier;
		uint64 RequestIdentifier;
		uint16 ChangeCount;
	};

	struct WorldTransactionChangeHeader
	{
		WorldChangeKind Kind;
		uint16 PayloadBytes;
		uint32 AudienceEntityIdentifier;
	};

	struct PhaseChangeRecord
	{
		uint8 Phase;
		uint8 RoundIndex;
		uint32 PhaseEndTick;
		uint32 RuleRevision;
	};
	#pragma pack(pop)

private:
	HostAuthorityPacket() = delete;
};

static_assert(std::endian::native == std::endian::little);
static_assert(sizeof(float) == 4 && std::numeric_limits<float>::is_iec559);
static_assert(sizeof(HostAuthorityPacket::WorldContext) == 12);
static_assert(sizeof(HostAuthorityPacket::HostTCPPacketHeader) == 8);
static_assert(sizeof(HostAuthorityPacket::InputCommand) == 36);
static_assert(sizeof(HostAuthorityPacket::C2SPlayerInputBatchPrefix) == 25);
static_assert(sizeof(HostAuthorityPacket::CharacterStateRecord) == 91);
static_assert(sizeof(HostAuthorityPacket::BodyStateRecord) == 62);
static_assert(sizeof(HostAuthorityPacket::C2SHostWorldSnapshotPrefix) == 36);
static_assert(sizeof(HostAuthorityPacket::HostClockProbePacket) == 36);
static_assert(sizeof(HostAuthorityPacket::HostClockReplyPacket) == 64);
static_assert(sizeof(HostAuthorityPacket::C2SCharacterInteractionRequestPacket) == 14);
static_assert(sizeof(HostAuthorityPacket::S2CCharacterInteractionResponsePacket) == 7);
static_assert(sizeof(HostAuthorityPacket::S2CCharacterInteractionNotificationPacket) == 16);
static_assert(sizeof(HostAuthorityPacket::C2SObjectInteractionRequestPacket) == 61);
static_assert(sizeof(HostAuthorityPacket::S2CHostObjectInteractionNotificationPacket) == 73);
static_assert(sizeof(HostAuthorityPacket::C2SHostObjectInteractionResultRequestPacket) == 50);
static_assert(sizeof(HostAuthorityPacket::S2CObjectInteractionResponsePacket) == 50);
static_assert(sizeof(HostAuthorityPacket::C2SHostObjectStateCommitRequestPrefix) == 44);
static_assert(sizeof(HostAuthorityPacket::ObjectChangeHeader) == 8);
static_assert(sizeof(HostAuthorityPacket::ObjectStateRecord) == 86);
static_assert(sizeof(HostAuthorityPacket::EquipmentStateRecord) == 16);
static_assert(sizeof(HostAuthorityPacket::InventoryStateRecord) == 16);
static_assert(sizeof(HostAuthorityPacket::C2SArtworkHouseEntryPacket) == 35);
static_assert(sizeof(HostAuthorityPacket::S2CArtworkOwnershipPrefix) == 10);
static_assert(sizeof(HostAuthorityPacket::ArtworkOwnershipRecord) == 40);
static_assert(sizeof(HostAuthorityPacket::C2HAttackResultRequestPrefix) == 44);
static_assert(sizeof(HostAuthorityPacket::AttackChangeHeader) == 8);
static_assert(sizeof(HostAuthorityPacket::AttackResultRecord) == 72);
static_assert(sizeof(HostAuthorityPacket::C2HWorldTransactionRequestPrefix) == 42);
static_assert(sizeof(HostAuthorityPacket::WorldTransactionChangeHeader) == 8);
static_assert(sizeof(HostAuthorityPacket::PhaseChangeRecord) == 10);
static_assert(sizeof(HostAuthorityPacket::ObjectSpawnRecord) == 40);
static_assert(sizeof(HostAuthorityPacket::HostObjectSpawnPacket) == 56);
static_assert(sizeof(HostAuthorityPacket::ObjectDespawnRecord) == 12);
static_assert(sizeof(HostAuthorityPacket::HostObjectDespawnPacket) == 28);
static_assert(sizeof(HostAuthorityPacket::StateEffectRecord) == 18);
static_assert(sizeof(HostAuthorityPacket::HostStateEffectApplyPacket) == 34);
static_assert(sizeof(HostAuthorityPacket::StateEffectRemovalRecord) == 12);
static_assert(sizeof(HostAuthorityPacket::HostStateEffectRemovePacket) == 28);
static_assert(sizeof(HostAuthorityPacket::C2SProtocolCapabilityRequestPacket) == 20);
static_assert(sizeof(HostAuthorityPacket::S2CProtocolCapabilityResponsePacket) == 22);
static_assert(sizeof(HostAuthorityPacket::S2CAuthorityContextNotificationPacket) == 47);
static_assert(sizeof(HostAuthorityPacket::C2SSimulationReadyRequestPacket) == 28);
static_assert(sizeof(HostAuthorityPacket::S2CHostMigrationSeedNotificationPrefix) == 30);
static_assert(sizeof(HostAuthorityPacket::HostMigrationCharacterSeedRecord) == 20);
static_assert(sizeof(HostAuthorityPacket::C2SHostMigrationReadyRequestPacket) == 29);
static_assert(sizeof(HostAuthorityPacket::S2CSimulationStartedNotificationPacket) == 28);
static_assert(sizeof(HostAuthorityPacket::S2CSimulationEndedNotificationPacket) == 22);
static_assert(sizeof(HostAuthorityPacket::S2CMembershipChangeNotificationPacket) == 37);
