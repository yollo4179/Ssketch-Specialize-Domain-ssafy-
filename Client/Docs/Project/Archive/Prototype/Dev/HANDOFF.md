> ⚠️ **아카이브 — 프로토타입 기준 문서입니다.**
> 이 파일은 팀 저장소 이전의 단독 프로토타입 워크스페이스
> (`Assets/Scripts/`, `SampleScene.unity`)를 기준으로 작성됐습니다.
> **여기 적힌 파일 경로·클래스 이름은 현재 저장소에 존재하지 않을 수 있습니다.**
> 현재 상태는 `Client/Docs/Project/Dev/CURRENT_STATE.md`, 클라이언트 구조는
> `Client/Docs/`, 서버는 `Server/docs/`를 보십시오.
> 원본 위치: `specialized_project/ProjectDocs/` (2026-09-07 이관)

# AI Handoff

Updated: 2026-09-02

> **저장소 주의 (2026-08-27):** part 17부터의 작업은 원본 프로토타입(`Assets/Scripts/…`,
> `SampleScene`)이 아니라 **팀 저장소 `S15P21D204/Client`**(LIRI 아키텍처, Unity
> 6000.3.22f1, URP)에서 이뤄집니다. part 16 이하의 파일 경로는 전부 원본 프로토타입
> 기준입니다. 밀레스톤 1~3은 이미 Client로 포팅되어 있지만 그 포팅 작업 자체는
> 이 문서에 기록되지 않았습니다 — `Client/Docs/Project/` 전체에 `S15P21D204`/`LIRI` 언급이
> 하나도 없는 상태이고, Client 쪽 아키텍처 문서는 `S15P21D204/Client/Docs/`에
> 따로 있습니다. **`CURRENT_STATE.md`의 파일 경로를 Client 작업에 그대로 믿고
> 쓰면 안 됩니다.**

## Latest completed work (2026-09-02, part 27)

> 팀 저장소 `S15P21D204/Client` 기준.

**Asset Store 기본 경로로 임포트돼 있던 서드파티 팩 3종을 `Assets/ThirdParty/` 아래로
이동하고 `.gitignore`·문서를 정리했습니다.**

`Assets/Synty/`, `Assets/ithappy/`, `Assets/Town Music Pack Volume 2/`가 규칙 3(원본 팩은
`Assets/ThirdParty/<팩>/`에 두고 커밋하지 않는다)을 어긴 채 최상위에 풀려 있었습니다.
탐색기로 옮기면 GUID가 깨지므로 `AssetDatabase.MoveAsset`을 쓰는 에디터 도구
`Assets/Game/Tools/Editor/ThirdPartyPackRelocator.cs`(Dry Run / 실행 2단 메뉴)를 만들어
처리했습니다. 사용자가 Unity에서 두 메뉴를 실행했고, Editor.log 기준 Dry Run 6/6,
실행 6/6 성공에 실패 0건, 남은 빈 폴더(`Assets/Synty`, `Assets/Synty/PolygonNatureBiomes`)
2개는 도구가 정리했습니다.

**gitignore가 새 경로를 다 못 잡고 있던 문제를 같이 고쳤습니다.** 이 저장소의 무시 규칙은
`/Assets/ThirdParty/` 통짜가 아니라 **팩 이름별**이라, 이동 직후 `ithappy/`와
`Town Music Pack Volume 2/`가 untracked로 올라와 있었습니다(합 262MB). 두 팩의 규칙을
ThirdParty 목록에 추가했고, 최상위 경로 항목은 지우지 않고 남겼습니다 — Asset Store에서
다시 받으면 또 최상위로 풀리기 때문이며 `Epic Toon FX`가 이미 같은 방식입니다(주석을
현재 사실에 맞게 고쳐 둠).

**부수 효과 발견 — 커밋하면 안 되는 변경 2건.** Synty 데모 씬들이 구형 Post Processing
Stack v2를 참조해서 `com.unity.postprocessing` 3.5.4가 `Packages/manifest.json`에 들어오고,
`ProjectSettings.asset`의 `scriptingDefineSymbols`에 전 플랫폼으로
`UNITY_POST_PROCESSING_STACK_V2`가 박혔습니다. 이 프로젝트는 URP(Volume)이고
`Assets/Game`·`Assets/ThirdPartyUsed`·팩 스크립트 어디에도 PPv2 참조가 없습니다 —
로컬 전용 팩의 부작용이므로 ARTnGAME(part 18) 때와 같은 판단으로 커밋 대상이 아닙니다.

### Files changed

- `S15P21D204/Client/.gitignore` — ThirdParty 목록에 `ithappy`/`Town Music Pack Volume 2`
  추가, 최상위 잔재 규칙 주석 갱신
- `S15P21D204/Client/Docs/THIRD_PARTY_ASSETS.md` — "Asset Store 기본 경로로 임포트된 팩을
  ThirdParty/로 옮기기" 절 신설, Synty/ithappy/Town Music 항목 갱신·추가
- `Client/Docs/Project/Dev/HANDOFF.md`, `DEV_LOG.md`
- (사용자 실행분) `Assets/Synty/**`, `Assets/ithappy/**`,
  `Assets/Town Music Pack Volume 2/**` → `Assets/ThirdParty/` 아래로 이동. 전부 gitignore
  대상이라 커밋 내용에는 잡히지 않습니다.
- 미커밋 상태로 남아 있는 것: `Assets/Game/Tools/Editor/ThirdPartyPackRelocator.cs`(신규,
  untracked), `Packages/manifest.json`, `packages-lock.json`, `ProjectSettings.asset`,
  `Assets/Game/Shared/Fonts/Resources/Fonts/StartFont SDF.asset`

### Validation actually performed

- Editor.log에서 Dry Run·실행 로그 원문 확인 — 6/6 성공, 실패 0, 빈 폴더 2개 삭제.
- 이동 이후 로그 전체를 error/exception/missing으로 훑어 신규 오류 0건 확인.
- 디스크에서 최상위 잔재 0건, 목적지 트리(`ThirdParty/Synty/` 서브팩 7개,
  `PolygonNatureBiomes/PNB_Tropical_Jungle`) 존재 확인.
- `git status`가 에셋 노이즈 없이 의도한 5개 항목만 남는지, `git check-ignore -v`로 세 팩이
  실제로 어느 규칙에 잡히는지 확인.
- PPv2 참조처를 `Assets/Game`·`ThirdPartyUsed`·팩 `.cs` 전수 grep으로 확인(0건,
  Synty 데모 `.unity`에서만 발견).

### Not validated

- **Play Mode를 돌리지 않았습니다.** 이번 세션에는 Unity MCP가 붙어 있지 않아 씬 실행·
  스크린샷 검증을 못 했습니다. 이동한 팩은 카탈로그 미등록·미사용이라 게임 화면에 영향이
  없어야 하지만, 실제 확인은 안 된 상태입니다.
- 프리팹/씬을 열어 참조 누락을 눈으로 보지는 않았습니다(로그에 오류가 없다는 것까지만).

### Open risks

- `StartFont SDF.asset`이 2,424줄 삭제로 잡혀 있습니다. 확인해보니 이 폰트는 Dynamic
  모드(`m_AtlasPopulationMode: 1`)에 `m_ClearDynamicDataOnBuild: 1`이라 TMP가 캐시된
  글리프 아틀라스를 비운 것이고, 소스 폰트 참조(GUID `8adead56…`)는 살아 있습니다 —
  런타임에 다시 채워지므로 손상은 아닙니다. 다만 이 diff는 앞으로도 계속 재발합니다.
- 이동한 3종은 합 958MB이며 전부 로컬 전용입니다. 다른 팀원 환경에는 존재하지 않으므로,
  이 팩에서 뭔가를 쓰기 시작하면 반드시 재추출 절차로 `ThirdPartyUsed/`에 올려야 합니다.

### Suggested next action

Unity를 다시 열어 콘솔이 깨끗한지와 주요 씬이 정상인지 한 번 보고, 커밋할 때는
`manifest.json`/`packages-lock.json`/`ProjectSettings.asset`(PPv2 관련)을 제외한 채
`.gitignore`·`ThirdPartyPackRelocator.cs`·문서 3개만 담는 것이 맞습니다.

## Latest completed work (2026-08-31, part 26)

**`origin/develop` 병합 — 충돌 4건 해결, 78개 테스트 + Play Mode 검증 통과.**

develop이 8커밋 앞서 있었고, 그중 두 개가 정확히 제가 오늘 고친 파일을 건드렸습니다
(`fix: 그림 그리기 및 그림 들기 버그 수정`, `feat: 클라이언트 패킷 디버그 UI 추가`).

