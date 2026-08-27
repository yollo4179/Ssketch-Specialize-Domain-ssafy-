#pragma once
//ServerCore파일에서 공통으로 사용하는 시스템/STL 헤더 넣기

#define WIN32_LEAN_AND_MEAN            
#define NOMINMAX

#include<WinSock2.h>
#include<MSWSock.h>
#include<WS2tcpip.h>
#include<Windows.h>


/*-----------------
		STL
-----------------*/
#include<iostream>
#include<memory>
#include<vector>
#include<queue>
#include<unordered_map>
#include<functional>

#include<atomic>
#include<mutex>
#include<thread>

/*-----------------
		Core
-----------------*/
#include "Types.h"
#include "Macros.h"

/*-----------------
 Memory Leak Check
-----------------*/
#include <crtdbg.h> 

#ifndef DBG_NEW 
#define DBG_NEW new ( _NORMAL_BLOCK , __FILE__ , __LINE__ ) 
#define new DBG_NEW 
#endif

#pragma comment(lib, "ws2_32.lib")
#pragma comment(lib, "mswsock.lib")


void HelloWorld();