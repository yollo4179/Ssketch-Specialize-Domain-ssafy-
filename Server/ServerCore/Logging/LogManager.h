#pragma once

#include <cstddef>
#include <filesystem>
#include <string>
#include <string_view>

/*-----------------
	로그 레벨
-----------------*/
enum class LogLevel
{
	Trace,
	Debug,
	Info,
	Warn,
	Error,
	Critical,
	Off
};

struct LogConfig
{
	//로그 파일들을 저장할 기본 폴더
	std::filesystem::path directory = "logs";
	//로그 파일 하나의 최대크기(기본 10MB)
	std::size_t maxFileSize = 10 * 1024 * 1024;
	//용량이 가득 찼을때 보관할 이전 로그 파일 개수
	std::size_t maxFiles = 5;
	//해당 레벨 이상의 로그만 기록
	LogLevel level = LogLevel::Info;
	//파일뿐만 아니라 콘솔에도 같이 출력할지 여부
	bool consoleEnabled = true;
};

/*-----------------
	채널 설정
-----------------*/
struct LogChannelConfig
{
	//로그를 호출할때 사용할 채널 이름
	std::string name;
	//기본 로그 폴더 아래에 생성할 파일 이름
	std::filesystem::path fileName;
	//채널 로그를 중앙 server.log에도 같이 기록할지 여부
	bool mirrorToSystem = true;
	//채널 로그를 콘솔에도 같이 출력할지 여부
	bool consoleEnabled = true;
};

//spdlog의 생성과 파일 관리를 한곳에서 처리하는 클래스
class LogManager
{
public:
	//중앙 로그 초기화, 실패시 false 반환
	static bool Init(const LogConfig& config = {});
	//남아있는 로그를 저장하고 사용중인 logger 정리
	static void Shutdown();
	//기능별로 분리할 별도의 로그 채널 등록
	static bool RegisterChannel(const LogChannelConfig& config);
	//더 이상 사용하지 않는 채널 제거(server 채널은 제거 불가)
	static void UnregisterChannel(std::string_view channel);

	//중앙 server.log에 기록
	static void Debug(std::string_view event, std::string_view message = {});
	static void Info(std::string_view event, std::string_view message = {});
	static void Warn(std::string_view event, std::string_view message = {});
	static void Error(std::string_view event, std::string_view message = {});

	//지정한 채널 파일에 기록
	static void ChannelDebug(
		std::string_view channel,
		std::string_view event,
		std::string_view message = {});
	static void ChannelInfo(
		std::string_view channel,
		std::string_view event,
		std::string_view message = {});
	static void ChannelWarn(
		std::string_view channel,
		std::string_view event,
		std::string_view message = {});
	static void ChannelError(
		std::string_view channel,
		std::string_view event,
		std::string_view message = {});

private:
	LogManager() = delete;
};
