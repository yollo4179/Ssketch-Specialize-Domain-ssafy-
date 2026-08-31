#include "pch.h"

#include "Network/Iocp/IocpCore.h"
#include "Network/Iocp/IocpObject.h"
#include "Network/Iocp/IocpEvent.h"

#include <iostream>

IocpCore::IocpCore()
{
	_iocpHandle = ::CreateIoCompletionPort(
		INVALID_HANDLE_VALUE,	//I/O Handle
		nullptr,				//기존 IOCP Handle
		0,						//CompletionKey
		0						//NumOfConcurrentThreads
	);

	if (_iocpHandle == nullptr)
	{
		std::cout
			<< "CreateIoCompletionPort Failed: "
			<< ::GetLastError()
			<< std::endl;
	}
}

IocpCore::~IocpCore()
{
	if (_iocpHandle != nullptr)
	{
		::CloseHandle(_iocpHandle);
		_iocpHandle = nullptr;
	}
}

//Socket과 IOCP를 연결합니다.
bool IocpCore::Register(IocpObject* iocpObject)
{
	if (iocpObject == nullptr)
		return false;

	HANDLE handle = ::CreateIoCompletionPort(
		iocpObject->GetHandle(),
		_iocpHandle,
		reinterpret_cast<ULONG_PTR>(iocpObject),
		0
	);

	if (handle == nullptr)
	{
		std::cout
			<< "IOCP Register Failed: "
			<< ::GetLastError()
			<< std::endl;
		return false;
	}

	return true;
}

/// <summary>
/// 완료된 작업을 꺼냅니다.
/// </summary>
/// <param name="timeoutMs"></param>
/// <returns></returns>
bool IocpCore::Dispatch(uint32 timeoutMs)
{
	DWORD numOfBytes = 0;
	ULONG_PTR completionKey = 0;
	LPOVERLAPPED overlapped = nullptr;

	BOOL result = GetQueuedCompletionStatus(
		_iocpHandle,
		&numOfBytes,
		&completionKey,
		&overlapped,
		timeoutMs
	);

	uint32 errorCode = 0;
	

	if (result == FALSE)
	{
		errorCode = ::GetLastError();

		if (overlapped == nullptr)
		{
			if (errorCode != WAIT_TIMEOUT)
			{
				std::cout
					<< "GetQueuedCompletionStatus Failed: "
					<< errorCode
					<< std::endl;
			}
			
			return false;
		}
	}

	IocpEvent* iocpEvent =
		static_cast<IocpEvent*>(overlapped);
	
	if (iocpEvent == nullptr)
		return false;

	std::shared_ptr<IocpObject> owner =
		iocpEvent->ReleaseOwner();

	IocpObject* iocpObject = nullptr;

	if (owner != nullptr)
		iocpObject = owner.get();
	else
		iocpObject = reinterpret_cast<IocpObject*>(completionKey);


	if (iocpObject == nullptr)
		return false;


	iocpObject->Dispatch(
		iocpEvent,
		static_cast<uint32>(numOfBytes),
		errorCode
	);

	return true;

}