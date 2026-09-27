# 방 만들기·방 목록 UI 제작 명세 (DayTheme)

이 문서는 시작 화면에서 열리는 **방 만들기 창**, **방 목록 창**, **비밀번호 모달**
세 화면의 소유 문서다. `Docs/UI/MAIN_PAGE_UI.md`는 좌측 메뉴와 배경까지만 다루고,
이 세 화면의 구조·문구·데이터 바인딩은 여기서 정한다.

- 기준 규칙: `Docs/UI_DEVELOPMENT_RULES.md` (레이어, enum 바인딩, 이름, 리스너 해제)
- 와이어 계약: 저장소 루트 `PACKET_SPEC.md` (**코드보다 우선**)
- 게임 규칙: `Docs/Project/Design/GAMEPLAY_SPEC.md` (4인 세션, 기본 3라운드, 1/5라운드 선택 가능)
- 아트 원본: `Client/Art/UI/Export/DayTheme/` (같은 폴더 `README.md`에 임포트 규칙)
- **디자인 킷: `Client/Art/UI/Mockups/daytime-ui-component-kit-v11.md`** — 색, 컴포넌트
  상태, 화면 동작의 기준. 이 문서와 킷이 어긋나면 킷을 따르고 이 문서를 고친다.
- **최종 기준 시안(v3 정정본):** `Docs/UI/References/room-create-target.webp`,
  `room-list-target.webp`, `room-password-target.webp`. `Art/UI/Mockups/`의 v10 PNG 3장은
  **수정 전 현재 상태 참고용**이며 목표 시안으로 사용하지 않는다.

킷의 `현재 접속자` 제외 규정을 따라 접속 인원 표시는 이 작업 범위에 넣지 않는다.

### 색 토큰

| 용도 | 값 |
|---|---|
| 기본 글자 | `#3A2A1A` |
| 주요 강조 (크레용) | `#C8452F` |
| 대기 중 칩 | `#C8D8A9` + 어두운 갈색 글자 |
| 게임 중 칩 | `#D7A397` + 짙은 붉은색 글자 |
| 모달 배경 딤 | `rgba(74, 70, 64, 0.60)` |
| 비활성 | RGB 70~80%, Alpha 55~65% |

## 1. 범위

| 하는 것 | 하지 않는 것 |
|---|---|
| `UI_CreateRoom`, `UI_RoomJoin`, `UI_RoomPasswordModal`의 레이아웃·입력 방식·문구 교체 | 좌측 메뉴 재배치, 닉네임 카드, 배경 (`MAIN_PAGE_UI.md` 소관) |
| 방 목록 행 컴포넌트(`UI_StartRoomRow`) 재구성 | 씬 전환 흐름과 `MainMenuEntryPoint`의 연결 구조 |
| DayTheme PNG 임포트와 9-slice 설정 | UI 화면 세 개 밖의 패킷 변경 |
| 방 코드 검색 — 1단계 클라이언트 필터(§5.4.1) | 코드로 직접 참가하는 새 요청 패킷 (§12.2) |
| **방 코드 6자리 발급 — 서버·와이어 포함** (§12) | 그 외 `Server/` 수정 — §3.1 |
| 클라이언트 검증을 서버 규칙에 맞추기 (§4.5) | 공통 UI 시스템 — 단, Esc 훅은 예외(§6.1) |

> **범위가 한 번 넓어졌다.** 2026-09-09, 서버 담당이 방 코드 건에 한해 서버 영역
> 수정을 허용했다. 그 작업만 §12에 따로 묶어 두고, 나머지 서버 파일은 손대지 않는다.

**기존 이벤트 시그니처를 유지한다.** `CreateRequested` / `BackRequested` /
`JoinRequested` / `RefreshRequested` / `CancelRequested`는 이름과 인자를 그대로 두고,
`MainMenuEntryPoint`의 직렬화 참조도 보존한다. 화면 안쪽만 바뀐다.

## 2. 화면 흐름

```text
좌측 메뉴 "게임 호스트"  → UI_CreateRoom(Window, 우측 세로 창) → CreateRequested
좌측 메뉴 "게임 참가"    → UI_RoomJoin(Window, 중앙 가로 창)
  ├ 공개 방 행 클릭 → JoinRequested
  └ 비밀 방 행 클릭 → UI_RoomPasswordModal(Modal) → JoinRequested(room, password)
```

**메뉴 이름과 GameObject 이름이 어긋난다. 바꾸지 않는다.** `MAIN_PAGE_UI.md` §6이
`UI_StartBG`의 버튼·텍스트 이름 변경을 금지하고, 씬·프리팹 바인딩이 여기 걸려 있다.

| 간판 문구 | GameObject / 이벤트 | 동작 |
|---|---|---|
| 게임 호스트 | `CreateRoomButton` → `CreateRoomScreenRequested` | 방 만들기 창 |
| 게임 참가 | `JoinRoomButton` → `JoinLobbyRequested` | **방 목록 창** |
| (화면에 없음) | `RandomJoinButton` → `RandomJoinRequested` | 랜덤 참가 — 꺼져 있다 |

**2026-09-10 변경.** develop이 간판을 일곱 장에서 **다섯 장**으로 줄이면서
`온라인 플레이`를 뺐고, 그러면 방 목록에 들어갈 길이 사라진다. 그래서 남은 참가 간판
(`게임 참가`)에 방 목록을 붙였다 — 목록에서 고르는 쪽이 방을 안 보고 바로 들어가는
랜덤 참가보다 시안에 맞는다.

그 결과 **랜덤 참가는 지금 화면에서 도달할 수 없다.** 기능과 이벤트는 그대로 남아
있으므로, 필요하면 방 목록 안에 버튼 하나를 두는 쪽이 자연스럽다(§8 남은 것).

### 2.1 방 만들기는 메인 메뉴를 닫지 않는다

킷 §5는 "방 만들기는 원본 로비를 축소하지 않고 오른쪽에 패널을 겹친다"고 하고 시안에도
좌측 메뉴와 패널이 함께 보인다. 현재 구현은 `UI_StartBG`를 닫지 않고
`UI_CreateRoom`만 위에 연다. 닫을 때도 메인 창을 다시 열 필요가 없다.

**방 목록도 같다(2026-09-10 확정).** 처음에는 게시판이 화면을 거의 덮으니 닫아도 된다고
적었는데, 실제로 띄워 보니 메인 화면이 사라져 허공에 게시판만 뜬 것처럼 보였다.
방 목록도 메인 화면 위에 겹친다. 네트워크 요청 중에는 메인 버튼이 잠기지만 목록 로딩
성공 시 즉시 `ShowMainMenu()`로 잠금을 해제한다. 목록을 닫을 때도 같은 복구를 반복해
로딩 문구와 비활성 상태가 뒤에 남지 않게 한다.

`MainMenuEntryPoint`의 **연결 구조는 그대로 두고 이 표시 동작만** 고친다.

### 2.2 닉네임 없을 때의 동작 — develop에서 이미 해결됨

이전 판에서 "닉네임이 없으면 세 버튼이 조용히 죽는다"고 적었는데, `6d7e3cf` 기준으로는
**틀린 서술이다.** `UI_StartBG.ApplyProfileNickname`이 이제 버튼을 눌리지 않게 만든다.

```csharp
_createButton.interactable = HasProfile;
_joinButton.interactable = HasProfile;
_randomJoinButton.interactable = HasProfile;
```

닉네임 간판도 메뉴에 그대로 있다(`select_nickname_v3.png`). 방 화면이 신경 쓸 것은
없다. `MainMenuEntryPoint`의 `HasNickname` 조기 반환은 이중 방어로 남는다.

## 3. 프로토콜 갭 — 먼저 합의해야 하는 것

시안의 항목 중 **와이어에 필드가 없는 것이 둘** 있다. `PACKET_SPEC.md` §1000/§1003
기준으로 `RoomCreateRequest`는 `maximumPlayers`, `gameModeIdentifier`,
`isPrivateRoom`, `roomTitle`, `password`만 싣고, `RoomSummary`도 같은 필드만 돌려준다.

| 시안 항목 | 와이어 상태 | 이 명세의 처리 |
|---|---|---|
| 라운드 1/3/5 | 필드 없음 | `gameModeIdentifier`에 라운드 수를 그대로 싣는다 (`1`, `3`, `5`). 목록 표시는 `{gameModeIdentifier}R` |
| 방 코드 검색 | 필드 없음 | `RoomListResponse`로 받은 목록을 **클라이언트에서 필터**한다. 검색 키는 `roomIdentifier`의 10진 문자열과 방 제목 부분 일치 |
| 인원 `n/4` | `maximumPlayers` 존재 | 생성 요청은 항상 `4`로 고정한다 (GAMEPLAY_SPEC "Four-player target session") |
| 대기 중 / 게임 중 | `state` 존재 | `Waiting`→대기 중, `Loading`/`Playing`/`Finished`→게임 중 |

### 3.1 서버 코드를 고쳐야 하는가 — **방 코드만 예외**

C++ 서버를 직접 읽고 확인했다. 아래 네 항목은 **`Server/` 아래 어떤 파일도 고치지
않는다.** 방 코드 6자리만 서버 담당의 허가를 받아 예외로 진행한다(§12).

