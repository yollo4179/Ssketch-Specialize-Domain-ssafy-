# Server 및 ServerCore 아키텍처

이 문서는 현재 workspace의 실제 C++ 코드 기준으로 `Server`와 `ServerCore`의 구조, 책임, 데이터 흐름, 수명 관리 및 리팩토링 시 유지해야 할 조건을 정리한다.

## 1. 프로젝트 개요

Windows C++20 기반 멀티플레이 게임 서버다.

```text
ServerCore
- IOCP 네트워크
- TCP Session
- Listener / AcceptEx
- Socket 공통 기능
- RecvBuffer / SendBuffer
- JobQueue
- Scheduler
- Logging
- 공통 타입 및 유틸리티

Server
- 서버 시작
- ClientSession / SessionManager
- Player / PlayerManager
- Room / RoomManager
- TCP PacketHandler 및 각 Handler
- UDP UdpService
- Draw
- Host Authority
- Chat
- Voice
- 게임 Phase
```

프로젝트 설정:

- `ServerCore`: Static Library
- `Server`: Application
- C++20
- Visual Studio v145
- Debug/Release, Win32/x64
- 양쪽 프로젝트 모두 PCH 사용
- `Server`는 `ServerCore`를 ProjectReference로 사용

핵심 의존 방향:

```text
Server
  -> ServerCore
	  -> Windows Socket / IOCP
```

`ServerCore`는 게임 규칙을 알지 않으며, `Server`가 게임과 패킷 로직을 담당한다.

---

## 2. 디렉터리 구조

### ServerCore

```text
ServerCore
├─ CorePch.h
├─ Types.h
├─ pch.h
├─ Logging
│  ├─ LogManager.h
│  └─ LogManager.cpp
├─ Network
│  ├─ Buffer
│  │  ├─ RecvBuffer.h
│  │  └─ SendBuffer.h
│  ├─ Iocp
│  │  ├─ AcceptEvent.h
│  │  ├─ IocpCore.h/.cpp
│  │  ├─ IocpEvent.h
│  │  ├─ IocpObject.h
│  │  └─ SendEvent.h
│  ├─ Listener
│  │  └─ Listener.h/.cpp
│  ├─ Packet
│  │  ├─ TCPPacketHeader.h
│  │  └─ UDPPacketHeader.h
│  ├─ Session
│  │  ├─ Session.h/.cpp
│  │  └─ SessionTypes.h
│  └─ Socket
│     └─ SocketUtils.h/.cpp
├─ Threading
│  ├─ JobQueue
│  │  └─ JobQueue.h/.cpp
│  └─ Scheduler
│     └─ Scheduler.h/.cpp
└─ Utils
   ├─ Macros.h
   └─ TimeUtils.h/.cpp
```

### Server

```text
Server
├─ Main
│  └─ Server.cpp
├─ Handler
│  ├─ PacketHandler
│  ├─ Connect
│  ├─ Chat
│  ├─ Room
│  ├─ Draw
│  ├─ HostAuthority
│  ├─ Heartbeat
│  ├─ Voice
│  └─ Utils
├─ Model
│  ├─ Player
│  ├─ Room
│  │  ├─ Room.h/.cpp
│  │  ├─ RoomDerivedFeatures
│  │  ├─ Managers
│  │  ├─ Services
│  │  └─ Types
│  ├─ Draw
│  ├─ Movement
│  └─ Voice
├─ Network
│  └─ UDP
├─ Packets
│  ├─ Connect
│  ├─ Chat
│  ├─ Room
│  ├─ Draw
│  ├─ HostAuthority
│  ├─ Heartbeat
│  ├─ Movement
│  ├─ Voice
│  ├─ PacketIdentifier.h
│  ├─ PacketTypes.h
│  └─ PacketResultCode.h
├─ Session
│  ├─ ClientSession
│  └─ SessionManager
├─ Utils
│  ├─ UUIDUtils
│  └─ Logging
└─ pch.h
```

---

## 3. ServerCore 네트워크 구조

