# SSketch 네트워크 패킷 명세서 (v1)

> **작성 2026-08-31 · 클라이언트(Unity) 작성 · 서버(C++) 합의 필요**

## 서버 추가 계약 — 밤 아이템 지급 (2026-09-18)

서버에 구현된 `S2CNightItemGrantedNotification = 2200`을 클라이언트가 수신한다.
TCP Little Endian 4B 헤더(`size u16`, `packetId u16`)를 사용하며 sequence는 없다.
전체 크기는 21B, payload는 17B다.

| Payload offset | 필드 | 타입 |
|---|---|---|
| 0 | GameLoopId | u32 |
| 4 | Round | u8 |
| 5 | PlayerIdentifier | u64 |
| 13 | ItemDefinitionId | u32 |

서버는 밤 PhaseStart 통지 후 방 전체에 플레이어별 한 패킷씩 방송한다.
라운드마다 플레이어에게 정의 ID 1~11 중 하나를 무작위 배정한다.
GameLoopId·Round·PlayerIdentifier는 0이 아니다. ACK나 지급 요청은 없다.
클라이언트는 같은 게임 루프·라운드·플레이어의 최초 배정을 보관한다.
클라이언트는 배정을 플레이어별 생성·자동 획득 요청 및 호스트 장착 확정으로 연결한다.
밤 종료 시 지급 오브젝트는 해제·숨김 처리한다. 기존 2400/2404/2408 계약을 사용한다.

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

서버가 5초마다 `HeartbeatRequest`(902)를 보내고, 클라이언트는 수신 즉시
`HeartbeatResponse`(903)를 보낸다. 둘 다 payload가 없으며 TCP 4-byte header 자체가 전체 frame이다.
서버는 마지막 유효 C2S 패킷 수신 후 15초가 지나면 연결을 종료한다.

| 항목 | 값 | 비고 |
|---|---|---|
| Request 간격 | 5초 | 서버 scheduler가 관리 |
| idle timeout | 15초 | 서버가 모든 유효 C2S 수신으로 갱신 |
| sequence | wire에 없음 | `PacketEnvelope.Sequence` 사용 안 함 |
| payload | 둘 다 없음 | `size = 4` |

이게 없으면 요청을 주고받지 않는 동안 서버가 죽어도 클라이언트가 모른다. 대기실에서
가만히 있는 상태가 정확히 그 상황이다. OS TCP keepalive는 보조 수단일 뿐 빠른 장애 탐지의
수단으로 쓰지 않는다.

클라이언트는 heartbeat를 `Pump()` 및 gameplay publisher에서 분리한 TCP 제어 패킷으로 처리한다.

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
| `RoomPacket::RoomSummaryPrefix` | 18 | 18 (헤더 없음, 변경 없음) |
| `RoomPacket::C2SRoomCreateRequestPrefix` | 10 | **14** |
| `RoomPacket::S2CRoomCreateResponsePacket` | 20 | **24** |
| `RoomPacket::C2SRoomJoinRequestPrefix` | 13 | **17** |
| `RoomPacket::S2CRoomJoinResponsePrefix` | 28 | **32** |
| `RoomPacket::PlayerSummaryPrefix` | 16 | 16 (헤더 없음, 변경 없음) |

> **2026-09-09 갱신.** 위 "현재" 열은 원래 세 구조체를 잘못 세고 있었다 —
> `S2CRoomCreateResponsePacket`은 `creatorEntityIdentifier`(2)를,
> `PlayerSummaryPrefix`는 `entityIdentifier`(2)를 빼고 센 값이었다(§4.1001, §4.1005).
> 여기에 이번 `roomCode`(4)가 `RoomSummaryPrefix`와 `S2CRoomCreateResponsePacket`에
> 더해졌다. 표는 두 가지를 모두 반영한 값이다.

함께 정리할 것:

- `Server/Server/Packets/Common/TCPPacketHeader.h`가 **0바이트 빈 파일**이다.
  `RoomPacket.h`/`LoginPacket.h`가 `#include "TCPPacketHeader.h"`를 하므로 인클루드 경로에
  따라 이 빈 파일이 먼저 잡히면 빌드가 깨진다. 삭제하거나 `ServerCore` 쪽을 include 하도록
  정리한다.
- `ClientSession::OnRecv`가 아직 순수 에코다. `packetId` 분기와 핸들러가 필요하다.
  (에코 상태는 §6 골든 바이트 프레이밍 검증에는 그대로 쓸 수 있다.)

---

## 3. 패킷 목록

패킷 ID는 1000 단위 대분류와 100 단위 소분류로 관리한다. InGame은 아래 소분류를
고정 기준으로 사용한다.

| 범위 | 분류 |
|---:|---|
| 0800~0899 | Communication — Chat / Voice |
| 0900~0999 | Communication — Connection / Heartbeat |
| 1000~1999 | Room / Lobby |
| 2000~2099 | InGame — Player State |
| 2100~2199 | InGame — Day Phase / Drawing |
| 2200~2299 | InGame — Night Phase |
| 2300~2399 | InGame — Dawn Phase / Evaluation |
| 2400~2499 | InGame — Object |
| 2500~2599 | InGame — Host |
| 2600~2699 | InGame — LifeCycle |
| 2700~2999 | InGame — Common |
| 7000~7999 | Object Interaction |

| ID | 이름 | 방향 | 응답 | sequence |
|---:|---|---|---|---|
| 800 | `ChatRequest` | C2S | 없음 | 1 이상 |
| 801 | `ChatNotification` | S2C Broad | — | 0 |
| 802 | `VoiceTokenRequest` | C2S | 803 | 1 이상 |
| 803 | `VoiceTokenResponse` | S2C | — | 요청과 동일 |
| 804 | `VoiceIdentityNotification` | S2C | — | 0 |
| 805 | `VoiceMemberListRequest` | C2S | 806 | 1 이상 |
| 806 | `VoiceMemberListResponse` | S2C | — | 요청과 동일 |
| 900 | `LoginRequest` | C2S | 901 | 1 이상 |
| 901 | `LoginResponse` | S2C | — | 요청과 동일 |
| 902 | `HeartbeatRequest` | S2C | 903 | wire에 없음 |
| 903 | `HeartbeatResponse` | C2S | — | wire에 없음 |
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
| 1024 | `RoomFindByCodeRequest` | C2S | 1025 | 1 이상 |
| 1025 | `RoomFindByCodeResponse` | S2C | — | 요청과 동일 |
| 2000 | `PlayerInputBatchRequest` | C2S **UDP** | 없음 | 1 이상 |
| 2001 | `PlayerInputBatchNotification` | S2C **UDP** (Host only) | — | 1 이상 |
| 2002 | `HostWorldSnapshotRequest` | C2S **UDP** (Host only) | — | 1 이상 |
| 2003 | `WorldSnapshotNotification` | S2C **UDP** Broad | — | 1 이상 |
| 2100 | `C2SDrawStrokeChunkRequest` | C2S | 없음 | 1 이상 |
| 2101 | `S2CDrawStrokeChunkNotification` | S2C Broad | — | 0 |
| 2102 | `C2SDrawClearRequest` | C2S | 없음 | 1 이상 |
| 2103 | `S2CDrawClearNotification` | S2C Broad | — | 0 |
| 2104 | `C2SDrawUndoRequest` | C2S | 없음 | 1 이상 |
| 2105 | `S2CDrawUndoNotification` | S2C Broad | — | 0 |
| 2400 | `HostObjectSpawnRequest` | C2S (Host only) | — | 1 이상 |
| 2401 | `ObjectSpawnNotification` | S2C Broad | — | 0 |
| 2402 | `HostObjectDespawnRequest` | C2S (Host only) | — | 1 이상 |
| 2403 | `ObjectDespawnNotification` | S2C Broad | — | 0 |
| 2404 | `WorldObjectCommandRequest` | C2S | 2405 | 1 이상 |
| 2405 | `WorldObjectCommandResponse` | S2C | — | 요청과 동일 |
| 2406 | `WorldObjectChangedNotification` | S2C Broad | — | 0 |
| 2407 | `WorldObjectSnapshotNotification` | S2C Broad | — | 0 |
| 2500 | `ProtocolCapabilityRequest` | C2S | 2501 | 1 이상 |
| 2501 | `ProtocolCapabilityResponse` | S2C | — | 요청과 동일 |
| 2502 | `AuthorityContextNotification` | S2C | — | 0 |
| 2503 | `SimulationReadyRequest` | C2S | 없음 | 1 이상 |
| 2504 | `MembershipChangeNotification` | S2C (Host only) | — | 0 |
| 2505 | `HostClockProbeRequest` | C2S **UDP** | 2506 | 1 이상 |
| 2506 | `HostClockProbeNotification` | S2C **UDP** (Host only) | 2507 | 서버 발급 |
| 2507 | `HostClockReplyRequest` | C2S **UDP** (Host only) | 2508 | 1 이상 |
| 2508 | `HostClockProbeResponse` | S2C **UDP** | — | 요청과 동일 |
| 2600 | `SimulationStartedNotification` | S2C Broad | — | 0 |
| 2601 | `SimulationEndedNotification` | S2C Broad | — | 0 |
| 2602 | `HostGameLifecycleRequest` | C2S (Host only) | — | 1 이상 |
| 2603 | `GameLifecycleNotification` | S2C Broad | — | 0 |
| 2604 | `GameLifecycleReadyRequest` | C2S | — | 1 이상 |
| 2605 | `GameLifecycleReadyNotification` | S2C (Host only) | — | 0 |
| 2700 | `CharacterInteractionRequest` | C2S | 2701 | 1 이상 |
| 2701 | `CharacterInteractionResponse` | S2C | — | 요청과 동일 |
| 2702 | `CharacterInteractionNotification` | S2C Broad | — | 0 |
| 2703 | `HostStateEffectApplyRequest` | C2S (Host only) | — | 1 이상 |
| 2704 | `StateEffectAppliedNotification` | S2C Broad | — | 0 |
| 2705 | `HostStateEffectRemoveRequest` | C2S (Host only) | — | 1 이상 |
| 2706 | `StateEffectRemovedNotification` | S2C Broad | — | 0 |
| 2707 | `WorldCommandRequest` | C2H | 2711 또는 2708 | 1 이상 |
| 2708 | `WorldCommandNotification` | C2H | — | 요청 sequence |
| 2709 | `HostWorldTransactionRequest` | H2C | — | 1 이상 |
| 2710 | `WorldTransactionNotification` | H2C Broad | — | 0 |
| 2711 | `WorldCommandResponse` | H2C | — | 요청과 동일 |
| 2712 | `HostCommandResultRequest` | H2C | — | 1 이상 |
| 3003 | `UpdateCharacterStateRequest` | **폐기됨** (legacy codec fixture만 보존) | — | — |
| 3004 | `RoomCharacterSnapshotNotification` | **폐기됨** (legacy codec fixture만 보존) | — | — |