| 확인한 것 | 서버 코드 | 결론 |
|---|---|---|
| 최대 인원 4 | `RoomTypes.h:19-20` — `MinRoomPlayerCount = 1`, `MaxRoomPlayerCount = 6`. `Room.cpp:19`에서 범위 검사 | 4는 통과. 변경 불필요 |
| 라운드를 `gameModeIdentifier`에 싣기 | `Room.cpp:63`이 그대로 저장(`m_gameModeIdentifier`)하고 `RoomHandler.cpp:227·852`가 응답·목록에 그대로 돌려준다. **검증 코드가 없다** | 1·3·5를 보내면 그대로 왕복한다. 변경 불필요 |
| 방 코드 검색 1단계 | 서버에 코드 개념 없음 | 클라이언트 필터라 서버 무관 |
| 나머지 | 표시·레이아웃 | 서버 무관 |

이 네 항목은 패킷 레이아웃(offset, 길이, id)을 하나도 건드리지 않으므로 코덱 양쪽
수정도 없다. **방 코드 2단계만 레이아웃을 바꾸며, 그 범위는 §12에 가둔다.**

### 3.2 다만 `gameModeIdentifier`에는 이미 다른 용도가 붙어 있다

게임 시작 때 서버가 이 값을 **씬 번호로 그대로 내보낸다.**

```cpp
// Server/Server/Handler/Room/RoomHandler.cpp:1534
notification.SceneIdentifier = room->GetGameModeIdentifier();
```

지금은 문제가 되지 않는다. 클라이언트가 이 값을 **무시하고** 항상 인게임으로 가기
때문이다.

```csharp
// WaitingRoomEntryPoint.cs:187
private void OnGameStarted(GameStartInfo info)
{
    WorldSeed.Bind(info.RandomSeed);
    _sceneFlow.Load(eSceneId.InGame);   // info.SceneId를 쓰지 않는다
}
```

하지만 `eSceneId`는 `Start(0) / Loading(1) / Lobby(2) / WaitingRoom(3) / InGame(4) /
Ending(5)`이라 **라운드 값 3과 5가 `WaitingRoom`·`Ending`과 정확히 겹친다.** 나중에
누군가 `info.SceneId`를 존중하도록 고치면 5라운드 방은 게임 시작에서 엔딩 씬으로 간다.
값이 유효해 보여서 조용히 잘못 도는, 눈으로 못 잡는 종류다.

**서버 코드를 고치지 않되 이 사실은 서버 담당에게 알리고 `PACKET_SPEC.md`에 적는다.**
`PACKET_SPEC.md`는 저장소 루트의 와이어 계약 문서이고 C++ 코드가 아니므로, 문서만
고치는 것은 서버를 건드는 일이 아니다. 다만 **필드 의미를 바꾸는 합의**이므로 혼자
적지 말고 서버 담당의 확인을 받는다.

합의가 늦어지면 두 가지 선택지가 있다.

1. 그대로 1·3·5를 보낸다 — 오늘은 동작하고, 위 위험을 문서에 남긴다. (권장)
2. `info.SceneId`를 존중하는 코드가 생길 때를 대비해 `103`·`105`처럼 `eSceneId` 범위
   밖 값을 보낸다 — 잘못 쓰이면 조용히 엔딩으로 가는 대신 `SceneCatalog`가 예외를
   던져 **크게 실패한다.** 대신 `{n}R` 표시에서 100을 빼는 규칙이 붙어 지저분하다.

어느 쪽이든 **클라이언트만 고친다.**

## 4. 방 만들기 창 (`UI_CreateRoom`, `UIWindow`)

시안 기준: 우측 세로 창, 배경 `window_create_room_blank.png`.

### 4.1 구성

| 행 | 컨트롤 | 스프라이트 |
|---|---|---|
| 머리말 | `게임 호스트` / `방 만들기` 2단 라벨 | 없음 |
| 방 이름 | `TMP_InputField` | `input_paper_blank.png` (Sliced) |
| 라운드 선택 | 좌우 화살표 선택기 (`1라운드` / `3라운드` / `5라운드`) | `selector_paper_arrows_blank.png` (Sliced) |
| 공개 여부 | 좌우 화살표 선택기 (`공개` / `비공개`) | 같음 |
| 비밀번호 | `TMP_InputField` (`ContentType.Password`) | `input_paper_blank.png` |
| 하단 버튼 | `뒤로 가기` / `방 만들기`를 나란히 배치. 생성 버튼에 `icon_play.png` | `button_wood_*.png` |
| 상태 | 에러·진행 문구 라벨 | 없음 |

- 1920×1080 Canvas 기준 창은 약 **1056×950.4**다. 글자 크기는 유지한 채 네 줄 입력과
  하단 버튼의 여백을 넓혔으며 좌측 메뉴는 가리지 않는다.
- 방 이름·라운드·공개 여부·비밀번호의 컨트롤 슬롯은 모두 `x=0.32~0.96`을 사용한다.
  입력칸 자식에 별도 축소 비율을 겹쳐 적용하지 않고 네 컨트롤의 좌우 끝을 통일한다.

### 4.2 바인딩 enum

`UI_DEVELOPMENT_RULES.md` §5에 따라 자식 GameObject 이름과 정확히 일치시킨다.

```csharp
private enum Buttons     { CreateSubmitButton, CreateBackButton,
                           RoundPrevButton, RoundNextButton,
                           VisibilityPrevButton, VisibilityNextButton }
private enum Texts       { CreateHeaderLabel, CreateTitleLabel,
                           RoomNameFieldLabel, RoundFieldLabel,
                           VisibilityFieldLabel, PasswordFieldLabel,
                           CreateSubmitLabel, CreateBackLabel,
                           CreateStatusLabel }
private enum InputFields { CreateNicknameInput, RoomTitleInput, CreatePasswordInput }
private enum Images      { CreatePasswordInput, PasswordLockIcon,
                           RoomTitleErrorBorder, PasswordErrorBorder }
```

- 기존 `MaximumPlayersInput`, `GameModeInput`, `PrivateRoomToggle`, `PrivateRoomLabel`은
  **제거**한다. 최대 인원은 4 고정, 라운드와 공개 여부는 선택기가 대체한다.
- `CreateNicknameInput`은 지금처럼 비활성 상태로 남긴다 (프로필 닉네임 경로 유지).
- `CreateBackButton`은 실행 피드백에 따라 표시한다. `방 만들기` 버튼 왼쪽에 나란히 두고
  `BackRequested`를 발생시킨다. 서버 요청 중에도 취소할 수 있도록 계속 활성이다.

### 4.3 선택기 컴포넌트

`Assets/Game/UI/Runtime/UIOptionSelector.cs` (신규, `MonoBehaviour`)

```csharp
public sealed class UIOptionSelector : MonoBehaviour
{
    public event Action<int> ValueChanged;   // 선택 인덱스
    public void Configure(IReadOnlyList<string> labels, int index);
    public int Index { get; }
    public void SetInteractable(bool value);
}
```

- **두 값을 순환한다** (킷 §3 선택기). 항목이 2개뿐이므로 `◀`와 `▶`는 같은 결과를
  내고, 양쪽 화살표 모두 항상 활성이다.
- 화살표는 42×42px, 중심 pivot으로 회전하고 양쪽 끝에서 34px 안쪽에 둔다. 가장자리
  pivot을 회전해 위아래 시각 중심이 어긋나는 배치는 금지한다.
- 라운드 선택기 라벨은 `{ "1라운드", "3라운드", "5라운드" }`, 값은 `{ 1, 3, 5 }`. 초기값 `3라운드`.
- 공개 여부 선택기 라벨은 `{ "공개", "비공개" }`. 초기값 `공개`.
- 두 화면 이상에서 쓰이므로 `UI/Derived`가 아니라 공통 `UI/Runtime`에 둔다.

### 4.4 상태 규칙

- 초기값은 `3라운드` / `공개`이며 `Prepare()`가 매번 이 값으로 되돌린다.
- 공개 선택 시: 비밀번호 입력칸은 **숨기지 않고 비활성**한다. placeholder
  `비공개 선택 시 활성화`, 입력값은 비우고, 배경은 RGB 75% / Alpha 60%,
  좌측에 **자물쇠 아이콘을 표시**한다 (킷 §3 입력창 비활성).
- 비공개 선택 시: 활성화하고 자물쇠와 배경 색을 정상으로 되돌린다.
- 제출 중에는 모든 컨트롤을 비활성하고 상태 라벨에 `방을 만드는 중입니다…`를 표시한다.

### 4.5 검증과 오류 표시

`OnSubmitClicked`에서 순서대로 검사한다. 실패하면 요청을 보내지 않고, **해당 입력창을
오류 상태**(탁한 붉은 테두리)로 바꾼 뒤 상태 라벨에 문구를 적는다. 예외가 아니라
사용자 문구로 처리한다. 오류 상태는 그 입력창을 다시 편집하면 해제한다.

| 조건 | 오류 대상 | 문구 |
|---|---|---|
| 제목 공백 | `RoomTitleInput` | `방 이름을 입력해 주세요.` |
| 제목 UTF-8 > 60바이트 또는 20자 초과 | `RoomTitleInput` | `방 이름은 20자 이하여야 합니다.` |
| **제목에 허용되지 않는 문자** | `RoomTitleInput` | `방 이름은 한글, 영문, 숫자, 띄어쓰기만 쓸 수 있습니다.` |
| 비공개인데 비밀번호 없음 | `CreatePasswordInput` | `비공개 방은 비밀번호가 필요합니다.` |
| 비밀번호가 영문·숫자 1~20자가 아님 | `CreatePasswordInput` | `비밀번호는 영문과 숫자 1~20자여야 합니다.` |

