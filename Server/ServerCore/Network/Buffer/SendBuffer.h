#pragma once

#include<memory>
#include <vector>

#include "Types.h"

class SendBuffer
{
public:
	explicit SendBuffer(uint32 size)
		:_buffer(size)
	{

	}

	SendBuffer(const SendBuffer&) = delete;
	SendBuffer& operator=(const SendBuffer&) = delete;

public:
	char* Data()
	{
		return _buffer.data();
	}

	const char* Data() const
	{
		return _buffer.data();
	}

	uint32 Size() const
	{
		return static_cast<uint32>(_buffer.size());
	}

private:
	std::vector<char> _buffer;
	//왜 vector형식?
	//이미 session마다 RecvBuffer를 재사용하므로
};

using SendBufferRef = std::shared_ptr<SendBuffer>;