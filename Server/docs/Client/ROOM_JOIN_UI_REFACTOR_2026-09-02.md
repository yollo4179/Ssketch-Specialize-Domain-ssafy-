# 방 참가 UI 리팩터링

## 목적

- 방 참가 화면을 `UIManager`가 관리하는 독립 `UIWindow`로 분리한다.
- 기존 방 생성 화면도 `UIManager`가 관리하는 독립 `UIWindow`로 분리한다.
- 비밀방 비밀번호 입력을 `UIModal`로 분리한다.
- 고정 UI 자식은 이름과 enum을 일치시켜 바인딩한다.
- 방 목록 행만 가변 개수의 순수 `MonoBehaviour` 프리팹으로 동적 생성한다.
- 첫 번째 행의 상단 이탈과 행 겹침을 제거한다.

## UI 계층과 소유권

| 대상 | 타입 | 관리 방식 |
|---|---|---|
| 시작 메뉴 | `UI_StartBG : UIWindow` | `MainMenuEntryPoint`가 등록·해제 |
| 방 생성 창 | `UI_CreateRoom : UIWindow` | `MainMenuEntryPoint`가 등록·해제 |
| 방 참가 창 | `UI_RoomJoin : UIWindow` | `MainMenuEntryPoint`가 등록·해제 |
| 비밀번호 입력 | `UI_RoomPasswordModal : UIModal` | `MainMenuEntryPoint`가 등록·해제 |
| 방 목록 행 | `UI_StartRoomRow : MonoBehaviour` | `UI_RoomJoin`이 생성·이벤트 해제·파괴 |

방 목록 행은 개수가 가변이므로 `UIBase`로 등록하지 않는다. `UIManager`가 타입당 하나의 인스턴스만 허용하는 구조상, 반복 행은 화면 UI와 달리 순수 `MonoBehaviour` 컴포넌트로 둔다.

## enum 이름 바인딩

### `UI_CreateRoom`

| 타입 enum | Hierarchy 이름 |
|---|---|
| `Buttons` | `CreateSubmitButton`, `CreateBackButton` |
| `Texts` | `CreateTitleLabel`, `PrivateRoomLabel`, `CreateStatusLabel`, `CreateSubmitLabel`, `CreateBackLabel` |
| `InputFields` | `CreateNicknameInput`, `RoomTitleInput`, `MaximumPlayersInput`, `GameModeInput`, `CreatePasswordInput` |
| `Toggles` | `PrivateRoomToggle` |

기존 `UI_StartRoomFlow`는 세 화면을 찾기 위한 참조 묶음만 유지한다. 고정 입력과 버튼을 직접 직렬화하지 않으며, 다른 UI 인스턴스 참조만 직렬화한다.

### `UI_RoomJoin`

| 타입 enum | Hierarchy 이름 |
|---|---|
| `Buttons` | `RefreshButton`, `BackButton` |
| `Texts` | `RoomListTitleLabel`, `RoomCountLabel`, `RefreshLabel`, `BackLabel` |
| `RectTransforms` | `RoomContent` |
| `ScrollRects` | `RoomScrollView` |

### `UI_RoomPasswordModal`

| 타입 enum | Hierarchy 이름 |
|---|---|
| `Buttons` | `PasswordSubmitButton`, `PasswordCancelButton` |
| `Texts` | `PasswordRoomLabel`, `PasswordSubmitLabel`, `PasswordCancelLabel` |
| `InputFields` | `PasswordInput` |

두 UI 모두 `Bind<T>()` → 필드 캐싱 → 연결 검증 → 표시 설정 → 코드 리스너 등록 순서를 지킨다. Inspector의 `Button.onClick` 목록은 비워 둔다.

## 방 목록 행

1920×1080 기준 방 참가 창은 1120×820, 목록 영역은 1020×530으로 구성한다. 행은 높이 90이며 다음 형태로 가로 배치한다.

```text
┌──────────────────────────────────────────────────────────────────┐
│ 방 제목 [비밀방]                                  ┌──────────┐ │
│ 방장 · 현재/최대 인원 · 모드 · 상태               │   참가   │ │
└───────────────────────────────────────────────────┴──────────┴─┘
```

- 비밀방 전용 자물쇠 이미지가 없으므로 방 제목 옆에 `[비밀방]` 텍스트를 표시한다.
- 공개방은 별도 경고 문구를 붙이지 않는다.
- 모드 이름 계약이 아직 없으므로 ID 0은 `기본 모드`, 나머지는 `모드 #N`으로 표시한다.
- `Waiting`이 아니거나 정원이 가득 찬 행의 참가 버튼은 비활성화한다.
- 비밀방 행의 참가 버튼은 즉시 참가 요청을 보내지 않고 비밀번호 모달을 연다.

## 스크롤과 겹침 방지

- 행 프리팹 루트의 임의 좌표를 제거하고 상단 피벗으로 고정한다.
- `LayoutElement.preferredHeight`와 행 높이를 모두 90으로 맞춘다.
- `VerticalLayoutGroup`은 자식 높이를 제어하고 강제 확장은 하지 않으며 간격은 12로 둔다.
- `RoomContent`는 상단 앵커와 상단 피벗을 사용한다.
- `ScrollRect.MovementType`은 `Clamped`로 설정해 목록이 탄성으로 아래로 밀리지 않게 한다.
- 목록 갱신 후 레이아웃을 강제 계산하고 `verticalNormalizedPosition = 1`로 첫 행 상단을 표시한다.

## RoomList 데이터 계약 확장

기존 `RoomSummaryPrefix`에는 방장 닉네임이 없었다. UI에서 값을 추측하지 않도록 각 방 항목의 방 제목 뒤에 다음 데이터를 추가한다.

```text
RoomSummaryPrefix(14)
→ RoomTitleUtf8
→ HostNicknameByteLength(uint8)
→ HostNicknameUtf8
```

서버는 현재 방장의 `Player`에서 닉네임을 읽어 응답하고, 클라이언트 `RoomSummary.HostNickname`이 이를 보관한다. 상세 계약은 [클라이언트 Lobby/WaitingRoom 데이터 계약](../Packets/CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md)을 따른다.

## 이벤트 흐름

```text
행의 참가 버튼
→ UI_StartRoomRow.JoinRequested
→ UI_RoomJoin.JoinRequested
→ MainMenuEntryPoint
→ 공개방: RoomService.JoinAsync
→ 비밀방: UIManager.Open<UI_RoomPasswordModal>()
→ 비밀번호 제출 후 RoomService.JoinAsync
```

뒤로 가기는 `UI_RoomJoin.BackRequested`를 EntryPoint가 받아 비밀번호 모달과 방 참가 창을 닫고 시작 화면을 다시 연 뒤 서버 연결을 종료한다.
