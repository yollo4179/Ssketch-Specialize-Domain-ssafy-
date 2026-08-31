# SSketch 네트워크 패킷 명세서 (v1)

> **작성 2026-08-31 · 클라이언트(Unity) 작성 · 서버(C++) 합의 필요**

## 0. 이 문서의 지위

이 문서가 **Wire 계약의 유일한 원본**이다. 코드와 이 문서가 다르면 코드가 틀린 것이 아니라
**먼저 이 문서를 고쳐 합의한 다음 양쪽 코드를 함께 맞춘다.**

정답의 우선순위:

```
이 명세서  →  golden byte 테스트(§6)  →  Unity Codec / C++ Codec  →  게임·서버 로직
```

폐기된 문서 — 아래 두 곳의 헤더 규격은 **더 이상 유효하지 않다.** 이 문서가 대체한다.

| 문서 | 폐기된 내용 | 비고 |
|---|---|---|
| `Client/Docs/TCPNetworks/TCPNetworkStructure.md` §5 | 24바이트 `LIRI` 매직 헤더 / Big Endian | 나머지 장(계층 구조·디스패처·스레딩·오류·사용 예)은 유효 |
| `Server/Server/Packets/CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md` §1 | 8바이트 헤더 서술 자체는 이 문서와 동일하나, 이후 서버 코드가 4바이트로 바뀌어 현재 코드와 어긋남 | payload·문자열 정책(§2 이후)은 유효 |

---

## 1. 공통 Wire 규칙

### 1.1 헤더 (8 bytes 고정)

| Offset | Size | Type | Field | 설명 |
|---:|---:|---|---|---|
| 0 | 2 | `uint16` | `size` | **헤더를 포함한 전체 패킷 크기** |
| 2 | 2 | `uint16` | `packetId` | 패킷 종류 (§3) |
| 4 | 4 | `uint32` | `sequence` | 요청·응답 대응용 |

- `size = 8 + payload 길이`. 수신 측은 `size < 8`이면 프로토콜 오류로 연결을 끊는다.
- `size`가 `uint16`이므로 **단일 패킷 최대 65535 bytes**, payload 최대 65527 bytes.
- 모든 정수는 **Little Endian**이다.

### 1.2 sequence 규칙

| 상황 | 값 |
|---|---|
| 클라이언트 요청(C2S) | 1 이상 |
| 서버 응답(S2C) | **요청과 같은 값을 그대로 반환** |
| 서버 브로드캐스트(Broad) | 항상 `0` |

- 클라이언트는 연결 단위로 1부터 증가시키며, 최대치를 넘으면 0을 건너뛰고 1로 되돌아간다.
- 응답 매칭의 **유일한 근거**다. 이 필드가 없으면 클라이언트의 `RequestAsync`가 어떤 응답이
  어떤 요청의 것인지 알 수 없다. (UDP 헤더의 `sequence`(uint16)와는 별개다.)

### 1.3 자료형

- `bool`은 `uint8`이며 **`0` 또는 `1`만 유효**하다. 그 외 값은 `InvalidPacket`으로 처리한다.
- `enum`은 명시된 정수 폭 그대로 전송한다(예: `PacketResultCode`는 `uint16`).
- 부호 없는 타입을 기본으로 하며, 부호 있는 값이 필요하면 명세에 명시한다.
- 시간이 필요할 경우 UTC Unix milliseconds (`int64`)를 쓴다. (현재 사용하는 패킷 없음)

### 1.4 문자열

- **UTF-8, BOM 없음.**
- 길이 필드는 **문자 수가 아니라 UTF-8 바이트 수**이며, 문자열 바로 앞에 온다.
- 빈 문자열은 길이 `0`이고 뒤따르는 바이트가 없다. `null`은 빈 문자열과 동일하게 취급한다.
- 수신 측은 UTF-8을 엄격히 검증하고, 선언 길이와 실제 남은 payload가 다르면 `InvalidPacket`.

