#include "CorePch.h"

#include "Test/ObjectInteractionPacketTest.h"

#include "Packets/HostAuthority/HostAuthorityPacket.h"
#include "Packets/PacketIdentifier.h"

#include <cstring>
#include <iostream>
#include <vector>

namespace
{
	bool Require(bool condition, const char* message)
	{
		if (condition)
			return true;
		std::cerr << "[FAIL] " << message << '\n';
		return false;
	}

	template <typename Value>
	void Append(std::vector<BYTE>& bytes, const Value& value)
	{
		const std::size_t offset = bytes.size();
		bytes.resize(offset + sizeof(Value));
		std::memcpy(bytes.data() + offset, &value, sizeof(Value));
	}

	bool VerifyInteractionRequestWire()
	{
		HostAuthorityPacket::C2SObjectInteractionRequestPacket request{};
		request.Header.size = sizeof(request);
		request.Header.packetId = static_cast<uint16>(
			PacketIdentifier::C2SObjectInteractionRequest);
		request.Header.sequence = 41;
		request.Context = { 7, 8, 9 };
		request.RequestIdentifier = 10;
		request.InputTick = 11;
		request.Action = HostAuthorityPacket::ObjectAction::PickupWeapon;
		request.ObjectEntityIdentifier = 1'024;
		request.ExpectedObjectRevision = 12;
		request.ExpectedEquipmentRevision = 13;

		HostAuthorityPacket::C2SObjectInteractionRequestPacket decoded{};
		std::memcpy(&decoded, &request, sizeof(decoded));
		return Require(sizeof(request) == 61, "2404 fixed wire size") &&
			Require(decoded.Header.size == sizeof(request), "2404 header size") &&
			Require(decoded.Header.packetId == static_cast<uint16>(
				PacketIdentifier::C2SObjectInteractionRequest), "2404 packet id") &&
			Require(decoded.RequestIdentifier == request.RequestIdentifier &&
				decoded.ObjectEntityIdentifier == request.ObjectEntityIdentifier &&
				decoded.Action == request.Action, "2404 field round trip");
	}

	bool VerifyPickupCommitWire()
	{
		HostAuthorityPacket::ObjectStateRecord object{};
		object.ObjectEntityIdentifier = 1'024;
		object.ObjectRevision = 4;
		object.DefinitionIdentifier = 100;
		object.ObjectKind = 1;
		object.Mode = HostAuthorityPacket::ObjectMode::Equipped;
		object.HolderEntityIdentifier = 2;
		object.AttachmentIdentifier = 1;
		object.RotationW = 1.0f;

		HostAuthorityPacket::EquipmentStateRecord equipment{};
		equipment.ActorEntityIdentifier = 2;
		equipment.EquipmentRevision = 5;
		equipment.EquippedObjectEntityIdentifier = object.ObjectEntityIdentifier;

		HostAuthorityPacket::InventoryStateRecord inventory{};
		inventory.ActorEntityIdentifier = 2;
		inventory.InventoryRevision = 6;
		inventory.OwnedWeaponEntityIdentifier = object.ObjectEntityIdentifier;

		std::vector<BYTE> payload;
		const auto appendChange = [&payload](
			HostAuthorityPacket::ObjectChangeKind kind,
			uint32 audienceEntityIdentifier,
			const auto& record)
		{
			HostAuthorityPacket::ObjectChangeHeader header{};
			header.Kind = kind;
			header.PayloadBytes = static_cast<uint16>(sizeof(record));
			header.AudienceEntityIdentifier = audienceEntityIdentifier;
			Append(payload, header);
			Append(payload, record);
		};
		appendChange(HostAuthorityPacket::ObjectChangeKind::ObjectState, 0, object);
		appendChange(HostAuthorityPacket::ObjectChangeKind::EquipmentState, 0, equipment);
		appendChange(
			HostAuthorityPacket::ObjectChangeKind::InventoryState,
			inventory.ActorEntityIdentifier,
			inventory);

		HostAuthorityPacket::C2SHostObjectStateCommitRequestPrefix prefix{};
		prefix.Header.size = static_cast<uint16>(sizeof(prefix) + payload.size());
		prefix.Header.packetId = static_cast<uint16>(
			PacketIdentifier::C2SHostObjectStateCommitRequest);
		prefix.Context = { 7, 8, 9 };
		prefix.CommitSequence = 50;
		prefix.HostTick = 60;
		prefix.ActorEntityIdentifier = 2;
		prefix.RequestIdentifier = 10;
		prefix.ChangeCount = 3;
		prefix.PayloadBytes = static_cast<uint16>(payload.size());

		std::vector<BYTE> bytes;
		Append(bytes, prefix);
		bytes.insert(bytes.end(), payload.begin(), payload.end());
		HostAuthorityPacket::C2SHostObjectStateCommitRequestPrefix decoded{};
		std::memcpy(&decoded, bytes.data(), sizeof(decoded));
		return Require(sizeof(prefix) == 44, "2408 prefix wire size") &&
			Require(decoded.Header.size == bytes.size(), "2408 total size") &&
			Require(decoded.Header.packetId == static_cast<uint16>(
				PacketIdentifier::C2SHostObjectStateCommitRequest), "2408 packet id") &&
			Require(decoded.ChangeCount == 3 && decoded.PayloadBytes == payload.size(),
				"2408 change metadata") &&
			Require(payload.size() ==
				3 * sizeof(HostAuthorityPacket::ObjectChangeHeader) +
				sizeof(object) + sizeof(equipment) + sizeof(inventory),
				"2408 atomic Object/Equipment/Inventory payload");
	}
}

int ObjectInteractionPacketTest::Execute()
{
	const bool passed = VerifyInteractionRequestWire() && VerifyPickupCommitWire();
	std::cout << (passed
		? "[PASS] Object interaction packet wire test\n"
		: "[FAIL] Object interaction packet wire test\n");
	return passed ? 0 : 1;
}
