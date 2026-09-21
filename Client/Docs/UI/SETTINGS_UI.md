# 설정 창 UI 제작 명세 (DayTheme)

이 문서는 시작 화면 좌측 메뉴의 **설정** 간판에서 열리는 **설정 창**의 소유 문서다.
`Docs/UI/MAIN_PAGE_UI.md`는 좌측 메뉴와 배경까지, `Docs/UI/ROOM_BROWSER_UI.md`는 방
관련 세 화면까지만 다룬다. 설정 창의 구조·항목·저장 형식·적용 경로는 여기서 정한다.

- 작성일: 2026-09-11 / 결정 반영·저장소 재점검: 2026-09-13 (`develop` `342188f` 기준)
- 기준 규칙: `Docs/UI_DEVELOPMENT_RULES.md` (레이어, enum 바인딩, 이름, 리스너 해제)
- 디자인 킷: `Client/Art/UI/Mockups/daytime-ui-component-kit-v11.md` — **색·재질·상태 표현의
  기준.** 이 문서와 킷이 어긋나면 킷을 따르고 이 문서를 고친다.
- 프로토타입: `C:\Users\SSAFY\Desktop\tempdocs\chatgptcontrol\settings_mockup_interactive_revised.html`
  (검토 의견은 같은 폴더 `settings_ui_ux_review.md`)
- 서버 쪽 판정: `Server/docs/Client/SETTINGS_SERVER_SCOPE_2026-09-11.md`
  — **결론은 "v1 범위에서 C++ 서버 변경 0건"**이다.

> **프로토타입은 웹 문서다.** HTML은 정보 구조와 동작 규칙의 기준이고, 픽셀 수치는
> 1920×1080 기준으로 그대로 옮기되 **Unity에서 성립하지 않는 것은 이 문서가 덮어쓴다.**
> 어긋나는 항목은 §2에 전부 적었다. 프로토타입을 그대로 옮기려 하지 말 것.

> **이 문서에 열린 질문은 없다.** 이전 판의 미결정 6건은 2026-09-13에 전부 확정해 본문에
> 녹였다. 결정 내용과 근거는 §15에 따로 남겨 두었으니, 나중에 뒤집을 때 그 절을 본다.

> **서체와 헤더는 프로토타입의 의도를 따른다.** 이전 판이 "프로토타입의 `HeritageCare`를
> 버리고 KCC 간판체로 통일", "`게임 설정 / 환경 설정` 중복 제거"라고 적었던 것은
> **프로토타입이 그렇게 해 둔 이유를 확인하지 않은 판단이었다.** 서체는 문화재돌봄체로
> 되돌렸고(§11.4), 헤더는 두 줄 덩어리를 살리되 둘째 줄을 **탭 설명**으로 바꿨다
> (§6.1.1 — 2026-09-13 확정). 경위는 §15.1.

> **2026-09-13 재점검.** 이 명세를 처음 쓴 뒤 `develop`이 `d9939d8` → `342188f`로
> 나아갔다(서버 권위 GameLoop `2900~2908` 도입, Drawing 통신 연결, 방 코드 입장).
> 설정 창이 딛고 선 전제 — 오디오 시스템 부재, 품질 레벨 2개, 로컬라이제이션 부재,
> InputAction 8개, QTE 키 풀, `UIOptionSelector` 순환, `CanvasScaler` — 은 **전부 그대로**다.
> 바뀐 것은 §7.4.1의 카메라 주입 경로, §8.2·§8.3의 줄 번호, 그리고 §4.1이 참고할
> 선례가 하나 생겼다는 점이다. 상세는 §16.

---

## 1. 범위

| 하는 것 | 하지 않는 것 |
|---|---|
| `UI_Settings`(`UIWindow`) 신설 — 4개 탭, 설정 행, 하단 액션 | 인게임(일시정지) 설정 진입 — §3.2 |
| `UI_SettingsModal`(`UIModal`) 신설 — 확인/경고/화면 복원 3용도 | 새 패킷·와이어 변경 (서버 명세서 §1) |
| 설정 상태 모델과 `json/gameSettings.json` 저장 | 계정 기반 설정 동기화 (서버 명세서 §4.2) |
| 각 설정의 **실제 적용 경로** 배선 (화면·품질·음량·감도·FOV) | 사운드 콘텐츠 제작 (BGM/SFX 클립) — 믹서 골격만 만든다 |
| `AudioMixer` 신설 + `AudioManager` 스텁 구현 | 오디오 재생 시스템 전면 설계 — 별도 문서 대상 |
| **품질 레벨 3단계 신설** (`ProjectSettings/QualitySettings.asset` 포함) — §7.2 | 4단계 이상의 품질 프리셋 |
| 키 리바인딩 **20행 전부** + 하드코딩된 키 정리 (§8) | 게임패드 리바인딩 — v1은 키보드·마우스만 |
| `MainMenuEntryPoint`의 `OnSettingsRequested` 구현 | `UI_StartBG`의 버튼·GameObject 이름 변경 (`MAIN_PAGE_UI.md` §6이 금지) |
| 에디터 빌더 `Tools/SSketch/설정 UI 재생성` | 로컬라이제이션 시스템 — §2.1 |
| **문화재돌봄체 도입** — TTF 임포트, TMP 에셋 2종, `HeritageFonts` — §11.4 | **다른 화면의 서체 교체** — 레이아웃 재검수가 따르므로 후속 작업 — §11.4 |
| | `UI/RoomBrowser/Textures/`의 `UI/Shared/` 승격 — §11.1 |

**기존 이벤트 시그니처를 유지한다.** `UI_StartBG.SettingsRequested`는 이름과 인자를
그대로 두고, `MainMenuEntryPoint`의 직렬화 참조도 보존한다. 지금 그 핸들러는
`Debug.Log("Settings UI is not implemented yet.")` 한 줄이다
(`App/Runtime/EntryPoints/MainMenuEntryPoint.cs:562`). 그 안쪽만 바꾼다.

---

## 2. 프로토타입 대비 확정 변경 — 먼저 읽을 것

저장소를 실측한 결과, 프로토타입 항목 중 **지금 이 프로젝트에 붙일 대상이 없는 것**이
있다. 아래는 결정 사항이며 구현자가 다시 판단하지 않는다.

### 2.1 v1에서 **빼는** 항목

| 항목 | 실측 사실 | 처리 |
|---|---|---|
| `표시 언어` (한국어/English/日本語) | `Packages/manifest.json`에 `com.unity.localization` 없음. UI 문자열이 전부 C# 하드코딩(`UI_StartBG.cs:84` 등) | **행 자체를 뺀다.** 로컬라이제이션은 설정 창보다 큰 별도 작업이다. 잠긴 행으로 남기지도 않는다 — 잠금은 "조건이 풀리면 쓸 수 있다"는 뜻인데 여기는 아니다 |
| `출력 장치` / `입력 장치` (게임 사운드) | Unity는 게임 오디오의 출력 장치 선택 API를 제공하지 않는다. 장치 열거가 가능한 것은 Vivox뿐 | **라벨을 `음성 출력 장치` / `음성 입력 장치`로 바꾸고 소리 탭의 음성 그룹에 넣는다.** 게임 사운드는 OS 기본 장치를 따른다는 한 줄 설명을 붙인다 |
| `최대 프레임 제한` / `주사율` | 프로토타입 개정본에서 이미 빠진 항목 | **넣지 않는다.** 수직동기화 한 행으로 v1은 충분하고, 프레임 상한은 저사양 대응이 실제로 문제가 된 뒤에 근거를 갖고 넣는 편이 낫다. 필요해지면 화면 탭에 한 행을 더한다 |
| `전체화면` (화면 모드 3칸 중 하나) | `ExclusiveFullScreen`은 Windows 디스플레이 모드를 실제로 바꾼다. 바탕화면 아이콘 크기와 배치가 흐트러지고 **게임을 꺼도 돌아오지 않는다** (2026-09-21 빌드에서 확인) | **칸을 뺀다.** 화면 모드는 `테두리 없는 창`/`창 모드` 둘뿐이다. 테두리 없는 창이 네이티브 해상도로 뜨므로 전체화면이 하던 일은 그쪽이 한다. 저장값 0은 불러올 때 1로 이관한다 (§7.1) |

### 2.2 v1에서 **바꾸는** 항목

| 프로토타입 항목 | 실측 사실 | 처리 |
|---|---|---|
| `그래픽 품질` 4단계 (낮음/중간/높음/울트라) | `ProjectSettings/QualitySettings.asset`에 레벨이 **`Mobile`, `PC` 두 개뿐**. URP Asset도 `Mobile_RPAsset`, `PC_RPAsset` 두 개 | **3단계(`낮음`/`보통`/`높음`)로 줄이고 레벨을 신설한다.** §7.2가 작업 내용을 소유한다. 4단계는 그만큼 구분되는 화질 차이를 지금 낼 근거가 없고, 2단계는 "품질 설정"이라 부를 만한 폭이 안 나온다 |
| `백그라운드 음소거` | `GameInstance.InitializeInstance()`가 `Application.runInBackground = true`를 **강제**한다 (의도된 것이고 주석에 이유가 적혀 있다) | 행은 유지한다. 다만 "게임을 멈춘다"가 아니라 **`AudioListener.pause`만 토글**하는 것으로 정의한다 (§7.3) |
| 모달 아이콘에 자물쇠 사용 | `icon_lock.png`는 방 목록·비밀번호 모달에서 **잠금/비밀번호 의미로 확립**돼 있다 | 설정 모달은 자물쇠를 쓰지 않는다. §6.4의 기호 표를 따른다. 자물쇠는 **비활성 행 표시에만** 쓴다 |
| 1920×1080 고정 스테이지 + `transform: scale()` | Unity `CanvasScaler`가 `ScaleWithScreenSize` / 기준 1920×1080 / match 0.5로 이미 처리한다 (`UIRoot.CreateRuntime`) | **스케일 코드를 만들지 않는다.** 프로토타입 검토서의 P0 "해상도 대응 불가"는 Unity에서 발생하지 않는 문제다 |

### 2.3 프로토타입 검토서에서 **그대로 가져오는** 결정

`settings_ui_ux_review.md`의 아래 결론은 이 명세가 채택한다.

- 3열(카테고리·항목·설명) 구조를 쓰지 않는다. **상단 탭 + 설정 목록 + 행별 한 줄 설명**이다.
- 목재는 **바깥 프레임과 하단 주요 버튼에만** 쓴다. 선택기·슬라이더·토글·키캡은 종이다.
- 상태는 색 하나에 의존하지 않는다. 변경됨은 **붉은 연필점 한 종류만** 쓴다(헤더 배지와
  행 표시를 동시에 쓰지 않는다).
- 화면에 적은 키 안내와 실제 키 동작을 일치시킨다 (§5).

---

## 3. 화면 흐름

### 3.1 진입과 복귀

```text
좌측 메뉴 "설정" 간판 (UI_StartBG / SettingsButton)
  → SettingsRequested
  → MainMenuEntryPoint.OnSettingsRequested()
  → UIManager.Open<UI_Settings>()

UI_Settings
  ├ 뒤로 (변경 없음) → CloseRequested → UIManager.Close<UI_Settings>()
  ├ 뒤로 (변경 있음) → UI_SettingsModal(discard) → 계속 설정 / 저장 안 함 / 저장하고 나가기
  ├ 적용 (화면 항목 미변경) → 저장 + 토스트
  └ 적용 (화면 항목 변경)   → UI_SettingsModal(revert, 15초) → 이대로 사용 / 이전 설정으로
```

**방 만들기 창과 같은 규칙으로 메인 메뉴를 닫지 않는다.** `ROOM_BROWSER_UI.md` §2.1과
같다. `UI_StartBG`를 그대로 두고 그 위에 겹친다. 닫을 때 메인 창을 다시 열 필요가 없고,
`UI_StartBG.ShowMainMenu()`로 busy 상태만 복구한다.

### 3.2 인게임 진입은 v1 범위 밖이다 — 확정

`InGameEntryPoint`에는 Esc 처리도 일시정지도 없다(2026-09-13 재확인 — `escapeKey`,
`OnEscape`, `Pause` 어느 것도 없다). 이 게임은 서버·호스트 권위 멀티플레이라 설정 창을
여는 동안에도 월드가 계속 돈다 — "설정을 여는 동안 입력을 멈출 것인가", "해상도 변경으로
메인 스레드가 멈추면 30Hz 입력 송신(2000 `PlayerInputBatchRequest`)에 생기는 구멍을
어떻게 할 것인가"가 같이 결정돼야 한다.