**해결 방식 — 파일마다 다릅니다**
- `PaintingEasel.cs` → **팀원 버전 채택.** 팀원이 제 teardown 버그를 더 근본적으로 고쳤습니다:
  `StopPainting`에서 그림 생성을 아예 제거(*"잠깐 손을 뗀 것만으로 그림이 바닥에 떨어지고
  다시 손댈 수 없게 된다"*). 제 `producePainting` 매개변수는 불필요해져 버렸고, 드로잉 모드
  커서/공격 억제만 얹었습니다.
- `CanvasPainter.cs` → **제 벡터 구조 유지 + 팀원 기능 이식.** 팀원 변경의 정체는 밤 보강
  (`PaintingTouchUp`)이었습니다 — 이젤 밖 붓질을 위한 `ExternalPaintingActive`/`SetCanvas`,
  `RequireComponent` 제거. 넷 다 이식하고, **이젤 없이 동작하도록 세 곳을 추가로 고쳤습니다**:
  (1) 이미 그려진 캔버스의 `PaintingSurface`와 그 설정을 받아쓰기(그 경로엔 Configure를
  불러줄 부트스트랩이 없음) (2) 소유자 판정을 `_easel.OwnerLabel` → `ResolveCanvasOwner()`로
  — **안 고쳤으면 밤 보강 때 NullReference로 죽었습니다** (3) `PaintingSurface.Config` 공개.
- `TcpNetworkClient.cs` / `AppCompositionRoot.cs` → **양쪽 다 살림.** 팀원의 패킷 디버그
  스트림 계측 + 제 heartbeat/상태이벤트/미등록패킷 카운터. 팩토리가 디버그 스트림을 받도록
  시그니처를 넓혔습니다.
- 자동 병합: `GameInstance.cs`, `MainThreadMessageQueue.cs`.
- 팀원이 상호작용 키를 E→F로 바꿔 드로잉 HUD 안내도 F로 맞췄습니다.

**검증**
- EditMode 테스트 **78개 전부 통과**(병합 후 재실행).
- Play Mode: 낮 이젤 — 그리기 종료 시 **그림 개수 3→3 유지**(팀원 수정 정상 동작), 캔버스와
  붓질 보존, 커서 억제 정상. 밤 보강 — `F : 그림 보강` 프롬프트, `ExternalPaintingActive`,
  면·설정·소유자 해결 전부 통과.
- **사보타주 판정이 두 기능의 접점에서 맞물립니다**: 내 그림 보강 → `IsSabotage=False`,
  남의 그림 훼손 → `IsSabotage=True`, 그 사보타주 붓질은 내가 Undo 불가(기획서 §2.1).
  팀원의 밤 보강과 제 스트로크 소유권이 우연히 정확히 맞았습니다.
- 콘솔 클린.

**함정 하나 기록:** 검증 중 라이벌 그림의 스트로크가 0개로 보여 병합 회귀를 의심했는데,
**플레이 중 도메인 리로드**(파일 편집 + refresh가 Play 시작과 겹침) 때문이었습니다. 정적 필드
(`DrawingSliceBootstrap._drawingConfig`)가 null이 되고 `PaintingSurface`의 런타임 전용 상태
(`_strokes`)가 초기화되는데 픽셀 버퍼는 남아 "그림은 보이는데 스트로크는 0" 상태가 됩니다.
**플레이 모드를 껐다 깨끗하게 다시 켜니 strokes=3으로 정상**이었습니다. 앞으로 Play 중 스크립트
편집 후에는 반드시 재진입하고 검증하십시오.

Files changed: 병합 커밋(69 files) + 충돌 해결 6개 파일
(`AppCompositionRoot`, `CanvasPainter`, `PaintingEasel`, `TcpNetworkClient`, `PaintingSurface`,
`NetworkClientFactory`).

## Latest completed work (2026-08-31, part 25)

**Heartbeat 구현 — 검토 §5의 가장 아픈 미구현 항목.**

요청을 주고받지 않는 동안에는 서버가 죽어도 TCP가 바로 끊기지 않아 클라이언트가 계속
`Connected`로 남습니다. **대기실에서 가만히 있는 상태가 정확히 그 상황**이라 유령 세션이 생깁니다.

**계약 (`PACKET_SPEC.md` §1.6·§4·§6.1에 추가)**
- `Ping`(1) C2S / `Pong`(2) S2C, 둘 다 payload 없음(`size = 8`)
- Ping은 1 이상의 sequence로 나가고 Pong이 같은 값을 돌려줍니다 — 그래야 `RequestAsync`가
  짝지어 timeout까지 처리합니다
- 5초 간격 / 15초 대기. golden byte `08 00 01 00 01 00 00 00` / `08 00 02 00 01 00 00 00`

**구현**
- `HeartbeatOptions` — 간격·timeout, `Default`(5/15), `Disabled`. **timeout이 간격보다 짧으면
  생성 자체를 거부**합니다(다음 Ping 전에 이전 Ping이 만료돼 정상 연결이 끊기는 설정).
- `TcpNetworkClient.TickHeartbeat` — `Pump`에서 프레임마다. 시간은 `Stopwatch` 기준이라
  `Time.timeScale` 무관(문서 §11.1 요구사항).
- 실패는 백그라운드에서 플래그만 세우고 **연결 종료는 Pump(메인 스레드)에서** — part 23에서
  정리한 스레드 규칙을 그대로 따릅니다.
- `NetworkErrorKind.HeartbeatTimeout` 추가.
- 설정 주입 경로 신설: `ProjectConfig` → `GameInstance`(직렬화 필드) → `AppCompositionRoot`.

**기본값은 꺼짐입니다 — 의도적입니다.** 서버가 아직 `Ping`을 처리하지 못하는데 켜면, 지금의
에코 서버는 Ping을 그대로 되돌려 보내므로 응답이 `Pong`이 아니라 `Ping`이 되어 **응답 타입
불일치로 연결이 끊깁니다.** 서버가 1/2를 구현하면 `ProjectConfig`에서 간격을 5초로 올리면
됩니다. 테스트 `팩토리_기본값은_꺼져_있다`가 이 상태를 고정합니다.

**구현 중 발견한 것:** Ping을 `Pump` 안에서 그냥 `await`하면 연속이 Unity
SynchronizationContext에 실려, 메인 스레드가 다음 프레임으로 넘어갈 때까지 왕복이 진행되지
않습니다. 프레임이 멈춘 상황에서는 "서버가 죽었는지 확인하는 장치"가 같이 멎는 셈이라
`Task.Run`으로 시작하도록 바꿨습니다. (테스트가 이걸 먼저 잡아냈습니다 — Ping이 1번만 나가고
timeout도 동작하지 않았습니다.)

**테스트 `Tests/Editor/HeartbeatTests.cs` 8개 + golden 2종 — 총 78개 전부 통과.**

**중간에 있었던 일:** 컴파일 에러가 난 상태로 테스트가 한 번 돌아 **이전 어셈블리 기준으로
"통과"가 나왔습니다**(75개, 새 테스트가 포함되지 않음). refresh 후 콘솔을 확인하지 않고
바로 테스트를 돌린 탓입니다. 이후 에러를 고치고 다시 돌려 78개로 맞췄습니다 —
**테스트 개수가 늘지 않으면 컴파일 실패를 의심해야 합니다.**

**남은 것:** `ProjectConfig` 에셋은 아직 만들지 않았습니다(연결하려면 GameInstance가 있는 씬을
건드려야 하고, 지금은 기본값 꺼짐으로 동작하므로 급하지 않습니다). 로그인 화면을 만들 때
`AppServices` 등록과 함께 처리하는 것이 자연스럽습니다.

Files changed (전부 `S15P21D204/`):
`Client/Assets/Game/Infrastructure/Network/Payloads/HeartbeatMessages.cs` (new),
`Client/Assets/Game/Infrastructure/Network/TCP/HeartbeatOptions.cs` (new),
`Client/Assets/Game/Infrastructure/Network/TCP/TcpNetworkClient.cs`,
`Client/Assets/Game/Infrastructure/Network/NetworkClientFactory.cs`,
`Client/Assets/Game/Infrastructure/Network/Protocol/{PacketModels,MessageSerialization}.cs`,
`Client/Assets/Game/Core/Contracts/Network/NetworkModels.cs`,
`Client/Assets/Game/App/{Config/ProjectConfig.cs,Runtime/Bootstrap/{GameInstance,AppCompositionRoot}.cs}`,
`Client/Assets/Game/Tests/Editor/{HeartbeatTests.cs (new),PacketGoldenTests.cs,SpecCompliantTestServer.cs}`,
`PACKET_SPEC.md`, `Client/Docs/TCPNetworks/{TCPNetworkStructure,REVIEW_2026-08-31}.md`.

## Latest completed work (2026-08-31, part 24)

**검토 §3.2~§3.5 정리 — 문서-코드 불일치 4건 해소. 이로써 §3의 6건이 전부 끝났습니다.**

원칙은 "문서가 맞으면 코드를 고치고, 코드가 맞으면 문서를 고친다"였습니다. 다만 문서를
고치는 쪽도 **빠져 있던 안전장치는 채웠습니다.**

| 항목 | 결정 | 코드 | 문서 |
|---|---|---|---|
| 3.2 가짜 null 의존 | 안전망 유지 + **경고 추가** | `MessageDispatcher` | §8.1 정정 |
| 3.3 짝 없는 응답 발행 | 발행 유지 + **경고 추가** | `TcpNetworkClient.Pump` | §9.1 정정 |
| 3.4 미등록 ID 반복 | **64회 초과 시 연결 종료** | `TcpNetworkClient.Pump` | §7 임계값 명시 |
| 3.5 Big Endian 레거시 | **제거** | `ExamplePayload*` 삭제 | §7 삭제 표시 |

**3.2** — 파괴된 소유자의 구독을 자동 해제하는 안전망은 남기되, 조용히 넘어가지 않고 경고를
남깁니다. 해제를 잊은 자리가 로그에 드러납니다.

**3.3** — 짝 없는 응답을 폐기하면 `SendAsync` + `Subscribe` 조합이 아무 신호 없이 죽으므로
발행은 유지하고, 문서가 요구했던 경고 로그를 추가했습니다. 대기 중인 요청이 있으면 그쪽만
완결되고 Dispatcher로는 가지 않는다는 점도 문서에 명시했습니다.

**3.4** — 연결마다 미등록 패킷 수를 세어 64를 넘으면 프로토콜 불일치로 끊습니다. 그 아래에서는
종전대로 경고 후 건너뜁니다(상대가 새 패킷을 먼저 추가한 경우를 죽이지 않기 위해).

**3.5** — `ExamplePayload`/`ExamplePayloadCodec`/`PacketId.LegacyExamplePayload`와 registry
등록을 삭제했습니다. **이제 코드베이스에 Little Endian 예외가 없습니다.** `NetworkTest` 씬은
실제 계약 패킷 `LoginRequest`(900)를 보내고 `LoginResponse`(진짜 서버)와
`LoginRequest`(에코 서버가 되돌린 내 바이트)를 둘 다 구독합니다 — 에코가 보이는 것 자체가
"프레이밍이 맞다"는 신호라 개발용으로 그대로 쓸모가 있습니다. 씬이 바인딩한 public 멤버
(`ipinput`/`portinput`/`onConnectButtonClick`/`onSendButtonClick`)는 그대로 두었고
`nicknameinput`만 추가했습니다(비워도 "테스터"로 동작).

**테스트 4종 추가 — 총 68개 전부 통과.** 짝 없는 응답 경고 / 미등록 패킷 한계 초과 시 종료 /
한계 안에서는 유지 후 정상 요청 성공 / 파괴된 소유자 자동 해제 경고.

**다음은 검토 권고 3번 Heartbeat입니다** — 사용자 확인 후 진행 예정.

Files changed (전부 `S15P21D204/`):
`Client/Assets/Game/Infrastructure/Network/Dispatching/MessageDispatcher.cs`,
`Client/Assets/Game/Infrastructure/Network/TCP/TcpNetworkClient.cs`,
`Client/Assets/Game/Infrastructure/Network/Protocol/{PacketModels,MessageSerialization}.cs`,
`Client/Assets/Game/Infrastructure/Network/Payloads/ExamplePayload{,Codec}.cs` (삭제),
`Client/Assets/Game/App/Runtime/EntryPoints/NetworkTestEntryPoint.cs`,
`Client/Assets/Game/Tests/Editor/{RequestLifecycleTests,MessageDispatcherTests}.cs`,
`Client/Docs/TCPNetworks/TCPNetworkStructure.md` (§7·§8.1·§9.1 정정),
`Client/Docs/TCPNetworks/REVIEW_2026-08-31.md` (§3.2~3.5 해결 표시 + §9 추가).

## Latest completed work (2026-08-31, part 23)

**검토 §3.1 수정 — 연결 상태·오류 통지를 메인 스레드(Pump)로 통일.**

part 22 검토에서 가장 시급하다고 본 항목입니다. `StateChanged`/`Faulted`가 상태를 전이한
스레드에서 그대로 발생해, 백그라운드에서 `ConnectAsync`를 부르면 핸들러도 백그라운드에서
돌았습니다. 문서 §10.2는 상태 이벤트 발행을 메인 스레드 영역으로 규정합니다.

**바뀐 것**
- `MainThreadMessageQueue`: 제어 이벤트 `StateChangedEvent`/`FaultedEvent` 추가 +
  상한을 우회하는 `EnqueueControl`. 큐가 가득 차는 상황이 곧 연결을 끊어야 하는 상황인데
  거기서 종료 통지까지 버리면 "끊긴 줄 모르는" 상태가 됩니다.
- `Clear()`가 **수신 메시지만** 버리도록 수정. 이전엔 아직 전달 안 된 상태 통지까지 지워
  UI가 연결 종료를 못 받을 수 있었습니다.
- `TcpNetworkClient`가 이벤트를 직접 부르지 않고 큐에 넣고, `Pump`가 발행합니다.
  **`State` 속성은 여전히 즉시 갱신**되므로 `ConnectAsync` 직후 `State`를 읽는 코드는 무영향.
- 발행을 `try/catch`로 격리. Pump에서 발행하게 되면서 구독자 예외가 Pump의 catch에 걸려
  "프로토콜 위반"으로 오인돼 멀쩡한 연결을 끊을 수 있게 됐기 때문입니다.

**회귀 테스트** `Tests/Editor/ConnectionEventThreadTests.cs` 5개 추가 — 총 **64개 통과.**

**테스트가 실제로 회귀를 잡는지 확인했습니다.** 수정을 한 줄 되돌려 돌려보니
`Expected: 1 But was: 1462`(메인 스레드가 아니라 스레드풀 스레드)로 실패했고, 구독자 예외
테스트도 예외가 `ConnectAsync` 밖으로 튀어나가 실패했습니다. 복원 후 전부 통과.

`SubscribeConnection` API 자체는 여전히 없습니다(이벤트 방식 유지). 실행 스레드 위험이
사라졌으므로 인터페이스를 문서에 맞출지는 별도 판단 사항으로 남겼습니다.

Files changed (전부 `S15P21D204/Client/Assets/Game/Infrastructure/Network/`):
`TCP/MainThreadMessageQueue.cs`, `TCP/TcpNetworkClient.cs`,
`../../Tests/Editor/ConnectionEventThreadTests.cs` (new),
`Client/Docs/TCPNetworks/REVIEW_2026-08-31.md` (§3.1 해결 표시 + §8 추가).

## Latest completed work (2026-08-31, part 22)

**TCP 네트워크 모듈 재검증·검토 — `Client/Docs/TCPNetworks/` 두 문서(1,676줄) 전수 대조.**

결과 문서: `Client/Docs/TCPNetworks/REVIEW_2026-08-31.md`.
문서의 규정을 코드에서 확인하고, 확인만으로 부족한 것은 테스트로 재현했습니다.
문서 §16(테스트 전략)이 요구하는데 없던 케이스를 새로 작성 — **총 59개 통과.**

**새 테스트 3종**
- `Tests/Editor/PacketDecoderTests.cs` (§16.1, 10개) — 1바이트씩 수신 / payload 분할 /
  프레임 병합 / **한 프레임 끝 + 다음 프레임 일부** / payload 0 / size < 헤더 / payload 한계 /
  수신 버퍼 한계 / 미등록 ID 프레이밍 통과 / Reset
- `Tests/Editor/MessageDispatcherTests.cs` (§16.2, 9개) — 타입별 호출 / 해제 / 다중 구독 /
  dispatch 중 해제·추가 / handler 예외 격리 / CompositeSubscription
- `Tests/Editor/RequestLifecycleTests.cs` (§16.3·§16.4, 8개) — timeout / 취소 /
  연결 종료 시 pending 전체 실패 / 서버 강제 종료 / 응답 타입 불일치 / 모르는 sequence /
  **Pump 전 handler 미호출** / sequence 증가
- `Tests/Editor/NetworkTestPump.cs` — 공용 도구(스레드풀 실행 + 메인 스레드 Pump)

**검토 중 발견해 고친 결함 3건**
1. **`TcpTransport` 수신 루프가 NRE로 조용히 죽을 수 있었음.** 루프가 필드 `_stream`을 직접
   읽어 `CleanupSocket()`의 `_stream = null`과 겹치면 NullReferenceException이 나는데, catch
   절이 그걸 잡지 않아 **`Closed`가 발생하지 않은 채 태스크만 죽고 클라이언트는 `Connected`로
   남는** 상태가 가능했습니다. 스트림을 루프 인자로 캡처하도록 수정.
2. **재연결마다 `CancellationTokenSource` 누수.** 새로 만들기 직전에 이전 것을 Dispose.
3. **로그에 비밀번호가 평문으로 남을 수 있었음(§12 위반).** `NetworkWireLog.Dump`가 payload
   전체를 hex로 찍는데 `RoomCreateRequest`/`RoomJoinRequest` payload에 방 비밀번호가 평문
   UTF-8로 들어 있습니다. `IncludePayload` 플래그(기본 false) 신설 — 기본은 헤더까지만.

**`PACKET_SPEC.md` 자체 오류도 정정.** §1.5에 "payload 길이 불일치 시 그 패킷만 무시하고 연결
유지"라고 적었으나 실제 코드는 연결을 끊습니다. 설계 문서 §3.8("프로토콜 위반은 즉시 실패")과
코드가 맞으므로 명세를 코드에 맞춰 고쳤습니다.

**팀 판단이 필요한 문서-코드 불일치 6건** (상세는 REVIEW 문서 §3)
- **§3.1 (우선순위 높음)** `SubscribeConnection` 미구현 + `StateChanged`/`Faulted`가
  **전이한 스레드에서 그대로 발생**합니다. 문서 §10.2는 상태 이벤트를 메인 스레드 영역으로
  규정합니다. 지금은 UI에서만 연결해 사고가 없지만 계약으로 보장되지 않습니다 —
  백그라운드에서 연결하는 코드가 하나 생기면 그 자리에서 터집니다.
- §3.2 문서는 "가짜 null에 기대지 않는다"인데 `MessageDispatcher`가 정확히 그걸 합니다
- §3.3 짝 없는 응답을 Dispatcher에 발행(문서는 기본 미발행) — 코드 쪽이 실용적, 문서 갱신 권장
- §3.4 미등록 ID 반복 시 연결 종료 없음
- §3.5 `ExamplePayloadCodec`만 Big Endian(나머지 전부 Little Endian)

**문서가 요구했으나 미구현 5건**: Heartbeat(§11.1), 재접속 정책(§11.2), 연결 generation
ID(§3.10), TLS(§13), 인증 전 화이트리스트(§13). 이 중 **Heartbeat 부재가 실질적으로 가장
아픕니다** — 요청을 보내지 않는 동안(대기실에서 가만히 있을 때) 서버가 죽어도 모릅니다.

Files changed (전부 `S15P21D204/`): `Client/Docs/TCPNetworks/REVIEW_2026-08-31.md` (new),
`Client/Assets/Game/Tests/Editor/{PacketDecoderTests,MessageDispatcherTests,RequestLifecycleTests,NetworkTestPump}.cs` (new),
`Client/Assets/Game/Infrastructure/Network/TCP/TcpTransport.cs` (결함 2건 수정),
`Client/Assets/Game/Infrastructure/Network/Protocol/NetworkWireLog.cs` (payload 로깅 opt-in),
`PACKET_SPEC.md` (§1.5 정정).

## Latest completed work (2026-08-31, part 21)

**로그인 수직 슬라이스 — 서버를 기다리지 않고 규격대로 구현하고 실제 소켓으로 관통 검증.**

사용자 결정: "클라가 먼저 만들면 백엔드가 따라온다." 그래서 헤더 합의를 기다리지 않고
`PACKET_SPEC.md`(8바이트 LE) 기준으로 클라이언트를 완성하고, **명세를 독립적으로 구현한
상대와 실제로 통하는지**까지 증명했습니다.

**새 런타임 코드 (전부 `S15P21D204/Client/Assets/Game/`)**
- `Infrastructure/Network/NetworkClientFactory.cs` — 네트워크 클라이언트 조립을 한 곳으로.
  `AppCompositionRoot`가 직접 조립하고 있어서 UIRoot·PrefabCatalog 없이는 만들 수 없었고
  (`TcpNetworkClient` 생성자는 internal이라 다른 어셈블리에서 부를 수도 없음) 테스트가
  불가능했습니다. 이제 앱과 테스트가 같은 구성을 씁니다.
- `App/Runtime/Session/UserSessionManager.cs` — 빈 스텁이었습니다. 내 `PlayerId`·닉네임을
  보관하고 `IsMe(playerId)`를 제공합니다. 대기실에서 "어느 슬롯이 나인가"의 유일한 근거입니다.
  연결이 끊기면 비웁니다.
- `App/Config/ProjectConfig.cs` — 빈 스텁이었습니다. 서버 host/port(기본 10000 —
  `Server.cpp`의 `listener.Start(10'000)`와 일치)·연결 timeout·요청 timeout.
  `HowToUseNetworkClasses.md` §6.3의 "endpoint를 UI에 하드코딩하지 않는다"를 따릅니다.
- `Features/Authentication/Runtime/LoginService.cs` — 기능 서비스. 닉네임 사전 검증
  (1~20자, UTF-8 60바이트, 제어 문자 금지 — 서버 왕복 한 번을 아낌), `RequestAsync`,
  결과 코드를 도메인 `LoginResult`로 변환, 세션 갱신, 연결 끊김 시 세션 무효화.
  UI는 패킷을 몰라도 됩니다(`HowToUseNetworkClasses.md` §16.1).

**새 테스트 — 32개 전부 통과 (골든 23 + 로그인 관통 9)**
- `Tests/Editor/SpecCompliantTestServer.cs` — **명세만 보고 바이트를 직접 다루는 가짜 서버.**
  클라이언트 코덱을 쓰지 않는 것이 핵심입니다(클라 코덱으로 읽고 쓰면 클라가 혼자 틀린 규격을
  써도 통과함). 누적 수신 → size만큼 모였는지 확인 → 프레임 분리까지 서버가 할 일을 그대로
  담았고, 응답을 헤더 중간에서 쪼개 보내는 모드가 있습니다. **백엔드가 그대로 따라 구현하면
  되는 참조 구현**이라 `PACKET_SPEC.md` §6.13에 명시했습니다.
- `Tests/Editor/LoginFlowTests.cs` — 실제 소켓으로: 연결 → LoginRequest → LoginResponse →
  내 PlayerId 저장 / 선으로 나간 바이트가 명세와 정확히 일치(`12 00 84 03 01 00 00 00 09 …`) /
  응답이 헤더 중간에서 잘려 와도 복원 / 엉뚱한 sequence 응답에 속지 않음 / 실패 코드 시
  로그인 안 됨 / 규격 위반 닉네임은 전송조차 안 됨 / 연결 끊기면 세션 초기화 /
  브로드캐스트(sequence 0) 수신 / 모르는 패킷 번호가 와도 세션 유지.

**테스트에서 비동기를 다루는 법(기록해 둘 것):** `await` 연속은 `Task.Run`으로 스레드풀에서
돌리고 메인 스레드는 `Pump()`를 계속 돌립니다. Unity의 SynchronizationContext는 에디터 루프에
연속을 올리므로 메인 스레드를 블로킹한 채 `Wait()`하면 교착됩니다. 실제 앱에서
`GameInstance.Update()`가 `Pump()`를 부르는 것과 같은 구조입니다.

**아직 안 한 것(의도적):** `LoginService`/`UserSessionManager`를 `AppServices`에 등록하지
않았습니다. 로그인 화면이 아직 없어서 지금 배선하면 쓰지도 않는 의존성만 늘어납니다 —
로그인 UI를 만들 때 함께 붙이는 것이 맞습니다.

**다음 작업:** ① 백엔드에 `PACKET_SPEC.md` §2(헤더 4→8)와 §6.13(참조 구현) 전달
② 로그인 화면 + `AppServices` 등록 ③ `LobbyService`/`WaitingRoomService`를 같은 패턴으로
(가짜 서버 재사용해 방 목록·생성·입장·준비·시작까지 관통) ④ 실제 C++ 서버와 대조.

Files changed (전부 `S15P21D204/`): `PACKET_SPEC.md` (§6.13 추가),
`Client/Assets/Game/Infrastructure/Network/NetworkClientFactory.cs` (new),
`Client/Assets/Game/Features/Authentication/Runtime/LoginService.cs` (new),
`Client/Assets/Game/Tests/Editor/SpecCompliantTestServer.cs` (new),
`Client/Assets/Game/Tests/Editor/LoginFlowTests.cs` (new),
`Client/Assets/Game/App/Runtime/Session/UserSessionManager.cs` (스텁 → 구현),
`Client/Assets/Game/App/Config/ProjectConfig.cs` (스텁 → 구현),
`Client/Assets/Game/App/Runtime/Bootstrap/AppCompositionRoot.cs` (팩토리 사용).

## Latest completed work (2026-08-31, part 20)

**패킷 명세서 v1 + golden byte 테스트 — 클라이언트가 Wire 계약의 원본을 확보했습니다.**

배경: 사용자가 클라이언트 네트워크 담당이 되었고, "클라가 먼저 구현하면 백엔드가 따라온다"는
합의가 있었습니다. 그래서 코드보다 **고정된 규격 문서와 검증 가능한 바이트**를 먼저 만드는
쪽을 택했습니다.

**발견한 문제 — 헤더가 4바이트 어긋나 있었습니다.**
- 클라이언트 구현: 8바이트 헤더(`size` u16 + `packetId` u16 + `sequence` u32), Little Endian
- 서버 실제 코드(`ServerCore/TCPPacketHeader.h`): **4바이트**, `sequence` 없음
- 커밋 시각을 보면 08-28 13:34에 클라가 서버의 8바이트 계약에 맞췄고, **5분 뒤 13:39**
  "Server: TCP UDP 헤더 분리"가 그 `PacketHeader.h`를 삭제하고 4바이트로 바꿨습니다.
  즉 현재 상태로는 한 바이트도 통하지 않습니다.
- 반면 **payload는 26개 패킷 전부 필드 순서·타입이 완전히 일치**합니다(서버 구조체와
  클라 코덱을 필드 단위로 대조). 서버는 헤더 struct만 8바이트로 되돌리고 각
  `static_assert` 값을 +4 하면 됩니다.

**새 문서 `S15P21D204/PACKET_SPEC.md` (v1).** Wire 계약의 유일한 원본으로 선언했습니다.
헤더 규격, sequence 규칙, 문자열·bool·enum 규칙, 오류 처리, **실패 응답 규칙**,
패킷 26종의 offset 단위 payload 표, 결과 코드 표, 서버에 요청할 변경(struct + static_assert
표), golden byte 12종, 미합의 항목, 새 패킷 추가 절차를 담았습니다.

**Golden byte는 실제 Unity 코덱을 실행해 생성했습니다.** 손으로 계산하지 않았고, 같은
코덱으로 디코딩해 왕복 일치까지 확인한 값입니다. 백엔드는 C++에서 같은 입력에 같은 바이트가
나오는지만 보면 됩니다. (예: `RoomListRequest` seq 1 → `08 00 EA 03 01 00 00 00`)

**새 테스트 `Client/Assets/Game/Tests/Editor/PacketGoldenTests.cs` — 23개 전부 통과.**
헤더 레이아웃·리틀엔디언·브로드캐스트 sequence 0 / golden 12종 / UTF-8 길이가 글자 수가
아님 / 빈 문자열 / 최대 바이트 초과 거부 / **1바이트씩 도착해도 복원** / **여러 패킷이 한 번에
도착해도 분리** / 잘못된 size 거부 / 미등록 패킷 번호가 연결을 끊지 않음 / 등록된 26개 패킷
전수 왕복. 이 프로젝트의 첫 자동 테스트입니다. asmdef가 Assembly-CSharp을 참조할 수 없어
`Tests/Editor`에 두어 Assembly-CSharp-Editor로 컴파일되게 했습니다.

**폐기 표시.** `Client/Docs/TCPNetworks/TCPNetworkStructure.md` §5(24바이트 LIRI/Big Endian)와
`Server/Server/Packets/CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md` §1에 폐기 배너를 달고
`PACKET_SPEC.md`를 가리키게 했습니다. 규격 문서가 3벌로 갈라져 있던 상태를 정리한 것입니다.

**서버 쪽 남은 일(백엔드 담당):** ① 헤더 4→8 되돌리기 ② `Server/Server/Packets/Common/
TCPPacketHeader.h`가 0바이트 빈 파일이라 include 충돌 위험 — 삭제 또는 정리
③ `ClientSession::OnRecv`가 아직 순수 에코라 `packetId` 분기·핸들러 필요.

**클라 쪽 다음 작업:** ① 헤더 합의 확인 ② 로그인 패킷 하나로 C++↔Unity 실제 송수신 관통
③ `LobbyService`/`WaitingRoomService` 기능 서비스 계층(UI가 패킷을 모르게) ④ `UI_Lobby`/
`UI_WaitingRoom`을 Window 계층으로 구현(설계는 `LOBBY_ROOM_UI_LAYER_REVIEW_2026-08-28.md`).

Files changed: `S15P21D204/PACKET_SPEC.md` (new),
`S15P21D204/Client/Assets/Game/Tests/Editor/PacketGoldenTests.cs` (new),
`S15P21D204/Client/Docs/TCPNetworks/TCPNetworkStructure.md` (폐기 배너),
`S15P21D204/Server/Server/Packets/CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md` (폐기 배너).
게임 런타임 코드는 한 줄도 바꾸지 않았습니다.

## Latest completed work (2026-08-31, part 19)

**P0-1: 드로잉을 벡터 스트로크 구조로 재작성 — `S15P21D204/Client`.**

기획서 대비 갭을 정리한 결과 가장 시급한 항목으로 이것을 골랐습니다. 완전판 §2.1은 저장
포맷을 "스트로크 리스트(벡터), 래스터 미저장"으로 못박고 **동기화 · Undo 필터링 ·
사보타주 판정 · 재접속 복구가 전부 이 구조에 의존**한다고 적었는데, Client의 실제 구현은
붓질 경로마다 구체 GameObject("PaintStamp")를 캔버스에 붙이는 방식이었습니다. 그 상태로는
멀티플레이(P0-2)를 시작할 수 없습니다 — 오브젝트 더미는 전송할 수도, 소유자별로 골라
지울 수도 없기 때문입니다.

**새 구조**
- `Features/Drawing/Runtime/PaintStroke.cs` — 붓질 한 번의 벡터 표현(소유자 · 사보타주
  여부 · 브러쉬 · 팔레트 인덱스 · 굵기 · 지우개 · 난수 시드 · UV 점 목록). 좌표는 캔버스
  UV라 해상도와 무관하고 그대로 네트워크 단위가 됩니다.
- `Runtime/StrokeRasterizer.cs` — 스트로크를 픽셀 버퍼에 그리는 순수 함수(캡슐 선분,
  스프레이 산포, 1픽셀 안티에일리어싱, 갱신 영역 반환). Unity 오브젝트를 만들지 않아
  나중에 서버·테스트에서도 같은 결과를 재현할 수 있습니다.
- `Runtime/PaintingSurface.cs` — 캔버스 한 장의 원본. 스트로크 리스트를 들고 있고,
  텍스처는 그것을 다시 그린 결과일 뿐입니다. `BeginStroke/AppendPoint/EndStroke`,
  `UndoLastStrokeBy(owner)`, `ApplyStrokes`(네트워크·재접속 진입점), `CaptureStrokes`,
  `CoverageRatio`. 캔버스 판 앞면에 자체 생성 쿼드를 붙여 텍스처를 올립니다 — 큐브 기본
  UV는 면마다 방향이 달라 좌우가 뒤집힐 수 있어 쓰지 않았습니다.
- `Config/DrawingConfig.cs` — 팔레트 색, 굵기 min/max/기본/휠 증가량, 지우개 배율,
  스프레이 3종 수치, 스테디 펜 추종 속도, 샘플링 간격, 텍스처 세로 해상도.
  BALANCE_TUNING.md 규칙대로 파생 수치(텍스처 가로 해상도)는 노출하지 않고 캔버스 실제
  비율에서 코드가 계산합니다.
- `Runtime/eBrushType.cs` — 일반 붓 / 스프레이 / 스테디 펜.

**완전판 §2.1 도구 사양 구현 상태** — 브러쉬 3종 ✅ / 스크롤 굵기 조절 + 스트로크 단위
고정 ✅(진행 중인 선은 시작 시점 굵기를 유지) / 고정 팔레트 ✅(컬러피커 없음) / 지우개 ✅ /
소유권 분리 Undo ✅(내 것만, 사보타주 제외) / 고정 크기·줌 없음 ✅ / 전체 삭제·채우기
미채용 ✅ / 이젤 진입 시 전용 모드 전환 ✅(`PaintingEasel`이 커서 락과 기본 공격을 억제,
아침 평가 화면이 쓰던 게이트 재사용).

조작: 좌클릭 그리기 / 1~8 색 / B 브러쉬 순환 / X 지우개 / 휠 굵기 / Ctrl+Z 되돌리기 /
E 종료. 도구 상태는 OnGUI 프로토타입 표시입니다 — 완전판 §1.3이 요구하는 "실제 물감
팔레트 형태" UI는 UI_DEVELOPMENT_RULES.md 절차로 만들 별도 슬라이스입니다.

**곁다리로 해결된 것 — part 18의 미해결 버그.** 아침 평가 썸네일에 붓질이 렌더되지 않던
문제는 그림 원본이 벡터가 되면서 사라졌습니다. `UI_MorningReview`가 전용 카메라 +
RenderTexture로 3D 그림을 찍던 경로를 걷어내고 캔버스 텍스처를 그대로 띄웁니다(조명·
후처리·컬링에 휘둘릴 여지가 없어짐). 세로로 긴 캔버스가 늘어나지 않도록
`AspectRatioFitter`를 붙입니다.

**함께 고친 것**
- `MatchDirector.ScorePainting` — PaintStamp 오브젝트 개수 세기가 불가능해져 칠한 픽셀
  비율(`CoverageRatio`) 기준으로 바꿨습니다. 만점 기준은 `DrawingConfig`가 들고 있습니다.
- `DrawingSliceBootstrap` — 라이벌 테스트 그림도 실제 플레이어와 같은 스트로크 API로
  그립니다(훔쳐서 아침 평가에 올려도 그대로 보임). 이젤 소유주 라벨을 스테이션별로
  실제 참가자에 맞춰, 남의 이젤에 그리면 사보타주 붓질로 기록되게 했습니다.
- `InGameEntryPoint` — `DrawingConfig` 직렬화 필드 + 미연결 시 기본값 인스턴스 폴백
  (MapLayoutConfig와 같은 패턴).
- **기존 프리팹 버그 발견:** `PF_PaintingStation`에는 같은 오브젝트에 `CanvasPainter`가
  **두 개** 붙어 있습니다. 스탬프 시절엔 같은 자리에 두 번 찍혀 티가 안 났지만, 스트로크
  구조에서는 클릭 한 번이 두 스트로크로 쪼개져 Undo/소유권이 어긋납니다. 코드에서
  첫 번째만 남기고 나머지를 스스로 끄도록 방어했습니다 — **프리팹 자체의 중복 컴포넌트
  제거는 에디터에서 해야 합니다.**

**검증 — Unity 에디터에서 실제로 확인했습니다(MCP 재연결 후).**
- 컴파일: `dotnet build Assembly-CSharp.csproj` 오류 0개 + 에디터 재컴파일 후 콘솔 클린.
- 캔버스 텍스처 렌더: "L"자 + 스프레이 + 사보타주 선을 그려 텍스처를 PNG로 저장해 확인.
  브러쉬 3종, 팔레트 색, 안티에일리어싱, 스프레이 산포 전부 의도대로 나옵니다.
- **좌우 방향**: 같은 캔버스를 월드에서 정면으로 렌더한 그림과 텍스처가 픽셀 배치까지
  일치 — 반전 없음. UV 매핑 검증도 수치로 확인(정면 기준 플레이어 오른쪽 0.2m →
  uv.x 0.74, 위 0.3m → uv.y 0.78).
- **Undo 소유권 분리**: Player의 Undo가 목록 맨 뒤의 Painter2 사보타주 스트로크를
  건너뛰고 자기 마지막 붓질을 지웠고, Painter2 본인의 Undo는 사보타주라 거부(false).
  완전판 §2.1 그대로입니다.
- **지우개**: coverage 0.0498 → 0.0288로 실제로 지워짐.
- **실제 입력 경로**: 카메라를 캔버스 정면에 두고 마우스 상태를 주입해
  `TryGetCursorUv`(실제 카메라 레이 + 실제 마우스 좌표) → `BeginStroke` →
  `HandlePaintInput` 드래그 12회 → 릴리스로 스트로크 확정(13점, 소유자 Player,
  굵기 0.030)까지 확인. 화면 드래그 방향과 캔버스에 남은 선 방향이 일치합니다.
- **아침 평가 화면**: 그림이 정상으로 렌더됩니다 — **part 18의 미해결 버그(썸네일에
  붓질이 안 보임)가 해소**되었습니다. 종횡비도 0.773로 왜곡 없음.
- **3라운드 루프**: 라운드 1 정산(라이벌 24점 = 자동채점 6점 × 4인, 백지인 내 그림 0점),
  라운드 2에서 그림 재생성, 내가 그린 스트로크가 그 라운드 그림으로 이어짐,
  라운드 3까지 진행 확인. 콘솔 클린.

**검증하지 못한 것 딱 하나:** `HandlePaintInput`의 `wasPressedThisFrame` "누름 엣지"
한 줄. 툴 호출 사이에 프레임이 수천 개 지나가 엣지가 발생한 프레임을 잡을 수 없었습니다
(에디터 일시정지 + Step도 포커스 문제로 프레임이 진행되지 않음). 그 아래 경로는 전부
실제 함수로 검증했으므로, 사람이 마우스로 한 번만 그어 보면 끝나는 확인입니다.

**검증 중 발견해 고친 것**
1. **teardown 중 그림 생성 버그(기존 코드).** 그리는 도중 플레이 모드를 끄면
   `PaintingEasel.OnDisable → StopPainting → FinishPainting`이 씬이 닫히는 중에 새
   GameObject를 만들어 Unity가 "Some objects were not cleaned up when closing the scene
   (Painting (Player))" 에러를 냈습니다. `StopPainting(bool producePainting)`으로 나눠
   E 종료·페이즈 종료에서만 그림이 나오고 비활성화 경로에서는 상태만 정리하게 고쳤습니다.
   재현 조건으로 다시 테스트해 에러가 사라진 것과 잔여 오브젝트 0개를 확인했습니다.
2. `PF_PaintingStation`의 **중복 `CanvasPainter` 컴포넌트를 실제로 제거**했습니다(2 → 1).
3. `DrawingConfig.asset`을 만들어 `InGameScene`의 `InGameEntryPoint`에 연결하고 저장했습니다
   (팔레트 8색 / 텍스처 세로 512 / 캔버스 396×512).
4. `UI_MorningReview.prefab`의 `PaintingImage`가 360×360이라 제목·버튼과 겹쳤습니다.
   실제 그림 비율이 보이게 되면서 드러난 문제라 224×290 / y=92로 조정했습니다.

Files changed (전부 `S15P21D204/Client/`):
`Assets/Game/Features/Drawing/Config/DrawingConfig.cs` (new),
`Assets/Game/Features/Drawing/Config/DrawingConfig.asset` (new),
`Assets/Game/Features/Drawing/Runtime/PaintStroke.cs` (new),
`Assets/Game/Features/Drawing/Runtime/StrokeRasterizer.cs` (new),
`Assets/Game/Features/Drawing/Runtime/PaintingSurface.cs` (new),
`Assets/Game/Features/Drawing/Runtime/eBrushType.cs` (new),
`Assets/Game/Features/Drawing/Runtime/CanvasPainter.cs` (재작성),
`Assets/Game/Features/Drawing/Runtime/PaintingEasel.cs`,
`Assets/Game/Features/Drawing/Runtime/DrawingSliceBootstrap.cs`,
`Assets/Game/Features/Match/Runtime/MatchDirector.cs`,
`Assets/Game/UI/Derived/UI_MorningReview.cs`,
`Assets/Game/App/Runtime/EntryPoints/InGameEntryPoint.cs`,
`Assets/Game/Features/Drawing/Prefabs/PF_PaintingStation.prefab` (중복 컴포넌트 제거),
`Assets/Game/UI/Prefabs/UI_MorningReview.prefab` (그림 영역 크기),
`Assets/Game/App/Scenes/InGameScene.unity` (DrawingConfig 연결).

## Latest completed work (2026-08-27, part 18)

**밀레스톤 4(아침 상호 평가 UI) + 기획서 대조 감사 + 시점 전환 키 통일 — `S15P21D204/Client`.**

**아침 상호 평가 UI.** 새 `UI/Derived/UI_MorningReview.cs`(UIWindow)와
`UI/Prefabs/UI_MorningReview.prefab`. 그 라운드 그림을 한 점씩 **익명으로** 보여주고
0~10점 슬라이더 + 한줄평을 받습니다. 원작자는 이 화면이 `PaintingReview.ArtistLabel`을
읽지 않는 것으로 비공개를 보장합니다. 그림은 전용 카메라로 RenderTexture에 찍어 보여주고
far 클립을 캔버스 바로 뒤에서 잘라 배경을 배제합니다. `MatchDirector`를 3단계로 재구성:
밤 종료 `LockOwnership()` → 아침 평가 입력 → 아침 종료 `CommitRound()`. 새
`PaintingReview.cs`. `PlayerCameraController.SuppressCursorLock` 정적 게이트 신설 —
없으면 좌클릭이 커서를 다시 잠가 UI 버튼을 못 누릅니다.

**기획서 대조에서 스펙 위반 3건 발견·수정** (전부 완전판 원문 대조):
1. §7.1-(2) "바닥에 떨어진 그림은 마지막으로 있던 집의 주인에게" — 들고 도망치다 떨군
   그림이 **아무에게도 귀속되지 않고 있었음**. `Painting.LastHouse` 추가해 수정.
2. §6 "백지 캔버스도 평가 리스트에 포함" — 이젤을 한 번도 안 건드리면 그림 객체 자체가
   생기지 않아 **평가 대상에서 통째로 빠졌음**. 낮 종료 시 백지 캔버스를 그림으로 생성
   (`PaintingEasel.ProducePainting`).
3. §2.2.1-B + §7.3 "그림 소지 시 이동속도 10% 감소" — Client `CharacterMotor`에 **아예
   없었음**(원본 프로토타입엔 있었으나 포팅 누락). `PlayerMovementConfig`에
   `PaintingCarrySpeedMultiplier = 0.9` 추가해 적용. **`CURRENT_STATE.md`는 이 기능이
   구현됐다고 적혀 있었음 — 문서가 사실과 달랐던 사례.**

미구현으로 남은 스펙: §2.1 "낮 종료 시 **플레이어도** 집으로 이동"(그림만 이동함).

**시점 전환 키를 V 단일 토글로 통일.** Client는 F1(1인칭)/F2(3인칭) 분리 방식이었는데
`CONTROLS_AND_VALIDATION.md`는 원래부터 "V or C"로 적혀 있었습니다 — 문서 쪽이 맞고
Client가 드리프트해 있던 것. `PlayerCameraController._viewToggleKey`(기본 `Key.V`,
인스펙터 노출)로 바꾸고 문서를 "V (single toggle key)"로 정정했습니다.

**검증(3라운드 완주, 콘솔 클린):** 백지 플레이어도 평가 대상 4명 전원 확보 / 들판에
떨군 그림이 마지막 집 주인에게 귀속 / 훔친 그림 13점 전액 도둑 귀속·원작자 0점 /
4명 점수 합산 산식 전부 일치(8+0×3, 2+1×3, 6+1×3, 10+1×3) / 라운드 경계 그림 폐기 후
재생성 / 3라운드 후 매치 종료·우승자 확정·UI 닫힘·커서 억제 해제 / 실제 V 키 이벤트로
1인칭↔3인칭 전환 확인.

**미해결:** 평가 화면 썸네일에 붓질(PaintStamp)이 렌더되지 않습니다. 캔버스는 나오고,
같은 오브젝트가 월드에서는 정상 렌더되며, RT도 매 프레임 갱신되는 것까지 확인했지만
캔버스 앞 0.06 지점의 0.4 크기 큐브조차 미리보기에 안 잡힙니다. Frame Debugger로
직접 봐야 할 단계입니다.

**임의로 정한 값(기획서가 미결로 둔 부분, 확정 필요):** 그림 1점 점수 = 4명 점수의 합 /
미평가 그림 디폴트 = 자동 채점값(§7.1-8이 "의논 필요"로 둠) / 동점 시 도둑질 횟수는
많을수록 상위(§7.2가 방향 미명시).

Files changed (전부 `S15P21D204/Client/`): `Assets/Game/UI/Derived/UI_MorningReview.cs` (new),
`Assets/Game/UI/Prefabs/UI_MorningReview.prefab` (new),
`Assets/Game/Features/Match/Runtime/PaintingReview.cs` (new),
`Assets/Game/Features/Match/Runtime/MatchDirector.cs`,
`Assets/Game/Features/Drawing/Runtime/PhaseController.cs`,
`Assets/Game/Features/Drawing/Runtime/Painting.cs`,
`Assets/Game/Features/Drawing/Runtime/PaintingEasel.cs`,
`Assets/Game/Features/Drawing/Runtime/DrawingSliceBootstrap.cs`,
`Assets/Game/Features/Player/Runtime/PlayerCameraController.cs`,
`Assets/Game/Features/Player/Runtime/CharacterMotor.cs`,
`Assets/Game/Features/Player/Config/PlayerMovementConfig.cs`,
`Assets/Game/Core/IDs/ePrefabId.cs`, `PrefabCatalog.asset`,
`Client/Docs/Project/Technical/CONTROLS_AND_VALIDATION.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## Latest completed work (2026-08-27, part 17)

**매치 골격(점수·라운드 종료·승패)을 만들었습니다 — `S15P21D204/Client`.** 그전까지
`PhaseController`는 낮→밤→아침을 무한 반복만 하고 점수도, 라운드 한계도, 승패도
없었습니다. 사용자가 "게임의 기본 틀"을 잡자고 해서, 밀레스톤 4(아침 상호 평가 UI)보다
매치 뼈대를 먼저 세우는 쪽을 선택했습니다(선택지 3개를 제시해 확인받음).

새 파일 `Assets/Game/Features/Match/Runtime/MatchParticipant.cs`(참가자 1명의 정체성 +
누적/라운드별 점수 + 도둑질 횟수)와 `MatchDirector.cs`(참가자 4명 명단, 라운드 정산,
순위/우승자 판정). `MatchDirector`는 `PhaseController`가 소유하는 평범한 C# 객체입니다 —
static으로 두면 플레이 모드를 다시 시작해도 점수가 남기 때문입니다.

완전판 §3 소유권 규칙을 그대로 구현: 점수는 "누가 그렸는가"가 아니라 **"밤이 끝난 시점에
그림이 누구 집에 있었는가"**로 귀속되고, 도둑맞은 그림은 100% 도둑이 가져갑니다. 어느
집에도 없는 그림은 §7.2 판정대로 아무도 못 가져갑니다. 아침이 끝나면 그 라운드 그림은
전부 폐기되고(§3), 3라운드가 끝나면 매치가 종료되며 타이머와 페이즈 전환이 멈춥니다.
동점 타이브레이크는 §7.2가 MVP 대체안으로 제시한 순서(마지막 라운드 점수 → 도둑질
횟수)를 씁니다 — 본래의 데스매치는 밀레스톤 6.

**집 4채에 실제 소유주가 생겼습니다.** 이전엔 플레이어 집만 `"Player"`이고 나머지 3채는
`""`(주인 없음)이었는데, 점수 귀속이 집 주인 기준이라 주인 없는 집에 있던 그림은
아무에게도 정산되지 않아 매치가 성립하지 않았습니다. 이제 4채가 참가자 명단(나 / 화가
2~4)에 1:1로 배정되고, 깃발 색으로 내 집(초록)과 라이벌 집(파랑)을 계속 구분합니다.

**테스트 픽스처:** 라이벌 3명은 아직 아무도 조작하지 않아 그림을 그리지 않는데, 그림은
아침마다 폐기되므로 2라운드부터 훔칠 대상이 사라집니다. `DrawingSliceBootstrap.
EnsureRivalPaintings()`를 낮이 끝날 때마다 호출해 빈 집을 채웁니다 — 멀티플레이가 붙으면
통째로 사라질 코드입니다.

**임시 자동 채점:** 실제 상호 평가 UI(밀레스톤 4)가 없으므로 캔버스의 물감 자국
(`PaintStamp`) 수를 0~10점으로 환산합니다(40자국 = 만점). 플레이할수록 점수가 오르는
방향이라 루프를 끝까지 돌려볼 수 있고, 빈 캔버스가 0점인 것은 의도된 동작입니다.

**버그 1건 발견·수정:** `House.ReceivePainting`이 이미 kinematic인(다른 집에 전시 중이던)
그림을 받을 때 속도를 대입해 Unity 경고를 찍고 있었습니다 — 이 코드베이스에 이미
확립된 가드(`if (!rb.isKinematic)`)로 수정. 도둑질 경로에서 실제로 재현되던 경고입니다.

**테스트 방법론 — 이 세션 내내 발목 잡던 문제의 해법을 찾았습니다.** 에디터가 OS 포커스를
잃으면 게임 루프가 멈춰(`Time.frameCount`가 2에서 고정, 실시간만 흐름) `Destroy()`가
프레임 끝 처리라 영원히 완료되지 않습니다. 처음엔 "그림이 폐기 안 되는 버그"로 보였지만
코드 문제가 아니었습니다. 플레이 모드 진입 직후 **`Application.runInBackground = true`**를
한 줄 실행하면 포커스 없이도 프레임이 정상 진행됩니다(frame 2 → 599 확인).

**Live 검증(실제 프레임이 도는 상태에서 3라운드 완주):** 초기 상태(참가자 4명/집 소유권/
라이벌 그림 3점) → R1 밤 도둑질(화가2의 40스탬프 그림을 내 집으로) → R1 정산에서 10점이
100% 나에게 귀속되고 원작자는 0점, 도둑질 1회 기록 → R1 아침 종료 시 그림 3점 전부 폐기
확인(0개) → R2 낮 종료 시 라이벌 그림 3점 재생성 확인 → R2 정산(도둑질 없음, 각자 1점) →
R3까지 진행 후 매치 종료, 우승자 판정, 타이머 정지, 종료 후 `AdvancePhase()` 재호출이
무시되는 것까지 확인. 아침 정산 HUD와 최종 결과 화면 스크린샷으로 확인. 콘솔 클린.

**아직 아닌 것:** HUD는 여전히 `OnGUI` 프로토타입 UI입니다(AGENTS.md 기준 최종 UI 아님).
실제 상호 평가 입력(0~10점 + 한줄평)은 밀레스톤 4에서 `UI_DEVELOPMENT_RULES.md` 절차대로
다시 만들어야 합니다. 화가 3/4가 동점·동일 타이브레이크 값으로 끝나는 경우는 현재
명단 순서로 갈립니다(본래 해법인 데스매치는 밀레스톤 6).

Files changed (전부 `S15P21D204/Client/` 기준):
`Assets/Game/Features/Match/Runtime/MatchParticipant.cs` (new),
`Assets/Game/Features/Match/Runtime/MatchDirector.cs` (new),
`Assets/Game/Features/Drawing/Runtime/PhaseController.cs`,
`Assets/Game/Features/Drawing/Runtime/DrawingSliceBootstrap.cs`,
`Assets/Game/Features/Drawing/Runtime/House.cs`,
`Assets/Game/Features/Drawing/Runtime/Painting.cs`,
`Client/Docs/Project/Design/GAMEPLAY_SPEC.md`, `Client/Docs/Project/Dev/HANDOFF.md`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 16)

**SSketch build order milestone 3 done: theft, alarm, and thief detection.** Before
building, resolved with the user the two judgment calls 완전판 §7.1 itself leaves open:
report condition is stun *or* knockback (not stun-only — otherwise rank-inverted item
odds hand weak players an uncatchable theft), and a disrupted carrier always drops the
painting. Also added test-fixture paintings in the 3 unowned houses since there's still
no second player to steal from.

`DummyInteraction`'s F-grab now requires a 1s hold on a non-owned painting (break-in
alarm on completion) instead of a tap; carrying any painting slows movement and blocks
weapon use; getting stunned/knocked-back while carrying always drops it, and raises a
"Caught!" alarm if it had been held cumulatively 2+ seconds. New `AlarmToast.cs` for both
notifications, new `KeyArtVillageStagingBuilder.PlaceTestPaintings` for the test fixtures.

Found and fixed two real bugs during verification: `House.ReceivePainting` crashed when
called on a `House` added via an Edit-mode editor script (same Edit-mode-`Awake`-doesn't-
run quirk as milestone 1, now with a concrete failure — fixed with a re-entrant
`EnsureInitialized()`, careful to guard on real persistent state so it survives
recompiles); and `BazookaWeapon.PickUp` was missing a kinematic-velocity guard the other
two pickup scripts already had (caught via a live console warning). Also found a new
testing-methodology limit: sustained key **holds** (not taps) can't be simulated via MCP
across separate tool calls — worked around by driving the real private hold-timer method
directly via reflection in a tight loop, which reproduced the exact 1s threshold and
confirmed the grab+alarm fire correctly.

Live-verified the full steal→disrupt→caught cycle twice in Play Mode, second run with a
completely clean console.

Files changed: `Assets/Scripts/DummyInteraction.cs`, `Assets/Scripts/Environment/Painting.cs`,
`Assets/Scripts/Environment/House.cs`, `Assets/Scripts/Environment/AlarmToast.cs` (new),
`Assets/Scripts/PlayerController.cs`, `Assets/Scripts/BazookaWeapon.cs`,
`Assets/Scripts/Combat/HitscanGun.cs`, `Assets/Scripts/PickupStunWeapon.cs`,
`Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`, `Client/Docs/Project/Design/GAMEPLAY_SPEC.md`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

**Next up (per GAMEPLAY_SPEC.md build order)**: milestone 4, morning peer review UI and
scoring.

## Latest completed work (2026-08-26, part 15)

**SSketch build order milestone 2 done: a real timed day/night/morning phase cycle.**
User said "진행" to continue straight into it after milestone 1.

New `PhaseController.cs` (self-initializing singleton, same pattern as
`InteractionPromptManager`) cycles Day → Night → Morning → Day on 완전판 §7.3's own
ratio×base formula (2:3:1, 60s base — still the design doc's placeholders).
`PaintingEasel.CanInteract` now requires Day phase. Implemented 완전판's actual
automatic day-end rule (not just milestone 1's manual-carry interim): ending Day
force-finishes any open painting and teleports every painting straight to its owner's
house. `DayNightController` is now driven by `PhaseController` instead of toggled
directly; `DayNightButton` became a manual "skip to next phase" override on top of the
real timer. A persistent top-centre HUD shows round/phase/countdown.

Live-verified the actual transition logic (not just timer math) in Play Mode: an
open painting session force-finished and was teleported home the instant Day ended,
phase/lighting/gating all flipped correctly across two more advances (round incremented
on the Morning→Day wrap), and the manual skip button works. Console clean.

Files changed: `Assets/Scripts/Environment/PhaseController.cs` (new),
`Assets/Scripts/Environment/PaintingEasel.cs`, `Assets/Scripts/Environment/House.cs`,
`Assets/Scripts/Environment/DayNightController.cs`, `Assets/Scripts/Environment/DayNightButton.cs`,
`Client/Docs/Project/Design/GAMEPLAY_SPEC.md`, `Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

**Next up (per GAMEPLAY_SPEC.md build order)**: milestone 3, theft/alarm/thief detection.

## Latest completed work (2026-08-26, part 14)

**SSketch build order milestone 1 done: paintings are real carryable objects, houses
deliver and display them.** User asked to work through `GAMEPLAY_SPEC.md`'s roadmap in
order, visible stuff first, strictly per the design doc.

Renamed `PhysicsDummy` → `Carryable` (kept its GUID via a paired `mv`) and generalized
`DummyInteraction` to grab/carry/throw *any* `Carryable`, not just wandering dummies —
this is also what the future theft interaction will reuse, not a new carry system. New
`Painting.cs`: finishing a canvas (`PaintingEasel.StopPainting`) now detaches it into a
standalone carryable object and rebuilds a fresh blank canvas on the easel (interim
trigger — the real "day ends" rule needs milestone 2's phase timer, not built yet). New
`House.cs`: attached to all 4 cottages by a new `KeyArtVillageStagingBuilder.AssignHouses`
step; whichever aligns with the player's owned painting station is the player's house; a
dedicated trigger zone (never the cottage's existing wall collider — that would've made
the walls non-solid) delivers a dropped painting to a display slot.

Live-verified the full paint → carry → deliver loop in Play Mode and found two real bugs
doing it: a delivered painting wasn't kinematic, so gravity pulled it back off its slot
the next physics step; re-grabbing it then warned about setting velocity on an
already-kinematic body. Both fixed; final run was a clean, warning-free console. Also
caught and corrected a doc mistake from part 13's own rewrite (claimed the cottages had
working doors — they don't; `HouseDoor` was never actually wired to them).

One real Unity quirk worth knowing for next session: `AddComponent<House>()` from an
Edit-mode editor script does **not** run that component's `Awake()` — confirmed with a
throwaway test object. It runs fine the instant Play Mode starts. Not a bug, just don't
expect to see a component's Awake side effects by inspecting the scene in Edit mode right
after adding it.

Files changed: `Assets/Scripts/Carryable.cs` (renamed), `Assets/Scripts/DummyInteraction.cs`,
`Assets/Scripts/Environment/Painting.cs` (new), `Assets/Scripts/Environment/House.cs` (new),
`Assets/Scripts/Environment/CanvasPainter.cs`, `Assets/Scripts/Environment/PaintingEasel.cs`,
`Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`, `Client/Docs/Project/Design/GAMEPLAY_SPEC.md`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

**Next up (per GAMEPLAY_SPEC.md build order)**: milestone 2, a real timed day/night/
morning phase controller replacing `DayNightController`'s manual toggle.

## Latest completed work (2026-08-26, part 13)

**Read the complete SSketch design document (완전판) and set a recommended build order.**
User moved it into `Client/Docs/Project/Design/` and asked to read it and decide direction.
Rewrote `GAMEPLAY_SPEC.md` against it (full day/night/morning mechanics, item table,
penalty table) and added a new "Recommended build order" section — the decision itself.

**The call**: build the full day→night→morning loop single-player first against the
existing sandbox, before touching multiplayer netcode — an unproven loop isn't worth
networking yet, and nothing in the design is testable without it regardless of network
layer. Order: (1) paintings as real carryable/ownable objects + houses (reuse
`DummyInteraction`'s carry pattern, the existing `HouseDoor` cottages); (2) a real timed
phase controller (replaces `DayNightController`'s manual toggle); (3) theft/alarm/thief
detection; (4) morning scoring/review UI; (5) item drafting + night anonymity (existing
weapons map onto most of the item roster already); (6) caught-thief penalties/QTE/
deathmatch, deliberately last per the source doc's own MVP-risk flags; (7) multiplayer,
once the rest is proven fun. Full reasoning and the exact reuse mapping for each existing
system is in `GAMEPLAY_SPEC.md`.

Also refreshed `PROJECT_OVERVIEW.md`/`README.md` source links and trimmed
`PROJECT_OVERVIEW.md`'s now-mostly-resolved "Immediate product questions", and pointed
`CURRENT_STATE.md`'s "Next recommended milestone" at the new roadmap (its old version was
partly stale — three of five items were already done).

Files changed: `Client/Docs/Project/Design/GAMEPLAY_SPEC.md`, `Client/Docs/Project/PROJECT_OVERVIEW.md`,
`Client/Docs/Project/README.md`, `Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 12)

**Picking up a new weapon now swaps out whatever's already held, instead of doing
nothing.** User asked directly. New `Assets/Scripts/HeldItemUtility.cs`: an `IHeldItem`
interface (`Drop()`) implemented by `BazookaWeapon`/`HitscanGun`/`PickupStunWeapon` (their
`Drop()` methods made `public`), plus `HeldItemUtility.DropCurrentlyHeld(player)` which
drops whatever occupies either weapon socket. Each pickup method now calls this instead
of the old "already holding something, do nothing" guard.

Live-verified via the real pickup methods: chained bazooka → rifle → taser → club,
confirming each swap correctly dropped the previous item and equipped the new one —
covering main-to-main, main-to-melee, and melee-to-melee socket combinations. Console
clean.

Files changed: `Assets/Scripts/HeldItemUtility.cs` (new), `Assets/Scripts/BazookaWeapon.cs`,
`Assets/Scripts/Combat/HitscanGun.cs`, `Assets/Scripts/PickupStunWeapon.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 11)

**Unified all "E : do X" interaction prompts through one manager — names the item, and
shows only the closest one when ranges overlap.** User asked for both directly. New
`InteractionPromptManager` (self-initializing singleton) is now called by every
proximity-prompt script (`BazookaWeapon`, `HitscanGun`, `PickupStunWeapon`,
`PaintingEasel`, `DayNightButton`, `NukeButton`, `HouseDoor`, `DummyInteraction`) once per
frame via `Offer(label, distance, color?)`; only the closest offer draws. Active-state
control bars (held weapon controls, painting controls, held-dummy controls) are untouched
— those aren't proximity-triggered so were never part of the overlap problem.
`DummyInteraction`'s prompt didn't name the dummy before; now it does.

Live-verified with real, measured overlapping ranges in Play Mode (not a contrived test):
confirmed the correct closest interactable won across three different real overlaps —
two painting stations, a nearby weapon, and `TrainingDummy` all correctly took the prompt
depending on which was actually nearest. Console clean.

Files changed: `Assets/Scripts/InteractionPromptManager.cs` (new),
`Assets/Scripts/BazookaWeapon.cs`, `Assets/Scripts/Combat/HitscanGun.cs`,
`Assets/Scripts/PickupStunWeapon.cs`, `Assets/Scripts/Environment/PaintingEasel.cs`,
`Assets/Scripts/Environment/DayNightButton.cs`, `Assets/Scripts/Combat/NukeButton.cs`,
`Assets/Scripts/Environment/HouseDoor.cs`, `Assets/Scripts/DummyInteraction.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 10)

**Third person now aims and looks via continuous mouse movement, like first person.**
User asked directly whether this was hard; flagged that it reverses the 2026-08-25
decision to keep the camera orbit decoupled from mouse unless middle-mouse is held, and
proceeded on confirmation.

`CameraPerspectiveController`: third person's mouse-delta handling is no longer gated
behind holding the middle mouse button — it now updates every frame, the same as first
person. The cursor is locked and hidden continuously in both view modes now (was only
locked in first person, or while middle-mouse was held in third). `WeaponAiming` dropped
its `firstPerson` parameter entirely — both modes aim through screen centre now, so
`BazookaWeapon`'s old cursor-position crosshair drawing was removed (the centred "+"
reticle in `CameraPerspectiveController` covers both modes). Part 8's third-person
parallax fallback (`ResolveLaunchDirection`) is untouched — unrelated to this change.

Live-verified: cursor locks immediately at Play Mode start in third person (no button
needed), `GetAimScreenPoint()` returns exact screen centre, and a live-fired shot landed
at 0.00° from the camera's forward direction. One caveat worth knowing for next session:
an early measurement showed a spurious ~22° mismatch that turned out to be `Screen.width`/
`height` changing between two separate MCP calls (the Editor's Game view was being
resized live) — not a real bug; re-measuring atomically within one call resolved it. The
actual continuous mouse-look motion itself couldn't be puppeted through MCP (delta-style
input doesn't survive being queued from outside the player loop), so someone should give
it a hands-on check next session, though the code now exactly mirrors the already-working
first-person path.

Files changed: `Assets/Scripts/CameraPerspectiveController.cs`,
`Assets/Scripts/Combat/WeaponAiming.cs`, `Assets/Scripts/BazookaWeapon.cs`,
`Assets/Scripts/Combat/HitscanGun.cs`, `Assets/Scripts/Environment/CanvasPainter.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`,
`Client/Docs/Project/Technical/GAMEPLAY_SYSTEMS.md`, `Client/Docs/Project/Technical/CONTROLS_AND_VALIDATION.md`.

## Latest completed work (2026-08-26, part 9)

**Fixed first-person shots going wildly (consistently one direction) while backpedaling —
a different bug from part 8's third-person parallax fix.** User: "뒤로 달리면서 1인칭 상태에서
발사하면 전혀 엉뚱하게 왼쪽으로만 가는데 원인이 뭘까." Root cause: `PlayerController` rotated the
player **body** to face movement direction unconditionally in every view mode. In first
person the camera yaws independently from mouse look only (`CameraPerspectiveController`),
but the held weapon's muzzle is parented to the body — so backpedaling (S while looking
forward) spun the body, and with it the muzzle, up to 180° away from the camera's actual
view. Quantified live at realistic close range (4m): up to 24° off, consistently on one
side for the whole slerp transition (explains "always left" — an earlier long-range-only
test undersold this at ~2°, close range is what actually surfaces it).

Fixed: while `IsFirstPerson`, `PlayerController.FixedUpdate` now locks the body's yaw
directly to the camera's yaw every physics step (moving or not) instead of turning toward
`moveDir`. Third person is untouched — still turns to face movement direction as before.

Verified with real elapsed gameplay time (queued a real held-S key event, let ~1 real
second/~19m of backward running pass): first-person body yaw stayed exactly at the
camera's yaw the whole time (was drifting to ~180° before), and a shot fired afterward
landed within 0.9° of the crosshair. Re-confirmed third person's own turning is unaffected
by the same test. Console clean.

Files changed: `Assets/Scripts/PlayerController.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 8)

**Root-caused and fixed third-person weapons frequently not firing at the crosshair.**
User asked why: "3인칭으로 바꿨을때 조준점으로 미사일이 안나가는 현상이 자주 발생하는데, 원인이 뭐야?"
Quantified live in Play Mode (not guessed): the third-person camera sits ~14m from the
weapon muzzle (`thirdPersonOffset` (0,7,-12)), so the existing muzzle→aimpoint convergence
logic produced a launch direction up to **175.6° off** the camera's actual view direction
for aim points within ~10m, dropping to 30.1° at 15m and under 7° by 20m+ — i.e. broken
specifically in the range most fights in this arena actually happen at. First person is
unaffected (camera ≈ muzzle position there).

Fixed in `WeaponAiming.cs`: added `ResolveLaunchDirection`, which falls back to firing
parallel to the camera's aim ray whenever the naive converging direction would deviate
more than 35° from it. Applied to both `BazookaWeapon` and `HitscanGun` (rifle has the
same bug, even though the user only mentioned the bazooka). Verified with the identical
before/after measurement: 5m/10m now 0.0° off, 15m+ unchanged (still converges normally).

Files changed: `Assets/Scripts/Combat/WeaponAiming.cs`, `Assets/Scripts/BazookaWeapon.cs`,
`Assets/Scripts/Combat/HitscanGun.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 7)

**Root-caused and fixed the recurring auto-stage corruption bug instead of working around
it a third time.** User: "혹시 왜 그림 그리는 화판 4개는 어디로 사라졌어?" — all four painting
stations were sitting stacked at the exact origin, named `PainterEasel` again (same
symptom as part 5, third time same day). Fixed it live immediately as before, but this
time went after the cause: `PlaceFourPaintingStations`'s per-instance
rename/reposition/rotate never took effect for *any* of the 4 loop iterations when
`Stage()` ran inline inside `[DidReloadScripts]` — consistent with a prefab-instance
resync clobbering the overrides, since `BuildEaselPrefab()` re-saves the same prefab
asset on every call and then immediately instantiates from it in the same callback.

**Fix**: `AutoStageOnScriptReload` now only does
`EditorApplication.delayCall += RunDeferredAutoStage` — the actual `Stage()` + save moved
into `RunDeferredAutoStage`, deferred to the next editor tick instead of running inline
during the reload callback.

**Verified this is a real fix, not another papering-over**: forced a recompile and waited,
without calling `Stage()` by hand — the scene rebuilt itself correctly on its own this
time (all 4 stations right name/position/facing/ownership, no stray placeholder art,
scene auto-saved). If this exact corruption ever shows up again even with the delay, next
step is caching/reusing the prefab asset instead of rebuilding it on every call — noted in
`CURRENT_STATE.md`.

Files changed: `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 6)

