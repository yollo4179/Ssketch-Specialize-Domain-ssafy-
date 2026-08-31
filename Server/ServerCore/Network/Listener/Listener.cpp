#include "pch.h"

#include "Network/Listener/Listener.h"

#include "Network/Iocp/IocpCore.h"
#include "Network/Socket/SocketUtils.h"
#include "Network/Session/Session.h"


//session을 모르게해서 _sessionFactory를 호출
Listener::Listener(
	IocpCore& iocpCore,
	SessionFactory sessionFactory)
	:_iocpCore(iocpCore),
	_sessionFactory((std::move(sessionFactory)))
{
}

Listener::~Listener()
{
	Stop();
}


/// <summary>
/// CreateSocket()
/// bind()
/// listen()
/// GetAccpetEX()
/// Register()
/// RegisterAccept()
/// </summary>
/// <param name="port"></param>
/// <returns></returns>
bool Listener::Start(uint16 port)
{

	_listenSocket = SocketUtils::CreateSocket();

	if (_listenSocket == INVALID_SOCKET)
	{
		std::cout
			<< "Listen Socket Create Faild: "
			<< ::WSAGetLastError()
			<< std::endl;

		return false;
	}

	if (SocketUtils::BindAnyAddress(_listenSocket,port) == false)
	{
		std::cout
			<< "Bind Failed: "
			<< ::WSAGetLastError()
			<< std::endl;
		Stop();
		return false;
	}

	if (SocketUtils::Listen(_listenSocket) == false)
	{
		std::cout
			<< "Listen Failed: "
			<< ::WSAGetLastError()
			<< std::endl;

		Stop();
		return false;
	}

	_acceptEx = SocketUtils::GetAcceptEx(_listenSocket);

	if (_acceptEx == nullptr)
	{
		std::cout
			<< "Get AcceptEx Failed: "
			<< ::WSAGetLastError()
			<< std::endl;
		Stop();
		return false;
	}

	if (_iocpCore.Register(this) == false)
	{
		std::cout
			<< "Listener IOCP Register Failed"
			<< std::endl;
		Stop();
		return false;
	}

	if (RegisterAccept() == false)
	{
		Stop();
		return false;
	}

	return true;

}

HANDLE Listener::GetHandle()
{
	return reinterpret_cast<HANDLE>(_listenSocket);
}

/// <summary>
/// AcceptEx()
/// FALSE
/// WSAGetLastError()
/// ERROR_IO_PENDING
/// </summary>
/// <returns></returns>
bool Listener::RegisterAccept()
{
	_acceptEvent.Init();

	_acceptEvent.acceptSocket = SocketUtils::CreateSocket();

	if (_acceptEvent.acceptSocket == INVALID_SOCKET)
		return false;

	DWORD bytesReceived = 0;

	const BOOL result = _acceptEx(
		_listenSocket,
		_acceptEvent.acceptSocket,
		_acceptEvent.addressBuffer.data(),
		0,
		AcceptEvent::ADDRESS_SIZE,
		AcceptEvent::ADDRESS_SIZE,
		&bytesReceived,
		&_acceptEvent
	);

	if (result == FALSE)
	{
		const int32 errorCode = ::WSAGetLastError();

		if (errorCode != ERROR_IO_PENDING)
		{
			std::cout
				<< "AcceptEx Failed: "
				<< errorCode
				<< std::endl;

			SocketUtils::Close(_acceptEvent.acceptSocket);
			return false;
		}
	}

	return true;
}

//IOCP가 Listener에게 작업의 종료 알림
void Listener::Dispatch(
	IocpEvent* event,
	uint32 numOfBytes,
	uint32 errorCode)
{
	if (event == nullptr)
		return;

	switch (event->eventType)
	{
	case EventType::Accept:
		ProcessAccept(static_cast<AcceptEvent* > (event), errorCode);
		break;
		
	default:
		break;
	}
}

void Listener::ProcessAccept(
	AcceptEvent* event,
	uint32 errorCode)
{
	if (event == nullptr)
		return;

	if (errorCode != 0)
	{
		std::cout
			<< "Accept Failed: "
			<< errorCode
			<< std::endl;

		SocketUtils::Close(event->acceptSocket);

		RegisterAccept();
		return;
	}

	const int32 result=::setsockopt(
		event->acceptSocket,
		SOL_SOCKET,
		SO_UPDATE_ACCEPT_CONTEXT,
		reinterpret_cast<const char*>(
			&_listenSocket),
		sizeof(_listenSocket)
	);

	if (result == SOCKET_ERROR)
	{
		SocketUtils::Close(
			event->acceptSocket
		);

		RegisterAccept();

		return;
	}

	if (_sessionFactory == nullptr)
	{
		SocketUtils::Close(
			event->acceptSocket
		);

		RegisterAccept();
		return;
	}

	SessionRef session = _sessionFactory();

	if (session == nullptr)
	{
		SocketUtils::Close(event->acceptSocket);

		RegisterAccept();
		return;
	}

	if (session->Start(
		_iocpCore,
		event->acceptSocket) == false)
	{
		RegisterAccept();
		return;
	}
	
	RegisterAccept();
}

void Listener::Stop()
{
	if (_acceptEvent.acceptSocket != INVALID_SOCKET)
	{
		SocketUtils::Close(_acceptEvent.acceptSocket);
	}

	if (_listenSocket != INVALID_SOCKET)
	{
		SocketUtils::Close(_listenSocket);
	}

	_acceptEx = nullptr;
}