**제목 문자 규칙은 지금 클라이언트에 없다.** 서버 `Room::ValidateRoomTitle`
(`Server/Server/Model/Room/Room.cpp:286`, 기준 `8984d7c`)이 **영문 대소문자·숫자·한글 완성형
(`U+AC00`~`U+D7A3`)·한글 자모(`U+1100`~`U+11FF`, `U+3130`~`U+318F`)·공백만** 허용하고
그 외에는 `InvalidRoomTitleCharacter`(21)로 거절한다. 느낌표 하나만 넣어도 거절된다.
같은 판정을 클라이언트에 넣어 **서버까지 갔다 오지 않고 즉시** 알려 준다
(`RoomTitleValidator.IsValid`). 서버 코드는 고치지 않고 규칙만 맞춘다.

비밀번호도 서버가 **ASCII 영문·숫자만** 허용한다(`Room::ValidatePassword`,
`Room.cpp:319`). 생성 창과 비밀방 입장 모달은 같은 `TMP_InputField.onValidateInput`
콜백을 사용해 한글 완성형·자모를 포함한 나머지 문자를 입력 단계에서 거부한다. 제출 시
`RoomPasswordValidator.IsValid` 검사도 유지한다. 길이는 양쪽 다 20이다(`Room.h:30-31`).

> 줄 번호는 `8984d7c` 기준이다. `Room.cpp`는 드로잉 작업으로 자주 밀리므로, 어긋나면
> 줄 번호가 아니라 **함수 이름으로** 찾는다.

오류 테두리는 입력창 배경 `Image`의 색으로 표현하지 말고 **별도 테두리 `Image`**
(`RoomTitleErrorBorder`, `PasswordErrorBorder`)를 두고 켜고 끈다. 배경 색은 비활성
표현이 이미 쓰고 있어 두 상태가 겹치면 구분되지 않는다.

비밀번호 문자 규칙은 `UI_RoomPasswordModal.IsValidPassword`와 **같은 판정**을 쓴다.
두 곳에 복사하지 말고 검증 함수를 `LobbyProtocolLimits` 옆의 정적 헬퍼로 옮긴다
(`RoomPasswordValidator.IsValid`).

## 5. 방 목록 창 (`UI_RoomJoin`, `UIWindow`)

시안 기준: 중앙 가로 창, 배경 `window_frame_9slice.png`를 가로로 늘려 사용.

### 5.1 구성

```text
[게임 참가 / 방 목록]      (icon_refresh 버튼)      방 코드 [입력칸] (icon_search 버튼)
──────────────────────────────────────────────────────────────────────────
 자물쇠 | 방 제목 | 라운드 | 인원 | 방 상태            ← 헤더 행 (고정)
 ────────────────────────────────────────────────    ← 스크롤 영역
 [행] [행] [행] …                                     scrollbar_vertical
──────────────────────────────────────────────────────────────────────────
(icon_back) 뒤로 가기
```

### 5.2 바인딩 enum

```csharp
private enum Buttons        { RefreshButton, SearchButton, BackButton }
private enum Texts          { RoomListHeaderLabel, RoomListTitleLabel,
                              RoomCodeFieldLabel, RoomCountLabel, BackLabel,
                              ColumnTitleLabel, ColumnRoundLabel,
                              ColumnPlayersLabel, ColumnStateLabel }
private enum InputFields    { RoomCodeInput }
private enum RectTransforms { RoomContent }
private enum ScrollRects    { RoomScrollView }
```

- 기존 `RefreshLabel`은 아이콘 버튼으로 대체하므로 제거한다.
- `RoomCountLabel`은 표 본문 전체에 겹치는 중앙 정렬 42px 상태 라벨이다. 로딩·에러·검색
  결과 없음 문구를 함께 쓰며 정상 목록에서는 비운다.

### 5.3 행 (`UI_StartRoomRow`)

시안에는 행마다 `참가` 버튼이 없다. **행 전체가 버튼**이다.

- 루트 `Button`은 투명한 클릭 영역이고, 표의 행 배경은 종이 프레임 안쪽 바탕을 그대로
  쓴다. 열 경계와 행 경계는 별도의 `GridLine` 이미지로 명확하게 표시한다.
- 열 5개는 `HorizontalLayoutGroup`이 아니라 고정 폭 앵커로 배치해 헤더와 정확히 맞춘다.
  폭 비율: 자물쇠 `0.09` / 제목 `0.39` / 라운드 `0.17` / 인원 `0.15` / 상태 `0.20`.
- `방 제목` 열 머리말과 각 행의 제목은 다른 정보 열과 마찬가지로 가운데 정렬한다.
- 자물쇠: `isPrivateRoom`이면 `icon_lock.png` 표시, 아니면 `GameObject.SetActive(false)`.
- 라운드: `{gameModeIdentifier}R`. 값이 1·3·5가 아니면 그대로 숫자를 붙여 표시한다.
- 인원: `{playerCount}/{maximumPlayers}`.
- 상태 칩: `status_chip_tintable.png` 한 장에 색만 입힌다.
  대기 중 `#C8D8A9` + 어두운 갈색 글자, 게임 중 `#D7A397` + 짙은 붉은색 글자.
- 참가 가능 판정은 지금과 같다 — `state == Waiting && playerCount < maximumPlayers`.
  불가한 행(게임 중 또는 4/4)은 `interactable = false`로 두되, **행 전체를 흐리게 하지
  않는다.** 상태 pill의 색과 글자로 참가 불가 이유를 전달한다.
- `SerializeField` 목록: `_rowButton`, `_lockIcon`, `_titleLabel`, `_roundLabel`,
  `_playersLabel`, `_stateChipImage`, `_stateLabel`.
  기존 `_infoLabel` / `_joinButton` / `_joinButtonLabel`은 제거한다.

`UI_StartRoomRow.prefab`과 `UI_StartRoomFlow.prefab`은 **이동하거나 새로 만들지 않는다.**
GUID를 유지해야 `UI_RoomJoin._roomRowPrefab`과 `UI_StartBG._roomFlow` 참조가 살아 있다.

### 5.4 방 코드 검색

**최종 방향은 서버가 6자리 코드를 발급하는 것으로 정해졌다(2026-09-09).** 그런데 그건
서버 작업이고 지금 이 브랜치에서 할 수 없다(§5.4.2). 그래서 두 단계로 나눈다.

#### 5.4.1 1단계 — 클라이언트 필터 (이 브랜치에서 하는 것)

서버 코드가 준비되기 전까지 검색창이 시안대로 **보이고 동작하게** 한다.

- `RoomCodeInput`은 숫자 전용(`ContentType.IntegerNumber`), 최대 20자.
- **검색 버튼 또는 Enter**로 조회한다 (킷 §4). `TMP_InputField.onSubmit`을 쓴다.
- 검색은 마지막으로 받은 목록을 대상으로 하는 **클라이언트 필터**다. 서버 재요청 없음.
- 판정: `roomIdentifier.ToString()`이 입력으로 시작하거나, 방 제목에 입력이 포함될 때.
- 입력이 비면 전체 목록을 되돌린다. 결과가 없으면 상태 라벨에
  `해당 방 코드를 찾지 못했습니다.`
- **새로고침은 검색어를 유지한 채** 목록만 다시 받고 같은 필터를 다시 적용한다.

필터 판정은 `RoomCodeFilter.Match(RoomSummary, string)` 정적 함수 하나로 떼어 둔다.
2단계에서 이 함수만 갈아끼우면 되도록 UI 코드에 조건문을 흩지 않는다.

#### 5.4.2 2단계 — 서버 6자리 코드

**2026-09-09에 서버 담당이 "이번 건에 한해" 서버 수정을 허용했다.** 설계와 손댈 파일은
§12에 있다. 1단계 필터는 그대로 만들고, 2단계가 들어오면 판정 함수만 갈아끼운다.

`roomIdentifier`는 `uint64`라 사람이 입력하기 어렵다. 6자리 코드는 서버가 발급해야
한다. **클라이언트만으로는 불가능하다.**

서버 담당에게 요청할 내용:

| 필요한 것 | 비고 |
|---|---|
| 방 생성 시 6자리 코드 발급 | 살아 있는 방들 사이에서 중복 없어야 한다. 방이 사라지면 코드 회수 |
| `RoomSummary`에 코드 필드 | 목록에 코드를 같이 내려주면 클라이언트 필터로도 정확히 맞는다 |
| (선택) 코드로 바로 참가하는 요청 | 목록에 없는 방까지 코드로 들어가려면 필요하다. 비밀방을 목록에서 숨기는 정책으로 갈 때 특히 |

**순서는 `PACKET_SPEC.md` 합의가 먼저다.** 필드를 늘리는 것이라 §3.1의 "패킷 레이아웃을
건드리지 않는다"가 여기서는 깨진다 — 그래서 이 브랜치 밖이다.

### 5.5 상태 문구

| 상황 | 문구 |
|---|---|
| 요청 중 | `방 목록을 불러오는 중입니다…` |
| 방 0개 | `현재 참가 가능한 방이 없습니다.` |
| 정상 | 표시하지 않음 |
| 실패 | `방 목록을 불러오지 못했습니다.` |

