#pragma once

#include <vector>

#include "Network/Iocp/IocpEvent.h"
#include "Network/Buffer/SendBuffer.h"

class SendEvent : public IocpEvent
{
public:
	SendEvent()
		:IocpEvent(EventType::Send)
	{

	}

	void Init()
	{
		IocpEvent::Init();
		sendBuffers.clear();
	}
public:
	std::vector<SendBufferRef> sendBuffers;
};