> **실행 중인 이동 UDP는 2000~2003(호스트 권위 경로), 2505~2508(호스트 시계)다.**
> 나머지는 TCP이며 두 전송로는 헤더 크기가 다르다(1절).
> `MessageRegistry`가 패킷별 허용 전송로를 강제한다. 3003/3004는 어느 전송로에도
> 등록하지 않아 실행 중 송수신할 수 없고, TCP로 2000을 보내도 클라이언트가 거부한다.
>
> **상호작용은 InGame/Common의 2700~2702를 사용한다.**
> 호스트 권위 입력/스냅샷은 Player State의 2000~2003을 사용한다. §9를 함께 본다.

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
| `CharacterStateFlags` | `uint16` | bit0 `Grounded`, bit1 `Sprinting`, bit2 `Jumping`, bit3 `Falling` — bit4~15 예약 |
| `CharacterActionState` | `uint8` | 0 `None`, 1 `Interact`, 2 `Emote` |
| `InteractionTargetKind` | `uint8` | 0 `Player`(대상 ID는 PlayerId), 1 `WorldObject`(예약) |
| `WorldObjectKind` | `uint8` | 0 `None`, 1 `Painting` |
| `WorldObjectCommand` | `uint8` | 0 `None`, 1 `PickUp`, 2 `Drop`, 3 `Place` |
| `WorldObjectFlags` | `uint16` | bit0 `Stolen` — bit1~15 예약 |

### 3.3 EntityId 번호 공간

`EntityId`(`uint16`)는 **방 안에서만 유효한** 번호이며 서버가 발급한다. 범위로 종류를 가른다.

| 범위 | 용도 |
|---:|---|
| 0 | `Invalid` — "없음"을 뜻한다. 소지자 없음도 0이다 |
| 1 ~ 999 | 캐릭터 (서버 `PacketIdentifier.h`의 `CharacterEnd = 999`) |
| 1000 ~ 4999 | 월드 오브젝트 |

클라이언트는 이 범위를 검사해서 벗어난 값을 버린다. 서버가 캐릭터 번호로 오브젝트를
보내면 조용히 무시되므로, **양쪽이 같은 경계를 써야 한다.**

**모르는 값을 만났을 때의 규칙**은 방향에 따라 다르다.

- `Kind`·`Flags`처럼 **서술하는 값**은 모르면 강등해서 받는다(`None`, 비트 버림).
  서버가 새 종류를 먼저 추가해도 옛 클라이언트가 죽지 않게 하기 위해서다.
- `Command`처럼 **행동을 지시하는 값**은 모르면 **거부한다.** 무슨 뜻인지 모르는 채로
  실행하면 상태가 어긋난다.

### 3.4 방 코드 (`roomCode`) 번호 공간

`roomCode`(`uint32`)는 사람이 입으로 불러 줄 수 있게 만든 **6자리 십진수**다.
`roomIdentifier`(`uint64` UUID)는 화면에 띄우거나 받아 적기에 너무 크다.

| 값 | 뜻 |
|---:|---|
| 0 | `Invalid` — 코드 없음. 실패 응답이 이 값을 쓴다 |
| 100000 ~ 999999 | 유효한 방 코드 |

- 서버가 방을 만들 때 발급하고, **같은 시점에 살아 있는 방들 사이에서만** 유일하다.
- 방이 사라지면 코드를 회수하며, 나중에 다른 방에 다시 나갈 수 있다.
  **영구 식별자가 아니다** — 방을 가리키는 영구 식별자는 `roomIdentifier`뿐이다.
- 클라이언트는 이 범위를 벗어난 값을 "코드 없음"으로 취급한다.
- 참가 요청은 지금도 `roomIdentifier`로 한다. 코드는 목록에서 방을 **찾는** 용도다.

---

## 4. 패킷별 payload 명세

아래 offset은 **payload 기준**이다. 제외되는 헤더 크기는 전송로마다 다르다 —
**TCP 4바이트, UDP 8바이트**(1절). 양쪽 구현이 이미 그렇게 굳어 있다:

- 서버 `ServerCore/Network/Packet/TCPPacketHeader.h` — `static_assert(sizeof(TCPPacketHeader) == 4)`
- 서버 `UDPPacketHeader.h` — `static_assert(sizeof(UDPPacketHeader) == 8)`
- 클라이언트 `PacketModels.cs` — `PacketHeader.Size = 4`, `UdpPacketHeader.Size = 8`

> **주의 — 6.1~6.12의 기존 벡터는 이 규칙과 다르다.** 그 벡터들은 7-1의 "헤더를 8바이트로
> 통일하자"는 제안이 채택될 것을 전제로 작성돼, TCP 패킷에도 `sequence` 4바이트가 들어 있다.
> 제안은 채택되지 않았다(위 `static_assert` 참조). **TCP 벡터를 다시 뽑아야 한다.**
> 아래 6A절의 3000번대 벡터는 실제 규칙(TCP 4 / UDP 8)으로 생성했다.

### 902 `HeartbeatRequest` (S2C) / 903 `HeartbeatResponse` (C2S)

payload 없음 (`size = 4`). 규칙은 §1.6.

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
| 1 | 1 | `uint8` | `maxDay` (게임 라운드 수, 1 이상) |
| 2 | 1 | `uint8` | `isPrivateRoom` (0/1) |
| 3 | 1 | `uint8` | `roomTitleByteLength` |
| 4 | 1 | `uint8` | `passwordByteLength` (공개방이면 0) |
| 5 | 1 | `uint8` | `roomOptions` (아래 비트) |
| 6 | 가변 | UTF-8 | `roomTitle` |
| — | 가변 | UTF-8 | `password` |

**길이 필드 2개가 문자열 본문보다 앞에 모여 있다.** 순서를 지켜야 한다.

`roomOptions` 비트:

| 비트 | 뜻 |
|---:|---|
| 0 | 인공지능 평가자. 켠 방에서만 서버가 AI 판정(2304)을 받는다 |
| 1~7 | 예약. 0 이 아니면 서버가 `InvalidPacket` 으로 거부한다 |

> **2026-09-26 추가 (초안, 역할 A 검토 전).** 전에는 "인공지능 평가자" 설정이 방장
> 클라이언트에만 있어서, 서버는 AI 를 끈 방에서도 방장이 보낸 2304 를 받았다. 방장
> 클라이언트를 고치면 AI 를 끈 방에 점수를 넣을 수 있었다. 방을 만들 때 서버가 이 값을
> 받아 두고, 끈 방의 2304 는 버린다(`Room::SubmitAiEvaluation`). 방 생성 뒤에는 바꿀 수
> 없다. 방장이 바뀌어도 이 값은 방에 남는다.

### 1001 `RoomCreateResponse` (S2C)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 8 | `uint64` | `roomIdentifier` |
| 10 | 2 | `uint16` | `creatorEntityIdentifier` |
| 12 | 4 | `uint32` | `roomCode` |

`creatorEntityIdentifier`는 방이 아니라 **생성과 동시에 spawn된 방장 캐릭터의
EntityId**다. 실패 시 `0`으로 채운다.

`roomCode`는 §3.4의 6자리 방 코드다. 방장이 코드를 남에게 알려 줄 수 있도록 생성
응답에 함께 싣는다. 실패 시 `0`으로 채운다.

> 2026-09-09 기록. 이 필드는 양쪽 코드에 이미 있었는데 이 표에만 빠져 있었다
> (`RoomPacket.h`의 `S2CRoomCreateResponsePacket`, `LobbyRoomCodecs.cs`의
> `RoomCreateResponseCodec`). 새 기능이 아니라 **돌고 있던 계약의 기록**이다.

### 1002 `RoomListRequest` (C2S)

payload 없음 (`size = 8`).

### 1003 `RoomListResponse` (S2C)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 2 | `uint16` | `roomCount` |
| 4 | 반복 | — | `roomCount`개의 항목 |

항목 하나(`RoomSummaryPrefix` 18 bytes + 제목):

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `roomIdentifier` |
| 8 | 4 | `uint32` | `roomCode` |
| 12 | 1 | `uint8` | `state` (`RoomState`) |
| 13 | 1 | `uint8` | `playerCount` |
| 14 | 1 | `uint8` | `maximumPlayers` |
| 15 | 1 | `uint8` | `maxDay` (게임 라운드 수) |
| 16 | 1 | `uint8` | `isPrivateRoom` |
| 17 | 1 | `uint8` | `roomTitleByteLength` |
| 18 | 가변 | UTF-8 | `roomTitle` |
| — | 1 | `uint8` | `hostNicknameByteLength` |
| — | 가변 | UTF-8 | `hostNicknameUtf8` |

비밀번호 원문과 참가자 상세는 목록에 포함하지 않는다.

한 항목의 최대 크기는 `18 + 60 + 1 + 60 = 139`바이트이고, 목록 응답의 고정부가
12바이트이므로 단일 패킷에 담을 수 있는 방은 **최대 471개**다.

> 2026-09-09 기록. `hostNickname` 두 필드는 양쪽 코드에 이미 있었는데 이 표에만 빠져
> 있었다 (`RoomHandler.cpp`의 목록 직렬화, `LobbyRoomCodecs.cs`의
> `RoomListResponseCodec`). 새 기능이 아니라 **돌고 있던 계약의 기록**이다.
> 종전에 적혀 있던 "최대 885개"는 닉네임 두 필드를 빼고 센 값이라 함께 고쳤다.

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
| 21 | 1 | `uint8` | `maxDay` (게임 라운드 수) |
| 22 | 1 | `uint8` | `isPrivateRoom` |
| 23 | 1 | `uint8` | `roomTitleByteLength` |

성공일 때만 이어지는 가변부:

1. `roomTitleByteLength` bytes의 `roomTitle`
2. `playerCount`개의 참가자 항목 (`PlayerSummaryPrefix` 16 bytes + 닉네임)

