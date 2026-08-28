# 로비·대기실 통합 갭 분석 (2026-08-28)

> **갱신 2026-08-28 (커밋 `f49eb6b` 반영).** 아래 3~5절에서 제기한 항목은 **대부분 해소되었다.**
> 현재 상태 요약은 0-1절을 먼저 볼 것. 원래 분석 본문은 이력을 위해 그대로 둔다.
>
> | 제기 항목 | 상태 |
> |---|---|
> | 2.1 코덱 헤더 불일치 | **해소** — 클라이언트를 서버 8 bytes / Little Endian에 맞춰 교체 완료 |
> | 2.2 자기 `PlayerId` 경로 없음 | **해소** — `LoginPacket` 900/901 신설 |
> | 2.3 닉네임 출처 없음 | **해소** — `Player`에 닉네임 보유, `MaximumNicknameBytes = 60` |
> | 3. `IsPrivateRoom`/`GameModeIdentifier` | **해소** — `RoomSummaryPrefix` 14 bytes |
> | 3. Join 응답 방 제목·상태 | **해소** — `S2CRoomJoinResponsePrefix` 32 bytes |
> | 3. 스킨 읽기 경로 | **해소** — `SkinIdentifier` 필드 + 1022/1023 신설 |
> | 3. `ReasonCode` 미정의 | **해소** — `LeaveReasonCode` 0~4 |
> | 3.1 결과 코드 축약 | **해소** — `PacketResultCode` 19~25 세분화 |
> | 4. 방 제목 한글·숫자 불가 | **해소** — 허용, `MaximumRoomTitleBytes` 60. 단 **비밀번호는 영문·숫자로 좁아짐** |
> | 5.4 `UIId` 도입 여부 | **미해소** — 클라이언트 결정 대기 |
> | — 서버 패킷 수신 처리 | **미구현** — `ClientSession::OnRecv`가 아직 순수 에코 |

## 0. 문서 목적

- 작성일: 2026-08-28
- 대상: 역할 A(네트워크 수명주기·직렬화), 역할 B(Room 도메인·패킷 정의), 클라이언트 UI
- 선행 문서
  - `Server/Server/Packets/Room/ROOM_PACKET_RESULT_2026-08-27.md`
  - `Server/Server/Packets/Common/COMMON_PACKET_HEADER_RESULT_2026-08-27.md`
  - `Server/Server/ROLE_B_FIRST_TASK_API_CONTRACT_PLAN_2026-08-27.md`
  - `Client/Docs/UI_DEVELOPMENT_RULES.md`
- 질문: 현재 확정된 Room 패킷 정의만으로 `LobbyScene`과 `WaitingRoomScene`을 구성할 수 있는가.
- 코드 작성 여부: 작성하지 않음. 합의가 필요한 항목만 정리한다.

## 1. 결론 요약

대기실은 요청·응답·알림 3종 세트가 갖춰져 있어 상태 머신이 거의 완결되어 있다.
로비는 목록·생성·참가가 되지만 표시에 필요한 필드가 빠져 있다.
다만 **어느 쪽도 통합 블로커 3건을 먼저 해소하지 않으면 착수 의미가 없다.**

| 화면 요소 | 담당 패킷 | 판정 |
|---|---|---:|
| 방 목록 표시 | `RoomListRequest` / `RoomListResponse` + `RoomSummaryPrefix` | O |
| 방 생성 | `RoomCreateRequest` / `RoomCreateResponse` | O |
| 방 참가 | `RoomJoinRequest` / `RoomJoinResponse` | O |
| 참가자 목록 초기 채우기 | `S2CRoomJoinResponsePrefix` + `PlayerSummaryPrefix` | O |
| 입장·퇴장 실시간 갱신 | `BroadRoomJoinNotification` / `BroadRoomLeaveNotification` | O |
| 준비 토글 | `GameReady` Request / Response / Notification | O |
| 강퇴 | `PlayerKick` Request / Response / Notification | O |
| 방장 위임 표시 | `BroadHostChangedNotification` | O |
| 게임 시작·인게임 전환 | `GameStart` 3종 (`StartServerTick`, `RandomSeed`, `SceneIdentifier`) | O |
| 방 해체 처리 | `BroadRoomDeletedNotification` | O |
| 비밀방 자물쇠 표시 | 해당 필드 없음 | X |
| 방씬 상단 방 제목 표시 | 참가 응답에 제목 없음 | X |
| 내 슬롯 식별 | 내 `PlayerId`를 아는 경로 없음 | X |
| 닉네임 표시 | 서버가 닉네임을 보유하지 않음 | X |
| 스킨 표시 | 읽기 경로 없음 | X |
| 퇴장 사유 구분 | `ReasonCode` 의미 미정의 | X |

