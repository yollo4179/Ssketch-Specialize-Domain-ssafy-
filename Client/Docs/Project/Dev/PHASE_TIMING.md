# 아침·점심·저녁 페이즈 시간을 어디서 바꾸는가

**결론부터.** 대부분의 경우 고쳐야 하는 곳은 **C++ 서버 헤더 한 곳**이고, 고친 뒤
**서버를 다시 빌드**해야 합니다. Unity 인스펙터의 `PhaseConfig.asset`은 방에 들어가서
하는 멀티플레이에는 영향을 주지 않습니다.

```
Server/Server/Model/Room/Services/GameLoop/GameLoopService.h
```

## 1. 이름 대응표 — 먼저 여기서 헷갈립니다

세 군데가 페이즈를 서로 다른 이름으로 부릅니다.

| 기획 용어 | 클라이언트 `GamePhase` | 와이어 `DrawingSessionPhase` | 서버 `GameLoopPhase` | 하는 일 |
|---|---|---|---|---|
| 점심 | `Day` | `Drawing` | `Daytime` | 주제를 받아 그림을 그린다 |
| 저녁 | `Night` | `Chaos` | `Night` | 남의 집에서 그림을 훔치고 방해한다 |
| 아침 | `Morning` | `Evaluation` | `Dawn` | 익명 그림을 서로 평가한다 |
| 아침(점수 표시) | `Morning` | `EvaluationResult` | `EvaluationResult` | 라운드 점수를 보여 준다 |
| — | `Day`로 접힘 | `Waiting` | — | 아직 라운드 시작 전 |
| — | `Morning`으로 접힘 | `GameResult` | — | 최종 결과 |

여섯 단계가 셋으로 접히므로 1:1이 아닙니다. 접는 규칙은
[`MatchPhaseMap`](../../../Assets/Game/Features/Match/Runtime/MatchPhaseMap.cs)이
혼자 소유합니다 — 호출하는 쪽에서 `if (phase == ...)`를 복사하지 마십시오.

**서버 `Dawn`이 클라이언트 `Morning`(아침)입니다.** "Dawn = 새벽"이라고 읽어서 밤
다음의 짧은 전환으로 오해하는 일이 자주 있습니다.

## 2. 시간을 정하는 곳이 세 군데입니다

어느 곳이 실제로 쓰이는지는 **그 판이 어떻게 시작됐는지**로 갈립니다.

| # | 언제 쓰이는가 | 시간의 주인 | 고칠 파일 |
|---|---|---|---|
| 1 | **방에 들어가서 하는 멀티플레이 (현재 기본 경로)** | C++ 서버 | `Server/Server/Model/Room/Services/GameLoop/GameLoopService.h` — `constexpr` 4개 |
| 2 | 2900 세대를 지원하지 않는 **구형 서버 fallback** (Unity 호스트 권위) | Unity 호스트 | `PhaseConfig.asset` → `InGameEntryPoint.ResolveHostPhaseSeconds`가 읽음 |
| 3 | **오프라인·단독 씬** (`Room.Current == null`) | 로컬 | `PhaseConfig.asset` → `PhaseController.DurationFor`가 읽음 |

판단 기준은 `PhaseController.NetworkControlled`입니다. `InGameEntryPoint`가
`services.Room.Current != null`일 때 이 값을 `true`로 켭니다. `true`면 타이머가 서버가
내려준 남은 초를 세기만 하고 페이즈 전환도 서버만 합니다 — 로컬 설정값은 타이머에
전혀 쓰이지 않습니다.

### 2-1. 경로 1 — C++ 서버 (거의 항상 여기)

```cpp
// Server/Server/Model/Room/Services/GameLoop/GameLoopService.h
static constexpr uint32 DaytimeDurationSeconds = 10;          // 점심 / 그리기
static constexpr uint32 NightDurationSeconds = 10;            // 저녁 / 훔치기
static constexpr uint32 DawnDurationSeconds = 20;             // 아침 / 평가
static constexpr uint32 EvaluationResultDurationSeconds = 10; // 아침 / 점수 표시
```

- `constexpr`이라 **서버를 다시 빌드해야** 반영됩니다. 클라이언트만 다시 빌드하면
  옛 길이를 그대로 씁니다.
- 서버는 이 값을 `GameLoopPhaseStarted`(패킷 **2904**)의 남은 초로 내려보냅니다.
  클라이언트는 `InGamePhaseCoordinator` → `PhaseController.ApplyServerPhaseStarted`로
  받아 그 값을 그대로 셉니다.
- **현재 값은 반복 작업용 짧은 테스트 값입니다.** 기획 예산은 2 : 3 : 1 × 60초,
  즉 **120 / 180 / 60초**입니다
  ([`GAMEPLAY_SPEC.md`](../Design/GAMEPLAY_SPEC.md) "Session loop"). 플레이 가능한
  빌드를 만들기 전에 되돌리십시오.
- `TransitionTimeoutSeconds = 5`는 페이즈 길이가 **아닙니다.** 페이즈 경계에서 전원이
  준비 보고를 할 때까지 서버가 기다리는 한도입니다.

### 2-2. 경로 2·3 — `PhaseConfig.asset`