| 데이터 | 허용 문자 | 문자 수 | UTF-8 최대 bytes | 길이 필드 |
|---|---|---:|---:|---|
| 닉네임 | 한글 포함, 제어 문자 불가 | 1~20 | 60 | `uint8` |
| 방 제목 | 한글·영문·숫자·공백 | 1~20 | 60 | `uint8` |
| 방 비밀번호 | 영문 대소문자·숫자 | 1~20 | 20 | `uint8` |

### 1.5 오류·예외 처리

| 상황 | 처리 |
|---|---|
| `size < 8` 또는 `size > 65535` | 프로토콜 오류, 연결 종료 |
| 등록되지 않은 `packetId` | **연결을 끊지 않고 그 패킷만 버린다** (한쪽이 새 패킷을 먼저 추가해도 세션이 죽지 않게) |
| payload 길이가 명세와 다름 | **프로토콜 위반으로 연결 종료.** 신뢰하는 상대가 규격을 어긴 것이므로 조용히 넘기지 않는다(`TCPNetworkStructure.md` §3.8). 클라이언트 구현이 실제로 이렇게 동작한다 |
| 문자열 길이 필드 > 최대치 | `InvalidPacket` |
| 응답 없이 timeout | 클라이언트가 요청 취소, 연결은 유지 |
| 연결 종료 | 대기 중인 모든 요청을 취소 처리 |

### 1.6 연결 유지 확인 (heartbeat)

클라이언트가 일정 간격으로 `Ping`(1)을 보내고 서버는 **같은 sequence로** `Pong`(2)을 돌려준다.
정해진 시간 안에 `Pong`이 오지 않으면 클라이언트는 연결 장애로 판단하고 연결을 끊는다.

| 항목 | 값 | 비고 |
|---|---|---|
| Ping 간격 | 5초 | 클라이언트 설정(`ProjectConfig`)으로 조정 |
| Pong 대기 | 15초 | 간격보다 커야 한다 |
| Ping sequence | 1 이상 | 일반 요청과 동일. Pong이 같은 값을 돌려줘야 짝지을 수 있다 |
| payload | 둘 다 없음 | `size = 8` |

이게 없으면 요청을 주고받지 않는 동안 서버가 죽어도 클라이언트가 모른다. 대기실에서
가만히 있는 상태가 정확히 그 상황이다. OS TCP keepalive는 보조 수단일 뿐 빠른 장애 탐지의
수단으로 쓰지 않는다.

> **서버 구현 전까지 클라이언트는 heartbeat를 꺼 둔다.** 지금의 에코 서버는 `Ping`을 그대로
> 되돌려 보내므로 응답이 `Pong`이 아니라 `Ping`이 되고, 클라이언트는 이를 응답 타입 불일치
> (프로토콜 위반)로 처리해 연결을 끊는다. 서버가 1/2를 처리하기 시작하면 클라이언트
> `ProjectConfig`에서 간격을 5초로 올리면 된다.

### 1.7 실패 응답 규칙

**성공(`Result == Success`)이 아닌 응답은 고정부까지만 보내고 가변 payload는 붙이지 않는다.**
가변부가 있는 응답(`RoomJoinResponse`)은 고정부의 길이 필드를 `0`으로 채운다.
클라이언트 디코더는 이 규칙을 전제로 구현되어 있다.

---

## 2. 서버에 요청하는 변경 (헤더 4 → 8 bytes)

현재 서버 `ServerCore/TCPPacketHeader.h`는 4바이트이고 `sequence`가 없다. 아래로 바꾼다.

```cpp
#pragma pack(push, 1)
struct TCPPacketHeader
{
    uint16 size;      // 헤더 포함 전체 크기
    uint16 packetId;
    uint32 sequence;  // 요청 1 이상 / 응답은 요청과 동일 / Broad는 0
};
#pragma pack(pop)

static_assert(sizeof(TCPPacketHeader) == 8);
```

**payload는 한 필드도 바꿀 필요가 없다.** 현재 서버 구조체와 Unity 코덱은 필드 순서·타입이
이미 완전히 일치하며, 어긋나는 것은 헤더 크기뿐이다. 따라서 기존 `static_assert` 값은
전부 **+4**만 하면 된다.

