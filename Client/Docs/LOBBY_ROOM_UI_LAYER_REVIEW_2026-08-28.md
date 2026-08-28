# 로비·대기실 UI 계층 검토 (2026-08-28)

로비·대기실 화면을 `UI_WINDOW` 계층에 생성한다는 전제로, 현재 클라이언트 UI 프레임워크
(`UIRoot`, `UIManager`, `UIBase`)에 비춰 검토한 결과다.

- 기준 문서: `Client/Docs/UI_DEVELOPMENT_RULES.md`
- 패킷 계약 갭은 별도 문서로 분리: `Server/Server/Packets/LOBBY_ROOM_INTEGRATION_GAP_2026-08-28.md`

## 1. 현재 두 씬은 UI 프레임워크를 사용하지 않는다

`LobbyEntryPoint`와 `WaitingRoomEntryPoint`는 둘 다 아래와 같이 버튼 GameObject를
`FixedRoot`에 직접 만들어 붙인다.

```csharp
_nextButton = SceneNavigationButtonFactory.Create(services.UI.Root.FixedRoot);
```

씬 이동 확인용 임시 코드이며 `UIBase` 파생도 아니고 `UIManager`에 등록되지도 않는다.
Window 계층으로 가려면 이 경로를 걷어내고, `MainMenuEntryPoint`·`InGameEntryPoint`·
`PhaseController`가 공유하는 절차를 따른다.

```text
프리팹 생성 → services.UI.RegisterAll(new List<UIBase> { view }) → services.UI.Open<T>()
OnDestroy: 이벤트 해제 → Unregister(view) → Destroy(view.gameObject)
```

`eUILayer.Window`를 반환하면 `UIManager.GetLayerRoot()`가 `UIRoot.WindowRoot` 아래로
자동 부모화하므로, 부모를 직접 지정하지 않는다.

`UIManager.Clear()`는 `AppServices.Dispose()`(앱 종료)에서만 호출된다.
**씬 단위 정리는 EntryPoint 책임이며, 정리하지 않으면 다음 씬에서 동일 타입 재등록 예외가 발생한다.**

## 2. 가장 주의할 제약 — UIManager는 타입당 인스턴스 1개다

`UIManager._registeredViewsMap`이 `Dictionary<Type, UIBase>`이고, `Register()`는 동일 타입을
두 번 등록하면 예외를 던진다. 따라서 **개수가 가변인 행을 `UIBase` 파생으로 만들면 안 된다.**

| 대상 | 대응 패킷 | 구현 방식 |
|---|---|---|
| 로비 화면 | — | `UI_Lobby : UIWindow` + `RegisterAll` |
| 대기실 화면 | — | `UI_WaitingRoom : UIWindow` + `RegisterAll` |
| 방 목록 행 | `RoomSummaryPrefix` × `RoomCount` | **순수 MonoBehaviour**. `UI_Lobby`가 직접 생성·풀링 |
| 참가자 슬롯 | `PlayerSummaryPrefix` × `PlayerCount` | 프리팹에 **6개 고정 배치** 후 enum 바인딩 |

참가자 슬롯을 고정 배치로 두는 근거는 `RoomTypes.h`의 `MaxRoomPlayerCount = 6`이다.
개수가 고정이면 `UIBase.Bind<T>()`를 그대로 쓸 수 있다.

`Bind<T>(typeof(eTexts))`는 `Utils.FindChild(gameObject, names[i], true)`로 **자식 GameObject
이름을 문자열 탐색**하는 방식이라, 런타임에 동적으로 만들어지는 목록 행에는 애초에 적용할 수 없다.
방 목록 행이 순수 MonoBehaviour여야 하는 두 번째 이유다.

## 3. 레이어 배정

로비·대기실 본체만 Window이고, 입력을 받는 부수 화면은 Window가 아니다.

| 화면 | 파생 클래스 | 근거 |
|---|---|---|
| 로비 (방 목록) | `UI_Lobby : UIWindow` | 열고 닫는 일반 화면 |
| 대기실 | `UI_WaitingRoom : UIWindow` | 〃 |
| 방 만들기 입력 | `UIModal` | 반드시 응답해야 하는 화면 |
| 비밀번호 입력 | `UIModal` | 〃 |
| 강퇴 확인 | `UIModal` | 〃 |
| 실패 결과 안내 | `UIToast` | 짧은 알림 (`RoomFull`, `PasswordMismatch` 등) |
| 요청 응답 대기 | `UISystem` | 항상 최상단. 기존 `UI_Loading` 재사용 |

`UIWindow`는 `IPointerDownHandler`로 포커스를 요청하고 `UIManager`가 Z-order를 바꾼다.
전면 단일 창인 로비·대기실에서는 의미가 없지만 해롭지도 않으므로 그대로 둔다.
표시 순서를 `SetAsLastSibling()`으로 직접 조작하지 않는다.

## 4. 착수 전 확정이 필요한 미완성 구조

