#include "pch.h"

#include "Session.h"

#include "IocpCore.h"
#include "SocketUtils.h"

Session::Session() :_recvEvent(EventType::Recv)
{

}

Session::~Session()
{
	SocketUtils::Close(_socket);
}

bool Session::Start(
	IocpCore& iocpCore,
	SOCKET& socket)
{
	if (socket == INVALID_SOCKET)
		return false;
	if (_connected.load())
		return false;

	_socket = socket;
	socket = INVALID_SOCKET;

	_iocpCore = &iocpCore;

	if (_iocpCore->Register(this) == false)
	{
		SocketUtils::Close(_socket);
		_iocpCore = nullptr;

		return false;
	}

	_connected.store(true);

	OnConnected();

	if (RegisterRecv() == false)
	{
		Disconnect();
		return false;
	}
	return true;
}

void Session::Disconnect()
{
	bool expected = true;
	if (_connected.compare_exchange_strong(expected, false) == false)
		return;

	SocketUtils::Close(_socket);

	OnDisconnected();
}

HANDLE Session::GetHandle()
{
	return reinterpret_cast<HANDLE>(_socket);
}

void Session::Dispatch(
	IocpEvent* event,
	uint32 numOfBytes,
	uint32 errorCode)
{
	if (event == nullptr)
		return;

	if (errorCode != 0)
	{
		Disconnect();
		return;
	}

	switch (event->eventType)
	{
	case EventType::Recv:
		ProcessRecv(numOfBytes);
		break;

	case EventType::Send:
		//TODO
		break;

	default:
		break;
	}
}

bool Session::RegisterRecv()
{
	if (IsConnected() == false)
		return false;

	_recvEvent.Init();


	_recvEvent.SetOwner(shared_from_this());

	WSABUF buffer{};

	buffer.buf = _recvBuffer.data();

	buffer.len = static_cast<ULONG>(_recvBuffer.size());

	DWORD numOfBytes = 0;
	DWORD flags = 0;

	const int32 result = ::WSARecv(
		_socket,
		&buffer,
		1,
		&numOfBytes,
		&flags,
		&_recvEvent,
		nullptr
	);

	if (result == SOCKET_ERROR)
	{
		const int32 errorCode = ::WSAGetLastError();

		if (errorCode != WSA_IO_PENDING)
		{
			_recvEvent.ReleaseOwner();
			return false;
		}
	}
	return true;
}

void Session::ProcessRecv(
	uint32 numOfBytes)
{

	if (numOfBytes == 0)
	{
		Disconnect();
		return;
	}

	OnRecv(_recvBuffer.data(), numOfBytes);

	if (IsConnected())
	{
		if (RegisterRecv() == false)
			Disconnect();
	}
}