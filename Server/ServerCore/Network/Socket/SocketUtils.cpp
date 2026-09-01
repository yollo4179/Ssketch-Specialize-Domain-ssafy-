#include "pch.h"
#include "Network/Socket/SocketUtils.h"

//소켓 관련 초기화 와 공통기능을 한곳에 모아두는 클래스

//WinSock을 사용하려고 초기화 하는 함수
bool SocketUtils::Init()
{
	/* WSADATA : WinSock 초기화 정보(사용가능한 소켓 버전 관련 정보)를 저장.*/
	WSADATA wsaData;
	
	/*해당 프로세스는 윈도우에게 WinSock 사용을 초기화,버전 2.2 사용 요청 */
	const int32 result = ::WSAStartup(
		MAKEWORD(2, 2), //버전 2.2
		&wsaData
	);

	//실패시 예외처리
	if (result != 0)
	{
		std::cout << "WSAStartup Failed:"
			<< result
			<< std::endl;
		return false;
	}
	return true;
}

//winSocket사용 끝을 알려주는 함수
void SocketUtils::Clear()
{
	::WSACleanup();
}

//TCP 통신을 할 수있으면서 OverLapped I/O(비동기 I/O) 지원하는 소켓 생성
SOCKET SocketUtils::CreateSocket()
{
	SOCKET socket = ::WSASocket(
		AF_INET,				//IPv4
		SOCK_STREAM,			//TCP
		IPPROTO_TCP,			//TCP
		nullptr,				//Protocol
		0,						//ProtocolGroup
		WSA_FLAG_OVERLAPPED		//OverLapped I/O
	);
	return socket;
}

//생성한 소켓 Windows에 반환
void SocketUtils::Close(SOCKET& socket)
{
	if (socket == INVALID_SOCKET)
		return;

	const int result =  ::closesocket(socket);
	if (result == SOCKET_ERROR) {
		std::cout << "closesocket Failed:"
			<< WSAGetLastError()
			<< std::endl;
	}

	socket = INVALID_SOCKET;
}


//socket에 IP와 Port 확정
bool SocketUtils::BindAnyAddress(
	SOCKET socket,
	uint16 port)
{
	SOCKADDR_IN address{};
	
	address.sin_family = AF_INET;
	address.sin_addr.s_addr = ::htonl(INADDR_ANY);
	address.sin_port = ::htons(port);

	const int32 result = ::bind(
		socket,
		reinterpret_cast<SOCKADDR*>(&address),
		sizeof(address)
	);

	return result != SOCKET_ERROR;
}

// Listening전용 Socket으로 전환
bool SocketUtils::Listen(
	SOCKET socket,
	int32 backlog)
{
	const int32 result = ::listen(
		socket,
		backlog
	);

	return result != SOCKET_ERROR;
}


//AcceptEx 함수 포인터 획득
LPFN_ACCEPTEX SocketUtils::GetAcceptEx(SOCKET socket)
{

	GUID guid = WSAID_ACCEPTEX;
	
	LPFN_ACCEPTEX acceptEx = nullptr;

	DWORD bytes = 0;

	const int32 result = ::WSAIoctl(
		socket,
		SIO_GET_EXTENSION_FUNCTION_POINTER,
		&guid,
		sizeof(guid),
		&acceptEx,
		sizeof(acceptEx),
		&bytes,
		nullptr,
		nullptr
	);

	if (result == SOCKET_ERROR)
		return nullptr;

	return acceptEx;
}