## 2. 통합 블로커

### 2.1 클라이언트 코덱이 서버 헤더와 호환되지 않는다

| 항목 | 서버 (`Packets/Common/PacketHeader.h`) | 클라이언트 (`Infrastructure/Network/Protocol/`) |
|---|---|---|
| 헤더 크기 | 8 bytes (`size` 2 + `packetId` 2 + `sequence` 4) | 24 bytes (`PacketHeader.Size = 24`) |
| 추가 필드 | 없음 | magic `0x4C495249`, version, flags, requestId |
| 바이트 순서 | Little Endian (`#pragma pack(1)` 구조체 직접 해석) | **Big Endian** (`PacketEncoder`가 `WriteUInt32BigEndian` 사용) |
| 메시지 식별자 | `uint16`, `PacketIdentifier` 1000~1021 | `uint32`, `MessageId.C2S_ExamplePayload = 1` 하나뿐 |

현재 상태로는 한 바이트도 교환되지 않는다. `ROLE_B_FIRST_TASK_API_CONTRACT_PLAN_2026-08-27.md` 2절에서
직렬화 형식을 역할 A 또는 통합 영역으로 분류해 두었고, 아직 확정되지 않은 것으로 보인다.

- 결정 필요: 서버 8 bytes / Little Endian에 클라이언트를 맞출 것인가, 반대로 갈 것인가.
- 클라이언트를 맞추는 경우 폐기 대상: `PacketHeader.ExpectedMagic`, `CurrentVersion`, `PacketFlags`, `RequestId`.
- `RequestId`를 폐기하면 `NetworkRequestManager`의 요청·응답 대응 방식도 함께 재설계해야 한다.
  현재 Room 패킷에는 요청 상관관계를 표현할 필드가 `sequence`뿐이다.

### 2.2 자신의 PlayerId를 알 수 있는 경로가 없다

`PacketIdentifier`는 1000(RoomCreateRequest)부터 시작하며 접속·인증·핸드셰이크 패킷이 정의되어 있지 않다.
`S2CRoomJoinResponsePrefix`에 `HostPlayerIdentifier`는 있으나 수신자 자신의 식별자는 없다.

그 결과 클라이언트에서 다음이 모두 불가능하다.

- 참가자 목록에서 자신의 행을 판별 → 준비 버튼 바인딩 대상 결정 불가
- `BroadHostChangedNotification` 수신 시 자신이 새 방장인지 판정 → 시작·강퇴 버튼 노출 결정 불가
- `BroadPlayerKickNotification` 수신 시 자신이 강퇴 대상인지 판정 → 로비 복귀 처리 불가

**대기실 화면이 성립하지 않는 수준의 결손이며 최우선 해소 대상이다.**

### 2.3 닉네임의 출처가 없다

`PlayerSummaryPrefix`와 `BroadRoomJoinNotificationPrefix`가 `NicknameByteLength`와 닉네임 UTF-8 바이트를
운반하도록 정의되어 있으나, 서버 `Player`는 `PlayerId`와 `RoomId`만 보유한다.
`ROLE_B_FIRST_TASK_API_CONTRACT_PLAN_2026-08-27.md` 3.3절이 닉네임을 명시적으로 배제하고 있고,
클라이언트가 닉네임을 서버에 전달할 패킷도 없다.

