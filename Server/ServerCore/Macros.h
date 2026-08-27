#pragma once

#pragma once

#include <memory>
#include <mutex>
/*Mutex 직렬화 싱글톤이 동시 접속을 허용하면 레이스컨딧션이 발생할 수 있다.*/
#define DECLARE_SHARED_SINGLETON(Type)                          \
public:                                                        \
    static std::shared_ptr<Type> GetInstance()                  \
    {                                                          \
        std::scoped_lock lock(GetInstanceMutex());             \
                                                               \
        auto& instance = GetInstanceStorage();                 \
                                                               \
        if (instance == nullptr)                               \
        {                                                      \
            instance = std::shared_ptr<Type>(                  \
                new Type(),                                    \
                [](Type* ptr)                                  \
                {                                              \
                    delete ptr;                                \
                });                                            \
        }                                                      \
                                                               \
        return instance;                                       \
    }                                                          \
                                                               \
    static void DestroyInstance()                              \
    {                                                          \
        std::shared_ptr<Type> instance;                        \
                                                               \
        {                                                      \
            std::scoped_lock lock(GetInstanceMutex());         \
            instance = std::move(GetInstanceStorage());        \
        }                                                      \
                                                               \
        instance.reset();                                      \
    }                                                          \
                                                               \
private:                                                       \
    static std::shared_ptr<Type>& GetInstanceStorage()          \
    {                                                          \
        static std::shared_ptr<Type> instance;                 \
        return instance;                                       \
    }                                                          \
                                                               \
    static std::mutex& GetInstanceMutex()                       \
    {                                                          \
        static std::mutex mutex;                               \
        return mutex;                                          \
    }                                                          \
                                                               \
private:

//여기서부터 추가하시오