# 평가·라운드 전환 — 결정과 잠정 적용

담당: 평가 로직 / 다음 라운드 전환
기준일: 2026-09-08

이 문서는 **팀이 정한 것과, 정하지 않아서 내가 고른 것을 구분해 적어 둔 것**입니다.
잠정 적용한 항목은 팀이 다르게 정하면 바꿔야 하고, 어디를 바꾸면 되는지 함께 적었습니다.

코드에서 잠정 항목을 찾으려면:

```
grep -rn "잠정 적용" Client/Assets/Game
```

---

## 1. 팀이 정한 것 (8건)

| # | 결정 | 구현 위치 | 검증 |
|---|---|---|---|
| 1 | 물리 판정은 Unity 호스트, 페이즈·점수도 호스트 권위 | 클라이언트는 수신·표시·제출만. `WorldEventService.PhaseChanged` / `ReviewConfirmed` | — |
| 3 | 페이즈는 **매핑만** (`GamePhase` 교체 안 함) | `Features/Match/Runtime/MatchPhaseMap.cs` | `MatchPhaseMapTests` |
| 4 | 미제출자는 **평균값에서 제외** | `PaintingReview.RoundScore`, `ReviewConfirmedNotification.reviewerCount` | `PaintingReviewTests.미제출자는_분모에서_빠진다` |
| 5 | 자기 그림에 점수를 줄 수 있음 | 별도 코드 없음 — 리뷰 큐가 자기 그림을 걸러내지 않고, 호스트가 센 인원에 포함됨 | `PaintingReviewTests.자가_채점은_인원에_그대로_포함된다` |
| 6 | 동점은 **데스매치**로 | `MatchDirector.RequiresDeathmatch` / `TopTied()` | `MatchWinnerTests` |
| 7 | 3라운드, 나중에 선택 UI가 붙어도 수정 용이하게 | 라운드 수를 상수가 아니라 호스트 `roundIndex`에서 받음. 성적표는 실제로 돌린 라운드 수를 씀 | `MatchPhaseMapTests` |
| 8 | 4인이 같은 주제를 봐야 함 | `MatchPhaseMap.PromptSeed` + `RoundPrompt.Roll(seed)` | `RoundPromptSyncTests` |
| 11 | 평가 페이즈에서는 기절과 무관하게 평가 가능 | `MatchPhaseMap.OpensReview`가 상태 효과를 보지 않음 (주석에 명시) | — |

### 6번 데스매치에 대한 주의

데스매치 **모드 자체는 만들지 않았습니다.** 완전판이 밀레스톤 6으로 미뤄 둔 범위이고,
`GAMEPLAY_SPEC.md`의 "Still open"에도 `final tiebreak scope (deathmatch vs. MVP substitute)`로
남아 있습니다.

대신 **동점이라는 사실을 드러내는 신호**까지 만들었습니다. 이전 코드는 최상위 동점을
`마지막 라운드 점수 → 도둑질 횟수`로 조용히 가려서, 데스매치를 해야 하는 판이 그냥
끝나 버리고 아무도 몰랐습니다. 지금은 `RequiresDeathmatch`가 true가 되고 `TopTied()`가
동점자를 돌려줍니다. 데스매치가 만들어지면 그 값을 보고 들어가면 됩니다.

`Standings()`의 순서는 목록을 그리기 위한 표시용이고 **우승자를 정하는 근거가 아닙니다.**

### 7번 라운드 수에 대한 주의

`PhaseChange`에는 총 라운드 수 필드가 없습니다(표준안 확인). 그래서 클라이언트는
"몇 라운드짜리 판인가"를 모르고, **호스트가 `gameresult`를 보낼 때까지 계속 받습니다.**
성적표에는 실제로 관측한 라운드 수를 씁니다 — 선택 UI가 붙어 5라운드가 되어도 클라이언트
코드는 그대로입니다.

---

## 2. 정해지지 않아서 내가 고른 것 (3건)

### 안건 2 — 서버 핸들러 일정 (여전히 미결)

**잠정: 서버를 기다리지 않고 클라이언트 송신 경로를 완성했습니다.**

