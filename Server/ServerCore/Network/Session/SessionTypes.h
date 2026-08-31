#pragma once

#include <functional>
#include <memory>

class Session;

using SessionRef = std::shared_ptr<Session>;
using SessionFactory = std::function<SessionRef()>;