**Day/night button now actually changes the environment.** User found the button (asked
where it was — `Environment/DayNightButton`, radius 8 @ 225°) and then reported it wasn't
visually doing anything. Correct: `DayNightController` was deliberately state-only until
now. User chose a smooth multi-second transition over an instant snap.

`DayNightController.cs` now lerps the skybox (`_SkyTint`/`_GroundColor`/`_Exposure`/
`_AtmosphereThickness`, applied to a runtime clone so the shared `.mat` asset is never
touched) and the directional sun light's color/intensity over `transitionDuration` (3s
default) whenever `Toggle()` fires. Day-side values match what's already authored in the
scene/asset exactly, so there's no snap the first time this runs.

**Live-verified in real gameplay time**, not just a single manual call: toggled to night,
let real wall-clock seconds pass (Unity's player loop keeps running between separate MCP
tool calls even though a single `execute_code` call blocks it — see the `unity-mcp-broken`
memory's `execute_code` note), and confirmed the skybox had actually reached the night
target through the genuine `Update()` loop; same back to day. Console stayed clean
throughout. Not yet seen with human eyes.

Files changed: `Assets/Scripts/Environment/DayNightController.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 5)

**Removed a leftover placeholder painting that was blocking the real canvas — reported
directly by the user testing live in their own Play Mode session.** Root cause: a
decorative pre-painted sky/hill/sun (`BuildPainting`, called from `BuildEaselPrefab` in
`KeyArtVillageStagingBuilder.cs`) sat physically in front of the actual paintable `Canvas`
box (local z=0.045 vs. the canvas's 0.03) — a leftover from the 2026-08-24 key-art mockup
pass, before `CanvasPainter` made this a real drawing surface on 2026-08-25. Removed the
call and the now-dead `BuildPainting` method; canvases now start blank.

**Notable process point**: mid-fix, this session found the user's own Editor was in Play
Mode (not something started here) — since scene edits during Play Mode don't survive
exiting it, this session paused, explained the situation, and asked before doing anything
that would affect the user's active session rather than just stopping Play Mode
unilaterally. User confirmed ("계속 진행"); by the time this session issued a stop, the
user had already exited on their own and the fix was already saved cleanly. Re-verified
live afterward on all four stations — placeholder gone, drag-stroke drawing still works,
no console errors.

Files changed: `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 4)