| 구조체 | 현재 | 변경 후 |
|---|---:|---:|
| `LoginPacket::C2SLoginRequestPrefix` | 5 | **9** |
| `LoginPacket::S2CLoginResponsePacket` | 14 | **18** |
| `RoomPacket::C2SRoomListRequestPacket` | 4 | **8** |
| `RoomPacket::S2CRoomListResponsePrefix` | 8 | **12** |
| `RoomPacket::RoomSummaryPrefix` | 14 | 14 (헤더 없음, 변경 없음) |
| `RoomPacket::C2SRoomCreateRequestPrefix` | 9 | **13** |
| `RoomPacket::S2CRoomCreateResponsePacket` | 14 | **18** |
| `RoomPacket::C2SRoomJoinRequestPrefix` | 13 | **17** |
| `RoomPacket::S2CRoomJoinResponsePrefix` | 28 | **32** |
| `RoomPacket::PlayerSummaryPrefix` | 14 | 14 (헤더 없음, 변경 없음) |

함께 정리할 것:

- `Server/Server/Packets/Common/TCPPacketHeader.h`가 **0바이트 빈 파일**이다.
  `RoomPacket.h`/`LoginPacket.h`가 `#include "TCPPacketHeader.h"`를 하므로 인클루드 경로에
  따라 이 빈 파일이 먼저 잡히면 빌드가 깨진다. 삭제하거나 `ServerCore` 쪽을 include 하도록
  정리한다.
- `ClientSession::OnRecv`가 아직 순수 에코다. `packetId` 분기와 핸들러가 필요하다.
  (에코 상태는 §6 골든 바이트 프레이밍 검증에는 그대로 쓸 수 있다.)

---

## 3. 패킷 목록

| ID | 이름 | 방향 | 응답 | sequence |
|---:|---|---|---|---|
| 1 | `Ping` | C2S | 2 | 1 이상 |
| 2 | `Pong` | S2C | (요청과 동일) | 요청과 동일 |
| 900 | `LoginRequest` | C2S | 901 | 1 이상 |
| 901 | `LoginResponse` | S2C | — | 요청과 동일 |
| 1000 | `RoomCreateRequest` | C2S | 1001 | 1 이상 |
| 1001 | `RoomCreateResponse` | S2C | — | 요청과 동일 |
| 1002 | `RoomListRequest` | C2S | 1003 | 1 이상 |
| 1003 | `RoomListResponse` | S2C | — | 요청과 동일 |
| 1004 | `RoomJoinRequest` | C2S | 1005 | 1 이상 |
| 1005 | `RoomJoinResponse` | S2C | — | 요청과 동일 |
| 1006 | `RoomJoinNotification` | Broad | — | 0 |
| 1007 | `RoomLeaveRequest` | C2S | 1020 | 1 이상 |
| 1008 | `RoomLeaveNotification` | Broad | — | 0 |
| 1009 | `RoomDeletedNotification` | Broad | — | 0 |
| 1010 | `GameReadyRequest` | C2S | 1011 | 1 이상 |
| 1011 | `GameReadyResponse` | S2C | — | 요청과 동일 |
| 1012 | `GameReadyNotification` | Broad | — | 0 |
| 1013 | `PlayerKickRequest` | C2S | 1014 | 1 이상 |
| 1014 | `PlayerKickResponse` | S2C | — | 요청과 동일 |
| 1015 | `PlayerKickNotification` | Broad | — | 0 |
| 1016 | `GameStartRequest` | C2S | 1017 | 1 이상 |
| 1017 | `GameStartResponse` | S2C | — | 요청과 동일 |
| 1018 | `GameStartNotification` | Broad | — | 0 |
| 1019 | `PlayerSkinChangeRequest` | C2S | 1022 | 1 이상 |
| 1020 | `RoomLeaveResponse` | S2C | — | 요청과 동일 |
| 1021 | `HostChangedNotification` | Broad | — | 0 |
| 1022 | `PlayerSkinChangeResponse` | S2C | — | 요청과 동일 |
| 1023 | `PlayerSkinChangeNotification` | Broad | — | 0 |

### 3.1 결과 코드 (`PacketResultCode`, `uint16`)

