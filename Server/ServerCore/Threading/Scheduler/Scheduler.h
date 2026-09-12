#pragma once

#include "Types.h"

#include <atomic>
#include <chrono>
#include <condition_variable>
#include <functional>
#include <memory>
#include <mutex>
#include <queue>
#include <thread>
#include <unordered_map>
#include <vector>

class Scheduler final
{

public:
	using Clock = std::chrono::steady_clock;

	using Task = std::function<void()>;

	using TaskId = uint64;

	inline static constexpr TaskId InvalidTaskId = 0;

public:

	Scheduler() = default;
	~Scheduler();

	Scheduler(const Scheduler&) = delete;
	Scheduler& operator=(const Scheduler&) = delete;

	Scheduler(Scheduler&&) = delete;
	Scheduler& operator=(Scheduler&&) = delete;


public:
	void Start();
	void Stop();
	uint32 NowMilliseconds() const noexcept;

	TaskId ScheduleAfter(
		std::chrono::milliseconds delay,
		Task task);

	TaskId ScheduleEvery(
		std::chrono::milliseconds Interval,
		Task tast);
	
	bool Cancel(TaskId taskId);

private:
	struct ScheduledTask
	{
		TaskId Id = InvalidTaskId;

		Clock::time_point ExecuteTime;

		std::chrono::milliseconds Interval{ 0 };

		bool Repeat = false;

		Task Callback;

		std::atomic<bool> Cancelled =false;
	};

	using ScheduledTaskRef = std::shared_ptr<ScheduledTask>;

	struct ScheduledTaskCompare
	{
		bool operator()(
			const ScheduledTaskRef& left,
			const ScheduledTaskRef& right
			)const
		{
			if (left->ExecuteTime == right->ExecuteTime)
			{
				return left->Id > right->Id;
			}

			return left->ExecuteTime > right->ExecuteTime;
		}
	};

private:
	TaskId Schedule(
		std::chrono::milliseconds delay,
		std::chrono::milliseconds interval,
		bool repeat,
		Task task
	);

	void Run();

private:
	std::atomic<bool> _running = false;

	std::thread _thread;

	std::mutex _mutex;

	std::condition_variable _conditionVariable;

	std::priority_queue<
		ScheduledTaskRef,
		std::vector<ScheduledTaskRef>,
		ScheduledTaskCompare
	> _tasks;

	std::unordered_map<
		TaskId,
		ScheduledTaskRef
	> _activeTasks;

	TaskId _nextTaskId = 1;

};

