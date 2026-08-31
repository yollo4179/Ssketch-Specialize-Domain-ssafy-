# 역할 B Room 패킷 정의 결과 (2026-08-27)

## 1. 적용 기준

- 참고 문서: `C:\ssafy\S15P21D204\CPP_CSharp_Packet_Event_Integrated_Specification_v2_SSketch.docx`
- 사용자 역할 B 범위: Room 목록, 생성, 입장, 퇴장, 참가자 알림, 방장 변경, 비밀번호
- 공통 Wire 규칙: Little Endian, `Header + Body`, `#pragma pack(1)`
- 이름 규칙: `PacketIdentifier`는 방향을 이름에서 제외하고 옆 주석에 `C2S`, `S2C`, `Broad`를 표시한다. 구조체는 방향에 맞는 `C2S`, `S2C`, `Broad` 접두어를 사용한다.
- 보관 위치: Visual Studio `Packets\Room` 필터
- 공통 Header 위치: Visual Studio `Packets\Common` 필터의 `PacketHeader.h`
- 공통 번호/결과 위치: `PacketIdentifier.h`, `PacketResultCode.h`

## 2. 문서 대비 역할 B 결정

| 항목 | 문서 v2 | 역할 B 적용 | 판정 |
|---|---|---|---:|
| Header | size 2 + type 2 + sequence 4 | C# 기준 `size 2 + packetId 2 + sequence 4` | O |
| RoomId | `uint32` | 현재 `RoomId`에 맞춘 `uint64` | O |
| PlayerId | `uint32` | 현재 `PlayerId`에 맞춘 `uint64` | O |
| 방 제목 | Prefix 뒤 UTF-8 | 한글·영문·숫자·공백 20자, 최대 60 UTF-8 bytes | O |
| 비밀번호 | 원문 Room 패킷에 없음 | 생성·입장 Prefix 뒤 최대 20 bytes 추가 | O |
| Ready/GameStart | 요청·알림 중심 | 요청·응답·알림 3종으로 정의 | O |
| 강퇴/스킨 변경 | Room 원문에 정의 없음 | 사용자 요구 패킷으로 확장 | O |
| 방 목록 공개 메타데이터 | RoomSummary 원문에 없음 | `GameModeIdentifier`, `IsPrivateRoom` 추가 | O |
| ClientSession Handler | 문서상 필요 | 역할 A 영역이므로 미연결 | X |

C#에서는 Room/Player 식별자에 대응하는 모든 필드를 `ulong`으로 선언해야 한다. 문서 원문의 `uint`를 그대로 사용하면 Wire 크기가 달라진다.

Room 패킷 ID `1000~1021`는 문서의 `0x0306(774)`과 `0x0401(1025)` 사이의 빈 범위를 사용하므로 현재 문서 PacketType과 겹치지 않는다.

## 3. 정의된 패킷

| Packet Type | 값 | 구조체 |
|---|---:|---|
| RoomCreateRequest | `1000` | `C2SRoomCreateRequestPrefix` |
| RoomCreateResponse | `1001` | `S2CRoomCreateResponsePacket` |
| RoomListRequest | `1002` | `C2SRoomListRequestPacket` |
| RoomListResponse | `1003` | `S2CRoomListResponsePrefix` |
| RoomJoinRequest | `1004` | `C2SRoomJoinRequestPrefix` |
| RoomJoinResponse | `1005` | `S2CRoomJoinResponsePrefix` |
| RoomJoinNotification | `1006` | `BroadRoomJoinNotificationPrefix` |
| RoomLeaveRequest | `1007` | `C2SRoomLeaveRequestPacket` |
| RoomLeaveNotification | `1008` | `BroadRoomLeaveNotificationPacket` |
| RoomDeletedNotification | `1009` | `BroadRoomDeletedNotificationPacket` |
| GameReadyRequest | `1010` | `C2SGameReadyRequestPacket` |
| GameReadyResponse | `1011` | `S2CGameReadyResponsePacket` |
| GameReadyNotification | `1012` | `BroadGameReadyNotificationPacket` |
| PlayerKickRequest | `1013` | `C2SPlayerKickRequestPacket` |
| PlayerKickResponse | `1014` | `S2CPlayerKickResponsePacket` |
| PlayerKickNotification | `1015` | `BroadPlayerKickNotificationPacket` |
| GameStartRequest | `1016` | `C2SGameStartRequestPacket` |
| GameStartResponse | `1017` | `S2CGameStartResponsePacket` |
| GameStartNotification | `1018` | `BroadGameStartNotificationPacket` |
| PlayerSkinChangeRequest | `1019` | `C2SPlayerSkinChangeRequestPacket` |
| RoomLeaveResponse | `1020` | `S2CRoomLeaveResponsePacket` |
| HostChangedNotification | `1021` | `BroadHostChangedNotificationPacket` |
| PlayerSkinChangeResponse | `1022` | `S2CPlayerSkinChangeResponsePacket` |
| PlayerSkinChangeNotification | `1023` | `BroadPlayerSkinChangeNotificationPacket` |