| 값 | 이름 | 값 | 이름 |
|---:|---|---:|---|
| 0 | `Success` | 19 | `EmptyRoomTitle` |
| 1 | `InvalidPacket` | 20 | `RoomTitleTooLong` |
| 2 | `InvalidNickname` | 21 | `InvalidRoomTitleCharacter` |
| 10 | `RoomNotFound` | 22 | `PasswordRequired` |
| 11 | `RoomFull` | 23 | `PasswordTooLong` |
| 12 | `NotRoomHost` | 24 | `InvalidPasswordCharacter` |
| 13 | `InvalidState` | 25 | `PublicRoomPasswordNotAllowed` |
| 14 | `PasswordMismatch` | 500 | `InternalError` |
| 15 | `InvalidRoomTitle` | | |
| 16 | `InvalidPassword` | | |
| 17 | `AlreadyInRoom` | | |
| 18 | `NotInRoom` | | |

### 3.2 기타 enum

| 이름 | 폭 | 값 |
|---|---|---|
| `RoomState` | `uint8` | 0 `Waiting`, 1 `Loading`, 2 `Playing`, 3 `Finished` |
| `LeaveReasonCode` | `uint16` | 0 `SelfLeave`, 1 `Kicked`, 2 `Disconnected`, 3 `RoomClosed`, 4 `HostLeft` |

---

## 4. 패킷별 payload 명세

아래 offset은 **payload 기준**(헤더 8바이트 제외)이다.

### 1 `Ping` (C2S) / 2 `Pong` (S2C)

payload 없음 (`size = 8`). `Pong`은 `Ping`의 sequence를 그대로 돌려준다. 규칙은 §1.6.

### 900 `LoginRequest` (C2S)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 1 | `uint8` | `nicknameByteLength` (1~60) |
| 1 | 가변 | UTF-8 | `nickname` |

`size = 8 + 1 + nicknameByteLength`. 로그인 성공 전에는 다른 요청을 보내지 않는다.

### 901 `LoginResponse` (S2C)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 8 | `uint64` | `playerIdentifier` — **수신자 자신의 ID** |

### 1000 `RoomCreateRequest` (C2S)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 1 | `uint8` | `maximumPlayers` |
| 1 | 1 | `uint8` | `gameModeIdentifier` |
| 2 | 1 | `uint8` | `isPrivateRoom` (0/1) |
| 3 | 1 | `uint8` | `roomTitleByteLength` |
| 4 | 1 | `uint8` | `passwordByteLength` (공개방이면 0) |
| 5 | 가변 | UTF-8 | `roomTitle` |
| — | 가변 | UTF-8 | `password` |

**길이 필드 2개가 문자열 본문보다 앞에 모여 있다.** 순서를 지켜야 한다.

### 1001 `RoomCreateResponse` (S2C)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 8 | `uint64` | `roomIdentifier` |

### 1002 `RoomListRequest` (C2S)

payload 없음 (`size = 8`).

### 1003 `RoomListResponse` (S2C)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 2 | `uint16` | `roomCount` |
| 4 | 반복 | — | `roomCount`개의 항목 |

항목 하나(`RoomSummaryPrefix` 14 bytes + 제목):

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `roomIdentifier` |
| 8 | 1 | `uint8` | `state` (`RoomState`) |
| 9 | 1 | `uint8` | `playerCount` |
| 10 | 1 | `uint8` | `maximumPlayers` |
| 11 | 1 | `uint8` | `gameModeIdentifier` |
| 12 | 1 | `uint8` | `isPrivateRoom` |
| 13 | 1 | `uint8` | `roomTitleByteLength` |
| 14 | 가변 | UTF-8 | `roomTitle` |

비밀번호 원문과 참가자 상세는 목록에 포함하지 않는다.
제목이 최대 길이일 때 단일 패킷에 담을 수 있는 방은 **최대 885개**다.

### 1004 `RoomJoinRequest` (C2S)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `roomIdentifier` |
| 8 | 1 | `uint8` | `passwordByteLength` (공개방이면 0) |
| 9 | 가변 | UTF-8 | `password` |

### 1005 `RoomJoinResponse` (S2C)