- 결정 필요: 닉네임을 `Player`의 프로필 속성으로 승격할 것인가, 별도 프로필 저장소를 둘 것인가.
- `MaximumNicknameBytes` 상수가 정의되어 있지 않다. `NicknameByteLength`가 `uint8`이므로 상한은
  최대 255 bytes이나 실제 정책값이 없다.

### 2.4 2.2와 2.3의 통합 해소안

로그인 패킷 1쌍으로 두 블로커를 함께 해소할 수 있다. 번호는 Room 대역(1000~) 이전의 900번대를 제안한다.

```cpp
// PacketIdentifier
LoginRequest  = 900,   // C2S
LoginResponse = 901,   // S2C

// 뒤에 NicknameByteLength만큼 Nickname UTF-8 bytes가 이어진다.
struct C2SLoginRequestPrefix
{
    PacketHeader Header;
    uint8 NicknameByteLength;
};                                                    // 9 bytes

struct S2CLoginResponsePacket
{
    PacketHeader Header;
    PacketResultCode Result;
    uint64 PlayerIdentifier;
};                                                    // 18 bytes
```

## 3. 필드 부족 항목

| 대상 | 부족한 필드 | 증상 | 제안 |
|---|---|---|---|
| `RoomSummaryPrefix` | `IsPrivateRoom`, `GameModeIdentifier` | 목록에서 자물쇠 표시 불가. 비밀번호 입력 창을 띄울지 분기 불가하여 일단 참가를 시도하고 `PasswordMismatch`를 받아야 알 수 있다 | `uint8` 2개 추가 (12 → 14 bytes) |
| `S2CRoomJoinResponsePrefix` | `RoomTitleByteLength`, `IsPrivateRoom`, `GameModeIdentifier`, `RoomState` | 방씬 상단에 방 제목 표시 불가. 목록을 거치지 않는 직접 입장·재접속 경로에서 화면이 비어 보인다 | 접미 가변 payload로 제목 추가 |
| `PlayerSummaryPrefix`, `BroadRoomJoinNotificationPrefix` | `SkinIdentifier` | 참가 시점에 다른 참가자의 스킨을 알 수 없다 | `uint32 SkinIdentifier` 추가 |
| 스킨 변경 | 응답·알림 패킷 자체가 없음 | `C2SPlayerSkinChangeRequestPacket`(1019)만 존재하여 변경 결과가 누구에게도 전파되지 않는다 | `PlayerSkinChangeResponse = 1022`, `PlayerSkinChangeNotification = 1023` 신설 |
| `ReasonCode` | 값 의미를 정의한 enum 없음 | `BroadRoomLeaveNotification`, `BroadRoomDeletedNotification`, `BroadPlayerKickNotification` 3곳에서 `uint16`으로 운반하나 해석 규칙이 없어 안내 문구를 만들 수 없다 | `LeaveReasonCode` 신설 (SelfLeave / Kicked / Disconnected / RoomClosed / HostLeft) |

### 3.1 결과 코드 해상도

`PacketResultCode`의 `InvalidRoomTitle`(15)과 `InvalidPassword`(16)이 서버 `SettingRoomResult` 7종
(`EmptyRoomTitle`, `RoomTitleTooLong`, `InvalidRoomTitleCharacter`, `PasswordRequired`, `PasswordTooLong`,
`InvalidPasswordCharacter`, `PublicRoomPasswordNotAllowed`)을 2개로 축약한다.

방 만들기 화면에서 입력 필드 옆에 원인별 안내를 표시하려면 세분화가 필요하다.
축약을 유지한다면 클라이언트가 같은 검증 규칙을 중복 구현해 전송 전에 걸러야 한다.

## 4. 방 제목·비밀번호 정책이 UI에 거는 제약

`Room.cpp`의 실제 검증 로직은 다음과 같다. 이 제약은 클라이언트 입력 필드에 그대로 반영해야 한다.

| 항목 | 규칙 | 근거 |
|---|---|---|
| 방 제목 허용 문자 | **영문 대소문자와 공백만** | `Room.cpp:121-133` |
| 방 제목에 한글 | **불가** (`InvalidRoomTitleCharacter`) | 〃 |
| 방 제목에 숫자 | **불가** | 〃 |
| 방 제목 길이 | 1~20자 | `Room::MaxRoomTitleLength` |
| 비밀번호 허용 문자 | 출력 가능한 ASCII(`!` ~ `~`) | `Room.cpp:146-152` |
| 비밀번호 길이 | 1~20자 | `Room::MaxPasswordLength` |