참가자 항목:

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `playerIdentifier` |
| 8 | 2 | `uint16` | `entityIdentifier` |
| 10 | 1 | `uint8` | `isReady` (0/1) |
| 11 | 4 | `uint32` | `skinIdentifier` |
| 15 | 1 | `uint8` | `nicknameByteLength` |
| 16 | 가변 | UTF-8 | `nickname` |

> 2026-09-09 기록. `entityIdentifier`는 양쪽 코드에 이미 있었는데 이 표에만 빠져
> 있었고, 그래서 뒤 offset이 전부 2씩 밀려 있었다 (`RoomPacket.h`의
> `PlayerSummaryPrefix`는 `static_assert(... == 16)`, `LobbyRoomCodecs.cs`의
> `RoomJoinResponseCodec`도 `ReadUInt16()`을 같은 자리에서 읽는다).
> 새 기능이 아니라 **돌고 있던 계약의 기록**이다.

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

### 1024 `RoomFindByCodeRequest` (C2S)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 4 | `uint32` | `roomCode` |

6자리 방 코드(100000~999999)로 방을 찾는다. **찾기만 하고 입장은 하지 않는다** —
입장은 돌려받은 `roomIdentifier`로 1005 `RoomJoinRequest`를 따로 보낸다.

방 코드는 방이 살아 있는 동안만 유일하고 방이 사라지면 회수된다. **영구 식별자가
아니다** — 영구 식별자는 `roomIdentifier`뿐이다.

### 1025 `RoomFindByCodeResponse` (S2C)

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 8 | `uint64` | `roomIdentifier` |

코드에 해당하는 방이 없으면 `result = RoomNotFound(10)`이고 `roomIdentifier`는
`InvalidRoomId`다. 방 목록(1001)을 거르는 것과 달리 **서버가 살아 있는 방 전체에서**
찾으므로, 목록에 실려 오지 않은 방도 찾힌다.

> 2026-09-14 기록. 서버 구현(`RoomHandler::HandleRoomFindByCodeRequest`,
> `RoomManager::FindRoomByCode`)이 먼저 들어오고 이 표가 빠져 있었다. 클라이언트 코덱을
> 붙이면서 함께 적는다. 서버 C++ 구조체의 `static_assert`는 8 / 14 바이트이고, 이는
> 4바이트 헤더(`TCPPacketHeader` = `size`+`packetId`)에 위 표의 payload 4 / 10 바이트를
> 더한 값이다. 양쪽이 일치한다.

### 3003 `UpdateCharacterStateRequest` (폐기된 legacy fixture)

과거에는 로컬 캐릭터 좌표를 약 30Hz로 보냈다. 현재 기본 registry와 C++ UDP dispatch에서
제거됐으며 아래 표는 저장된 캡처/codec 회귀 테스트를 읽기 위한 참고 자료다.
좌표계는 Unity 왼손 y-up, 단위는 미터, `yaw`는 도(degree)다.

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `entityIdentifier` |
| 2 | 4 | `uint32` | `clientTick` |
| 6 | 12 | `float32`×3 | `positionX`, `positionY`, `positionZ` |
| 18 | 4 | `float32` | `yaw` |
| 22 | 12 | `float32`×3 | `velocityX`, `velocityY`, `velocityZ` |
| 34 | 2 | `uint16` | `flags` (`CharacterStateFlags`) |
| 36 | 1 | `uint8` | `actionState` |
| 37 | 2 | `uint16` | `actionSequence` |
| 39 | 4 | `uint32` | `actionStartTick` |

**본문 43 bytes 고정.** `float32`는 IEEE-754 little-endian이다.
**NaN·무한대는 거부한다** — 한 번 들어오면 보간이 오염돼 캐릭터가 영영 복구되지 않는다.

### 3004 `RoomCharacterSnapshotNotification` (폐기된 legacy fixture)

방 안 모든 캐릭터의 상태를 약 30Hz로 뿌린다. **자기 자신도 포함한다**(클라이언트가 걸러낸다).

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 4 | `uint32` | `serverTick` |
| 4 | 1 | `uint8` | `entityCount` |
| 5 | 39×N | record | 아래 |

record (39 bytes) — 3003에서 `clientTick`만 뺀 것과 같다.

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `entityIdentifier` |
| 2 | 12 | `float32`×3 | `position` |
| 14 | 4 | `float32` | `yaw` |
| 18 | 12 | `float32`×3 | `velocity` |
| 30 | 2 | `uint16` | `flags` |
| 32 | 1 | `uint8` | `actionState` |
| 33 | 2 | `uint16` | `actionSequence` |
| 35 | 4 | `uint32` | `actionStartTick` |

`entityCount`와 실제 길이가 다르면 datagram 전체를 버린다. 정원 4명이면 8+5+156 = **169 bytes**로,
권장 datagram 한도 1200에 넉넉히 들어간다.

### 2700 `CharacterInteractionRequest` (C2S)

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 1 | `uint8` | `targetKind` |
| 1 | 8 | `uint64` | `targetIdentifier` |
| 9 | 1 | `uint8` | `action` |

### 2701 `CharacterInteractionResponse` (S2C)

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 1 | `uint8` | `action` |

### 2702 `CharacterInteractionNotification` (S2C Broad)

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `actorEntityIdentifier` |
| 2 | 1 | `uint8` | `targetKind` |
| 3 | 8 | `uint64` | `targetIdentifier` |
| 11 | 1 | `uint8` | `action` |

---

### 그리기 (2100~2105) — 권위 규칙

**서버가 권위다.** 예전 초안은 이 번호대를 Unity 호스트가 커밋하는 캔버스 명령
(C2H/H2C, 편집 리스와 리비전)으로 적었으나, 서버가 C2S 중계로 구현해 병합했고
클라이언트를 그쪽에 맞췄다. 지금 유효한 것은 아래다.

- 허가는 서버의 `Room::CanDraw(그린 사람, 대상)`이 낸다. 편집 리스는 **없다.**
- 순서는 서버가 중계한 순서가 진실이다. 리비전 번호는 **없다.**
- **응답 패킷이 없다.** 요청과 응답을 짝지을 일이 없고, 실패는 조용히 버려진다.
- 서버는 중계에서 **그린 사람을 제외한다.** 보낸 쪽은 자기 붓질을 돌려받지 않으므로
  로컬 미리보기가 그대로 확정본이 된다.
- 그림은 **주인의 PlayerId**로 지목한다(`TargetPlayerIdentifier`). 캔버스 번호가 아니다.

좌표는 정규화 `uint16` 두 개다(0~65535가 UV 0~1에 대응). 색은 `RGBA8888`
(`0xRRGGBBAA`)로 **풀어서** 보낸다 — 팔레트 인덱스 자리가 없다.

> **와이어에 없는 것.** 브러시 종류와 스프레이 시드를 담을 자리가 없다. 그래서 남의
> 화면에서 스프레이는 같은 색·같은 굵기의 실선으로 보인다. `StrokeFlags`의 남는 6비트도
> 서버가 `Begin|End` 밖의 값을 거부하므로 빌려 쓸 수 없다. 고치려면 프리픽스에 필드를
> 늘려야 한다. 지우개는 별도 필드 없이 **캔버스 바탕색 붓질**로 보낸다.

### 2100 `C2SDrawStrokeChunkRequest` (C2S)

프리픽스 28바이트(헤더 제외) + `DrawPoint` × `pointCount`.

| offset | size | 형 | 이름 | 설명 |
|---:|---:|---|---|---|
| 0 | 8 | `uint64` | `targetPlayerIdentifier` | 그림 주인. 0이면 거부 |
| 8 | 8 | `uint64` | `strokeIdentifier` | 붓질 번호. 0이면 거부 |
| 16 | 4 | `uint32` | `chunkSequence` | 같은 붓질 안에서 0부터 1씩 |
| 20 | 1 | `uint8` | `flags` | 1 = Begin, 2 = End. 그 밖의 비트는 거부 |
| 21 | 4 | `uint32` | `color` | `0xRRGGBBAA` |
| 25 | 2 | `uint16` | `brushSize` | UV 굵기 / 65535. 0이면 거부 |
| 27 | 1 | `uint8` | `pointCount` | 1~64. 벗어나면 거부 |

`DrawPoint`는 4바이트다 — `uint16 x`, `uint16 y`.

### 2101 `S2CDrawStrokeChunkNotification` (Broad)

프리픽스 36바이트 + `DrawPoint` × `pointCount`. 2100 앞에 `uint64
drawerPlayerIdentifier`(붓질을 한 사람)가 붙고 나머지는 같다.

### 2102 `C2SDrawClearRequest` (C2S) / 2103 `S2CDrawClearNotification` (Broad)

| | 본문 |
|---|---|
| 2102 | `uint64 targetPlayerIdentifier` (8바이트) |
| 2103 | `uint64 clearPlayerIdentifier` + `uint64 targetPlayerIdentifier` (16바이트) |

### 2104 `C2SDrawUndoRequest` (C2S) / 2105 `S2CDrawUndoNotification` (Broad)

되돌릴 붓질을 **클라이언트가 지목하지 않는다.** 서버가 자기 장부에서 고르고 그 번호를
2105로 알린다 — 아직 도착하지 않은 붓질을 지목해 엇갈릴 일이 없다.

| | 본문 |
|---|---|
| 2104 | `uint64 targetPlayerIdentifier` (8바이트) |
| 2105 | `uint64 undoPlayerIdentifier` + `uint64 targetPlayerIdentifier` + `uint64 strokeIdentifier` (24바이트) |

### 공용 오브젝트 (2404~2407) — 권위 규칙

**서버가 소유권을 정한다.** 클라이언트는 요청만 하고, 자기 요청이라도 2406/2407을 받기
전에는 화면을 바꾸지 않는다. 두 사람이 같은 순간에 같은 물건을 집으면 **먼저 도착한 쪽만**
성공하고, 진 쪽은 2405로 거절을 받는다.

2405은 **승인/거절만 알린다.** 상태 변화는 오직 2406/2407으로만 온다 — 요청한 본인에게도
마찬가지다. 이렇게 해야 "내가 한 것"과 "남이 한 것"이 같은 경로로 들어와 분기가 하나가 된다.

서버가 지켜야 할 판정은 다음과 같다.

| 명령 | 성공 조건 | 실패 시 `result` |
|---|---|---|
| `PickUp` | 아무도 안 들고 있다 | `InvalidState`(13) |
| `Drop` | 내가 들고 있다 | `InvalidState`(13) |
| `Place` | 내가 들고 있다 + 자리가 유효하다 | `InvalidState`(13) |