고정부 24 bytes:

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 8 | `uint64` | `roomIdentifier` |
| 10 | 8 | `uint64` | `hostPlayerIdentifier` |
| 18 | 1 | `uint8` | `maximumPlayers` |
| 19 | 1 | `uint8` | `playerCount` |
| 20 | 1 | `uint8` | `state` |
| 21 | 1 | `uint8` | `gameModeIdentifier` |
| 22 | 1 | `uint8` | `isPrivateRoom` |
| 23 | 1 | `uint8` | `roomTitleByteLength` |

성공일 때만 이어지는 가변부:

1. `roomTitleByteLength` bytes의 `roomTitle`
2. `playerCount`개의 참가자 항목 (`PlayerSummaryPrefix` 14 bytes + 닉네임)

참가자 항목:

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `playerIdentifier` |
| 8 | 1 | `uint8` | `isReady` (0/1) |
| 9 | 4 | `uint32` | `skinIdentifier` |
| 13 | 1 | `uint8` | `nicknameByteLength` |
| 14 | 가변 | UTF-8 | `nickname` |

**실패 시**: 고정부 24바이트만 보내고 `roomTitleByteLength = 0`, `playerCount = 0`으로 채운다(§1.6).

### 1006 `RoomJoinNotification` (Broad)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `playerIdentifier` |
| 8 | 1 | `uint8` | `isReady` |
| 9 | 4 | `uint32` | `skinIdentifier` |
| 13 | 1 | `uint8` | `nicknameByteLength` |
| 14 | 가변 | UTF-8 | `nickname` |

### 1007 `RoomLeaveRequest` (C2S) / 1016 `GameStartRequest` (C2S)

payload 없음 (`size = 8`).

### 1008 `RoomLeaveNotification` (Broad)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `playerIdentifier` |
| 8 | 2 | `uint16` | `reasonCode` (`LeaveReasonCode`) |

### 1009 `RoomDeletedNotification` (Broad)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `roomIdentifier` |
| 8 | 2 | `uint16` | `reasonCode` |

### 1010 `GameReadyRequest` (C2S)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 1 | `uint8` | `isReady` (0/1) |

### 1011 `GameReadyResponse` (S2C)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 1 | `uint8` | `isReady` |

### 1012 `GameReadyNotification` (Broad)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `playerIdentifier` |
| 8 | 1 | `uint8` | `isReady` |

### 1013 `PlayerKickRequest` (C2S)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `targetPlayerIdentifier` |

### 1014 `PlayerKickResponse` (S2C)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 8 | `uint64` | `targetPlayerIdentifier` |

### 1015 `PlayerKickNotification` (Broad)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `targetPlayerIdentifier` |
| 8 | 8 | `uint64` | `hostPlayerIdentifier` |
| 16 | 2 | `uint16` | `reasonCode` |

### 1017 `GameStartResponse` (S2C) / 1020 `RoomLeaveResponse` (S2C)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |

### 1018 `GameStartNotification` (Broad)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 4 | `uint32` | `startServerTick` |
| 4 | 4 | `uint32` | `randomSeed` |
| 8 | 2 | `uint16` | `sceneIdentifier` |

### 1019 `PlayerSkinChangeRequest` (C2S)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 4 | `uint32` | `skinIdentifier` |

### 1021 `HostChangedNotification` (Broad)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `newHostPlayerIdentifier` |

### 1022 `PlayerSkinChangeResponse` (S2C)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 4 | `uint32` | `skinIdentifier` |

### 1023 `PlayerSkinChangeNotification` (Broad)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `playerIdentifier` |
| 8 | 4 | `uint32` | `skinIdentifier` |

---

## 5. 실패 케이스 payload 요약

| 응답 | 실패 시 오는 것 |
|---|---|
| `LoginResponse` | 고정 10 bytes 전부 (`playerIdentifier = 0`) |
| `RoomCreateResponse` | 고정 10 bytes 전부 (`roomIdentifier = 0`) |
| `RoomListResponse` | `result` + `roomCount = 0` |
| `RoomJoinResponse` | 고정부 24 bytes만, 길이 필드 0 |
| `GameReadyResponse` | 고정 3 bytes 전부 |
| `PlayerKickResponse` | 고정 10 bytes 전부 |
| `GameStartResponse` / `RoomLeaveResponse` | 고정 2 bytes |
| `PlayerSkinChangeResponse` | 고정 6 bytes 전부 |