## 6. 비밀번호 모달 (`UI_RoomPasswordModal`, `UIModal`)

배경 `window_password_modal_blank.png`. 현재 로직은 그대로 두고 표시만 시안에 맞춘다.

- 상단 `icon_lock.png`, 그 아래 **선택한 실제 방 제목**, 그 아래
  `비밀번호를 입력하세요` 안내.
- 입력칸은 `input_paper_blank.png` + 좌측 자물쇠 아이콘. 문자는 항상 마스킹한다.
- 버튼은 `취소` / `확인` 두 개. `PasswordSubmitLabel`을 `확인`으로 바꾼다.
- 화면 폭의 46~52%를 쓰고 목록 게시판 위에 중앙 정렬한다. 배경 전체에
  `rgba(74, 70, 64, 0.60)` 딤을 깔고 뒤쪽 입력을 막는다 (`UIModal`이 이미 하는 일이면
  중복해서 깔지 말고 색만 맞춘다).
- 최종 창 크기는 1920×1080 Canvas 기준 **960×648**이다. 내부 Content는 확대 전 실제
  크기인 약 **630×388**을 유지해 제목·입력창·버튼을 함께 키우지 않는다.
- **Enter는 `확인`, Esc는 `취소`와 같다** (킷 §4). Esc 처리 방식은 §6.1에서 정한다.
- 검증 실패 시 **모달을 닫지 않고** 입력창을 오류 상태로 바꾸며
  `비밀번호가 맞지 않습니다`를 표시한다. 방 제목 줄은 덮어쓰지 않는다.
  `PasswordGuideLabel`을 새로 두고 `_roomLabel`은 제목 전용으로 남긴다.

### 6.1 Esc 처리 — `UIModal`에 가상 훅을 둔다

프레임워크를 확인한 결과다.

- 모든 화면의 공통 부모는 **`UIModal`이 아니라 `UIBase`**다. `UIBase`(추상
  `MonoBehaviour`) 아래에 `UIFixed / UIWindow / UIPopup / UIModal / UIToast / UISystem`
  여섯 레이어 클래스가 있고, 각자 `sealed override eUILayer Layer`로 레이어를 못 박는다.
  화면은 **어느 레이어 클래스를 상속하느냐로** 자기 레이어를 고르고 바꿀 수 없다.
- `UIBase`에는 **입력 처리가 전혀 없다.** 훅은 `OnInitialize` / `OnOpened` / `OnClosed`
  세 개뿐이다.
- `UIModal`은 지금 **본문이 사실상 비어 있고**, 파생 클래스는 **`UI_RoomPasswordModal`
  하나뿐이다.**
- `UIManager`는 `MonoBehaviour`가 아닌 **평범한 C# 클래스**라 `Update()`가 없다.
  대신 `_modalStack`(`List<UIModal>`)으로 모달 순서를 이미 들고 있다.

그래서 "`UIModal`에 Esc용 base 함수를 두고 모달마다 오버라이드한다"는 구조는 **그대로
가능하고, 맞는 방향이다.** 다만 **누가 Esc를 읽어 그 함수를 부를지**를 함께 정해야 한다.

```csharp
public class UIModal : UIBase
{
    public sealed override eUILayer Layer => eUILayer.Modal;

    /// <summary>Esc를 눌렀을 때의 동작입니다. 기본은 "취소"로 봅니다.
    /// 반드시 응답해야 해서 Esc로 물러설 수 없는 모달은 이 함수를 덮어써
    /// 아무것도 하지 않게 만듭니다.</summary>
    public virtual void OnEscape() => CancelRequestedFromEscape();
}
```

`UI_RoomPasswordModal`은 이것을 오버라이드해 `CancelRequested`를 쏘면 된다 —
`취소` 버튼과 같은 경로라 동작이 한 곳으로 모인다.

**호출 주체 두 가지 안**

| 안 | 방법 | 평가 |
|---|---|---|
| A. 바깥에서 부른다 | `UIManager`에 `TopModal` 프로퍼티를 더하고(이미 있는 `TopPopup`과 대칭, 1줄), 이미 `Update`를 도는 `MonoBehaviour`가 Esc를 읽어 `TopModal?.OnEscape()` | **권장.** 입력 읽는 자리가 한 곳이고, 모달이 여러 개 열려도 맨 위 하나만 반응한다 |
| B. `UIModal.Update()`에서 읽는다 | 기반 클래스가 직접 `Keyboard.current`를 본다 | 짧지만 열린 모달이 전부 반응한다. `UI_DEVELOPMENT_RULES.md` §4의 "기능을 상속 계층에 넣지 말고 컴포넌트로 조립" 방향과도 어긋난다 |

이 프로젝트에는 이미 **화면이 직접 Esc를 읽는 선례**가 있다
(`UI_MorningReview.cs:228-239` — `IsOpen` 가드 뒤에
`keyboard.escapeKey.wasPressedThisFrame`). 모달이 하나뿐인 지금은 그 방식으로도 당장
문제가 없다. 다만 모달이 둘 이상 되는 순간 겹쳐서 닫히는 문제가 생기므로, 훅은 A안으로
두는 편이 낫다.

**이 변경은 공통 UI 시스템을 건드린다(§1 범위 밖).** 실제 코드는 5줄 남짓이지만
`UIModal`·`UIManager`는 모든 화면이 딛는 바닥이라, 방 UI 커밋에 섞지 말고 **별도 커밋**
으로 분리한다.

## 7. 아트 적용

### 7.1 배치

원본은 `Client/Art/UI/Export/DayTheme/`에 있고 Unity 밖이다. `Assets` 안으로 복사한다.

```text
Assets/Game/UI/RoomBrowser/Textures/     ← 신규. DayTheme PNG 15장
```

⚠️ `Client/Art/UI/Export/`와 `Client/Art/UI/Mockups/`는 **아직 git에 올라가 있지 않다**
(2026-09-09 기준 untracked). 원본을 저장소에 남길지, `Assets` 안 사본만 커밋할지
정해야 한다.

**이 PNG들은 LFS를 탄다.** 저장소 루트 `.gitattributes`만 보면 `*.tga` `*.fbx` `*.psd`
`*.ai`뿐이라 png는 일반 blob처럼 보이지만, **`Client/.gitattributes`가 따로 있고**
`Art/**/*.png`와 `Assets/Game/UI/**/*.png`를 LFS로 보낸다. 이 명세의 두 경로가 모두
거기 걸린다. 실제로 확인한 결과다.

```bash
git check-attr filter -- Client/Art/UI/Export/DayTheme/window_frame_9slice.png
# → filter: lfs
```

커밋 전에 `git check-attr filter -- <경로>`로 확인한다 (`AGENTS.md` §LFS).

`UI_DEVELOPMENT_RULES.md` §2의 `UI/<FeatureName>/Textures` 규칙을 따른다.
프리팹은 기존 `Assets/Game/UI/Prefabs/`에 그대로 두고 **옮기지 않는다** (GUID 보존).
이후 다른 화면이 같은 스프라이트를 쓰면 그때 `UI/Shared`로 올린다.

### 7.2 임포트 설정

아트 README와 동일하다. Texture Type `Sprite (2D and UI)`, Sprite Mode `Single`,
Mesh Type `Full Rect`, Alpha Is Transparency 켬, Filter `Bilinear`, Compression
`None` 또는 `High Quality`.

| 스프라이트 | Image Type | 비고 |
|---|---|---|
| `window_frame_9slice` | Sliced | 방 목록 창. Sprite Editor에서 테두리 border 지정 필수 |
| `window_create_room_blank`, `window_password_modal_blank` | Sliced | 세로 비율 유지 |
| `button_wood_*`, `input_paper_blank`, `selector_paper_arrows_blank`, `room_row_paper_blank`, `status_chip_tintable` | Sliced | |
| `icon_*` | Simple | `Preserve Aspect` 켬 |
| `scrollbar_vertical` | Sliced | |

버튼 3종(`blank`/`hover`/`pressed`)은 `Button.transition = SpriteSwap`으로 연결한다.
비활성 스프라이트는 따로 없으므로 `disabledColor`로 채도·대비를 낮춘다 (RGB 75%,
Alpha 60%). 호버의 붉은 크레용 밑줄은 별도 `Image`를 두고 `EventTrigger` 대신
`UIWoodButton` 헬퍼가 포인터 진입/이탈에서 켜고 끈다.
현재 코드의 `ConfigureHover()` 색 곱하기 방식은 이 헬퍼로 대체하고,
세 화면에 흩어진 `ConfigureHover` 복사본 4개를 한 곳으로 모은다.
버튼의 입력 영역은 최소 160×56px을 지킨다 (킷 §3).

### 7.2.1 레이아웃 여백

- 종이 내부 여백 최소 32px, 주요 항목 간 간격 최소 24px (킷 §5).
- 방 만들기 패널은 좌측 로고·메뉴를 **축소하지 않고 우측에 겹친다.**
- 방 목록은 좌측 메뉴를 덮는 대형 게시판으로 화면 대부분을 차지한다.
- 장식은 정보 영역 밖에만 둔다.

### 7.3 폰트와 색

