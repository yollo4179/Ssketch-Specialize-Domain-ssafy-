# 인게임 UI 제작 명세 (InGameScene)

> 2026-09-17 에셋 검증 보충: develop `bfd56c7b`의 고정 카메라/낮·밤 공통 편집을 확인했다.
> v9 **시각안**은 그림 면(x31.56~68.44%, y7.63~92.37%)을 비우기 위해 그리기 상태·주제를 우측에,
> F 종료를 하단 12px 여백에 배치한다. 긴 주제 말줄임 금지. 다른 상태의 기존 배치는 유지한다.
> 시각안의 치수/스프라이트/프리팹 기준은 `Assets/Game/UI/InGame/README.md`와
> `Art/UI/Prototypes/InGameHUD/unity-assets-gallery.html` 참고. 런타임 OnGUI 교체 완료를 뜻하지 않는다.

이 문서는 **InGameScene에서 화면에 그려지는 모든 것**의 소유 문서다.
`Docs/UI/MAIN_PAGE_UI.md`는 시작 화면, `Docs/UI/ROOM_BROWSER_UI.md`는 방 관련 세 화면,
`Docs/UI/SETTINGS_UI.md`는 설정 창까지만 다룬다. 인게임 HUD의 구조·배치·레이어·교체
순서는 여기서 정한다.

- 작성일: 2026-09-14 / 저장소 재점검: 2026-09-16 (`develop` `d788788` 기준)
- 기준 규칙: `Docs/UI_DEVELOPMENT_RULES.md` (레이어, enum 바인딩, 이름, 리스너 해제)
- 디자인 킷: `Client/Art/UI/Mockups/daytime-ui-component-kit-v11.md` — **색·재질·상태
  표현의 기준.** 이 문서와 킷이 어긋나면 킷을 따르고 이 문서를 고친다.
- 관련 Jira: `S15P21D204-349`(에픽 UI 제작), `S15P21D204-482`(인게임 설정 진입 — §7, **구현됨**)

> **이 작업이 급한 이유.** 인게임에서 사람 눈에 보이는 것 중 **열한 곳이 아직 `OnGUI`**다.
> `Client/AGENTS.md`는 `OnGUI`를 프로토타입·디버그 UI로 못박아 뒀고, 실제로 지금
> 페이즈 바와 알림 배너가 **화면에서 겹쳐 있다**(§3.1). 설정 창·방 화면·시작 화면은
> 정식 uGUI로 올라왔는데 정작 사람이 가장 오래 보는 인게임만 프로토타입 상태다.

> **이 문서에 열린 질문은 없다.** 다만 §7만은 **다른 파트와 합의가 필요한 항목**이라
> 명시적으로 분리해 뒀다. §7을 기다리느라 §4~§6이 멈추면 안 된다 — 서로 독립이다.

> **2026-09-15 재점검.** 이 명세를 쓴 뒤 `develop`이 `117337d` → `bd21d83`로 54커밋
> 나아갔다(평가 갤러리·컷신, 결투장, 무기 2종, 기절 통신). **판단은 그대로지만 사실이
> 셋 늘었다** — `OnGUI`가 9곳에서 **11곳**으로 늘었고(§2의 10·11번), 평가 컷신이 상단
> 스택과 새로 겹치며(§3.1), **Esc를 읽는 곳이 둘로 늘었다**(§3.5). 커서 소유 문제는
> 반대로 **이미 해결되어 있었다** — `PlayerCameraController.SuppressCursorLock`이 그
> 역할을 한다(§7.2). 줄 번호는 전부 다시 맞췄다.

> **2026-09-16 재점검 — §7이 구현됐다.** `develop`이 `bd21d83` → `d788788`로 51커밋 더
> 나아가는 사이 **인게임 메뉴가 들어왔다**(`App/Runtime/EntryPoints/InGameMenuController.cs`,
> `UI_InGameMenu`). Esc로 열고 계속하기·설정·방 나가기를 고르며, 설정은 기존 `UI_Settings`를
> 그대로 띄운다. **§7은 이제 "할 일"이 아니라 "된 것"이고**, 그와 함께 §3.5의 Esc 이중
> 판독도 해소됐다. §4~§6(HUD를 uGUI로 옮기는 일)은 **여전히 하나도 손대지 않은 상태**다 —
> 런타임 `OnGUI`는 그대로 11곳이다. 줄 번호는 전부 다시 맞췄다.

---

## 1. 범위

| 하는 것 | 하지 않는 것 |
|---|---|
| 인게임 HUD를 `OnGUI` → uGUI 프리팹으로 교체 | 게임 규칙 변경. 이 문서는 **표시 계층만** 다룬다 |
| HUD 배치 규칙과 안전 영역 확정 (§4) | 그리기·QTE·전투 로직 수정 |
| 레이어·소유·수명 정리 (§5) | 엔딩 씬 UI (`EndingEntryPoint` — 별도 항목) |
| 인게임 설정 창 진입 (§7, Jira 482) | 설정 창 자체. 이미 끝났다 (`SETTINGS_UI.md`) |
| 화면 효과를 포스트프로세싱으로 옮기기 (§6.8) | 와이어 포맷 변경. 패킷은 하나도 건드리지 않는다 |
| 에디터 빌더 하나로 프리팹 생성 (§10) | 로컬라이제이션. 문자열은 지금처럼 한국어 상수 |

**전제.** 규칙을 들고 있는 클래스(`QteSession`, `ToastQueue`, `PhaseController`의 상태,
`CanvasPainter`)는 손대지 않는다. 교체 대상은 **그리는 쪽뿐**이다. 지금 코드가 이미
그렇게 나뉘어 있다 — `QteHud`와 `ToastPresenter`의 클래스 주석이 그 의도를 적어 뒀다.

---

## 2. 지금 상태 실사 (`d788788`)