- 모르는 `entityIdentifier` → `InvalidPacket`(1)
- 남의 물건을 집는 것은 **허용된다**(훔치기가 게임 규칙이다). 이때 `Stolen` 비트를 세운다
- 소지자가 방을 나가면 서버가 `Drop`으로 처리하고 2406를 뿌린다

### 2404 `WorldObjectCommandRequest` (C2S)

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `entityIdentifier` |
| 2 | 1 | `uint8` | `command` |
| 3 | 1 | `uint8` | `locationSlot` |

`locationSlot`은 `Place`일 때만 의미가 있다. 나머지 명령은 **`0xFF`(자리 없음)** 를 보낸다.

### 2405 `WorldObjectCommandResponse` (S2C)

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `result` |
| 2 | 2 | `uint16` | `entityIdentifier` |
| 4 | 1 | `uint8` | `command` |

`entityIdentifier`와 `command`는 **어떤 요청에 대한 답인지 알기 위해 되돌려 준다.**

### 2406 `WorldObjectChangedNotification` (Broad)

record 한 건. 레이아웃은 2407의 record와 같다.

### 2407 `WorldObjectSnapshotNotification` (Broad)

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 1 | `uint8` | `objectCount` |
| 1 | 10×N | record | 아래 |

record (10 bytes)

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 2 | `uint16` | `entityIdentifier` (1000~4999) |
| 2 | 1 | `uint8` | `kind` |
| 3 | 2 | `uint16` | `ownerEntityIdentifier` (0 = 없음) |
| 5 | 2 | `uint16` | `holderEntityIdentifier` (0 = 아무도 안 듦) |
| 7 | 1 | `uint8` | `locationSlot` (`0xFF` = 놓여 있지 않음) |
| 8 | 2 | `uint16` | `flags` (`WorldObjectFlags`) |

**언제 보내나** — 2407은 게임 시작 직후와 재동기화가 필요할 때 전체를 보낸다.
그 뒤 변화는 2406로 한 건씩 보낸다. 클라이언트는 2407을 받으면 목록을 통째로 갈아 끼운다.

**위치가 없는 이유** — 들고 있으면 소지자를 따라가고, 놓여 있으면 `locationSlot`이 어느
자리인지 말해 준다. 그림은 이 둘로 충분해서 좌표를 따로 싣지 않는다.
**자유롭게 돌아다니는 오브젝트는 이 계약으로 표현할 수 없다**(7-8).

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

### 6.1.1 `HeartbeatRequest` (id 902, payload 없음)

```
04 00 86 03

04 00        size = 4
86 03        packetId = 902 (HeartbeatRequest)
```

### 6.1.2 `HeartbeatResponse` (id 903, payload 없음)

```
04 00 87 03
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

### 6.4 `RoomCreateRequest` — id 1000, seq 3, 4인/3라운드/비공개/"테스트 방"/"abc123"

```
21 00 E8 03 03 00 00 00 04 03 01 0D 06 00 ED 85 8C EC 8A A4 ED 8A B8 20 EB B0 A9
61 62 63 31 32 33

04                       maximumPlayers = 4
03                       maxDay = 3
01                       isPrivateRoom = true
0D                       roomTitleByteLength = 13
06                       passwordByteLength = 6
00                       roomOptions = 0 (인공지능 평가자 꺼짐)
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

## 6A. 인게임 패킷 golden byte

**실제 클라이언트 코덱을 실행해 생성**했고 같은 코덱으로 왕복 디코딩까지 확인했다.
프레이밍은 실제 규칙을 따른다 — **TCP는 `size(2) + packetId(2)`, UDP는 `size(2) + packetId(2) + sequence(4)`.**
`size`는 헤더를 포함한 **전체 길이**다.

### 3003 `UpdateCharacterStateRequest` — entity 2, tick 1000, pos(1,0,-2), yaw 90, vel(3,0,0), Grounded|Sprinting, None, seq 7
payload 43 bytes / 전체 51 bytes
```
33 00 BB 0B 07 00 00 00 02 00 E8 03 00 00 00 00 80 3F 00 00 00 00 00 00 00 C0
00 00 B4 42 00 00 40 40 00 00 00 00 00 00 00 00 03 00 00 00 00 00 00 00 00
```

### 3004 `RoomCharacterSnapshotNotification` — serverTick 1000, 2명(entity 1·2)
payload 83 bytes / 전체 91 bytes
```
5B 00 BC 0B 00 00 00 00 E8 03 00 00 02 01 00 00 00 00 00 00 00 00 00 00 00 00
00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 01 00 00 00 00 00 00 00 00
02 00 00 00 80 3F 00 00 00 00 00 00 00 C0 00 00 B4 42 00 00 40 40 00 00 00 00
00 00 00 00 03 00 00 00 00 00 00 00 00
```

### 2700 `CharacterInteractionRequest` — Player 42에게 Emote
payload 10 bytes / 전체 14 bytes
```
0E 00 8C 0A 00 2A 00 00 00 00 00 00 00 02
```

### 2701 `CharacterInteractionResponse` — Success, Emote
payload 3 bytes / 전체 7 bytes
```
07 00 8D 0A 00 00 02
```

### 2702 `CharacterInteractionNotification` — entity 2가 Player 42에게 Emote
payload 12 bytes / 전체 16 bytes
```
10 00 8E 0A 02 00 00 2A 00 00 00 00 00 00 00 02
```

### 2404 `WorldObjectCommandRequest` — 오브젝트 1001 PickUp
payload 4 bytes / 전체 8 bytes
```
08 00 80 0C E9 03 01 FF
```

### 2404 `WorldObjectCommandRequest` — 오브젝트 1001을 자리 1에 Place
payload 4 bytes / 전체 8 bytes
```
08 00 80 0C E9 03 03 01
```

### 2405 `WorldObjectCommandResponse` — Success, 1001, PickUp
payload 5 bytes / 전체 9 bytes
```
09 00 81 0C 00 00 E9 03 01
```

### 2405 `WorldObjectCommandResponse` — InvalidState(13), 1001, PickUp
payload 5 bytes / 전체 9 bytes
```
09 00 81 0C 0D 00 E9 03 01
```

### 2406 `WorldObjectChangedNotification` — 1001(Painting), 주인 1, 소지자 2, 자리 없음, Stolen
payload 10 bytes / 전체 14 bytes
```
0E 00 82 0C E9 03 01 01 00 02 00 FF 01 00
```

### 2407 `WorldObjectSnapshotNotification` — 2개(1001은 주인1·자리0, 1002는 주인2·소지자2)
payload 21 bytes / 전체 25 bytes
```
19 00 83 0C 02 E9 03 01 01 00 00 00 00 00 00 EA 03 01 02 00 02 00 FF 00 00
```

---

## 7. 아직 합의되지 않은 항목

| # | 항목 | 현재 제안 |
|---:|---|---|
| 1 | 헤더 4 → 8 bytes | **결론: 채택 안 함.** TCP 4 / UDP 8로 양쪽 구현이 일치한다(4절 머리말의 `static_assert`). 남은 일은 6.1~6.12 벡터 재생성 |
| 2 | 인게임 패킷 범위 | **이동·시계 relay 구현됨**: 클라/서버 `2000~2003`, 시계 `2505~2508`, 제어 `2500~2504`, 상호작용 `2700~2702`. 3003/3004 실행 경로는 제거. WorldCommand `2707~2712` 서버 relay는 남음 |
| 3 | heartbeat 주기·timeout | **구현됨: 서버 주도 5초 / 15초 (§1.6).** `HeartbeatRequest`(902)/`HeartbeatResponse`(903) |
| 4 | 재접속·방 재입장 정책 | 미정 |
| 5 | TLS 적용 시점 | 미정 |
| 6 | 닉네임 중복 허용 여부 | 미정 (현재 `InvalidNickname`만 정의됨) |
| 7 | 브로드캐스트 순서·중복 보장 | 미정 |
| 8 | 움직이는 오브젝트의 위치 | **미정.** 고양이·고래는 스스로 돌아다니는데 집을 수도 있다. 지금 2407 record에는 좌표가 없어 표현 불가 — 좌표 필드를 넣거나 UDP 상태 스트림을 따로 두어야 한다 |
| 9 | 페이즈(낮/밤) 전환 동기화 | **미정. 패킷이 없다.** 지금은 각 클라이언트가 자기 시계로 페이즈를 넘겨, 한 명은 낮인데 다른 한 명은 밤일 수 있다 |
| 10 | 캔버스 이미지 전송 | **미정. 패킷이 없다.** 2404번대는 그림의 *소유·위치*만 나른다. 남이 그린 **그림 자체**를 보여주려면 별도 수단이 필요하다(획 목록 / 압축 이미지) |
| 11 | 들고 있는 아이템 표시 | **미정.** 남이 무기를 든 것이 화면에 보이지 않는다. 2404번대를 무기까지 넓히면 풀린다(항목 8과 함께) |

## 8. 새 패킷 추가 절차

1. 이 문서에 패킷 표를 먼저 추가하고 서버 담당자와 합의한다.
2. `Core/IDs` — `PacketId`에 번호 추가 (`PacketModels.cs`)
3. `Payloads/LobbyRoomMessages.cs` — DTO 작성
4. `Payloads/LobbyRoomCodecs.cs` — Encode/Decode 작성
5. `Protocol/MessageSerialization.cs` — `MessageRegistry.CreateDefault()`에 등록
6. `Tests/Editor/PacketGoldenTests.cs` — golden byte 테스트 추가
7. Feature Service API 추가 (UI는 패킷을 몰라야 한다)
8. 이 문서 §6에 생성된 바이트를 붙여 서버에 전달

---

## 9. 호스트 권위 경로 (통신 설계 표준안 v3)

> 2026-09-07 갱신 · 클라이언트/서버 `2000~2003` wire 및 relay 구현
>
> 원본은 `통신 설계 표준안/protocol_manifest.json`(schemaVersion 1, protocolVersion 3)이다.
> 이 절은 그 offset 표를 기준으로 한다. 패킷 ID는 현재 2000~2999 InGame 분류에 맞췄고,
> **payload는 1바이트도 바꾸지 않았다.**

### 9.1 무엇이 달라지는가

폐기된 3003/3004는 **클라이언트가 자기 좌표를 올리고** 서버가 그대로 중계했다. 현재는
**클라이언트가 입력만 올리고** Unity 호스트가 물리를 확정하는 아래 경로만 활성화한다.