서버에 `2300`/`2301` 핸들러가 아직 없습니다. 그래도 만든 이유는 서버가 붙는 순간 코드를
고치지 않고 동작해야 하기 때문입니다.

그 사이의 동작을 이렇게 정했습니다.

- 점수를 누르면 **로컬에 먼저 반영**하고 화면을 넘깁니다. 네트워크 왕복을 기다리지 않습니다.
- 집계가 오지 않으면 자기가 낸 점수가 그대로 남습니다 (`PaintingReview.LocalScore`).
- 집계가 오면 조용히 서버 값으로 바뀝니다.
- 보내지 못해도 로컬 점수를 지우지 않습니다 — 지우면 사용자가 다시 내고, 그것이 진짜 중복 제출이 됩니다.

응답 패킷이 없는 설계라 **요청·응답을 짝지을 필요가 없어졌습니다.** 그래서 옛
`HostWorldCommandSender`(2707 봉투 송신기)는 지웠습니다.

바꿀 곳: `Features/Match/Runtime/ReviewService.cs`

### 안건 9 — 새 변경/명령 종류 번호 → **결정됨: 2300번대 전용 패킷**

처음에는 `ReviewChange` = 변경 17, `SubmitReview` = 명령 17로 만들었습니다. 팀이
**"평가는 2300번대 전용 패킷"**으로 정해 그 설계를 버렸습니다 — 드로잉(2100/2101
`C2SDrawStrokeChunk`)과 같은 관례입니다.

| | 옛 설계 | 지금 |
|---|---|---|
| 제출 | `2707` 봉투 + 명령 kind 17 | **`2300 SubmitReviewRequest`** |
| 확정 | `2710` 트랜잭션 + 변경 kind 17 | **`2301 ReviewConfirmedNotification`** |
| 집계 | Unity 호스트 | **C++ 서버** |

**가장 큰 결과는 점수 집계 주체가 바뀌는 것입니다.** 드로잉 `DrawHandler`처럼 서버가
필드를 검증하고 방 인원에게 중계하며, Unity 호스트는 개입하지 않습니다. 호스트 권위는
물리와 페이즈에 남습니다. 그래서 "미제출자는 평균에서 제외"(d4)도 서버가 세는
`reviewerCount`로 표현됩니다.

두 kind 공간은 **표준안 그대로 1~16으로 되돌렸습니다.** 새 kind가 필요한 사람은 17부터
고르면 됩니다. 번호 공간 전체는 여전히 `HostAuthorityMessages.cs`에 적혀 있습니다.

바뀐 것도 기록해 둡니다 — 그림을 **그린 사람의 PlayerId**로 평가를 식별합니다. 도둑질
때문에 그린 사람과 집 주인이 다를 수 있는데, 작품의 정체성은 그린 사람 쪽이 라운드 내내
고정됩니다. 이를 위해 `MatchParticipant.PlayerIdentifier`를 추가했습니다 — 기존 `Label`은
EntityId에서 파생된 로컬 문자열이라 서버와 주고받을 수 없습니다.

배치표는 `PACKET_SPEC.md §10.2~10.3`에 있습니다.

### 안건 10 — `PhaseController` 소유권

**잠정: 이번에는 옮기지 않고, 변경을 두 메서드에 모았습니다.**

근본 해결은 매치 시계를 `Features/Match`로 옮기고(`MatchClock`) 드로잉이 그것을
구독하는(`DrawingPhaseReactor`) 분리입니다. 이번에 하지 않은 이유:

- 페이즈가 **지금 동작하지 않는 상태**입니다. 구조를 옮기면서 동작을 고치면 나중에
  둘을 구분할 수 없습니다.
- `Drawing → Match`가 11곳, `Match → Drawing`이 1곳인데 그 1곳은 **주석뿐**입니다.
  실제 컴파일 순환은 없으므로 급하지 않습니다.

대신 이렇게 했습니다.

- 판단 규칙은 전부 `Features/Match/Runtime/MatchPhaseMap.cs`에 있습니다. **규칙을 바꿀 때
  `PhaseController`를 열 필요가 없습니다.**