### 3.1 SocketUtils

경로:

```text
ServerCore/Network/Socket/SocketUtils.h/.cpp
```

책임:

- `WSAStartup` 및 `WSACleanup`
- Overlapped TCP socket 생성
- socket 종료
- bind / listen
- `AcceptEx` 함수 포인터 획득

TCP socket은 IPv4, `SOCK_STREAM`, `WSA_FLAG_OVERLAPPED`로 생성한다.

### 3.2 IocpCore

경로:

```text
ServerCore/Network/Iocp/IocpCore.h/.cpp
```

책임:

- IOCP handle 생성
- `IocpObject` 등록
- `GetQueuedCompletionStatus` 호출
- 완료된 `IocpEvent`를 대상 객체에 전달

IOCP 완료 흐름:

```text
GetQueuedCompletionStatus
	-> OVERLAPPED 추출
	-> IocpEvent 변환
	-> Event owner 해제
	-> IocpObject 확인
	-> IocpObject::Dispatch()
```

CompletionKey에는 `IocpObject*`가 저장된다. 동시에 `IocpEvent`는 비동기 작업이 완료될 때까지 owner의 `shared_ptr`를 보유하여 수명을 보호한다.

### 3.3 IocpObject / IocpEvent

`IocpObject`는 IOCP 등록 객체의 인터페이스다.

현재 주요 구현 객체:

- `Listener`
- `Session`
- `UdpService`

`IocpEvent`는 `OVERLAPPED`를 상속하며 다음 이벤트 타입을 가진다.

```text
Accept
Connect
Recv
Send
UdpRecv
UdpSend
```

### 3.4 Listener

경로:

```text
ServerCore/Network/Listener/Listener.h/.cpp
```

TCP 연결 수락 전용 객체다.

시작 흐름:

```text
socket 생성
	-> bind
	-> listen
	-> AcceptEx 획득
	-> Listener IOCP 등록
	-> AcceptEx 비동기 등록
```

Accept 완료 흐름:

```text
AcceptEx 완료
	-> accept socket 확인
	-> SO_UPDATE_ACCEPT_CONTEXT
	-> SessionFactory 호출
	-> Session::Start()
	-> 다음 AcceptEx 등록
```

`Server`는 `SessionFactory`에서 `ClientSession`을 생성한다.

### 3.5 Session

경로:

```text
ServerCore/Network/Session/Session.h/.cpp
```

`Session`은 `IocpObject`와 `enable_shared_from_this<Session>`을 상속한다.

책임:

- TCP socket 소유
- IOCP 등록
- 비동기 `WSARecv`
- 비동기 `WSASend`
- TCP 패킷 조립
- 송신 큐 관리
- 연결 종료
- 수신 타임아웃 계산

수신 흐름:

```text
WSARecv 완료
	-> RecvBuffer에 기록
	-> TCPPacketHeader 확인
	-> packet size 검증
	-> 전체 패킷 도착 확인
	-> OnRecvPacket()
	-> 읽은 바이트 제거
	-> 남은 패킷 반복 처리
	-> 다음 WSARecv 등록
```

TCP는 패킷 경계를 보장하지 않으므로 헤더 분할, 본문 분할, 여러 패킷 결합을 모두 처리한다.

현재 TCP header:

```cpp
struct TCPPacketHeader
{
	uint16 size;
	uint16 packetId;
};
```

크기는 4바이트다.

비정상 패킷은 연결을 종료한다.

- 헤더보다 작은 packet size
- `RecvBuffer`보다 큰 packet size
- 수신 오류

송신은 `std::queue<SendBufferRef>`와 mutex를 사용한다. 한 Session에서 하나의 `WSASend`만 등록하고, 부분 송신 시 offset을 갱신한다.

### 3.6 Buffer

`RecvBuffer`:

- 고정 크기 8192바이트
- read/write position 관리
- 읽은 데이터 제거 후 남은 데이터 compact

`SendBuffer`:

- `std::vector<char>` 기반
- `std::shared_ptr`로 관리
- 비동기 송신이 끝날 때까지 수명 보장

