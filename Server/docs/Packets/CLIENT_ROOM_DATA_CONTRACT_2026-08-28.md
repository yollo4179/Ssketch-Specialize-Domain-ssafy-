# 클라이언트 Lobby/WaitingRoom 데이터 계약 (2026-08-28)

이 문서는 클라이언트가 LobbyScene과 WaitingRoomScene의 데이터 모델과 코덱을 구현할 때 사용하는 기준이다.

> **갱신 2026-09-02.** RoomList의 각 항목 뒤에 방장 닉네임 길이와 UTF-8 본문을 추가했다.
>
> **갱신 2026-09-03.** 현재 서버의 4바이트 TCP header를 반영하고, WaitingRoom 캐릭터
> 동기화를 위해 Room 참가자 정보에 `EntityId`를 추가했다. 이동 패킷 계약은
> [네트워크 캐릭터 동기화 계획](../Network/NETWORK_CHARACTER_SYNCHRONIZATION_PLAN.md)을 따른다.

## 1. 공통 Wire 규칙

- 모든 정수는 Little Endian이다.
- Room TCP의 `PacketHeader`는 `uint16 size`, `uint16 packetId` 순서의 4 bytes다.
- `size`는 Header, 고정 Prefix, 가변 UTF-8 payload를 모두 포함한 전체 패킷 크기다.
- TCP Room 패킷에는 sequence 필드가 없다. UDP 이동 패킷만 별도의 8바이트 header에 `uint32 sequence`를 사용한다.
- `uint8` 논리값은 `0 = false`, `1 = true`만 유효하다.
- 클라이언트의 기존 Magic, Version, Flags, RequestId 필드는 이 계약에 포함되지 않는다.

## 2. 문자열 정책

| 데이터 | 정책 | 문자 수 | UTF-8 최대 bytes |
|---|---|---:|---:|
| 닉네임 | 한글 포함, 제어 문자 불가 | 1~20 | 60 |
| 방 제목 | 한글·영문·숫자·공백 | 1~20 | 60 |
| 방 비밀번호 | 영문 대소문자·숫자 | 1~20 | 20 |

문자열 길이 필드는 뒤따르는 UTF-8 byte 수이며 문자 수가 아니다. 수신자는 UTF-8을 엄격하게 검증하고 선언 길이와 실제 payload 길이가 다르면 `InvalidPacket`으로 처리한다.

## 3. 로그인과 자기 PlayerId

- `LoginRequest = 900`: `C2SLoginRequestPrefix` 뒤에 `NicknameByteLength` bytes의 닉네임이 이어진다.
- `LoginResponse = 901`: 성공 시 `S2CLoginResponsePacket.PlayerIdentifier`가 현재 클라이언트 자신의 ID다.
- Room 요청은 로그인 성공 이후에만 보낸다.

## 4. RoomListResponse

`S2CRoomListResponsePrefix` 뒤에 `RoomCount`개의 항목이 이어진다.

각 항목의 순서는 다음과 같다.

1. `RoomSummaryPrefix` 14 bytes
2. `RoomTitleByteLength` bytes의 `RoomTitleUtf8`
3. `HostNicknameByteLength` 1 byte
4. `HostNicknameByteLength` bytes의 `HostNicknameUtf8`

`RoomSummaryPrefix`는 다음 공개 정보를 모두 포함한다.

- `RoomIdentifier`
- `State`
- `PlayerCount`
- `MaximumPlayers`
- `GameModeIdentifier`
- `IsPrivateRoom`
- `RoomTitleByteLength`

방장 닉네임은 `RoomSummaryPrefix`의 고정 필드가 아니라 방 제목 뒤의 길이 접두 UTF-8 문자열로 전달한다. 비밀번호 원문과 방장 이외 참가자의 상세 목록은 RoomList에 포함하지 않는다. 방 제목과 방장 닉네임이 모두 최대 길이인 경우 단일 패킷에 담을 수 있는 방 요약은 최대 485개다.

## 5. RoomJoinResponse와 참가자 초기 상태

방 생성 성공 시 `RoomCreateResponse(1001)`는 `RoomIdentifier`와 생성자 캐릭터의
`CreatorEntityIdentifier`를 반환한다. Room 자체에는 EntityId가 없고 `RoomIdentifier`만 있다.
`CreatorEntityIdentifier`는 생성자가 WaitingRoom에서 사용할 캐릭터 EntityId다.

성공한 `S2CRoomJoinResponsePrefix` 뒤의 payload 순서는 다음과 같다.

1. `RoomTitleByteLength` bytes의 `RoomTitleUtf8`
2. `PlayerCount`개의 참가자 항목
3. 각 참가자 항목은 `PlayerSummaryPrefix` 16 bytes 뒤에 `NicknameByteLength` bytes의 `NicknameUtf8`

Join 응답은 RoomId, 방장 PlayerId, 최대 인원, 현재 인원, RoomState, GameModeIdentifier, IsPrivateRoom, 방 제목을 포함한다.

참가자 요약과 입장 알림은 다음 데이터를 포함한다.

- `PlayerIdentifier`
- `EntityIdentifier`: `EntityId : ushort`, `0=Invalid`, `1~999=Character`
- `IsReady`
- `SkinIdentifier`
- `NicknameByteLength` 및 닉네임 UTF-8

## 6. 스킨 변경

- `PlayerSkinChangeRequest = 1019`
- `PlayerSkinChangeResponse = 1022`
- `PlayerSkinChangeNotification = 1023`

성공 응답은 확정된 `SkinIdentifier`를 요청자에게 돌려주고, 알림은 `PlayerIdentifier`와 확정된 `SkinIdentifier`를 방 참가자에게 전달한다.

## 7. 퇴장 사유

`LeaveReasonCode`는 `uint16`이며 다음 값만 사용한다.

| 값 | 이름 | 의미 |
|---:|---|---|
| 0 | `SelfLeave` | 사용자가 정상 퇴장 |
| 1 | `Kicked` | 방장에게 강퇴됨 |
| 2 | `Disconnected` | 연결 종료로 퇴장 |
| 3 | `RoomClosed` | 방이 종료됨 |
| 4 | `HostLeft` | 방장 퇴장에 따른 처리 |

## 8. RoomState

| 값 | 이름 |
|---:|---|
| 0 | `Waiting` |
| 1 | `Loading` |
| 2 | `Playing` |
| 3 | `Finished` |

## 9. 클라이언트 구현 시 고정 크기

| 구조체 | bytes |
|---|---:|
| `PacketHeader` | 4 |
| `C2SLoginRequestPrefix` | 5 |
| `S2CLoginResponsePacket` | 14 |
| `S2CRoomListResponsePrefix` | 8 |
| `RoomSummaryPrefix` | 14 |
| `S2CRoomCreateResponsePacket` | 16 |
| `S2CRoomJoinResponsePrefix` | 28 |
| `PlayerSummaryPrefix` | 16 |
| `BroadRoomJoinNotificationPrefix` | 20 |
| `S2CPlayerSkinChangeResponsePacket` | 10 |
| `BroadPlayerSkinChangeNotificationPacket` | 16 |

C#은 정수 폭을 그대로 대응시키고 수동 Little Endian codec 또는 `[StructLayout(LayoutKind.Sequential, Pack = 1)]`을 사용한다. 가변 문자열이 붙는 Prefix는 고정 구조체만 Marshal한 뒤 UTF-8 payload를 별도로 처리한다.