**Re-verified the drawing system end to end, user asked for a second pass.** Scene state
checked clean first (no repeat of part 3's stale-`PainterEasel` issue this time). Beyond
re-confirming the drag-stroke system, this pass also covered ground part 3 didn't:
per-station day/night ownership gating (`CanInteract`), the canvas-bounds miss case (aim
off the canvas correctly rejected, not just the hit case), and an attempt to drive the
real `Update()`-based E-key polling via a genuine queued `InputSystem` key event — which
surfaced a real MCP tooling limitation (not a gameplay bug): `execute_code` blocks
Unity's main thread for its own duration, so `Thread.Sleep` inside it never lets real
frames run, meaning `Update()`-driven logic can't be puppeted this way, only direct method
calls can. See `DEV_LOG.md` (2026-08-26, part 4) for the full detail; also saved to
persistent memory so it doesn't get re-discovered next session.

Everything checked came back correct. Nothing was changed this pass — verification only.

## Latest completed work (2026-08-26, part 3)

**Real click-and-drag drawing, not click-to-stamp — user corrected part 2's verification
directly ("아니 실제로 마우스로 그림을 그려야 한다니까").** Rewrote
`Assets/Scripts/Environment/CanvasPainter.cs`: holding the left mouse button and dragging
now lays a continuous trail of stamps (`strokeSpacing` = 0.025 local units apart) along
the drag path instead of needing repeated clicks; a bare tap still drops a single dot. See
`DEV_LOG.md` (2026-08-26, part 3) for the implementation details.

**Live-verified in Play Mode via MCP**: a simulated drag produced exactly the expected
stamp count at a uniform spacing with correct endpoints; a bare tap produced exactly one
stamp. Test stamps cleaned up, console clean afterward.

**Real bug caught in the process, separate from the drawing feature itself**: the
`[DidReloadScripts]` auto-stage hook (`KeyArtVillageStagingBuilder.AutoStageOnScriptReload`)
did not reliably rebuild the scene after the `CanvasPainter.cs` recompile — the
`PaintingStations` group was found still holding stale `PainterEasel`-named objects from
before any of today's fixes, rather than the `PaintingStation_1..4` the staging code
always produces. Calling `KeyArtVillageStagingBuilder.Stage()` directly fixed it
immediately, so the staging logic itself isn't the bug — something about the reload
callback's timing is. **Not root-caused. Don't trust "applies automatically on recompile"
at face value going forward** — verify the scene (or just re-run
`Tools > Environment > Stage Key Art Village` by hand) after any recompile touching
`PaintingEasel`/`CanvasPainter`/`KeyArtVillageStagingBuilder`, especially before another
MCP session tries to puppet-test against named objects that might not actually be there.

Files changed: `Assets/Scripts/Environment/CanvasPainter.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 2)

**Drawing system live-verified in Play Mode, not just read from code — user asked to
confirm the stamp-painting system actually works.** Entered Play Mode via
`mcp__UnityMCP__manage_editor`, then used `execute_code` with reflection to drive
`PaintingEasel`/`CanvasPainter`'s private methods directly against `PaintingStation_1`
(the owned station) in the live running scene:

- `StartPainting()`/`StopPainting()`: `IsPainting`, `PlayerController.enabled`, and the
  static `PaintingEasel.AnyPaintingActive` (which gates weapon firing) all flipped
  correctly both ways.
- Selecting palette index 2 then 4 and calling `TryStamp()` (camera aimed via first
  person, so the aim point is the deterministic screen centre) produced two `PaintStamp`
  children on the canvas with exactly the expected colors (`paletteColors[2]`/`[4]`) at a
  sane local position within the canvas's bounds.
- Cleaned up afterward: destroyed the test stamps, restored the player's position/
  rotation, the camera's position/rotation and first/third-person state, and confirmed
  `read_console` shows no new errors (only the pre-existing, unrelated
  `UniversalRenderPipelineGlobalSettings` warning).

**One real gap found in the test method, not the game**: simulating a mouse-cursor
position through the Input System (`InputState.Change` on `Mouse.current.position`) from
a headless `execute_code` call did not actually move `Mouse.current.position` — so
third-person's cursor-based aim path (`WeaponAiming.GetAimScreenPoint(false)`) could not
be exercised this way and remains unverified. First-person's screen-centre aim doesn't
have this problem and was fully verified. A real player using an actual mouse should not
hit this — it's a limitation of puppeting input via MCP, not a suspected bug — but
third-person aiming specifically should still get an eyes-on check next session.

Files changed: `Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-26, part 1)