- 이 세 화면은 `Assets/Game/Shared/Fonts/Resources/Fonts/KCC-Ganpan SDF.asset`을
  `RoomBrowserFonts.TryApply()`로 적용한다. 원본은 `KCC-Ganpan.ttf`이며 동적 TMP 폰트
  에셋은 `RoomBrowserTmpFontAssetGenerator`가 생성한다. `StartFont SDF.asset`은 이 세
  화면에 사용하지 않는다.
- 본문 잉크색과 강조색은 `MAIN_PAGE_UI.md` §2 팔레트를 따른다.
- 상태 칩과 비활성 표현 색은 §5.3, §4.4에 적은 값을 쓴다.

### 7.4 에디터 빌더

`Assets/Game/Tools/Editor/RoomBrowserUIBuilder.cs`를 새로 만들어 세 프리팹의 자식
구조를 코드로 생성한다. `MainPageUIBuilder.cs`와 같은 방식이고, 프리팹 YAML을 손으로
고치지 않기 위한 것이다. 메뉴 경로는 `Tools/SSketch/Room Browser UI 재생성`.

## 8. 열린 질문

### 해소된 것 (2026-09-09)

| 질문 | 결정 |
|---|---|
| 좌측 메뉴 대응 | `게임 호스트`→방 만들기, `온라인 플레이`→방 목록, `게임 참가`→랜덤 참가 유지. §2 |
| 라운드 필드 | **`gameModeIdentifier`에 `1`/`3`/`5`를 그대로 싣는다** (§3의 권장안). 별도 인코딩은 쓰지 않는다. |
| 최대 인원 | **4 고정.** 서버는 1~6을 받으므로 제약 없다 |
| 방 코드 | **서버가 6자리 코드를 발급한다.** 서버 담당이 이번 건에 한해 서버 수정을 허가했다 — 설계는 §12 |
| Esc 처리 | **`UIModal`에 가상 훅 + §6.1 A안 확정.** `UIManager.TopModal`을 더하고 바깥에서 `OnEscape()`를 부른다 |

### 남은 것

1. **`gameModeIdentifier` 통보.** 값은 `3`/`5`로 정해졌다. 남은 일은 §3.2의 위험
   (이 값이 `GameStartNotification.SceneIdentifier`로 나가고 `3`·`5`가
   `WaitingRoom`·`Ending`과 겹친다)을 **서버 담당에게 알리고 `PACKET_SPEC.md`에
   적는 것**이다. 서버 코드는 고치지 않는다.
2. **`PACKET_SPEC.md` 누락 2건 확인.** §12.1 — `creatorEntityIdentifier`와
   `hostNickname`이 코드에는 있는데 문서에 없다. 방 코드 작업 전에 서버 담당과 함께
   기록한다. 우리가 만든 문제가 아니라 이미 있던 어긋남이다.
3. **랜덤 참가 진입점.** 간판이 다섯 장으로 줄면서 화면에서 사라졌다(§2). 기능과
   이벤트는 그대로 남아 있다. 방 목록 안에 버튼을 두는 안을 권한다 — 목록을 보고도
   아무 방이나 빨리 들어가고 싶을 때가 그 기능이 쓰이는 자리다.
4. **밤 스킨.** `6d7e3cf`가 메인 화면에 낮/밤 스킨 전환(`MainPageSkin.cs`)과 밤 간판
   일곱 장을 넣었다. 이 명세의 방 만들기·방 목록 창은 **낮 테마 한 벌뿐이다.**
   메인이 밤일 때 방 창만 낮으로 뜨는 것을 받아들일지, 밤 세트를 따로 받을지 정해야
   한다. 아트 추가 요청이 붙는 항목이다.
비밀번호 오류 경로는 이미 맞춰져 있어 질문에서 뺐다.
`PacketResultCode.PasswordMismatch`(14)를 `MainMenuEntryPoint`가 모달 열림 상태에서
가로채 `ShowError`로 넘기고 있으므로(`MainMenuEntryPoint.cs:503`), 문구만
`비밀번호가 맞지 않습니다`로 맞추고 입력창 오류 상태를 함께 켜면 된다.

## 9. 작업 순서

1. DayTheme PNG 15장을 `UI/RoomBrowser/Textures`로 복사하고 임포트 설정·9-slice border 지정
2. `UIOptionSelector`, `RoomPasswordValidator`, 공통 버튼 헬퍼 추가
3. `UI_CreateRoom` 재작성 (§4) — enum, 검증, 상태 규칙
4. `UI_StartRoomRow` → `UI_RoomJoin` 재작성 (§5) — 행, 헤더, 검색
5. `UI_RoomPasswordModal` 표시 정리 (§6)
6. `RoomBrowserUIBuilder`로 프리팹 3종 재생성, `MainMenuEntryPoint` 참조 확인
7. 검증 (§10), 문서 갱신

## 10. 검증 체크리스트

`AGENTS.md`의 검증 절차를 이 화면에 맞춘 것이다. **실제로 돌린 것만 통과로 적는다.**

1. Unity 컴파일 완료, Console에 새 에러·경고 없음
2. `StartScene` Play Mode에서: 방 만들기 → 1/3/5라운드·공개/비공개 전환 → 제출 →
   서버 왕복까지 확인.
   **서버 왕복은 서버 기동이 전제다.** `CURRENT_STATE.md` §검증되지 않은 것에
   "서버-클라이언트 실제 접속·방 입장 (서버 미기동)"이 아직 열려 있다. 서버를 못 띄우면
   UI 상태 전이까지만 확인하고 **왕복은 미확인이라고 적는다.**
3. 방 목록: 새로고침, 방 코드 검색, 공개 방 즉시 참가, 비밀 방 모달 참가,
   가득 찬 방·게임 중 방이 비활성으로 보이는지 확인
4. 1920×1080 외에 16:10과 4:3에서 창이 잘리지 않는지 확인
5. 프리팹 스크립트 참조 유지, 고아 `.meta` 없음
6. `Docs/Project/Dev/`의 `CURRENT_STATE.md`·`HANDOFF.md`·`DEV_LOG.md` 갱신

## 11. 착수 전 저장소 실사 (2026-09-09)

작업 브랜치 `feat/room-create-list-ui`를 만들기 전에 확인한 사실이다.

| 항목 | 결과 |
|---|---|
| 브랜치 기준점 | 분기 시 `ccbe6be`. **그 뒤 `origin/develop`이 `6d7e3cf`까지 5커밋 앞서갔다** — 아래 §11.1 |
| 다른 브랜치의 경합 | `origin`의 어떤 브랜치도 `UI/Derived`·`UI/Prefabs`·`Docs/UI`에 develop보다 앞선 커밋을 갖고 있지 않다 |
| 이 화면들의 마지막 작업 | `078898b` 메인페이지 목재·종이 재구성 → `1e600f2` 생성·참가 화면 분리 → `89d58d6` 최초 구현. `HANDOFF.md` 34개 절 어디에도 이 세 화면 기록은 없다 |
| 작업트리 미커밋 | 33개 — 콘셉트 캐릭터 컨트롤러·프리팹, URP 설정, `ProjectSettings`. **이 작업 범위와 겹치지 않는다.** 단 `Shared/Fonts/Resources/Fonts/StartFont SDF.asset`이 수정 중이고 §7.3이 이 폰트에 기댄다 |
| master 이력 주의 | `Client/feat/separate-host-join`(방 참여·생성 UI)이 develop을 거치지 않고 master에 직접 병합됐다가 `f24029b`으로 되돌려진 적이 있다. 같은 실수를 반복하지 않는다 — MR은 `develop`으로만 연다 |
| 미사용 의심 | `MainMenuController.cs`(3줄)는 `StartScene`에서 참조되지 않는다(`CURRENT_STATE.md` §씬과 진입점). 방 흐름을 고칠 때 여기에 코드를 넣지 않는다 |

### 11.1 develop 재확인 (2026-09-09, 명세 작성 중)

작성 도중 `origin/develop`이 `ccbe6be` → `6d7e3cf`로 **5커밋 앞서갔다.**
`feat/main-page-night-skin`이 병합되면서 메인 화면이 크게 바뀌었다.

| 들어온 것 | 이 명세에 미친 영향 |
|---|---|
| `MainPageUIBuilder.cs` +320 — 간판 일곱 장, 낮/밤 두 세트 | §2 메뉴 대응이 **이미 구현돼 있음**을 확인. 가정이 아니라 사실이 됨 |
| `UI_StartBG.cs` +85 — `CreditsPanel`, 상태 문구를 환영 상자로 | §2.2를 **정정**했다. 버튼이 조용히 죽지 않고 비활성으로 보인다 |
| `MainPageSkin.cs` (신규) — 낮/밤 스킨 전환 | §8 열린 질문 5번(밤 스킨) 신설 |
| `AGENTS.md` +21 — MR을 API로 여는 절차, **`.gitattributes`가 두 개** | §7.1의 LFS 서술을 **정정**했다. 첫 판은 "png는 LFS를 안 탄다"고 잘못 적었다 |
| `MainMenuEntryPoint.cs` — `OnMakersRequested`가 제작진 판을 연다 | §2.1에서 고치려는 `Close<UI_StartBG>()`(167줄)는 그대로다. 영향 없음 |

**충돌은 없다.** 이 5커밋은 `UI_CreateRoom` / `UI_RoomJoin` / `UI_StartRoomRow` /
`UI_RoomPasswordModal` / `UI/Prefabs/` / `Docs/UI/` 중 어느 것도 건드리지 않았다.

