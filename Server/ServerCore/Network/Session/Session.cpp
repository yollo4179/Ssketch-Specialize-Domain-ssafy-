#include "pch.h"

#include "Network/Session/Session.h"

#include "Network/Iocp/IocpCore.h"
#include "Network/Socket/SocketUtils.h"
#include "Network/Packet/TCPPacketHeader.h"

namespace
{
	int64 GetSteadyTimeMs()
	{
		using Clock=std::chrono::steady_clock;

		return std::chrono::duration_cast<std::chrono::milliseconds>(
			Clock::now().time_since_epoch()).count();
	}
}
void Session::UpdateLastRecvTime()
{
	_lastRecvTimeMs.store(
		GetSteadyTimeMs(),
		std::memory_order_relaxed
	);
}

bool Session::IsRecvTimedOut(std::chrono::milliseconds timeout) const
{
	const int64 lastRecvTimeMs = _lastRecvTimeMs.load(std::memory_order_relaxed);

	if (lastRecvTimeMs == 0)
		return false;

	const int64 currentTimeMs = GetSteadyTimeMs();
	const int64 elapsedTimeMs = currentTimeMs - lastRecvTimeMs;

	return elapsedTimeMs > timeout.count();
}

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

	int32 peerEndpointSize = sizeof(_peerEndpoint);
	if (::getpeername(
		_socket,
		reinterpret_cast<sockaddr*>(&_peerEndpoint),
		&peerEndpointSize) == SOCKET_ERROR ||
		_peerEndpoint.sin_family != AF_INET)
	{
		SocketUtils::Close(_socket);
		_peerEndpoint = {};
		return false;
	}

	_iocpCore = &iocpCore;

	if (_iocpCore->Register(this) == false)
	{
		SocketUtils::Close(_socket);
		_iocpCore = nullptr;

		return false;
	}

	_connected.store(true);

	UpdateLastRecvTime();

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
		LogManager::Debug(
			"tcp_peer_closed",
			"socket=" + std::to_string(static_cast<unsigned long long>(_socket)) +
			" buffered_bytes=" + std::to_string(_recvBuffer.DataSize()));
		Disconnect();
		return;
	}

	if (_recvBuffer.OnWrite(numOfBytes) == false)
	{
		LogManager::Error(
			"tcp_receive_buffer_write_failed",
			"socket=" + std::to_string(static_cast<unsigned long long>(_socket)) +
			" received_bytes=" + std::to_string(numOfBytes) +
			" writable_bytes=" + std::to_string(_recvBuffer.WriteSize()));
		Disconnect();
		return;
	}

	LogManager::Debug(
		"tcp_bytes_received",
		"socket=" + std::to_string(static_cast<unsigned long long>(_socket)) +
		" received_bytes=" + std::to_string(numOfBytes) +
		" buffered_bytes=" + std::to_string(_recvBuffer.DataSize()));

	while (true)
	{
		const uint32 dataSize = _recvBuffer.DataSize();

		if (dataSize < sizeof(TCPPacketHeader))
		{
			LogManager::Debug(
				"tcp_packet_waiting_for_header",
				"socket=" + std::to_string(static_cast<unsigned long long>(_socket)) +
				" buffered_bytes=" + std::to_string(dataSize) +
				" required_bytes=" + std::to_string(sizeof(TCPPacketHeader)));
			break;
		}

		const TCPPacketHeader* header = reinterpret_cast<const TCPPacketHeader*>(_recvBuffer.ReadPos());
		

		/// 잘못된 패킷 방어
		if (header->size < sizeof(TCPPacketHeader))
		{
			LogManager::Warn(
				"tcp_packet_invalid_size",
				"socket=" + std::to_string(static_cast<unsigned long long>(_socket)) +
				" packet_id=" + std::to_string(header->packetId) +
				" declared_bytes=" + std::to_string(header->size) +
				" minimum_bytes=" + std::to_string(sizeof(TCPPacketHeader)));
			Disconnect();
			return;
		}

		if (header->size > RecvBuffer::BUFFER_SIZE)
		{
			LogManager::Warn(
				"tcp_packet_exceeds_buffer",
				"socket=" + std::to_string(static_cast<unsigned long long>(_socket)) +
				" packet_id=" + std::to_string(header->packetId) +
				" declared_bytes=" + std::to_string(header->size) +
				" maximum_bytes=" + std::to_string(RecvBuffer::BUFFER_SIZE));
			Disconnect();
			return;
		}

		//헤더에 적힌 전체 크기만큼 도착할 때까지 기다립니다.
		if (dataSize < header->size)
		{
			LogManager::Debug(
				"tcp_packet_waiting_for_body",
				"socket=" + std::to_string(static_cast<unsigned long long>(_socket)) +
				" packet_id=" + std::to_string(header->packetId) +
				" buffered_bytes=" + std::to_string(dataSize) +
				" expected_bytes=" + std::to_string(header->size) +
				" missing_bytes=" + std::to_string(header->size - dataSize));
			break;
		}

		UpdateLastRecvTime();

		LogManager::Debug(
			"tcp_packet_complete",
			"socket=" + std::to_string(static_cast<unsigned long long>(_socket)) +
			" packet_id=" + std::to_string(header->packetId) +
			" packet_bytes=" + std::to_string(header->size) +
			" buffered_bytes=" + std::to_string(dataSize));

		//읽은만큼 전달하고 패킷을 처리합니다.
		OnRecvPacket(_recvBuffer.ReadPos(), header->size);

		if (_recvBuffer.OnRead(header->size) == false)
		{
			LogManager::Error(
				"tcp_receive_buffer_read_failed",
				"socket=" + std::to_string(static_cast<unsigned long long>(_socket)) +
				" packet_id=" + std::to_string(header->packetId) +
				" packet_bytes=" + std::to_string(header->size) +
				" buffered_bytes=" + std::to_string(dataSize));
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

