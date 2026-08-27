#pragma once

#ifdef _DEBUG

#include "Types.h"

#include <string>

class RoomStressConsole final
{
public:
	static void Start();
	static bool RunJoinStress(uint32 threadCount);
	static bool RunLifecycleStress(uint32 repeatCount);

private:
	RoomStressConsole() = delete;

	static void Run();
	static bool ExecuteCommand(const std::string& commandLine);
	static void PrintHelp();
};

#endif
