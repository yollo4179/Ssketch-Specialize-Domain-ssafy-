#include "pch.h"
#include "Logging/LogManager.h"

#include <iostream>
#include <mutex>
#include <vector>

#include <spdlog/spdlog.h>
#include <spdlog/sinks/rotating_file_sink.h>
#include <spdlog/sinks/stdout_color_sinks.h>

namespace
{
	//중앙 로그는 항상 server라는 이름으로 등록
	constexpr std::string_view SYSTEM_LOGGER_NAME = "server";
	//시간, 스레드ID, 레벨, 채널이 모든 로그에 공통으로 출력
	constexpr std::string_view LOG_PATTERN =
		"[%Y-%m-%d %H:%M:%S.%e] [%t] [%^%l%$] [%n] %v";

	//초기화와 채널 등록이 동시에 실행되지 않도록 보호
	std::mutex logMutex;
	bool initialized = false;

	//새 채널을 등록할때 중앙 설정을 그대로 사용하기 위해 보관
	std::filesystem::path logDirectory;
	std::size_t maxFileSize = 0;
	std::size_t maxFiles = 0;
	spdlog::level::level_enum configuredLevel = spdlog::level::info;
	spdlog::sink_ptr systemFileSink;
	spdlog::sink_ptr consoleSink;

	//프로젝트에서 사용하는 LogLevel을 spdlog 레벨로 변환
	spdlog::level::level_enum ToSpdlogLevel(LogLevel level)
	{
		switch (level)
		{
		case LogLevel::Trace:
			return spdlog::level::trace;
		case LogLevel::Debug:
			return spdlog::level::debug;
		case LogLevel::Info:
			return spdlog::level::info;
		case LogLevel::Warn:
			return spdlog::level::warn;
		case LogLevel::Error:
			return spdlog::level::err;
		case LogLevel::Critical:
			return spdlog::level::critical;
		case LogLevel::Off:
			return spdlog::level::off;
		default:
			return spdlog::level::info;
		}
	}

	void LogSystem(
		spdlog::level::level_enum level,
		std::string_view event,
		std::string_view message)
	{
		//초기화 전에 호출되면 기록할 logger가 없으므로 무시
		const auto logger = spdlog::get(SYSTEM_LOGGER_NAME.data());
		if (logger == nullptr)
			return;

		logger->log(level, "[event:{}] {}", event, message);
	}

	void LogChannel(
		spdlog::level::level_enum level,
		std::string_view channel,
		std::string_view event,
		std::string_view message)
	{
		//등록되지 않은 채널은 파일을 임의로 생성하지 않고 무시
		const auto logger = spdlog::get(std::string(channel));
		if (logger == nullptr)
			return;

		logger->log(level, "[event:{}] {}", event, message);
	}
}

bool LogManager::Init(const LogConfig& config)
{
	std::lock_guard lock(logMutex);
	//여러곳에서 Init을 호출해도 logger를 중복 생성하지 않음
	if (initialized)
		return true;

	try
	{
		//UTF-8 로그의 한글이 Windows 콘솔에서 CP949로 해석되지 않게 합니다.
		if (config.consoleEnabled)
			::SetConsoleOutputCP(CP_UTF8);

		//logs 폴더가 없어도 서버 실행시 자동 생성
		std::filesystem::create_directories(config.directory);

		const auto systemLogPath = config.directory / "server.log";

		//파일 크기가 가득 차면 이전 파일로 넘기는 순환 로그 사용
		systemFileSink =
			std::make_shared<spdlog::sinks::rotating_file_sink_mt>(
				systemLogPath.string(),
				config.maxFileSize,
				config.maxFiles);

		std::vector<spdlog::sink_ptr> systemSinks{ systemFileSink };

		if (config.consoleEnabled)
		{
			consoleSink =
				std::make_shared<spdlog::sinks::stdout_color_sink_mt>();
			systemSinks.push_back(consoleSink);
		}

		auto systemLogger = std::make_shared<spdlog::logger>(
			SYSTEM_LOGGER_NAME.data(),
			systemSinks.begin(),
			systemSinks.end());
		configuredLevel = ToSpdlogLevel(config.level);
		systemLogger->set_level(configuredLevel);
		systemLogger->set_pattern(LOG_PATTERN.data());
		//info 이상의 로그는 버퍼에 오래 남지 않도록 바로 파일에 반영
		systemLogger->flush_on(spdlog::level::info);

		spdlog::register_logger(systemLogger);
		spdlog::set_default_logger(systemLogger);

		logDirectory = config.directory;
		maxFileSize = config.maxFileSize;
		maxFiles = config.maxFiles;
		initialized = true;
		return true;
	}
	catch (const spdlog::spdlog_ex& exception)
	{
		std::cerr << "LogManager initialization failed: "
			<< exception.what()
			<< std::endl;
		return false;
	}
	catch (const std::exception& exception)
	{
		std::cerr << "LogManager initialization failed: "
			<< exception.what()
			<< std::endl;
		return false;
	}
}