```text
일반 클라  --2000 입력-->  C++ 중계  --2001-->  Unity 호스트
Unity 호스트  --2002 스냅샷-->  C++ 중계  --2003-->  일반 클라
```

C++ 서버는 최종 물리 좌표를 계산하지 않는다. 세션·권한·중계·확정 이벤트 캐시를 담당한다.

**두 경로를 동시에 활성화하지 않는다.** 기본 registry, 인게임 엔트리 포인트, C++ UDP
dispatch에서 3003/3004를 제거했으며 `AuthorityContextNotification`(2502) 이전에는 2000도 보내지 않는다.

### 9.2 번호 배치

| 범위 | 역할 |
|---|---|
| 2000~2003 | Player State 입력/스냅샷 |
| 2500~2504 | Host capability·권위 구성·준비·멤버십 |
| 2505~2508 | Host 시계 동기(UDP) |
| 2600~2605 | LifeCycle 시작·종료·게임 단계·준비 |
| 2700~2712 | Common 상호작용·상태 효과·월드 명령/트랜잭션 |

Unity 클라이언트는 일반 참가자와 호스트 역할을 같은 실행 파일에서 맡으므로 2000~2003를
모두 등록한다. `HostAuthorityWorldBridge`는 호스트일 때만 2001를 물리에 넣고 2002을 송신한다.
C++ 서버는 2000의 actor를 세션/Room EntityId로 검증하고 2001를 호스트에게만 전달하며,
2002은 현재 호스트와 epoch를 검증한 뒤 2003로 방 전체에 배포한다.

### 9.3 공통 구조

모든 호스트 권위 패킷의 payload는 `WorldContext` 12바이트로 시작한다.

| Offset | Size | Type | Field | 설명 |
|---:|---:|---|---|---|
| 0 | 4 | `uint32` | `roomId` | 현재 방 ID |
| 4 | 4 | `uint32` | `worldEpoch` | 매치/월드 incarnation. 새 월드에서 변경 |
| 8 | 4 | `uint32` | `authorityEpoch` | 권위 임대 세대. 이전 호스트 패킷 fencing |

수신 측은 **상태를 바꾸기 전에 세 값을 모두 대조한다.** 하나라도 다르면 버린다. 이 검사가
없으면 이전 매치의 늦은 datagram이 새 매치의 상태를 덮어쓴다.

**EntityId는 이 경로에서 `uint32`다.** 기존 3003/3004의 `uint16`과 다른 번호 공간이며 섞지
않는다. 호스트가 동적으로 발급하는 구간의 시작은 2502의 `dynamicEntityBase`(초기 제안 1024)다.

### 9.4 2000 `PlayerInputBatchRequest` (C2S, UDP)

payload = 고정부 17바이트 + `InputCommand` × `commandCount`.

| Offset | Size | Type | Field | 설명 |
|---:|---:|---|---|---|
| 0 | 12 | | `world` | §9.3 |
| 12 | 4 | `uint32` | `actorEntityId` | C→R은 소유자 확인, R→H는 서버가 확정 |
| 16 | 1 | `uint8` | `commandCount` | **1~8**. 벗어나면 프로토콜 위반 |

`InputCommand` (36 bytes, `commandCount`개 반복):

| Offset | Size | Type | Field | 설명 |
|---:|---:|---|---|---|
| 0 | 4 | `uint32` | `inputTick` | 이 입력을 적용할 **목표** tick |
| 4 | 1 | `int8` | `moveX` | 월드 X, -127~127. 카메라 기준 입력은 송신 전 변환 |
| 5 | 1 | `int8` | `moveZ` | 월드 Z, -127~127 |
| 6 | 2 | `uint16` | `aimYaw` | 0~65535가 한 바퀴. `degrees = raw*360/65536` |
| 8 | 2 | `int16` | `aimPitch` | 도×100, -9000~9000 |
| 10 | 2 | `uint16` | `heldButtons` | bit0 `Sprint`, bit1 `InteractHold`, bit2 `Aiming` |
| 12 | 2 | `uint16` | `pressedButtons` | bit0 `Jump`, bit1 `Fire` — 그 tick의 **edge** |
| 14 | 4 | `uint32` | `shotId` | Fire edge일 때 actor별 단조 증가, 그 외 **0** |
| 18 | 4 | `uint32` | `viewTick` | 발사 순간 원격 대상 표시 시간축(현재는 진단값) |
| 22 | 4 | `uint32` | `equippedObjectEntityId` | 이 입력을 낼 때 들고 있던 오브젝트. 0이면 맨손 |
| 26 | 4 | `uint32` | `equipmentRevision` | 위 오브젝트의 revision fence |
| 30 | 2 | `int16` | `viewOriginX` | 시선 원점의 캐릭터 기준 오프셋 X (**cm**) |
| 32 | 2 | `int16` | `viewOriginY` | 시선 원점의 캐릭터 기준 오프셋 Y (**cm**) |
| 34 | 2 | `int16` | `viewOriginZ` | 시선 원점의 캐릭터 기준 오프셋 Z (**cm**) |

`Aiming`(bit2)은 **조준 중**이라는 표시다. 이 비트가 서 있는 tick에서 호스트는 캐릭터가
이동 방향이 아니라 `aimYaw` 방향을 보도록 확정한다. 비트가 없으면 이동 방향을 본다.

`viewOrigin`은 **조준선이 나가는 원점**이 캐릭터 위치에서 얼마나 떨어져 있는지다. 단위는
cm이고 월드 축 기준이며, 캐릭터 `position`에 더하면 그 tick의 카메라 위치가 된다.

이 값이 필요한 이유: `aimYaw`/`aimPitch`는 시선의 **방향**만 준다. 원점이 없으면 호스트는
캐릭터 눈높이를 원점으로 가정할 수밖에 없는데, 견착(3인칭 조준) 카메라는 어깨 너머로
0.55m 비껴 있어서 두 시선이 **평행**해진다. 평행선은 만나지 않으므로 탄착이 거리와
무관하게 조준선에서 일정하게 빗나간다. 1인칭에서는 두 원점이 거의 같아 오차가 드러나지
않는다. 카메라 배치는 클라이언트마다 다를 수 있으므로 상수로 박지 않고 실측값을 싣는다.

이 비트가 필요한 이유: 조준 여부는 각 클라이언트의 **로컬 카메라 상태**라 호스트가 알 수
없다. `aimYaw`는 조준 여부와 무관하게 늘 실려 오므로, 각도만으로는 "지금 저 각도를 봐야
하는가"를 구분할 수 없다. 1인칭은 화면 중앙이 곧 조준선이므로 항상 이 비트를 세운다.

**클라이언트가 지키는 규칙**

- **같은 tick의 명령 내용은 불변이다.** 재전송할 때 다시 만들지 않는다.
- 확정되지 않은 명령을 **다시 싣는다.** 호스트는 tick당 한 명령만 처리하므로 중복이 추가
  이동을 만들지 않는다.
- history는 **송신 직후가 아니라** 2003의 `lastResolvedInputTick` 이후에 지운다.
- `moveX`/`moveZ`가 -128을 쓰지 않는 것은 대칭성 때문이다. -128까지 쓰면 왼쪽이 오른쪽보다
  1/127만큼 빨라진다.

**서버가 지켜야 할 것**

- `actorEntityId`를 Session에서 재확정한다(클라이언트 값을 믿지 않는다).
- 오래된 packet `sequence`만 보고 batch 전체를 버리지 않는다. 오래된 datagram도 아직 필요한
  `inputTick`을 담을 수 있다.

### 9.5 2003 `WorldSnapshotNotification` (S2C, UDP)

payload = 고정부 28바이트 + `CharacterStateRecord` × `characterCount` + `BodyStateRecord` × `bodyCount`.

| Offset | Size | Type | Field | 설명 |
|---:|---:|---|---|---|
| 0 | 12 | | `world` | §9.3 |
| 12 | 4 | `uint32` | `snapshotId` | 같은 capture의 부분들을 묶는 ID |
| 16 | 4 | `uint32` | `hostTick` | 완료된 고정 simulation tick. **서버 relay tick이 아니다** |
| 20 | 4 | `uint32` | `eventWatermark` | 이 상태의 전제가 되는 마지막 트랜잭션 순번 |
| 24 | 1 | `uint8` | `partIndex` | 0-based |
| 25 | 1 | `uint8` | `partCount` | 1~32 |
| 26 | 1 | `uint8` | `characterCount` | 이 부분의 캐릭터 수 |
| 27 | 1 | `uint8` | `bodyCount` | 이 부분의 동적 물체 수 |

`CharacterStateRecord` (91 bytes):

| Offset | Size | Type | Field | 설명 |
|---:|---:|---|---|---|
| 0 | 4 | `uint32` | `entityId` | |
| 4 | 4 | `uint32` | `stateRevision` | 운반/기절/순간이동 등 구조적 상태 revision |
| 8 | 4 | `uint32` | `lastResolvedInputTick` | **수신 ACK가 아니다.** 그 tick까지 호스트가 결론을 냈다는 뜻 |
| 12 | 12 | `Vec3` | `position` | 이 hostTick 종료 시 물리 좌표 |
| 24 | 4 | `float` | `yaw` | 도 |
| 28 | 12 | `Vec3` | `motorVelocity` | 조작·중력 성분 |
| 40 | 12 | `Vec3` | `externalVelocity` | 넉백 등 외력. **총 속도 = motor + external** |
| 52 | 2 | `uint16` | `flags` | bit0 `Grounded`, 1 `Sprinting`, 2 `Jumping`, 3 `Falling`, 4 `Stunned`, 5 `Carrying`, 6 `Teleport` |
| 54 | 1 | `uint8` | `movementMode` | 0 normal / 1 stunned / 2 vehicle / 3 spectator |
| 55 | 2 | `uint16` | `moveSpeedRateBp` | 10000 = 100% |
| 57 | 4 | `uint32` | `stunUntilTick` | 없으면 0 |
| 61 | 4 | `uint32` | `nextJumpTick` | |
| 65 | 4 | `uint32` | `jumpBufferUntilTick` | 미사용이면 0 |
| 69 | 4 | `uint32` | `coyoteUntilTick` | 미사용이면 0 |
| 73 | 2 | `uint16` | `actionId` | 게임 논리 action. Animator clip hash가 **아니다** |
| 75 | 4 | `uint32` | `actionSequence` | |
| 79 | 4 | `uint32` | `actionStartTick` | |
| 83 | 4 | `uint32` | `lastEffectId` | 이 상태에 **이미 반영된** 마지막 motion effect |
| 87 | 4 | `uint32` | `carriedPaintingEntityId` | 없으면 0 |

