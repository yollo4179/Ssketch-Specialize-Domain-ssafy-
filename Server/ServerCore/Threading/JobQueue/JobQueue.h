#pragma once

#include <functional>
#include <mutex>
#include <queue>
#include <cstddef>

class JobQueue final
{
public:
	using Job = std::function<void()>;
	inline static constexpr std::size_t MaximumPendingJobs = 1'024;

public:
	bool Push(Job job);
	void Shutdown();
	std::size_t GetPendingCount() const;

private:
	void Execute();

private:
	mutable std::mutex _mutex;
	std::queue<Job> _jobs;

	bool _executing = false;
	bool _shuttingDown = false;
};