```
Assets/Game/Features/Match/Config/PhaseConfig.asset
```

| 인스펙터 필드 | 현재 값 | 뜻 |
|---|---|---|
| `Base Seconds Per Ratio Unit` | 60 | 비율 1칸이 몇 초인가 |
| `Day Ratio` | 2 | 점심 = 2 × 60 = 120초 |
| `Night Ratio` | 3 | 저녁 = 3 × 60 = 180초 |
| `Morning Ratio` | 1 | 아침 = 1 × 60 = 60초 |
| `Total Rounds` | 3 | 기본 라운드 수 (방 `MaxDay`가 있으면 그쪽이 우선) |

절대 시간 = `비율 × 기준값`입니다
([`PhaseConfig.cs`](../../../Assets/Game/Features/Match/Config/PhaseConfig.cs)).
에셋이 씬에 연결되지 않은 테스트 씬에서도 페이즈는 돌아야 하므로
`PhaseController`가 같은 기본값(2:3:1 × 60초)을 코드에 들고 있습니다 — 에셋을 고쳤는데
바뀌지 않으면 **씬의 `InGameEntryPoint`에 에셋이 연결됐는지** 먼저 보십시오.

경로 2에서 `EvaluationResult`의 **5초만 에셋이 아니라 코드에 박혀 있습니다**
(`InGameEntryPoint.ResolveHostPhaseSeconds`). 조정이 필요해지면 `PhaseConfig`로 옮기는
편이 맞습니다.

## 3. 증상 → 원인

| 증상 | 원인 |
|---|---|
| 인스펙터에서 `PhaseConfig`를 60초로 바꿨는데 게임은 그대로다 | 멀티플레이 판이라 경로 1이 쓰인다. 서버 헤더를 고치고 **서버를 다시 빌드**한다 |
| 서버 헤더를 고쳤는데 그대로다 | 서버를 다시 빌드하지 않았다. `Server/` 변경이 포함된 pull 뒤에도 재빌드가 필요하다 |
| 오프라인 씬만 시간이 다르다 | 정상이다. 오프라인은 경로 3(`PhaseConfig`)을 쓴다 |
| 페이즈가 아예 안 넘어간다 | 멀티플레이에서 페이즈 전환은 서버만 한다. 2904가 오는지 확인한다 |
| `DayNightButton`으로 스킵이 안 된다 | `AdvancePhase`는 `NetworkControlled`면 즉시 반환한다. 오프라인 전용 도구다 |

## 4. 알려진 어긋남 — 하늘 연출 페이스 (미해결)

`PhaseController.CurrentPhaseDuration`은 **언제나 로컬 `PhaseConfig` 기준**입니다.
멀티플레이 판에서는 실제 페이즈 길이가 서버 값이므로 둘이 어긋납니다. 서버가 10초인데
에셋이 120초면:

- `DayNightController`는 네트워크 판에서 이 진행률을 쓰지 않고 구간을 스스로 걸어가지만
  (`!phase.NetworkControlled` 분기), 걸어가는 **속도**는 여전히
  `CurrentPhaseDuration`(=120초)으로 계산합니다.
- 결과: 하늘이 120초 페이스로 천천히 움직이다가 10초 만에 다음 페이즈로 끊깁니다.
  낮에서 밤으로 넘어가는 노을이 거의 보이지 않습니다.

**고치려면** `ApplyServerPhaseStarted` / `ApplyNetworkPhase`가 받은
`secondsRemaining`을 페이즈 시작 시점에 한 번 기록해 두고, `NetworkControlled`일 때
`CurrentPhaseDuration`이 그 값을 돌려주면 됩니다. 하늘 연출 속도가 눈에 띄게 바뀌는
변경이라 이 문서에 적어 두고 적용하지 않았습니다 — 연출 담당과 합의한 뒤 진행하십시오.

## 5. 관련 파일

| 파일 | 역할 |
|---|---|
| `Server/Server/Model/Room/Services/GameLoop/GameLoopService.h` | **경로 1의 시간 상수 4개** |
| `Server/Server/Model/Room/Services/GameLoop/GameLoopService.cpp` | `GetDurationMilliseconds`, 페이즈 진행 |
| `Server/Server/Model/Room/Types/GameLoopTypes.h` | `GameLoopPhase` enum |
| `Assets/Game/Features/Match/Config/PhaseConfig.cs` / `.asset` | **경로 2·3의 시간 값** |
| `Assets/Game/Features/Drawing/Runtime/PhaseController.cs` | 타이머, `DurationFor`, 오프라인 전환 |
| `Assets/Game/Features/Drawing/Runtime/GamePhase.cs` | 클라이언트 3단계 enum |
| `Assets/Game/Features/Match/Runtime/MatchPhaseMap.cs` | 6단계 → 3단계 접기 규칙 |
| `Assets/Game/Features/Match/Runtime/InGamePhaseCoordinator.cs` | 2900·2902·2904 수신 |
| `Assets/Game/App/Runtime/EntryPoints/InGameEntryPoint.cs` | `NetworkControlled` 결정, `ResolveHostPhaseSeconds` |
| `Assets/Game/Features/Drawing/Runtime/DayNightController.cs` | 하늘 시각 계산 (§4 참고) |