허용 문자가 ASCII로 한정되어 있으므로 패킷의 `MaximumRoomTitleBytes = 20`과 서버의 20자 검증은
실제로 일치한다. 길이 단위 불일치 문제는 없다.

- 확인 필요: 한글 방 제목을 지원하지 않는 것이 제품 결정인지, 검증 로직의 임시 상태인지.
  한국어 사용자 대상 게임에서 영문 전용 방 제목은 눈에 띄는 제약이다.
- 확인 필요: 숫자 불허가 의도인지 누락인지. `Room 1`, `2번방` 같은 흔한 입력이 모두 거부된다.
- 지원하기로 한다면 허용 문자 확장과 함께 `MaximumRoomTitleBytes`를 바이트 기준으로 재산정해야 한다
  (한글 1자 = UTF-8 3 bytes).

## 5. 클라이언트 UI 계층 계약

`Client/Docs/UI_DEVELOPMENT_RULES.md` 4절과 현재 `UIManager` 구현을 기준으로 한다.

### 5.1 레이어 배정

| 화면 | 파생 클래스 | 근거 |
|---|---|---|
| 로비 (방 목록) | `UI_Lobby : UIWindow` | 열고 닫는 일반 화면 |
| 대기실 | `UI_WaitingRoom : UIWindow` | 〃 |
| 방 만들기 입력 | `UIModal` | 반드시 응답해야 하는 화면 |
| 비밀번호 입력 | `UIModal` | 〃 |
| 강퇴 확인 | `UIModal` | 〃 |
| 실패 결과 안내 | `UIToast` | 짧은 알림 (`RoomFull`, `PasswordMismatch` 등) |
| 요청 응답 대기 | `UISystem` (기존 `UI_Loading` 재사용) | 항상 최상단 |

`eUILayer.Window`를 선택하면 `UIManager.GetLayerRoot()`가 `UIRoot.WindowRoot` 아래로 자동 부모화한다.
표시 순서를 `SetAsLastSibling()`으로 직접 조작하지 않는다.

### 5.2 반복 행은 UIBase 파생으로 만들지 않는다

`UIManager._registeredViewsMap`이 `Dictionary<Type, UIBase>`이며 `Register()`는 동일 타입 재등록 시
예외를 발생시킨다. 따라서 개수가 가변인 행을 `UIBase` 파생으로 만들면 두 번째 등록에서 실패한다.

| 대상 | 대응 패킷 | 구현 방식 |
|---|---|---|
| 로비·대기실 화면 | — | `UIWindow` 파생 + `RegisterAll` |
| 방 목록 행 | `RoomSummaryPrefix` × `RoomCount` | **순수 MonoBehaviour**, `UI_Lobby`가 직접 생성·풀링 |
| 참가자 슬롯 | `PlayerSummaryPrefix` × `PlayerCount` | 프리팹에 **6개 고정 배치** 후 enum 바인딩 |

참가자 슬롯을 고정 배치로 두는 근거는 `RoomTypes.h`의 `MaxRoomPlayerCount = 6`이다.
개수가 고정이면 `UIBase.Bind<T>()`의 자식 이름 기반 탐색을 그대로 사용할 수 있다.
방 목록은 개수가 가변이므로 `Bind<T>()` 대상이 아니다.

### 5.3 현재 EntryPoint 정리 대상

`LobbyEntryPoint`와 `WaitingRoomEntryPoint`는 현재 `SceneNavigationButtonFactory.Create(...FixedRoot)`로
버튼 GameObject를 `FixedRoot`에 직접 생성한다. 씬 이동 확인용 임시 코드이며 UI 프레임워크를 사용하지 않는다.

정식 구현은 `MainMenuEntryPoint`, `InGameEntryPoint`, `PhaseController`가 공유하는 절차를 따른다.