### 11.2 develop 최신화 완료 (2026-09-09, 공동작업자 오류 대응)

작업 중 develop이 다시 움직여 `8984d7c`까지 갔다. 브랜치를 **fast-forward로 올렸고
지금 `origin/develop`과 동일하다.** 커밋은 만들지 않았다.

추가로 들어온 6커밋: `feature/DrawState` 병합(서버 드로잉), 그리고
`docs/one-feature-per-mr`가 들어왔다가 `2353b80`으로 **되돌려졌다.**

`Shared/Fonts/Resources/Fonts/StartFont SDF.asset` 하나가 develop 변경과 겹쳐
fast-forward를 막았다. 이 작업과 무관한 미커밋 변경이라 **버리지 않고 대피시켰다.**

- 백업: 스크래치패드의 `StartFont_SDF.asset.worktree-backup`
- stash: `stash@{0}` — `StartFont SDF 작업트리 변경 대피 (develop 최신화용)`

되살리려면 `git stash pop`인데, develop이 같은 파일을 2931줄 바꿨으므로 **충돌한다.**
지금 작업트리에는 develop 판이 들어와 있다. 로컬 판이 Unity가 아틀라스를 다시 구운
결과라면 그냥 버려도 되지만, **그 판단은 파일 소유자가 한다.**

나머지 31개 미커밋 변경(콘셉트 캐릭터, URP·ProjectSettings)과 이 문서는 그대로 살아
있다. `Server/Model/Room/Room.cpp`가 드로잉 작업으로 바뀌어 §4.5의 줄 번호를 갱신했다
— **검증 규칙 자체는 그대로다.**

## 12. 방 코드 6자리 — 양쪽 작업 계획

**승인 기록.** 2026-09-09, 서버 담당이 **이번 건에 한해** 서버 영역 수정을 허용했다.
이 절의 범위를 넘는 서버 변경은 하지 않는다.

### 12.1 먼저 고칠 것 — `PACKET_SPEC.md`가 코드보다 뒤처져 있다

우리가 건드릴 패킷 두 개 모두 **문서에 빠진 필드가 있다.** 코드는 C++과 Unity가 서로
맞아서 지금 잘 돌지만, `PACKET_SPEC.md`가 원본 계약이므로 먼저 현실에 맞춘다.

| 절 | 문서에 없는데 코드에 있는 것 | 근거 |
|---|---|---|
| §1001 `RoomCreateResponse` | `creatorEntityIdentifier` (`uint16`, offset 10) | `RoomPacket.h` `S2CRoomCreateResponsePacket`, `LobbyRoomCodecs.cs:267` |
| §1003 `RoomListResponse` 항목 | `hostNicknameByteLength`(`uint8`) + `hostNicknameUtf8` | `RoomHandler.cpp:857-859`, `LobbyRoomCodecs.cs:229-230·250` |

§1001 크기표의 `S2CRoomCreateResponsePacket = 18`도 이 필드를 빼고 센 값이라 **20**이
맞다. §1003의 "제목이 최대 길이일 때 최대 885개"도 닉네임을 빼고 계산한 값이다.

**이것은 새 기능이 아니라 이미 도는 코드의 기록이다.** 방 코드 작업과 섞지 말고 문서
수정 커밋을 따로 낸다.

### 12.2 와이어 변경안

`RoomPacket.h`는 `#pragma pack(push, 1)`이라 패딩이 끼지 않는다. 필드를 중간에 넣어도
안전하다.

**`RoomSummaryPrefix` 14 → 18 bytes.** `roomIdentifier` 바로 뒤에 넣는다 — 둘 다 방을
가리키는 식별자라 같이 두는 편이 읽기 좋다.

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `roomIdentifier` |
| **8** | **4** | **`uint32`** | **`roomCode`** ← 신규 |
| 12 | 1 | `uint8` | `state` |
| 13 | 1 | `uint8` | `playerCount` |
| 14 | 1 | `uint8` | `maximumPlayers` |
| 15 | 1 | `uint8` | `gameModeIdentifier` |
| 16 | 1 | `uint8` | `isPrivateRoom` |
| 17 | 1 | `uint8` | `roomTitleByteLength` |
| 18 | 가변 | UTF-8 | `roomTitle` |
| — | 1 | `uint8` | `hostNicknameByteLength` (§12.1에서 문서에 추가) |
| — | 가변 | UTF-8 | `hostNicknameUtf8` |

한 항목 최대 크기가 `18 + 60 + 1 + 60 = 139`바이트가 되어, 한 패킷에 담기는 방은
`(65535 - 12) / 139 = 471`개다. §1003의 수치를 이 값으로 고친다.

**`S2CRoomCreateResponsePacket`에도 `uint32 roomCode`를 더한다.** 방장이 자기 방 코드를
알아야 남에게 알려 줄 수 있다. 목록에서 자기 방을 찾아 읽게 만들지 않는다.

**참가 경로는 바꾸지 않는다.** 코드는 목록에서 방을 **찾는** 수단이고, 실제 참가는
지금처럼 `roomIdentifier`로 한다. 목록에 없는 방까지 코드로 들어가는 기능은 이번 범위
밖이다 — 필요해지면 그때 요청 패킷을 새로 판다.

### 12.3 서버 구현

| 파일 | 할 일 |
|---|---|
| `Model/Room/Types/RoomTypes.h` | `MinRoomCode = 100000`, `MaxRoomCode = 999999` 상수 |
| `Model/Room/Room.h` / `.cpp` | `m_roomCode` 필드, `GetRoomCode()`, 생성 인자 추가 |
| `Model/Room/Managers/RoomManager.h` / `.cpp` | 코드 발급과 **살아 있는 방 사이의 유일성 보장**. `m_lock` 안에서 `unordered_map<uint32, RoomId>` 역인덱스를 함께 갱신하고, `RemoveRoom` / `RemoveRoomIfEmpty`에서 반드시 지운다 |
| `Handler/Room/RoomHandler.cpp` | 목록 직렬화(`summary.RoomCode`)와 생성 응답에 코드 채우기 |
| `Packets/Room/RoomPacket.h` | 구조체 두 개에 필드 추가 |

발급은 난수를 뽑아 역인덱스에 없으면 채택하고, 충돌하면 다시 뽑는 방식으로 한다.
90만 개 공간에 동시 방 수가 훨씬 적으므로 재시도는 사실상 일어나지 않는다. 다만
**무한 루프를 만들지 말고** 재시도 상한(예: 10회)을 두고, 넘으면 방 생성을 실패시킨다.

### 12.4 클라이언트 구현

| 파일 | 할 일 |
|---|---|
| `Infrastructure/Network/Payloads/LobbyRoomMessages.cs` | `RoomSummary.RoomCode`, `RoomCreateResponse.RoomCode` |
| `Infrastructure/Network/Payloads/LobbyRoomCodecs.cs` | 두 코덱의 read/write에 `uint32` 추가 — **위치를 §12.2와 정확히 맞춘다** |
| `UI/Derived/UI_RoomJoin.cs` | `RoomCodeFilter.Match`를 코드 정확 일치로 교체 (§5.4.1) |

### 12.5 이 변경이 깨뜨리는 것

- **양쪽을 함께 배포해야 한다.** 한쪽만 올라가면 방 목록 파싱이 통째로 깨진다.
  Unity 디코더는 `EnsureFullyConsumed`로 남는 바이트를 잡아 예외를 던진다 —
  조용히 틀리지 않고 크게 실패하므로 그나마 낫다.
- `Client/Assets/Game/Tests/Editor/PacketGoldenTests.cs`의
  `Golden_RoomListResponse_방2개`, `Golden_RoomCreateResponse_생성자Entity포함`이
  **바이트 고정 테스트라 반드시 함께 고쳐야 한다.**
- `Server/DummyClient`의 Room 테스트가 같은 구조체를 읽는다.
- 서버 구현 메모는 `Server/AGENTS.md` 규칙대로 **`Server/docs/` 아래에만** 만든다.
  이 문서(클라이언트 UI 소유)에 서버 내부 설계를 더 적지 않는다.

## 13. 작업 명세서 v2 반영 기록 (2026-09-10)

`SSketch_UI_Work_Spec_v2.docx`를 반영했던 당시 기록이다. 현재 구현과 충돌하는 항목은
아래 §14의 **v3 정정본**을 최종 기준으로 삼는다.

