#pragma once

#include <Windows.h>
#include "Types.h"

//Iocp에 여러종류의 객체가 들어가므로,
//공통 인터페이스를 만든다.

class IocpEvent;

class IocpObject
{
public:
	virtual ~IocpObject() = default;

	virtual HANDLE GetHandle() = 0;

	virtual void Dispatch(
		IocpEvent* event,
		uint32 numOfBytes,
		uint32 errorCode
	) = 0;
};