`OnGUI`를 가진 런타임 클래스 열한 개다. 에디터 도구(`Tools/Editor/*`)와
`Tools/Runtime/*`의 플레이테스트 러너는 개발용이라 대상이 아니다.

| # | 파일:줄 | 그리는 것 | 판정 |
|---|---|---|---|
| 1 | `Features/Drawing/Runtime/PhaseController.cs:1125` | 페이즈 바 · 주제 바 · 준비 바 · 평가 바 | **교체** (§6.1~6.3) |
| 2 | `UI/Runtime/Toast/ToastPresenter.cs:66` | 알림 배너 큐 | **교체** (§6.4) |
| 3 | `Features/Security/Runtime/QteHud.cs:43` | 잠금장치 QTE 키 시퀀스·게이지 | **교체** (§6.5) |
| 4 | `Features/Drawing/Runtime/DrawingHud.cs:68` | 색 팔레트 · 붓 커서 | **교체** (§6.6) |
| 5 | `Features/Drawing/Runtime/CanvasPainter.cs:582` | 도구·굵기·단축키 안내 | **교체** (§6.6) |
| 6 | `Features/Combat/Runtime/PlayerVisionEffects.cs:73` | 섬광·연막 화면 덮기 | **포스트프로세싱으로** (§6.8) |
| 7 | `Features/Combat/Runtime/NukeStrike.cs:271` | 폭발 섬광 | **포스트프로세싱으로** (§6.8) |
| 8 | `Features/Security/Runtime/DoorLockDebugOverlay.cs:66` | 문 잠금 상태 디버그 | **유지** — 디버그 오버레이는 `OnGUI`가 맞다 |
| 9 | `App/Runtime/EntryPoints/EndingEntryPoint.cs:77` | 최종 순위 | **이 문서 범위 밖** — 엔딩 씬 항목에서 처리 |
| 10 | `Features/Match/Runtime/EvaluationCutscene.cs:192` | 평가 컷신의 슬롯 이름·점수 줄 | **자리만 옮긴다** (§6.9) |
| 11 | `Features/DuelArena/Runtime/DuelArenaHud.cs:29` | 결투 진행·남은 인원·승자 | **자리만 옮긴다** (§6.9) |

이미 uGUI로 올라와 있는 인게임 화면 다섯은 그대로 쓴다. 다시 만들지 않는다.

| 클래스 | 레이어 | 만드는 곳 |
|---|---|---|
| `UI_Crosshair` | `UIFixed` | `InGameEntryPoint.cs:1381` — 코드로 조립 |
| `UI_InteractionPrompt` | `UIFixed` | `InGameEntryPoint.cs:1395` — `INTERACTION_PROMPT` 프리팹 |
| `UI_WeaponCooldown` | `UIFixed` | `InGameEntryPoint.cs:1413` — `WEAPON_COOLDOWN` 프리팹 |
| `UI_MorningReview` | `UIWindow` | `MorningReviewStage.cs:187` — `MORNING_REVIEW` 프리팹 |
| `UI_InGameMenu` | `UIWindow` | `InGameMenuController.Start()` — 2026-09-16 신규 (§7) |

---

## 3. 지금 실제로 깨져 있는 것

### 3.1 페이즈 바와 알림 배너가 겹친다 — 확정 결함

좌표가 그대로 부딪힌다. 둘 다 화면 가운데 위쪽을 쓴다.

```text
PhaseController.DrawPhaseBar()   y =  10, 높이 42  → 10~52
PhaseController.DrawPromptBar()  y =  54, 높이 30  → 54~84
ToastPresenter                   y =  62, 높이 44  → 62~106   ← 주제 바를 덮는다
PhaseController.DrawReadyBar()   y =  86, 높이 26  → 86~112   ← 알림을 덮는다
PhaseController.DrawReviewBar()  y =  86, 높이 26  → 86~112   ← 같은 자리
```

알림이 뜨는 순간 "오늘의 주제"가 가려지고, 낮에는 준비 바까지 셋이 겹친다. 알림은
경보(`AlarmToast`)라 **가장 급한 정보인데 가장 잘 안 보인다.** §4의 배치 규칙이 이
문제를 좌표 수준에서 없앤다.

**2026-09-15에 하나 더 늘었다.** 평가 컷신이 아침 페이즈에 같은 띠를 쓴다.

```text
EvaluationCutscene  y = 0.06×H, 높이 40  → 1080에서 65~105   ← 주제 바·평가 바를 덮는다
```

컷신이 도는 동안 `PhaseController.OnGUI()`는 그대로 돈다 — `IsMatchOver`가 아직 false라
early return에 걸리지 않는다. 결투장 HUD도 `0.06×H`부터 쓰지만, 결투는 `IsMatchOver`가
true가 된 뒤에 열려(`PhaseController.cs:775`) 페이즈 바와는 만나지 않는다. **다만 알림
배너와는 만난다** — 토스트는 `IsMatchOver`와 무관하게 `y = 62`에 그린다.

### 3.2 픽셀 좌표가 해상도를 따라가지 않는다

열한 곳 전부 `Screen.width`/`Screen.height`에 상수나 비율을 곱해 자리를 잡는다. 설정 창은
`CanvasScaler`를 1920×1080 · match 0.5로 맞춰 뒀는데(`SETTINGS_UI.md` §6), `OnGUI`는 그
스케일러를 타지 않는다. **2560×1440에서 HUD만 작아지고 1280×720에서 서로 더 겹친다.**
설정에서 해상도를 바꿀 수 있게 된 지금은 실제로 눈에 띈다.

### 3.3 서체가 인게임만 다르다

`OnGUI`는 `GUI.skin`의 기본 서체를 쓴다. 즉 인게임 HUD만 Unity 기본 폰트다. 시작
화면·방 UI는 KCC 간판체, 설정 창은 문화재돌봄체다. 한 게임에 세 번째 서체가 나오는 셈이다.

### 3.4 안내 문구가 실제 조작과 어긋난다