---

## 4. ServerCore 동시성 구조

### 4.1 JobQueue

경로:

```text
ServerCore/Threading/JobQueue/JobQueue.h/.cpp
```

`std::function<void()>` 작업을 FIFO로 실행한다.

```text
MaximumPendingJobs = 1024
```

동일 JobQueue에 대한 동시 실행은 `_executing` 상태로 방지한다.

중요한 특성:

```text
Push()는 반드시 별도 스레드에서 비동기로 실행되는 것이 아니다.
```

- 큐가 유휴 상태이면 `Push()`를 호출한 스레드가 즉시 실행할 수 있다.
- 다른 작업이 실행 중이면 새 작업은 큐에 들어간다.

따라서 `Room::PushJob()`의 반환을 "항상 나중에 실행됨"으로 해석하면 안 된다.

`Shutdown()`은 신규 작업을 막고 대기 중인 작업을 삭제한다. 이미 실행 중인 작업을 강제로 중단하지는 않는다.

### 4.2 Scheduler

경로:

```text
ServerCore/Threading/Scheduler/Scheduler.h/.cpp
```

`steady_clock`과 별도 scheduler thread를 사용한다.

지원 기능:

```text
Start()
Stop()
ScheduleAfter()
ScheduleEvery()
Cancel()
```

내부적으로 priority queue에 실행 시간을 기준으로 작업을 저장한다. 반복 작업은 callback 실행 후 다음 실행 시간이 재등록된다.

Scheduler는 Room을 소유하지 않아야 한다. Room Phase에서는 `weak_ptr<Room>`을 캡처하고, callback 시점에 `lock()`한 뒤 Room JobQueue에 작업을 넣는다.

### 4.3 Logging

경로:

```text
ServerCore/Logging/LogManager.h/.cpp
```

`spdlog` 기반이다.

중앙 로그:

```text
server.log
```

기능별 채널을 별도 등록할 수 있다.

현재 Server 채널:

```text
room
host_authority
room_chat_<RoomId>
```

---

## 5. Server 시작 흐름

파일:

```text
Server/Main/Server.cpp
```

현재 시작 순서:

```text
LogManager 초기화
	-> room / host_authority 로그 채널 등록
	-> SocketUtils::Init()
	-> IocpCore 생성
	-> SessionManager 생성
	-> PlayerManager 생성
	-> UdpService 생성 및 시작
	-> Scheduler 생성 및 시작
	-> RoomManager에 Scheduler 주입
	-> Heartbeat 반복 작업 등록
	-> Host Authority stall 감시 등록
	-> Listener 시작
	-> IOCP worker thread 생성
	-> IocpCore::Dispatch() 반복
```

포트:

```text
TCP: 10000
UDP: 10001
```

Scheduler 작업:

```text
5초마다 HeartbeatHandler::Tick()
1초마다 UdpService::TickHostAuthority()
```

현재 `RoomManager`는 다음 방식으로 Scheduler를 받는다.

```cpp
RoomManager::GetInstance()->SetScheduler(scheduler);
```

RoomManager는 Scheduler를 소유하지 않고 `Scheduler*`만 보유한다.

---

## 6. Server Session / Player 구조

### 6.1 ClientSession

경로:

```text
Server/Session/ClientSession.h/.cpp
```

`ServerCore::Session`을 상속한다.

보유 참조:

```text
SessionManager&
PlayerManager&
UdpService&
```

추가 상태:

```text
sessionId
PlayerId
VoiceSessionState
Host Authority capability
```

연결 시:

```text
ClientSession::OnConnected()
	-> SessionManager에 등록
	-> sessionId 할당
```

연결 해제 시:

```text
Host Authority capability 초기화
	-> Voice 상태 초기화
	-> UdpService에서 Player binding 제거
	-> RoomHandler::HandleDisconnect()
	-> Player Room 퇴장
	-> PlayerManager에서 Player 제거
	-> SessionManager에서 Session 제거
```

### 6.2 SessionManager

경로:

