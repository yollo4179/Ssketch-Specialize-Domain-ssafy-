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
	// Internal lifecycle/timer work only. Preserves FIFO when ordinary input is full.
	bool PushControl(Job job);
	void Shutdown();
	std::size_t GetPendingCount() const;

private:
	bool Enqueue(Job job, bool control);
	void Execute();

private:
	mutable std::mutex _mutex;
	std::queue<Job> _jobs;

	bool _executing = false;
	bool _shuttingDown = false;
};