- `PhaseController.cs:1190` — `"다 그렸으면 콘솔에서 준비"`. 플레이어에게 콘솔을 치라고
  적혀 있다. 프로토타입 시절 문구가 남은 것이다.
- `CanvasPainter.cs:602` — `"1~8 색   B 브러쉬   X 지우개 …"`. 설정 창에서 키를 바꿀 수
  있게 됐으므로 **하드코딩된 키 이름을 그대로 두면 거짓말이 된다.** §6.6에서 실제
  바인딩을 읽어 표시한다.

### 3.5 Esc 이중 판독 — 2026-09-16 해소됨

> **이 절은 지난 판의 지적이고, 2026-09-16에 §7 구현과 함께 해결됐다.** 기록으로 남긴다.

**무엇이 문제였나.** `GameInstance.PumpEscape()`가 Esc를 한 곳에서만 읽는다는 것이 이
저장소의 규칙인데 `PlayerCameraController.Update()`가 직접 한 번 더 읽어 커서를 풀었다.
그대로 두고 인게임 설정 진입을 붙였다면 **한 번의 Esc가 두 가지 일을 했을 것이다.**

**어떻게 풀었나.** 둘 다 바뀌었다.

- 펌프에 확장점이 생겼다 — `GameInstance.EscapeHandler` (`:30`). 씬이 자기 처리기를 꽂고,
  `true`를 돌려주면 그 프레임의 Esc를 가져간다(`:200`). `InGameMenuController`가 이것을
  쓴다. 펌프는 여전히 **Esc를 읽는 유일한 곳**이다.
- 카메라는 물러섰다 — `PlayerCameraController.Update()` (`:241`)가
  `PlayerActionGate.IsMenuBlocking`이거나 `InGameMenuController.OwnsEscape`인 동안
  그 프레임을 통째로 건너뛴다. 메뉴가 설치되지 않은 씬에서만 예전 동작(`:278`)이 남는다.
- 펌프는 그 앞에 텍스트 입력 보호도 얻었다 — `TMP_InputField`가 선택돼 있으면 Esc를
  창에 넘기지 않는다. 대기방 채팅 Esc 한 번에 음성 창까지 닫히던 문제 때문이다.

---

## 4. 화면 구성

### 4.1 좌표계

**모든 인게임 HUD는 `UIRoot`의 Canvas를 쓴다.** `CanvasScaler`는 이미
ScaleWithScreenSize · 1920×1080 · match 0.5다. 16:9 해상도에서는 순수 균등 배율이라
1920×1080 기준으로 잡은 수치가 그대로 성립한다. **새 Canvas를 만들지 않는다.**

### 4.2 영역 분할 — 1920×1080 기준

겹침을 좌표 규칙으로 막는다. 각 영역은 **한 주인만** 갖는다.

```text
┌────────────────────────────────────────────────────────────┐
│  [A] 상단 중앙 스택        상단 y 24부터 아래로 쌓임        │
│      A1 페이즈 바   420×48                                  │
│      A2 주제 바     420×34   (A1 아래 8px)                  │
│      A3 진행 바     420×30   (A2 아래 8px, 낮·아침만)       │
│  [T] 알림 배너      520×44   (A 스택 아래 12px, 세로로 쌓임)│
│                                                            │
│ [D] 좌측                                       [E] 우측     │
│  그리기 팔레트                                   (비움)      │
│  168×가변                                                   │
│  세로 중앙                                                  │
│                                                            │
│                    [C] 화면 중앙                            │
│                    조준점 · 상호작용 안내                    │
│                                                            │
│  [F] 좌하단                               [B] 하단 중앙     │
│   그리기 도구 안내                           QTE 패널        │
│   420×80                                     520×96         │
│   좌 24 / 하 24                              하 96          │
│                                                            │
│                                          [G] 우하단 쿨다운  │
└────────────────────────────────────────────────────────────┘
```

규칙 셋.

1. **[A] 상단 스택은 세로 레이아웃 그룹 하나다.** 지금처럼 각자 절대 y를 갖지 않는다.
   낮이면 A3이 붙고 밤이면 빠지는데, 그때 알림 배너 [T]의 y가 **자동으로 따라 내려가야**
   한다. `VerticalLayoutGroup` + `ContentSizeFitter`로 묶고, [T]는 그 아래에 이어 붙인다.
2. **[T] 알림은 [A] 아래에 이어 붙는다.** 절대 좌표를 쓰지 않는다. §3.1이 다시 생기지
   않게 하는 유일한 방법이다.
3. **[B] 하단 중앙과 [F] 좌하단은 동시에 뜰 수 있다고 본다.** QTE는 밤, 그리기 안내는
   낮이라 지금은 겹칠 일이 없지만, 좌표를 나눠 두면 나중에 규칙이 바뀌어도 안전하다.

### 4.3 안전 영역

- 어떤 HUD도 화면 가장자리에서 **24px 안쪽**을 넘지 않는다.
- 상단 스택 [A]는 화면 폭의 **절반을 넘지 않는다**(최대 960). 420 고정이 기본이다.
- 1280×720과 2560×1440에서 실제로 렌더해 확인한다(§12). 설정 창에서 이 두 해상도를
  검증한 선례가 있다.

---

## 5. 레이어와 소유 구조

### 5.1 레이어 배정 — 확정

| 화면 | 레이어 | 근거 |
|---|---|---|
| `UI_PhaseBar` (A1~A3 묶음) | `UIFixed` | 항상 떠 있고 닫히지 않는다 |
| `UI_GameToast` | `UIToast` | 잠시 보였다 사라진다 |
| `UI_QteGauge` | `UIFixed` | 세션이 사는 동안만 켜 두는 HUD. 입력을 막지 않는다 |
| `UI_DrawingPalette` | `UIFixed` | 그리는 동안 항상 떠 있다 |
| `UI_DrawingToolbar` | `UIFixed` | 위와 한 쌍 |
| `UI_InGameMenu` | `UIWindow` | 2026-09-16 신규. Esc로 열리는 일시정지 메뉴 (§7) |
| `UI_Settings` (인게임 진입) | `UIWindow` | 이미 `UIWindow`다. 그대로 쓴다 (§7) |