- `PhaseController` 변경은 `ApplyNetworkPhase` / `ApplyNetworkBoundary` 두 메서드와
  `Update()` 한 분기에 국한됩니다. 드로잉 담당과 동시 수정이 나도 충돌 면적이 좁습니다.

다음 스프린트에 분리할 때 옮길 것: `CurrentPhase` · `RoundNumber` · `TimeRemaining` ·
`IsMatchOver` · `TotalRounds` · `BindMatch()` · `AdvancePhase()`
남길 것: `EnsureLocalPlayerPainting()` · 이젤 정리 · `Destroy(painting)` ·
`DayNightController` 동기화 · `RoundPrompt`

---

## 3. 새 와이어 계약

`PACKET_SPEC.md §10`에 배치표가 있습니다. 요약:

| 종류 | 번호 | 본문 | 필드 |
|---|---|---:|---|
| `PhaseChange` | 변경 10 (`2710` 안) | 10 | `phase u8` `roundIndex u8` `phaseEndTick u32` `ruleRevision u32` — **표준안 그대로** |
| `SubmitReviewRequest` | **패킷 2300** (C2S) | 12 | `targetPlayerId u64` `roundIndex u8` `score u8` `reserved u16` — **신규** |
| `ReviewConfirmedNotification` | **패킷 2301** (Broad) | 16 | `targetPlayerId u64` `roundIndex u8` `reviewerCount u8` `scoreTotal u16` `revision u32` — **신규** |

### 설계 근거 세 가지

**점수를 가져갈 사람을 `2301`에 담지 않았습니다.** 소유권은 밤이 끝날 때 확정되는 별개의
사실이고, 여기서 한 번 더 보내면 두 값이 어긋날 때 어느 쪽이 맞는지 판단할 근거가
없어집니다.

**평균을 반올림해 보내지 않고 합계와 인원을 따로 싣습니다.** 호스트와 클라이언트가
반올림을 다르게 해서 점수가 어긋날 여지를 없애고, 화면에 "3명 평가 · 평균 7.3"처럼
근거를 보여줄 수 있고, 안건 4의 결정이 `reviewerCount` 한 필드로 그대로 표현됩니다.

**`phaseEndTick`은 초가 아니라 tick입니다.** 수신 시각을 기준으로 남은 시간을 다시 재면
RTT만큼의 오차가 라운드마다 누적됩니다. 뺄셈은 **부호 있는 차이**로 봐야 합니다 — 크기를
그냥 비교하면 u32 경계에서 남은 시간이 49일로 튑니다.

---

## 4. 호스트 담당에게 필요한 것

**현재 origin의 어느 브랜치도 `PhaseChange`(변경 10)를 발행하지 않습니다.** `develop`에서
`PhaseChange`를 언급하는 곳은 `DrawingService.cs:307` 하나이고 그마저 `roundIndex`·
`phaseEndTick`·`ruleRevision`을 버리는 리더입니다. `HostWorldRunner.cs`는 페이즈를 모릅니다.

그래서 **호스트가 아래를 보내기 시작하면** 클라이언트 쪽은 이미 준비돼 있습니다.

1. 페이즈가 바뀔 때 `PhaseChange`(변경 10). `roundIndex`는 0부터, `phaseEndTick`은 절대 tick.
2. 마지막 라운드는 `roundresult`를 건너뛰고 `gameresult`로 가도 됩니다 — 클라이언트가
   그 경로에서도 라운드를 정산합니다.
### 서버 담당에게 필요한 것

3. `SubmitReviewRequest`(2300)를 받아 검증하고 집계에 넣습니다 — 같은 (제출자, 대상,
   라운드)는 **덮어쓰기**입니다. 응답 패킷은 없습니다.
4. 집계가 갱신되면 그림별 `ReviewConfirmedNotification`(2301)을 방 전체에 보냅니다.
   `reviewerCount`는 **실제 제출자 수**이고, `revision`은 갱신마다 올립니다.

### 확인 방법 — 서버 없이

`Tools/SSketch/Host Authority Playtest`로 띄우면 `HostAuthorityLoopbackHost`가 위 넷을
전부 흉내 냅니다. 낮 25초 · 밤 20초 · 평가 20초로 짧게 잡혀 있어 3라운드 한 판을
빠르게 돌 수 있고, 인스펙터에서 조절할 수 있습니다.

