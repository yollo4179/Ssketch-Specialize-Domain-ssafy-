cmake_minimum_required(VERSION 3.20)
project(SSketch_Server)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# 1. 외부 라이브러리(spdlog 등)는 여기서 한 번만 찾아두면 하위 프로젝트들에서 편하게 쓸 수 있습니다.
find_package(spdlog CONFIG REQUIRED)

# 2. 하위 폴더(프로젝트)들을 빌드 대상에 포함시킵니다.
add_subdirectory(ServerCore)
add_subdirectory(Server)