**`UIPopup`과 `UIModal`은 인게임에서 쓰지 않는다.** 이 게임은 서버·호스트 권위
멀티플레이라 응답을 강제하는 화면이 월드를 멈추지 못한다. 반드시 응답해야 하는 것이
생기면 그때 §7의 일시정지 규칙과 함께 설계한다.

### 5.2 누가 만들고 누가 지우나

지금 인게임 UI는 **세 가지 방식이 섞여 있다.** 통일한다.

| 지금 | 바꿀 것 |
|---|---|
| `ToastPresenter.Ensure()` — 첫 알림에서 스스로 `new GameObject` | `InGameEntryPoint`가 씬 조립 때 한 번 연다 |
| `CanvasPainter`가 `DrawingHud`를 스스로 `AddComponent` (`:186`) | 같음 |
| `DuelArenaStage`가 `DuelArenaHud`를 `new GameObject` (`:277`) | 같음 |
| `EvaluationCutscene.Play()`가 자기 호스트를 `new GameObject` | 같음 |
| `InGameEntryPoint`가 프리팹을 `Instantiate` 후 `services.UI.Open<T>()` | **이 방식으로 통일** |

**규칙.** 인게임 HUD는 전부 `InGameEntryPoint`가 조립하고 `UIManager`에 등록한다.
스스로 자기를 만드는 UI를 남기지 않는다 — 씬을 떠날 때 누가 지우는지 불분명해지고,
`ToastPresenter`의 정적 `_instance`는 씬을 넘어 살아남을 수 있다.

알림을 **넣는 쪽**(`AlarmToast` 등)은 지금처럼 `ToastPresenter.Queue`만 본다. 큐는
그대로 두고 표시 계층만 갈아 끼우므로, 알림을 올리는 코드는 한 줄도 고치지 않는다.

---

## 6. 화면별 명세

### 6.1 `UI_PhaseBar` — 페이즈 바 (A1)

`PhaseController.DrawPhaseBar()` (`:1213`)를 대체한다.

- 표시: `Round {n}/{total} · {페이즈} · {m:ss}`
- 페이즈 이름과 색은 지금 값을 그대로 옮긴다 — 낮 `#FFD966`, 밤 `#9EB8FF`, 아침 `#FFA6BF`
- 남은 시간이 **10초 이하면 경고색으로 바꾸고 1초 주기로 맥동**한다. 지금은 아무 강조가
  없어 페이즈가 끝나는 것을 놓친다.
- 데이터 출처는 `PhaseController`의 공개 속성(`RoundNumber`, `TotalRounds`,
  `CurrentPhase`, `TimeRemaining`)이다. **새 API를 만들지 않는다.**

### 6.2 `UI_PhaseBar` — 주제 줄 (A2)

`DrawPromptBar()` (`:1198`)를 대체한다. `오늘의 주제 — {CurrentPrompt}`. 라운드 내내
띄운다 — 밤에 무엇을 훔칠지, 아침에 무엇을 기준으로 평가할지가 같은 주제에서 나온다.
주제가 길면 **줄이지 말고 두 줄로 흘린다.** 잘린 주제는 정보가 아니다.

### 6.3 `UI_PhaseBar` — 진행 줄 (A3)

`DrawReadyBar()` (`:1175`)와 `DrawReviewBar()` (`:1149`)를 **한 줄로 합친다.** 둘은 같은
자리에 그리고 있고 동시에 뜨지 않는다.

| 페이즈 | 문구 |
|---|---|
| 낮 | `준비 {n} / {전체}` + 미완료면 `다 그렸으면 이젤에서 {종료 키}` |
| 아침 | `평가 {n} / {전체}` + 미완료면 `마을 가운데 기둥의 그림에 다가가 {상호작용 키}` |
| 밤 | 줄 자체를 숨긴다 |

**`"콘솔에서 준비"` 문구는 지운다**(§3.4). 실제 조작으로 바꾸고, 키 이름은 §6.6과 같은
방식으로 현재 바인딩에서 읽는다. 최종 문구는 기획 확정이 필요하다(§13).

### 6.4 `UI_GameToast` — 알림 배너

`ToastPresenter.OnGUI()` (`:66`)를 대체한다. `ToastQueue`와 병합 규칙은 **그대로 쓴다.**

- 자리: [T] — 상단 스택 [A] 아래에 이어 붙인다. 절대 y 금지.
- 여러 개가 동시에 보일 수 있다(`CollectVisible`). 세로로 쌓고 간격 6px.
- 지금 색은 전부 붉은색 하나(`#FF6B61`)다. **종류를 나눈다** — 경보는 붉은색, 그 밖은
  중립색. 경보만 붉어야 눈에 들어온다.
- 등장·퇴장에 120ms 페이드를 준다. 툭 나타났다 툭 사라지면 놓친다.

### 6.5 `UI_QteGauge` — 잠금장치 QTE

`QteHud.OnGUI()` (`:43`)를 대체한다. `QteSession`은 손대지 않는다.

- 자리: [B] 하단 중앙, 520×96, 하단에서 96px.
- 키 칸: 40×40, 간격 6. 상태 3색 — 입력 완료 `#5CC773`, 다음 입력 `#FFDB52`,
  남은 키 `#9EA3AE`. 지금 색 그대로다.
- 제목: `{장치 이름} 해제` + 다단계면 `{i}/{n}단계` + 실패하면 `실패 {n}회 — 처음부터`.
- 남은 시간 게이지는 패널 폭을 가로지르는 6px 바.
- **`ESC : 그만두기` 안내를 제목에 그냥 옮기지 않는다.** Esc는
  `GameInstance.PumpEscape()`가 한 곳에서 읽는데(§8.1), QTE는 `UIModal`도 `UIWindow`도
  아니라 그 펌프를 타지 않는다. **지금 안내는 실제 동작과 다를 수 있다.** §8.1에서 Esc
  3순위를 넣은 뒤에 안내를 남긴다.