---

## 6. Golden byte 벡터

아래 값은 **실제 Unity 코덱을 실행해 생성**했고, 같은 코덱으로 디코딩해 왕복 일치까지
확인했다. C++ 구현은 **동일한 입력으로 동일한 바이트가 나오는지만 확인하면 된다.**

생성기: `Client/Assets/Game/Tests/Editor/PacketGoldenTests.cs` (Unity Test Runner에서 실행)

### 6.1 `RoomListRequest` — id 1002, seq 1, payload 없음

```
08 00 EA 03 01 00 00 00

08 00        size = 8
EA 03        packetId = 1002
01 00 00 00  sequence = 1
```

### 6.1.1 `Ping` (id 1, seq 1, payload 없음)

```
08 00 01 00 01 00 00 00

08 00        size = 8
01 00        packetId = 1 (Ping)
01 00 00 00  sequence = 1
```

### 6.1.2 `Pong` (id 2, seq 1 = 요청과 동일, payload 없음)

```
08 00 02 00 01 00 00 00
```

### 6.2 `LoginRequest` — id 900, seq 2, nickname "슥캐칭"

```
12 00 84 03 02 00 00 00 09 EC 8A A5 EC BA 90 EC B9 AD

12 00                    size = 18
84 03                    packetId = 900
02 00 00 00              sequence = 2
09                       nicknameByteLength = 9
EC 8A A5 ...             "슥캐칭" (UTF-8 9 bytes)
```

### 6.3 `LoginResponse` — id 901, seq 2, Success, playerId 42

```
12 00 85 03 02 00 00 00 00 00 2A 00 00 00 00 00 00 00

00 00                    result = 0 (Success)
2A 00 00 00 00 00 00 00  playerIdentifier = 42
```

### 6.4 `RoomCreateRequest` — id 1000, seq 3, 4인/모드 0/비공개/"테스트 방"/"abc123"

```
20 00 E8 03 03 00 00 00 04 00 01 0D 06 ED 85 8C EC 8A A4 ED 8A B8 20 EB B0 A9
61 62 63 31 32 33

04                       maximumPlayers = 4
00                       gameModeIdentifier = 0
01                       isPrivateRoom = true
0D                       roomTitleByteLength = 13
06                       passwordByteLength = 6
ED 85 8C ... EB B0 A9    "테스트 방"
61 62 63 31 32 33        "abc123"
```

### 6.5 `RoomJoinRequest` — id 1004, seq 4, roomId 1234567890123456789, "abc123"

```
17 00 EC 03 04 00 00 00 15 81 E9 7D F4 10 22 11 06 61 62 63 31 32 33

15 81 E9 7D F4 10 22 11  roomIdentifier = 1234567890123456789
06                       passwordByteLength = 6
61 62 63 31 32 33        "abc123"
```

### 6.6 `GameReadyRequest` — id 1010, seq 5, isReady true

```
09 00 F2 03 05 00 00 00 01
```

### 6.7 `PlayerSkinChangeRequest` — id 1019, seq 6, skin 7

```
0C 00 FB 03 06 00 00 00 07 00 00 00
```

### 6.8 `GameStartNotification` — id 1018, seq 0(Broad), tick 1000, seed 0x12345678, scene 3

```
12 00 FA 03 00 00 00 00 E8 03 00 00 78 56 34 12 03 00
```

### 6.9 `RoomListResponse` — id 1003, seq 1, 방 2개

방1: id 1, Waiting, 2/4, 모드 0, 공개, "AB" · 방2: id 2, Playing, 4/4, 모드 0, 비공개, "가"

```
2D 00 EB 03 01 00 00 00 00 00 02 00 01 00 00 00 00 00 00 00 00 02 04 00 00 02
41 42 02 00 00 00 00 00 00 00 02 04 04 00 01 03 EA B0 80
```

### 6.10 `RoomJoinResponse` (성공) — id 1005, seq 4, 참가자 2명