| 파일 | 현재 상태 | 문제 |
|---|---|---|
| `Core/IDs/UIId.cs` | 빈 `struct` | UI 식별을 Type으로 할지 UIId로 할지 미결. 지금 Type 기반으로 붙였다가 전환하면 전면 재작성 |
| `UI/Runtime/Registry/UIRegistry.cs` | 빈 `class` | 역할 미정 |
| `UI/Runtime/Navigation/WindowOrderManager.cs` | 빈 `class` | `UIManager._windowOrder` + `UpdateZOrder()`와 중복 설계 |
| `UI/Views/MainMenuView.cs` | 빈 `class` | 실제로는 `UI_StartBG`를 사용. 미사용 |

Z-order는 이미 `UIManager` 내부에서 동작하므로 `WindowOrderManager`는 채울지 지울지 결정이
필요하다. **`UIId` 도입 여부는 로비·대기실 UI를 붙이기 전에 확정해야 한다.**

## 5. 스레드 경계

대기실은 입장·퇴장·준비·방장 변경·강퇴 알림이 비동기로 유입되는 화면이다.
수신 스레드에서 `UIManager.Open<T>()`나 `GameObject.SetActive()`를 직접 호출하지 않는다.
모든 갱신은 기존 `Infrastructure/Network/TCP/MainThreadMessageQueue`를 경유한다.

## 6. 패킷 정의가 UI 구현을 막는 지점

`Server/Server/Packets/LOBBY_ROOM_INTEGRATION_GAP_2026-08-28.md`의 갭을 UI 관점으로 옮긴 것이다.

| 패킷 쪽 결손 | UI에서 나타나는 증상 |
|---|---|
| 내 `PlayerId` 확보 | **해소됨** — `LoginResponse`(901)의 `PlayerIdentifier`가 자기 ID다. 내 슬롯 판별, 방장 여부, 강퇴 대상 판정 모두 가능 |
| 비밀방 표시 | **해소됨** — `RoomSummaryPrefix`에 `IsPrivateRoom` 추가(14 bytes). 자물쇠 표시와 비밀번호 `UIModal` 분기 가능 |
| 퇴장 사유 | **해소됨** — `LeaveReasonCode` 0~4 확정. `UIToast` 문구 분기 가능 |
| 스킨 | **해소됨** — `PlayerSummaryPrefix`에 `SkinIdentifier` 추가 + 응답/알림(1022/1023) 신설 |
| 대기실 상단 방 제목 | **해소됨** — `S2CRoomJoinResponsePrefix` 32 bytes + 제목 payload |
| 결과 코드 해상도 | **해소됨** — `PacketResultCode` 19~25로 세분화. `UIModal` 인라인 에러를 원인별로 표시 가능 |

### 방 만들기 입력 필드 제약

2026-08-28 서버 커밋(`f49eb6b`)으로 규칙이 바뀌었다. `UIModal` 입력 필드에 그대로 걸어
전송 전에 차단하거나, 서버 실패 코드를 안내로 표시한다.

| 입력 | 허용 문자 | 길이 | 근거 |
|---|---|---|---|
| 방 제목 | 한글 · 영문 · 숫자 · 공백 | 1~20자 (UTF-8 60 bytes) | `Room.cpp` ValidateRoomTitle |
| 닉네임 | 한글 포함, 제어 문자 불가 | 1~20자 (UTF-8 60 bytes) | `CLIENT_ROOM_DATA_CONTRACT` 2절 |
| 비밀번호 | **영문 대소문자와 숫자만** | 1~20자 (20 bytes) | `Room.cpp` ValidatePassword |

한글 방 제목은 이제 허용된다. 반대로 **비밀번호는 특수문자가 거부되도록 좁아졌으므로**
(이전에는 출력 가능한 ASCII 전체) 입력 필드 검증을 반드시 갱신해야 한다.

길이 제한은 문자 수(20)와 byte 수(60)가 별개다. 클라이언트는 입력 단계에서 문자 수로 막고,
전송 시 UTF-8 byte 수로 다시 검증한다 — `PacketWriter.WriteUtf8WithLength`가 상한 초과를
잘라내지 않고 예외로 막는다(잘라내면 한글 경계가 깨져 서버가 `InvalidPacket`으로 끊는다).

## 7. 권장 착수 순서

1. `UIId` 도입 여부를 확정한다 (4절).
2. 로그인 패킷으로 클라이언트가 자신의 `PlayerId`를 보유하게 한다 (6절 첫 행).
3. `UI_Lobby`, `UI_WaitingRoom`을 `UIWindow` 파생으로 신설한다.
4. `SceneNavigationButtonFactory`와 두 EntryPoint의 임시 버튼 코드를 제거한다.
5. 방 목록 행은 순수 MonoBehaviour로, 참가자 슬롯은 프리팹 6개 고정으로 만든다.
6. `UIModal` 3종(방 만들기 / 비밀번호 / 강퇴 확인)과 `UIToast`를 붙인다.

## 8. 검증 기준

- 씬을 로비 → 대기실 → 로비로 2회 이상 왕복해도 동일 타입 재등록 예외가 발생하지 않는다.
- 방 목록 행이 20개 이상일 때도 `UIManager`에 등록되는 뷰는 `UI_Lobby` 하나뿐이다.
- 모든 UI 갱신이 메인 스레드에서 일어난다 (수신 스레드 직접 호출 없음).
- `UIWindow` 파생 화면이 `WindowRoot` 아래에 생성된다 (Hierarchy에서 확인).