**Unity MCP actually connected this session — first time on record — and used to find/fix
a real bug: the "reverted to outward-facing" claim below (part 27) was false.** User asked
to confirm the canvases were outward-facing. This session's `ToolSearch` picked up the
real `mcp__UnityMCP__*` tools (every prior session logged them as unreachable despite
`claude mcp list` showing "Connected" — see the now-stale caveats throughout this file),
and `read_console`/`execute_code` worked against the live Editor.

Live query (`execute_code`, reading `transform.forward` on all four
`Environment/PaintingStations/PaintingStation_*`) showed `dot = -1.00` against each
station's own outward radial direction — still facing inward, despite part 27 below
claiming this was reverted to outward. Root cause: `PlaceFourPaintingStations` in
`KeyArtVillageStagingBuilder.cs` still had `Quaternion.LookRotation(-position.normalized,
Vector3.up)` — the `-` was never actually removed; only the doc comment and the log
entries described the fix. Corrected the line, forced a recompile via
`mcp__UnityMCP__refresh_unity`, and re-queried live: all four stations now show
`dot = 1.00` (outward), no new compile errors.

**This is the first change in this entire log actually confirmed against a live Editor
state rather than reasoned from code alone.** Treat every earlier "not validated in Play
Mode" entry in this file at face value still — this session's working MCP connection does
not retroactively verify them — but if MCP tools keep working going forward, prefer
`execute_code`/`read_console` checks over trusting a prior log entry's claim.

