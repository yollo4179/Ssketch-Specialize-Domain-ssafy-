#pragma once

#include "Session.h"

//
class ClientSession :public Session
{
protected:
	virtual void OnConnected() override;
	
	virtual void OnDisconnected()override;

	virtual void OnRecv(
		const char* buffer,
		uint32 len
	)override;
};

