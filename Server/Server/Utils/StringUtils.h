#pragma once

#include "Types.h"

#include <span>
#include <string>

class StringUtils final
{
public:
	using Bytes = std::span<const BYTE>;

	static bool DecodeUtf8(Bytes bytes, std::wstring& output);
	static bool EncodeUtf8(const std::wstring& value, std::string& output);

private:
	StringUtils() = delete;
};