> **구조체가 pack(1)이라 정렬 패딩이 없다.** offset 54의 `uint8` 바로 뒤 55에 `uint16`이 온다.
> C/C++에서 `#pragma pack(push, 1)` 없이 선언하면 이 자리에서 1바이트가 벌어져 이후 모든
> 필드가 밀린다.

`BodyStateRecord` (62 bytes): `entityId`(4) · `stateRevision`(4) · `position`(Vec3 12) ·
`rotation`(Quat 16) · `linearVelocity`(Vec3 12) · `angularVelocity`(Vec3 12) ·
`flags`(uint16, bit0 `Sleeping`, 1 `Kinematic`, 2 `Teleport`).

**클라이언트가 지키는 규칙**

- **최신성은 Entity별 `hostTick`으로 판단한다.** 부분 스냅샷 하나만 받아도 그 안의 Entity는
  갱신할 수 있으므로, 패킷 단위로 판단하면 이번 부분에만 들어 있던 Entity가 영영 갱신되지
  않는다. (기존 3004는 방 전체를 한 덩어리로 판단한다 — 결정적으로 다른 지점이다.)
- 부분 재조립을 강제하지 않는다.
- **모르는 EntityId를 UDP만으로 Spawn하지 않는다.** 등장의 근거는 2710의 `Spawn`이다.

### 9.6 2505~2508 호스트 시계 (UDP)

클라이언트는 호스트의 tick을 직접 볼 수 없다. 입력에 적을 목표 tick을 알기 위해 왕복을
측정한다. **최대 1Hz.**

```text
게스트 2505 → relay 2506 → 현재 권위 호스트 2507 → relay 2508 → 요청 게스트
```

서버는 2505의 endpoint·actor·room·epoch를 현재 TCP 세션과 대조하고 현재 권위 호스트의
UDP endpoint에만 2506로 전달한다. 호스트는 자신의 단조 시계와 완료된 물리 tick을 채워
2507으로 돌려준다. 서버는 발신자가 현재 권위 호스트인지 다시 검사하고 요청 actor가 속한
endpoint에만 2508를 전달한다. 2506/2507은 relay 내부 hop이지만 payload 배치는 각각
2505/2508와 동일하다.

2505 payload (28 bytes): `world`(12) · `probeId`(uint32) · `actorEntityId`(uint32) ·
`clientSendUs`(uint64, 클라이언트 **단조** 시계 t0).

2506 payload (28 bytes): 2505과 동일.

2507 payload (56 bytes): 2508와 동일.

2508 payload (56 bytes): `world`(12) · `probeId`(4) · `actorEntityId`(4) · `clientSendUs`(8) ·
`hostReceiveUs`(8, t1) · `hostSendUs`(8, t2) · `hostTick`(4) · `hostTickEndUs`(8).

```text
왕복 = (t3 - t0) - (t2 - t1)          // 호스트가 들고 있던 시간을 뺀다
목표 입력 tick = 추정 tick + ceil(왕복/2 × simulationHz) + 여유 2틱
```

벽시계가 아니라 **단조** 시계를 쓴다. NTP 보정 순간 벽시계가 앞뒤로 튀고, 그 튐이 그대로
tick 추정에 들어가면 캐릭터가 순간이동한다. 원점은 양쪽이 맞출 필요가 없다 — 차이만 쓴다.

짝이 맞지 않는(`probeId`가 다른) 응답은 버린다. 늦게 도착한 이전 probe의 답으로 시계를
흔들면 tick 추정이 앞뒤로 요동친다.

게스트 입력은 가장 최근 2003의 `lastResolvedInputTick`보다 최대 12틱까지만 앞서 기록한다.
시계 응답이 잠시 유실되거나 호스트 프레임이 밀려도 미래 입력이 256칸 호스트 버퍼를
채워 이후 입력 전체가 거절되는 상태를 막는 별도 안전장치다.

### 9.7 2500~2504 Host 제어 (TCP)

**2500 `ProtocolCapabilityRequest`** (payload 12 bytes / 전체 20 bytes):
`protocolVersion`(uint16) · `schemaVersion`(uint16) · `schemaHash`(uint64).

**2501 `ProtocolCapabilityResponse`** (payload 14 bytes / 전체 22 bytes):
`result`(uint16) · `protocolVersion`(uint16) · `schemaVersion`(uint16) · `schemaHash`(uint64).
정확히 일치해야 호스트 권위 경로를 계속 진행한다.

**2502 `AuthorityContextNotification`** (payload 39 bytes) — 이동 계층이 동작하기 위한 최소
전제다. 이걸 받기 전에는 입력을 보낼 수 없다.

`world`(12) · `hostPlayerId`(uint32) · `selfEntityId`(uint32) · `simulationHz`(uint16, 제안 60) ·
`inputSendHz`(uint16, 제안 30) · `snapshotHz`(uint16, 제안 30) · `dynamicEntityBase`(uint32, 제안 1024) ·
`contentHash`(uint64) · `maxPlayers`(uint8, 기획 4).

> `hostPlayerId`는 **물리 권위**를 가진 플레이어다. 로비 방장(`HostChangedNotification` 1021)과
> 역할이 다르며 같은 사람이 아닐 수 있다.
>
> Hz가 0이면 클라이언트가 `InvalidPacket`으로 거부한다. 1/Hz를 계산하는 모든 코드가 0으로
> 나누기 때문이다.

**2503 `SimulationReadyRequest`** (20 bytes): `world`(12) · `contentHash`(uint64).

**2504 `MembershipChangeNotification`**은 중계 서버가 권위 호스트에게 참가자 변경을
알리는 예약 계약이다. 현재 클라이언트에는 ID만 있으며 payload codec과 런타임 구독은 미구현이다.

기획 기준으로 **호스트 이탈은 게임 세션 종료**다. 로비 방장 이전과 물리 호스트 migration은
다른 것이며, migration은 현재 범위 밖이다.

### 9.8 LifeCycle (TCP)

`2600~2601`은 권위 월드의 시작·종료를, `2602~2605`는 그 월드 안의 게임 단계
(`Loading → BaselineReady → Countdown → Playing → Result → Teardown`)를 제어한다.

- `2600 SimulationStartedNotification`: payload 20 bytes.
  `world`(12) · `startHostTick`(4) · `randomSeed`(4).
- `2601 SimulationEndedNotification`: payload 14 bytes.
  `world`(12) · `reason`(uint16 — 1 host left, 2 host stalled, 3 protocol failure, 4 normal end).

- `2602 HostGameLifecycleRequest` / `2603 GameLifecycleNotification`: payload 25 bytes,
  전체 29 bytes. `world`(12) · `lifecycleRevision`(4) · `phase`(1) ·
  `effectiveTick`(4) · `randomSeed`(4).
- `2604 GameLifecycleReadyRequest`: payload 21 bytes, 전체 25 bytes.
  `world`(12) · `lifecycleRevision`(4) · `baselineRevision`(4) · `ready`(1).
- `2605 GameLifecycleReadyNotification`: payload 23 bytes, 전체 27 bytes.
  `world`(12) · `actorEntityId`(uint16) · `lifecycleRevision`(4) ·
  `baselineRevision`(4) · `ready`(1).

`2600~2601`은 Host 제어용 8-byte TCP 헤더를, `2602~2605`는 서버의 기존 4-byte TCP
헤더를 사용한다. `lifecycleRevision`은 uint32 serial 비교로 단조 증가하며 같은
revision·같은 내용은 멱등 재전송, 같은 revision·다른
내용은 프로토콜 충돌이다. 클라이언트는 현재 `2603`을 현재 `WorldContext`와 대조한 뒤
더 새로운 revision만 반영한다.

### 9.9 2710 `WorldTransactionNotification` (H2C Broad, TCP)

호스트가 확정한 사실들의 묶음이다. **오브젝트 생성/삭제, 상태 효과 적용/해제, 발사와 넉백이
모두 이 하나로 온다.** 종류마다 패킷을 새로 파지 않는 이유는 `ChangeHeader`가 길이를 함께
싣기 때문이다 — 모르는 종류도 정확히 건너뛸 수 있고, 담당자가 종류를 추가할 때 이 패킷을
건드리지 않아도 된다.

payload = 고정부 34바이트 + (`ChangeHeader` 8 + payload) × `changeCount`.

| Offset | Size | Type | Field | 설명 |
|---:|---:|---|---|---|
| 0 | 12 | | `world` | §9.3 |
| 12 | 4 | `uint32` | `eventSequence` | world별 연속 증가. 누락·역순 감지의 근거 |
| 16 | 4 | `uint32` | `hostTick` | 결과가 적용 완료된 tick |
| 20 | 4 | `uint32` | `actorEntityId` | 원 요청자. 자동 결과는 0 |
| 24 | 8 | `uint64` | `requestId` | 원 명령 ID. 자동/Fire 결과는 0 |
| 32 | 2 | `uint16` | `changeCount` | 0도 유효(receipt-only도 순번을 진행시킨다) |

`ChangeHeader` (8 bytes): `changeKind`(uint16) · `payloadBytes`(uint16) · `audienceEntityId`(uint32,
0이면 공개).

`changeKind`: 1 `Spawn`, 2 `Despawn`, 3 `Inventory`, 4 `Painting`, 5 `MotionEffect`, 6 `Shot`,
7 `Door`, 8 `Attempt`, 9 `EditLease`, 10 `Phase`, 11 `ItemOffer`, 12 `StatusEffect`, 13 `Vehicle`,
14 `Projectile`, 15 `QteChallenge`, 16 `ThiefConfirmed`.

이동·공격이 소비하는 본문:

| kind | 크기 | 필드 |
|---|---:|---|
| `Shot` | 49 | `actorEntityId`(4) `shotId`(4) `inputTick`(4) `weaponDefinitionId`(4) `attackMode`(uint8 — 0 melee, 1 hitscan, 2 projectile) `projectileEntityId`(4) `origin`(Vec3) `endPoint`(Vec3) `hitEntityId`(4) |
| `MotionEffect` | 32 | `effectId`(4) `targetEntityId`(4) `appliedTick`(4) `deltaVelocity`(Vec3) `stunUntilTick`(4) `stateRevision`(4) |
| `StatusEffect` | 23 | `targetEntityId`(4) `revision`(4) `effectInstanceId`(4) `definitionId`(uint16) `startTick`(4) `endTick`(4, 지속형은 0) `active`(uint8) |
| `Spawn` | 48 | `entityId`(4) `entityKind`(uint16 — 1 player, 2 item, 3 painting, 4 projectile, 5 door, 6 vehicle, 7 effect) `definitionId`(4) `stateRevision`(4) `position`(Vec3) `rotation`(Quat) `parentEntityId`(4) `attachmentId`(uint16) |
| `Despawn` | 10 | `entityId`(4) `stateRevision`(4) `reason`(uint16) |
| `Projectile` | 32 | `entityId`(4) `actorEntityId`(4) `shotId`(4) `spawnTick`(4) `expireTick`(4) `initialVelocity`(Vec3) |
| `Phase` | 10 | `phase`(uint8 — 0 waiting, 1 drawing, 2 chaos, 3 evaluation, 4 roundresult, 5 gameresult) `roundIndex`(uint8, 0부터) `phaseEndTick`(4, 0이면 시한 없음) `ruleRevision`(4) |

**넉백을 두 번 더하지 않는 규칙 (표준안이 명시적으로 경고하는 지점)**

2003 스냅샷의 `position`과 `externalVelocity`에는 호스트가 **이미 적용한** 넉백이 들어 있다.
같은 effect를 2710로 한 번 더 더하면 맞을 때마다 두 배로 날아간다.

판단 근거는 확정 상태의 `lastEffectId`다. **`effectId <= lastEffectId`인 `MotionEffect`는
적용하지 않는다.** 클라이언트가 이 검사를 구현하고 있으며, 걸러진 횟수는 진단값
`MotionEffectsAlreadyApplied`로 관찰할 수 있다.

### 9.10 검증 상태

| 검사 | 결과 |
|---|---|
| 2000이 표준안 `input_fixture.bin`(47 bytes)과 바이트 단위로 일치 | **통과** |
| 전 패킷 왕복·경계·모르는 값 강등 (코덱 40건) | **통과** |
| 기능 서비스 행동 (세대·시계·history·최신성·중복 넉백 등 49건) | **통과** |
| C++ 서버 컴파일/Room 테스트 | **통과** — `Server.slnx` Debug x64, `HostAuthorityRoomTests` |
| Unity 호스트(HostWorldRunner) 코드 연결 | **구현/컴파일 통과** — InGame에서 2001 소비, Unity 물리, 2002 송신 |
| 실제 2~4 클라이언트 E2E | **미수행** — Unity batch 실행은 Package Manager IPC 실패 |
| 4인 물리·부하 | **미수행** |

`Tests/Editor/HostAuthorityProtocolTests.cs`(바이트)와
`Tests/Editor/HostAuthorityServiceTests.cs`(행동)가 위 항목을 고정한다.

## 10. 평가·라운드 (담당: 평가 로직 / 라운드 전환)

페이즈는 표준안 `PhaseChange`(변경 10)를 그대로 쓴다. **평가 점수는 표준안에 자리가 없어**
새로 팠고, 팀 결정에 따라 **2300번대 전용 패킷**이다 — 드로잉(2100/2101)과 같은 관례이며
트랜잭션(2710) 안의 변경 kind가 아니다.

> 처음에는 변경 kind 17 / 명령 kind 17로 만들었다. 그 설계는 버렸고, 두 kind 공간은
> 표준안 그대로 1~16이다. 새 kind가 필요한 사람은 17부터 고르면 된다.

### 10.1 점수 집계 주체

**서버가 집계한다.** 드로잉 `DrawHandler`와 같은 방식으로 서버가 필드를 검증하고 방
인원에게 중계하며, Unity 호스트는 개입하지 않는다. 호스트 권위는 물리와 페이즈에 남는다.

그래서 "제출하지 않은 사람은 평균에서 제외"라는 팀 결정은 **서버가 세는 `reviewerCount`**로
표현된다. 클라이언트는 그 값을 분모로 쓸 뿐 스스로 세지 않는다.

### 10.2 `SubmitReviewRequest` — 2300 (C2S, 헤더 4 + 본문 12)

| off | size | type | 필드 | 비고 |
|---:|---:|---|---|---|
| 0 | 8 | `uint64` | `targetPlayerId` | **그림을 그린 사람**의 PlayerId. 0은 거부 |
| 8 | 1 | `uint8` | `roundIndex` | 0부터. 지금 라운드와 다르면 거부 |
| 9 | 1 | `uint8` | `score` | 0~10. 벗어나면 거부 |
| 10 | 2 | `uint16` | `reserved` | 4바이트 경계 맞춤. 0 |

**대상을 "그린 사람"으로 지목하는 이유**: 도둑질 때문에 그린 사람과 밤이 끝난 시점의 집
주인이 다를 수 있는데, 작품의 정체성은 그린 사람 쪽이 라운드 내내 고정된다. 점수를 누가
가져가는지는 소유권 확정이 따로 정한다.

**`roundIndex`를 싣는 이유**: 평가 시간이 끝나는 순간 누른 표는 서버에 도착했을 때 이미
다음 라운드일 수 있다. 그대로 반영하면 다음 라운드 그림에 지난 표가 붙는다.

**같은 (제출자, 대상, 라운드)로 두 번 오면 덮어쓴다.** 새 표로 세면 한 사람이 두 번
세어져 평균이 흔들린다. 응답 패킷은 없다 — 거절은 조용히 버리고, 받아들이면 집계를
갱신해 아래를 보낸다.

### 10.3 `ReviewConfirmedNotification` — 2301 (Broad, 헤더 4 + 본문 16)

| off | size | type | 필드 | 비고 |
|---:|---:|---|---|---|
| 0 | 8 | `uint64` | `targetPlayerId` | 그림을 그린 사람. 0은 거부 |
| 8 | 1 | `uint8` | `roundIndex` | 0부터 |
| 9 | 1 | `uint8` | `reviewerCount` | **실제 제출 인원.** 평균의 분모 |
| 10 | 2 | `uint16` | `scoreTotal` | 제출된 0~10점의 합 |
| 12 | 4 | `uint32` | `revision` | 갱신마다 증가. 재전송 판별 |

**평균을 반올림해 보내지 않고 합계와 인원을 따로 싣는다.** 서버와 클라이언트가 반올림을
다르게 해서 점수가 어긋날 여지를 없애고, 화면에 "3명 평가 · 평균 7.3"처럼 근거를 보여줄
수 있고, 팀 결정이 `reviewerCount` 한 필드로 그대로 표현된다.

**점수를 가져갈 사람은 담지 않는다.** 소유권은 밤이 끝날 때 확정되는 별개의 사실이고,
여기서 한 번 더 보내면 두 값이 어긋날 때 판단 근거가 없어진다.

받는 쪽은 **앞뒤가 맞지 않는 조합을 거부한다** — `reviewerCount == 0`인데 `scoreTotal`이
있거나, `scoreTotal > reviewerCount * 10`인 경우다. 그대로 받으면 평균이 10점을 넘거나
0으로 나누게 되고, 그 증상은 점수판에서야 드러나 원인을 찾기 어렵다.

제출이 들어올 때마다 보내면 된다. `revision`이 오르므로 받는 쪽이 뒤로 가는 값을
재전송으로 보고 버린다.

### 10.4 `Phase`(변경 10)의 소유 관계

한 레코드를 두 담당이 읽는 유일한 종류다.

| 읽는 쪽 | 쓰는 필드 | 버리는 필드 |
|---|---|---|
| `DrawingService` (드로잉) | `phase` | `roundIndex` `phaseEndTick` `ruleRevision` |
| `WorldEventService` → `PhaseChanged` (평가·라운드) | 전부 | — |

라운드 번호와 타이머의 권위는 **후자뿐이다.** 전자는 화면 페이즈만 바꾸고 라운드 정산은
하지 않는다 — `roundIndex`를 모르는 경로에서 정산하면 `CommitRound`가 한 칸 밀린 라운드에
점수를 붙인다. 두 경로는 같은 트랜잭션에서 갈라지므로 도착 순서는 문제가 되지 않는다.

`phaseEndTick`이 초가 아니라 tick인 이유: 수신 시각을 기준으로 남은 시간을 다시 재면
RTT만큼의 오차가 라운드마다 누적된다. 받는 쪽이 자기 추정 tick과 비교해
`(phaseEndTick - estimatedHostTick) / simulationHz`로 환산하고, 뺄셈은 **부호 있는 차이**로
본다 — 크기를 그냥 비교하면 u32 경계에서 남은 시간이 49일로 튄다.

`ruleRevision`은 라운드 주제(prompt)를 넷이 같게 뽑는 씨앗으로도 쓴다
(`ruleRevision * 2654435761 + roundNumber`). 주제용 필드를 새로 파지 않기 위한 선택이며,
호스트가 주제를 명시적으로 싣게 되면 그때 대체하면 된다.

**총 라운드 수 필드는 없다.** 클라이언트는 "몇 라운드짜리 판인가"를 모르고 호스트가
`gameresult`를 보낼 때까지 계속 받는다. 마지막 라운드는 `roundresult`를 건너뛰고
`gameresult`로 직행해도 되며, 클라이언트가 그 경로에서도 라운드를 정산한다.

### 10.5 검증 상태

| 검사 | 결과 |
|---|---|
| 세 패킷의 바이트 배치·왕복·모순값 거부 | **통과** |
| kind 공간이 표준안 그대로 1~16으로 돌아옴 | **통과** |
| 페이즈 6단계 → 클라이언트 3단계 매핑과 경계 판단 | **통과** |
| `phaseEndTick` → 남은 초 환산 (u32 경계 포함) | **통과** |
| 평균 공식·미제출 제외·revision 순서 | **통과** |
| 제출 바이트·중복 차단·실패 시 로컬 유지 | **통과** |
| 주제 결정성 (4인 동일, 중간 접속 동일) | **통과** |
| 인게임 3라운드 한 판 (루프백 호스트) | **통과** — 페이즈 전환·라운드 정산·주제 변경·엔딩 성적표·동점 신호 |
| 서버 `2300`/`2301` 핸들러 왕복 | **미수행** — 서버에 핸들러 없음 |
| 실제 2~4 클라이언트 E2E | **미수행** |

`Tests/Editor/HostAuthorityProtocolTests.cs`(페이즈 바이트),
`Tests/Editor/HostAuthorityServiceTests.cs`(사건 발행),
`Tests/Editor/MatchPhaseMapTests.cs`(매핑),
`Tests/Editor/PaintingReviewTests.cs`(점수),
`Tests/Editor/MatchWinnerTests.cs`(우승자),
`Tests/Editor/ReviewSubmissionTests.cs`(제출 바이트·주제)가 위 항목을 고정한다.