```text
프리팹 생성 → services.UI.RegisterAll(new List<UIBase> { view }) → services.UI.Open<T>()
OnDestroy: 이벤트 해제 → Unregister(view) → Destroy(view.gameObject)
```

`UIManager.Clear()`는 `AppServices.Dispose()`에서만 호출된다. 씬 단위 정리는 EntryPoint 책임이며,
정리하지 않으면 다음 씬에서 동일 타입 재등록 예외가 발생한다.

### 5.4 착수 전 확정이 필요한 미완성 구조

| 파일 | 현재 상태 | 문제 |
|---|---|---|
| `Core/IDs/UIId.cs` | 빈 `struct` | UI 식별을 Type으로 할지 UIId로 할지 미결. 지금 Type 기반으로 붙이면 전환 시 전면 재작성 |
| `UI/Runtime/Registry/UIRegistry.cs` | 빈 `class` | 역할 미정 |
| `UI/Runtime/Navigation/WindowOrderManager.cs` | 빈 `class` | `UIManager._windowOrder` + `UpdateZOrder()`와 **중복 설계** |
| `UI/Views/MainMenuView.cs` | 빈 `class` | 실제로는 `UI_StartBG`를 사용. 미사용 |

### 5.5 스레드 경계

대기실은 입장·퇴장·준비·방장 변경·강퇴 알림이 비동기로 유입되는 화면이다.
수신 스레드에서 `UIManager.Open<T>()`나 `GameObject.SetActive()`를 직접 호출하지 않는다.
모든 갱신은 기존 `Infrastructure/Network/TCP/MainThreadMessageQueue`를 경유한다.

## 6. 결정 필요 항목

| 번호 | 항목 | 결정 주체 | 선행 관계 |
|---:|---|---|---|
| 1 | 패킷 헤더 크기·바이트 순서 통일 | 역할 A + 클라이언트 | 나머지 전부의 선행 |
| 2 | `RequestId` 폐기 여부와 요청·응답 대응 방식 | 역할 A + 클라이언트 | 1에 종속 |
| 3 | 로그인 패킷(900/901) 도입 여부 | 역할 A + 역할 B | 대기실 착수의 선행 |
| 4 | 닉네임 보유 주체와 `MaximumNicknameBytes` | 역할 B | 3과 함께 |
| 5 | `RoomSummaryPrefix`에 `IsPrivateRoom` 추가 | 역할 B | 로비 착수의 선행 |
| 6 | `ReasonCode` enum 정의 | 역할 B | 대기실 안내 문구 |
| 7 | 스킨 응답·알림 패킷과 `SkinIdentifier` 필드 | 역할 B | 후순위 가능 |
| 8 | 결과 코드 세분화 여부 | 역할 B | 후순위 가능 |
| 9 | 방 제목 한글·숫자 허용 여부 | 제품 요구사항 담당 | 로비 입력 필드 |
| 10 | `UIId` 기반 전환 여부 | 클라이언트 | UI 착수의 선행 |

## 7. 권장 진행 순서

1. 1번·2번을 확정하고 한쪽 코덱을 폐기한다.
2. 3번·4번으로 로그인 패킷을 추가하고, 클라이언트가 자신의 `PlayerId`를 보유하게 한다.
3. 10번을 확정한다.
4. 5번·6번 필드를 추가한다.
5. `UI_Lobby`, `UI_WaitingRoom`을 `UIWindow` 파생으로 신설하고 `SceneNavigationButtonFactory` 임시 코드를 제거한다.
6. 7번·8번·9번은 화면이 동작한 뒤 반영한다.

## 8. 검증 기준

- 클라이언트와 서버가 동일 패킷을 왕복하여 `PacketResultCode.Success`를 수신한다.
- 참가자 6명 기준으로 입장·퇴장·준비·방장 위임·강퇴가 모든 클라이언트에서 동일 순서로 반영된다.
- 자신이 강퇴 대상일 때 로비로 복귀하고, 아닐 때 목록에서만 제거된다.
- 씬을 로비 → 대기실 → 로비로 2회 이상 왕복해도 UI 재등록 예외가 발생하지 않는다.
- 방 제목 입력에 한글·숫자를 넣었을 때 전송 전에 클라이언트가 차단하거나, 서버 실패 코드를 안내로 표시한다.

