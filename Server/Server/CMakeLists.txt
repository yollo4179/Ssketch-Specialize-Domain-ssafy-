
file(GLOB_RECURSE SERVER_SOURCES CONFIGURE_DEPENDS
    "*.cpp"
     "*.h"
)

# 실행 파일(Server.exe) 생성
add_executable(Server 
    ${SERVER_SOURCES}
)

# 핵심 포인트: Server가 ServerCore의 기능을 쓰니까 링크해 준다! (Winsock용 ws2_32도 같이 추가)
target_link_libraries(Server
    PRIVATE
        ServerCore   # <-- 여기서 ServerCore lib를 참조!
)