```text
Server/Session/SessionManager.h/.cpp
```

`ClientSession`을 `shared_ptr`로 관리한다.

기능:

- Session 등록/제거
- SessionId 조회
- PlayerId로 Session 조회
- 전체 Session snapshot
- Session 개수 조회

### 6.3 Player / PlayerManager

경로:

```text
Server/Model/Player/Player.h/.cpp
Server/Model/Player/PlayerManager.h/.cpp
```

Player 상태:

```text
PlayerId
Nickname
SkinIdentifier
현재 RoomId
```

PlayerManager가 Player를 `shared_ptr`로 관리한다. Player 내부 상태는 mutex로 보호한다.

---

## 7. TCP Packet 처리

### 7.1 PacketHandler

경로:

```text
Server/Handler/PacketHandler.h/.cpp
```

TCP packet의 `packetId`를 기준으로 Handler를 호출한다.

등록 영역:

```text
Connect
Chat
Room
Voice
Heartbeat
HostAuthority
Draw
```

Fixed packet과 Variable packet을 지원한다.

Fixed packet:

```text
payload size == sizeof(Packet)
```

Variable packet:

```text
고정 prefix + variable payload
```

### 7.2 TCP 흐름

```text
TCP socket
	-> Session::ProcessRecv()
	-> ClientSession::OnRecvPacket()
	-> PacketHandler::Dispatch()
	-> 해당 Handler
	-> Player / Room / Service 처리
	-> PacketUtils 송신 또는 Broadcast
```

UDP 패킷은 일반 `PacketHandler`를 통하지 않고 `UdpService`가 직접 처리한다.

---

## 8. Room 구조

경로:

```text
Server/Model/Room/Room.h
Server/Model/Room/Room.cpp
Server/Model/Room/RoomDerivedFeatures/RoomHostAuthority.cpp
```

Room은 다음을 유지한다.

```cpp
class Room final
	: public std::enable_shared_from_this<Room>
```

RoomManager가 `std::shared_ptr<Room>`으로 관리하며, Room은 Scheduler를 참조만 보유한다.

Room은 aggregate root/facade다.

```text
Handler
	-> Room
		-> DrawingState
		-> HostAuthorityRoomService
		-> Room metadata
		-> Phase state
		-> JobQueue
```

Room 상태:

```text
RoomId
Room title
최대 인원
RoomState
게임 모드
비공개 여부 / 비밀번호
Host PlayerId
Player 목록
Ready 상태
Player ↔ Entity 매핑
CharacterState
Chat log
Closing 상태
Host Authority 상태
GamePhase
Phase sequence
Phase end time
DrawingState
JobQueue
Scheduler 참조
```

Room의 주요 기능:

```text
CanEnter / Enter / Leave
Contains / IsEmpty
Ready 처리
Chat log
Entity 조회 및 CharacterState
Draw / Undo / Clear facade
Host Authority facade
Phase 관리
PushJob
```

RoomState:

```cpp
enum class RoomState : uint8
{
	Waiting,
	Loading,
	Playing,
	Finished
};
```

Room 입장 시:

```text
Player 목록 추가
Ready 상태 추가
EntityId 할당
Player ↔ Entity 매핑 추가
CharacterState 생성
```

Room 퇴장 시:

```text
Player 목록 제거
Ready 제거
Entity 매핑 제거
CharacterState 제거
Host가 나가면 새로운 Host 선택
```

---

## 9. Room JobQueue 정책

같은 Room에서 순서가 중요한 작업은 하나의 JobQueue를 사용한다.

```text
Room 1 -> JobQueue 1
Room 2 -> JobQueue 2
```

주요 작업:

```text
Room 입장
Room 퇴장
Ready
Kick
Game Start
Draw
Undo
Clear
Host Authority TCP 이벤트
Phase Transition
```

의도:

```text
같은 Room의 게임 상태 변경은 순차 실행
다른 Room은 병렬 처리 가능
```