Files changed: `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-25, part 27)

**Painting stations flipped back to outward-facing.** User's final request: "그림 바깥쪽으로
다시 돌리고 그림 그리는 상호작용 추가" — reverts the inward-facing fix from earlier the same
day (part ~24-25, "canvas invisible" bug). `PlaceFourPaintingStations` in
`Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs` now uses
`Quaternion.LookRotation(position.normalized, Vector3.up)` again. Reasoning updated: the
inward fix assumed players stand at dead centre by default, but the only other landmark
(the cottage ring, radius 42) is well outside the station ring (radius 3.2), so a normal
approach walks inward from outside the ring and meets each easel's front first if it
faces outward — inward-facing was solving for an approach pattern nobody actually uses.
Doc comment on the method rewritten to match.

Confirmed the drawing interaction the user also asked for ("그림 그리는 상호작용 추가") already
exists — `Assets/Scripts/Environment/CanvasPainter.cs`, wired into `BuildEaselPrefab()` via
`AddComponent<CanvasPainter>()` — and did not re-add it.

Applies automatically via the existing `[DidReloadScripts]` auto-stage hook. Not verified
in Play Mode — no live Unity MCP connection this session.

Files changed: `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`,
`Client/Docs/Project/Dev/DEV_LOG.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## Latest completed work (2026-08-25, part 11)

**Fixed a real regression: the knockdown fall could silently stop triggering.** User
reported it in Korean as "the get-up motion is gone — it's just stunned and standing
there trembling." Still no working Unity MCP connection in this session (the user
started a `UnityMCP` server mid-session, `claude mcp list` shows it as reachable, but
this conversation's tool registry never picked up its tools — even a reported restart
didn't fix it, so this remains an open environment issue, not something fixed here), so
this was diagnosed by re-reading the code rather than reproducing it live.

Root cause: `StunMotionController`'s in-place fall was gated on the actor's
stunned/not-stunned *transition* (`stunned && !wasStunned`). That only fires once, on the
very first hit. Any subsequent hit — including a long one like the taser — landing while
the actor is *already* stunned by something else (even a short, sub-threshold hit, or
just a re-hit before the previous stun expired) could never trigger a fall, because
`IsStunned` never went back to false in between for the transition to re-fire. This is
almost certainly what the user hit while testing repeatedly.

Fix: `StunnableActor` gained `ConsumeJustAppliedStun(out duration)`, a one-shot signal
fired whenever an `ApplyStun` call actually becomes the dominant stun (the same
`duration >= stunRemaining` condition that already governs `CurrentStunKind`).
`StunMotionController` now triggers the fall off that signal instead of the transition,
gated additionally on `knockdownPhase == None` so a second long stun while already down
just extends the hold rather than re-falling from a lying pose. Also moved the small
recoil-flash pulse (`impactPulse`) onto the same signal — every stun-extending hit gets a
pulse now, not just the first.

Files changed: `Assets/Scripts/StunnableActor.cs`, `Assets/Scripts/StunMotionController.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Correction, same day**: this was originally recorded here as "user confirmed in Play
Mode," based on the user replying "해결" (resolved) right after the fix shipped. That was
wrong to record as a Play Mode confirmation — the very same fix shipped a compile error
(`CS0165`, see part 12 below) that would have blocked Play Mode entirely at that point.
The user's short "해결" cannot have meant a working Play Mode test. Whether the underlying
transition-edge bug is actually fixed is **still unverified**. Lesson: don't log a
one-word acknowledgement as a validated test — AGENTS.md already says not to claim a
Play Mode pass that wasn't actually run, and that applies to the user's confirmations
too, not just mine.

## Latest completed work (2026-08-25, part 26)

**Key-art staging now applies itself automatically on every script reload.** After
several rounds of fix-then-manually-rerun-then-report-back, the user asked directly for
this to just apply itself. Added
`[UnityEditor.Callbacks.DidReloadScripts] AutoStageOnScriptReload()` to
`KeyArtVillageStagingBuilder`: runs `Stage()` and saves the active scene automatically
after every script recompile (skipped in/entering Play Mode). The manual menu item is
still there too.

This requires every step `Stage()` calls to be safe to run repeatedly without
compounding, since recompiles happen often in a session. Audited all of them — one,
`WidenCottageSpacing`, was not idempotent (it multiplied the *current* position by 1.4
each call, so auto-running it would have pushed the cottages further out on every single
recompile). Fixed to snap to a fixed absolute target radius (30 * 1.4 = 42) instead of
scaling the current position, so repeated runs are a no-op once already there.

Files changed: `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

**What to expect next**: the very next time Unity finishes compiling (which should
happen automatically now that these files changed), the scene should update itself and
save — no menu click needed. If anything about today's key-art work still looks wrong
after that, it should show up without an extra manual step to reproduce it.

## Latest completed work (2026-08-25, part 25)

**Fixed: staging the village hid the arena's only floor collider.** User ran the staging
tool and reported everything falling through the floor. `HideSandboxBackdrop` had been
deactivating both `Ground` and `Environment/ForestBackdrop` — but `Ground` is the only
floor collider in the whole arena, and the actual visual clash with the village houses
was always the cartoon forest, never the plain grass ground. Fixed so the tool only ever
touches `ForestBackdrop`; `Ground` is never deactivated by it.

**Action needed right now, separate from the code fix**: the user's current scene
already has `Ground` deactivated from the earlier run. Run
`Tools > Environment > Restore Sandbox Ground` once to fix the immediate
falling-through-the-floor problem — the code fix only prevents this on *future* runs of
`Stage Key Art Village`.

Files changed: `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

## Latest completed work (2026-08-25, part 24)

**Fixed: painting canvases faced away from the natural place to stand.** User reported
entering painting mode but not being able to see the painting at all — a real bug report
from actual testing, not another static guess. Root cause: `PlaceFourPaintingStations`
oriented every canvas outward, reasoning that players would approach from outside the
small radius-3.2 ring — backwards, since everything here (stations, day/night button,
nuke button) was deliberately clustered at the arena *centre* to be a walk-up hub, so the
natural place to stand is at/near that centre. From there, every canvas showed its back.
Worse than just "wrong side": `CanvasFrame`/`Canvas`/the painted scenery are stacked
solid boxes, so the frame's back face is genuinely opaque and hides the painting behind
it — explains "walked up, entered painting mode, saw nothing" precisely.

Fix: flipped the rotation to face inward (`-position.normalized`), matching the day/night
and nuke buttons' already-correct inward-facing convention.

Files changed: `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

**Needs re-running and re-testing**: `Tools > Environment > Stage Key Art Village` must
run again to rebuild the stations with the corrected facing. Walk up to the centre again
afterward and confirm the painting is now actually visible.

## Latest completed work (2026-08-25, part 23)

**"Actually review the graphics" — found and fixed a real floating-body bug in the
knockdown system.** User asked for a genuine visual review of everything built today.
Checked for a live Unity connection one more time (still nothing — `UnityMCP` shows
"Connected" via `claude mcp list` but this session's tools never loaded, confirmed again
against the exact tool names `unity-mcp-skill` names). Without a screenshot available,
did a numeric/geometric review instead of another code-logic re-read: worked out actual
world-space coordinates and scales rather than eyeballing.

**Significant finding**: the entire knockdown/prone system from parts 9-18 only ever
rotated the character root — never repositioned it. The root pivot sits ~1.1m above the
ground while standing (`StunnableActor.groundCheckDistance`); tipping that same pivot
88-90° to lie flat without moving it down leaves the body's centre parked at 1.1m instead
of dropping to the ground, so every prone/knockdown sequence built today would have
rendered as the character floating roughly chest-height in the air while horizontal, not
lying down. Fixed in `StunMotionController`: `CacheLyingHeights()` raycasts down once at
the start of any `Falling` phase to find real ground height, and `UpdateKnockdown` now
blends the root's Y between standing height and `groundY + proneGroundClearance` (0.2)
on the same timeline as the rotation, for both the blast-prone and in-place fake-fall
paths.

**Smaller finding, also fixed**: `KeyArtVillageStagingBuilder`'s palette paint-dabs had
their lower half buried in the palette board (did the actual math: palette top at
y=0.065, dab radius 0.045, dab centre was at y=0.075) — raised the dab centre so they
rest on top.

