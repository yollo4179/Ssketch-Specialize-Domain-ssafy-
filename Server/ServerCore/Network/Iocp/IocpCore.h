#pragma once

#include <Windows.h>
#include "Types.h"

//실제 Io Completion Port를 생성
//소켓을 IOCP에 등록
//Iocp객체를 관리한다.

class IocpObject;

class IocpCore
{
public:
	IocpCore();
	~IocpCore();

	bool Register(IocpObject* iocpObject);

	bool Dispatch(uint32 timeoutMs = INFINITE);

	HANDLE GetHandle() const
	{
		return _iocpHandle;
	}

private:
	HANDLE _iocpHandle = nullptr;
};

