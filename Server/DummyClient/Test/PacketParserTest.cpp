#include "../pch.h"
#include "../PacketParser.h"

#include <algorithm>
#include <iostream>
#include <sstream>

namespace
{
	std::vector<char> MakePacket(uint16 packetId, const std::vector<char>& payload)
	{
		const uint16 packetSize = static_cast<uint16>(PacketParser::HeaderSize + payload.size());
		std::vector<char> packet(packetSize);
		packet[0] = static_cast<char>(packetSize & 0xFF);
		packet[1] = static_cast<char>((packetSize >> 8) & 0xFF);
		packet[2] = static_cast<char>(packetId & 0xFF);
		packet[3] = static_cast<char>((packetId >> 8) & 0xFF);
		std::copy(payload.begin(), payload.end(), packet.begin() + PacketParser::HeaderSize);
		return packet;
	}
}

int main()
{
#ifdef _DEBUG
	std::ostringstream output;
	std::streambuf* originalOutput = std::cout.rdbuf(output.rdbuf());

	const std::vector<char> firstPacket = MakePacket(100, { 'T', 'e', 's', 't' });
	PacketParser completeParser;
	if (completeParser.Push(firstPacket.data(), static_cast<uint32>(firstPacket.size())) == false)
		return 1;
	if (output.str().find("id=100, size=8, payload=4 bytes") == std::string::npos)
		return 2;

	output.str("");
	output.clear();
	PacketParser splitParser;
	if (splitParser.Push(firstPacket.data(), 2) == false || output.str().empty() == false)
		return 3;
	if (splitParser.Push(firstPacket.data() + 2, static_cast<uint32>(firstPacket.size() - 2)) == false)
		return 4;
	if (output.str().find("id=100") == std::string::npos)
		return 5;

	output.str("");
	output.clear();
	const std::vector<char> secondPacket = MakePacket(101, { 'O', 'K' });
	std::vector<char> combinedPackets = firstPacket;
	combinedPackets.insert(combinedPackets.end(), secondPacket.begin(), secondPacket.end());
	PacketParser combinedParser;
	if (combinedParser.Push(combinedPackets.data(), static_cast<uint32>(combinedPackets.size())) == false)
		return 6;
	const std::string combinedOutput = output.str();
	const size_t firstPosition = combinedOutput.find("id=100");
	const size_t secondPosition = combinedOutput.find("id=101");
	if (firstPosition == std::string::npos || secondPosition == std::string::npos || firstPosition >= secondPosition)
		return 7;

	const char tooSmallPacket[PacketParser::HeaderSize] = { 3, 0, 1, 0 };
	PacketParser tooSmallParser;
	if (tooSmallParser.Push(tooSmallPacket, PacketParser::HeaderSize))
		return 8;

	const char tooLargePacket[PacketParser::HeaderSize] = { 1, 16, 1, 0 };
	PacketParser tooLargeParser;
	if (tooLargeParser.Push(tooLargePacket, PacketParser::HeaderSize))
		return 9;

	std::cout.rdbuf(originalOutput);
#endif

	return 0;
}