| v2 항목 | 반영 내용 |
|---|---|
| AC-01 좌측 로고·메뉴 | 방 만들기·방 목록 모두 메인 화면을 **닫지 않는다.** 간판을 비활성으로 잠그지도 않는다 — 잠그면 간판 그림이 흐려져 사라진 것처럼 보였다. 계속 눌리는 편이 다른 메뉴로 넘어가는 출구도 된다 |
| AC-02 회색 입력칸 | 방 이름·방 코드·비밀번호·선택기를 같은 회색 9-slice 박스로 통일 |
| AC-03 뒤로 버튼 | 방 만들기의 `CreateBackButton`은 **감춘다.** 바인딩 계약은 남겨 둔다 |
| AC-04·05 표 구조 | 헤더와 행이 같은 열 비율(`ColumnWidths`)을 쓰고, 자물쇠는 `LockCell` 안 중앙에 둔다. 헤더에도 자물쇠 아이콘을 넣었다. 5행이 한 화면에 들어간다 |
| AC-06 아이콘 버튼 | 새로고침·검색에 정사각 종이 배경을 넣었다 |
| AC-07 상태 pill | 대기 중 `#C8D8A9` / 게임 중 `#E8B5AC`로 키우고, **행 전체를 흐리게 만들던 처리를 없앴다.** 못 들어가는 이유는 칩 색으로만 알린다 |
| AC-08·09 모달 | 830×570 비율, 자물쇠를 입력칸 안으로, 확인 버튼에 빨간 밑줄 |
| AC-10 빈 목록 문구 | 방이 있으면 상태 라벨을 비운다(`RenderFiltered`) |
| AC-11 Typography | 제목·버튼·열 머리말은 Bold, 값은 Regular. Auto Size는 끈 채로 둔다 |

### 13.0 스프라이트는 투명 여백을 잘라서 쓴다

낮 테마 PNG는 **세로 절반 가까이가 투명 여백**이다. 원본 전체를 그대로 쓰면 널판이
사각형 안에서 얇게 눌려 보이고, 9-slice 테두리를 키우면 여백만 고정돼 그림이 아예
사라진다. 두 방향 모두 막다른 길이다.

해결은 **실제 그림 영역만 서브 스프라이트로 잘라 두는 것**이다(`spriteMode: Multiple`).
자른 rect는 `.meta`에 남아 있고, 빌더는 이미 잘라 둔 것이 있으면 Single로 되돌리지
않는다. 9-slice 테두리도 잘라 낸 크기 기준으로 잡는다.

> 이 방식은 다른 세션(Codex + Unity MCP, `HANDOFF.md` 11차)이 먼저 도입했다. 같은
> 작업트리에서 동시에 작업하다 이 빌더를 통째로 덮어쓰면서 그 코드가 사라졌는데,
> `.meta`에 남아 있던 crop rect로 되살렸다. 목재 스크롤 레일(`ScrollbarArt`)도 같은
> 경위로 지웠다가 복구했다.

### 13.1 아트가 없어 기본 스프라이트로 대체한 것

v2가 요구하는 **회색 filled 박스**와 **작은 삼각형**은 낮 테마 세트에 없다. 아트가
나오기 전까지 Unity 기본 UI 스프라이트(`InputFieldBackground`, `UISprite`,
`DropdownArrow`)로 형태만 맞췄다. 전용 아트가 나오면 `RoomBrowserUIBuilder`의
`Builtin*Path` 상수만 바꾸면 된다.

### 13.2 당시 확인하지 못한 것 (현재 §14.2에서 해소)

- **모달 배경 딤이 스크린샷에 잡히지 않는다.** 검정 alpha 0.45로 설정돼 있고 같은
  이미지를 alpha 1.0 빨강으로 바꾸면 화면 전체를 덮는 것까지 확인했으므로 오브젝트와
  순서는 맞다. 캡처 경로(`ScreenCapture.CaptureScreenshot`)에서만 반투명이 합성되지
  않는 것인지, 실제 Game 뷰에서도 안 보이는 것인지 **눈으로 확인해야 한다.**
- 다중 해상도(2560×1440 / 최소 지원 해상도) 검증(v2 §6-9)은 하지 않았다.

### 12.6 진행 결과 (2026-09-09)

§12.2~§12.5를 **구현하고 실제 왕복까지 확인했습니다.**

| 확인 | 결과 |
|---|---|
| C++ Debug x64 전체 빌드 | 성공. `static_assert(RoomSummaryPrefix == 18)`·`S2CRoomCreateResponsePacket == 20` 통과 (새 경고 없음, DummyClient `pch.h`의 C4067은 기존 것) |
| 방 생성 왕복 | `Server.exe` + `DummyClient.exe`로 성공. 서버 로그에 **`room_code=243098`** — 6자리 범위 안에서 실제 발급됨 |
| 방 목록 왕복 | `RoomCount: 1 / PacketSize: 48`. 헤더4+결과2+개수2+(프리픽스18+제목12+길이1+닉네임9)와 정확히 일치 — 18바이트 프리픽스가 와이어에서 확인됨 |
| 방 삭제 | `room_deleted` 로그 확인. 코드 회수 경로가 실행됨 |
| 골든 바이트 | 손으로 세지 않고 독립 스크립트로 재계산해 대조 |

**아직 확인하지 못한 것**은 Unity 쪽입니다 — 이 세션에서 UnityMCP가 연결되지 않아
컴파일·EditMode 테스트·Play Mode를 **하나도 돌리지 못했습니다.** §10의 항목은 그대로
열려 있습니다.

### 12.7 순서

1. `PACKET_SPEC.md` §12.1 누락분 기록 (독립 커밋)
2. `PACKET_SPEC.md`에 `roomCode` 반영 — **서버 담당 확인을 받고 진행**
3. C++ 구조체·발급·직렬화
4. Unity 코덱·모델
5. 골든 테스트와 DummyClient 테스트 갱신
6. 클라이언트 필터를 코드 일치로 교체
7. 실제 왕복 확인 (서버 기동 필요, §10)

## 13.3 프리팹 재생성 및 레이아웃 무결성 (2026-09-10)

- `Tools/SSketch/Room Browser UI 재생성`은 각 화면의 `Content` 이하와 방 목록 행 계층을
  매번 새로 만든다. 옛 자식을 재사용하면 enum 이름 탐색이 같은 이름의 오래된 오브젝트를
  먼저 잡거나, 비밀번호 입력 배경이 두 장 겹칠 수 있기 때문이다.
- 생성 PNG 가운데 투명 여백이 큰 프레임·버튼·입력·선택기·행·상태 칩·스크롤은
  `RoomBrowserUIBuilder.ConfigureTextures`가 실제 아트 영역을 Sprite 서브에셋으로 잘라 쓴다.
- 방 목록은 1920×1080 기준으로 한 화면에 5행을 표시한다. 넘는 항목은 `ScrollRect`의
  휠/드래그로 이동하고, `ScrollbarArt`는 시안의 목재 레일을 재현하는 비입력 장식이다.
- 목록을 정상 수신했을 때 `RoomCountLabel`은 비운다. 로딩·오류·검색 결과 없음일 때만
  상태 문구 영역으로 사용한다.

## 14. 작업 명세서 v3 정정본 반영 (2026-09-10)

`SSketch_Room_Browser_UI_Work_Spec_v3_1.docx`와 첨부 원본 시안 3장을 최신 develop
상태에 다시 적용했다. v3는 이전 문서에 포함된 `rb_create10`, `rb_list6`, password
스크린샷을 목표 시안이 아니라 **수정 전 현재 상태**로 명시한다. 목표는 이 문서 맨 위에
등록한 `Docs/UI/References/`의 세 이미지다.

| v3 인수 조건 | 최종 구현 |
|---|---|
| AC-01 생성 화면 | 좌측 메뉴를 유지한 채 우측 패널, 회색 filled 입력·선택기, 작은 삼각형, 강한 단일 `방 만들기` 버튼. 이 단계에서는 `CreateBackButton`을 숨겼으며 §15에서 사용자 피드백으로 다시 표시 |
| AC-02 목록 골격 | 헤더와 행이 같은 5열 비율을 쓰고, 표 선을 명시적으로 표시. 자물쇠는 `LockCell` 중앙 |
| AC-03 5행·스크롤 | 한 화면에 정확히 5행. 여섯 번째부터 `ScrollRect`로 이동하며 첫 프레임에도 최상단 행부터 보임 |
| AC-04 상태 pill | 상태 셀 대부분을 차지하는 큰 pill. 게임 중 행 전체를 흐리지 않음 |
| AC-05 장식 레일 | `ScrollbarArt`를 표 밖 우측에 두고 `raycastTarget=false`로 실제 스크롤을 막지 않음 |
| AC-06 비밀번호 모달 | 1920×1080 기준 약 830×570, 큰 자물쇠·입력칸·두 개의 단일 버튼 실루엣 |
| AC-07 딤·입력 차단 | `rgba(74,70,64,0.60)` 화면 딤과 raycast 차단. `Esc` 취소·`Enter` 확인 계약 유지 |
| AC-08 타이포그래피 | 세 화면 전체에 KCC 간판체 전용 TMP 에셋 적용. `StartFont` 혼용 없음 |
| AC-09 동작 계약 | `CreateRequested`, `BackRequested`, `JoinRequested`, `RefreshRequested`, `CancelRequested`와 `MainMenuEntryPoint` 직렬화 참조 유지 |
| AC-10 방 코드 | 검색과 참가 모두 기존 `roomIdentifier` 계약 유지 |
| AC-11 프리팹 | 기존 경로와 GUID를 유지한 채 `UI_StartRoomFlow.prefab`, `UI_StartRoomRow.prefab` 재생성 |

### 14.1 목록 fixture 규칙

- 5개 fixture는 다섯 행을 모두 표시하고 스크롤 없이 목표 시안과 같은 밀도를 유지한다.
- 6개 fixture는 처음 열 때 1~5행이 보이고, 스크롤하면 여섯 번째 행이 나타난다.
- `ContentSizeFitter`가 다음 프레임에 높이를 확정하므로 `UI_RoomJoin`은 즉시 한 번,
  다음 프레임에 한 번 더 스크롤을 최상단으로 맞춘다.