- `_drivePhases`를 끄면 **타이머가 멈춘 지금 상태를 재현**합니다.
- `_acceptReviews`를 끄면 제출이 타임아웃되는 상태를 재현합니다.
- 마지막 라운드는 `gameresult`로 직행시켜 그 경로의 정산 누락도 함께 검사합니다.

---

## 5. 검증

Unity Test Runner (Edit mode):

| 파일 | 검사 |
|---|---|
| `Tests/Editor/HostAuthorityProtocolTests.cs` | 세 레코드의 바이트 배치, 번호 공간, 모순값 거부 |
| `Tests/Editor/HostAuthorityServiceTests.cs` | 페이즈·평가 사건 발행, tick→초 환산, 모르는 값 처리 |
| `Tests/Editor/MatchPhaseMapTests.cs` | 6→3 매핑, 경계 판단, 3라운드 한 판 |
| `Tests/Editor/PaintingReviewTests.cs` | 평균 공식, 미제출 제외, revision 순서 |
| `Tests/Editor/MatchWinnerTests.cs` | 데스매치 신호, 표시 순서 결정성 |
| `Tests/Editor/ReviewSubmissionTests.cs` | 제출 바이트, 중복 차단, 실패 시 로컬 유지, 주제 결정성 |

### 인게임 실행 (루프백 호스트, 3라운드 한 판)

`Tools/SSketch/Host Authority Playtest`로 한 판을 끝까지 돌려 확인했습니다.

| 확인 | 결과 |
|---|---|
| 페이즈가 호스트 값으로 넘어감 (`Drawing → Chaos → Evaluation → RoundResult`) | **통과** |
| 라운드 번호 1 → 2 → 3 | **통과** |
| 라운드 정산이 라운드마다 한 번 (점수가 0이 아님) | **통과** |
| 마지막 라운드 `Evaluation → GameResult` 직행에서도 정산 | **통과** |
| 라운드마다 주제가 바뀜 | **통과** |
| 엔딩에 순위 4명과 "3일이 지났습니다" | **통과** |
| 최상위 동점에 "동점 n명 — 데스매치로 가립니다" | **통과** |
| 트랜잭션 누락 0 | **통과** |

**이 모드로 확인할 수 없는 것** — 방이 없으면 `NetworkCanvasBinding`이 붙지 않아 그림에
논리 ID가 없고(`PaintingIdentifier == 0`), 제출 경로가 조용히 비활성화됩니다. 점수는
`AutoScore`(캔버스 커버리지)로 떨어집니다. 그래서 아래는 방이 붙어야 확인됩니다.

- 평가 제출 → 호스트 확정 → 평균 반영 (d4·d5). 지금은 `ReviewSubmissionTests` 7건과
  `PaintingReviewTests` 9건이 그 몫을 집니다.
- 4인이 같은 주제를 보는지 (d8의 나머지 절반). 라운드마다 바뀌는 것은 확인됐고,
  같은 씨앗이 같은 주제를 내는 것은 `RoundPromptSyncTests`가 고정합니다.
  두 클라이언트로 보려면 창의 "참가용 실행 인자 복사"를 쓰세요.

### 인게임에서만 드러난 버그 세 건

단위 테스트가 전부 통과한 뒤에도 인게임에서 세 개가 나왔습니다. 셋 다 **테스트가 없던
경로**였고, 기록해 두는 이유는 같은 종류가 또 나올 자리이기 때문입니다.

1. **구독이 연결보다 늦음** — `HostAuthorityPlaytestRunner`가 TCP·UDP 연결을 끝낸 뒤에
   `PhaseChanged`를 구독했습니다. 호스트는 접속을 받는 순간 `PhaseChange`를 보내고,
   그 사이 프레임이 돌며 TCP가 pump되어 **첫 페이즈가 구독자 없이 버려졌습니다.**
   `PhaseChange`는 상태 통보라 다시 오지 않아, 다음 경계까지 HUD가 "못 받음"이었습니다.
   → 구독을 연결보다 앞으로 옮겼습니다.

