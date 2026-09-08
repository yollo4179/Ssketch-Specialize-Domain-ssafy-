# 네트워크 캐릭터 동기화 서버 구현 기준

검토 기준은 Player / Movement UDP 패킷 상세 명세서 v1.0이다. 이 문서는 해당 명세를 현재 C++ 서버 구조에 적용한 결과와 남은 제약을 기록한다.

## 1. 적용 범위

- WaitingRoom을 포함한 활성 Room의 캐릭터 상태를 동기화한다.
- 서버는 Room 참가 시 `EntityId`를 발급하고 `PlayerId ↔ EntityId`를 Room 내부에서 관리한다.
- 클라이언트는 TCP Room 이벤트로 Entity의 존재와 매핑을 먼저 알아야 한다.
- UDP에서 처음 본 Entity를 근거로 Spawn하지 않는다.
- 서버는 Entity별 최신 상태 하나만 보관하고 약 33ms마다 같은 Room 참가자에게 스냅샷을 전송한다.
- 보간과 원격 Animator 처리는 클라이언트 책임이며 서버 범위에 포함하지 않는다.

## 2. PacketIdentifier

| ID | 이름 | 방향 | 전송 | 현재 서버 처리 |
|---:|---|---|---|---|
| 3001 | `CreateGameSessionRequest` | C→S | 기존 정의 | ID만 유지, 새 본문이나 핸들러를 정의하지 않음 |
| 3002 | `CreateGameSessionResponse` | S→C | 기존 정의 | ID만 유지, 새 본문이나 핸들러를 정의하지 않음 |
| 3003 | `UpdateCharacterStateRequest` | C→S | UDP | 구현 |
| 3004 | `RoomCharacterSnapshotNotification` | S→C | UDP | 구현 |
| 3005~3099 | 이동/상태 확장 예약 | - | - | 사용하지 않음 |

명세가 3001/3002에 대해 "기존 정의 유지"만 규정하고 본문을 제공하지 않으므로, 서버에서 임의의 token 또는 bind 패킷을 추가하지 않는다.

## 3. EntityId와 TCP 존재 관리

Wire 타입은 명세와 동일한 `uint16`이다. 서버 코드에서는 값의 용도를 제한하기 위해 다음 enum을 사용한다.

```cpp
enum class EntityId : uint16
{
    Invalid = 0,
    TestCahracter = 1,
    CharacterEnd = 999
};
```

현재 서버가 발급하는 캐릭터 Entity는 Room별 1~999 범위다. Room 최대 인원은 6명이므로 범위가 충분하며, Room을 벗어난 EntityId에는 의미가 없다.

현재 프로젝트에는 별도의 Spawn 패킷이 없으므로 기존 TCP Room 계약을 다음과 같이 확장한다.

- `RoomCreateResponse(1001)`에 생성자 캐릭터의 2-byte `CreatorEntityIdentifier`를 포함한다. 이는 Room의 식별자가 아니다.
- `RoomJoinResponse(1005)`의 각 `PlayerSummaryPrefix`에 2-byte `EntityId`를 포함한다.
- `RoomJoinNotification(1006)`에 참가자의 2-byte `EntityId`를 포함한다.
- 퇴장, 강퇴, 연결 종료 시 Room의 Entity 매핑과 최신 상태, UDP endpoint 매핑을 제거한다.

Room 자체는 `RoomId`만 가지며, Room이 내부의 EntityId 범위와 매핑을 소유한다. `PlayerId`는 사용자와 Room 참가자를 식별하고, `EntityId`는 해당 Room에 Spawn된 동적 객체를 식별한다. 정적 맵 객체는 별도의 `MapObjectId`로 관리하며 30Hz 캐릭터 snapshot 대상에 포함하지 않는다.

클라이언트는 위 TCP 정보를 기준으로 `EntityId ↔ PlayerId ↔ GameObject`를 등록한 후 Spawn해야 한다. 3004는 이미 등록된 Entity의 상태만 갱신한다.

## 4. 3003 UpdateCharacterStateRequest

`#pragma pack(1)` 기준 전체 크기는 51 bytes다.

| 필드 | 타입 | 크기 | 시작 offset |
|---|---|---:|---:|
| Header(size, type, sequence) | `uint16, uint16, uint32` | 8 | 0 |
| EntityId | `uint16` | 2 | 8 |
| ClientTick | `uint32` | 4 | 10 |
| Position XYZ | `float × 3` | 12 | 14 |
| Yaw | `float` | 4 | 26 |
| Velocity XYZ | `float × 3` | 12 | 30 |
| StateFlags | `uint16` | 2 | 42 |
| ActionState | `uint8` | 1 | 44 |
| ActionSequence | `uint16` | 2 | 45 |
| ActionStartTick | `uint32` | 4 | 47 |