현재 UDP Host Snapshot은 `UdpService`에서 `Room::AcceptHostSnapshot()`을 직접 호출한다. 이 API는 Room mutex와 HostAuthorityRoomService 검증으로 보호되지만, 모든 Host Authority 변경이 같은 JobQueue에서 실행되는 것은 아니다.

---

## 10. Draw 구조

```text
DrawHandler
	-> Room
		-> DrawingState
			-> DrawingBoard
				-> DrawStroke
```

Draw는 TCP를 사용한다. Chunk 순서가 중요하고 누락 시 그림이 깨지기 때문이다.

### Packet / Model 분리

Packet wire 타입:

```text
DrawPacket::DrawPoint
```

내부 Model 타입:

```text
DrawingPoint
```

Handler에서 명시적으로 변환한다. Model이 Packet 타입을 참조하지 않도록 유지한다.

### DrawingState

```cpp
std::unordered_map<PlayerId, DrawingBoard> m_boards;
```

`TargetPlayerIdentifier`는 Broadcast 대상이 아니라 수정할 Canvas의 PlayerId다.

### DrawingBoard

```text
m_strokes
m_strokeIndices
m_completedStrokeIndices
```

Stroke 식별 키:

```text
DrawerPlayerIdentifier + StrokeIdentifier
```

`DrawStroke` 주요 필드:

```text
DrawerPlayerIdentifier
StrokeIdentifier
Color
BrushSize
IsFinished
IsRemoved
NextChunkSequence
Points
```

### Chunk 검증

Begin Chunk:

```text
ChunkSequence == 0
동일 StrokeKey가 없어야 함
```

일반 Chunk:

```text
ChunkSequence == NextChunkSequence
```

성공 시 `NextChunkSequence`를 증가시킨다.

### Undo

Undo는 vector에서 Stroke를 지우지 않고 logical delete한다.

```text
완료 Stroke index를 Drawer별로 보관
	-> 마지막 index pop
	-> IsRemoved = true
```

전체 Canvas를 재구성할 때는 `IsRemoved` Stroke를 제외해야 한다.

### Clear

Canvas 전체를 초기화한다.

```text
m_strokes
m_strokeIndices
m_completedStrokeIndices
```

### Broadcast

```text
Draw: Drawer 제외
Clear: Clear 실행자 제외
Undo: 실행자 포함 전체 Room
```

Handler 검증 순서:

```text
Room 참가 여부
	-> Target 참가 여부
	-> Phase 권한
	-> Model 수정
	-> Broadcast
```

---

## 11. Room GamePhase

Room Phase:

```cpp
enum class GamePhase : uint8
{
	Phase1 = 0,
	Phase2 = 1,
	Phase3 = 2
};
```

상태:

```cpp
GamePhase m_gamePhase;
uint32 m_phaseSequence;
uint64 m_phaseEndServerTimeMs;
```

규칙:

```text
Phase1
- 자기 Canvas만 Draw
- 자기 Canvas만 Undo
- 자기 Canvas만 Clear

Phase2
- 모든 Canvas에 Draw 가능
- 모든 Canvas에 Undo 가능
- Clear는 자기 Canvas만 가능

Phase3
- Draw 불가
- Undo 불가
- Clear 불가
```

Phase Scheduler 흐름:

```text
StartPhase()
	-> phase 변경
	-> sequence 증가
	-> phase end time 계산
	-> Scheduler.ScheduleAfter()
	-> weak_ptr<Room>.lock()
	-> Room::PushJob()
	-> NextPhase()
```

오래된 Timer는 다음 값으로 무효화한다.

```text
expectedPhase
expectedSequence
```

현재 미완성:

```text
GameStart에서 StartPhase(Phase1) 연결
PhaseChanged Notification
실제 Phase Duration 확정
Phase3 이후 종료 또는 반복
```

현재 Phase1/Phase2 Duration은 임시 30초다.

주의: Host Authority Packet에도 별도의 `GamePhase` enum이 존재한다. Room의 Phase1/Phase2/Phase3와 Host Authority의 Loading/BaselineReady/Countdown/Playing/Result/Teardown은 서로 다른 enum이다.