**2026-09-13 이후 이 판단은 더 확실해졌다.** 서버 권위 GameLoop `2900~2908`이 들어오면서
페이즈 전환이 서버 시계로 돌고, 클라이언트는 2907 `GamePhaseTransitionReadyRequest`로
준비 완료를 **올려 줘야** 한다(`Features/Match/Runtime/GameLoopClientService.cs`). 설정
창 때문에 메인 스레드가 멈추면 그 응답이 늦고, 그 여파는 나 혼자가 아니라 방 전체의
페이즈 진행에 간다. 인게임 설정은 이 상호작용까지 설계한 뒤에 연다.

그건 설정 창 UI가 아니라 인게임 일시정지 설계의 문제이고, 그 결정을 기다리면 설정 창
전체가 멈춘다.

따라서 **`UI_Settings`는 씬에 의존하지 않게 만든다.** 자기 상태를 `SettingsService`에서만
읽고, 씬별 EntryPoint를 참조하지 않는다. 이렇게 해 두면 인게임 진입은 나중에 **창을 여는
경로 하나만** 추가하면 된다. 이를 위해 §4의 서비스는 `AppServices`에 등록한다.

---

## 4. 상태 모델과 소유 구조

### 4.1 구조

```text
AppServices
└─ SettingsService                 (신설, 앱 전역 수명)
   ├─ SettingsDefinition[]         정적 정의 — 항목 목록·타입·기본값·비활성 조건
   ├─ SettingsValues  current      지금 화면에 보이는 값
   ├─ SettingsValues  saved        마지막으로 적용·저장된 값
   ├─ LocalSettingsStore           json 읽기/쓰기 (LocalProfileStore와 같은 패턴)
   └─ ISettingsApplier[]           실제 적용 — Display / Quality / Audio / Input / Gameplay
```

`UI_Settings`는 값을 직접 들고 있지 않는다. **`SettingsService`만 본다.** 이유는 §3.2 —
인게임에서 같은 창을 열어도 상태가 하나여야 한다.

**따라 할 선례가 생겼다.** 2026-09-13 기준 `GameLoopClientService`가 정확히 이 모양으로
들어와 있다 — `AppCompositionRoot.Build()`에서 생성해 `AppServices` 생성자에 넘기고,
프로퍼티로 노출하고, `Dispose()`에서 정리한다. `SettingsService`도 같은 자리에, 같은
순서로 끼운다. 새 패턴을 만들지 않는다.

### 4.2 값의 세 벌

| 이름 | 뜻 | 갱신 시점 |
|---|---|---|
| `defaults` | 코드가 정의한 기본값 | 상수 |
| `saved` | 파일에 기록된 값 | `Apply()` 성공 시 |
| `current` | 지금 조작 중인 값 | 사용자가 컨트롤을 만질 때 |

- `IsDirty(id)` = `current[id] != saved[id]`
- `AnyDirty()` = 하나라도 다르면 참 → 헤더 `변경됨` 표시와 `적용` 버튼 `interactable`을 결정
- `적용` 버튼은 **`interactable = false`로 실제로 잠근다.** 클래스만 바꾸고 눌리게 두지 않는다.

### 4.3 즉시 반영과 지연 반영

전부 "적용을 눌러야 반영"으로 하면 음량 슬라이더를 조절할 수 없다. 그래서 두 종류로 나눈다.

| 부류 | 항목 | 동작 |
|---|---|---|
| **즉시 미리보기** | 전체/배경/효과/음성 음량, 마우스 감도, 시야각 | 조작하는 즉시 적용한다. `뒤로`로 나가면서 버리면 `saved` 값으로 되돌린다 |
| **적용 시 반영** | 화면 모드, 해상도, 수직동기화, 그래픽 품질, 모든 키 바인딩, 나머지 토글 | `적용`을 눌러야 반영한다 |

즉시 미리보기 항목도 **`saved`는 바뀌지 않는다.** `변경됨` 표시와 `적용` 버튼 활성화는
똑같이 동작한다.

---

## 5. 조작 모델 (키보드 · 마우스)

프로토타입 검토서 P0을 반영한 최종 규칙이다. **화면 하단 안내 문구와 반드시 일치시킨다.**

| 입력 | 위치 | 동작 |
|---|---|---|
| `↑` `↓` | 설정 목록 | 행 이동. 비활성 행은 건너뛴다. 첫 행에서 `↑`는 탭 줄로, 마지막 행에서 `↓`는 하단 버튼으로 나간다 |
| `←` `→` | 설정 목록 | 현재 행의 값 변경 (선택기 이전/다음, 토글 끔/켬, 슬라이더 -1/+1) |
| `←` `→` | 탭 줄 | 탭 이동 |
| `Enter` / `Space` | 어디서나 | 현재 포커스 요소 실행 (키캡이면 재바인딩 시작) |
| `Esc` | 목록/하단 | 한 단계 위로 (목록 → 탭 줄, 탭 줄 → 뒤로 가기와 동일) |
| `Esc` | 재바인딩 대기 중 | **재바인딩 취소.** 창을 닫지 않는다 |
| `Delete` / `Backspace` | 재바인딩 대기 중 | 해당 슬롯을 `없음`으로 비운다 |
| 마우스 드래그 | 슬라이더 | 동작해야 한다. 클릭 점프만 구현하지 않는다 |

### 5.1 Esc는 `GameInstance`가 읽는다 — 직접 읽지 않는다

`GameInstance.PumpEscape()`가 프레임마다 Esc를 읽어 `UIManager.TopModal` → `TopWindow`
순으로 **하나에만** 전달한다. `UI_Settings`는 `UIWindow.OnEscape()`를,
`UI_SettingsModal`은 `UIModal.OnEscape()`를 재정의한다. **`Keyboard.current`를 직접 읽지
않는다.** 모달이 둘 이상 열렸을 때 전부 반응하는 문제를 막으려고 이렇게 되어 있다.

`UI_Settings.OnEscape()`의 분기 순서:

```text
1. 재바인딩 대기 중       → 재바인딩 취소, 토스트 "키 변경을 취소했어요."
2. 포커스가 설정 목록 안  → 탭 줄로 포커스 이동
3. 그 외                  → 뒤로 가기와 동일 (변경 있으면 discard 모달)
```

### 5.2 재바인딩 중 입력 격리

`InputSystem`의 `PerformInteractiveRebinding`을 쓰되, **대기 중에는 다음을 막는다.**

- `EventSystem.current.sendNavigationEvents = false` — 방향키·Enter가 UI 포커스를 옮기지 않게
- `WithCancelingThrough` 대신 §5.1의 `OnEscape` 경로로 취소 — Esc를 두 곳이 읽지 않게
- `WithControlsExcluding("<Mouse>/position")`, `"<Mouse>/delta"` — 마우스 이동이 바인딩되지 않게
- 마우스 버튼은 **직접 받는다.** 좌/우/휠 클릭은 실제 조작 키이므로 제외하지 않는다

대기 중 키캡은 `키 입력 중…`으로 바꾸고 붉은 크레용 테두리를 준다.

---

## 6. 화면 구성

### 6.1 기준 좌표 (1920×1080)

프로토타입 CSS 실측값을 그대로 옮긴다. `CanvasScaler`가 다른 해상도를 처리한다.

```text
┌ 화면 1920×1080 ─────────────────────────────────────────────┐
│  BoardFrame        x 48 ~ 1872, y 54 ~ 972 (window_frame_9slice)│
│  ┌ SettingsShell   x 220, y 168, 1480 × 702 ──────────────┐  │
│  │ HeaderRow            높이 104   제목 + 변경됨 표시       │  │
│  │ CategoryTabs         높이  66   4등분, 간격 18           │  │
│  │ SettingsList         남는 높이  세로 스크롤              │  │
│  │ BottomBar            높이  76   뒤로 / 안내 / 기본값·적용 │  │
│  └ 행 간 간격 12 ──────────────────────────────────────────┘  │
└──────────────────────────────────────────────────────────────┘
```

| 요소 | 수치 |
|---|---|
| 제목 `설정` | 50px, Bold. 헤더 구성은 §6.1.1 |
| 탭 설명 한 줄 | 21px, `--ink-dim`. 제목 바로 아래 (§6.1.1) |
| 탭 라벨 | 27px. 선택된 탭만 Bold + 붉은 크레용 밑줄(높이 6, 좌우 22% 안쪽) |
| 설정 행 | 최소 높이 66. 라벨 27px / 보조 설명 17px |
| 행 레이아웃 | 좌측 라벨 영역 가변(최소 390), 우측 컨트롤 영역 **470 고정**, 간격 48, 좌 패딩 30 |
| 선택기 | 440 × 50. 좌우 화살표 54, 값 라벨 25px 중앙 정렬 |
| 토글(2택) | 260 × 48, 컨트롤 영역 왼쪽에서 90 들여쓰기 |
| 슬라이더 | 트랙 폭 = 470 - 58 - 18, 값 라벨 58 우측 정렬 25px |
| 키캡 2칸 | 440을 둘로 나눔(각 211, 간격 18), 높이 48, 22px |
| 하단 목재 버튼 | 최소 190 × 56, 25px 굵게 |
| 하단 종이 버튼 | 최소 높이 44, 20px |
| 스크롤바 | 폭 18, 손잡이 최소 높이 72 (`scrollbar_vertical.png`) |

**조작 탭에만** 상단 고정(sticky) 머리말 `기본 키` / `보조 키`를 컨트롤 영역 폭(440)에
맞춰 두고, 그룹 구분 라벨(`이동` / `행동` / `카메라` / `소통`)을 목재색 18px Bold로 넣는다.
조작 탭 목록 **맨 아래**에는 §8.3의 QTE 안내 한 줄을 보조 설명 크기(17px)로 둔다.

### 6.1.1 헤더 영역 — 제목 + 탭 설명 두 줄 (확정)

**2026-09-13 확정.** 제목 `설정` 아래에 **현재 탭의 설명 한 줄**을 둔다.

헤더 104px를 `설정` 한 단어로만 채우면 비어 보인다. 좌측 메뉴 간판에 이미 `설정`이
적혀 있어서 큰 글씨 하나를 더 놓는 것만으로는 화면이 앞으로 나아간 느낌이 없다.

프로토타입은 이걸 눈썹 문구 `게임 설정` + 제목 `환경 설정`으로 메웠다. 의도는 맞지만
두 줄이 **같은 것을 두 번 부르는 이름**이라, 읽는 사람이 둘의 차이를 찾느라 한 박자
멈춘다. 그래서 **덩어리는 유지하고, 둘째 줄에 없던 정보를 넣는다.**

```text
┌ HeaderRow 104px ────────────────────────────────────────────┐
│  설정                                          변경됨 ✎      │   50px Bold
│  게임 화면이 보이는 방식을 정합니다.                          │   21px, ink-dim
└──────────────────────────────────────────────────────────────┘
```

둘째 줄은 **현재 탭의 설명**이고 탭을 바꾸면 함께 바뀐다.

| 탭 | 헤더 둘째 줄 |
|---|---|
| 화면 | `게임 화면이 보이는 방식을 정합니다.` |
| 조작 | `키와 마우스 버튼을 원하는 대로 바꿉니다.` |
| 소리 | `음량과 음성 대화 장치를 조절합니다.` |
| 게임플레이 | `조작감과 채팅 표시를 손봅니다.` |

이렇게 하면 세 가지가 한 번에 풀린다.

- 헤더가 두 줄이라 **비어 보이지 않는다** (프로토타입이 노린 것).
- 두 줄이 서로 다른 말을 한다 — 위는 화면 이름, 아래는 지금 보고 있는 것의 설명.
- 탭을 옮길 때마다 헤더가 반응하므로 **탭이 살아 있다는 신호**가 된다. 탭 밑줄 하나만
  움직이는 것보다 전환이 분명하다.

> 탭 이름(`화면`)을 헤더에 그대로 복사하지 않는 이유는 바로 아래 탭 줄이 이미 그것을
> 보여주기 때문이다. 헤더는 **이름이 아니라 설명**을 맡는다.

#### 구현 규칙

- 바인딩은 `eTexts.SettingsTabDescLabel` 하나다 (§6.3). 탭마다 GameObject를 두지 않는다.
- 문구는 탭 정의(`SettingsDefinition`)가 들고 있고, 탭이 바뀔 때 `render()` 경로에서
  라벨 하나만 갈아 끼운다.
- **문구를 바꾸면 이 표도 같이 고친다.** 화면에 나오는 네 문장이 여기 전부 있다.
- 애니메이션을 넣지 않는다. 탭 전환은 즉시 반영이다 — 페이드가 붙으면 빠르게 탭을
  오갈 때 이전 문구가 남아 무엇을 보고 있는지 흐려진다.
- 둘째 줄은 **한 줄을 넘기지 않는다.** 헤더가 104px 고정이라 두 줄이 되면 제목과
  겹친다. 네 문구 모두 여유가 있지만, 문구를 고칠 때 1920×1080에서 폭을 확인한다.

### 6.2 색과 폰트

프로토타입 CSS 변수를 **디자인 킷 토큰으로 치환**한다. 킷이 기준이다.