- **QTE 키는 리바인딩 대상이 아니다**(와이어 정수와 묶여 있다 — `SETTINGS_UI.md` §8.3).
  그러므로 여기 표시하는 키 이름은 `QteKeys.ToDisplay()` 그대로 두면 된다.

### 6.6 `UI_DrawingPalette` · `UI_DrawingToolbar` — 그리기

`DrawingHud.OnGUI()` (`:68`)와 `CanvasPainter.OnGUI()` (`:582`)를 대체한다.

- **팔레트** [D]: 좌측 24px, 세로 중앙, 폭 168. 색 칸 44px, 간격 8. 고른 칸에 밝은
  테두리. 칸 번호를 왼쪽 위에 작게. 클릭으로 색 선택 — 지금 동작 그대로다.
- **도구 안내** [F]: 좌하단 24/24, 420×80. 도구 이름 · 굵기 · 색 번호 · 단축키.
- **단축키 표시는 실제 바인딩에서 읽는다.** 설정 창이 키를 바꿀 수 있게 만들었으므로
  `"B 브러쉬   X 지우개"`를 문자열 상수로 두면 거짓이 된다. `SettingsService`가 들고 있는
  바인딩에서 표시 이름을 가져온다 — 설정 창이 `KeyDisplayNames`로 이미 하는 일이다.
- **붓 커서**는 HUD가 아니라 마우스를 따라다니는 그림이다. `UIFixed` 안의
  `RectTransform` 하나로 옮기되, 캔버스를 겨누고 있을 때만 보이는 지금 규칙을 지킨다
  (`TryGetBrushScreenPoint`). 빗나갔을 때 보이면 거짓말이 된다.
- **RGB 슬라이더와 전체 지우기는 만들지 않는다.** 와이어가 색을 팔레트 인덱스(byte)로만
  보내고, 캔버스를 통째로 비우는 연산이 프로토콜에 없다. `DrawingHud`의 주석이 적어 둔
  이유 그대로이고, 이 판단은 **패킷을 바꾸지 않는 한 유효하다.**

### 6.7 이미 uGUI인 넷

`UI_Crosshair` · `UI_InteractionPrompt` · `UI_WeaponCooldown` · `UI_MorningReview`는
다시 만들지 않는다. 하는 일은 둘뿐이다.

1. §4.2의 영역에 맞게 자리만 확인한다([C], [G]).
2. 서체를 §9에 맞춘다.

### 6.8 화면 효과 — `OnGUI`에서 내린다

`PlayerVisionEffects` (`:48`)와 `NukeStrike` (`:271`)는 **UI가 아니라 카메라 효과**다.
전체 화면을 `GUI.DrawTexture`로 덮고 있어 UI와 그리는 순서가 엉킨다 — 지금은 섬광이
HUD까지 하얗게 덮는다.

- URP Volume(`ColorAdjustments` 노출·채도)과 전체 화면 셰이더로 옮긴다.
- 회복 곡선(`VisionEffectState`)과 세기 상수(`MaxBlindAlpha` 0.92, `MaxSmokeAlpha` 0.78)는
  **그대로 쓴다.** 바꾸는 것은 그리는 수단뿐이다.
- 옮기면 **HUD는 섬광에 덮이지 않는다.** 눈이 멀어도 남은 시간은 보여야 한다.
- 이 항목은 §11의 마지막 단계다. 급하지 않고, 품질 3단계(`SETTINGS_UI.md` §7.2)와 함께
  손보는 편이 낫다.

### 6.9 결투장 HUD와 평가 컷신 — 2026-09-15 신규

`DuelArenaHud` (`:29`)와 `EvaluationCutscene` (`:192`)는 이 명세를 쓴 뒤에 들어왔다.
둘 다 `OnGUI`지만 **성격이 다르다.** 각자의 클래스 주석이 그 이유를 적어 뒀다 — 한 판에
한 번 잠깐 뜨는 화면 전환 순간이라 프리팹을 만들 만큼의 수명이 없다는 것이다.

**그 판단을 받아들인다.** 둘은 §11의 시급 구간에 넣지 않는다. 다만 조건이 둘 있다.

1. **좌표를 §4.2의 영역 체계에 맞춘다.** 지금 둘 다 `0.06×H`에서 시작해 [A]·[T]와
   부딪힌다(§3.1). 컷신은 실제로 주제 바·평가 바를 덮고 있다. 화면을 가져가는 순간이라면
   **상단 스택을 숨기고 그리든지, 스택 아래로 내려가든지** 하나를 골라야 한다.
   숨기는 쪽이 낫다 — 컷신·결투 중에 페이즈 타이머는 볼 이유가 없다.
2. **서체는 §9를 따른다.** `GUI.skin` 기본 폰트로 두면 §3.3이 여기서 되살아난다.

이 둘을 uGUI로 옮길지는 **나중에 다시 본다.** 화면 전환 연출이 더 늘어나면 그때
`UISystem` 레이어에 공통 연출 화면을 하나 두는 편이 낫다.

---

## 7. 인게임 설정 진입 (Jira `S15P21D204-482`) — 2026-09-16 구현됨

> **이 절은 더 이상 할 일이 아니다.** 지난 판까지는 "다른 파트와 합의가 필요한 항목"이었는데,
> `d788788` 시점에 인게임 메뉴가 들어오면서 구현됐다. 아래는 **무엇이 들어왔고 무엇이 아직
> 열려 있는지**를 적은 것이다. Jira 482는 이 내용으로 닫으면 된다.

### 7.1 들어온 것

`App/Runtime/EntryPoints/InGameMenuController.cs` (157줄) 하나가 전부를 들고 있다.