## 4. 가변 Payload 규칙

### 방 생성

`C2SRoomCreateRequestPrefix` 다음에 아래 순서로 이어진다.

1. `RoomTitleByteLength`만큼 RoomTitle UTF-8 bytes
2. `PasswordByteLength`만큼 Password UTF-8 bytes

### 방 입장

`C2SRoomJoinRequestPrefix` 다음에 `PasswordByteLength`만큼 Password UTF-8 bytes가 이어진다.

비밀번호 원문은 콘솔과 오류 응답에 출력하지 않는다.

## 5. 검증 결과

| 검증 항목 | 기준 | 결과 | 판정 |
|---|---|---|---:|
| Header 크기 | 8 bytes | `static_assert` 컴파일 통과 | O |
| 모든 고정 Prefix 크기 | Pack(1) 계산값과 일치 | 전체 `static_assert` 통과 | O |
| Room/Player ID 크기 | Wire에서도 8 bytes | 컴파일 통과 | O |
| PascalCase와 비축약 이름 | 전체 패킷 이름 검사 | 적용 | O |
| Visual Studio 필터 | `Packets\Room` | 등록 | O |
| x64 Release 전체 빌드 | 오류 0 | 종료 코드 0 | O |
| x64 Debug 전체 링크 | 오류 0 | 실행 중 Server.exe 잠금으로 LNK1168 | X |
| DummyClient 실통신 | Create/Join/Leave 응답 확인 | Handler 미연결 | X |

Debug에서는 `RoomPacket.cpp` 컴파일이 완료된 후, 사용자가 열어 둔 `Binary\Debug\Server.exe`를 링커가 덮어쓸 수 없어 LNK1168이 발생했다. 서버 콘솔을 임의 종료하지 않았다. 실행 중인 서버를 종료한 다음 Debug 빌드를 다시 수행하면 최종 링크를 확인할 수 있다.

## 6. 트러블슈팅과 남은 기준

### 문서와 64비트 ID 차이

- 양쪽 언어가 서로 다른 ID 크기를 사용하면 뒤 필드 Offset이 전부 달라진다.
- Unity C# 구조체도 `Pack = 1`과 `ulong`을 함께 적용해야 한다.
- C++ `sizeof`와 C# `Marshal.SizeOf`를 패킷별로 비교해야 한다.

### Prefix Payload 길이

- `PacketHeader.size`는 Header와 Prefix, 뒤따르는 모든 UTF-8 bytes를 포함해야 한다.
- 수신 시 선언 길이 합계와 실제 수신 길이가 다르면 `InvalidPacket`으로 거절한다.
- `RoomTitleByteLength`가 60, `PasswordByteLength`가 20을 넘으면 도메인 호출 전에 거절한다.

## 7. 캡처할 화면

1. Solution Explorer에서 `Packets > Room` 아래 `RoomPacket.h/.cpp`가 보이는 화면
2. `RoomPacket.cpp`와 모든 `static_assert`가 포함된 x64 Debug 빌드 성공 화면
3. 추후 Unity의 `Marshal.SizeOf` 결과와 C++ 크기를 나란히 비교한 화면
4. 비밀번호가 로그에 노출되지 않으면서 잘못된 비밀번호 결과 코드만 보이는 통신 화면