| 프로토타입 | 이 프로젝트 값 | 용도 |
|---|---|---|
| `--ink #2c1b10` | **`#3A2A1A`** | 기본 글자 |
| `--ink-dim` | `#3A2A1A` 알파 62% | 보조 설명 |
| `--crayon #c8452f` | **`#C8452F`** | 주요 강조, 변경됨 점, 활성 탭 밑줄 |
| `--sage` | 킷의 "대기 상태 연한 잎색" | 토글 `켬`, 슬라이더 채운 구간 |
| 모달 딤 | **`rgba(74, 70, 64, 0.60)`** | 킷 값. 프로토타입의 `rgba(28,18,10,.72)`를 쓰지 않는다 |

폰트는 **문화재돌봄체**를 쓴다. KCC 간판체가 아니다. 근거와 도입 작업은 §11.4가
소유한다. 화면 안에서 **서체는 이것 하나만** 쓴다 — 하단 키 안내에만 다른 서체를 쓰는
프로토타입의 처리는 따르지 않는다(검토서 P1).

| 쓰임 | 굵기 |
|---|---|
| 제목, 선택된 탭, 목재 버튼, 키 머리말, 그룹 라벨, 토글 `켬` | **Bold** |
| 그 외 전부 (설정 라벨, 값, 보조 설명, 헤더 둘째 줄, 키캡) | Regular |

### 6.3 `UI_Settings` 바인딩 enum

`UI_DEVELOPMENT_RULES.md` §5를 따른다. **enum 멤버 이름 = 자식 GameObject 이름**이다.

```csharp
public sealed class UI_Settings : UIWindow
{
    private enum eButtons
    {
        DisplayTabButton, ControlsTabButton, AudioTabButton, GameplayTabButton,
        SettingsBackButton, SettingsResetButton, SettingsApplyButton
    }

    private enum eTexts
    {
        SettingsTitleLabel, SettingsTabDescLabel, SettingsDirtyLabel,
        DisplayTabLabel, ControlsTabLabel, AudioTabLabel, GameplayTabLabel,
        SettingsBackLabel, SettingsResetLabel, SettingsApplyLabel,
        SettingsHotkeyLabel
    }

    private enum eObjects
    {
        SettingsRowContent,       // ScrollRect content — 행이 붙는 부모
        SettingsKeyHeadings,      // 조작 탭에서만 켜는 기본 키/보조 키 머리말
        SettingsQteNotice,        // 조작 탭 하단 QTE 안내 (§8.3)
        SettingsDirtyMark         // 붉은 연필점
    }
}
```

설정 행은 정적 배치가 아니라 **행 프리팹 4종을 런타임에 생성**한다. 탭마다 항목 수가
다르고(화면 4 · 조작 20 · 소리 8 · 게임플레이 3) 조작 탭은 스크롤이 필요하다.

| 행 프리팹 | 클래스 | 쓰는 곳 |
|---|---|---|
| `UI_SettingsRowSelector.prefab` | `UI_SettingsRowSelector` | 화면 모드, 그래픽 품질, 음성 장치 |
| `UI_SettingsRowToggle.prefab` | `UI_SettingsRowToggle` | 수직동기화, 백그라운드 음소거, 비속어 필터 |
| `UI_SettingsRowSlider.prefab` | `UI_SettingsRowSlider` | 음량 4종, 마우스 감도, 시야각 |
| `UI_SettingsRowDropdown.prefab` | `UI_SettingsRowDropdown` | 해상도 |
| `UI_SettingsDropdownList.prefab` | `UI_SettingsDropdownList` | 드롭다운이 펼치는 목록 (창이 하나만 들고 돌려 쓴다) |
| `UI_SettingsRowKeyBind.prefab` | `UI_SettingsRowKeyBind` | 조작 탭 20행 |

**행 클래스는 `UIBase` 파생이 아니다.** 화면이 아니라 화면 안에 조립하는 부품이므로
`UIOptionSelector`와 같이 순수 `MonoBehaviour`로 만든다 (`UI_DEVELOPMENT_RULES.md` §4).

### 6.4 `UI_SettingsModal` (`UIModal`)

세 용도를 **한 프리팹**으로 처리한다. 매번 새 모달 클래스를 만들지 않는다.

- 프레임 1040 × 650 (`window_password_modal_blank.png` 스트레치), 내부 콘텐츠 폭 720
- 딤 `rgba(74, 70, 64, 0.60)`, 배경 입력 차단
- 열릴 때 포커스를 **주 행동 버튼**으로 옮기고, 닫을 때 이전 포커스로 되돌린다
- Tab 순환을 모달 안에 가둔다

| 용도 | `kind` | 기호 | 제목 | 버튼 (좌→우) |
|---|---|---|---|---|
| 기본값 복원 | `reset` | 되돌림 화살표 | `{탭 이름} 설정을 기본값으로 되돌릴까요?` | `취소`(종이) / `기본값으로`(목재·주행동) |
| 미저장 경고 | `discard` | 연필 | `변경한 설정이 남아 있어요` | `계속 설정`(종이) / `저장 안 함`(종이·붉은 글자) / `저장하고 나가기`(목재·주행동) |
| 화면 설정 확인 | `revert` | 모니터 | `이 화면 설정을 유지할까요?` | `이전 설정으로`(종이) / `이대로 사용`(목재·주행동) |

`revert`만 **15초 카운트다운 막대**와 요약 줄(`1920 × 1080 · 테두리 없는 창`)을 켠다.
0이 되면 자동으로 이전 설정으로 되돌린다. `revert` 모달의 Esc는 **취소가 아니라
`이전 설정으로`**다 — 화면이 깨져서 아무것도 안 보이는 상황이 이 모달의 존재 이유다.

---

## 7. 설정 항목과 적용 경로

v1 확정 항목은 **18개**다 (화면 4 · 조작 20행 1묶음 · 소리 8 · 게임플레이 3).

### 7.1 화면 탭 (`display`) — 4행

| id | 라벨 | 타입 | 값 | 기본값 | 적용 대상 |
|---|---|---|---|---|---|
| `windowMode` | 화면 모드 | 선택기 | **테두리 없는 창 / 창 모드** (2칸) | 테두리 없는 창 | `Screen.fullScreenMode` (`FullScreenWindow` / `Windowed`) |
| `resolution` | 해상도 | **드롭다운** | **16:9 표준 목록** (`DisplayResolutions`) | **모니터 네이티브** | `Screen.SetResolution(w, h, mode)` |
| `vsync` | 수직동기화 | 토글 | 끔 / 켬 | 끔 | `QualitySettings.vSyncCount` (0 / 1) — **품질 레벨을 건 뒤에** |
| `graphicPreset` | 그래픽 품질 | 선택기 | 낮음 / 보통 / 높음 | 보통 | `QualitySettings.SetQualityLevel(index, true)` |

- **전체화면(`ExclusiveFullScreen`)은 뺐다** (2026-09-21 변경). 그 모드는 Windows 디스플레이
  모드를 실제로 바꿔서 바탕화면 아이콘 크기와 배치가 흐트러지고, **게임을 꺼도 돌아오지
  않는다.** 남은 두 모드로도 목적(테두리 없는 전체 화면 / 창)은 다 된다.
  - **저장값은 1 = 테두리 없는 창, 2 = 창 모드다.** 0은 더 이상 쓰지 않는다.
    선택기 칸 번호(0, 1)와 저장값(1, 2)이 다르므로 `UI_Settings.BuildDisplay`가
    `modeValues` 표로 갈라 둔다. **칸 번호를 그대로 넘기지 말 것.**
  - 0이 든 예전 `gameSettings.json`은 불러올 때 1로 이관한다
    (`SettingsService.ClampWindowMode`). `version`은 올리지 않았다 — 나머지 필드는 그대로고
    값 하나가 이관될 뿐이라 파일 전체를 기본값으로 버릴 이유가 없다.
- **목록의 상한과 "테두리 없는 창"이 쓸 크기는 `Screen.currentResolution`이 아니라 모니터
  네이티브다** (`DisplayResolutions.NativeSize`, 2026-09-21 변경).
  - 에디터에서 `currentResolution`은 바탕화면 해상도지만 **빌드에서는 "지금 실행 중인
    해상도"다.** 그래서 빌드에서 1280×720으로 한 번 내려가면 그다음 실행부터 상한이
    1280×720이 되어 목록이 `HD` 한 칸으로 줄고, **사용자가 해상도를 다시 올릴 방법이
    없어진다.** 저장값까지 `Snap`으로 끌려 내려가 그 상태로 굳는다.
  - `Screen.resolutions`는 모니터가 지원하는 전체화면 해상도 목록이고 실행 중 해상도와
    무관하게 고정이므로, **그 최댓값**을 네이티브로 쓴다. 목록이 빈 환경(일부 가상
    디스플레이·헤드리스)에서만 `currentResolution`으로 내려간다.
  - `SettingsValues.CreateDefaults`의 기본 해상도도 같은 값을 쓴다.
  - **알려진 빈틈:** 상한이 "모니터가 낼 수 있는 최대"라서, 사용자가 Windows 바탕화면을
    네이티브보다 낮게 쓰면 목록에 바탕화면보다 큰 칸이 생긴다(창 모드에서 화면보다 큰 창).
    `Display.main.systemWidth/systemHeight`가 빌드에서 무엇을 돌려주는지 재 본 뒤
    "바탕화면 크기, 못 읽으면 `Screen.resolutions` 최댓값"으로 바꾸는 편이 안전하다.
    지금은 **목록이 줄어 되돌릴 수 없는** 더 심한 증상을 막는 쪽을 택했다.
- **수직동기화는 품질 레벨을 바꾼 뒤에 건다** (2026-09-21 변경). `vSyncCount`는 전역이
  아니라 **품질 레벨마다 저장되는 값**이라, `SetQualityLevel`이 그 레벨에 적혀 있던 값
  (우리 프로젝트는 세 레벨 모두 0)으로 덮어쓴다. 순서가 반대였을 때는 수직동기화를 켜도
  항상 0으로 눌렸다.
- **해상도 목록은 16:9 표준 몇 개로 고정한다** (2026-09-20 변경). 원본은
  `Assets/Game/App/Runtime/Settings/DisplayResolutions.cs`의 `Standards` 배열 하나뿐이고,
  칸을 늘리거나 줄이려면 거기만 고친다.

  | 꼬리표 | 해상도 |
  |---|---|
  | `HD` | 1280 × 720 |
  | `HD+` | 1600 × 900 |
  | `FHD` | 1920 × 1080 |
  | `QHD` | 2560 × 1440 |
  | `UHD` | 3840 × 2160 |

  - **모니터 네이티브보다 큰 표준은 뺀다.** 전부 걸러지면 `HD` 하나를 남긴다.
  - **네이티브 해상도가 표준에 없으면 맨 뒤에 `기본` 한 칸을 덧붙인다.** 16:9가 아닌
    모니터(개발 PC는 2880×1800, 16:10)에서 네이티브를 고를 수 없으면 화면이 늘어난다.
  - 목록은 항상 폭 오름차순이다 — 위가 낮은 해상도다.
  - 이전 방식(`Screen.resolutions` 그대로)은 개발 PC에서 **27칸**(4:3·5:4·16:10 혼재)이
    나와서 원하는 값에 닿기까지 화살표를 스무 번 눌러야 했다. 그래서 바꿨다.
- **해상도 행은 선택기가 아니라 드롭다운이다** (`UI_SettingsRowDropdown`). 칸마다
  `1920 × 1080 (FHD)`처럼 크기와 등급을 함께 찍는다. 선택기의 값 칸(332px)이나 슬라이더의
  값 칸(58px)에는 이 문구가 들어가지 않는다.
- **펼친 목록은 행이 아니라 창이 들고 있다** (`UI_SettingsDropdownList`, §9.2).
- **글자는 전부 가운데 정렬이고 세로로 한 줄에 선다.** 닫힌 상자의 값, 펼친 목록의 항목,
  바로 위 화면 모드 선택기의 값이 모두 상자 기준 **x = 220**에 온다. 화살표도 선택기의
  `›`와 같은 **x = 413**이다. 화면 탭에서 두 행이 위아래로 붙어 있어 어긋나면 눈에 띈다.
  - 닫힌 상자의 값 사각형은 선택기의 `ValueLabel`과 같다(x 54, 폭 332). 선택기의 왼쪽
    화살표 자리(54px)는 드롭다운에 없지만 비워 둔다.
  - 목록 항목은 상자 안쪽 여백 6px + 항목 안 214px = 220으로 맞춘다.
  - 화살표는 `Rect` 헬퍼의 pivot이 왼쪽 위라 **그대로 돌리면 49px 왼쪽으로 밀린다.**
    pivot을 자기 가운데로 옮기고 위치를 보정해 제자리에서 돌린다.
- **키보드는 목록을 열지 않는다.** 선택기와 같이 `←`/`→`로 값을 바로 옮기고 양 끝에서
  멈춘다. 목록은 마우스로 펼치는 길이다.
