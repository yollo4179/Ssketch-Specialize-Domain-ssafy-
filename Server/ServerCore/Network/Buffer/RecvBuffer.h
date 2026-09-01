#pragma once

#include <array>
#include <cstring>

#include "Types.h"

class RecvBuffer
{

public:
	static constexpr uint32 BUFFER_SIZE = 8192;

public:
	char* WritePos()
	{
		return _buffer.data() + _writePos;
	}

	const char* ReadPos() const
	{
		return _buffer.data() + _readPos;
	}

	uint32 WriteSize() const
	{
		return BUFFER_SIZE - _writePos;
	}

	uint32 DataSize() const
	{
		return _writePos - _readPos;
	}

	bool OnWrite(uint32 numOfBytes)
	{
		if (numOfBytes > WriteSize())
			return false;

		_writePos += numOfBytes;

		return true;
	}

	bool OnRead(uint32 numOfBytes)
	{
		if (numOfBytes > DataSize())
			return false;

		_readPos += numOfBytes;
		return true;
	}

	void Clean()
	{
		const uint32 dataSize = DataSize();

		if (dataSize == 0)
		{
			_readPos = 0;
			_writePos = 0;
			return;
		}

		if (_readPos == 0)
			return;

		std::memmove(
			_buffer.data(),
			_buffer.data() + _readPos,
			dataSize
		);

		_readPos = 0;
		_writePos = dataSize;
	}

private:
	std::array<char, BUFFER_SIZE> _buffer{};

	uint32 _readPos = 0;
	uint32 _writePos = 0;
};