#pragma once

#include <WinSock2.h>
#include <MSWSock.h>

#include "Types.h"

#include "Network/Iocp/IocpObject.h"
#include "Network/Iocp/AcceptEvent.h"
#include "Network/Session/SessionTypes.h"

class IocpCore;

//접속만 받아주는 객체
class Listener:public IocpObject
{
public:
	Listener(IocpCore& iocpCore, SessionFactory sessionFactory);
	virtual ~Listener();

	bool Start(uint16 port);
	void Stop();

public:
	virtual HANDLE GetHandle() override;

	virtual void Dispatch(
		IocpEvent* event,
		uint32 numOfBytes,
		uint32 errorCode
	)override;

private:
	bool RegisterAccept();

	void ProcessAccept(
		AcceptEvent* event,
		uint32 errorCode
	);

private:
	IocpCore&		_iocpCore;
	SessionFactory	_sessionFactory;
	SOCKET			_listenSocket = INVALID_SOCKET;
	LPFN_ACCEPTEX	_acceptEx = nullptr;
	AcceptEvent		_acceptEvent;
};

