#include "pch.h"

#include "Threading/Scheduler/Scheduler.h"

Scheduler::~Scheduler()
{
	Stop();
}

void Scheduler::Start()
{
	bool expected = false;

	if (_running.compare_exchange_strong(expected, true) == false)
		return;

	_thread = std::thread(&Scheduler::Run, this);
}

void Scheduler::Stop()
{
	if (_running.exchange(false) == false)
		return;

	_conditionVariable.notify_all();

	if (_thread.joinable())
		_thread.join();
	{
		std::lock_guard<std::mutex> lock(_mutex);

		_tasks = {};
		_activeTasks.clear();
	}
}


Scheduler::TaskId Scheduler::ScheduleAfter(
	std::chrono::milliseconds delay,
	Task task
)
{
	return Schedule(
		delay,
		std::chrono::milliseconds(0),
		false,
		std::move(task)
	);
}

Scheduler::TaskId Scheduler::ScheduleEvery(
	std::chrono::milliseconds interval,
	Task task
)
{
	if (interval.count() <= 0)
		return InvalidTaskId;

	return Schedule(
		interval,
		interval,
		true,
		std::move(task)
	);
}

Scheduler::TaskId Scheduler::Schedule(
	std::chrono::milliseconds delay,
	std::chrono::milliseconds interval,
	bool repeat,
	Task task
)
{
	if (task == nullptr)
		return InvalidTaskId;

	if (delay.count() < 0)
		return InvalidTaskId;

	auto scheduledTask = std::make_shared<ScheduledTask>();
	{
		std::lock_guard<std::mutex> lock(_mutex);

		TaskId taskId = _nextTaskId++;

		if (taskId == InvalidTaskId)
			taskId = _nextTaskId++;

		scheduledTask->Id = taskId;

		scheduledTask->ExecuteTime = Clock::now() + delay;

		scheduledTask->Interval = interval;

		scheduledTask->Repeat = repeat;

		scheduledTask->Callback = std::move(task);

		_activeTasks.emplace(
			taskId,
			scheduledTask
		);

		_tasks.push(scheduledTask);

	}

	_conditionVariable.notify_one();

	return scheduledTask->Id;
}

bool Scheduler::Cancel(
	TaskId taskId
)
{
	if (taskId == InvalidTaskId)
		return false;

	std::lock_guard<std::mutex> lock(_mutex);

	const auto iterator = _activeTasks.find(taskId);

	if (iterator == _activeTasks.end())
		return false;

	iterator->second->Cancelled.store(true, std::memory_order_relaxed);

	_activeTasks.erase(iterator);

	_conditionVariable.notify_one();
	
	return true;
}

void Scheduler::Run()
{
	std::unique_lock<std::mutex> lock(_mutex);

	while (_running.load(std::memory_order_relaxed))
	{

		//CancelledTask 제거
		while (_tasks.empty() == false)
		{
			const auto& task = _tasks.top();

			if (task->Cancelled.load(std::memory_order_relaxed) == false)
				break;

			_tasks.pop();
		}

		//Task 없음

		if (_tasks.empty())
		{
			_conditionVariable.wait(lock);

			continue;
		}

		//가장 가까운 Task확인
		const ScheduledTaskRef task = _tasks.top();

		const auto now = Clock::now();

		if (now<task->ExecuteTime)
		{
			_conditionVariable.wait_until(
				lock,
				task->ExecuteTime
			);
			
			continue;
		}

		//Task 실행준비

		_tasks.pop();

		if (task->Repeat == false)
		{
			_activeTasks.erase(task->Id);
		}

		lock.unlock();

		if (task->Cancelled.load(std::memory_order_relaxed) == false)
			task->Callback();

		lock.lock();

		//반복되는 Task재등록
		if (task->Repeat)
		{
			if (_running.load(
				std::memory_order_relaxed)&&
				task->Cancelled.load(
					std::memory_order_relaxed) == false
				)
			{
				task->ExecuteTime = Clock::now() + task->Interval;

				_tasks.push(task);

			}
			else
			{
				_activeTasks.erase(task->Id);
			}
		}
	}
}

uint32 Scheduler::NowMilliseconds() const noexcept
{
	const auto now = Clock::now().time_since_epoch();
	return static_cast<uint32>(
		std::chrono::duration_cast<std::chrono::milliseconds>(now).count());
}