Checked several other things numerically (easel/canvas proportions, stamp size vs.
canvas, the three new arena objects' radii for overlaps, day/night panel colors) and
found them fine — see `DEV_LOG.md` for the specifics. Could not check everything this
way (no data on blast-crate positions, for instance) — flagged as a gap, not silently
assumed fine.

Files changed: `Assets/Scripts/StunMotionController.cs`,
`Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

**Still not validated by actually seeing it.** This was arithmetic/geometric reasoning
against the code's own numbers, not a screenshot — genuinely the closest thing to a
"real" review possible without Unity tools in this session, but the user should treat
today's whole graphics output as unseen until someone opens the Editor.

## Latest completed work (2026-08-25, part 22)

**Day/night state + painting ownership gating + day/night console + nuke button moved
toward centre.** User asked for all four together. Checked the scene data for the "nuke
button is inside a house" claim first — it's at `(22,0,22)` under `Environment`
(world origin), and nothing in the current scene sits near that point, so the specific
overlap couldn't be confirmed from data alone; proceeded on the literal request (move it
in toward the centre) and flagged the discrepancy rather than blocking on it. Asked two
clarifying questions given this is a single-player prototype: which station(s) count as
"the player's own" (chose: station 1 of 4, others locked to day), and whether the toggle
should be a walkable console like `NukeButton` or a bare keybind (chose: console).

New `Assets/Scripts/Environment/DayNightController.cs` (singleton, `IsNight` bool,
`Toggle()`, pure state — no lighting/skybox/timer, out of scope for what was asked) and
`DayNightButton.cs` (proximity+E console, structurally mirrors `NukeButton`). `PaintingEasel`
gained `isOwnedByPlayer` + `CanInteract`, gating the paint-start action and the prompt
text; a missing `DayNightController` fails toward the more restrictive "day" behavior.
`KeyArtVillageStagingBuilder` now marks station 1 as owned, places the day/night console
(radius 8 @ 225°) and moves `NukeButton` (radius 8 @ 45°) — both clear of the
radius-3.2 painting ring, on opposite sides of centre — all wired into `Stage()`.

Files changed: `Assets/Scripts/Environment/DayNightController.cs` (new),
`Assets/Scripts/Environment/DayNightButton.cs` (new),
`Assets/Scripts/Environment/PaintingEasel.cs`,
`Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

**Not validated in Play Mode.** `Tools > Environment > Stage Key Art Village` needs
re-running to see any of this. Also worth someone actually confirming whether the nuke
button's old spot really did read as inside a house — the scene data didn't show an
obvious overlap, so that diagnosis is unverified either way.

## Latest completed work (2026-08-25, part 21)

**Third-person mouse wheel zoom.** `CameraPerspectiveController` gained a
`zoomMultiplier` (clamped 0.5-2.2), adjusted by `Mouse.scroll.y * zoomSensitivity`
(0.0012), that scales the whole `thirdPersonOffset` vector before it's rotated into the
orbit position — works independently of whether middle-mouse free-look is held. No new
smoothing needed; the existing `followSharpness` position blend already eases the camera
into the new distance.

Files changed: `Assets/Scripts/CameraPerspectiveController.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated in Play Mode.** Raw mouse-wheel delta magnitude varies by platform, so
`zoomSensitivity` is a guess (assumed the common ~120-per-notch convention) — next
session should scroll in third person and re-tune if a single notch zooms too much or
too little.

## Latest completed work (2026-08-25, part 20)

**Real stamp-painting mechanic.** User asked to start implementing actual drawing, on top
of the part-19 foundation. Asked which depth — real RenderTexture brush painting vs.
click-to-stamp colored blobs matching the existing primitives-only style — user picked
stamping.

New `Assets/Scripts/Environment/CanvasPainter.cs`: while `PaintingEasel.IsPainting`,
number keys 1-5 pick one of 5 palette colors (matching the palette prop's paint-dab
colors) and left-click stamps a small sphere at the aim point (reusing
`WeaponAiming.GetAimScreenPoint`, same as weapons). Since every box
`KeyArtVillageStagingBuilder` builds has its collider stripped, the canvas has no
collider to raycast against — used a math `Plane` intersection against `canvas.forward`/
`canvas.position` instead, converted to the canvas's own local space and clamped so
stamps can't land off the edge.

Also added `PaintingEasel.AnyPaintingActive` (static), checked by
`PickupStunWeapon`/`HitscanGun`/`BazookaWeapon` before firing on left-click — without
this, clicking to paint while holding a weapon would also fire/swing it.

Files changed: `Assets/Scripts/Environment/CanvasPainter.cs` (new),
`Assets/Scripts/Environment/PaintingEasel.cs`, `Assets/Scripts/BazookaWeapon.cs`,
`Assets/Scripts/PickupStunWeapon.cs`, `Assets/Scripts/Combat/HitscanGun.cs`,
`Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`, `Client/Docs/Project/Dev/DEV_LOG.md`.

**Not validated in Play Mode.** `Tools > Environment > Stage Key Art Village` needs
re-running to pick up `CanvasPainter` on the easel prefab (hasn't been run since any of
today's key-art changes). Next session: run it, walk up to a station, press E, try all 5
number keys and confirm the swatch highlight follows, click around the canvas and confirm
stamps land where aimed and don't stray off the edge, and confirm holding a weapon while
painting no longer fires it on click.

## Latest completed work (2026-08-25, part 19)

**Four painting stations (easel + palette + E-to-paint foundation), one per player.**
User asked for 4 canvas/palette setups at the centre and an interaction system. Asked how
deep to build "drawing" given the range from "placeholder prompt" to "real RenderTexture
painting tool" — user picked the placeholder: E starts a "painting" state (locks player
movement), no actual paint/brush functionality yet.

`KeyArtVillageStagingBuilder.PlaceFourPaintingStations` replaces the earlier single
centre easel with 4 copies in a 3.2m ring under `Environment/PaintingStations`, canvases
facing outward. Added a palette + paint-dab props to the easel prefab. New
`Assets/Scripts/Environment/PaintingEasel.cs` (runtime component) owns entering/exiting
the painting state via E — disables `PlayerController`, zeroes velocity, shows a prompt —
and is explicitly scoped as a foundation for the real painting mechanic to attach to
later, not that mechanic itself.

Files changed: `Assets/Scripts/Environment/PaintingEasel.cs` (new),
`Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`, `Client/Docs/Project/Dev/DEV_LOG.md`.

**Not validated in Play Mode.** `Tools > Environment > Stage Key Art Village` needs to
be re-run to see this — it hasn't run since these changes (or since the part-14/17
changes before it). Next session: run it, confirm 4 stations appear correctly spaced and
facing outward, walk up to one, press E, confirm movement locks and the prompt updates,
press E again to release control.

## Latest completed work (2026-08-25, part 18)

**Comprehensive physics-system re-audit, at the user's request.** Read every script
touching `Rigidbody`/constraints/torque, not just what changed today, plus the live
scene's actual Rigidbody settings. Three real fixes, two things checked and confirmed
clean:

1. **`RocketProjectile.ApplyBlast` reordered** to check `body.isKinematic` before calling
   `StunnableActor.RegisterBlastImpact`, matching `NukeStrike` (which already had this
   right). Previously a dummy caught in a rocket blast while grabbed (kinematic) got its
   rotation constraints stuck unfrozen and fall-tracking armed with no clean way to
   clear — risking a phantom "landing" (prone-and-get-up animation) the next time the
   player just drops it, no blast involved.
2. **New `StunnableActor.CancelBlastTracking()`**, called from
   `DummyInteraction.TryGrab`. Closes a related, narrower timing window: grabbing a
   dummy while it's genuinely mid-air-tumbling from a blast previously left it armed
   even after being picked up.
3. **`WanderDummyAI.FixedUpdate` now also skips its velocity/jump steering while
   `IsPhysicsTumbling`**, not just the `MoveRotation` call fixed earlier today — the AI
   was still partially fighting a blast's launch velocity during flight. Now returns
   immediately, the same as it already does while `IsStunned`. `PlayerController` was
   deliberately left alone: a player's own input affecting their air trajectory is
   reasonable feel, not a bug, unlike an autonomous AI unintentionally fighting physics.

Checked and confirmed **not** a problem: Rigidbody interpolation (only `TrainingDummy`
has it on; Player and all four wandering-clone variants have it off, so no jitter risk
from `StunMotionController`'s direct rotation writes for any of them but that one), and
`BipedAnimator`'s walk-cycle swing sharing the same bone pivots as `StunMotionController`
(resolved cleanly by `Update` vs `LateUpdate` ordering — no fix needed).

Files changed: `Assets/Scripts/RocketProjectile.cs`, `Assets/Scripts/StunnableActor.cs`,
`Assets/Scripts/DummyInteraction.cs`, `Assets/Scripts/WanderDummyAI.cs`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

**Not validated in Play Mode** — this was a static re-read, not a live test, same
limitation as everything else today.

## Latest completed work (2026-08-25, part 17)

**Reverted the velocity-settle wait; get-up now explicitly passes through a prone pose
first.** User said the settle-wait felt wrong and proposed the fix directly: land, end up
face-down, then get up from there. Reverted `StunnableActor` to the simple immediate
landing trigger from part 15 (removed `restTimer`/threshold fields entirely). In its
place, `StunMotionController`'s get-up is now two-part: on landing, blend from the actual
tumbled rotation into a canonical face-down prone pose (`blastSettleDuration`, 0.2s), then
rise from that known pose (same tremor-free/arm-reach rise logic as parts 13/15/16).
Generalised the existing `Falling` phase (previously only the in-place fake-fall used it)
to serve both paths, via a new `knockdownFallStartRotation` field (replacing the old reuse
of `knockdownStandingRotation` as the fall's start reference) and a `risingIsBlastRecovery`
flag that decides whether `Falling` continues to `Down` (fake-fall path) or skips straight
to `Rising` (blast path).

Files changed: `Assets/Scripts/StunnableActor.cs`, `Assets/Scripts/StunMotionController.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated in Play Mode.** `proneFacePitch` (88°) sign is unverified — same caveat
as `knockdownPitchAngle` before it, could read as lying on the back instead of face-down.
Next session should watch a full blast → tumble → land → prone → rise sequence.

## Latest completed work (2026-08-25, part 16)

**Blast landing now waits for the body to settle before triggering the get-up.** User
suggested this directly: don't start the get-up the instant the tumbling body first
touches the ground, wait until it's actually stopped moving. `StunnableActor.Update` now
tracks a `restTimer` that only accumulates while both `linearVelocity` and
`angularVelocity` stay under new threshold fields, and landing requires
`restTimer >= restSustainDuration` (0.25s) on top of the existing checks — so a body that
touches down and keeps bouncing/rolling doesn't trigger the stand-up animation mid-bounce.

Files changed: `Assets/Scripts/StunnableActor.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated in Play Mode.** The threshold values (0.6 linear, 1.0 angular, 0.25s
sustain) are reasonable guesses, not measured — next session should watch a blast tumble
and re-tune if landing triggers too early (still visibly moving) or too late (visibly at
rest but still waiting).

## Latest completed work (2026-08-25, part 15)

**Get-up animation now reaches for a real ground point, not a fixed angle.** First pass
used a fixed-angle shoulder swing; user immediately said to make it "actually" reach for
the ground. Replaced with `StunMotionController.ComputeGroundReachRotation`: raycasts
straight down from a point beside the character (offset from the stable final-standing
orientation, not the current mid-tumble one) to find a real ground point, then solves the
shoulder rotation that aims the arm at it via `Quaternion.FromToRotation`. Recomputed
every frame against the root's *current* rotation, so as the body rotates upright the arm
keeps re-adjusting to stay pointed at that same world spot — approximating a planted hand
the body rotates up around. The hand-to-shoulder distance (0.66) is reused from
`PickupStunWeapon`'s already-measured `MeleeWeaponSocket` offset rather than a guess.
Torso lean is unchanged (still a simple weighted angle — no comparable "real target" for
the torso). Plays during both the blast get-up and the in-place fake-fall get-up.

No elbow on this rig, so this is direction-only (no real 2-bone IK): the arm points at
the ground point but only touches it if the true distance matches the fixed hand length.
Given today's earlier CS0165 miss, deliberately used the older explicit
`RaycastHit hit; if (Physics.Raycast(..., out hit, ...))` form rather than an inline
`out` in a ternary, to remove any doubt rather than relying on a spec detail.

Files changed: `Assets/Scripts/StunMotionController.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated in Play Mode.** No confirmation yet that the raycast offsets and hand
length actually land the arm somewhere that reads correctly at this rig's proportions —
next session should watch a get-up (either kind) and re-tune
`armReachSideOffset`/`armReachForwardOffset`/`RightHandRestOffset` if the arm looks wrong.

## Latest completed work (2026-08-25, part 14)

**New editor tool to stage the key-art village composition.** User asked to hide the
sandbox ground/forest, widen the gap between "the houses" 40%, and add a centre easel +
painting — continuing the REF-0005 key-art direction work from 2026-08-24. Checked the
live scene before assuming anything: `House_Moka`/`House_Leo` prefabs exist but were
never actually placed into `SampleScene` (the `KeyArtReviewPlacer` menu item was written
but apparently never run). Asked the user to confirm "the houses" meant the four
already-placed physics-sandbox cottages, not the key-art houses — confirmed.

New `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`, same pattern as
`CottageBuilder`/`KeyArtHouseBuilder`:
- **`Tools > Environment > Stage Key Art Village`** — deactivates `Ground` and
  `Environment/ForestBackdrop` (reversible, not deleted), widens all four cottages'
  distance from the arena centre by 40%, and builds+places a primitive painter's easel
  with a flat-primitive "painting" (sky/hill/sun) at the origin, with a collider.
- **`Tools > Environment > Restore Sandbox Ground`** — re-enables both hidden objects.

Files changed: `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs` (new).
`Client/Docs/Project/Dev/DEV_LOG.md` updated; `CURRENT_STATE.md` deliberately **not** touched yet
per this project's own convention (see multiple prior key-art entries) — nothing here
should be called "done" until someone actually runs the menu item and looks at it.

**Suggested next action for whoever has the Editor open**: run
`Tools > Environment > Stage Key Art Village`, then check: cottages read as
appropriately spread out (not so far the arena feels empty), the easel/painting looks
right at the scale of a 2.2m character, and nothing broke by hiding the ground (the
arena has no other floor source, so Play Mode will have no ground under the sandbox
cottages/dummies until `Restore Sandbox Ground` is run — expected, but worth confirming
it's not a surprise).

## Latest completed work (2026-08-25, part 13)

**Blast-landing recovery is now a slow, tremor-free get-up instead of fall-then-stunned.**
User pushed back on the part-10/11 behavior: after a blast tumble lands, it should not
look like "knocked down and stunned/trembling" — just a slow stand-up, nothing else.
Confirmed via a clarifying question that this should be scoped to the blast-landing path
only, not the pre-existing taser/melee in-place fall (which still trembles as before).

`StunMotionController`'s blast-landing rise now takes at least a new
`blastRiseMinDuration` (1.2s) or the landing stun's own duration, whichever is longer,
and a new `suppressWobbleForBlastRecovery` flag zeroes the standing-tremor entirely for
that whole rise (cleared the instant it completes). The other knockdown path (fake
in-place lean for stuns with no blast flight) is untouched.

Files changed: `Assets/Scripts/StunMotionController.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated in Play Mode.** Given the compile error earlier today, re-checked this
edit specifically for the same class of mistake (misused `out` across statements) before
finishing — none found, but that's not a substitute for the user actually compiling and
testing it.

## Latest completed work (2026-08-25, part 12)

**Fixed a real compile error (CS0165) in the part-11 fix above.** User hit Unity's "All
compiler errors have to be fixed before you can enter playmode!" dialog. Still no live
Unity MCP connection this session (`UnityMCP` shows "Connected" via `claude mcp list` but
this session's tool registry never picked up its tools, even after a reported restart —
unresolved, flagged again), so this was found by reading Unity's actual Editor log
directly at `C:\Users\SSAFY\AppData\Local\Unity\Editor\Editor.log` (the project's own
`Logs/` folder only has AssetImportWorker/shader logs, not the compiler output) —
`StunMotionController.cs(98,37): error CS0165: Use of unassigned local variable
'appliedStunDuration'`.

Cause: `bool justAppliedStun = actor != null && actor.ConsumeJustAppliedStun(out float
appliedStunDuration);` — an inline `out var` declaration is only guaranteed
definitely-assigned within the same short-circuited boolean expression. Using
`appliedStunDuration` later in a separate `else if` gated on `justAppliedStun` (a
different variable) doesn't satisfy the compiler's definite-assignment check, even though
it's logically impossible for `justAppliedStun` to be true without the out-parameter
having been set — the compiler tracks assignment per code path, not value correlation
across variables, and the `actor == null` short-circuit path never assigns it.

Fix: declare `float appliedStunDuration = 0f;` on its own line before the call, pass it
as a plain `out` argument instead of an inline declaration.

Files changed: `Assets/Scripts/StunMotionController.cs`, `Client/Docs/Project/Dev/DEV_LOG.md`.

**Not validated beyond confirming this specific line was the compiler's only reported
error** (grepped the Editor log for all `error CS` occurrences — only this one, repeated
across the 3 assemblies it compiles into). The user still needs to actually enter Play
Mode and test the stun/knockdown system now that it compiles again.

## Latest completed work (2026-08-25, part 10)

**Made blast knockdown real physics instead of a scripted lean.** User pointed out the
knockdown from part 9 looked wrong: the character flew through the air still stiffly
upright and only "fell over" once it landed. They wanted the same real-physics tumble
`TrainingDummy` (the orange/"yellow" one) and blast crates already have — those have no
Rigidbody rotation constraints, so the existing blast impulse torque in
`RocketProjectile`/`NukeStrike` (already gated on `body.freezeRotation`, unchanged) spins
them naturally; the player and wandering clones never got that because they carry
`RigidbodyConstraints.FreezeRotation` (112) specifically so ordinary blasts don't tumble
them during normal play.

Fix: `StunnableActor.RegisterBlastImpact` now lifts rotation constraints for the flight
(`IsPhysicsTumbling`), letting the pre-existing torque logic in both weapons do the real
tumbling with zero changes needed there. Constraints are restored the instant landing is
detected (or after a short grace period if the blast was too weak to actually launch the
actor, so a grazed-but-grounded character doesn't stay wobbly for up to 10s — a real risk
I caught before it shipped: `RegisterBlastImpact` fires for every body in blast radius
regardless of how much force it actually receives). `StunMotionController` now animates
the "get up" from whatever orientation physics actually left the body in (extracting just
the yaw, discarding pitch/roll) rather than the old fixed ~80° scripted lean, which is now
reserved only for stuns with no blast flight at all (e.g. taser at melee range).

Also fixed a real interaction bug this surfaced: `PlayerController`/`WanderDummyAI` call
`rb.MoveRotation` every `FixedUpdate` while moving, and `MoveRotation` ignores rotation
constraints — so holding a movement key mid-flight (before landing stun marks the actor
`IsStunned`) would have snapped it back upright every physics step and killed the tumble.
Both scripts now also skip that call while `StunnableActor.IsPhysicsTumbling`.

Files changed: `Assets/Scripts/StunnableActor.cs`, `Assets/Scripts/StunMotionController.cs`,
`Assets/Scripts/PlayerController.cs`, `Assets/Scripts/WanderDummyAI.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Technical/CONTROLS_AND_VALIDATION.md`.

**Not validated — same real risk as part 9, now doubled**: no live Unity Editor/MCP
connection. This change touches live Rigidbody constraints during gameplay, which is
exactly the kind of thing that needs an actual Play Mode look — confirm a rocket/nuke
blast now visibly tumbles the player/dummies like `TrainingDummy` does, confirm they
still stand up cleanly afterward, and confirm a character just grazed by a distant blast
(not launched) doesn't wobble or fall over from unrelated collisions for several seconds.

## Latest completed work (2026-08-25, part 9)

**Added a knockdown/get-up motion for long stuns, and an electric convulsion look for
the taser.** User asked whether a "hit and fly away, fall down, get back up" motion was
feasible, plus wanted the taser's stun to read as an electric shock specifically. A real
ragdoll is out of scope here — the player/dummies deliberately have `FreezeRotation` set
so blasts don't tumble them, and the rig is a 7-bone procedural setup, not a physics rig.
Asked the user to pick the trigger; they chose "any stun >= 1s knocks the character
down," regardless of cause.

Implementation:
- `StunnableActor.ApplyStun` gained an optional `StunKind` parameter (`Generic`/
  `Electric`), stored as `CurrentStunKind`. Only `PickupStunWeapon`'s taser call passes
  `Electric`; club, rifle, and blast landing stun are unchanged (default `Generic`).
- `StunMotionController` adds a knockdown state machine (`Falling` -> `Down` -> `Rising`)
  triggered when a fresh stun's duration is >= `knockdownThreshold` (1s). It works by
  rotating the character's **root transform** to a ~80° lean and back — this only reads
  correctly because `ClayRigDriver` (the thing that drives the actual skinned bones)
  measures every bone pivot relative to that same root, so the whole rig tips over as one
  piece with no changes needed there. The Rigidbody/collider are never touched, so
  there's no real physics involved, and it only works because `PlayerController`/
  `WanderDummyAI` both skip their rotation code entirely while stunned — confirmed by
  reading both scripts before writing this, so nothing fights the root transform during
  the lean.
- While `CurrentStunKind` is `Electric`, the pre-existing standing-wobble shake in
  `StunMotionController` runs faster and stronger (frequency x2.2, amplitude x1.6), and a
  small cyan spark (primitive sphere + point light, matching `PickupStunWeapon`'s
  existing taser hit-flash style) spawns near the character every 0.18s during the stun.
  Combined with the knockdown lean, a tased target reads as convulsing on the ground.

Files changed: `Assets/Scripts/StunnableActor.cs`, `Assets/Scripts/StunMotionController.cs`,
`Assets/Scripts/PickupStunWeapon.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated — flagging real risk here, not just the usual disclaimer**: no live Unity
Editor/MCP connection this session, and this change is riskier than the day's earlier
tuning edits because it drives a Rigidbody's `transform.rotation` directly outside
`FixedUpdate`. If either the Player or any dummy Rigidbody has **Interpolate** enabled,
physics interpolation could fight the manual rotation and cause a visible jitter/snap
every physics step during the lean. If that happens, the fix is either disabling
interpolation during knockdown or switching to `rb.MoveRotation` (which would need
re-tuning the fall/rise timing since `MoveRotation` only advances on the next
`FixedUpdate`, not per-frame like the current `Quaternion.Slerp`). Next session must
watch a taser hit and a bazooka/nuke blast-landing stun in Play Mode before trusting
this. Also worth a quick look: re-stunning an actor mid-"rising" is a known, low-stakes
edge case documented in `CURRENT_STATE.md` rather than fixed.

## Latest completed work (2026-08-25, part 8)

**Reworked run dust from appear-and-drift puffs into a kicked burst.** User said the
first pass looked like footprints being stamped, not a dust-kick motion. Redesigned
`RunDustEffect.Spawn`: 4 puffs per burst (was 2) launched with a fast initial velocity
backward-and-outward from the foot (opposite `moveDir`, randomised sideways spread, lift
upward), which heavy drag bleeds off quickly so each puff snaps out and fades instead of
drifting. Faster scale-up and a shorter lifetime make it read as a snappy kick rather
than a slow bloom.

Files changed: `Assets/Scripts/RunDustEffect.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`,
`Client/Docs/Project/Dev/DEV_LOG.md`.

**Not validated**: no live Unity Editor/MCP connection this session — the motion tuning
above is code-reasoned, not eyeballed in Play Mode. Next session should actually watch it
run and re-tune the velocity/drag/duration numbers if it still doesn't read as a kick.

## Latest completed work (2026-08-25, part 7)

**Added a ground dust effect while running.** New `Assets/Scripts/RunDustEffect.cs`, a
static helper spawning small primitive-sphere dust puffs driven by `FxPart`, the same
technique `ExplosionEffect` uses. Called from `PlayerController.FixedUpdate` every
`runDustInterval` (0.15s) while `IsRunning`, grounded, and actually moving — nothing
while walking, airborne, or standing still. The puff material is built at runtime in code
(URP/Lit, alpha-blended, tan tint) instead of an authored `.mat` asset, matching
`ExplosionAudio`'s runtime-synthesis approach — this needed no Inspector wiring, which
matters since this session has no live Unity Editor/MCP connection to assign asset
references by hand.

Files changed: `Assets/Scripts/RunDustEffect.cs` (new), `Assets/Scripts/PlayerController.cs`,
`Client/Docs/Project/Technical/CONTROLS_AND_VALIDATION.md`, `Client/Docs/Project/Technical/GAMEPLAY_SYSTEMS.md`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated**: no live Unity Editor/MCP connection this session. Next session should
confirm the dust actually renders (URP/Lit found via `Shader.Find` at runtime, no typo in
the shader name), looks reasonable, and doesn't spawn while walking/airborne/idle.

## Latest completed work (2026-08-25, part 6)

**Split player movement into walk (default) and run (Left Shift).** User asked to treat
the current speed as a baseline and derive a slower walk and a faster run from it. The
scene's `Player` object had `moveSpeed: 6` (not the script's old default of 5) — used
that as the actual baseline per their instructions: walk = 6 * 0.7 = 4.2, run =
6 * 1.5 = 9. `PlayerController.moveSpeed` was replaced with `walkSpeed`/`runSpeed` and a
new `IsRunning` property; walking is the default, holding Left Shift runs.

The old `moveSpeed` field is gone, so `Player`'s `moveSpeed: 6` line in
`SampleScene.unity` is now an orphaned YAML entry — Unity ignores unknown fields on load,
so this is harmless, but it will disappear on the next Editor save of the scene.

Also checked whether wandering dummies (`WanderDummyAI`) needed a matching change per the
user's note that they're assumed to be carrying a drawing and should stay at walk pace:
all four dummy prefabs already have `moveSpeed: 4.2`, exactly the new player walk speed,
so nothing needed changing there — left as-is.

Files changed: `Assets/Scripts/PlayerController.cs`,
`Client/Docs/Project/Technical/CONTROLS_AND_VALIDATION.md`,
`Client/Docs/Project/Technical/GAMEPLAY_SYSTEMS.md`, `Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated**: no live Unity Editor/MCP connection this session. Next session should
confirm the default walk feels right, Left Shift runs at the faster speed, and that
removing `moveSpeed` didn't break anything else referencing it (grep found no other
references before this change).

## Latest completed work (2026-08-25, part 5)

**Capped third-person free-look pitch at ±85, not ±90.** User wanted to be able to look
almost straight down but called out that exactly 90 is wrong. Reason: at +/-90 the
camera-to-target direction is parallel to `Vector3.up`, which is the degenerate input for
`Quaternion.LookRotation` — the camera visibly snaps/flips there. `thirdPersonMinPitch`/
`Max` are now -85/85 (previously -75/75), with a comment on the fields explaining why.

## Latest completed work (2026-08-25, part 4)

**Widened the third-person free-look pitch range to match first person.** User found
±30/60 too limited; changed `thirdPersonMinPitch`/`Max` defaults to -75/75 (same as
first person's `minPitch`/`maxPitch`). Confirmed the scene's serialized Main Camera
component doesn't store these fields, so no stale Inspector override to worry about.

## Latest completed work (2026-08-25, part 3)

**Decoupled the third-person camera orbit from the player's body rotation.** Part 2
below made the camera follow `target.eulerAngles.y`, which meant pressing WASD (which
rotates the player body to face `moveDir` in `PlayerController`) also spun the camera —
the user explicitly did not want that. Replaced the "player yaw + look offset" model
with a single independent `thirdPersonYaw`/`thirdPersonPitch` state on the camera itself,
seeded once from the player's starting facing in `Awake` and changed only while the
middle mouse button is held. Releasing the button no longer eases the angle back toward
the player's facing — it just stays wherever the mouse left it, since there is no "behind
the player" reference angle to return to anymore. Renamed
`thirdPersonLookMinPitch`/`Max` to `thirdPersonMinPitch`/`Max` (they're the absolute
pitch clamp now, not a temporary offset clamp) — re-check the Inspector values on the
Main Camera if this component has any non-default overrides there.

Files changed: `Assets/Scripts/CameraPerspectiveController.cs`,
`Client/Docs/Project/Technical/CONTROLS_AND_VALIDATION.md`,
`Client/Docs/Project/Technical/GAMEPLAY_SYSTEMS.md`, `Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated**: no live Unity Editor/MCP connection this session. Next session should
confirm turning with WASD alone never rotates the camera, and that the field rename
didn't silently reset a previously-tuned Inspector value back to the new default.

## Latest completed work (2026-08-25, part 2)

**Added middle-mouse hold-to-look-around in third person.** The auto-follow-behind fix
below was not what the user wanted on its own — they asked for manual mouse control:
keyboard unchanged, mouse movement rotates the view, and middle-click should not be a
perspective-switch but a way to look around. Implemented as: holding the middle mouse
button in third person locks the cursor and lets mouse delta orbit the camera around the
player (`thirdPersonLookYaw`/`thirdPersonLookPitch`, new `thirdPersonLookMinPitch`/`Max`
fields, clamped like the existing first-person pitch clamp). Releasing it unlocks the
cursor (handing it back to `WeaponAiming`'s cursor-based third-person aim) and eases the
look offset back to zero over `followSharpness`, so the camera settles back in directly
behind the player. WASD/turning logic in `PlayerController` was not touched — it already
reads `Camera.main.transform.forward`, so movement naturally follows wherever the camera
is currently looking.

Files changed: `Assets/Scripts/CameraPerspectiveController.cs`,
`Client/Docs/Project/Technical/CONTROLS_AND_VALIDATION.md`,
`Client/Docs/Project/Technical/GAMEPLAY_SYSTEMS.md`, `Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated**: same as below — no live Unity Editor/MCP connection this session.
Next session should hold middle mouse in third person and confirm the orbit feels right,
that releasing it doesn't leave the cursor in a bad state, and that bazooka/rifle aiming
via cursor still works normally when the button isn't held.

## Latest completed work (2026-08-25, part 1)

**Fixed third-person camera not rotating with the player.** `CameraPerspectiveController`
previously added `thirdPersonOffset` directly to the target's world position, so the
chase camera sat at a constant world-space offset no matter which way the player was
facing — as documented ("fixed world-space offset") but reported by the user as feeling
broken. Now the offset is rotated by `target.eulerAngles.y` every `LateUpdate`, so the
camera swings around to stay behind the player as they turn, matching normal
over-the-shoulder chase-camera behavior.

Confirmed with the user first (via clarifying question) that they wanted the camera to
follow the player's facing direction automatically, not add free mouse-look/orbit in
third person — the latter would have conflicted with `WeaponAiming`'s documented
assumption that third person has no mouse look and aims through the cursor position
instead.

Files changed: `Assets/Scripts/CameraPerspectiveController.cs` (one line in the
third-person branch of `LateUpdate`), `Client/Docs/Project/Technical/GAMEPLAY_SYSTEMS.md`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`.

**Not validated**: the MCP session had no live Unity Editor connection available, so this
was not confirmed in Play Mode. Next agent/user should enter Play Mode, toggle to third
person (V/C), and confirm the camera tracks behind the player while turning, and that
`WeaponAiming`'s cursor-based aim in third person still behaves correctly.

## Latest documentation work

**Synchronized the canonical product direction with the 2026-08-21 planning record.**
The [2026-08-21 planning record](../Design/%EA%B8%B0%ED%9A%8D%EC%95%88.docx) establishes a four-player, third-person social party
game: day drawing, anonymous night sabotage/defence/theft, and morning peer review. The
overview and gameplay specification now distinguish that target loop from the currently
implemented physics-combat sandbox.

The planning record names Unity `6000.3.22f1`, while the checked-in project is
`6000.5.4f1`. Documentation records the discrepancy and keeps the checked-in version as
the current baseline; no editor migration was performed. The proposed Unity prediction
plus C++ server validation model is also documented as a target, not an existing system.

Files inspected:

- `Client/Docs/Project/Design/` planning DOCX (all extracted paragraphs and both tables)
- `Client/Docs/Project/Design/GAMEPLAY_SPEC.md`
- `Client/Docs/Project/PROJECT_OVERVIEW.md`, `Client/Docs/Project/README.md`
- `Client/Docs/Project/Dev/CURRENT_STATE.md`, `HANDOFF.md`, `DEV_LOG.md`
- `Client/Docs/Project/Technical/ARCHITECTURE.md`
- `ProjectSettings/ProjectVersion.txt`

Files changed:

- `Client/Docs/Project/Design/GAMEPLAY_SPEC.md`
- `Client/Docs/Project/PROJECT_OVERVIEW.md`
- `Client/Docs/Project/README.md`
- `Client/Docs/Project/Dev/HANDOFF.md`, `Client/Docs/Project/Dev/DEV_LOG.md`

Validation actually performed:

- Extracted the DOCX text and table content successfully and compared every captured
  decision against the updated Markdown documents.
- Confirmed the checked-in editor version directly from `ProjectVersion.txt`.
- No Unity asset, runtime script, scene, prefab, or serialized tuning value was changed.
- DOCX image/layout inspection was not completed because the source document was open in
  Word and locked. The source DOCX itself was not modified.

## Latest completed work

**Added a hitscan rifle.** `RiflePickup_1` / `RiflePickup_2` near the other weapon
pickups, running `Assets/Scripts/Combat/HitscanGun.cs`. The brief was a gun with no bullet
drop, so it is hitscan — nothing travels, so nothing can fall. Verified at 0.000000 m of
vertical deviation over 26.8 m. `E` to pick up, `G` to drop, hold left mouse to fire at a
0.14 s cooldown, 120 m range, 1.8 m/s knockback plus a 0.45 s stun per hit. Aiming and all
effects reuse `WeaponAiming`, `FxPart`, `CameraShake` and `ExplosionAudio`.

Knockback was cut from 6.5 to 1.8 m/s during testing — it stacks per shot, and eight rapid
shots had thrown a dummy 227 m clean off the ground plane. Also fixed a warning where
`PickUp` assigned velocity to an already-kinematic Rigidbody.

Before that: **added the nuke button.** `Environment/NukeButton` at (22, 0, 22) — walk within 3.5 m,
press `E`, and a bomb drops from 150 m onto the arena centre. On impact: a 65 m blast that
throws every rigid body, a screen flash, a ground shockwave ring, debris, a long scorch,
and a rising mushroom cloud. Twenty-second cooldown. New scripts `NukeStrike`,
`FallingNuke`, `NukeButton`; the effect reuses `FxPart`, `CameraShake`, `ExplosionAudio`
and the shared `FX_*` materials rather than starting a second effect stack. The blast uses
`ForceMode.VelocityChange`, so a 7 kg dummy and a 1 kg player launch together.
`ExplosionAudio.Play` gained an optional `pitchScale`; existing callers are unaffected.

Before that: **widened the arena a second 20 percent and placed four cottages.** `clearRadius` is now
34.56, `cliffRadius` 44.64, `outerTreeRadius` 69.12, with counts scaled to match; clear
floor radius is about 25 m. The `Ground` plane had to grow from 150 m to 180 m — the outer
canopies had already reached the old 75 m edge, so another 1.2x would have left the tree
line hanging off the world. Added `CottageBuilder` (an editor menu tool),
`Cottage.prefab`, four `Env_House*` materials, and `Cottage_North/East/South/West` at
radius 30 under `Environment/Cottages`, doors facing the centre. Backdrop renderers
940 → 1,107, still zero colliders.

**The cottages carry colliders — a deliberate departure from the collider-free backdrop.**
They sit inside the playable area, so walking through one would read as a bug. One box on
the root covers the walls; the roof overhang is left non-solid. Dummies path around them
and rockets detonate against them. Say the word if you want them decorative instead.

Three bugs surfaced building the cottage and are documented in `DEV_LOG.md`: an inverted
roof rotation, a procedural mesh that did not serialise into the prefab, and double-sided
winding that cancelled the normals and rendered the gable black.

Earlier in the same pass: **widened the arena a first 20 percent.** Scaled the backdrop ring radii by 1.2 (`clearRadius`
24 → 28.8, `cliffRadius` 31 → 37.2, `outerTreeRadius` 48 → 57.6) and scaled the counts
with them so the cliff wall keeps its density — the circumference grew 20 percent, and
leaving `cliffSegments` alone would have opened gaps. Clear floor radius went from about
17 m to about 21 m, so usable area is up roughly 44 percent. Renderers 769 → 940;
colliders still zero. Also tied the overhead canopy's inner radius to `clearRadius` and
deleted `innerTreeRadius`, a public field nothing ever read.

Before that: rigged the two downloaded human models and put them in the game.

- Neither `one_one.glb` (anime girl) nor `HUMAN.blend` (grey base mesh) was rigged. Both
  now carry the project's seven-bone `ClayRigDriver` contract and behave like any other
  dummy: they wander, stun, can be grabbed, and take blast knockback.
- Added `Client/Docs/Project/SourceModels/rig_humanoid.py`, a single parameterised Blender script
  that rigs any unrigged humanoid to the contract by measuring its geometry.
- Added `AnimeGirlDummy` and `HumanBaseDummy` to `SampleScene`, one instance each.
- Existing characters are untouched: the Player and the three original clones still use
  clay V1, and the two `ClayDummyV2_*` dummies still use clay V2.

## What made this non-trivial

- **Neither model was rigged.** Verified in Blender: zero armatures, zero vertex groups.
- **Blender's bone-heat solver silently failed.** It reported success while leaving 80,514
  of 95,128 vertices with no weights, because the girl is several intersecting garment
  meshes joined into one body.
- **An axis-aligned falloff also failed.** In a T-pose the arm and the chest overlap in
  both x and z, so a band wide enough to blend the deltoid bleeds onto the chest, and a
  band narrow enough to spare the chest cuts through the arm. The arms ended up weighted
  0.64, rotated only part of the way, and tore the sleeves open.
- **The fix was inverse distance to the bone segments** — the natural measure of which
  bone a vertex belongs to. Zero unweighted vertices, no per-model tuning, and it worked
  unchanged on both very different bodies.
- **GLB textures ship packed with no filepath**, so the FBX exporter had been writing none.
  They are now unpacked explicitly to `Assets/Models/Characters/AnimeGirlTextures/`.

## Files inspected before work

- `Client/Docs/Project/Dev/CURRENT_STATE.md`, `HANDOFF.md`, `DEV_LOG.md`
- `Client/Docs/Project/Technical/ARCHITECTURE.md`
- `Assets/Scripts/ClayRigDriver.cs` — the bone-name contract
- `Assets/Prefabs/WanderingCloneDummy.prefab` — hierarchy, `ClayVisual` layout, collider
- `Assets/Models/Characters/ClayHumanoid.fbx` import settings, as the reference to match
- Both downloaded models, inspected in Blender before anything was changed

## Files changed

- `Client/Docs/Project/SourceModels/rig_humanoid.py` (new)
- `Client/Docs/Project/SourceModels/AnimeGirl/**` and `HumanBase/HUMAN.blend` (moved out of `Assets/`)
- `Assets/Models/Characters/AnimeGirl.fbx`, `HumanBase.fbx`, `AnimeGirlTextures/**` (new)
- `Assets/Materials/Characters/AnimeGirl_{Skin,Skin2,Shirt,Shorts,Hair,Sneakers}.mat`,
  `HumanBase_Clay.mat` (new)
- `Assets/Prefabs/AnimeGirlDummy.prefab`, `HumanBaseDummy.prefab` (new)
- `Assets/Scenes/SampleScene.unity` — two new roots, 20 to 22
- `Assets/Screenshots/anime_girl_ingame.png`, `anime_girl_closeup_ingame.png`,
  `human_base_ingame.png` (new)
- `Client/Docs/Project/Dev/CURRENT_STATE.md`, `DEV_LOG.md`, `HANDOFF.md`
- `Client/Docs/Project/References/REFERENCE_INDEX.md` — added `REF-0003`, `REF-0004`

No existing character, prefab, script, or material was modified.

## Validation actually performed

- Blender report per model: one mesh, the seven contract bone names, **zero unweighted
  vertices**, and a plausible per-bone weight share.
- Confirmed the arms genuinely rotate: `ArmL_Bone` rest `(-0.977, 0, -0.211)` to posed
  `(-0.270, 0, -0.963)`, and the widest remaining vertex carries `ArmL_Bone = 1.00`.
- Silhouette renders confirm the arms hang and the sleeves are intact.
- Unity import: both FBX yield a SkinnedMeshRenderer with all seven contract bones and
  import settings matching `ClayHumanoid.fbx`.
- Play Mode: both dummies wander, their rigs deform, and their bones move in world space.
- Blast test: a rocket detonated on each knocked `AnimeGirlDummy` about 9 m and
  `HumanBaseDummy` about 10 m, both ending `stunned = True` with the full 5.00 s
  landing stun.
- Console clean; scene saves with `isDirty = false`, 22 roots, no stray objects,
  `Time.timeScale = 1`.
- Character census in the saved scene: 4 × ClayBody, 2 × ClayBodyV2, 1 × AnimeGirlBody,
  1 × HumanBaseBody.

## Not validated

- No performance profiling. `AnimeGirlDummy` is 126,768 triangles with six textured
  materials, about four times a clay character.
- Weapon holding was not tested on the new characters. `WeaponSocket` exists on the prefab
  but the socket position was authored for the clay proportions, so a held taser or club
  will probably sit wrong on these bodies.
- Deformation was only checked in a walk cycle, not in extreme stun poses.

## Open risks

- Seven bones with no elbows or knees makes detailed anatomy read stiff.
- The textured girl and grey mannequin clash visually with the flat clay characters.
- `REF-0003` / `REF-0004` have no recorded source or license — the download shipped no
  license file. Ask the user for the model page URLs before any release.
- `Assets/Models/Characters` is now 45 MB, mostly the girl's 4K source textures. Unity
  caps them at 2048 on import, but the source files stay large and there is still no Git.
- The arena still has no boundary.
- Another agent shares this editor. Play Mode ended unexpectedly twice during this task;
  every scripted spawn is guarded with `Application.isPlaying`.

## Suggested next action

Look at the two new characters in the editor and decide whether the style fits. If they
stay, the useful follow-ups are re-tuning `WeaponSocket` per character so weapons sit in
the hand, and deciding whether `TrainingDummy` should also be converted.