## 9. 확인된 사실 기록

- `RoomPacket.h`의 `static_assert` 24건은 모두 실제 구조체 크기와 일치한다. 패딩 문제는 없다.
- `PacketHeader.size`가 `uint16`이므로 단일 패킷 상한은 65535 bytes다.
  방 요약 1건이 최대 32 bytes(12 + 제목 20)이므로 목록 응답은 약 2000건에서 상한에 도달한다.
  `RoomCount`가 `uint16`이라 필드 폭보다 패킷 크기 상한이 먼저 걸린다. 페이지네이션은 현재 정의에 없다.


## 10. 갱신 이력 (2026-08-28 재검증)

### 10.1 확정된 Wire 계약

`CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md`로 2절에서 미정이라 지적한 항목이 모두 확정되었다.

| 항목 | 확정값 |
|---|---|
| `size` | 헤더를 포함한 **전체 패킷 크기** |
| 바이트 순서 | Little Endian |
| 요청 `sequence` | 0이 아닌 값. **응답이 같은 값을 그대로 반환** |
| Broad 알림 `sequence` | 0 |
| `RequestId` | 두지 않음 (클라이언트 Magic/Version/Flags와 함께 폐기) |

### 10.2 클라이언트 반영 결과

`Client/Assets/Game/Infrastructure/Network/` 아래를 교체했다.

- `Protocol/PacketModels.cs` — `PacketId`, `PacketResultCode`, `RoomState`, `LeaveReasonCode`
- `Protocol/PacketCodec.cs` — Little Endian 8바이트 헤더, `size` = 전체 프레임
- `Protocol/PacketBuffers.cs` — `PacketReader` / `PacketWriter` (길이 접두 UTF-8)
- `Protocol/NetworkWireLog.cs` — 통합 디버깅용 hex dump 토글
- `Payloads/LobbyRoomMessages.cs`, `Payloads/LobbyRoomCodecs.cs` — 패킷 26종 메시지·코덱
- `Requests/NetworkRequestManager.cs` — `sequence`를 키로 요청·응답 대응
- `TCP/TcpNetworkClient.cs` — `sequence` 기반 분기, 미등록 패킷 번호는 경고 후 건너뜀

미등록 패킷 번호에서 예외를 던지지 않는 것은 의도한 것이다. 서버가 패킷을 추가할 때마다
클라이언트 세션이 끊기면 두 역할이 병렬로 작업할 수 없다. 프레임은 `size`만큼 이미 소비하므로
건너뛰어도 스트림 동기는 유지된다.

### 10.3 검증 결과

서버 헤더를 기계적으로 대조했다.

| 검사 | 결과 |
|---|---|
| `PacketIdentifier` 26개 값 | 일치 |
| `PacketResultCode` 20개 값 | 일치 |
| `RoomState`, `LeaveReasonCode` | 일치 |
| 문자열 byte 상한 3종 | 일치 |
| 구조체 25개의 **필드 순서와 폭** | 일치 |
| 고정 크기 패킷 26개 프레임 크기 vs `static_assert` | 일치 |
| 한글 20자 방 제목 왕복 / 21자 거부 | 통과 |
| TCP 스트림 분할 수신 프레이밍 | 통과 |
| Assembly-CSharp 전체 컴파일 | 에러 0 |

### 10.4 남은 작업

1. **서버 패킷 수신 처리가 아직 없다.** `ClientSession::OnRecv`는 받은 바이트를 그대로
   반송하는 에코이고 `RoomPacket.cpp`, `LoginPacket.cpp`는 include만 있다. 도메인
   (`Room`, `Player`, `RoomManager`)은 준비되어 있으므로 프레이밍과 핸들러 연결이 남았다.
2. `UIId` 도입 여부 확정 (5.4절). 로비·대기실 UI 착수의 선행 조건이다.
3. 클라이언트가 로그인 요청을 실제로 보내고 `PlayerIdentifier`를 세션 상태로 보관하는 코드.