---

## 12. Host Authority

Host Authority는 Unity 호스트가 물리 및 월드 상태를 확정하고, 서버는 검증 및 중계하는 구조다.

```text
Guest input
	-> Server
		-> Unity Host
			-> authoritative state
				-> Server 검증
					-> 모든 Client relay
```

서버가 일반적으로 물리 재시뮬레이션을 하지는 않는다.

### World Context

```cpp
struct HostAuthorityWorldContext
{
	RoomId RoomIdentifier;
	uint32 WorldEpoch;
	uint32 AuthorityEpoch;
};
```

용도:

```text
RoomIdentifier
- Room 식별

WorldEpoch
- 게임 월드 세대

AuthorityEpoch
- 현재 Host 권위 세대
```

과거 게임 또는 과거 Host의 늦은 패킷을 차단하는 epoch fence다.

### HostAuthorityRoomService

경로:

```text
Server/Model/Room/Services/HostAuthorityRoomService.h/.cpp
```

Room은 facade이고 실제 권한 상태는 Service가 관리한다.

```text
HostAuthorityHandler
	-> Room
		-> HostAuthorityRoomService
```

관리 상태:

```text
현재 Context
현재 Host
active 여부
WaitingRoom Authority 여부
World/Authority epoch
Snapshot mirror
Lifecycle mirror
Entity mirror
Effect mirror
Ready mirror
Object interaction mirror
Object commit mirror
Attack commit mirror
World transaction 상태
ContentHash
RandomSeed
Simulation 상태
Ingress order
마지막 Snapshot tick
```

Room이 lock을 잡은 상태에서 Service를 호출한다. Service가 Room mutex를 직접 관리하지는 않는다.

### TCP Host Authority 기능

```text
2500 Protocol Capability
2503 Simulation Ready

2400 Object Spawn
2402 Object Despawn
2404 Object Interaction
2406 Object Interaction Result
2408 Object State Commit

2602 Game Lifecycle
2604 Game Lifecycle Ready

2700 Character Interaction
2703 State Effect Apply
2705 State Effect Remove
2707 Attack Result
2709 World Transaction
```

대부분의 흐름:

```text
TCP packet
	-> HostAuthorityHandler
	-> packet 검증 및 Domain 변환
	-> Room::PushJob()
	-> Room Host Authority API
	-> HostAuthorityRoomService
	-> Accepted / Duplicate / Rejected
	-> 필요 시 Broadcast
```

### Capability

현재 capability 값:

```text
ProtocolVersion = 4
SchemaVersion = 3
SchemaHash = 0x53534B4452370003
```

모든 참가자가 같은 capability를 지원해야 Game Start가 허용된다. 구버전 fallback은 사용하지 않는 방향이다.

---

## 13. UDP Host Authority

경로:

```text
Server/Network/UDP/UdpService.h/.cpp
```

UDP 설정:

```text
Port: 10001
Maximum Datagram: 1200 bytes
Concurrent Receive: 32
```

UdpService도 `IocpObject`이며 UDP Overlapped socket을 IOCP에 등록한다.

시작:

```text
UDP socket 생성
	-> UDP_CONNRESET 설정
	-> bind
	-> IOCP 등록
	-> 32개 WSARecvFrom 등록
```

### UDP Binding

UDP는 TCP Session과 별도로 동작하므로 UDP endpoint를 TCP Session과 결합한다.

Binding 정보:

```text
TCP SessionId
PlayerId
RoomId
EntityId
UDP endpoint
LastAcceptedSequence
Sequence window
```

최초 UDP 패킷 수신 시:

```text
UDP source IP 확인
	-> TCP peer IP 비교
	-> Player가 Room에 참가했는지 확인
	-> Room EntityId와 Actor EntityId 비교
	-> UDP binding 생성
```

### UDP Sequence

일반 패킷은 최신 sequence만 허용한다. Host Authority UDP는 최대 64개 sequence window에서 일부 재정렬을 허용하며 동일 datagram replay는 거부한다.

