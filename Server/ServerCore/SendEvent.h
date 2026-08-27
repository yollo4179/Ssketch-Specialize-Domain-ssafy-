#pragma once

#include <vector>

#include "IocpEvent.h"
#include "SendBuffer.h"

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