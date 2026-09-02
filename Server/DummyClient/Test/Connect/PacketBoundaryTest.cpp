#include "pch.h"

#include "NetworkTest.h"
#include "NetworkTestUtils.h"

#include <iostream>
#include <vector>

bool PacketBoundaryTest(SOCKET socket)
{
	constexpr uint16 TEST_PACKET_ID = 1;

	auto packet = MakeTestPacket(
		TEST_PACKET_ID,
		"Hello",
		5
	);



	/*-----------------------------
		Test1- Normal packet
	------------------------------*/
	std::cout
		<< "[Test1] NormalPacket"
		<< std::endl;

	if (SendAll(
		socket,
		packet.data(),
		static_cast<int32>(packet.size())) == false
	)
	{
		return false;
	}

	::Sleep(100);

	/*-----------------------------
		Test2- Header Split
	------------------------------*/
	std::cout
		<< "[Test 2] HeaderSplit"
		<< std::endl;

	if (SendAll(
		socket,
		packet.data(),
		2)==false	
	)
	{
		return false;
	}

	::Sleep(100);

	if (SendAll(
		socket,
		packet.data() + 2,
		static_cast<int32>(packet.size()) - 2) == false
	)
	{
		return false;
	}

	::Sleep(100);

	/*-----------------------------
		Test 3-Payload Split
	------------------------------*/
	std::cout
		<< "[Test 3] Payload Split"
		<< std::endl;

	constexpr int32 FIRST_SEND_SIZE = 6;

	if (SendAll(
		socket,
		packet.data(),
		FIRST_SEND_SIZE) == false
	)
	{
		return false;
	}

	::Sleep(100);

	if (SendAll(
		socket,
		packet.data() + FIRST_SEND_SIZE,
		static_cast<int32>(packet.size()) - FIRST_SEND_SIZE) == false)
	{
		return false;
	}

	::Sleep(100);

	/*-----------------------------
		Test4- Combined packet
	------------------------------*/
	std::cout
		<< "[Test4] Combined Packet"
		<< std::endl;

	std::vector<char> combined;

	combined.reserve(packet.size() * 2);

	combined.insert(
		combined.end(),
		packet.begin(),
		packet.end()
	);

	combined.insert(
		combined.end(),
		packet.begin(),
		packet.end()
	);



	if (SendAll(
		socket,
		combined.data(),
		static_cast<int32>(combined.size())) == false
	)
	{
		return false;
	}

	std::cout
		<< "Packet Boundary Test Finished"
		<< std::endl;

	return true;

}