bool LogManager::RegisterChannel(const LogChannelConfig& config)
{
	std::lock_guard lock(logMutex);
	//초기화 전이거나 필수 설정이 없으면 채널 생성 불가
	if (!initialized || config.name.empty() || config.fileName.empty())
		return false;

	//server 이름과 이미 등록된 채널 이름은 중복 사용하지 않음
	if (config.name == SYSTEM_LOGGER_NAME || spdlog::get(config.name) != nullptr)
		return false;

	try
	{
		const auto filePath = logDirectory / config.fileName;
		if (filePath.has_parent_path())
			std::filesystem::create_directories(filePath.parent_path());

		auto channelFileSink =
			std::make_shared<spdlog::sinks::rotating_file_sink_mt>(
				filePath.string(),
				maxFileSize,
				maxFiles);

		std::vector<spdlog::sink_ptr> sinks{ channelFileSink };
		//같은 sink를 공유해서 채널 이벤트를 중앙 로그에도 한번에 기록
		if (config.mirrorToSystem)
			sinks.push_back(systemFileSink);
		if (config.consoleEnabled && consoleSink != nullptr)
			sinks.push_back(consoleSink);

		auto logger = std::make_shared<spdlog::logger>(
			config.name,
			sinks.begin(),
			sinks.end());
		logger->set_level(configuredLevel);
		logger->set_pattern(LOG_PATTERN.data());
		logger->flush_on(spdlog::level::info);
		spdlog::register_logger(logger);

		return true;
	}
	catch (const std::exception& exception)
	{
		std::cerr << "Log channel registration failed: "
			<< exception.what()
			<< std::endl;
		return false;
	}
}

void LogManager::UnregisterChannel(std::string_view channel)
{
	std::lock_guard lock(logMutex);
	//중앙 server logger는 LogManager가 종료될때만 제거
	if (!initialized || channel.empty() || channel == SYSTEM_LOGGER_NAME)
		return;

	spdlog::drop(std::string(channel));
}

void LogManager::Shutdown()
{
	std::lock_guard lock(logMutex);
	if (!initialized)
		return;

	//등록된 모든 logger를 flush하고 spdlog 전역 자원 정리
	spdlog::shutdown();
	systemFileSink.reset();
	consoleSink.reset();
	logDirectory.clear();
	maxFileSize = 0;
	maxFiles = 0;
	initialized = false;
}

void LogManager::Debug(std::string_view event, std::string_view message)
{
#ifdef _DEBUG
	LogSystem(spdlog::level::debug, event, message);
#else
	static_cast<void>(event);
	static_cast<void>(message);
#endif
}

void LogManager::Info(std::string_view event, std::string_view message)
{
	LogSystem(spdlog::level::info, event, message);
}

void LogManager::Warn(std::string_view event, std::string_view message)
{
	LogSystem(spdlog::level::warn, event, message);
}

void LogManager::Error(std::string_view event, std::string_view message)
{
	LogSystem(spdlog::level::err, event, message);
}

void LogManager::ChannelDebug(
	std::string_view channel,
	std::string_view event,
	std::string_view message)
{
#ifdef _DEBUG
	LogChannel(spdlog::level::debug, channel, event, message);
#else
	static_cast<void>(channel);
	static_cast<void>(event);
	static_cast<void>(message);
#endif
}

void LogManager::ChannelInfo(
	std::string_view channel,
	std::string_view event,
	std::string_view message)
{
	LogChannel(spdlog::level::info, channel, event, message);
}

void LogManager::ChannelWarn(
	std::string_view channel,
	std::string_view event,
	std::string_view message)
{
	LogChannel(spdlog::level::warn, channel, event, message);
}

void LogManager::ChannelError(
	std::string_view channel,
	std::string_view event,
	std::string_view message)
{
	LogChannel(spdlog::level::err, channel, event, message);
}