- 장식용 `ScrollbarArt`는 실제 `ScrollRect.verticalScrollbar`가 아니며 입력을 받지 않는다.

### 14.2 검증 결과

- Unity 6000.3.22f1에서 스크립트 컴파일 오류 0건.
- 당시 EditMode `RoomBrowserUIPrefabTests`: **2/2 통과**. KCC 폰트, 기본 비활성 루트,
  당시 숨겨진 뒤로 버튼, 딤 색/입력 차단, 모달 크기, 표 선, 5열 행, 상태 pill을 검사했다.
- `StartScene` Play Mode Game View에서 생성·5행 목록·6행 스크롤·비밀번호 모달을 직접
  표시해 확인했다. 실제 Game View는 2560×1440이고 Canvas Scaler 기준은 1920×1080이다.
- 1920×1080 기준 모달 Rect는 829.44×570.24로 확인했다.
- 최소 지원 해상도는 프로젝트 문서에 정의돼 있지 않아 별도 합격 판정을 만들지 않았다.
- 이번 v3 작업은 UI 전용이며 패킷·서버·기존 roomIdentifier 왕복 계약을 변경하지 않았다.

## 15. 실행 피드백 반영 (2026-09-10)

- 방 생성 창을 1920×1080 Canvas 기준 780×700에서 **892.8×820.8**로 확대했다.
- `CreateBackButton`을 생성 버튼 왼쪽에 표시하고, `UI_CreateRoom.OnEscape()`도 같은
  `BackRequested`를 발생시킨다. 요청 중 뒤로 가면 진행 중인 cancellation token을
  취소한 뒤 창을 닫는다.
- `UIManager.TopWindow`와 `UIWindow.OnEscape()`를 추가했다. `GameInstance`는 Esc를 한
  곳에서 읽어 모달이 있으면 모달, 없으면 가장 위 창 하나에만 전달한다.
- 선택기 화살표를 26×26에서 42×42로 키우고 중심 pivot/대칭 위치로 정렬했다.
- 방 목록 초기 로딩 성공 시 메인 화면의 busy 상태를 즉시 해제한다. 목록 뒤로 가기
  처리에서도 `ShowMainMenu()`를 호출하므로 `방 목록을 불러오는 중...` 문구와 비활성
  버튼이 다시 드러나지 않는다.

### 15.1 검증

- Unity Play Mode에서 생성 창 Rect 892.8×820.8, 뒤로 버튼 표시·활성, 화살표
  42×42/대칭 배치를 확인했다.
- `UIManager.TopWindow.OnEscape()` 호출 전후로 `UI_CreateRoom.IsOpen`이
  `true → false`, 최상단 창이 `UI_StartBG`로 복귀함을 확인했다.
- 메인 화면을 강제로 목록 로딩 상태로 만든 뒤 실제 `BackButton.onClick`을 실행했다.
  `MakersButton`·`ExitButton`이 `false → true`, 목록은 닫힘, 환영 문구는
  `방 목록을 불러오는 중`을 포함하지 않는 것을 확인했다.

## 16. 실행 피드백 2차 반영 (2026-09-10)

- 생성 창을 **1056×950.4**로 한 번 더 확대하되 기존 글자 크기는 유지했다.
- 방 이름·비밀번호 입력칸은 선택 컨트롤보다 짧은 94% 폭으로 줄여 오른쪽 종이 여백을
  확보했다.
- 생성·비밀방 입장 비밀번호 입력에 공통 ASCII 영문/숫자 필터를 연결했다. 한글 완성형과
  자모는 텍스트로 들어가지 않으며 제출 검증도 같은 규칙을 재확인한다.
- 방 목록의 작은 머리말을 `온라인 플레이`에서 `게임 참가`로 바꿨다.
- 방이 없을 때 안내 문구를 42px 굵은 글씨로 키우고 표 본문 가운데에 배치했다.

### 16.1 검증

- Unity 6000.3.22f1 스크립트 컴파일 오류 0건.
- EditMode `RoomBrowserUIPrefabTests` **3/3 통과**
  (`ecd33436497d4467b0d5b9cd7212b6fb`). 창·입력칸 앵커, 빈 상태 배치와 폰트 크기,
  ASCII 허용/한글·자모 거부를 검사했다.
- Play Mode 실측: 생성 창 1056×950.4, 입력칸 479.25px, 선택 컨트롤 509.84px.
- 빈 목록에서 머리말 `게임 참가`, 본문 안내 `현재 참가 가능한 방이 없습니다.`, 42px 및
  중앙 정렬을 확인했다. 생성 창과 입장 모달 양쪽에서 한글 입력 콜백 결과는 `\0`,
  ASCII 입력은 원문자를 반환했다.

## 17. 생성 폼·목록 상하 정렬 보정 (2026-09-10)

- 생성 화면의 작은 머리말 `게임 호스트`를 아래로 내려 큰 제목과 한 묶음으로 보이게 했다.
- 네 필드 상단을 `0.745 / 0.610 / 0.475 / 0.340`, 높이를 `0.105`로 통일해 제목과 버튼
  사이에 균등 배치했다. 하단 버튼은 `y=0.06~0.19`로 올려 찢어진 종이 경계와 여백을 둔다.
- 네 설정 컨트롤 모두 공통 슬롯 `x=0.32~0.96`을 사용한다. 입력칸만 자식 폭을 줄이던
  이중 계산을 없애 라운드·공개 선택기와 방 이름·비밀번호 입력칸 폭을 일치시켰다.
- 목록 화면의 작은 머리말 `게임 참가`도 같은 비율로 아래로 이동했다.
- 목록 표 전체는 높이를 유지한 채 `0.10`만큼 위로 이동했다. 상단 검색 영역과 표 사이의
  빈 공간을 줄이고, 확보한 표 아래 공간에 `뒤로 가기` 버튼을 게시판 안쪽으로 옮겼다.

### 17.1 검증 계약

- `RoomBrowserUIPrefabTests`가 공통 컨트롤 폭, 첫/마지막 필드와 버튼의 수직 앵커,
  두 화면 머리말 위치, 표 위치와 게시판 내부 뒤로 버튼을 검사한다.
- Unity MCP로 `Tools/SSketch/Room Browser UI 재생성`을 실행했다.
- Unity 6000.3.22f1에서 컴파일·Console 오류 0건, EditMode 테스트 **3/3 통과**
  (`4246947d7ebe4fa78f6d3eface621dbe`).
- 2560×1440 Game View 실측에서 생성 화면 네 컨트롤 폭은 모두 479.8px였다. 제목·폼·버튼
  상하 여백과 하단 종이 경계 간격, 목록의 상향 이동, 게시판 내부 뒤로 버튼을 화면으로
  확인했다.

## 18. 목록 하단 동선·비밀번호 창 확대 (2026-09-10)

- 목록의 `뒤로 가기`를 `RoomListWindow` 왼쪽 아래 `x=0.09~0.28`,
  `y=0.09~0.19`에 배치했다. 표와 버튼은 Game View 기준 38.2px 떨어져 있다.
- 열 머리말 `방 제목`과 `UI_StartRoomRow.TitleLabel`을 모두 가운데 정렬했다.
- 비밀번호 창은 내부 상대 배치를 유지한 채 `x=0.25~0.75`, `y=0.20~0.80`으로 확대했다.
  1920×1080 Canvas 기준 Rect는 960×648이다.

### 18.1 검증

- Unity MCP로 프리팹을 재생성했다.
- EditMode `RoomBrowserUIPrefabTests` **3/3 통과**
  (`c176b7e7770746e08d8887911bd62fee`).
- 2560×1440 Game View의 3행 목록에서 좌측 버튼·표 간격·헤더와 행 제목 정렬을 확인했고,
  같은 목록 위에 비밀번호 모달을 열어 960×648 Rect와 내부 배치를 확인했다.
- 재생 종료 후 Unity Console 오류 0건이다.

## 19. 비밀번호 모달 확대 방식 정정 (2026-09-10)

- 18차는 `PasswordWindow`만 코드상 확대했지만 Content가 상대 앵커를 그대로 사용해 내부
  레이아웃도 함께 커졌다. 따라서 사용자가 요청한 외곽 여백 확대 효과가 나지 않았다.
- 창은 `x=0.25~0.75`, `y=0.20~0.80`과 960×648을 유지한다.
- Content는 `x=0.17168~0.82832`, `y=0.2208~0.8192`로 조정한다. 1920×1080에서
  약 630×388이 되어 확대 전의 실제 제목·입력창·버튼 크기를 유지하고, 늘어난 면적은
  외곽 프레임과 안쪽 여백에만 사용한다.
- 상단 자물쇠는 Content의 `y=0.81~0.94` 안에 둔다. `anchorMax.y=1`로 양피지의 찢어진
  상단 경계나 나무 프레임에 걸치게 두지 않는다.

### 19.1 검증

- Unity MCP 프리팹 재생성 및 EditMode 테스트 **3/3 통과**
  (`ae8ecb4d578045849074200e33dedd55`).
- 2560×1440 Game View에서 창 960×648, Content 630.4×387.8, 입력칸 592.6×62.0을
  실측했다. 자물쇠는 양피지 안쪽이며 제목과 겹치지 않는다.
- 재생 종료 후 Unity Console 오류 0건이다.
