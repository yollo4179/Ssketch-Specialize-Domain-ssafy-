#include "pch.h"

#include "Handler/Utils/StringUtils.h"

#include <limits>

bool StringUtils::DecodeUtf8(Bytes bytes, std::wstring& output)
{
	output.clear();
	if (bytes.empty())
		return true;

	if (bytes.size() > static_cast<std::size_t>(std::numeric_limits<int>::max()))
		return false;

	const int byteCount = static_cast<int>(bytes.size());
	const char* text = reinterpret_cast<const char*>(bytes.data());
	const int characterCount = ::MultiByteToWideChar(
		CP_UTF8,
		MB_ERR_INVALID_CHARS,
		text,
		byteCount,
		nullptr,
		0);
	if (characterCount <= 0)
		return false;

	output.resize(characterCount);
	return ::MultiByteToWideChar(
		CP_UTF8,
		MB_ERR_INVALID_CHARS,
		text,
		byteCount,
		output.data(),
		characterCount) == characterCount;
}

bool StringUtils::EncodeUtf8(const std::wstring& value, std::string& output)
{
	output.clear();
	if (value.empty())
		return true;

	if (value.size() > static_cast<std::size_t>(std::numeric_limits<int>::max()))
		return false;

	const int characterCount = static_cast<int>(value.size());
	const int byteCount = ::WideCharToMultiByte(
		CP_UTF8,
		WC_ERR_INVALID_CHARS,
		value.data(),
		characterCount,
		nullptr,
		0,
		nullptr,
		nullptr);
	if (byteCount <= 0)
		return false;

	output.resize(byteCount);
	return ::WideCharToMultiByte(
		CP_UTF8,
		WC_ERR_INVALID_CHARS,
		value.data(),
		characterCount,
		output.data(),
		byteCount,
		nullptr,
		nullptr) == byteCount;
}