| 항목 | 구현 |
|---|---|
| 여는 경로 | Esc → `GameInstance.EscapeHandler` → `InGameMenuController.HandleEscape()` |
| 메뉴 화면 | `UI_InGameMenu` (`UIWindow`) — 계속하기 · 설정 · 방 나가기 |
| 설정 창 | 기존 `UI_Settings`를 그대로 띄운다. 모달·토스트도 같은 프리팹 |
| 입력 차단 | `PlayerActionGate.IsMenuBlocking` (신규). `IsUIBlocking`이 이 값을 포함하도록 바뀌었다 |
| 커서 | 열기 전 `lockState`·`visible`를 저장하고 닫을 때 되돌린다. 열려 있는 동안 `LateUpdate`가 매 프레임 풀어 둔다 |
| Esc 경합 | §3.5 — 카메라가 `OwnsEscape` 동안 물러선다 |
| 정리 | `OnDestroy`에서 처리기를 이전 것으로 되돌리고 뷰를 `Unregister` 후 파괴 |
| 회귀 테스트 | `Tests/Editor/InGameMenuTests.cs` |

**열리지 않는 조건을 따로 뒀다** — 그리는 중(`PaintingEasel.AnyPaintingActive`), 다른 UI가
마우스를 쓰는 중, 또는 창·팝업이 떠 있으면 메뉴를 열지 않고 **이전 처리기에 넘긴다.**
평가·그리기 화면의 Esc 동작이 그대로 남는 이유다.

### 7.2 §7.3의 서버 합의 셋은 어떻게 됐나

지난 판이 "서버·호스트 담당과 정할 것"으로 남겨 둔 셋 중 **하나는 코드로 답이 나왔고 둘은
아직 열려 있다.**

1. **입력 구멍 — 해결.** 메뉴가 열려도 송신은 멈추지 않는다.
   `PlayerInputReader.CurrentFrame` (`:116`)이 `IsMenuBlocking`일 때 `PlayerInputFrame.Empty`를
   돌려주고 `HostLocalInputSource` (`:83`)가 입력을 비운다. 즉 **30Hz `2000
   PlayerInputBatchRequest`는 "정지" 값으로 계속 나간다.** 구멍이 생기지 않으므로 호스트가
   따로 메울 것이 없다. 다만 이것이 **합의된 답인지 구현자의 선택인지는 확인되지 않았다.**
2. **해상도 전환 중 `2907` 지연 — 열려 있음.** 메뉴에서 설정 창을 열어 해상도를 바꾸면
   메인 스레드가 수백 ms 멈추는 것은 그대로다. 서버가 `GamePhaseTransitionReadyRequest`
   지연을 어떻게 다루는지는 여전히 확인되지 않았고, 여파는 방 전체의 페이즈 진행에 간다
   (`Features/Match/Runtime/GameLoopClientService.cs:390`).
3. **인게임에서 화면 모드·해상도를 막을 것인가 — 열려 있음.** 지금은 막지 않는다.
   설정 창의 화면 탭이 인게임에서도 전부 열려 있다. 2를 없애는 가장 싼 방법이 이것이다.

**남은 일은 2와 3뿐이고, 둘은 같은 결정이다.** 인게임에서 화면 모드·해상도 행을 잠그기로
하면 잠금 표시와 사유 문구만 붙이면 된다 — 잠긴 행을 방향키가 건너뛰는 동작은 해상도 행에
이미 구현돼 있다.

### 7.3 이 문서가 이후로 §7에 대해 할 말

없다. 표시 계층만 남았고, 그건 §6.7의 "이미 uGUI인 것"과 같은 취급이다 — `UI_InGameMenu`의
자리·서체를 §4.2·§9에 맞추는 것뿐이다.

---

## 8. 입력 모델

### 8.1 Esc 우선순위 — 확정

Esc는 `GameInstance.PumpEscape()` (`App/Runtime/Bootstrap/GameInstance.cs:185`)가 한
곳에서만 읽는다. **2026-09-16 기준으로 이 규칙은 지켜지고 있다**(§3.5).

지금 펌프의 순서는 이렇다.

| 순위 | 대상 | 상태 |
|---|---|---|
| 0 | 편집 중인 `TMP_InputField` | 있으면 Esc를 아무에게도 넘기지 않는다 — **구현됨** |
| 1 | 씬이 꽂은 `EscapeHandler` | `InGameMenuController`가 인게임 메뉴를 연다 — **구현됨** (§7) |
| 2 | 열린 모달 | `UIModal.OnEscape()` — 구현됨 |
| 3 | 열린 창 (설정 창 포함) | `UIWindow.OnEscape()` — 구현됨 |
| 4 | 진행 중인 QTE | **아직 없다** — 아래 |

**남은 것은 4번 하나다.** QTE는 `UIModal`도 `UIWindow`도 아니라 펌프를 타지 않는데
`QteHud`는 화면에 `ESC : 그만두기`라고 적고 있다(§6.5). **`QteRunner`를 펌프에 붙이거나
그 안내를 지우거나 — 둘 중 하나는 해야 한다.** 붙이는 쪽을 택한다.

붙일 자리는 `EscapeHandler`다. 인게임 메뉴가 이미 그 자리를 쓰고 있으므로,
`InGameMenuController.HandleEscape()`가 메뉴를 열기 전에 "진행 중인 QTE가 있으면 그것부터"를
한 줄 더 보는 쪽이 자연스럽다 — 그리는 중과 UI 차단을 이미 그렇게 걸러 내고 있다.

### 8.2 방향키

인게임 HUD는 방향키를 받지 않는다. 방향키 조작은 설정 창 안에서만 유효하다
(`SETTINGS_UI.md` §5). 인게임 HUD의 `Selectable`은 전부 `Navigation.Mode.None`으로 둔다
— 설정 창에서 이걸 놓쳐 자동 내비게이션이 커스텀 핸들러와 겹쳐 동작한 전례가 있다.