방 id 1, 방장 42, 4인 중 2명, Waiting, 공개, "AB" · 참가자 42(ready, skin 7, "가"), 43(대기, skin 0, "B")

```
42 00 ED 03 04 00 00 00 00 00 01 00 00 00 00 00 00 00 2A 00 00 00 00 00 00 00
04 02 00 00 00 02 41 42 2A 00 00 00 00 00 00 00 01 07 00 00 00 03 EA B0 80 2B
00 00 00 00 00 00 00 00 00 00 00 00 01 42
```

### 6.11 `RoomJoinResponse` (실패) — id 1005, seq 5, `RoomFull`

고정부 24바이트만, 길이 필드 0 (§1.6).

```
20 00 ED 03 05 00 00 00 0B 00 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
04 00 00 00 00 00
```

### 6.12 `RoomJoinNotification` — id 1006, seq 0, 43번 "B" 입장

```
17 00 EE 03 00 00 00 00 2B 00 00 00 00 00 00 00 00 00 00 00 00 01 42
```

---

## 6.13 참조 구현 — 백엔드가 맞춰볼 대상

C++ 서버가 준비되기 전에 클라이언트를 검증하려고, **명세만 보고 바이트를 직접 다루는 가짜
서버**를 C#으로 만들어 두었다.

`Client/Assets/Game/Tests/Editor/SpecCompliantTestServer.cs`

- 클라이언트 코덱을 **쓰지 않는다.** 헤더 8바이트를 손으로 파싱하고 응답도 손으로 조립한다.
  (클라 코덱으로 읽고 쓰면 클라가 혼자 틀린 규격을 써도 통과하기 때문이다.)
- 누적 수신 → `size`만큼 모였는지 확인 → 프레임 분리까지 서버가 해야 할 절차를 그대로 담았다.
- 응답을 **헤더 중간에서 일부러 쪼개 보내는** 모드가 있다.

**즉 이 파일이 C++ 서버가 해야 할 일을 C#으로 먼저 적어둔 것이다.** 백엔드는 이 동작을
그대로 구현하면 되고, 같은 입력에 §6의 바이트가 나오는지만 맞춰보면 된다.

`Client/Assets/Game/Tests/Editor/LoginFlowTests.cs`가 이 가짜 서버를 상대로 **실제 소켓**을 열어
연결 → `LoginRequest` → `LoginResponse` → 내 PlayerId 저장까지 관통 검증한다(응답 분할 수신,
sequence 오매칭 방지, 실패 코드, 연결 끊김 시 세션 무효화, 브로드캐스트 수신, 미등록 패킷 무시 포함).

## 7. 아직 합의되지 않은 항목

| # | 항목 | 현재 제안 |
|---:|---|---|
| 1 | 헤더 4 → 8 bytes | **이 문서의 전제.** 서버 담당자 확인 필요 |
| 2 | 인게임 패킷(3000번대) 범위 | 미착수. 로비·대기실 관통 후 착수 |
| 3 | heartbeat 주기·timeout | **결정됨: 5초 / 15초 (§1.6).** 서버가 `Ping`(1)/`Pong`(2)을 구현해야 한다 |
| 4 | 재접속·방 재입장 정책 | 미정 |
| 5 | TLS 적용 시점 | 미정 |
| 6 | 닉네임 중복 허용 여부 | 미정 (현재 `InvalidNickname`만 정의됨) |
| 7 | 브로드캐스트 순서·중복 보장 | 미정 |

## 8. 새 패킷 추가 절차

1. 이 문서에 패킷 표를 먼저 추가하고 서버 담당자와 합의한다.
2. `Core/IDs` — `PacketId`에 번호 추가 (`PacketModels.cs`)
3. `Payloads/LobbyRoomMessages.cs` — DTO 작성
4. `Payloads/LobbyRoomCodecs.cs` — Encode/Decode 작성
5. `Protocol/MessageSerialization.cs` — `MessageRegistry.CreateDefault()`에 등록
6. `Tests/Editor/PacketGoldenTests.cs` — golden byte 테스트 추가
7. Feature Service API 추가 (UI는 패킷을 몰라야 한다)
8. 이 문서 §6에 생성된 바이트를 붙여 서버에 전달
