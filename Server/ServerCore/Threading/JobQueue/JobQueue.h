#pragma once

#include <functional>
#include <mutex>
#include <queue>

class JobQueue final
{
public:
	using Job = std::function<void()>;

public:

	void Push(Job job);

private:
	void Execute();

private:
	std::mutex _mutex;
	std::queue<Job> _jobs;

	bool _executing = false;
};

