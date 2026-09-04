#include "pch.h"

#include "Threading/JobQueue/JobQueue.h"

//_jobs와 _excuting은 반드시 _mutex안에서만 접근
//_executing==true -> 누군가 이 queue의 job을 실행중
//_executing==false queue가 실행중이 아님
void JobQueue::Push(Job job)
{
	if (job == nullptr)
		return;

	bool shouldExecute = false;
	{
		std::lock_guard<std::mutex>lock(_mutex);

		_jobs.push(std::move(job));

		if (_executing == false)
		{
			_executing = true;
			shouldExecute = true;
		}
	}

	if (shouldExecute)
	{
		Execute();
	}
}

void JobQueue::Execute()
{
	while (true)
	{
		Job job;

		{
			std::lock_guard<std::mutex> lock(_mutex);

			if (_jobs.empty())
			{
				_executing = false;
				return;
			}

			job = std::move(_jobs.front());

			_jobs.pop();
		}
		job();
	}
}
