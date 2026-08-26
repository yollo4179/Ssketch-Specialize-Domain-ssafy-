#pragma once

#include <WinSock2.h>

#include<array>
#include<atomic>
#include<memory>

#include "Types.h"

#include "IocpObject.h"
#include "IocpEvent.h"

class IocpCore;

class Session :
	public IocpObject,
	public std::enable_shared_from_this<Session>
{

public:
	Session();
	virtual ~Session();

	Session(const Session&) = delete;
	Session& operator=(const Session&) = delete;

	Session(Session&&) = delete;
	Session& operator=(Session&&) = delete;

public:
	bool Start(
		IocpCore& iocpCore,
		SOCKET& socket
	);

	void Disconnect();

public:

	virtual HANDLE GetHandle() override;

	virtual void Dispatch(
		IocpEvent* event,
		uint32 numOfBytes,
		uint32 errorCode) override;

public:
	bool IsConnected() const
	{
		return _connected.load();
	}

	SOCKET GetSocket() const
	{
		return _socket;
	}

protected:
	virtual void OnConnected()
	{

	}

	virtual void OnDisconnected()
	{

	}

	virtual void OnRecv(
		const char* buffer,
		uint32 len) = 0;

private:
	bool RegisterRecv();

	void ProcessRecv(uint32 numOfBytes);

private:
	static constexpr uint32 RECV_BUFFER_SIZE = 4096;

	SOCKET _socket = INVALID_SOCKET;

	IocpCore* _iocpCore = nullptr;

	std::atomic<bool> _connected = false;

	IocpEvent _recvEvent;

	std::array<char, RECV_BUFFER_SIZE> _recvBuffer{};
};