2. **`PhaseController.Instance`가 성적표를 지움** — `Instance`는 없으면 새로 만들고 그
   `Awake`가 `MatchResult.Clear()`를 부릅니다. 씬을 떠난 뒤 정리 코드가 `Instance`를
   건드려 **방금 만든 성적표가 지워졌고** 엔딩이 "결과가 없습니다"로 떴습니다.
   → 만들지 않는 `PhaseController.Current`를 추가하고, 정리·핸들러·HUD를 그쪽으로
   바꿨습니다. `MatchResult.Clear(reason)`이 사유 없는 호출에 호출 스택을 남깁니다.

3. **데스매치 신호가 엔딩까지 안 감** — `MatchDirector.RequiresDeathmatch`를 만들었지만
   성적표에 싣지 않아, 1·2·3위가 모두 5점인 판에서 엔딩이 "우승 — 화가 2"로
   선언했습니다. **d6이 막으려던 바로 그 상황입니다.**
   → `MatchResult.RequiresDeathmatch`·`TiedAtTopCount`로 연결하고 `MatchWinnerTests`에
   2건 추가했습니다.

---

## 6. 아직 남은 것

### 3101/3104 소켓 검증 이식 (이동 담당 범위)

`Tests/Editor/UdpMovementIntegrationTests.cs`의 여섯 테스트를 **`[Ignore]`로 건너뛰게
해 두었습니다.** 검사 대상인 3003/3004(클라이언트 권위 좌표 업로드) 경로가
`cc92e38 "feat: integrate host-authoritative input movement"`에서 기본 `MessageRegistry`에서
빠지면서 전부 `Unregistered message type: UpdateCharacterStateRequest`로 실패합니다.
`PacketModels.cs`가 그 제거를 의도된 것으로 기록하고 있으므로 등록을 되살리는 것은
답이 아닙니다.

**지우지 않은 이유**: 그 파일이 보장하던 것이 *"서버는 클라이언트 codec을 쓰지 않으므로,
통과한다는 것은 클라이언트가 혼자 틀린 규격을 쓰고 있지 않다는 뜻"*이고, **새 경로에는
그 보장이 없습니다.** `HostAuthorityProtocolTests`·`HostAuthorityServiceTests`는 가짜
인메모리 클라이언트를 쓰고, 실제 소켓을 관통하는 이동 검증은 그 파일뿐이었습니다.

할 일: `UdpSpecCompliantTestServer`(403줄)를 3101을 읽고 3104를 보내는 형태로 다시 만들고
여섯 테스트를 그 위로 이식. `Tools/Runtime/HostAuthorityLoopbackHost.cs`가 이미 raw
바이트로 3101/3104를 주고받으므로 프레이밍은 거기서 가져올 수 있습니다.

### 평가·라운드 쪽

- **수감(구치소행) 처리** — 2026-09-07 pull로 확률이 0.1%→2%로 올라 실제로 발생합니다.
  수감자는 한 라운드를 건너뛰고 0점이며 평가도 제출하지 못합니다. `CommitRound()`가 그림
  없는 참가자에게 이미 0점을 주므로 점수는 맞지만, **평가창이 수감자에게 열리지 않아야
  하고 평균 분모에서 빠져야** 합니다. 안건으로 올릴 필요가 있습니다.
- **`ResetReady(bool readyRivals)` 제거** — 멀티플레이용 `ResetReady()`를 추가해 두었지만,
  준비 상태를 네트워크로 보내는 일 자체는 방/웨이팅룸 담당 영역과 겹칩니다.
- **`LockOwnership()`이 씬을 훑어 소유권을 정합니다.** 운반이 호스트 권위라 모든
  클라이언트가 같은 결론에 도달할 것으로 보지만, 확인하지 않았습니다. 표준안
  `PaintingChange`(변경 4)의 `lastSecuredHouseId`를 쓰는 것이 정답입니다.
- **`ScorePainting()`이 로컬 캔버스 커버리지를 읽습니다.** 스트로크가 전부 도착하지
  않으면 사람마다 다른 값이 나옵니다. 단독 씬 대체값으로만 쓰이도록 격리했지만,
  캔버스 동기화(드로잉 담당) 상태에 달려 있습니다.