- **저장값은 목록 안의 값으로 스냅한다** (`SettingsService.Normalize` →
  `DisplayResolutions.Snap`). 목록에 없는 값이 저장된 채로 남으면 슬라이더가 가리키는
  칸과 저장값이 어긋나 `변경됨`이 뜨지 않는데 화면은 다른 크기로 뜬다.
- `windowMode == 테두리 없는 창`이면 해상도 행을 **비활성**한다. 자물쇠를 붙이고 보조
  설명을 `테두리 없는 창에서는 모니터 기본 해상도를 사용합니다.`로 바꾼다.
  *(2026-09-21: 실제로 넘기는 값이 바탕화면이 아니라 모니터 네이티브이므로 문구를 맞췄다.)*
  이때 `Screen.SetResolution`에는 저장값이 아니라 **모니터 네이티브 해상도**를 넘긴다 —
  안내한 대로 동작해야 한다. 여기서도 `Screen.currentResolution`을 쓰면 안 된다(위 참조):
  전체화면 1280×720으로 실행 중에 테두리 없는 창으로 바꾸면 바탕화면이 아니라
  1280×720으로 눌러앉는다.
- **비활성 행은 행 클래스가 자기 조작부까지 끈다.** `UI_SettingsRowBase.SetInteractable`은
  포커스 버튼만 끄므로, 각 행이 `SetInteractable`을 덮어써서 선택기 화살표·슬라이더·
  토글 버튼도 함께 끈다. 이게 없으면 잠긴 행을 **마우스로는 그대로 바꿀 수 있다.**
- **선택기는 순환하지 않는다.** §9.1 참조.

### 7.2 그래픽 품질 레벨 3단계 신설 — 확정

현재 `QualitySettings.asset`에는 `Mobile`, `PC` 두 레벨뿐이고 우리는 PC만 쓴다.
아래를 **이 작업에서 만든다.**

```text
Assets/Settings/
├─ Low_RPAsset.asset      신설  (PC_RPAsset 복제 후 하향)
├─ Low_Renderer.asset     신설
├─ PC_RPAsset.asset       기존  → "보통"에 대응
├─ High_RPAsset.asset     신설  (PC_RPAsset 복제 후 상향)
└─ High_Renderer.asset    신설
```

`ProjectSettings/QualitySettings.asset`의 레벨 배열을 `낮음 / 보통 / 높음` 3개로 맞추고
각 레벨의 `renderPipeline`에 위 에셋을 연결한다.

| 레벨 | 렌더 스케일 | 그림자 해상도 | 그림자 거리 | 안티앨리어싱 |
|---|---|---|---|---|
| 낮음 | 0.8 | Low (512) | 20m | 없음 |
| 보통 (= 기존 `PC`) | 1.0 | Medium (1024) | 50m | FXAA |
| 높음 | 1.0 | High (2048) | 80m | SMAA |

위 수치는 **출발점**이다. 실제 값은 Play Mode에서 보고 조정하되, 조정한 최종값을 이 표에
반영한다. **낮음에서도 낮·밤 조명 연출이 무너지지 않는지** 반드시 확인한다
(`Features/Drawing/Runtime/DayNightController.cs`).

> **`ProjectSettings/`는 전원이 공유하는 파일이다.** 이 변경은 MR에 반드시 포함하고,
> 품질 레벨 **인덱스**를 참조하는 코드가 없는지 착수 시 `grep`으로 먼저 확인한다.
> 저장은 인덱스가 아니라 이름(`낮음`/`보통`/`높음`)으로 한다 — §10.

### 7.3 소리 탭 (`audio`) — 8행

**지금 이 프로젝트에는 오디오 시스템이 없다.** 실측 결과:

- `Infrastructure/Audio/AudioManager.cs`, `AudioCatalog.cs`, `AudioRoot.cs`는 **본문이 비어
  있는 스텁**이고 `AppServices`에 등록조차 되어 있지 않다.
- `AudioMixer` 에셋이 없다 (검색 결과 Vivox 샘플의 것뿐).
- `AudioSource`를 쓰는 런타임 코드는 `Features/Combat/Runtime/ExplosionAudio.cs` 하나다.
- `Assets/Game` 아래 오디오 클립이 0개다.

따라서 **슬라이더가 조절할 대상을 이 작업에서 만든다.** 클립 제작은 범위 밖이지만,
골격이 없으면 설정 값이 아무 데도 닿지 않는다.

```text
Assets/Game/Infrastructure/Audio/
└─ Mixers/GameAudioMixer.mixer      신설
   ├─ Master
   │  ├─ BGM
   │  └─ SFX
   └─ 노출 파라미터: MasterVolume, BgmVolume, SfxVolume  (dB)
```

| id | 라벨 | 타입 | 범위 | 기본값 | 적용 대상 |
|---|---|---|---|---|---|
| `masterVolume` | 전체 음량 | 슬라이더 | 0–100 | 80 | `GameAudioMixer` `MasterVolume` |
| `bgmVolume` | 배경 음악 | 슬라이더 | 0–100 | 70 | `BgmVolume` |
| `sfxVolume` | 효과음 | 슬라이더 | 0–100 | 85 | `SfxVolume` |
| `voiceVolume` | 음성 대화 | 슬라이더 | 0–100 | 90 | Vivox 출력 볼륨 (§7.3.1) |
| `voiceOutputDevice` | 음성 출력 장치 | 선택기 | Vivox 장치 목록 | 시스템 기본 출력 | Vivox `SetActiveAudioOutputDeviceAsync` |
| `voiceInputDevice` | 음성 입력 장치 | 선택기 | Vivox 장치 목록 | 시스템 기본 입력 | Vivox `SetActiveAudioInputDeviceAsync` |
| `micMuted` | 마이크 음소거 | 토글 | 끔 / 켬 | 끔 | `IVoiceChatService.SetInputMuted(bool)` — **이미 있다** |
| `muteBackground` | 백그라운드 음소거 | 토글 | 끔 / 켬 | 켬 | `AudioListener.pause` (§2.2) |

**0–100 → dB 변환은 선형이 아니다.** `20 * log10(Mathf.Max(value, 1) / 100f)`를 쓰고,
값이 0이면 `-80dB`(믹서 최소)로 내린다. 슬라이더 값을 그대로 `volume`에 넣지 않는다.

#### 7.3.1 Vivox 게이트웨이를 넓혀야 한다

`IVivoxSdkGateway`가 지금 노출하는 것은 `IsInputMuted` / `SetInputMuted` 뿐이다
(`Features/VoiceChat/Runtime/VivoxSdkGateway.cs`). 다음을 **추가한다.**

```csharp
// IVivoxSdkGateway
IReadOnlyList<string> OutputDeviceNames { get; }
IReadOnlyList<string> InputDeviceNames { get; }
Task SetOutputDeviceAsync(string deviceName);
Task SetInputDeviceAsync(string deviceName);
void SetOutputVolume(int percent);   // Vivox는 -50~50 스케일이다. 0~100을 매핑한다
```

**Vivox 로그인 전에는 장치 목록이 비어 있다.** 시작 화면에서 설정을 열면 아직 로그인
전일 수 있으므로, 목록이 비면 선택기에 `시스템 기본 출력` 한 항목만 두고 행을
비활성하지 **않는다**(값은 저장하고 로그인 후 반영). 이 동작을 그대로 구현한다.

### 7.4 게임플레이 탭 (`gameplay`) — 3행

| id | 라벨 | 타입 | 범위 | 기본값 | 적용 대상 |
|---|---|---|---|---|---|
| `mouseSens` | 마우스 감도 | 슬라이더 | 1–100 | 50 | `PlayerCameraController._lookSensitivity` |
| `fov` | 시야각 | 슬라이더 | 60–110 | 85 | `PlayerCameraController` 평시 FOV |
| `profanityFilter` | 채팅 비속어 필터 | 토글 | 끔 / 켬 | 켬 | 채팅 표시 계층 (§7.4.2) |

#### 7.4.1 카메라에 값을 넣는 경로가 지금 없다

`PlayerCameraController`는 `InGameEntryPoint`가 **런타임에 붙이고 `Configure(...)`로
초기화한다**(`InGameEntryPoint.cs:250~262`). `_lookSensitivity`는 `[SerializeField]`
기본값 `0.06f`가 실제로 쓰이는 값이다 — 그 필드의 주석이 "씬에서 값을 바꿔도 다음 실행에
반영되지 않는다, **여기 기본값**이 실제로 쓰이는 값"이라고 적고 있다
(`PlayerCameraController.cs:29`). `_defaultFieldOfView`는 `Awake`에서
`_camera.fieldOfView`를 읽어 캐싱한다.

그래서 다음을 추가한다.

```csharp
// PlayerCameraController
public void ApplyUserSettings(float lookSensitivity, float baseFieldOfView);
```

- 감도 매핑: 슬라이더 1–100 → `0.02f ~ 0.14f` 선형. 기본 50이 현재 값 `0.06f`에 가깝게
  떨어지도록 잡는다. **기존 조작감을 말없이 바꾸지 않는다** (`Client/AGENTS.md` 엔지니어링 규칙).
- FOV는 평시 FOV만 바꾼다. 조준 FOV(`_aimFieldOfView`, `:49`)는 건드리지 않는다.
- `Configure(...)`에 인자를 더하지 말고 **별도 메서드로 둔다.** 설정은 게임 중에도
  바뀌지만 `Configure`는 조립 시점 한 번만 부르는 함수다.

**호출 지점은 `PlayerCameraController.Local`을 쓴다.** 2026-09-13 기준 이 static
프로퍼티가 생겨(`PlayerCameraController.cs:105`, `Awake`에서 `Local = this`) 로컬 카메라를
씬 탐색 없이 잡을 수 있다. `InGameEntryPoint`가 카메라 참조를 들고 있을 필요가 없어졌다.

```text
InGameEntryPoint가 Configure()를 부른 직후
  → SettingsService의 현재 값으로 ApplyUserSettings() 1회 호출
그 뒤
  → SettingsService.Changed 구독 → PlayerCameraController.Local?.ApplyUserSettings(...)
```

`Local`은 카메라가 파괴되면 `null`이 되므로(`:429`) **항상 `?.`로 접근한다.**
설정 창은 카메라가 없는 씬(시작 화면)에서도 열리니, 값이 닿을 대상이 없는 것이 정상이다.

- 감도 매핑 값이나 기본값을 바꿨다면 `Docs/Project/Dev/CURRENT_STATE.md`에 기록한다.

#### 7.4.2 비속어 필터는 클라이언트 표시 필터다

서버 명세서 §4.1의 결론이다. 서버가 800/801을 그대로 중계하고, **받은 쪽이 표시할 때만**
마스킹한다. 이유는 두 가지다.

1. 이 옵션은 **내가 보는 채팅**에 대한 개인 설정이다. 서버가 마스킹하면 방 전원에게
   강제되어 설정 항목으로서 성립하지 않는다.
2. 와이어 변경이 필요 없어 역할 A와의 합의가 걸리지 않는다.

구현 위치는 `UI_RoomChat`의 표시 직전이며, 단어 목록은
`Assets/Game/Features/Room/Config/ProfanityWordList.asset`(ScriptableObject)에 둔다.
`ChatService`가 받은 원문은 변형하지 않는다.

### 7.5 조작 탭 (`controls`) — 20행

§8이 소유한다.

---

## 8. 키 리바인딩

### 8.1 지금 상태 — 20행 전부 InputAction이다

`Features/Player/Input/PlayerControls.inputactions`의 `Player` 맵에는 17개 액션이 있다.
`Move`는 네 복합 part를 각각 한 행으로 표시하므로 조작 탭은 총 20행이다. 대기방 채팅도
`Chat` 액션으로 통합되어 설정에서 바꾼 키를 `WaitingRoomEntryPoint`가 그대로 읽는다.

**20행 전부를 v1에 넣는다.** 카메라 5행(1인칭·3인칭·시점 전환·프리룩·조준)이 지금 가장
알기 어려운 조작이라 설정에 노출할 값이 가장 크고, 이것들은 `[SerializeField] Key`로
인스펙터에 박혀 있어 사용자가 바꿀 길이 아예 없다.

### 8.2 정리 대상 — 파일과 줄