### 8.3 마우스

HUD는 기본적으로 `raycastTarget = false`다. 클릭을 받는 것은 **그리기 팔레트 하나뿐**이다
(§6.6). 그 외에 클릭을 먹는 HUD가 있으면 `PlayerActionGate.IsPointerOverUI`가 켜져
플레이어의 좌클릭이 조용히 사라진다.

### 8.4 메뉴가 열려 있는 동안 — 2026-09-16 추가

`PlayerActionGate.IsMenuBlocking`이 켜지면 이렇게 된다. HUD를 만들 때 같은 규칙을 따른다.

- 게임 입력은 **비워서 계속 보낸다.** 끊지 않는다 (§7.2-1).
- 카메라는 그 프레임을 통째로 건너뛴다.
- `IsUIBlocking`이 참이 되므로 `CanAct`·`CanInteract`가 전부 닫힌다.
- 커서는 매 프레임 풀린 상태로 유지된다.

**HUD는 계속 그려진다.** 메뉴가 월드를 멈추지 못하므로(서버·호스트 권위), 페이즈 타이머와
알림은 메뉴 뒤에서도 살아 있어야 한다. 메뉴를 여는 동안 HUD를 숨기지 않는다.

---

## 9. 에셋과 서체

- **서체는 문화재돌봄체로 통일한다.** 설정 창이 이미 쓰고 있고 TMP 에셋과
  `HeritageFonts`가 들어와 있다. 인게임 HUD를 만들면서 같은 것을 쓴다.
- 시작 화면·방 UI(KCC 간판체)는 이번에 건드리지 않는다. 전면 교체는 레이아웃 재검수가
  따르는 별도 작업이다.
- 새 텍스처는 `Assets/Game/UI/InGame/Textures/`에 둔다. 기능 전용 에셋을 전역
  `Textures`에 섞지 않는다(`UI_DEVELOPMENT_RULES.md` §2).
- 기호가 필요하면 **서체 글리프에 기대지 않고 스프라이트를 만든다.** 문화재돌봄체에 없는
  글리프가 □로 나오는 것을 설정 창에서 겪었다. 생성기 선례는 `SettingsIconGenerator.cs`.

---

## 10. 에디터 빌더

`Assets/Game/Tools/Editor/InGameUIBuilder.cs`를 새로 만든다. 선례는
`SettingsUIBuilder.cs`와 `RoomBrowserUIBuilder.cs`다.

- 메뉴: `Tools > SSketch > 인게임 UI 재생성`
- 만드는 것: `UI_PhaseBar` · `UI_GameToast` · `UI_QteGauge` · `UI_DrawingPalette` ·
  `UI_DrawingToolbar` 프리팹과 필요한 아이콘.
- **프리팹을 손으로 만들지 않는다.** 손으로 만든 프리팹은 리뷰도 재현도 안 된다.
- 씬 연결이 필요하면 **활성 씬이 InGameScene일 때만** 수행하고, 아니면 프리팹만 만들고
  경고를 남긴다. 설정 빌더가 이 조건을 빠뜨려 다른 씬에서 돌렸을 때 참조가 비는 사고가
  있었다 — 같은 실수를 반복하지 않는다.

---

## 11. 작업 순서

각 단계는 **독립적으로 병합 가능**하다. 앞 단계가 막혀도 뒤 단계를 할 수 있게 잘랐다.

| 단계 | 내용 | 왜 이 순서인가 |
|---|---|---|
| 1 | §4 배치 규칙대로 `UI_PhaseBar`(A1~A3) + `UI_GameToast`(T) | §3.1 겹침이 지금 가장 눈에 띄는 결함이다. 둘은 같은 레이아웃 그룹이라 **함께** 해야 한다 |
| 2 | `InGameUIBuilder` 골격과 §5.2 소유 통일 | 1단계 프리팹을 빌더로 흡수한다. `ToastPresenter.Ensure()`의 자가 생성을 여기서 걷어낸다 |
| 3 | `UI_QteGauge` (§6.5) + §8.1의 Esc 4순위 | QTE 안내가 실제 동작과 어긋나 있다. 붙일 자리는 `EscapeHandler`로 이미 마련돼 있다 |
| 4 | `UI_DrawingPalette` · `UI_DrawingToolbar` (§6.6) | 단축키를 실제 바인딩에서 읽는 부분이 설정 창과 맞물린다 |
| 5 | §6.7 기존 다섯과 §6.9 연출 둘의 자리·서체 정리 | 1~4가 끝나야 영역이 확정된다. `UI_InGameMenu`도 여기 포함된다 |
| 6 | ~~§7 인게임 설정 진입~~ | **2026-09-16 완료.** 남은 것은 §7.2의 2·3(해상도 전환 제한)뿐이고 이 문서 범위 밖이다 |
| 7 | §6.8 화면 효과를 포스트프로세싱으로 | 급하지 않다. 품질 3단계와 함께 |

1~3단계가 "시급" 구간이다. 여기까지 하면 인게임 화면에서 **사람이 읽는 정보는 전부
uGUI**가 되고 겹침이 사라진다. 4~7은 그 뒤에 이어 붙이면 된다.

---

## 12. 검증 체크리스트

단계마다 아래를 통과해야 병합한다.

**배치**
- [ ] 1280×720 · 1920×1080 · 2560×1440에서 실제로 렌더해 겹침·잘림 없음
- [ ] 낮(A3 있음) / 밤(A3 없음)에서 알림 배너의 y가 따라 움직임
- [ ] 알림 3개가 동시에 떠도 주제 줄을 덮지 않음
- [ ] 아침 평가 컷신이 상단 스택을 덮지 않음 (숨기거나 아래로 내려가거나)
- [ ] 결투 중 알림이 결투 HUD와 겹치지 않음
- [ ] 모든 HUD가 화면 가장자리 24px 안쪽

