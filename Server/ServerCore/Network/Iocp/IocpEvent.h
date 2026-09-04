#pragma once


#include <Windows.h>

#include<memory>
#include<utility>

#include "Types.h"

//WSARecv,WSASend,AcceptEx같은 비동기 요청 하나를 표현

class IocpObject;

enum class EventType : uint8
{
	Accept,
	Connect,
	Recv,
	Send,
	UdpRecv,
	UdpSend
};

class IocpEvent : public OVERLAPPED
{
public:
	explicit IocpEvent(EventType type)
		:OVERLAPPED{},
		eventType(type)
	{

	}

	void Init()
	{
		*static_cast<OVERLAPPED*>(this) = OVERLAPPED{};
		_owner.reset();
	}

	void SetOwner(std::shared_ptr <IocpObject> owner)
	{
		_owner = std::move(owner);
	}

	std::shared_ptr<IocpObject> ReleaseOwner()
	{
		return std::move(_owner);
	}

public:
	EventType eventType;

private:
	std::shared_ptr<IocpObject> _owner;
};