| 표시 라벨 | 현재 키 | 지금 위치 | 처리 |
|---|---|---|---|
| 앞/뒤/왼/오른쪽 이동 | W A S D | `PlayerControls.inputactions` `Move` 2DVector 복합 | **복합 part별로 리바인딩.** `Move/up` 등 4개를 각각 행으로 보여준다 |
| 달리기 | 왼쪽 Shift | 같은 파일 `Run` | 그대로 |
| 점프 | Space | `Jump` | 그대로 |
| 공격·사용 | 마우스 왼쪽 | `Attack` | 그대로 |
| 상호작용·집기 | E | `Interact` | 그대로 |
| 그리기·보강 | F | `Carry` | 그대로. **액션 이름이 `Carry`인데 의미는 그리기다** (`PlayerInteractor.cs:335` 주석). 이름은 바꾸지 말고 표시 라벨만 `그리기·보강`으로 둔다 |
| 밀기 | Q | `Push` | 그대로 |
| 던지기·재장전 | R | `Throw` | 그대로 |
| **장착 아이템 버리기** | G | `BazookaWeapon.cs:74`, `CatalogWeapon.cs:98`, `HitscanGun.cs:171`, `PickupStunWeapon.cs:153` — **같은 코드가 4곳에 복제됨** | 액션 `DropWeapon` 신설. 4곳을 공통 경로로 모은다 |
| **맨손 전환** | 1 | `PlayerInteractor.cs:508` `UpdateHeldItemHotkeys` (`:526`) | 액션 `Holster` 신설 |
| **아이템 꺼내기** | 2 | 같은 함수 (`:532`) | 액션 `EquipItem` 신설 |
| **1인칭 시점** | F1 | `PlayerCameraController.cs:15` `[SerializeField] Key` | 액션 `ViewFirstPerson` 신설 |
| **3인칭 시점** | F2 | `:16` | 액션 `ViewThirdPerson` 신설 |
| **시점 전환** | V | `:17` | 액션 `ViewToggle` 신설 |
| **프리룩** | 마우스 휠 클릭 | `:20` `eFreeLookButton` enum | 액션 `FreeLook` 신설 |
| **조준** | 마우스 오른쪽 | `PlayerCameraController` 견착 처리 | 액션 `Aim` 신설 |
| **채팅** | T | `WaitingRoomEntryPoint`의 고정 `Key.T` | 액션 `Chat`으로 이전하고 `소통` 그룹에 표시. 재바인딩한 키를 채팅 실행과 우측 안내가 함께 사용한다 |

> `PlayerInteractor.cs`의 주석이 이미 이렇게 적고 있다 — "키 자체는 Input System의
> Keyboard를 직접 읽습니다 … InputActionAsset에 바인딩을 추가해야 하므로, 그 전까지의
> 임시 배선입니다." 이 작업이 그 임시 배선을 걷어내는 작업이다.

**줄 번호는 2026-09-13 `342188f` 기준이다.** 착수 시 `grep -rn "gKey\|digit1Key"`로 다시
확인한다 — 위 4개 무기 파일의 `gKey` 줄 번호는 그날까지 바뀌지 않았지만, 이 저장소는
여러 명이 함께 쓴다.

`Tools/Runtime/DevWaitingRoomStage.cs:323`도 `gKey`를 읽지만 **이 작업의 대상이 아니다.**
샌드박스 씬 전용 개발 도구이고 플레이어 조작이 아니다. 검색 결과에 걸리더라도 건드리지
않는다.

### 8.3 다른 기능이 쓰는 키 — 두 단계로 나눈다

이전 판에서 "QTE 키를 예약 키로 금지"라고 썼는데 **그건 틀렸다.** `QteRunner.DeviceKeys`와
`QteKeys.Pool`을 읽어 보니 QTE 키 풀은 **`Q W E R A S D F` 8개**이고, 이건 이동(WASD)·
밀기(Q)·상호작용(E)·던지기(R)·그리기(F)의 **기본값 그 자체**다. 금지했다면 기본 조작
대부분을 바꿀 수 없게 된다.

#### 금지 (리바인딩 대상에서 제외)

액션 시스템 밖에서 직접 읽히고 다른 것으로 대체할 수 없는 키만 넣는다.

| 키 | 쓰는 곳 |
|---|---|
| `Esc` | UI 뒤로 (`GameInstance.PumpEscape`) |
| `Enter` | 확인·채팅 (`EndingEntryPoint.cs:58`) |
| `F8` | 네트워크 디버그 UI (`NetworkDebugUIInstaller.cs:29`) |
| `F9` | 잠금장치 디버그 오버레이 (`DoorLockDebugOverlay.cs:45`) |
| `F12` | 인게임 디버그 — 페이즈 강제 전환 (`InGameEntryPoint.cs:93`) |

누르면 재바인딩을 유지한 채 토스트 `이 키는 다른 기능이 쓰고 있어요.`를 띄운다.

#### 경고 (허용하되 알려 준다)

모드가 갈려 실제로는 공존하는 키다. 배정은 되고, 토스트로 한 번 알린다.

| 키 | 쓰는 곳 | 왜 공존하는가 |
|---|---|---|
| `B` | 브러시 순환 (`CanvasPainter.cs:243`) | 그리기 중에만 읽는다 |
| `X` | 지우개 토글 (`CanvasPainter.cs:248`) | 그리기 중에만 읽는다 |
| `1`~`8` | 팔레트 색 선택 (`CanvasPainter.cs:281` `HandleColorSelection`, `Digit1`~`Digit8` 중 `PaletteCount`까지) | `PlayerInteractor`가 그리기 중에는 아이템 전환을 막아 이미 공존시키고 있다 |

토스트 문구: `그리기 중에는 이 키가 "{기존 용도}"로 동작합니다.`

#### QTE 키는 바꿀 수 없다 — 안내만 한다

`eQteKey`의 클래스 주석이 못박고 있다 — 시퀀스는 **호스트/서버가 발급해 와이어로 넘어오는
값**이고 `QteKeys.Pool`의 순서를 바꾸면 와이어 정수의 의미가 달라진다. 즉 QTE 키는
사용자 설정의 대상이 아니다.

실제로 문제가 되지도 않는다. `QteRunner`의 주석대로 `DoorLock`이 `HoldsInteractorInPlace`를
켜서 QTE 중에는 이동과 상호작용이 잠기고, QTE는 **화면에 눌러야 할 글자를 그대로
표시**하므로 사용자는 보이는 대로 누르면 된다.

조작 탭 목록 맨 아래에 이 한 줄을 둔다 (§6.1, `SettingsQteNotice`).

```text
잠금장치 미니게임은 항상 Q W E R A S D F를 사용합니다. 화면에 표시된 글자를 그대로 누르세요.
```

### 8.4 충돌 규칙

- **같은 키를 두 액션에 배정할 수 없다.** 이미 쓰는 키를 누르면 모달 없이 토스트로
  `이미 "{기존 액션}"에 사용 중이에요.`를 띄우고 재바인딩을 유지한다(다시 누를 수 있게).
- **기본 키와 보조 키에 같은 값을 넣을 수 없다.**
- 슬롯을 비우는 것은 허용한다(`없음`). 단 `Move` 4방향과 `Attack`은 **기본 키를 비울 수
  없다** — 비우면 게임이 진행 불가다. 비우려 하면 거부 토스트.

### 8.5 저장

`InputActionAsset.SaveBindingOverridesAsJson()` 문자열을 그대로 `gameSettings.json`의
`inputOverrides` 필드에 넣는다. 복원은 `LoadBindingOverridesFromJson()`.
**액션을 새로 만들면 기존 override 문자열과 어긋날 수 있으므로** §10의 `version`을 올린다.

**"그대로"가 규칙이다 — 내용을 뜯어보고 거르지 말 것** (2026-09-21).
예전에는 저장 직전에 문자열 안에 `"overridePath"`라는 키가 있는지 보고 없으면 통째로
버렸는데, **InputSystem이 실제로 쓰는 키는 `"path"`다.** 그래서 바꾼 키가 전부 조용히
사라졌다 — 설정 창에는 새 키가 보이는데 게임에서는 예전 키로 움직였다.

거를 필요도 없다. 오버라이드가 하나도 없으면 `SaveBindingOverridesAsJson()`이 **이미 빈
문자열을 돌려준다**(확인함). 형식 판별은 불러오는 쪽(`LoadBindingOverridesFromJson`)에
맡긴다.

정규화(공백뿐인 문자열 → 빈 문자열)는 **값의 주인인 `SettingsService.SetInputOverrides`
하나가** 한다. `UI_Settings`는 `SaveBindingOverridesAsJson()` 결과를 그대로 넘기고,
같은 값이면 서비스가 알아서 무시하므로 부르는 쪽에서 비교하지 않는다. 공백만 든 문자열이
저장되면 `AnyDirty`가 괜히 켜져 `변경됨`이 뜬다.

---

## 9. 공통 컴포넌트

### 9.1 선택기는 `UIOptionSelector`를 그대로 쓸 수 없다

`UI/Runtime/Core/Components/UIOptionSelector.cs`의 `Move()`는 **값을 순환**한다. 라운드
3/5나 공개/비공개처럼 값이 둘일 때를 위한 설계이고 주석에도 그렇게 적혀 있다.

설정에서는 순환이 해롭다. 해상도 목록 끝에서 `›`를 한 번 더 누르면 1280×720으로 돌아가
버린다. 그래서 **순환 여부를 옵션으로 추가한다.**

```csharp
// UIOptionSelector
[SerializeField] private bool _wrapAround = true;   // 기존 동작이 기본값
public void SetWrapAround(bool value);
```

`_wrapAround == false`일 때는 양 끝에서 해당 화살표 버튼을 `interactable = false`로 만든다
(프로토타입도 `disabled` 처리한다). **기존 호출부(`UI_CreateRoom`)의 동작이 바뀌지 않도록
기본값은 `true`로 둔다.**

### 9.2 드롭다운 목록은 행이 아니라 창이 들고 있다

설정 행은 스크롤 뷰 안에 있고 그 뷰포트에 `RectMask2D`가 걸려 있다. 목록을 행의 자식으로
두면 **아래로 펼친 부분이 뷰포트 경계에서 잘린다.** TMP의 `TMP_Dropdown`도 펼친 목록을
드롭다운 자신의 부모 아래에 붙이므로 같은 문제가 생긴다 — 그래서 쓰지 않는다.

`UI_Settings`가 `UI_SettingsDropdownList`를 **창 루트 아래**(마스크 밖)에 하나만 만들고,
행은 자기 상자의 `RectTransform`만 넘긴다. 목록은 그 아래에 붙고, 아래로 넘치면 위로
뒤집는다. 행은 탭을 옮길 때마다 새로 만들어지므로 목록을 행에 두면 수명도 맞지 않는다.

닫아야 하는 자리는 네 곳이다 — 탭 전환(`SelectTab`), 목록 다시 그리기(`RenderTab`),
방향키 이동(`OnRowMove`), 창 닫기(`OnClosed`). `OnEscape`는 **목록을 먼저 닫고 창은
남긴다.**

> 목록 상자의 크기는 항목 수에 따라 열 때 정해진다. `Panel` 헬퍼는 안쪽 면을 만들 때의
> 크기로 고정하므로, 드롭다운 목록에서만 안쪽 면과 `Content`를 부모에 맞춰 늘어나게
> 바꾼다. 안 그러면 **테두리만 길어지고 종이색은 처음 높이까지만 칠해진다.**

### 9.3 슬라이더

Unity `Slider`를 쓴다. `wholeNumbers = true`, 드래그·키보드·클릭이 모두 동작한다.
값 라벨은 `TextMeshProUGUI`로 슬라이더 우측 58px에 우측 정렬한다. 채운 구간은 킷의
"연한 잎색", 손잡이는 종이색에 목재 테두리다 — **손잡이를 목재 버튼으로 만들지 않는다**
(검토서 P1 "목재 자산 과다 사용").

### 9.4 토스트

`ToastPresenter`는 `OnGUI` 기반 프로토타입이고 그 클래스 주석이 "최종 인터페이스가
아니다"라고 못박고 있다. 설정 창은 **`UI_RandomJoinFailureToast`와 같은 `UIToast` 파생**
으로 `UI_SettingsToast`를 만들어 쓴다. 하단 중앙, 화면 아래에서 122px, 2.2초 후 사라짐.

| 상황 | 문구 |
|---|---|
| 적용 성공 | `설정을 적용했어요.` |
| 기본값 복원 | `{탭 이름} 설정을 기본값으로 되돌렸어요.` |
| 재바인딩 취소 | `키 변경을 취소했어요.` |
| 키 충돌 | `이미 "{액션}"에 사용 중이에요.` |
| 금지 키 | `이 키는 다른 기능이 쓰고 있어요.` |
| 경고 키 | `그리기 중에는 이 키가 "{기존 용도}"로 동작합니다.` |
| 비울 수 없는 키 | `이 조작은 기본 키를 비울 수 없어요.` |
| 화면 설정 복원 | `이전 화면 설정으로 되돌렸어요.` |

프로토타입의 `0.5초 hue-rotate` 성공 피드백은 쓰지 않는다(검토서 P2).

---

## 10. 저장 형식

`LocalProfileStore`와 **같은 패턴**이다. 경로 규칙도 같다.

```text
<앱 루트>/json/gameSettings.json
```

`Application.dataPath`의 부모. 실패 시 `Application.persistentDataPath`.

