cmake_minimum_required(VERSION 3.20)

file(GLOB_RECURSE CORE_SOURCES CONFIGURE_DEPENDS
    "*.cpp"
    "*.h"
)

add_library(ServerCore STATIC
    ${CORE_SOURCES}
)

target_include_directories(ServerCore
    PUBLIC
        ${CMAKE_CURRENT_SOURCE_DIR}
)

target_link_libraries(ServerCore
    PUBLIC
        spdlog::spdlog
        ws2_32
)
