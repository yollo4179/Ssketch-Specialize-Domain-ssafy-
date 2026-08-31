#include "pch.h"

#include "Network/Session/Session.h"

#include "Network/Iocp/IocpCore.h"
#include "Network/Socket/SocketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"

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

void Session::Send(SendBufferRef sendBuffer)
{
	if (sendBuffer == nullptr)
		return;

	if(sendBuffer->Size()==0)
		return;

	if (IsConnected() == false)
		return;

	bool registerSend = false;
	
	{
		std::lock_guard<std::mutex> lock(_sendMutex);

		_sendQueue.push(std::move(sendBuffer));

		if (_sendRegistered == false)
		{
			_sendRegistered = true;
			_sendOffset = 0;

			registerSend = true;
		}

	}

	if (registerSend)
	{
		if (RegisterSend() == false)
			Disconnect();
	}
}

//실제 WSASend()등록
bool Session::RegisterSend()
{
	if (IsConnected() == false)
		return false;

	SendBufferRef sendBuffer;
	uint32 sendOffset = 0;

	{
		std::lock_guard<std::mutex> lock(_sendMutex);

		if (_sendQueue.empty())
		{
			_sendRegistered = false;
			_sendOffset = 0;
			return true;
		}

		sendBuffer = _sendQueue.front();
		sendOffset = _sendOffset;
	}

	if (sendBuffer == nullptr)
		return false;

	if (sendOffset >= sendBuffer->Size())
		return false;

	_sendEvent.Init();

	//WSASend Pending동안 Session 수명 보장
	_sendEvent.SetOwner(shared_from_this());

	//WSASend Pending동안 sendBuffer 수명 보장
	_sendEvent.sendBuffers.push_back(sendBuffer);

	WSABUF buffer{};

	buffer.buf = sendBuffer->Data() + sendOffset;

	buffer.len = static_cast<ULONG>(sendBuffer->Size() - sendOffset);

	DWORD numOfBytes = 0;

	const int32 result = ::WSASend(
		_socket,
		&buffer,
		1,
		&numOfBytes,
		0,
		&_sendEvent,
		nullptr
	);

	if (result == SOCKET_ERROR)
	{
		const int32 errorCode = ::WSAGetLastError();

		if (errorCode != WSA_IO_PENDING)
		{
			_sendEvent.ReleaseOwner();
			_sendEvent.sendBuffers.clear();

			return false;
		}
	}

	return true;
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
		ProcessSend(numOfBytes);
		break;

	default:
		break;
	}
}

bool Session::RegisterRecv()
{
	if (IsConnected() == false)
		return false;

	_recvBuffer.Clean();

	if (_recvBuffer.WriteSize() == 0)
		return false;

	_recvEvent.Init();


	_recvEvent.SetOwner(shared_from_this());

	WSABUF buffer{};

	buffer.buf = _recvBuffer.WritePos();

	buffer.len = static_cast<ULONG>(_recvBuffer.WriteSize());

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
	uint32 numOfBytes
)
{

	if (numOfBytes == 0)
	{
		Disconnect();
		return;
	}

	if (_recvBuffer.OnWrite(numOfBytes) == false)
	{
		Disconnect();
		return;
	}


	while (true)
	{
		const uint32 dataSize = _recvBuffer.DataSize();

		if (dataSize < sizeof(TCPPacketHeader))
			break;

		const TCPPacketHeader* header = reinterpret_cast<const TCPPacketHeader*>(_recvBuffer.ReadPos());
		

		/// 잘못된 패킷 방어
		if (header->size < sizeof(TCPPacketHeader))
		{
			Disconnect();
			return;
		}

		if (header->size > RecvBuffer::BUFFER_SIZE)
		{
			Disconnect();
			return;
		}

		//패킷 전체가 아직 도착하지 않았다.
		if (dataSize < header->size)
			break;

		OnRecvPacket(_recvBuffer.ReadPos(), header->size);

		if (_recvBuffer.OnRead(header->size) == false)
		{
			Disconnect();
			return;
		}
	}

	if (IsConnected())
	{
		if (RegisterRecv() == false)
			Disconnect();
	}
}

void Session::ProcessSend(
	uint32 numOfBytes
)
{
	if (numOfBytes == 0)
	{
		Disconnect();
		return;
	}

	bool registerSend = false;
	bool invalidState = false;

	_sendEvent.sendBuffers.clear();
	{
		std::lock_guard<std::mutex> lock(_sendMutex);

		if (_sendQueue.empty())
		{
			_sendRegistered = false;
			_sendOffset = 0;
			invalidState = true;
		}
		else
		{
			SendBufferRef sendBuffer = _sendQueue.front();

			const uint32 remainingSize = sendBuffer->Size() - _sendOffset;

			if (numOfBytes > remainingSize)
			{
				invalidState = true;
			}
			else if (numOfBytes < remainingSize)
			{
				_sendOffset += numOfBytes;

				registerSend = true;
			}
			else
			{
				_sendQueue.pop();
				_sendOffset = 0;

				if (_sendQueue.empty())
				{
					_sendRegistered = false;
				}
				else
				{
					registerSend = true;
				}
			}
		}
	}

	if (invalidState)
	{
		Disconnect();
		return;
	}

	if (registerSend)
	{
		if (RegisterSend() == false)
			Disconnect();
	}
}