```json
{
  "version": 2,
  "display":  { "windowMode": 1, "resolutionWidth": 1920, "resolutionHeight": 1080,
                "vsync": false, "graphicPreset": "보통" },
  "audio":    { "master": 80, "bgm": 70, "sfx": 85, "voice": 90,
                "voiceOutputDevice": "", "voiceInputDevice": "",
                "micMuted": false, "muteBackground": true },
  "gameplay": { "mouseSens": 50, "fov": 85, "profanityFilter": true },
  "inputOverrides": "{\"bindings\":[...]}"
}
```

규칙:

- `JsonUtility` + `[Serializable]` 중첩 클래스. `LocalProfileStore`와 같은 방식이다.
- **해상도는 인덱스가 아니라 실제 폭·높이로 저장한다.** 모니터가 바뀌면 인덱스가 다른
  해상도를 가리킨다. 불러올 때 목록에서 같은 값을 찾고, 없으면 가장 가까운 값을 쓴다.
- **그래픽 품질은 인덱스가 아니라 레벨 이름으로 저장한다.** §7.2에서 레벨 배열을 바꾸는
  만큼, 나중에 레벨이 또 늘면 인덱스는 다른 것을 가리킨다. 이름을 못 찾으면 `보통`.
- 음성 장치는 **이름 문자열**로 저장한다. 빈 문자열이 "시스템 기본"이다. 다음 실행에
  그 장치가 없으면 조용히 기본으로 떨어뜨린다.
- **지금 `version`은 2다** (`SettingsValues.version`). 필드를 더하거나 의미를 바꾸면 올린다.
  단, 값 하나가 이관될 뿐인 변경(예: 2026-09-21 `windowMode` 0 → 1)에는 올리지 않는다 —
  올리면 나머지 설정까지 전부 기본값으로 버려진다.
- `version`이 다르거나 파싱에 실패하면 **전체를 기본값으로 시작하고 파일을 덮어쓰지
  않는다.** 예외는 삼키되 `Debug.LogWarning`으로 한 줄 남긴다.
- 파일이 없는 첫 실행은 오류가 아니다.
- 저장은 `적용`을 눌렀을 때만 한다. 창을 열었다는 이유로 쓰지 않는다.

---

## 11. 에셋

### 11.1 재사용 — 새로 만들 필요 없는 것

`Assets/Game/UI/RoomBrowser/Textures/`의 스프라이트를 그대로 쓴다. **복사하지 않고 참조
한다.**

| 스프라이트 | 쓰는 곳 |
|---|---|
| `window_frame_9slice.png` | 바깥 보드 프레임 |
| `window_password_modal_blank.png` | `UI_SettingsModal` 배경 |
| `button_wood_blank / hover / pressed.png` | 뒤로 가기, 적용, 모달 주 행동 |
| `input_paper_blank.png` | 선택기·슬라이더 트랙·키캡 바탕 (9-slice) |
| `selector_paper_arrows_blank.png` | 선택기 |
| `icon_lock.png` | **비활성 행 표시 전용** (§2.2) |
| `icon_back.png` | 뒤로 가기 |
| `scrollbar_vertical.png` | 설정 목록 스크롤바 |

**`UI/Shared/`로 승격하지 않는다 — 확정.** 두 화면이 같은 것을 쓰므로 승격이 이론상
맞지만, `.meta` GUID를 보존하며 옮기려면 `AssetDatabase.MoveAsset` 에디터 스크립트가
필요하고(`AGENTS.md` 저장소 경계), 그 과정에서 이미 동작 중인 방 UI 세 화면의 스프라이트
참조가 걸린다. **동작하는 화면을 건드리는 위험을 새 화면 작업에 끼워 넣지 않는다.**
승격이 필요하면 설정 창이 끝난 뒤 단독 작업으로 한다.

### 11.2 새로 필요한 것

| 필요한 것 | 현재 상태 |
|---|---|
| 되돌림 화살표 (reset 모달) | **`icon_revert.png` 생성 완료** — §11.5 |
| 연필 (discard 모달, 헤더 `변경됨`) | **`icon_pencil.png` 생성 완료** — §11.5 |
| 모니터 (revert 모달) | **`icon_monitor.png` 생성 완료** — §11.5 |
| 슬라이더 손잡이 | Unity 내장 `UI/Skin/Knob.psd` 사용 중. 아트가 나오면 교체한다 |

**임시 대체를 썼으면 이 문서에 기록하고 아트가 나오면 교체한다.**
`ROOM_BROWSER_UI.md` §13.1이 같은 방식으로 기록해 두었다.

### 11.5 기호 아이콘은 폰트 문자가 아니라 스프라이트다

**처음 구현은 모달 기호를 TMP 텍스트(`↶` `✎` `▣`)로 찍었고, 그건 실패했다.**
문화재돌봄체에 세 글리프가 모두 없어서 실행하면 전부 `□`로 치환됐다. `HasCharacter()`로
확인한 결과는 아래와 같다.

| 문자 | 코드 | 결과 |
|---|---|---|
| `↶` 되돌림 | U+21B6 | **없음** |
| `✎` 연필 | U+270E | **없음** |
| `▣` 모니터 | U+25A3 | **없음** |
| `✓` 체크 | U+2713 | **없음** |
| `‹` `›` `←` `↑` `↓` `→` `×` | — | 있음 |

폴백 폰트를 얹으면 그 글자만 서체가 달라져 디자인 킷 §1("다른 서체를 섞지 않는다")에
어긋난다. 그래서 **스프라이트로 그린다.**

```text
Assets/Game/UI/Settings/Textures/
├─ icon_revert.png     기본값 복원 모달
├─ icon_pencil.png     미저장 경고 모달 + 헤더 `변경됨` 표시
└─ icon_monitor.png    화면 설정 확인 모달
```

`Tools/Editor/SettingsIconGenerator.cs`가 거리장(SDF)으로 128×128 PNG를 그려
`Tools/SSketch/설정 아이콘 재생성`으로 다시 만들 수 있다. 빌더도 시작할 때
`EnsureIcons()`를 부르므로 따로 실행할 필요는 없다.

- **흰색 실루엣으로 굽고 색은 `Image.color`로 입힌다.** 색을 텍스처에 구우면 비활성·강조
  상태에서 같은 스프라이트를 다시 쓸 수 없다.
- 생성 마커를 importer `userData`에 남겨 중복 생성을 막는다. 모양을 고치면 **마커 버전을
  올려야** 다시 생성된다.
- 아트가 손그림 아이콘을 주면 이 PNG만 교체하고 생성기는 지운다. 참조는 `Image.sprite`
  하나뿐이라 교체 비용이 없다.

> 작은 크기에서 읽히게 만드는 데 두 번 손봤다. 되돌림 화살표의 촉은 **선 두 개가 아니라
> 채운 삼각형**이어야 하고(선이면 호와 겹치는 쪽이 묻혀 그냥 굵은 호로 보인다), 밑변이
> 선 두께의 두 배는 되어야 한다. 모니터는 화면과 받침 사이에 목이 보일 자리를 비워야
> 상자로 보이지 않는다.

### 11.3 경로

```text
Assets/Game/UI/Settings/
└─ Textures/          이 화면 전용 이미지만
```

행 프리팹과 화면 프리팹은 기존 배치에 맞춰 `Assets/Game/UI/Prefabs/`에 둔다.

### 11.4 서체 — 문화재돌봄체를 도입한다

**KCC 간판체를 쓰지 않는다.** "간판체를 쓰니 게임 분위기가 너무 오래된 것 같다"는
피드백이 있었고, 그래서 프로토타입이 **문화재돌봄체**로 만들어졌다. 프로토타입 HTML의
`@font-face { font-family: 'HeritageCare' }`가 바로 이 서체다 — `HeritageCare-Regular.ttf`
/ `HeritageCare-Bold.ttf`는 `문화재돌봄체 Regular.ttf` / `문화재돌봄체 Bold.ttf`와 같은
파일이다(각각 807,264 / 788,332 바이트로 일치). 웹용 대체 서체가 아니라 **의도된 선택**이다.