**동작**
- [ ] 남은 시간 10초 이하에서 페이즈 바가 경고색으로 맥동
- [ ] QTE 키 3색 상태가 입력에 따라 바뀜, 실패 시 `실패 n회` 표시
- [ ] 팔레트 클릭으로 색이 바뀌고 선택 테두리가 따라감
- [ ] 도구 안내의 키 이름이 **설정에서 바꾼 키를 따라감**
- [ ] Esc가 입력창 → 메뉴 → 모달 → 창 → QTE 순으로 **하나에만** 감
- [ ] 인게임 메뉴가 열려 있는 동안에도 페이즈 타이머와 알림이 계속 갱신됨 (§8.4)

**회귀**
- [ ] `ToastQueue` 병합 규칙 그대로 — 알림 넣는 코드는 한 줄도 안 고쳤는가
- [ ] `QteSession` 미수정 — 잠금 해제가 여전히 되는가
- [ ] `PlayerActionGate.IsPointerOverUI`가 팔레트 위에서만 켜지는가
- [ ] Console 오류 0건

**놓치기 쉬운 것**
- [ ] 씬을 떠날 때 HUD가 전부 정리되는가 (`ToastPresenter`의 정적 `_instance` 잔존)
- [ ] 메뉴를 닫은 뒤 커서 잠금이 열기 전 상태로 돌아오는가
- [ ] TMP 폴백 0건 — 인게임 텍스트 전부 문화재돌봄체인가
- [ ] `Selectable`이 전부 `Navigation.Mode.None`인가

---

## 13. 다른 파트에 요청할 것

| # | 대상 | 내용 |
|---|---|---|
| 1 | 서버/호스트 | §7.2의 2·3 — 인게임 해상도 전환 중 `2907` 지연을 서버가 어떻게 다루는가, 아니면 인게임에서 화면 모드·해상도를 잠글 것인가. 지금은 잠기지 않은 채 열려 있다 |
| 2 | 기획 | §6.3의 준비·평가 안내 문구 확정. 지금 `"콘솔에서 준비"`는 쓸 수 없다 |
| 3 | 아트 | §6.4 알림 종류별 색 2벌, §6.5 QTE 키 칸 배경. 없으면 킷 v11 색으로 진행한다 |

---

## 14. 저장소 실사 근거

이 문서의 판단은 전부 아래 지점에서 나왔다. `develop` `d788788`(2026-09-16 재점검) 기준이며, 다음 사람이
다시 확인할 수 있게 줄 번호까지 남긴다.

| 주장 | 근거 |
|---|---|
| `OnGUI` 런타임 11곳 | §2의 표. `grep -rn "void OnGUI"` 결과에서 에디터·플레이테스트 도구를 뺀 것 |
| 페이즈 바와 알림이 겹침 | `PhaseController.cs:1170,1192,1208,1228`의 `Rect` y값과 `ToastPresenter.cs:17`의 `TopMargin = 62f` |
| 컷신이 상단 스택을 덮음 | `EvaluationCutscene.cs:203`의 `Screen.height * 0.06f`, 그 사이 `PhaseController.cs:1127`의 early return이 걸리지 않음 |
| 결투는 페이즈 바와 안 만남 | `PhaseController.cs:775`에서 `IsMatchOver = true` 뒤에 `FinishMatch()` → `TryStartDeathmatch` |
| `OnGUI`가 `CanvasScaler`를 안 탐 | 열한 곳 전부 `Screen.width`/`Screen.height` + 상수나 비율 |
| `"콘솔에서 준비"` | `PhaseController.cs:1190` |
| 하드코딩 단축키 안내 | `CanvasPainter.cs:602` |
| Esc 단일 펌프 | `GameInstance.cs:185`, 확장점 `EscapeHandler` `:30`·`:200` |
| Esc 이중 판독이 해소됨 | `PlayerCameraController.cs:241`이 `IsMenuBlocking`·`OwnsEscape` 동안 프레임을 건너뛴다. 예전 직접 판독은 `:278`에만 남았다 |
| QTE가 펌프를 안 탐 | `QteHud`는 `MonoBehaviour`이고 `QteRunner`도 `UIBase` 파생이 아님 |
| 입력 차단 스위치 | `PlayerActionGate.cs:27`(`IsMenuBlocking`, 신규)·`:28`(`IsUIBlocking`이 이를 포함)·`:184`·`:260` |
| 커서 소유자 | `PlayerCameraController.SuppressCursorLock` (`:115`), 적용 지점 `:232`·`:289`·`:384`. 인게임 메뉴는 따로 저장·복원한다(`InGameMenuController.cs:70,93`) |
| 커서를 직접 만지는 곳 | `EndingEntryPoint.cs:48`, `InGameMenuController.cs:72,80,155`, `PhaseController.cs:931`, `DuelArenaSpectatorCamera.cs:112`, `PlayerCameraController.cs:542,548` |
| 인게임 입력 30Hz 송신 | `PlayerInputStream.cs:478`. 메뉴 중에는 `PlayerInputReader.cs:116`·`HostLocalInputSource.cs:83`이 값을 비울 뿐 송신은 계속된다 |
| 페이즈 준비 응답 | `GameLoopClientService.cs:390` |
| uGUI 화면의 생성 위치 | `InGameEntryPoint.cs:1381,1395,1413`, `MorningReviewStage.cs:187`, `InGameMenuController.Start()` |
| 스스로 만드는 HUD | `ToastPresenter.Ensure()`, `CanvasPainter.cs:186`, `DuelArenaStage.cs:500`, `EvaluationCutscene.Play()` |
| 인게임 메뉴 구현 | `InGameMenuController.cs`(157줄), `UI_InGameMenu`, 회귀 테스트 `Tests/Editor/InGameMenuTests.cs` |
| 자유 색·전체 지우기 불가 | `DrawingHud.cs` 클래스 주석 — `NetworkCanvasBinding`이 색을 팔레트 인덱스로만 보냄 |
