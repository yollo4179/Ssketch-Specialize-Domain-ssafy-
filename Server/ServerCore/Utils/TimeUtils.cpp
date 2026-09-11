#include "pch.h"

#include "Utils/TimeUtils.h"



// 두 함수 모두 이름은 Ms인데 microseconds로 변환하고 있었습니다. 1000배 큰 값이
// 나옵니다. GetUnixTimeMs의 유일한 호출처가 Room::StartPhase의 페이즈 종료 시각이고,
// 그 값이 2800으로 클라이언트에 그대로 전달되기 때문에 화면의 페이즈 타이머가
// 망가졌습니다(남은 시간이 float 범위를 넘겨 int 변환에서 뒤집히고 0:00으로 표시됨).
uint64 TimeUtils::GetUnixTimeMs()
{
	const auto now = std::chrono::system_clock::now();

	const auto duration = now.time_since_epoch();

	const auto milliseconds = std::chrono::duration_cast<std::chrono::milliseconds>(duration);

	return static_cast<uint64>(milliseconds.count());
}

uint64 TimeUtils::GetSteadyTimeMs()
{
	const auto now = std::chrono::steady_clock::now();

	const auto duration = now.time_since_epoch();

	const auto milliseconds = std::chrono::duration_cast<std::chrono::milliseconds>(duration);

	return static_cast<uint64>(milliseconds.count());
}