원본: `C:\Users\SSAFY\Desktop\문화재돌봄체\` (Regular, Bold 2종)

#### 파일과 에셋 이름

리포지토리에 넣을 때는 **ASCII 이름**을 쓴다. `Resources.Load`가 경로 문자열을 쓰는데
한글 + 공백 경로는 플랫폼·인코딩에 따라 말썽이 나고, 기존 폰트도 전부 ASCII다
(`KCC-Ganpan.ttf`, `StartFont.ttf`). 프로토타입이 쓴 이름을 그대로 가져온다.

```text
Assets/Game/Shared/Fonts/Resources/Fonts/
├─ HeritageCare-Regular.ttf      ← 문화재돌봄체 Regular.ttf
├─ HeritageCare-Bold.ttf         ← 문화재돌봄체 Bold.ttf
├─ HeritageCare SDF.asset        생성물 (Regular)
└─ HeritageCare Bold SDF.asset   생성물 (Bold)
```

**서체 이름은 어디까지나 "문화재돌봄체"다.** 파일명만 ASCII이고, 문서·크레딧·라이선스
고지에는 원래 이름을 쓴다.

#### 에셋 생성 — 기존 생성기를 복제한다

`Shared/Fonts/Editor/RoomBrowserTmpFontAssetGenerator.cs`와 **같은 모양**으로
`HeritageCareTmpFontAssetGenerator.cs`를 만든다. 새 방식을 만들지 않는다.

그 생성기가 이미 갖춘 것을 그대로 가져온다.

- `[InitializeOnLoad]` + `EditorApplication.delayCall` — 받자마자 자동 생성
- `AssetImporter.userData`에 생성 마커(`heritage-care-v1`) — 중복 생성 방지
- `GlyphRenderMode.SDFAA`, 1024×1024, `AtlasPopulationMode.Dynamic`,
  `isMultiAtlasTexturesEnabled = true`
- `TryAddCharacters(InitialCharacters, ...)`로 초기 글리프 예열
- 메뉴 `Tools/UI/Regenerate Heritage Care TMP Font`

`InitialCharacters`는 **설정 창에 실제로 나오는 글자**로 채운다 — 탭 이름, 20개 조작
라벨, 보조 설명, 모달 문구, 토스트 문구, 키 이름(`Shift`, `Space`, `마우스 왼쪽` …),
숫자와 영문 대소문자. 동적 아틀라스라 빠진 글자도 런타임에 채워지지만, 예열이 없으면
창을 처음 열 때 한 프레임 끊긴다.

**Bold는 가짜 굵기로 때우지 않는다.** `HeritageCare SDF`의 Font Weights 테이블 700 슬롯에
`HeritageCare Bold SDF`를 연결한다. TMP의 합성 굵기는 획이 뭉개져서, 손글씨 계열에서는
차이가 크게 난다.

#### 코드에서 쓰는 법

`RoomBrowserFonts`와 같은 모양의 정적 헬퍼를 하나 더 둔다.

```csharp
public static class HeritageFonts   // Shared/Fonts/HeritageFonts.cs
{
    // "Fonts/HeritageCare SDF"
    public static TMP_FontAsset Font { get; }
    public static bool TryApply(TMP_Text text);
}
```

설정 창의 모든 `TMP_Text`는 `HeritageFonts.TryApply(label)`을 부른다.
`UIFonts.TryApplyDefault`도 `RoomBrowserFonts.TryApply`도 쓰지 않는다.

#### 지금은 화면마다 서체가 달라진다 — 알고 넘어간다

디자인 킷 §1은 "다른 서체를 섞지 않는다"고 한다. 그런데 이 작업이 끝나면 **시작 화면과
방 UI는 KCC 간판체, 설정 창은 문화재돌봄체**가 된다. 한동안 섞인다.

이것을 이 작업에서 해결하지 않는 이유는, 전면 교체가 **글꼴 교체가 아니라 레이아웃
재검수**이기 때문이다. 서체가 바뀌면 글자 폭과 줄 높이가 달라져 간판 문구, 방 목록 5열,
비밀번호 모달의 글자가 넘치거나 잘릴 수 있다. 이미 시안 대조까지 끝난 화면들
(`ROOM_BROWSER_UI.md` §14~§19)을 다시 맞춰야 하고, 그건 설정 창 작업에 끼워 넣을 크기가
아니다.

**방향은 정해 둔다 — 프로젝트 공용 본문 서체를 문화재돌봄체로 통일한다.** 설정 창이 첫
적용 대상이고, 나머지 화면 전환은 별도 작업으로 뺀다. 전환이 끝나면 `HeritageFonts`가
`UIFonts.Default` 자리를 받고 `RoomBrowserFonts`는 지운다. 서체 적용이 세 헬퍼에
모여 있어서 교체 자체는 경로 한 줄씩이다 — 시간은 전부 레이아웃 확인에 든다.

후속 작업 범위: `UI_StartBG`, `UI_CreateRoom`, `UI_RoomJoin`, `UI_StartRoomRow`,
`UI_RoomPasswordModal`, `UI_WaitingRoom`, `UI_RoomChat`, `UI_MorningReview`.

#### 그 외

- **LFS는 건드리지 않는다.** `*.ttf`는 LFS 대상이 아니고(루트 `.gitattributes`는
  `tga/fbx/psd/ai`뿐, `Client/.gitattributes`는 `blend`와 png 일부), 두 파일 합쳐
  약 1.6MB라 일반 blob으로 충분하다. 참고로 `KCC-Ganpan.ttf`는 10.6MB가 일반 blob으로
  들어가 있다.
- **라이선스 고지를 같이 넣는다.** 빌드에 포함되어 배포되는 서체다.
  `Assets/Game/Shared/Fonts/Resources/Fonts/LICENSE-fonts.md`에 서체 이름(문화재돌봄체),
  배포처, 사용 범위를 적는다. 지금 저장소에 폰트 라이선스를 적어 둔 곳이 없으므로
  이 파일이 첫 기록이 된다.
- **기존 폰트 에셋을 지우지 않는다.** `KCC-Ganpan SDF`와 `StartFont SDF`는 다른 화면이
  아직 쓴다. 위 후속 작업이 끝날 때까지 그대로 둔다.

---

## 12. 에디터 빌더

`RoomBrowserUIBuilder.cs`와 같은 방식으로 만든다. 씬·프리팹을 손으로 조립하지 않는다.

```text
Tools/SSketch/설정 UI 재생성
→ Assets/Game/UI/Prefabs/UI_Settings.prefab
→ Assets/Game/UI/Prefabs/UI_SettingsModal.prefab
→ Assets/Game/UI/Prefabs/UI_SettingsToast.prefab
→ Assets/Game/UI/Prefabs/UI_SettingsRowSelector.prefab
→ Assets/Game/UI/Prefabs/UI_SettingsRowToggle.prefab
→ Assets/Game/UI/Prefabs/UI_SettingsRowSlider.prefab
→ Assets/Game/UI/Prefabs/UI_SettingsRowKeyBind.prefab
```

- 스프라이트 경로는 `RoomBrowserUIBuilder`처럼 `const string`으로 모아 둔다.
- TMP 폰트는 `Fonts/HeritageCare SDF`를 로드해 적용한다 (§11.4). Bold가 필요한 요소는
  `fontStyle`에 `Bold`를 주고, Font Weights 테이블이 `HeritageCare Bold SDF`를 잡는다.
- 기본 상태에서 모달과 행 프리팹은 **비활성**이다.
- 버튼의 인스펙터 `On Click()`은 **비워 둔다** (`UI_DEVELOPMENT_RULES.md` §7).

---

## 13. 작업 순서

각 단계가 끝날 때마다 컴파일 오류 0 / Console 새 경고 0을 확인한다.

| 순서 | 작업 | 산출물 |
|---:|---|---|
| 1 | `SettingsDefinition` + `SettingsValues` + `LocalSettingsStore` + `SettingsService` | 값이 저장·복원된다 (UI 없음, EditMode 테스트로 확인) |
| 2 | `AppServices`에 `SettingsService` 등록, `AppCompositionRoot` 배선 — **`GameLoopClientService`가 들어간 방식을 그대로 따른다** (§4.1) | 어느 씬에서도 `Services.Settings`로 접근 가능 |
| 3 | **품질 레벨 3단계 신설** (§7.2) + `DisplayApplier` / `QualityApplier` | 화면 모드·해상도·수직동기화·품질이 실제로 바뀐다 |
| 4 | `GameAudioMixer` 신설 + `AudioManager` 구현 + `AudioApplier` | 음량 슬라이더 값이 믹서에 닿는다 |
| 5 | Vivox 게이트웨이 확장 (§7.3.1) + 음성 장치·볼륨 적용 | 장치 목록이 뜨고 선택이 반영된다 |
| 6 | **하드코딩 키 11종을 InputAction으로 이전** (§8.2) | 기존 조작이 그대로 동작한다 — **여기서 회귀가 나면 아래로 진행하지 않는다** |
| 7 | **문화재돌봄체 임포트 + TMP 에셋 2종 생성 + `HeritageFonts`** (§11.4) | 아무 TMP 텍스트에 붙여 한글·영문·숫자·Bold가 다 보인다 |
| 8 | 에디터 빌더 + 프리팹 7종 생성 | 화면이 뜬다 (동작 없음) |
| 9 | `UI_Settings` / 행 클래스 4종 / `UI_SettingsModal` / `UI_SettingsToast` | 조작·모달·토스트가 동작한다 |
| 10 | 키보드 조작 모델 + Esc 분기 (§5), 헤더 탭 설명 전환 (§6.1.1) | 안내 문구와 실제 동작이 일치한다 |
| 11 | `MainMenuEntryPoint` 연결, `UIOptionSelector` 순환 옵션 (§9.1) | 메인 메뉴에서 열고 닫힌다 |
| 12 | 마우스 감도·FOV 주입 (§7.4.1), 비속어 필터 (§7.4.2) | 인게임에 값이 닿는다 |

**3단계와 6단계가 위험하다.**

- 3단계는 `ProjectSettings/`를 건드려 **전원에게 영향**을 준다. 착수 전 품질 레벨 인덱스를
  참조하는 코드가 없는지 `grep`으로 확인하고, 별도 커밋으로 끊는다.
- 6단계는 조작 전체를 옮긴다. 설정 창과 독립적으로 검증할 수 있으므로 별도 커밋으로
  끊고, Play Mode에서 이동·공격·그리기·시점 전환·아이템 전환·잠금장치 QTE를 전부 눌러
  본 뒤 다음으로 간다.

**7단계는 앞 단계에 의존하지 않는다.** 폰트는 1~6과 무관하므로 먼저 해도 되고, 오히려
먼저 받아 두면 8단계 빌더가 처음부터 제 서체로 화면을 찍는다. 8단계보다 **앞이기만**
하면 된다.

---

## 14. 검증 체크리스트

**"컴파일된 것"을 완료로 보고하지 않는다** (`Client/AGENTS.md`). 아래는 실제로 눌러 본
결과를 적는다.

### 서체와 헤더
- [ ] 설정 창의 모든 글자가 **문화재돌봄체**로 나온다 (KCC 간판체가 섞이지 않는다)
- [ ] Bold 요소가 **진짜 Bold 페이스**로 나온다 (TMP 합성 굵기가 아니다 — 획이 뭉개지지 않는다)
- [ ] 20개 조작 라벨·모달 문구·토스트 문구에 네모(글리프 누락)가 없다
- [ ] 창을 **처음 열 때** 글리프 생성으로 프레임이 끊기지 않는다 (`InitialCharacters` 예열 확인)
- [ ] `LiberationSans SDF`로 떨어진 텍스트가 하나도 없다
- [ ] 헤더 둘째 줄이 탭을 바꿀 때마다 해당 설명으로 바뀐다 (§6.1.1)
- [ ] 헤더 둘째 줄이 `변경됨` 표시와 겹치지 않는다

### 레이아웃
- [ ] 1920×1080에서 보드 프레임 안쪽에 모든 내용이 들어온다
- [ ] 1280×720, 2560×1440, 3840×2160에서 `CanvasScaler`로 비율이 유지된다
- [ ] 조작 탭 20행이 스크롤되고, `기본 키`/`보조 키` 머리말이 상단에 고정된다
- [ ] 조작 탭 맨 아래 QTE 안내 한 줄이 보인다 (§8.3)
- [ ] 탭을 바꿨다 돌아와도 스크롤 위치가 유지된다
- [ ] 항목이 적은 탭(게임플레이 3행)에서 목록이 세로 중앙에 온다

### 동작
- [ ] `↑`/`↓`가 행을 옮기고 `←`/`→`가 값을 바꾼다 — **화면 안내 문구와 일치한다**
- [ ] 비활성 행을 방향키가 건너뛴다
- [ ] 변경이 없으면 `적용` 버튼이 실제로 `interactable = false`다
- [ ] `변경됨` 표시가 행의 연필점과 중복되지 않는다 (한 종류만 쓴다)
- [ ] 슬라이더가 드래그·클릭·키보드 셋 다 동작한다
- [ ] 해상도 상자를 누르면 목록이 펼쳐지고, **스크롤 뷰 경계에서 잘리지 않는다**
- [ ] 목록에서 고르면 값이 바뀌고 목록이 닫힌다. 고른 칸은 굵게 + 잎색으로 표시된다
- [ ] 목록을 열어 두고 바깥을 누르면 닫힌다. Esc는 **목록만** 닫고 설정 창은 남는다
- [ ] 탭을 옮기면 열려 있던 목록이 닫힌다
- [ ] 해상도를 바꾸고 `적용` → 15초 카운트다운이 돌고, 두지 않으면 되돌아간다
- [ ] 테두리 없는 창으로 바꾸면 해상도 상자를 **마우스로도** 못 펼친다
- [ ] 카운트다운 중 Esc가 `이전 설정으로`와 같이 동작한다
- [ ] 변경이 있는 채로 `뒤로` → 미저장 모달이 뜬다
- [ ] 모달이 열릴 때 포커스가 주 행동으로 가고, 닫으면 원래 자리로 돌아온다
- [ ] Tab이 모달 밖으로 나가지 않는다

### 키 리바인딩
- [ ] 20행 전부가 실제 키로 반영된다 (Play Mode에서 하나씩 눌러 확인)
- [ ] `소통 > 채팅`의 기본 T를 다른 키로 바꾸면 대기방 채팅과 우측 키 안내가 함께 바뀐다
- [ ] 재바인딩 중 Esc가 **취소**이고 창을 닫지 않는다
- [ ] 재바인딩 중 방향키·Enter가 UI 포커스를 옮기지 않는다
- [ ] 마우스 좌/우/휠 클릭이 바인딩된다
- [ ] 금지 키(Esc/Enter/F8/F9/F12)가 거부된다
- [ ] 경고 키(B/X/1~8)는 **배정되고** 토스트만 뜬다
- [ ] **이동 키를 WASD가 아닌 다른 키로 바꾼 뒤 잠금장치 QTE가 정상 동작한다** — QTE는
      화면에 뜬 글자(Q W E R A S D F)를 그대로 받는다
- [ ] 같은 키 중복 배정이 거부된다
- [ ] `Move` 기본 키와 `Attack` 기본 키를 비울 수 없다
- [ ] 게임을 껐다 켜도 바인딩이 유지된다 — **`gameSettings.json`의 `inputOverrides`가
      실제로 비어 있지 않은지** 눈으로 확인한다. 설정 창 표시만 보면 저장이 통째로
      버려져도 알 수 없다 (§8.5)

### 적용 경로
- [x] 화면 모드 **2종**(테두리 없는 창 / 창 모드)이 실제로 바뀐다 — **빌드에서** 확인한다.
      에디터는 `Application.isEditor`에서 이 구간을 통째로 건너뛴다
      *(2026-09-21 빌드 실행. 창 모드 클라이언트 영역이 요청값과 정확히 일치, 제목표시줄 있음)*
- [x] 테두리 없는 창이 **모니터 네이티브**로 뜬다. 1280×720으로 실행하다 바꿔도
      1280×720에 눌러앉지 않는다
      *(2026-09-21 빌드 실행. 720p 실행 직후 띄워 2880×1800 측정, 제목표시줄 없음)*
- [ ] **낮은 해상도로 실행한 다음 다시 설정을 열어도 목록이 줄지 않는다** — 빌드에서
      1280×720으로 내렸다가 다시 열어 5칸이 그대로인지 본다
      *(상한 계산은 위 항목으로 확인했지만, 빌드에서 목록을 눈으로 세어 보지는 않았다.)*
- [x] 수직동기화를 켜고 품질 레벨을 함께 바꿔도 `vSyncCount`가 1로 남는다 (품질 레벨이
      덮어쓰지 않는다)
      *(2026-09-21 빌드 실행. 품질 `높음`과 함께 켜서 `수직동기화 1` 확인)*
- [ ] **바탕화면을 네이티브보다 낮게 쓰는 환경**에서 목록에 바탕화면보다 큰 칸이 생기지
      않는지 본다 — 창 모드에서 화면보다 큰 창이 될 수 있다 (미검증 위험, §7.1)
- [ ] 품질 3단계에서 낮·밤 조명 연출이 무너지지 않는다
- [ ] 품질 레벨 인덱스를 참조하던 기존 코드가 없다 (grep 결과 첨부)
- [ ] 음량 슬라이더가 믹서 dB에 반영된다 (0에서 완전 무음)
- [ ] Vivox 로그인 **전**에 설정을 열어도 예외가 나지 않는다
- [ ] Vivox 로그인 **후** 장치 목록이 채워진다
- [ ] 마우스 감도·FOV가 인게임 카메라에 반영된다
- [ ] 비속어 필터를 끄면 원문이, 켜면 마스킹이 보인다 (`ChatService` 원문은 불변)

### 저장
- [ ] 첫 실행(파일 없음)에서 기본값으로 뜨고 예외가 없다
- [ ] 파일을 손상시켜도 기본값으로 뜨고 파일을 덮어쓰지 않는다
- [ ] 모니터를 바꿔 저장된 해상도가 목록에 없을 때 가장 가까운 값으로 떨어진다
      (`SettingsServiceTests`의 해상도 목록 테스트 8건이 이 규칙을 잠근다)
- [ ] 품질 레벨 이름을 못 찾으면 `보통`으로 떨어진다

### 문서
- [ ] `Docs/Project/Dev/CURRENT_STATE.md`에 설정 창 절을 추가했다
- [ ] `Docs/Project/Dev/HANDOFF.md`에 확인·변경 파일과 **실제 수행한 검증**을 적었다
- [ ] `Docs/Project/Dev/DEV_LOG.md`에 한 줄 남겼다
- [ ] 조작 기본값이나 감도 매핑을 바꿨다면 `CURRENT_STATE.md`에 기록했다
- [ ] 임시 대체 아이콘을 썼다면 §11.2에 기록했다
- [ ] 폰트 라이선스 고지 파일을 넣었다 (§11.4)
- [ ] 서체가 화면마다 다른 상태임을 `CURRENT_STATE.md`에 적고, 전면 교체를 후속 작업으로
      남겼다 (§11.4)

---

## 15. 결정 기록 (2026-09-13)

이전 판의 열린 질문 6건을 확정한 내용이다. 본문에 이미 반영돼 있고, 이 절은 **왜 그렇게
정했는지**를 남긴다. 뒤집으려면 여기 근거부터 확인한다.

| # | 결정 | 근거 | 반영 위치 |
|---:|---|---|---|
| 1 | 그래픽 품질 **3단계 신설** | 2단계는 "품질 설정"이라 부를 폭이 안 나오고, 4단계는 구분되는 화질 차이를 낼 근거가 없다. `ProjectSettings/` 변경이 따르므로 별도 커밋으로 끊는다 | §2.2, §7.2, §13-3 |
| 2 | 조작 탭 **20행 전부 v1** | 카메라 5행과 대기방 채팅 키를 사용자가 직접 바꿀 수 있어야 한다. 채팅은 월드 행동과 분리해 `소통` 그룹에 둔다 | §8.1, §8.2 |
| 3 | `최대 프레임 제한` **넣지 않음** | 수직동기화 한 행으로 v1은 충분하다. 저사양 대응이 실제로 문제가 된 뒤 근거를 갖고 넣는다 | §2.1 |
| 4 | `RoomBrowser/Textures/` **승격 안 함** | `.meta` GUID 이동이 동작 중인 방 UI 세 화면의 스프라이트 참조를 건드린다. 동작하는 화면을 건드리는 위험을 새 화면 작업에 끼우지 않는다 | §11.1 |
| 5 | 인게임 설정 진입 **별도 작업** | 일시정지 설계(입력 중단·30Hz 송신 구멍)가 먼저 정해져야 한다. 대신 `UI_Settings`를 씬 비의존으로 만들어 나중에 경로 하나만 추가하면 되게 한다 | §1, §3.2 |
| 6 | QTE 키는 **금지 목록이 아니다** | `QteKeys.Pool`이 `Q W E R A S D F`이고 이건 기본 조작 7종 그 자체다. 금지하면 WASD를 못 바꾼다. 실제로는 `DoorLock`이 QTE 중 이동·상호작용을 잠가 공존하고, QTE는 눌러야 할 글자를 화면에 그대로 띄운다. 대신 **와이어 정수와 묶여 있어 바꿀 수 없다는 안내 한 줄**을 조작 탭에 둔다 | §8.3 |

> **6번은 이전 판의 오류 정정이다.** 이전 판 §8.3은 QTE 키를 "착수 전에 목록을 읽고
> 예약 키 표에 채운다"고 적었는데, 그대로 따랐다면 이동 키 전체를 금지하게 된다.

### 15.1 정정 (2026-09-13, 2차)

아래 둘은 **이전 판이 프로토타입의 의도를 잘못 읽고 되돌려 놓은 것**을 되살린 것이다.
프로토타입이 기본값과 다르게 해 놓은 것에는 이유가 있었고, 이전 판은 그 이유를 확인하지
않고 "프로젝트 기존 것과 맞춘다"로 덮었다.

| # | 이전 판 | 지금 | 왜 틀렸나 |
|---:|---|---|---|
| 7 | 서체를 `RoomBrowserFonts`(KCC 간판체)로 통일하고 "프로토타입의 `HeritageCare`는 버린다" | **문화재돌봄체**를 도입해 설정 창에 쓴다 (§11.4) | `HeritageCare-*.ttf`는 웹용 대체 서체가 아니라 **문화재돌봄체 그 자체**다(파일 크기까지 동일). "간판체는 게임 분위기가 너무 오래돼 보인다"는 피드백에 따라 **일부러 바꾼 것**이었는데, 파일 이름만 보고 웹 편의상 붙인 서체로 단정했다 |
| 8 | 제목을 `설정` 한 단어로 두고 "`게임 설정 / 환경 설정` 중복은 없앤다" | 제목 `설정` + **탭 설명 한 줄** 2단 구성 (§6.1.1) | 프로토타입이 두 줄로 둔 것은 **좌측 메뉴에 이미 `설정` 간판이 있어 한 단어만 두면 헤더가 비어 보였기 때문**이다. 이전 판은 "중복"만 보고 그 이유를 지웠다. 다만 같은 것을 두 번 부르는 문제는 실재하므로, 덩어리는 살리고 둘째 줄에 없던 정보(탭 설명)를 넣는 쪽으로 고쳤다 |

> **8번은 2026-09-13 확정됐다.** 탭 설명 방식으로 간다. 원안(`게임 설정` / `환경 설정`)은
> 채택하지 않는다. 문구 네 개는 §6.1.1의 표가 소유하며, 바꿀 때 그 표를 함께 고친다.

---

## 16. 저장소 실사

이 명세의 사실 주장은 아래를 직접 읽어 확인했다.
**2026-09-13에 `develop` `342188f`에서 전부 재검증했다.**

### 16.1 그대로인 전제 — 설정 창 설계의 근거

| 확인한 것 | 결과 | 재검증 |
|---|---|---|
| 설정 UI 구현 여부 | **없음.** `MainMenuEntryPoint.cs:562` 핸들러가 `Debug.Log` 한 줄 | 줄 번호까지 동일 |
| `UI_StartBG` 설정 버튼 | `SettingsButton` / `SettingsLabel` / `SettingsRequested` 모두 존재 | `UI/` 아래 변경 0건 |
| 오디오 시스템 | `AudioManager`(3줄)·`AudioCatalog`(5줄)·`AudioRoot`(5줄) 전부 **빈 스텁**, `AppServices` 미등록, `AudioMixer` 0개, 게임 오디오 클립 0개 | 변화 없음 |
| 품질 레벨 | `Mobile`, `PC` **2개**. URP Asset도 2개 | 변화 없음 |
| 로컬라이제이션 | `manifest.json`에 패키지 없음 | 변화 없음 |
| InputAction | `Player` 맵에 8개 액션(`Move`·`Run`·`Jump`·`Attack`·`Interact`·`Carry`·`Push`·`Throw`). 나머지 11개 조작은 하드코딩 | 변화 없음 |
| QTE 키 풀 | `QteRunner.DeviceKeys` = `QteKeys.Pool` = **`Q W E R A S D F`**. `eQteKey` 주석이 "값은 와이어에 실리므로 바꾸지 말 것"이라고 명시 | 변화 없음 |
| Vivox 게이트웨이 | `IVivoxSdkGateway`가 `IsInputMuted` / `SetInputMuted`만 노출 | 인터페이스 그대로 |
| 해상도 스케일링 | `UIRoot.CreateRuntime`의 `CanvasScaler`가 1920×1080 기준으로 처리 | 변화 없음 |
| 로컬 저장 패턴 | `LocalProfileStore` — `<앱루트>/json/*.json`, `JsonUtility`, `version` 필드 | 변화 없음 |
| Esc 처리 | `GameInstance.PumpEscape` → `TopModal` → `TopWindow` 순 단일 전달 | 변화 없음 |
| 인게임 Esc·일시정지 | `InGameEntryPoint`에 `escapeKey`·`OnEscape`·`Pause` 없음 | 변화 없음 |
| `UIOptionSelector` | 값을 **순환**한다 (`:103`) | 변화 없음 |
| RoomBrowser 스프라이트 16종 | `Assets/Game/UI/RoomBrowser/Textures/`에 그대로 | 변화 없음 |
| 폰트 자산 | `Resources/Fonts/`에 `KCC-Ganpan`·`StartFont` 2종뿐. **문화재돌봄체는 아직 저장소에 없다** — §11.4가 임포트를 포함한다 | 변화 없음 |
| 폰트 에셋 생성기 | `RoomBrowserTmpFontAssetGenerator.cs`가 `[InitializeOnLoad]` + 생성 마커 + 동적 아틀라스 방식을 이미 갖췄다 — §11.4가 이걸 복제한다 | 변화 없음 |
| `*.ttf` LFS 여부 | 대상 아님 (`git check-attr filter` = unspecified) | 변화 없음 |

**설정 창의 전제는 하나도 무너지지 않았다.** §1~§15의 결정은 전부 유효하다.

### 16.2 그 사이 바뀐 것 — 이 명세에 반영한 내용

`d9939d8` → `342188f` 사이에 서버 권위 GameLoop 도입, Drawing 통신 연결, 방 코드 입장이
들어왔다. 설정 창과 겹치는 부분만 추린다.

| 바뀐 것 | 이 명세에 한 일 |
|---|---|
| `GameLoopClientService`가 `AppCompositionRoot` → `AppServices`에 등록됨 (2900~2908) | **§4.1·§13-2**: `SettingsService`가 따라 할 선례로 명시. 새 패턴을 만들지 않는다 |
| `PlayerCameraController.Local` static 신설 (`:105`), `Configure(...)` 조립 (`InGameEntryPoint.cs:250~262`) | **§7.4.1** 전면 수정. 씬 탐색 없이 `Local?.ApplyUserSettings(...)`로 값을 넣고, `Configure`에 인자를 더하지 않는다 |
| 서버 페이즈 전환이 2907 `GamePhaseTransitionReadyRequest` 응답에 의존 | **§3.2** 보강. 인게임 설정 창의 메인 스레드 정지가 방 전체 페이즈 진행에 영향을 준다 — 인게임 진입을 미루는 근거가 강해졌다 |
| `CanvasPainter` 수정으로 줄 번호 이동 (B `:243`, X `:248`, 팔레트 `:281`) | **§8.3** 표 갱신 |
| `PlayerInteractor.UpdateHeldItemHotkeys`가 `:508`로 이동 | **§8.2** 표 갱신 |
| `InGameEntryPoint` 재작성으로 F12가 `:93`으로 이동 | **§8.3** 표 갱신 |
| `DevWaitingRoomStage.cs:323`이 `gKey`를 읽는 것이 검색에 걸림 | **§8.2**에 "샌드박스 개발 도구, 대상 아님"으로 명시 |
| 무기 4종의 `gKey` 줄 번호 (`:74` `:98` `:171` `:153`) | **변화 없음.** 그대로 유효 |

### 16.3 설정 창과 무관하나 알아 둘 것

- `PACKET_SPEC.md`가 **코드보다 뒤처져 있다.** 2800 `GamePhaseUpdateNotification`과
  2900~2908 GameLoop가 클라이언트 `PacketModels.cs`에 있는데 명세서에는 없다.
  설정 창은 패킷을 건드리지 않으므로 이 작업의 문제는 아니지만, 서버 명세서
  (`Server/docs/Client/SETTINGS_SERVER_SCOPE_2026-09-11.md` §3.2)에 적어 두었다.
- `Client/Docs/mustToDo.md`(Drawing P0 8건)가 새로 생겼다. 설정 창과 겹치는 항목은 없다.

### 16.4 착수 시 할 것

`git status` 기준으로 이 작업이 건드릴 파일 중 다른 사람이 수정 중인 것은 없다(2026-09-13
확인 — 미커밋 변경은 애니메이터 컨트롤러, 텍스처 `.meta`, 폰트 에셋, `EditorBuildSettings`).

착수 시 다시 한다.

- [ ] `git status` / `git log`로 최신 상태 확인
- [ ] `grep -rn "gKey\|digit1Key\|bKey\|xKey\|f12Key"`로 §8의 줄 번호 재확인
- [ ] 품질 레벨 **인덱스**를 참조하는 코드가 생기지 않았는지 확인 (§7.2)