서버 처리 순서는 다음과 같다.

1. datagram 길이와 Header의 size/type을 검사한다.
2. UDP endpoint를 TCP Session에 연결한다.
3. Session의 Player, Room, EntityId가 요청과 일치하는지 검사한다.
4. 이전에 처리한 sequence와 같거나 오래된 요청은 버린다.
5. 좌표·속도의 유한 범위와 StateFlags를 검사한다.
6. Room의 해당 Entity 최신 상태를 덮어쓴다.

## 5. 3004 RoomCharacterSnapshotNotification

Snapshot prefix는 13 bytes이고 `CharacterSnapshotRecord`는 39 bytes다.

```text
PacketHeader(8) + ServerTick(4) + EntityCount(1)
+ CharacterSnapshotRecord(39) × EntityCount
```

Room 최대 인원 6명일 때 전체 크기는 `13 + 39 × 6 = 247 bytes`다. 서버는 Room당 하나의 동일한 datagram을 만들어 등록된 각 참가자의 UDP endpoint에 전송한다. 이는 애플리케이션 수준 Room broadcast이며 네트워크 broadcast 주소를 사용한다는 의미는 아니다.

Waiting, Loading, Playing 상태를 전송 대상으로 보고 Finished Room만 제외한다.

## 6. UDP endpoint와 Session 연결

명세는 3003 처리 전에 "UDP endpoint로 Session 식별"을 요구하지만, 제공된 3001/3002 본문이나 별도 endpoint 등록 절차는 현재 저장소에 없다. Wire 계약을 임의로 늘리지 않기 위해 서버는 첫 번째 유효한 3003에서 다음 정보로 기존 TCP Session을 찾는다.

- TCP peer IPv4 주소와 UDP source IPv4 주소가 같음
- Session의 Player가 Room에 참가 중임
- Room이 발급한 Player의 EntityId가 3003의 EntityId와 같음

후보가 정확히 하나일 때만 UDP source endpoint를 그 Session에 연결한다. 후보가 없거나 둘 이상이면 잘못 연결하지 않고 datagram을 버린다. 한 번 연결된 뒤에는 endpoint, Session, Player, Room, EntityId를 모두 재검증한다.

이 방식은 새 패킷 없이 현재 명세의 3003/3004를 동작시키는 서버 측 보완이다. 같은 공인 IP 아래 서로 다른 Room에서 동일한 Room-local EntityId를 사용하는 Session이 동시에 첫 패킷을 보내면 후보가 겹칠 수 있다. 이 경우를 완전히 해소하려면 별도로 관리 중인 3001/3002의 정확한 기존 본문 또는 endpoint 등록 규칙이 필요하다.

## 7. 검증 결과

- Debug/Release x64 전체 솔루션 빌드 성공
- 두 TCP 클라이언트의 RoomJoin 1005/1006 EntityId 매핑 확인
- WaitingRoom에서 두 클라이언트가 각각 3003을 송신한 뒤 동일한 3004 수신 확인
- 2명 snapshot 크기 `13 + 39 × 2 = 91 bytes` 확인
- 동일 sequence의 3003 재전송이 최신 상태를 덮어쓰지 않는 것 확인

## 8. 클라이언트 정합성 체크

- 3003/3004의 모든 정수와 float는 현재 C++ little-endian wire layout과 동일하게 직렬화한다.
- 3003은 항상 51 bytes로 전송한다.
- 3004는 Header의 size와 `13 + 39 × EntityCount`가 일치할 때만 처리한다.
- 1001/1005/1006에서 받은 캐릭터 EntityId로 GameObject registry를 먼저 구성한다.
- 3004의 모르는 EntityId는 무시하며 UDP 수신만으로 Spawn하지 않는다.
- 보간 시 render time을 server tick보다 늦게 두고 snapshot buffer의 두 상태 사이를 보간한다.
> **2026-09-07 폐기 공지:** 이 문서는 과거 3003/3004 클라이언트 좌표 중계 설계를
> 보존한 기록입니다. 현재 서버 UDP dispatch에서 3003/3004는 제거됐으며 실행 계약은
> `PACKET_SPEC.md` §9의 호스트 권위 `3101 입력 → 3102 호스트 전달 → 3103 확정 상태 →
> 3104 방 broadcast`입니다. 새 구현은 `Packets/HostAuthority/HostAuthorityPacket.h`와
> `Network/UDP/UdpService.cpp`를 기준으로 보십시오.
