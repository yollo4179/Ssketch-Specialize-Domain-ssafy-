#pragma once

#include <WinSock2.h>

#include<array>
#include<atomic>
#include<memory>
#include<mutex>
#include<queue>
#include<chrono>

#include "Types.h"

#include "Network/Iocp/IocpObject.h"
#include "Network/Iocp/IocpEvent.h"
#include "Network/Iocp/SendEvent.h"
#include "Network/Buffer/SendBuffer.h"
#include "Network/Buffer/RecvBuffer.h"


class IocpCore;

class Session :
	public IocpObject,
	public std::enable_shared_from_this<Session>
{

public:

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

	void Send(SendBufferRef sendBuffer);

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

	bool TryGetPeerEndpoint(sockaddr_in& endpoint) const
	{
		endpoint = _peerEndpoint;
		return endpoint.sin_family == AF_INET;
	}
public:
	void UpdateLastRecvTime();

	bool IsRecvTimedOut(std::chrono::milliseconds timeout)const;
protected:
	Session();

	virtual void OnConnected()
	{

	}

	virtual void OnDisconnected()
	{

	}

	virtual void OnRecvPacket(
		const char* buffer,
		uint32 len
	) = 0;

private:
	bool RegisterRecv();

	void ProcessRecv(uint32 numOfBytes);

	bool RegisterSend();

	void ProcessSend(uint32 numOfBytes);

private:

	SOCKET _socket = INVALID_SOCKET;

	// UDP 첫 패킷을 기존 TCP 세션에 연결할 때 사용할 상대 IPv4 주소입니다.
	sockaddr_in _peerEndpoint{};

	IocpCore* _iocpCore = nullptr;

	std::atomic<bool> _connected = false;

	IocpEvent _recvEvent;

	RecvBuffer _recvBuffer;

	std::atomic<int64> _lastRecvTimeMs = 0;
private:
	std::mutex _sendMutex;
	
	std::queue<SendBufferRef> _sendQueue;

	bool _sendRegistered = false;
	
	uint32 _sendOffset = 0;

	SendEvent _sendEvent;

};