### 2000 Input

```text
C2SPlayerInputBatchRequest
	-> 서버 검증
	-> S2CPlayerInputBatchNotification
	-> 현재 Host에게 전달
```

검증:

```text
Packet size
Command count
입력 flags
Fire와 ShotIdentifier 관계
UDP binding
Room Context
Player EntityId
Sequence
```

클라이언트가 보낸 ActorEntityIdentifier를 직접 신뢰하지 않는다.

### 2002 Snapshot

```text
현재 Unity Host
	-> C2SHostWorldSnapshotRequest
	-> 서버 검증
	-> S2CWorldSnapshotNotification
	-> Room의 UDP endpoint 전체
```

검증:

```text
현재 Room
현재 Host
Host EntityId
WorldContext
Sequence
Snapshot part
Character 중복
Body 중복
좌표 범위
속도 범위
Rotation 범위
NaN/Infinity
flags
```

검증 후 Room의 `AcceptHostSnapshot()`을 호출한다.

### Clock Relay

```text
2505 Host Clock Probe
2506 Host Clock Probe Notification
2507 Host Clock Reply
2508 Host Clock Probe Response
```

서버는 Clock 값을 결정하지 않고 Host와 대상 Client 사이에서 relay한다.

### Host Stall

Scheduler가 1초마다 `UdpService::TickHostAuthority()`를 호출한다.

현재 초기 stall timeout은 10초다. Host가 정상이 아니거나 Snapshot이 일정 시간 도착하지 않으면 Host Authority 종료 처리를 시작한다.

---

## 14. Room Handler

경로:

```text
Server/Handler/Room/RoomHandler.h/.cpp
```

지원 기능:

```text
Disconnect
Room Create
Room List
Room Join
Room Leave
Ready
Player Kick
Game Start
Player Skin Change
```

Room 변경은 대부분 다음 순서를 따른다.

```text
현재 Player/Room 확인
	-> Room::PushJob()
	-> Room 참가 및 권한 재검증
	-> Room 상태 변경
	-> Player 상태 변경
	-> Response
	-> Broadcast
```

Room 생성 시 RoomManager가 검증 후 Room을 생성하고, Player가 Room에 들어간다.

Room 퇴장 시:

```text
Host Authority 정리
	-> Room::Leave()
	-> Player::LeaveRoom()
	-> UDP binding 제거
	-> Leave notification
	-> 빈 Room이면 RoomManager에서 제거
	-> Host 변경 notification
	-> WaitingRoom authority context 갱신
```

Game Start는 Host 여부, Ready, capability, Room 상태를 확인하고 Host Authority를 시작한다.

---

## 15. Chat / Voice / Heartbeat

### Chat

현재 Room 채널만 지원한다.

```text
C2SChatRequest = 800
S2CChatNotification = 801
```

UTF-8, 최대 길이, 제어 문자, 빈 메시지, Room 참가 여부를 검증한다.

현재 Chat은 Room JobQueue보다 Room 내부 mutex를 사용하는 직접 호출 방식이다.

### Voice

Vivox token을 서버에서 생성한다.

환경 변수:

```text
VIVOX_ISSUER
VIVOX_REALM
VIVOX_SIGNING_KEY
VIVOX_TOKEN_TTL_SEC
```

HMAC-SHA256과 Windows BCrypt API를 사용한다.

Voice 상태는 ClientSession에 저장하고 mutex로 보호한다.

### Heartbeat

5초마다 Session에 Heartbeat Request를 보낸다.

15초 이상 수신이 없는 Session은 Disconnect한다. timeout 계산은 Session 내부의 steady clock을 사용한다.

---

## 16. 현재 확인된 주의사항

### 16.1 TimeUtils 단위 불일치

`GetUnixTimeMs()`와 `GetSteadyTimeMs()`라는 이름과 달리 현재 구현은 `microseconds`로 변환한다.

반면 Room Phase 종료 시각은 `milliseconds`를 더한다. 이 부분은 단위 불일치 가능성이 있으므로 수정 전에 반드시 확인해야 한다.