결정 근거와 잠정 항목의 배경은 `Client/Docs/Project/Dev/EVALUATION_ROUND_CONTRACT.md`에 있다.

### 10.6 AI 판정 패킷 2304·2305 — **초안 (역할 A 검토 전)**

> 이 절은 **아직 합의된 계약이 아니다.** 코드(`AiVerdictMessages.cs`, `AiVerdictPacket.h`,
> `AiVerdictHandler.cpp`)에 이미 들어가 있는 바이트 배치를 그대로 옮겨 적은 것이며,
> 검토 후 확정하거나 고친다. 2026-09-26 !360 부터 이 패킷이 **순위 점수에 영향을 준다**
> (AI 가 평가자 한 명으로 평균에 들어간다).
>
> 참고: 위 §10.2·§10.3 은 현재 코드와 다르다. 코드의 2300 은
> `gameLoopId·currentRound·항목 목록(artworkId, score, 한 줄 평)`, 2301 은 그림마다
> `artworkId·averageScore(float)·한 줄 평 목록`을 싣는다(`EvaluationPacket.h`).
> 아래 AI 판정 절은 **코드 쪽 2300·2301 을 기준으로** 쓴다. §10.2·§10.3 정리는 별도 작업이다.

**AI 판정은 방 호스트 한 곳에서 한 번만 낸다.** 클라이언트마다 AI 를 부르면 같은 그림에
다른 점수가 나와 순위가 사람마다 갈린다. 그래서 호스트가 판정해 서버로 보내고(2304),
서버가 검증해 방 전체에 같은 값을 알린다(2305). 호스트는 방 전체에 직접 보낼 수 없으므로
2400/2401·2703/2704 와 같은 "요청 → 서버 검증 → 방송" 관례를 따른다.

| ID | 이름 | 방향 | 응답 | sequence |
|---:|---|---|---|---|
| 2304 | `HostAiVerdictRequest` | C2S (방 호스트만) | 없음 | 헤더에 없음 |
| 2305 | `AiVerdictNotification` | S2C Broad (호스트 포함) | — | 헤더에 없음 |

헤더는 2300 번대 다른 패킷과 같은 **TCP 4바이트**(`size` u16 + `packetId` u16)다.
모든 정수는 Little Endian 이다.

### 10.7 `HostAiVerdictRequest` — 2304 (C2S, 헤더 4 + 본문 6 + 항목)

| off | size | type | 필드 | 비고 |
|---:|---:|---|---|---|
| 0 | 4 | `uint32` | `gameLoopId` | 0 은 거부 |
| 4 | 1 | `uint8` | `currentRound` | **1부터.** 지금 라운드와 다르면 거부 |
| 5 | 1 | `uint8` | `verdictCount` | 1 ~ `MaxRoomPlayerCount`(6) |

이어서 판정 항목이 `verdictCount` 개 온다. 항목 하나 = 고정부 16바이트 + 문자열 둘:

| off | size | type | 필드 | 비고 |
|---:|---:|---|---|---|
| 0 | 8 | `uint64` | `targetPlayerId` | **그림을 그린 사람**의 PlayerId(= 서버 ArtworkId). 0 은 거부 |
| 8 | 1 | `uint8` | `score` | **0~10 = 0.5점 단위로 센 0~5점.** 10 을 넘으면 거부 |
| 9 | 1 | `uint8` | `flags` | bit0 `matched`(주제 명사를 알아봄). 나머지 비트는 0 |
| 10 | 1 | `uint8` | `judgeSource` | §10.9 |
| 11 | 1 | `uint8` | `reserved` | 0 이 아니면 거부 |
| 12 | 2 | `uint16` | `commentByteLength` | 0 ~ 120 (한 줄 평, UTF-8) |
| 14 | 2 | `uint16` | `seenByteLength` | 0 ~ 60 (AI 가 그림에서 본 것, UTF-8) |
| 16 | 가변 | UTF-8 | `comment` | |
| — | 가변 | UTF-8 | `seen` | |

**길이 필드 둘이 문자열 본문보다 앞에 모여 있다.** 1000 `RoomCreateRequest` 와 같은
관례이며 순서를 지켜야 한다. 최대 크기는 4 + 6 + 6 × (16 + 120 + 60) = **1,186바이트**다.

**점수를 0.5점 단위 정수로 싣는 이유**: 사람 평가와 같은 0~5점 눈금에서 0.5점까지
표현하되, 와이어에 소수를 늘리지 않기 위해서다. 받는 쪽은 `score / 2` 로 읽는다.
화면·평균·순위에서는 항상 0~5점이다.

### 10.8 `AiVerdictNotification` — 2305 (Broad, 헤더 4 + 본문 10 + 항목)

| off | size | type | 필드 | 비고 |
|---:|---:|---|---|---|
| 0 | 4 | `uint32` | `gameLoopId` | |
| 4 | 1 | `uint8` | `currentRound` | 1부터 |
| 5 | 1 | `uint8` | `verdictCount` | 1 ~ 6 |
| 6 | 4 | `uint32` | `revision` | 서버가 방송마다 올리는 번호 |

이어서 2304 와 **같은 항목 구조**가 온다(최대 1,190바이트).

`revision` 은 호스트가 같은 라운드에 판정을 다시 보냈을 때 받는 쪽이 늦게 도착한 옛 값을
버리게 하려고 있다. 받는 쪽은 같은 `gameLoopId`·`currentRound` 안에서 **이미 받은 값
이하의 `revision` 을 버린다.** 서버 전체에서 단조 증가하는 카운터이며 방마다 따로 세지
않는다(연속될 필요는 없고, 커지기만 하면 된다).

### 10.9 `judgeSource` (`uint8`)

| 값 | 뜻 | 한 줄 평 |
|---:|---|---|
| 0 | 알 수 없음 | |
| 1 | 외부 비전 모델 (GMS, `gms`) | AI 평가자 페르소나의 말투 |
| 2 | 판정 서버 모의 판정 (`mock`) | 개발용 |
| 3 | 로컬 대체 채점 (`coverage`, 칠한 넓이) | 실제 경기 점수로 쓰지 않는다 |
| 4 | 기기 내 분류기 (`ondevice`, Quick Draw) | 없음 (명사 5종만 판정) |

"지금 보고 있는 점수가 진짜 AI 판정인가"를 화면과 로그에서 구분하기 위한 필드다.
문자열 대신 숫자로 실어 와이어에 자유 문자열을 늘리지 않는다. 4 를 넘으면 거부한다.

### 10.10 서버 처리와 평균 규칙

**2304 에는 응답 패킷이 없다.** 거부는 조용히 버리고(로그 `ai_verdict_rejected` 등),
받아들이면 2305 를 방 전원(호스트 포함)에게 보낸다. **거부한 판정은 방송하지 않는다** —
화면에 보인 AI 점수가 평균에 없는 일이 생기지 않게 하기 위해서다.

아래 중 하나라도 걸리면 **패킷 전체를 버린다**(항목 단위로 골라 받지 않는다 — 일부만
반영되면 어느 그림이 빠졌는지 아무도 모른다):

1. 보낸 사람이 **현재 방 호스트**가 아님 (2303·2400 과 같은 host-only 규칙)
2. 방이 `Playing` 이 아니거나 GameLoop 가 `Running` 이 아님
3. **페이즈가 `Dawn`(아침 평가)이 아님** — 결과 페이즈에 들어서 평균이 확정된 뒤 도착한
   판정은 받지 않는다
4. `gameLoopId`·`currentRound` 가 현재 값과 다름, 또는 0
5. `verdictCount` 가 0 이거나 6 초과
6. §10.7 의 필드 범위 위반(`score > 10`, 모르는 `flags` 비트, `reserved != 0`,
   `judgeSource > 4`, 문자열 길이 초과, 선언 길이 합과 실제 본문 길이 불일치)
7. 한 패킷에 같은 `targetPlayerId` 가 두 번
8. `targetPlayerId` 가 이번 라운드 그림이 아님

**예외 — 방을 나간 사람의 그림**: 호스트가 판정하는 사이 그린 사람이 방을 나가면 그 항목만
빼고 나머지를 받는다(로그 `ai_verdict_unknown_target`). 한 명이 나갔다고 남은 사람 모두의 AI
점수를 버리지 않기 위해서다. 뺀 항목은 2305 에도 싣지 않으므로 화면의 AI 점수와 평균은 계속
같다. 남는 항목이 없으면 패킷을 버린다.

같은 라운드에 같은 그림의 판정이 다시 오면 **나중 것으로 덮어쓴다.**

**평균(2301 `averageScore`)**: 결과 페이즈(`EvaluationResult`)가 시작될 때 서버가
그림마다 확정한다. **AI 는 평가자 한 명**으로 센다.

```
AI 판정 있음:   average = (사람 점수 합 + score / 2) / (사람 제출 수 + 1)
AI 판정 없음:   average =  사람 점수 합 / 사람 제출 수            (기존과 같음)
사람 제출 없음: average =  score / 2                               (AI 만 있을 때)
둘 다 없음:     average =  0
```

AI 판정이 실패하거나 늦으면 그 그림은 사람 평균만 쓴다. **0점으로 처리하지 않는다** —
"미제출자는 분모에서 제외"(팀 결정 4)와 같은 규칙이다. 2301 의 와이어 형식은 바뀌지 않았다.

**클라이언트 동작**: 방 호스트만 아침 시작에 판정해 2304 를 보낸다(방을 만들 때
"인공지능 평가자"를 켠 경우만, `AiReviewCoordinator`). 모든 클라이언트는 2305 를 받아
그림별 AI 점수·한 줄 평을 적고, 결과 화면에는 **2305 로 확정된 판정만** 표시한다.

**검증 상태**

| 검사 | 결과 |
|---|---|
| 2304·2305 바이트 배치·왕복·거부 (`AiVerdictPacketTests`) | 통과 |
| 평균 규칙: AI 한 명 산입, AI 만 있음, 판정 없음, 잘못된 묶음 전체 거부, 덮어쓰기, 확정 후 거부 (`ServerLifecycleTests`) | 통과 |
| 나간 사람 항목만 빼고 받기 (`AiVerdictHandler`) | 자동 테스트 없음 |
| 실제 2~4 클라이언트 E2E (2304 → 2305 → 2301) | **미수행** |