### 16.2 Scheduler 수명

RoomManager는 Scheduler를 소유하지 않고 raw pointer로 참조한다.

```text
Scheduler 수명 > 모든 Room 수명
```

이 조건을 유지해야 한다. Room 생성 전에 `SetScheduler()`가 호출되어야 한다.

### 16.3 PushJob 실행 방식

`PushJob()`은 항상 비동기 실행이 아니다. 큐가 유휴 상태이면 호출 스레드가 Job을 즉시 실행할 수 있다.

### 16.4 Room 상태 접근

`CanDraw`, `CanUndo`, `CanClear`, `StartPhase`, `NextPhase` 등 일부 Phase 상태는 Room JobQueue 직렬화 계약에 의존한다. 권한 판정과 상태 변경은 가능하면 같은 Room JobQueue 안에서 실행해야 한다.

### 16.5 UDP Snapshot의 JobQueue 경계

UDP Snapshot은 현재 UdpService에서 Room API를 직접 호출하며, 일반 TCP Host Authority handler처럼 항상 Room JobQueue에 들어가지는 않는다. Room mutex와 Service validation으로 보호되지만, ordering 요구가 생기면 별도 검토가 필요하다.

### 16.6 Phase 미완성

아직 구현되지 않은 항목:

```text
GameStart -> StartPhase(Phase1)
PhaseChanged Notification
실제 Duration 확정
Phase3 이후 게임 종료 또는 반복
```

---

## 17. 리팩토링 불변 조건

앞으로 코드를 수정할 때 다음 조건을 유지해야 한다.

1. Room은 aggregate root/facade로 유지한다.
2. RoomManager는 `shared_ptr<Room>`을 관리한다.
3. Room은 `enable_shared_from_this<Room>`을 유지한다.
4. Scheduler는 Room을 소유하지 않는다.
5. Scheduler callback은 `weak_ptr<Room>`을 사용한다.
6. Scheduler callback은 Room 상태를 직접 수정하지 않는다.
7. Scheduler callback은 Room JobQueue에 작업을 넣는다.
8. 같은 Room의 순서가 중요한 작업은 Room JobQueue를 사용한다.
9. DrawingState/DrawingBoard 구조를 유지한다.
10. Handler가 DrawingBoard 내부에 직접 접근하지 않는다.
11. Handler가 HostAuthorityRoomService 내부에 직접 접근하지 않는다.
12. Host Authority는 Room facade를 통해 접근한다.
13. Client가 보낸 DrawerId를 신뢰하지 않는다.
14. Draw 실행자는 Session의 Player에서 획득한다.
15. TargetPlayerIdentifier는 Canvas 식별자다.
16. Packet 계층과 Model 계층을 분리한다.
17. Draw Chunk sequence 검증을 유지한다.
18. Undo logical delete를 유지한다.
19. Host Authority Context/epoch 검증을 유지한다.
20. UDP endpoint binding/sequence 검증을 유지한다.
21. 다른 Room의 JobQueue가 서로 간섭하지 않도록 한다.
22. 큰 폭의 재작성보다 빌드 가능한 작은 단위로 변경한다.

---

## 18. 핵심 요약

```text
ServerCore는 IOCP 기반 네트워크 및 스레딩 인프라다.

Server는 ServerCore 위에서 TCP/UDP 패킷과 게임 로직을 처리한다.

TCP는 Room, Draw, Chat, Voice, Host Authority 제어 패킷에 사용한다.
UDP는 Host Authority 입력, Snapshot, Clock relay에 사용한다.

Room은 aggregate root이며 DrawingState와 HostAuthorityRoomService를
내부에 보유한 facade다.

같은 Room의 순서가 중요한 상태 변경은 Room JobQueue로 직렬화한다.

Scheduler는 Room을 소유하지 않고 weak_ptr callback을 사용한다.
실제 Room 상태 변경은 Room JobQueue를 통해 수행하는 것이 원칙이다.

현재 전체 빌드는 성공한다.
```
