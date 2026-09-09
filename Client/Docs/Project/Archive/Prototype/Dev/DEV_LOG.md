> ⚠️ **아카이브 — 프로토타입 기준 문서입니다.**
> 이 파일은 팀 저장소 이전의 단독 프로토타입 워크스페이스
> (`Assets/Scripts/`, `SampleScene.unity`)를 기준으로 작성됐습니다.
> **여기 적힌 파일 경로·클래스 이름은 현재 저장소에 존재하지 않을 수 있습니다.**
> 현재 상태는 `Client/Docs/Project/Dev/CURRENT_STATE.md`, 클라이언트 구조는
> `Client/Docs/`, 서버는 `Server/docs/`를 보십시오.
> 원본 위치: `specialized_project/ProjectDocs/` (2026-09-07 이관)

# Development Log

Append material changes in reverse chronological order. This is a human/AI-maintained
log, not an automatic filesystem watcher.

## 2026-09-02 (part 27)

> 팀 저장소 `S15P21D204/Client` 기준.

### 서드파티 팩 3종을 ThirdParty/ 아래로 이동

- `Assets/Synty/`(서브팩 4종, 696MB), `Assets/ithappy/`(44MB),
  `Assets/Town Music Pack Volume 2/`(218MB)가 Asset Store 기본 경로인 최상위에 풀려
  있어 규칙 3 위반 상태였습니다.
- `Assets/Game/Tools/Editor/ThirdPartyPackRelocator.cs` 신규 — `AssetDatabase.MoveAsset`
  기반 이동(GUID 유지), `Tools > Third Party`의 Dry Run/실행 2단 메뉴. 목적지가 이미
  있으면 실패하므로 Synty는 서브팩 단위로 쪼개 이동합니다.
- 사용자가 Unity에서 실행 — Dry Run 6/6, 실행 6/6, 실패 0, 빈 폴더 2개 자동 삭제.

### gitignore 보강

- 이 저장소의 무시 규칙은 `/Assets/ThirdParty/` 통짜가 아니라 팩 이름별이라, 이동 직후
  `ithappy`와 `Town Music Pack Volume 2`가 untracked로 노출됐습니다. 두 규칙 추가.
- 최상위 경로 규칙은 재임포트 방어용으로 유지(주석만 현재 사실에 맞게 갱신).

### 커밋하면 안 되는 부수 효과

- Synty 데모 씬이 PPv2를 참조해 `com.unity.postprocessing` 3.5.4가 manifest에 추가되고
  전 플랫폼에 `UNITY_POST_PROCESSING_STACK_V2` 심볼이 박혔습니다. URP 프로젝트이고 실제
  참조는 0건 — ARTnGAME 때와 같이 커밋 제외 대상입니다.
- `StartFont SDF.asset`의 대량 삭제 diff는 TMP Dynamic 폰트의 아틀라스 비우기이며
  손상이 아닙니다(소스 폰트 참조 유지, 런타임 재생성).

### 문서

- `Client/Docs/THIRD_PARTY_ASSETS.md`에 이동 절차 절을 신설하고 팩 목록을 갱신했습니다.

### 검증 한계

- Unity MCP 미연결 세션이라 Play Mode 검증은 하지 않았습니다. Editor.log 무오류,
  디스크 트리, `git status`/`git check-ignore`까지만 확인했습니다.

## 2026-08-31 (part 26)

> 팀 저장소 `S15P21D204` 기준.

### origin/develop 병합 (충돌 4건)

- `PaintingEasel`: 팀원 버전 채택(StopPainting에서 그림 생성 제거 — 제 teardown 수정보다
  근본적). 드로잉 모드 커서/공격 억제만 다시 얹음.
- `CanvasPainter`: 제 벡터 구조 유지 + 팀원의 이젤 밖 붓질(ExternalPaintingActive/SetCanvas/
  RequireComponent 제거) 이식. 이젤 없이 동작하도록 면·설정 어댑션과 ResolveCanvasOwner 추가.
- `TcpNetworkClient`/`AppCompositionRoot`: 팀원 디버그 스트림 + 제 heartbeat/상태이벤트/
  미등록패킷 카운터 양쪽 유지. 팩토리가 디버그 스트림을 받도록 확장.
- 검증: 테스트 78개 통과 / Play Mode에서 낮 이젤(멈춰도 그림 안 떨어짐)과 밤 보강 경로 확인 /
  사보타주 판정(내 그림 False, 남의 그림 True, 사보타주는 Undo 불가) 확인 / 콘솔 클린.
- 함정: 플레이 중 도메인 리로드가 나면 정적 필드와 PaintingSurface 런타임 상태가 초기화되어
  "그림은 보이는데 strokes=0"이 된다. 병합 회귀로 오인했다. 재진입하면 정상.

## 2026-08-31 (part 25)

> 팀 저장소 `S15P21D204/Client` 기준.

### Heartbeat 구현 (검토 권고 3번)

- `Ping`(1)/`Pong`(2) 패킷 신설, payload 없음. Ping은 sequence 1 이상, Pong이 같은 값 반환.
  `PACKET_SPEC.md` §1.6·§4·§6.1에 계약과 golden byte 추가.
- `HeartbeatOptions`(기본 5초/15초, Disabled). timeout <= interval이면 생성 거부.
- `TcpNetworkClient.TickHeartbeat`가 Pump에서 동작. 시간은 Stopwatch(timeScale 무관).
  실패는 백그라운드에서 플래그만 세우고 연결 종료는 Pump(메인 스레드)에서 한다.
- `NetworkErrorKind.HeartbeatTimeout` 추가. 설정은 ProjectConfig -> GameInstance ->
  AppCompositionRoot로 주입.
- **기본값은 꺼짐** — 서버가 Ping을 처리하기 전에 켜면 에코 서버가 Ping을 되돌려 보내
  응답 타입 불일치로 연결이 끊긴다. 테스트로 이 상태를 고정했다.
- 구현 중 발견: Pump 안에서 그냥 await하면 연속이 Unity SynchronizationContext에 실려
  프레임이 멈춘 동안 heartbeat도 멎는다. Task.Run으로 시작하도록 수정.
- 테스트 8개 + golden 2종 추가, 총 78개 통과.
- 주의: 컴파일 에러 상태에서 테스트가 한 번 "통과"했다(이전 어셈블리, 75개).
  refresh 후 콘솔 확인 없이 테스트를 돌리면 이런 일이 생긴다.

## 2026-08-31 (part 24)

> 팀 저장소 `S15P21D204/Client` 기준.

### 검토 §3.2~§3.5 정리 (문서-코드 불일치 4건)

- 3.2 가짜 null: 안전망 유지 + 자동 해제 시 경고 추가. 문서 §8.1 정정.
- 3.3 짝 없는 응답: 발행 유지 + 경고 추가(문서가 요구했으나 없던 부분). 문서 §9.1 정정.
- 3.4 미등록 ID: 연결당 64회 초과 시 프로토콜 불일치로 연결 종료. 문서 §7에 임계값 명시.
- 3.5 `ExamplePayload`/`ExamplePayloadCodec`/`LegacyExamplePayload` 삭제 —
  코드베이스에서 Little Endian 예외가 사라졌다. `NetworkTestEntryPoint`는 `LoginRequest`(900)를
  보내고 `LoginResponse`/`LoginRequest`(에코) 둘 다 구독하도록 갱신. 씬 바인딩 멤버는 유지.
- 테스트 4종 추가, 총 68개 통과.

## 2026-08-31 (part 23)

> 팀 저장소 `S15P21D204/Client` 기준.

### 연결 상태·오류 통지를 메인 스레드(Pump)로 통일 (검토 §3.1)

- `StateChanged`/`Faulted`가 전이한 스레드에서 그대로 발생하던 것을, 큐 제어 이벤트
  (`StateChangedEvent`/`FaultedEvent`)로 바꿔 `Pump`에서 발행하도록 수정.
- `EnqueueControl` 신설 — 제어 이벤트는 큐 상한을 우회한다(상한에 걸려 종료 통지가 버려지면
  클라이언트가 끊긴 줄 모른다).
- `Clear()`는 수신 메시지만 버린다(이전엔 미전달 상태 통지까지 삭제).
- 통지 발행을 try/catch로 격리 — 구독자 예외가 Pump의 catch에 걸려 연결을 끊는 것 방지.
- `State` 속성은 즉시 갱신 유지(통지만 지연).
- 회귀 테스트 `ConnectionEventThreadTests` 5개 추가. 총 64개 통과.
- **회귀 재현 확인**: 수정을 되돌리자 `Expected: 1 But was: 1462`로 실패(스레드풀에서 발생).

## 2026-08-31 (part 22)

> 팀 저장소 `S15P21D204` 기준.

### TCP 네트워크 모듈 재검증·검토

- `Client/Docs/TCPNetworks/` 두 문서(1,676줄)를 구현과 전수 대조. 결과는
  `Client/Docs/TCPNetworks/REVIEW_2026-08-31.md`.
- 문서 §16이 요구하는 미작성 테스트를 채움 — `PacketDecoderTests`(10) /
  `MessageDispatcherTests`(9) / `RequestLifecycleTests`(8) / 공용 `NetworkTestPump`.
  기존 골든·로그인 테스트와 합쳐 **59개 전부 통과.**
- 결함 수정 3건: ① `TcpTransport` 수신 루프가 필드 `_stream`을 직접 읽어 NRE로 조용히 죽고
  `Closed`도 안 나는 경로(→ 스트림을 인자로 캡처) ② 재연결마다 CTS 누수 ③ `NetworkWireLog`가
  payload 전체를 찍어 방 비밀번호가 평문으로 남던 문제(→ `IncludePayload` opt-in, 기본 헤더만).
- `PACKET_SPEC.md` §1.5 정정 — "payload 길이 불일치 시 연결 유지"로 적었으나 코드는 연결을
  끊는다. 설계 문서 §3.8과 코드가 맞으므로 명세를 고쳤다.
- 팀 판단 필요 6건 / 미구현 5건은 REVIEW 문서 §3·§5 참조. 가장 시급한 것은
  `StateChanged`가 전이한 스레드에서 발생하는 문제(문서는 메인 스레드 규정)와 Heartbeat 부재.

## 2026-08-31 (part 21)

> 팀 저장소 `S15P21D204/Client` 기준.

### 로그인 수직 슬라이스 (서버 대기 없이 규격대로 구현 + 실제 소켓 관통)

- `NetworkClientFactory` 신설 — 네트워크 조립을 `AppCompositionRoot`에서 분리. 앱과 테스트가
  같은 구성을 쓰게 되고, UIRoot/PrefabCatalog 없이도 클라이언트를 만들 수 있다.
- `UserSessionManager`(빈 스텁이었음) 구현 — 내 PlayerId·닉네임 보관, `IsMe()`, 연결 끊기면 초기화.
- `ProjectConfig`(빈 스텁이었음) 구현 — 서버 host/port(기본 10000)·연결/요청 timeout.
- `Features/Authentication/Runtime/LoginService.cs` 신설 — 닉네임 사전 검증, RequestAsync,
  결과 코드 → 도메인 `LoginResult` 변환, 세션 갱신. UI는 패킷을 모른다.
- `Tests/Editor/SpecCompliantTestServer.cs` 신설 — 명세만 보고 바이트를 직접 다루는 가짜 서버.
  클라 코덱을 쓰지 않으므로 "혼자 틀린 규격으로 일관되게 동작"하는 경우를 잡아낸다.
  응답을 헤더 중간에서 쪼개 보내는 모드 포함. 백엔드용 참조 구현으로 PACKET_SPEC §6.13에 명시.
- `Tests/Editor/LoginFlowTests.cs` 신설 — 실제 소켓 관통 9종(성공/바이트 일치/분할 수신/
  sequence 오매칭 방지/실패 코드/사전 검증/연결 끊김 시 세션 초기화/브로드캐스트/미등록 패킷).
- 테스트 32개 전부 통과(골든 23 + 로그인 9). 콘솔 클린.
- 미배선(의도): `LoginService`/`UserSessionManager`는 아직 `AppServices`에 등록하지 않았다 —
  로그인 화면을 만들 때 함께 붙인다.

## 2026-08-31 (part 20)

> 팀 저장소 `S15P21D204` 기준. 게임 런타임 코드 변경 없음(문서·테스트만).

### 패킷 명세서 v1과 golden byte 테스트

- 클라이언트가 Wire 계약의 원본을 갖기로 하고 `S15P21D204/PACKET_SPEC.md`를 신설했다.
  헤더 8바이트(size/packetId/sequence, Little Endian), sequence 규칙, 문자열·bool·enum 규칙,
  오류 처리, 실패 응답 규칙, 패킷 26종 offset 표, 결과 코드, 서버 변경 요청, golden byte 12종.
- **헤더 불일치 발견**: 클라 8바이트 vs 서버 4바이트(`ServerCore/TCPPacketHeader.h`).
  08-28 13:34 클라가 서버 계약에 맞춘 뒤 13:39 서버가 헤더를 4바이트로 바꾸면서 어긋났다.
  payload는 26개 전부 일치하므로 서버는 헤더 struct와 static_assert(+4)만 고치면 된다.
- `Client/Assets/Game/Tests/Editor/PacketGoldenTests.cs` 신설 — 23개 전부 통과.
  golden byte, 분할 수신, 병합 수신, UTF-8 바이트 길이, 잘못된 size, 미등록 패킷, 전수 왕복.
  프로젝트의 첫 자동 테스트다. asmdef가 Assembly-CSharp을 참조할 수 없어 `Tests/Editor`에 두어
  Assembly-CSharp-Editor로 컴파일되게 했다.
- 폐기 표시: `TCPNetworkStructure.md` §5(24바이트 LIRI/Big Endian),
  `CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md` §1 → `PACKET_SPEC.md`로 통합.

## 2026-08-31 (part 19)

> 이하 작업은 원본 프로토타입이 아니라 팀 저장소 `S15P21D204/Client`(LIRI) 기준입니다.

### 드로잉을 벡터 스트로크 구조로 재작성 (P0-1)

- 완전판 §2.1이 "스트로크 리스트(벡터), 래스터 미저장"을 못박고 동기화·Undo 필터링·
  사보타주 판정·재접속 복구가 전부 이 구조에 의존한다고 적었으나, Client 구현은 붓질마다
  구체 GameObject(PaintStamp)를 붙이는 방식이었다. 멀티플레이의 선행 조건이라 최우선으로
  갈아엎었다.
- 새 파일: `PaintStroke.cs`(벡터 붓질 1개), `StrokeRasterizer.cs`(픽셀 래스터화 순수 함수),
  `PaintingSurface.cs`(캔버스 원본 + 텍스처 재생성), `Config/DrawingConfig.cs`,
  `eBrushType.cs`.
- 도구 사양 구현: 브러쉬 3종(일반/스프레이/스테디 펜), 휠 굵기 조절(스트로크 단위 고정),
  고정 팔레트 8색, 지우개, 소유권 분리 Undo(사보타주 스트로크 제외), 이젤 진입 시 전용
  모드(커서 락 해제 + 기본 공격 억제).
- 남의 이젤에 그린 붓질은 `IsSabotage`로 기록되어 Undo 대상에서 빠진다 — 완전판
  §2.1/§2.2.1-A가 요구하는 판정의 데이터 토대다(밤 덧칠 상호작용 자체는 아직 없음).
- `UI_MorningReview`: 전용 카메라 + RenderTexture 경로를 제거하고 캔버스 텍스처를 직접
  표시. part 18에서 미해결로 남겼던 "미리보기에 붓질이 안 보임" 문제가 이 변경으로 사라졌다.
- `MatchDirector.ScorePainting`: PaintStamp 개수 → 칠한 픽셀 비율(CoverageRatio) 기준.
- `DrawingSliceBootstrap`: 라이벌 테스트 그림도 같은 스트로크 API로 생성. 이젤 소유주
  라벨을 스테이션별 실제 참가자로 배정.
- 기존 프리팹 버그: `PF_PaintingStation`에 `CanvasPainter`가 같은 오브젝트에 2개. 스트로크
  구조에서는 클릭 1회가 2개 스트로크로 쪼개지므로 코드에서 첫 번째만 살리도록 방어했다.
  프리팹 정리는 에디터 작업으로 남았다.
- 검증(에디터 실측): 컴파일 오류 0개·콘솔 클린 / 텍스처 렌더와 월드 렌더가 일치(좌우 반전
  없음) / UV 매핑 수치 확인 / Undo 소유권 분리와 사보타주 제외 동작 / 지우개 동작 /
  실제 카메라 레이 + 마우스 좌표로 드래그 스트로크 확정 / 아침 평가 화면에 붓질 정상 렌더
  (part 18 미해결 버그 해소) / 3라운드 루프 정산까지 진행.
- 검증하지 못한 것: `wasPressedThisFrame` 누름 엣지 한 줄(툴 호출 사이 프레임 타이밍상
  자동 재현 불가). 그 아래 경로는 실제 함수로 전부 태워 확인했다.
- 검증 중 발견·수정: 그리는 도중 플레이 모드를 끄면 `OnDisable → StopPainting →
  FinishPainting`이 씬 teardown 중에 GameObject를 만들어 Unity가 거절하던 문제
  (`StopPainting(bool producePainting)`로 분리). 재현 조건으로 재테스트해 해소 확인.
- 함께 정리: `PF_PaintingStation` 중복 `CanvasPainter` 제거(2→1), `DrawingConfig.asset`
  생성 후 `InGameEntryPoint`에 연결, `UI_MorningReview.prefab`의 그림 영역을 224×290으로
  조정(실제 비율이 보이게 되면서 제목·버튼과 겹쳤다).

## 2026-08-27 (part 17)

> 이하 작업은 원본 프로토타입이 아니라 팀 저장소 `S15P21D204/Client`(LIRI) 기준입니다.

### 매치 골격: 점수 누적, 라운드 종료, 승패 판정

- 사용자가 "게임의 기본 틀"을 잡자고 해서, 범위를 세 갈래(매치 골격 / 밀레스톤 4 아침
  평가 UI / 아키텍처 정리)로 제시하고 **매치 골격 먼저**를 선택받았습니다.
- 새 `Features/Match/Runtime/MatchParticipant.cs` — 참가자 1명의 식별자·표시명·누적
  점수·라운드별 점수·도둑질 횟수.
- 새 `Features/Match/Runtime/MatchDirector.cs` — 참가자 4명 명단, 라운드 정산, 순위와
  우승자 판정. `PhaseController`가 소유하는 평범한 C# 객체다(static이면 플레이 모드를
  다시 시작해도 점수가 남는다).
- 완전판 §3 소유권 규칙 구현: 점수는 "밤이 끝난 시점에 그림이 있던 집의 주인"에게
  귀속되고 도둑맞은 그림은 100% 도둑 몫. 어느 집에도 없는 그림은 §7.2대로 무득점.
- `PhaseController`: 라운드 한계(기본 3), 밤 종료 시 정산, 아침 종료 시 그 라운드 그림
  전부 폐기(§3), 마지막 아침 이후 `IsMatchOver`로 타이머·페이즈 전환 정지. 동점은
  §7.2의 MVP 대체안(마지막 라운드 점수 → 도둑질 횟수)으로 판정 — 데스매치는 밀레스톤 6.
- 집 4채에 실제 소유주 배정. 이전엔 3채가 주인 없음(`""`)이라 그 집 그림이 아무에게도
  정산되지 않아 매치가 성립하지 않았다. 깃발 색으로 내 집(초록)/라이벌 집(파랑) 구분.
- `DrawingSliceBootstrap.EnsureRivalPaintings()` — 라이벌 3명은 그림을 그리지 않는데
  그림은 아침마다 폐기되므로, 낮이 끝날 때마다 빈 집을 채워 2라운드 이후에도 훔칠
  대상이 있게 한다. 멀티플레이가 붙으면 사라질 테스트 픽스처.
- 임시 자동 채점: 캔버스의 `PaintStamp` 수를 0~10점으로 환산(40자국 = 만점). 실제 상호
  평가(0~10점 + 한줄평)는 밀레스톤 4.
- 버그 수정: `House.ReceivePainting`이 이미 kinematic인 그림(다른 집에 전시 중이던
  그림)을 받을 때 속도를 대입해 Unity 경고를 찍던 문제 — 기존 가드 패턴으로 수정.
- 테스트 방법론: 에디터가 포커스를 잃으면 게임 루프가 멈춰 `Destroy()`가 완료되지 않고
  "폐기 안 되는 버그"처럼 보인다. 플레이 진입 직후 `Application.runInBackground = true`
  한 줄로 해결됨(frame 2 고정 → 599 진행 확인).
- Live 검증: 실제 프레임이 도는 상태에서 3라운드 완주 — 도둑질로 10점 전액 이전,
  원작자 0점, 라운드별 그림 폐기·재생성, 매치 종료·우승자 판정·종료 후 페이즈 정지까지
  전부 확인. 콘솔 클린.
- 미완: HUD는 여전히 `OnGUI` 프로토타입 UI. 실제 평가 입력 UI는 밀레스톤 4.

## 2026-08-26 (part 16)

### SSketch build order milestone 3: theft, alarm, and thief detection

- Before implementing, asked the user to resolve the two judgment calls 완전판 §7.1
  itself flags as undecided: (1) report/catch condition — stun-only vs. stun-or-knockback
  (chose: both, since rank-inverted item odds would otherwise hand weak players
  uncatchable theft items); (2) drop-on-disrupt behavior — always/probabilistic/only-on-
  catch (chose: always). Also asked whether to add test fixtures given there's still no
  second player to steal from (chose: yes, place 2-3 test paintings in the unowned
  houses).
- `DummyInteraction`'s F-grab now branches: grabbing a `Painting` not owned by "Player"
  requires holding F for `stealHoldDuration` (1s, counting down in the prompt) instead of
  a tap; completing it calls the same `TryGrab()` every `Carryable` uses and raises a
  break-in `AlarmToast`. New static `IsCarryingPainting` drives a movement-speed penalty
  (`PlayerController`, 0.9× — 완전판's own 10%-slower placeholder) and an item-use lock
  (`BazookaWeapon`/`HitscanGun`/`PickupStunWeapon`, alongside the existing
  `PaintingEasel.AnyPaintingActive` check). New `Painting.StolenHoldSeconds` accumulates
  while held by a non-owner, reset only on a genuine return to its own owner's house;
  `DummyInteraction.CheckCarryDisruption` edge-triggers on the carrier's own
  `IsStunned`/`IsPhysicsTumbling` to always drop, and additionally raise a "Caught!" toast
  if the cumulative hold had crossed the 2s threshold. New `Assets/Scripts/Environment/AlarmToast.cs`
  (self-initializing singleton) for both toasts — single-player stand-in showing on the
  current player's own screen rather than a real recipient's.
- New `KeyArtVillageStagingBuilder.PlaceTestPaintings`: drops one pre-painted `Painting`
  into each of the 3 unowned houses (named/owned after the cottage, e.g. "Cottage_North")
  so the whole theft flow is playable right now, without changing the house's own
  `ownerLabel` (stays empty — these are test fixtures, not a real assignment, preserving
  milestone 1's grey "unowned" flag).
- **Two real bugs found while wiring this up, both fixed**:
  1. `House.ReceivePainting` crashed with `UnassignedReferenceException` on `displaySlot`
     when `PlaceTestPaintings` called it on a freshly-`AddComponent`'d `House` in Edit
     mode — the same Edit-mode-`Awake`-doesn't-run quirk from milestone 1, now with a
     concrete failure instead of just a caveat. Fixed by extracting `Awake`'s body into
     `EnsureInitialized()`, called from every public entry point. Doing this safely
     needed a second fix: a plain `bool` guard field isn't serialized and would reset
     every recompile, silently duplicating the trigger collider/flag on the next
     auto-stage re-run — switched the guard to checking whether the `SphereCollider`
     already exists (real persistent state), and separately re-links `flagRenderer` on
     every call so `SetOwner`'s color update keeps working post-recompile even when the
     rest of setup is skipped.
  2. `BazookaWeapon.PickUp` was missing the "don't set velocity on an already-kinematic
     body" guard `PickupStunWeapon`/`HitscanGun` already had — caught live via an actual
     "Setting linear velocity of a kinematic body is not supported" console warning
     during testing (not by inspection), fixed to match.
- **New testing-methodology finding**: a sustained multi-frame key **hold** (not a single
  tap) can't be reliably simulated via MCP `execute_code` across separate tool calls —
  `Keyboard.current.fKey.isPressed` reverted to false almost immediately after being
  queued, in every careful retry, despite confirming real frames kept advancing
  (`Time.frameCount` jumped by hundreds during the same wait). Worked around by driving
  the real private `DummyInteraction.HandleNotHolding(bool, bool)` directly via
  reflection in a tight loop within one call — still the actual production method — which
  correctly reproduced the exact 1s threshold (170 iterations × ~0.0053s `Time.deltaTime`)
  and triggered the grab + alarm exactly as designed.
- **Live-verified in Play Mode, full steal→disrupt→caught cycle, twice**: stole a test
  painting (hold-timer driven directly per the above), confirmed the break-in alarm; then
  stunned the player while carrying and confirmed the unconditional drop plus the
  "Caught!" alarm with `StolenHoldSeconds` well past the 2s threshold. Repeated the full
  cycle a second time on a different test painting with a completely clean console (zero
  errors/warnings) after the two bug fixes above. The specific "disrupted *under* 2s →
  drops silently, no catch" branch wasn't empirically isolated (harness overhead kept
  pushing the accumulated time well past 2s before a disrupt could be applied in time) —
  verified by reading the simple, unambiguous conditional instead.

Files changed: `Assets/Scripts/DummyInteraction.cs`, `Assets/Scripts/Environment/Painting.cs`,
`Assets/Scripts/Environment/House.cs`, `Assets/Scripts/Environment/AlarmToast.cs` (new),
`Assets/Scripts/PlayerController.cs`, `Assets/Scripts/BazookaWeapon.cs`,
`Assets/Scripts/Combat/HitscanGun.cs`, `Assets/Scripts/PickupStunWeapon.cs`,
`Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`, `Client/Docs/Project/Design/GAMEPLAY_SPEC.md`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 15)

### SSketch build order milestone 2: a real timed day/night/morning phase cycle

- User: "진행" (continue), confirming to move straight to build order item 2 after
  milestone 1 landed.
- New `Assets/Scripts/Environment/PhaseController.cs`: self-initializing singleton (same
  pattern as `InteractionPromptManager`, deliberately not placed by the editor staging
  tool since it must tick from scene start regardless of whether that tool ran this
  session). Cycles Day → Night → Morning → Day, each phase's length
  `ratio * baseSecondsPerRatioUnit` per 완전판 §7.3's own formula (ratio 2:3:1, base 60s
  — both still the design doc's own placeholder values).
- `PaintingEasel.CanInteract` gained a Day-phase requirement on top of its existing
  day/night ownership check — drawing is day-only now, not always-available.
- **Implemented 완전판's actual automatic day-end rule**, not just milestone 1's manual
  interim: `PhaseController.EndDayPhase` force-finishes any open painting session
  (`PaintingEasel.ForceFinishIfPainting`, new) and sweeps every `Painting` straight to its
  owner's `House` (`House.ReceivePainting`, made public; matched via new
  `House.FindByOwner`), teleporting directly rather than requiring it to physically reach
  the door — correct per the design doc's wording, which describes an automatic transfer,
  not a delivery the player has to walk through a trigger zone for. A painting already
  carried home manually during the day is a no-op.
- `DayNightController` is now driven by `PhaseController.SyncDayNightController`
  (`IsNight` true only during Night; Morning uses Day lighting) instead of being toggled
  directly; its own `OnGUI` display was removed, superseded by `PhaseController`'s.
  `DayNightButton.Press()` now calls `PhaseController.AdvancePhase()` (a manual
  skip-to-next-phase override sitting on top of the real timer) instead of
  `DayNightController.Toggle()`, and its prompt names the actual next phase via new
  `PhaseController.PeekNextPhaseLabel()`.
- Visible progress: a persistent top-centre HUD shows `Round N · <Phase> · MM:SS`,
  colour-coded per phase; Morning's label honestly says "not implemented yet" since
  there's no review UI behind it (milestone 4).
- **Live-verified the actual transition logic in Play Mode**, not just timer arithmetic:
  confirmed Day starts at round 1/120s with drawing enabled; started and deliberately
  left a painting session open; called `AdvancePhase()` to simulate the timer expiring —
  confirmed the open session force-finished, exactly one `Painting` was created, and it
  was immediately teleported to the player's house at the exact display slot, with the
  phase itself correctly flipping to Night (180s, lighting synced, drawing now blocked
  even at the owned station). Advanced twice more (Morning: 60s, day lighting; back to
  Day: round incremented to 2, drawing re-enabled) and confirmed `DayNightButton.Press()`
  triggers the same skip with the correct next-phase label. Console clean throughout.

Files changed: `Assets/Scripts/Environment/PhaseController.cs` (new),
`Assets/Scripts/Environment/PaintingEasel.cs`, `Assets/Scripts/Environment/House.cs`,
`Assets/Scripts/Environment/DayNightController.cs`, `Assets/Scripts/Environment/DayNightButton.cs`,
`Client/Docs/Project/Design/GAMEPLAY_SPEC.md`, `Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 14)

### SSketch build order milestone 1: paintings as real carryable objects, houses with delivery

- User: "하나 하나씩 순서대로 진행 가능해? 일단 보여지는거 부터 구현이 전부 되었으면 좋겠어. 문서를 무조건
  참조해서 요구사항에 따라 진행." (go through the roadmap one by one, visible stuff first,
  strictly follow the document). Started on `GAMEPLAY_SPEC.md`'s build order item 1.
- **`PhysicsDummy` renamed to `Carryable`** (`Assets/Scripts/Carryable.cs`, `mv`'d together
  with its `.meta` to preserve the GUID so existing dummy prefabs keep resolving the same
  component) and gained an `IsHeld` bool, set by `DummyInteraction`. `DummyInteraction`
  itself (grab/carry/push/throw, F/Q/R) was generalized from "grabs the nearest
  `PhysicsDummy`" to "grabs the nearest `Carryable`" — internal field/method names
  (`heldCarryable`, `FindNearestCarryable`) updated to match, class/file name left alone.
  This means a `Painting` is grabbed/carried/thrown through the *exact* same code path
  the wandering dummies already used, not a second carry system — and it's also what
  milestone 3's night-phase theft interaction will reuse.
- New `Assets/Scripts/Environment/Painting.cs`: `CanvasPainter.FinishPainting` (called
  from `PaintingEasel.StopPainting`) lifts the easel's current `CanvasFrame`/`Canvas`
  (with whatever's stamped on it — a blank canvas is a valid Painting, per 완전판's
  explicit "백지 전략" allowance) into a standalone `Painting (<owner>)` object with its
  own `Rigidbody`/`BoxCollider`/`Carryable`, pops it off the easel with a small impulse,
  and rebuilds a fresh blank canvas in the easel's `CanvasPivot` (repointing
  `CanvasPainter.canvas`) so the station is immediately paintable again. Explicitly an
  **interim trigger** — 완전판's actual rule is paintings move home automatically at day's
  end, which needs milestone 2 (phase timer) that doesn't exist yet.
- New `Assets/Scripts/Environment/House.cs`, attached to each of the 4 cottages by a new
  `KeyArtVillageStagingBuilder.AssignHouses` step (added to `Stage()`, idempotent —
  reuses an existing `House` rather than duplicating). Whichever cottage shares
  `PaintingStation_1`'s direction from the arena centre is marked the player's house; the
  other three stay unowned for future player slots. Each `House` builds its own dedicated
  `SphereCollider` trigger (radius 4, just outside the door) and a small coloured flag
  (green=owned/grey=unowned, built the same runtime-material way `CanvasPainter`'s stamps
  are) — **deliberately never reusing the cottage's existing solid wall `BoxCollider`**,
  since flipping that to a trigger would silently make the walls non-solid. A resting,
  non-`IsHeld` `Painting` inside the zone snaps to a `displaySlot` and is marked
  delivered; picking it back up clears that the next real frame.
- **Caught a real Unity Edit-mode quirk while verifying, not by guessing**: added a
  throwaway test `GameObject` and called `AddComponent<House>()` on it from an Edit-mode
  `execute_code` call — zero children, zero extra components appeared, meaning
  `House.Awake()` never ran. Confirmed it runs fine the instant Play Mode starts (Unity's
  own Awake pass covers everything active in the scene). No code fix needed — just don't
  expect to see a freshly-`AddComponent`'d object's `Awake()` side effects by inspecting
  the scene in Edit mode; check in Play Mode or after an actual scene reload.
- **Live-verified the full loop in Play Mode, found and fixed two real bugs along the
  way** (not just the happy path): painted two stamps at `PaintingStation_1`, stopped
  painting (exactly one `Painting` created, easel got a fresh empty canvas), grabbed it,
  carried it to the player's house (`Cottage_East`), dropped it — confirmed it landed
  exactly on `displaySlot` and `CurrentHouse` was set — then re-grabbed the now-displayed
  painting to check theft-readiness. Bug 1: `House.Deliver` set the transform position
  but left the Rigidbody non-kinematic, so gravity pulled the painting straight back off
  the slot the very next physics step — fixed by making a delivered painting kinematic
  (`DummyInteraction.TryGrab` already sets `isKinematic` itself on grab regardless of
  prior state, so this doesn't block a later theft grab). Bug 2: re-grabbing that
  already-kinematic painting logged a Unity warning from setting velocity on a kinematic
  body — fixed by only clearing velocity when not already kinematic, the same guard
  `PickupStunWeapon.Start()` already uses elsewhere in this codebase. Final full-loop
  re-run: completely clean console, zero warnings.
- Also caught and fixed a doc-accuracy mistake made in part 13's own `GAMEPLAY_SPEC.md`
  rewrite: it claimed the 4 cottages had "working doors (`HouseDoor`)" — checking live
  showed `HouseDoor` was never actually attached to them (their `Door` child is static
  decoration). Corrected in both `GAMEPLAY_SPEC.md` and `CURRENT_STATE.md`.
- Marked build-order item 1 done in `GAMEPLAY_SPEC.md`, refreshed its "Current prototype
  foundation" list to match.

Files changed: `Assets/Scripts/Carryable.cs` (renamed from `PhysicsDummy.cs`),
`Assets/Scripts/DummyInteraction.cs`, `Assets/Scripts/Environment/Painting.cs` (new),
`Assets/Scripts/Environment/House.cs` (new), `Assets/Scripts/Environment/CanvasPainter.cs`,
`Assets/Scripts/Environment/PaintingEasel.cs`, `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`,
`Client/Docs/Project/Design/GAMEPLAY_SPEC.md`, `Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 13)

### Read the complete SSketch design document and set a recommended build order

- User moved `[완전판] SSketch — 게임 기획서.docx`/`.md` (a far more complete design pass
  than the 2026-08-21 planning record) from Downloads into `Client/Docs/Project/Design/`, then
  asked to read it and decide the direction ("저거를 읽고 방향을 정해줘").
- Read the full `.md` version (24KB, all 8 sections: overview, day/night/morning system
  detail, scoring, item roster, thief-penalty roster, exceptions table, the document's
  own list of unresolved judgment calls, and its own missing-section priority list).
- Rewrote `Client/Docs/Project/Design/GAMEPLAY_SPEC.md` from the ground up against this new
  source (previously sourced from the much shorter 8/21 record): full day/night/morning
  mechanics, the item table, the penalty/odds table, and a **new "Recommended build
  order" section** — the actual decision the user asked for.
- **The decision**: build the whole day→night→morning loop single-player first, against
  the existing sandbox infrastructure, and treat actual multiplayer netcode as a later,
  separate initiative — the reasoning being that networking an unproven loop is how
  prototypes stall, and nothing else in the design is testable without the loop existing
  first regardless of network layer. Milestone order: (1) paintings as real
  ownable/carryable objects + houses as owned property — reusing `DummyInteraction`'s
  carry pattern and the existing 4 `HouseDoor` cottages; (2) a real timed
  day/night/morning phase controller replacing `DayNightController`'s manual toggle;
  (3) theft/alarm/thief-detection; (4) morning peer review UI and scoring; (5) item
  drafting (rank-inverted 3-choice, mapping existing weapons where they fit) and night
  anonymity; (6) caught-thief penalties/QTE locks/deathmatch tiebreaker, deliberately
  last since the source document itself flags jail odds and full deathmatch scope as
  MVP-risk items; (7) multiplayer networking, once (1)-(6) are proven fun.
- Also mapped which existing systems are direct reuse candidates for this roadmap:
  `CanvasPainter`/`PaintingEasel` → the day drawing tool and station,
  `DummyInteraction`'s grab/carry → the theft-carry mechanic,
  `PickupStunWeapon`/`BazookaWeapon`/`HitscanGun` → the item roster (taser→전기충격기,
  bazooka→로켓런처, rifle→권총/스턴건 stand-in), `HouseDoor`/the 4 cottages → player
  houses, `InteractionPromptManager`/`HeldItemUtility` → general infra any new
  interactable (locks, jail, paintings) can plug into without reinventing it,
  `DayNightController` → the base for the real phase controller.
- Updated `PROJECT_OVERVIEW.md` (source links, trimmed/refreshed "Immediate product
  questions" now that the new document resolved most of the old list) and `README.md`
  (added the new document as the primary design link) to match. Updated
  `CURRENT_STATE.md`'s "Next recommended milestone" to point at the new roadmap instead
  of its previous generic, now-partly-stale list (three of its five old items were
  already done: weapon-swap, prompt layer, stun-only combat).

Files changed: `Client/Docs/Project/Design/GAMEPLAY_SPEC.md`, `Client/Docs/Project/PROJECT_OVERVIEW.md`,
`Client/Docs/Project/README.md`, `Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 12)

### Picking up a new weapon now swaps out whatever's already held

- User: "이거 다른 아이템 위에 갔을때, 이미 아이템을 들고 있더라도 잡기 누르면 그 아이템을 주울수 있게 변경,
  기존 아이템은 떨어트리고" (standing over another item, let E pick it up even while already
  holding something, dropping the old one). Previously each of `BazookaWeapon.PickUp`,
  `HitscanGun.PickUp`, `PickupStunWeapon.TryPickUp` independently checked both
  `WeaponSocket` and `ShoulderR/MeleeWeaponSocket` and silently `return`ed if either was
  occupied — no feedback, just nothing happening.
- New `Assets/Scripts/HeldItemUtility.cs`: `IHeldItem` interface with `Drop()`,
  implemented by all three pickup scripts (their `Drop()`/`Drop()`/`Drop()` methods
  changed from `private` to `public` to satisfy it — no behavior change to the methods
  themselves). `HeldItemUtility.DropCurrentlyHeld(Transform player)` finds whichever
  `IHeldItem` occupies either socket (`GetComponentInChildren<IHeldItem>()`) and calls its
  `Drop()`. Each pickup method now calls this unconditionally instead of the old
  early-return guards, right before parenting itself into its own socket.
- **Live-verified via the real pickup methods** (reflection-invoked `PickUp`/`TryPickUp`,
  not a reimplementation): chained four pickups in sequence — bazooka, then rifle (main→
  main swap), then taser (main→melee swap), then club (melee→melee swap) — confirming
  after each step that the previous item's `held` flag flipped false and its transform
  unparented (dropped), while the new item became `held=true` and parented into its
  socket. All three socket-crossing combinations confirmed working. Console clean;
  cleaned up (dropped the final held item) before exiting Play Mode.

Files changed: `Assets/Scripts/HeldItemUtility.cs` (new), `Assets/Scripts/BazookaWeapon.cs`,
`Assets/Scripts/Combat/HitscanGun.cs`, `Assets/Scripts/PickupStunWeapon.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 11)

### Unified interaction prompts: name the item, show only the closest one when ranges overlap

- User: "상호작용을 할때, 무슨 아이템에 상호작용이 떳다는것도 표시해주고, 여러가지가 겹쳤을경우 가장 가까운
  하나만 뜨게 해 줄 수 있어?" (when interacting, also show which item the prompt is for, and
  when several overlap, only show the closest one).
- Surveyed every script drawing an `OnGUI` "E : do X"-style proximity prompt:
  `BazookaWeapon`, `HitscanGun`, `PickupStunWeapon` (taser/club), `PaintingEasel`,
  `DayNightButton`, `NukeButton`, `HouseDoor`, `DummyInteraction`. All but
  `DummyInteraction` already named their item in the label; `DummyInteraction`'s "F : Grab"
  didn't say which dummy, fixed to `"F : Grab " + dummy.gameObject.name`.
- New `Assets/Scripts/InteractionPromptManager.cs`: a self-initializing singleton (creates
  its own GameObject on first access, no scene placement needed — unlike
  `DayNightController`, which only exists once the key-art staging tool has run, and
  weapons/doors/dummies need this regardless of that). `Offer(label, distance, color?)` is
  called once per frame by each interactable's own `Update()` while in range; only the
  smallest-distance offer actually gets drawn, keyed off `Time.frameCount` so a frame
  nothing offers correctly shows nothing without an explicit reset step.
- Converted all eight scripts above: each now calls `Offer()` instead of drawing its own
  "in range, not yet interacting" box. Deliberately left each script's own
  **active-state** control bar (held weapon controls, painting's color/click controls, a
  held dummy's drop/throw controls) drawing independently — those reflect current state,
  not proximity, so they were never really part of the "which nearby prompt wins"
  problem. Preserved the two places color mattered:
  `PaintingEasel`'s "Not your painting" red-orange tint, `NukeButton`'s ready-vs-recharging
  distinction — `Offer()` gained an optional `Color?` parameter for this.
- **Live-verified in Play Mode with genuinely overlapping ranges**, not a contrived
  single-item test: measured real distances and confirmed at least three separate
  real overlaps all resolved to the correct closest interactable — two adjacent painting
  stations, a weapon pickup that happened to be very close, and `TrainingDummy` all took
  turns "winning" against a painting station as positions/measurements changed, always
  matching whichever was numerically closest. Checked the manager's internal state via
  reflection after real frames ran (not just reading code). Console clean; test-only
  position changes never persisted (Play Mode).

Files changed: `Assets/Scripts/InteractionPromptManager.cs` (new),
`Assets/Scripts/BazookaWeapon.cs`, `Assets/Scripts/Combat/HitscanGun.cs`,
`Assets/Scripts/PickupStunWeapon.cs`, `Assets/Scripts/Environment/PaintingEasel.cs`,
`Assets/Scripts/Environment/DayNightButton.cs`, `Assets/Scripts/Combat/NukeButton.cs`,
`Assets/Scripts/Environment/HouseDoor.cs`, `Assets/Scripts/DummyInteraction.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 10)

### Third person now aims/looks via continuous mouse movement, matching first person

- User asked directly: "혹시 마우스가 움직이는대로 조준하고 화면 전환이 되는건 힘들어?" (is it hard
  to have aiming and view turning follow mouse movement). Flagged before implementing that
  this reverses an explicit earlier design decision (2026-08-25 parts 2-3: camera orbit
  deliberately decoupled from WASD, changed only via holding middle mouse, so plain
  turning never spins the camera) — user confirmed to proceed.
- `CameraPerspectiveController.Update()`: removed the `freeLookHeld` (middle-mouse) gate
  around the third-person branch — mouse delta now updates `thirdPersonYaw`/
  `thirdPersonPitch` unconditionally, the same way the first-person branch already
  updated `yaw`/`pitch`. Cursor lock/visibility not toggled per-frame anymore either:
  `SetFirstPerson` now always locks and hides the cursor regardless of which mode it's
  switching to (both modes drive look via mouse now), and `Awake` locks it immediately at
  startup too, since the scene starts in third person before `SetFirstPerson` is ever
  called. The centred "+" reticle in `OnGUI` is shown in both modes now instead of just
  first person.
- `WeaponAiming.GetAimScreenPoint()`/`TryResolveAimPoint()` dropped their `firstPerson`
  bool parameter entirely — with cursor-position aiming gone, there's no behavioral
  difference left between the two view modes to switch on; both always aim through
  screen centre. Updated the three call sites (`BazookaWeapon.Fire`,
  `HitscanGun.ResolveDirection`, `CanvasPainter.TryGetCanvasHit`) to match, and removed
  `BazookaWeapon`'s now-redundant `DrawThirdPersonCrosshair()` (drew a marker at the old
  cursor aim point) and its `IsFirstPerson(Camera)` helper, both now unused.
  `ResolveLaunchDirection` (the third-person camera-to-muzzle parallax fallback from part
  8) is untouched — that was always about the camera's position relative to the muzzle,
  never about cursor vs. screen-centre, so it still applies exactly the same way.
- **Live-verified**: cursor confirmed `Locked`/hidden in third person immediately at Play
  Mode start with no button held (previously `None`/visible until middle-mouse held).
  `GetAimScreenPoint()` confirmed to return the exact screen centre. A bazooka shot fired
  through the real `Fire()` method landed at exactly 0.00° from `Camera.main.transform.forward`
  when every value was read within one atomic call.
- **Test methodology note, not a bug**: an earlier attempt at this same measurement,
  split across two separate `execute_code` calls, showed a spurious ~22° mismatch between
  `Camera.main.transform.forward` and `ScreenPointToRay(screenCentre).direction` — traced
  to `Screen.width`/`Screen.height` themselves reading different values between the two
  calls (2560x1440 vs. an unrelated smaller size), i.e. the live Editor's Game view was
  being resized during testing. Re-measuring everything atomically within a single call
  eliminated the discrepancy entirely (0.00°). Recorded so a future session doesn't chase
  this as a projection/camera bug — check for `Screen.width`/`height` instability first if
  a similar cross-call geometry mismatch ever shows up again.
- **Not verified**: the continuous mouse-delta-driven rotation itself couldn't be
  puppeted through MCP `execute_code` — queuing a mouse delta event and calling
  `InputSystem.Update()` from outside Unity's own player loop consumes the delta before
  the next real frame's `Update()` reads it (same class of limitation as the E-key test in
  part 4, now confirmed for delta-style controls too, not just button state). Verified the
  logic by reading the compiled `Update()` method instead, which now mirrors the
  already-proven first-person yaw/pitch code exactly. Someone should still move the mouse
  in third person by hand next session and confirm it feels right.

Files changed: `Assets/Scripts/CameraPerspectiveController.cs`,
`Assets/Scripts/Combat/WeaponAiming.cs`, `Assets/Scripts/BazookaWeapon.cs`,
`Assets/Scripts/Combat/HitscanGun.cs`, `Assets/Scripts/Environment/CanvasPainter.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`,
`Client/Docs/Project/Technical/GAMEPLAY_SYSTEMS.md`, `Client/Docs/Project/Technical/CONTROLS_AND_VALIDATION.md`.

## 2026-08-26 (part 9)

### Fixed first-person shots going wildly to one side while backpedaling (body yaw wasn't locked to the camera)

- User: "혹시 뒤로 달리면서 1인칭 상태에서 발사하면 전혀 엉뚱하게 왼쪽으로만 가는데 원인이 뭘까." Different
  bug from part 8's third-person camera-parallax fix — this one is first-person-specific
  and part 8's `ResolveLaunchDirection` fallback (35° threshold) doesn't catch it.
- Investigated by reading `PlayerController.cs` and `CameraPerspectiveController.cs`
  together: in first person, `CameraPerspectiveController.LateUpdate` sets the camera's
  own rotation directly from accumulated mouse yaw/pitch, completely independent of the
  player body's actual `transform.rotation`. Meanwhile `PlayerController.FixedUpdate`
  unconditionally rotated the **body** toward `moveDir` (camera-relative movement
  direction) in both view modes — correct for third person (explicitly decoupled from
  camera on purpose, see 2026-08-25 part 3), but the held weapon's muzzle is parented to
  that same body, not the camera. Pressing S (backward) while looking forward sets
  `moveDir = -camera.forward`, so the body slerps to face 180° away from where the camera
  looks — invisible on screen (camera unaffected) but the muzzle swings right along with
  the body.
- Quantified live in Play Mode: positioned a temporary wall 4m ahead (`Physics.SyncTransforms()`
  needed after creating it, or the same-frame raycast misses it), then fired via a direct
  reflection call to `BazookaWeapon.Fire()` across a body-yaw sweep (0° through 315°) while
  the camera stayed fixed facing forward. Deviation from the crosshair peaked at **~24° at
  yaw 45°**, and every yaw from 0° to 135° landed on the *same side* (negative world X,
  i.e. consistently left in this test's coordinate frame) before crossing over past 180° —
  explains "always left": whichever way `Quaternion.Slerp` happens to travel from
  camera-aligned toward the 180°-away target, the whole transition sits on one side. An
  earlier long-range-only test (24-40m target) had only found a much smaller ~2° effect
  and under-represented the bug — redoing it at realistic close/point-blank range (4m,
  the actual "backing away from something close" scenario) is what surfaced the real
  magnitude.
- Fix: `PlayerController.FixedUpdate` now branches on `CameraPerspectiveController.IsFirstPerson`
  (looked up the same way `BazookaWeapon` already does). In first person, the body's yaw is
  set directly to the camera's current yaw every physics step — `rb.MoveRotation(Quaternion.Euler(
  0, cameraYaw, 0))` — regardless of whether there's movement input, so the body/weapon
  always faces the camera's look direction, matching standard FPS conventions. Third
  person keeps the exact original `moveDir`-based slerp, untouched.
- **Live-verified with real elapsed time, not a single-frame check**: queued a real
  held-S `InputSystem` key event, let ~1 real second pass (player ran back roughly 19m in
  world Z), then read the body's yaw directly — stayed at exactly the camera's yaw (0°)
  throughout, where before this fix it would have drifted to ~180°. Fired from that
  post-run state: rocket landed within 0.9° of the camera's forward direction. Re-ran the
  identical held-S test in third person afterward and confirmed the body still turns to
  face the movement direction (180°) exactly as before — that path is unaffected. Console
  clean both times.

Files changed: `Assets/Scripts/PlayerController.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`,
`Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 8)

### Root-caused and fixed third-person weapons frequently missing the crosshair (severe parallax at short range)

- User: "3인칭으로 바꿨을때 조준점으로 미사일이 안나가는 현상이 자주 발생하는데, 원인이 뭐야?" (in
  third person, missiles often don't go where the crosshair points — what's the cause?).
  Investigated by reading `WeaponAiming.cs`/`BazookaWeapon.cs`, then quantified live in
  Play Mode rather than guessing: positioned `Camera.main` at a realistic third-person
  chase pose (player position + `(0,7,-12)` rotated to facing — matches
  `CameraPerspectiveController.thirdPersonOffset`'s default), computed the actual muzzle
  world position (`WeaponSocket`'s local offset), and for aim points at D=5/10/15/20/30/50m
  along the camera's screen-centre ray, compared the naive muzzle→aimpoint launch
  direction against the camera's own view direction.
- **Root cause, quantified**: camera-to-muzzle separation is ~14m in third person
  (camera far up-and-back, muzzle near the player's body). At D=5m the launch direction
  was **175.6° off** the camera's view direction — i.e. the rocket fires almost exactly
  backward relative to where the crosshair is pointing. D=10m: 170.0° off. D=15m: 30.1°.
  D=20m: 6.3°. D=30m: 2.4°. D=50m: 1.1°. This is the "often" the user described: the
  arena's actual engagement ranges (most fights happen well under 20m) sit squarely in
  the broken zone. First person doesn't hit this because its camera is at the player's
  own head, only centimetres from the muzzle.
- **Fix**: `WeaponAiming.TryResolveAimPoint` now also outputs the aim ray's own direction
  (`rayDirection`), and a new `WeaponAiming.ResolveLaunchDirection(muzzlePosition,
  aimPoint, rayDirection, maxDeviationDegrees = 35f)` computes the naive converging
  direction but falls back to firing parallel to `rayDirection` (from the muzzle) whenever
  convergence would deviate more than the threshold — chosen just above the D=15m case
  (30.1°) so normal-range shots still converge exactly as before, and only the
  pathological close-range case (170°+) gets the fallback. Applied to both
  `BazookaWeapon.Fire` and `HitscanGun.ResolveDirection` (the rifle has the identical
  underlying bug, even though the user only mentioned the bazooka/"미사일").
- **Live-verified the fix, same methodology, before vs. after**: re-ran the identical D=5/
  10/15/20/30/50m test after recompiling. D=5m and D=10m now show exactly 0.0° deviation
  (correctly falling back to the camera-parallel shot instead of the old 170°+); D=15m/20m/
  30m/50m unchanged from before (still converge normally, within the 35° threshold).
  Console clean.

Files changed: `Assets/Scripts/Combat/WeaponAiming.cs`, `Assets/Scripts/BazookaWeapon.cs`,
`Assets/Scripts/Combat/HitscanGun.cs`, `Client/Docs/Project/Dev/CURRENT_STATE.md`,
`Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 7)

### Root-caused and fixed the auto-stage corruption bug (third repro), instead of working around it again

- User: "혹시 왜 그림 그리는 화판 4개는 어디로 사라졌어?" (why did the 4 painting easels
  disappear?). Live query found all 4 `PaintingStations` children named `PainterEasel`
  (not `PaintingStation_N`) and all sitting exactly at `(0,0,0)` — stacked invisibly on
  top of each other at the arena centre instead of spread around the radius-3.2 ring. This
  is the same corruption seen in part 5 (that time as leftover `PainterEasel` objects) and
  part 7's precursor — third occurrence same day, always right after a script recompile.
- Fixed live for the user immediately (`KeyArtVillageStagingBuilder.Stage()` called
  directly), same workaround as before, but this time went after the actual cause instead
  of stopping there.
- **Root cause, reasoned from the symptom**: all 4 loop iterations in
  `PlaceFourPaintingStations` produced instances, but *none* of them got their
  post-`PrefabUtility.InstantiatePrefab` customization (rename/reposition/rotate/
  ownership) applied — not "some failed," all four uniformly reverted. That pattern fits
  a prefab-instance resync clobbering the just-set overrides, not a code logic bug (the
  same code works perfectly every single time it's called outside
  `[DidReloadScripts]`). `BuildEaselPrefab()` unconditionally re-saves
  `PainterEasel.prefab` on every `Stage()` call, immediately followed by instantiating
  from it in the same call — suspected to race with Unity's own asset reimport of a
  prefab it was just told to rewrite, specifically when both happen inside this reload
  callback.
- **Fix**: `AutoStageOnScriptReload` no longer calls `Stage()` inline. It now just queues
  `EditorApplication.delayCall += RunDeferredAutoStage`, deferring the real work
  (`Stage()` + conditional scene save, unchanged) to the next editor tick, after
  `[DidReloadScripts]` and any pending asset import has fully settled.
- **Verified this actually fixes it, not just papers over it again**: forced a recompile,
  waited briefly, and — without calling `Stage()` by hand this time — the scene had
  already correctly rebuilt itself: all 4 stations properly named/positioned/outward-
  facing/owned, `CanvasPivot` clean (no stray placeholder art), scene saved
  (`isDirty: false`). No console errors.

Files changed: `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 6)

### Day/night button now actually changes the environment (smooth skybox + light lerp)

- User asked where the day/night button was, then reported "버튼 눌러도 배경이 안바뀌는데?"
  (pressing the button doesn't change the background) after finding it. Confirmed this was
  expected-but-undesired behavior, not a bug: `DayNightController` was explicitly
  documented as "pure state only — no lighting/skybox change yet." Asked how visible/fast
  the transition should be; user picked a smooth multi-second lerp over an instant snap.
- Rewrote `DayNightController.cs`: `Toggle()` now sets a `transitionTarget` (0=day,
  1=night) instead of just flipping a bool for others to read; `Update()` advances
  `transitionT` toward it via `Mathf.MoveTowards(..., Time.deltaTime / transitionDuration)`
  and applies the lerped result every frame through `ApplyLighting(t)`. That method lerps
  the skybox's `_SkyTint`/`_GroundColor`/`_Exposure`/`_AtmosphereThickness` (Skybox/
  Procedural shader properties — matched exactly to what `Skybox_ForestSky.mat` already
  serializes) and the scene's directional sun light's color/intensity between authored
  day/night pairs.
- Day-side defaults are the skybox asset's own current values (read directly from
  `Skybox_ForestSky.mat`'s YAML: `_SkyTint (0.325,0.639,0.878)`, `_Exposure 1.35`,
  `_GroundColor (0.639,0.78,0.541)`, `_AtmosphereThickness 0.62`) and the live scene's
  Directional Light (`color=white, intensity=2`, queried live via MCP) — so the transition
  starts from exactly what's already on screen, not a guessed baseline.
- **Never mutates the shared material asset**: `Awake` clones whatever
  `RenderSettings.skybox` is currently assigned and reassigns `RenderSettings.skybox` to
  that clone; all `SetColor`/`SetFloat` calls land on the runtime copy only.
  `DynamicGI.UpdateEnvironment()` is called periodically while transitioning (and once on
  completion) since `RenderSettings.ambientMode == Skybox` means the baked ambient probe
  wouldn't otherwise follow a runtime skybox change.
- **Live-verified in Play Mode, in real elapsed gameplay time** (not just a single manual
  call): called `Toggle()`, waited real wall-clock seconds past `transitionDuration`
  (3s) between separate MCP calls (Unity's own player loop keeps running between tool
  calls, unlike inside one `execute_code` invocation — see
  [[unity-mcp-broken]]/execute_code note), and confirmed the skybox had actually reached
  the night target values through the real `Update()` loop, then the same toggling back to
  day. Also spot-checked `ApplyLighting` directly at t=0/0.5/1 to confirm the interpolation
  math itself, and confirmed the original `.mat` asset on disk was untouched afterward.
  Console clean throughout.

Files changed: `Assets/Scripts/Environment/DayNightController.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 5)

### Removed the leftover placeholder painting that was blocking the real canvas

- User, testing in their own live Play Mode session, reported "이상한 그림이 앞을 가려서
  그림을 제대로 그릴 수가 없어" (a weird picture is blocking the front, can't draw
  properly). Traced to `BuildEaselPrefab()` in `KeyArtVillageStagingBuilder.cs`: it still
  called `BuildPainting(canvasPivot)`, which builds a decorative pre-painted sky/hill/sun
  (`PaintSky`/`PaintHill`/`PaintSun`) at local z=0.045 on `CanvasPivot` — physically in
  front of the real, paintable `Canvas` box at z=0.03 (both opaque, stacked boxes). This
  placeholder predates `CanvasPainter` (added 2026-08-24 as a key-art mockup, before real
  drawing existed on 2026-08-25) and was never removed once the canvas became something
  players actually draw on, so it sat there blocking the view of it.
- Fix: removed the `BuildPainting(canvasPivot)` call and deleted the now-unused
  `BuildPainting` method. Canvas now starts blank (`Env_Canvas`'s off-white material) with
  nothing in front of it.
- **Caught mid-fix**: while verifying, found the user's own Editor was in Play Mode
  (`Application.isPlaying == true` from an MCP query, not something this session
  started) — scene edits (`Stage()` rebuilding the prefab instances) made while in Play
  Mode don't persist past Play Mode ending. Told the user directly and asked before
  proceeding rather than silently stopping their session; user replied "계속 진행" (go
  ahead). By the time this session called `manage_editor stop`, the user had already
  exited Play Mode themselves, and the scene was already saved clean
  (`isDirty: false`) with the fix in place — the auto-stage hook apparently did apply
  correctly on that particular reload this time (see the ongoing
  [[autostage-hook-unreliable]] caveat: still don't assume it always will).
- Re-verified live in Play Mode afterward: all four stations' `CanvasPivot` now only has
  `CanvasFrame`/`Canvas` (no leftover paint-* objects), and a fresh drag-stroke test still
  produced the expected 16 stamps with no console errors.

Files changed: `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 4)

### Re-verified the whole drawing system end to end, with broader coverage than part 3

- User asked to verify again. Re-checked Edit-mode scene state first (all 4 stations
  correctly named/outward-facing/componented, no leftover `PainterEasel` staleness this
  time) before entering Play Mode.
- New coverage beyond part 3's stroke test: `PaintingEasel.CanInteract` per station —
  confirmed only station 1 (owned) is interactable by day, and toggling
  `DayNightController.Toggle()` makes all four interactable at night, then restored back
  to day. `CanvasPainter.TryGetCanvasHit` confirmed both ways: aiming dead-centre at the
  canvas hits (`local=(0,0,0)`), aiming 5m off to the side misses (returns `false`,
  matching the bounds check working correctly, not just the happy path). Re-ran the
  drag-stroke test with a different path/color (34 stamps, uniform spacing, correct final
  color) to reconfirm part 3 wasn't a fluke.
- **Tried to also drive `PaintingEasel`'s real `Update()`-based E-key detection this time**
  (previous verifications only ever called `StartPainting`/`StopPainting` directly via
  reflection, bypassing the actual key-polling code). Queued a real keyboard press event
  (`InputSystem.QueueStateEvent` + `InputSystem.Update()`) — confirmed
  `Keyboard.current.eKey.isPressed` correctly read `true` — but `easel.IsPainting` never
  flipped even after a 150ms `Thread.Sleep`. Root cause: `execute_code` runs synchronously
  on Unity's main thread, so it blocks the player loop for its own duration; `Sleep`
  inside it does not let real `Update()` frames run. This is a limitation of the MCP test
  harness, not a gameplay bug — the actual E-key polling code was already read and is
  correct — but it means **frame-driven input logic still can't be puppet-tested this
  way**, only direct method calls can. Recorded so a future session doesn't re-attempt the
  same sleep-and-poll approach.
- Cleaned up all test stamps and DayNightController state, confirmed console clean, exited
  Play Mode with nothing left dirty in the scene beyond what was already saved.

Files changed: none (verification only) — this note plus a memory update are the only
output of this pass.

## 2026-08-26 (part 3)

### Drawing upgraded from click-to-stamp to real click-and-drag strokes; caught a real auto-stage reliability gap along the way

- User pushed back on part 2's verification: "아니 실제로 마우스로 그림을 그려야 한다니까" (no,
  you should actually be able to draw with the mouse) — single click-to-place dots isn't
  "drawing." Rewrote `CanvasPainter.cs`: the old one-shot `TryStamp()` (fired on
  `wasPressedThisFrame`) is now `TryGetCanvasHit(out Vector3 localHit)`, a pure raycast+
  bounds-check helper reused by two paths — a bare tap (first frame of `isPressed`, no
  prior anchor) still drops one dot, and holding+dragging calls the new
  `StampAlongPath(fromLocal, toLocal)` every frame afterward, which fills the gap between
  the previous and current canvas-local aim point with stamps every `strokeSpacing`
  (0.025 local units) apart via `Vector3.Lerp`, so a fast drag between two `Update` frames
  can't leave a visible break in the line. New `hasStrokeAnchor`/`lastStrokeLocalPos`
  track the in-progress stroke; both reset on mouse-up and on leaving painting mode (E
  mid-drag), and the aim wandering off the canvas mid-drag also breaks the anchor rather
  than drawing a straight connecting line once it comes back.
- **Live-verified in Play Mode via MCP** (not just read from code): entered Play Mode,
  called `StampAlongPath` directly against `PaintingStation_1` for a local path from
  `(-0.3,-0.2)` to `(0.3,0.25)` — got exactly 30 stamps (matches
  `distance/strokeSpacing`), every consecutive gap exactly 0.025, endpoints matching the
  requested start/end. A separate bare-tap call produced exactly one stamp. Cleaned up all
  test stamps and confirmed the console had no new errors before exiting Play Mode.
- **Found and worked around a real reliability gap in the auto-stage hook while setting
  this test up**: after the `CanvasPainter.cs` recompile, `Environment/PaintingStations`
  still held four objects named `PainterEasel` (the pre-2026-08-25 single-easel naming)
  instead of `PaintingStation_1..4`, even though `[DidReloadScripts]` should have rebuilt
  them. Calling `KeyArtVillageStagingBuilder.Stage()` directly (not inside the reload
  callback) fixed it immediately and correctly, proving the staging code itself is fine —
  something about that one reload callback's timing left stale state in place. Not
  root-caused; flagged in `CURRENT_STATE.md` as "don't trust the auto-stage hook blindly,
  verify or re-run manually."

Files changed: `Assets/Scripts/Environment/CanvasPainter.cs`,
`Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 2)

### Drawing system (PaintingEasel + CanvasPainter) live-verified in Play Mode

- User asked to add/confirm a real drawing system. Since `CanvasPainter.cs` already
  implements stamp-painting (chosen by the user on 2026-08-25 over a full RenderTexture
  brush), asked whether to build something new or verify the existing one; user chose to
  verify.
- Entered Play Mode via MCP, used `execute_code` + reflection to call
  `PaintingEasel.StartPainting/StopPainting` and `CanvasPainter.TryStamp` directly against
  the live `PaintingStation_1` in the running scene (camera forced into a first-person
  pose aimed at the canvas for a deterministic screen-centre aim point). Result: painting
  state toggled correctly (locks/unlocks `PlayerController`, flips
  `PaintingEasel.AnyPaintingActive`), and two stamps placed with palette indices 2 and 4
  landed with exactly the expected colors at sane in-bounds canvas-local positions.
- Third-person's mouse-cursor aim path could not be exercised the same way — simulating
  `Mouse.current.position` via `InputState.Change` from a headless MCP call didn't take
  effect. Logged as an open item, not a suspected bug (a real mouse should behave
  normally); first-person's path has no such dependency and is fully verified.
- Cleaned up all test-only state (destroyed stamps, restored player/camera transforms and
  first/third-person mode) before exiting Play Mode; `read_console` confirmed no new
  errors afterward.

Files changed: `Client/Docs/Project/Dev/CURRENT_STATE.md`, `Client/Docs/Project/Dev/HANDOFF.md`.

## 2026-08-26 (part 1)

### Painting-station facing: the 2026-08-25 "reverted to outward" entry was wrong — code still had the inward sign; now actually fixed and live-verified

- User asked to confirm whether the canvases were outward-facing per the 2026-08-25 log
  entry below. Unity MCP tools actually loaded and connected this session (a first —
  every prior session logged them as unreachable despite `claude mcp list` showing
  "Connected"; see `HANDOFF.md`) and live `execute_code` queries against the running
  Editor showed all four `PaintingStation_*` forward vectors had `dot = -1.00` against
  their own outward radial direction — i.e. still facing inward, exactly the bug the
  2026-08-25 entry claimed to have reverted.
- Root cause: `PlaceFourPaintingStations` in `KeyArtVillageStagingBuilder.cs` still read
  `Quaternion.LookRotation(-position.normalized, Vector3.up)` — the doc comment directly
  above it (and the DEV_LOG/HANDOFF entries) described the positive, sign-less version,
  but the actual line never changed. The auto-stage-on-reload hook had been faithfully
  reapplying the inward rotation on every recompile since.
- Fixed: dropped the `-`, now `Quaternion.LookRotation(position.normalized, Vector3.up)`.
- **Verified live in Play-mode-adjacent Editor state, not just read from code**: forced a
  script recompile via MCP (`refresh_unity`), then re-queried all four stations —
  `dot = 1.00` against outward for all four, console shows no new compile errors (only
  the pre-existing, unrelated `UniversalRenderPipelineGlobalSettings` warning that
  predates this change).
- Lesson for future sessions: a DEV_LOG/HANDOFF entry claiming a fix was made is not
  proof the line actually changed — cross-check the file when in doubt, especially after
  a session with no live Editor connection to verify against.

## 2026-08-25

### Painting stations flipped back to outward-facing (canvas + reasoning corrected)

- User: "그림 바깥쪽으로 다시 돌리고 그림 그리는 상호작용 추가" (turn the paintings back outward,
  and add the drawing interaction) — a direct reversal of the "canvas invisible" fix from
  earlier the same day, which had flipped stations to face inward.
- `PlaceFourPaintingStations` in `KeyArtVillageStagingBuilder.cs` now sets
  `instance.transform.rotation = Quaternion.LookRotation(position.normalized, Vector3.up)`
  again (outward), reverting the `-position.normalized` (inward) change.
- Re-examined the "walk-up hub" assumption behind the inward fix: it assumed players
  start already standing at dead centre, so they'd see easel backs unless canvases faced
  inward. That's not how anyone actually arrives — the only other landmark in the arena
  is the cottage ring at radius 42, well outside the painting-station ring at radius 3.2,
  so a normal approach walks from outside the station ring inward and meets each easel's
  outward-facing front first. Updated the method's doc comment to reflect this instead of
  the stale inward reasoning.
- Drawing interaction ("그림 그리는 상호작용") was requested again, but it was already
  implemented earlier in the same session as `Assets/Scripts/Environment/CanvasPainter.cs`
  (1-5 color selection, click-to-stamp coloured blobs onto the canvas plane) and is already
  wired into `BuildEaselPrefab()` via `root.AddComponent<CanvasPainter>();` — confirmed
  still present, not re-implemented, to avoid a duplicate component.
- Applies automatically on next script reload via the existing
  `[DidReloadScripts] AutoStageOnScriptReload()` hook — no manual menu run needed.
- Not verified in Play Mode — still no live Unity MCP connection this session.

### Key-art staging now applies itself automatically on every script reload

- User, after several rounds of "fix it, then go re-run the menu item, then report back
  what's still wrong": just make it apply itself, don't make me press anything here.
- Added `[UnityEditor.Callbacks.DidReloadScripts] AutoStageOnScriptReload()`: calls
  `Stage()` and saves the active scene automatically after every script recompilation
  (skipped while in/entering Play Mode, since scene edits there don't persist anyway).
  The manual menu item still exists for on-demand re-runs.
- This only works if every step `Stage()` calls is safe to run repeatedly without
  compounding — recompiles can happen many times in one session. Audited each one:
  `HideSandboxBackdrop` (SetActive), `PlaceFourPaintingStations`/`PlaceDayNightButton`
  (destroy-and-rebuild their own previous output), `MoveNukeButtonToCentre` (sets an
  absolute position) were all already idempotent. `WidenCottageSpacing` was **not** —
  it multiplied whatever the *current* position was by 1.4 each call, so on auto-run it
  would have compounded every recompile (1.4x, 1.96x, 2.74x, ...), sending the cottages
  further out forever. Fixed by snapping to a fixed target radius
  (`OriginalCottageRadius * CottageRadiusMultiplier`, i.e. 30 * 1.4 = 42) along each
  cottage's current direction from centre, rather than scaling the current position —
  now a no-op once the cottages are already at the target, however many times it runs.
- Not verified in Play Mode — no live Unity Editor/MCP connection this session — but
  this directly addresses the user's explicit, repeated frustration with the manual
  workflow, and the idempotency fix is a genuine correctness improvement independent of
  whether the auto-run itself turns out to behave as expected.

### Fixed: staging the village hid the arena's only floor collider

- User ran the tool and reported everything falling through the floor.
- Root cause: `HideSandboxBackdrop` deactivated both `Ground` and
  `Environment/ForestBackdrop`. `Ground` is the only floor collider anywhere in the
  arena — hiding it removes the ground for literally everything, not just a visual
  change. In hindsight the actual visual clash with the village houses was always the
  cartoon *forest* (trees/cliffs), never the plain grass ground, which suits a village
  scene fine as-is.
- Fix: `HideSandboxBackdrop`/`RestoreSandboxGround` now only touch
  `Environment/ForestBackdrop`; `Ground` is never deactivated by this tool at all.
- This only fixes *future* runs — the user's current scene state still has `Ground`
  hidden from the earlier run, so `Tools > Environment > Restore Sandbox Ground` needs
  running once now to fix the immediate falling-through-the-floor problem, separate from
  the code fix.
- Not verified in Play Mode by this fix specifically, but — like the canvas-facing fix
  right before it — this is a direct response to the user's own observed behavior, not
  another blind static-review guess.

### Fixed: painting-station canvases faced away from the natural place to stand

- User reported walking up to a station, entering painting mode successfully, and not
  being able to see the painting at all.
- Root cause: `PlaceFourPaintingStations` oriented every canvas to face *outward*
  (`Quaternion.LookRotation(position.normalized, ...)`), reasoning at the time that a
  player would approach each station from outside the small radius-3.2 ring. That's
  backwards — everything here (the four stations, and now the day/night button and nuke
  button too) was deliberately clustered at the *arena centre* specifically to be a
  walk-up hub, so the natural place to stand is at or near that centre, not out past the
  ring. Standing at the hub with every canvas facing outward means every easel shows its
  back.
- That back isn't merely "unlit" or a non-issue either: `CanvasFrame`, `Canvas`, and the
  painted scenery (`PaintSky`/`PaintHill`/`PaintSun`) are stacked solid boxes at
  increasing local Z, not a one-sided plane — so from behind, the frame's own back face
  is a genuinely opaque surface sitting in front of (occluding) the painting. "Wrong
  side" wasn't a faint/dim view of the art, it was looking at a plain wooden rectangle
  with nothing paint-related visible at all — matches the report exactly.
- Fix: flipped the rotation to `Quaternion.LookRotation(-position.normalized, Vector3.up)`
  so every canvas faces inward, toward the centre of the ring, matching the day/night
  button and nuke button's existing (correct) inward-facing convention.
- Not verified in Play Mode by this fix — no live Unity Editor/MCP connection this
  session — but the user's own report is what triggered it, so this is a real bug fix
  responding to actual observed behavior, not another blind static-review guess.

### "Actually review the graphics" pass: found and fixed a real floating-body bug

- User asked for an actual visual review of everything built today. Checked for a live
  Unity connection again first (`claude mcp list` still shows `UnityMCP` as "Connected",
  but `ToolSearch` for the exact tool names the `unity-mcp-skill` reference lists —
  `manage_camera`, `read_console`, etc. — still finds nothing; this session's tool
  registry has never picked up the server's tools despite it being reachable at the
  process level, unchanged from every earlier attempt today). Since an actual rendered
  screenshot still isn't possible, did a numeric/geometric static review instead —
  working through the real coordinates and scales rather than re-reading code for logic
  bugs — and was upfront that this is not the same as seeing it.
- **Found a real, significant issue**: the entire knockdown/prone system built today
  (parts 9-18) only ever rotates the character root, never repositions it. Worked out
  why that matters: the root pivot sits ~1.1m above the ground while standing (this is
  exactly `StunnableActor.groundCheckDistance`, confirmed by checking that field). Tip
  that same pivot 88-90° to "lie flat" without moving it down, and the body's centre —
  which should drop to near ground level once horizontal — stays parked at 1.1m,
  meaning every knockdown/prone/rising sequence built today would have rendered as the
  character floating roughly chest-height in the air while horizontal, not lying on the
  ground. This applies to both the blast-prone path and the older in-place fake-fall.
  Fixed in `StunMotionController`: new `CacheLyingHeights()` raycasts down to find actual
  ground height once at the start of any `Falling` phase, records the standing Y and a
  target `groundY + proneGroundClearance` (0.2) Y, and `UpdateKnockdown` now blends the
  root's Y between them on the same timeline as the rotation (`SetHeight` helper), for
  both knockdown paths. Also applied to `OnDisable`'s early-restore path for consistency.
- **Found a smaller one**: `KeyArtVillageStagingBuilder`'s palette paint-dab spheres
  were positioned so their lower half was buried inside the palette board — did the
  actual arithmetic (palette top at y=0.065, dab radius 0.045, dab centre was at y=0.075,
  meaning the dab bottom at 0.03 was well inside the board) rather than eyeballing it.
  Raised the dab centre to `paletteTop + dabRadius` so they rest on top instead.
- Checked several other things numerically and found them fine: easel/canvas proportions
  relative to a 2.2m character (canvas spans roughly waist-to-above-head height — a
  believable painting-height range), stamp size relative to canvas size (~7% of canvas
  width, reads as a small dot not a dominant blob), the painting-station/day-night-button/
  nuke-button radii for overlaps (3.2 / 8 / 8 at well-separated angles — no overlap with
  each other or the radius-42 cottages; TrainingDummy's position doesn't coincide either),
  and the day/night panel colors (warm yellow vs. dark indigo — distinguishable, on
  theme). Could not check everything this way — no data on exact blast-crate positions,
  for instance — flagged as a gap rather than silently assumed fine.
- Not verified by actually seeing it — this whole pass was arithmetic and geometric
  reasoning against the numbers in the code, not a substitute for a screenshot. Flagged
  clearly to the user that a live Editor session is still the only way to actually see
  any of today's graphics work.

### Day/night state, painting ownership gating, a day/night console, and nuke button relocation

- User asked for a day/night system where non-owned paintings are only interactable at
  night, a separate manual day/night toggle button, and the nuke button moved from
  wherever it currently reads as "inside a house" to the centre.
- Checked the scene data for the "inside a house" claim before acting: `NukeButton`'s
  transform is `(22, 0, 22)` parented under `Environment` (which sits at world origin),
  and no cottage or key-art house is anywhere near that point in the current scene data
  — couldn't confirm the specific overlap from the YAML alone. Proceeded on the literal
  request (move it toward the centre) rather than blocking on an unverifiable visual
  claim; noted the discrepancy in the code comment.
- Two clarifying questions since this is a single-player prototype standing in for a
  four-player ownership concept: (1) which station(s) count as "the player's own" —
  user picked station 1 of 4, the other three locked to day; (2) whether the toggle
  should be a walkable world console (matching `NukeButton`'s convention) or a bare
  keybind — user picked the console.
- New `Assets/Scripts/Environment/DayNightController.cs`: singleton (`Instance`), single
  `IsNight` bool, `Toggle()`, an `OnGUI` DAY/NIGHT indicator. Deliberately no lighting/
  skybox change or automatic timer — out of scope for what was asked.
- New `Assets/Scripts/Environment/DayNightButton.cs`: proximity + E console, same
  interaction shape as `NukeButton` (`Start`/`PlayerInRange`/`Update`/`OnGUI` all mirror
  it structurally), swaps a panel's material between day/night colors on press.
- `PaintingEasel` gained `isOwnedByPlayer` and a `CanInteract` property
  (`isOwnedByPlayer || DayNightController.Instance?.IsNight`), gating `StartPainting` and
  changing the OnGUI prompt to "Not your painting — wait for night" when close but
  locked. A missing controller falls back to the day (more restrictive) behavior.
- `KeyArtVillageStagingBuilder`: `PlaceFourPaintingStations` now marks station 1's
  `PaintingEasel.isOwnedByPlayer = true` (index `i == 0`) at placement time. Added
  `PlaceDayNightButton` (builds a post+panel console prop, radius 8 at 225°) and
  `MoveNukeButtonToCentre` (moves the existing `NukeButton` object to radius 8 at 45°,
  opposite the day/night console, both clear of the radius-3.2 painting-station ring),
  both wired into `Stage()`.
- Not yet run or verified — no live Unity Editor/MCP connection this session, same
  standing limitation as the rest of today's key-art-direction work. Re-running
  `Tools > Environment > Stage Key Art Village` is required to see any of this; also
  worth having someone actually look at whether the nuke button's *old* position really
  was inside a house, since the scene data didn't show an obvious overlap.

### Third-person mouse wheel zoom

- User asked for scroll-wheel zoom in third person.
- `CameraPerspectiveController`: mouse wheel adjusts a new `zoomMultiplier` (clamped
  0.5-2.2 via `minZoomMultiplier`/`maxZoomMultiplier`, `zoomSensitivity` 0.0012 per raw
  `Mouse.scroll.y` unit), which scales the whole `thirdPersonOffset` vector (height and
  back-distance together) before it's rotated into the orbit position. Works whether or
  not middle-mouse free-look is held — it's an independent control, not part of that
  gesture. No separate smoothing on the multiplier; the existing `followSharpness`
  position blend already eases the camera toward wherever the new distance puts it, so a
  raw multiplier step still reads as a smooth zoom rather than a snap.
- Raw wheel-delta magnitude (`Mouse.current.scroll.ReadValue().y`) varies by platform/
  Input System version — picked a small sensitivity assuming the common ~120-per-notch
  Windows convention; unverified without a live Editor, may need retuning.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

### Actual stamp-painting mechanic on top of the painting-state foundation

- User asked to start implementing the real drawing system. Asked which depth: real
  RenderTexture brush painting (a whole new texture-painting pipeline this project has
  no precedent for) vs. click-to-stamp colored blobs matching the existing
  primitives-only art style. User picked stamping.
- New `Assets/Scripts/Environment/CanvasPainter.cs` (sibling to `PaintingEasel`, gated on
  `PaintingEasel.IsPainting`): number keys 1-5 pick one of 5 palette colors (same values
  as `KeyArtVillageStagingBuilder.BuildPalette`'s paint dabs, so the in-hand selection
  visually matches what's on the palette prop), left click stamps a small sphere at the
  aim point.
- Aiming reuses `WeaponAiming.GetAimScreenPoint` (screen-centre in first person, cursor
  in third), same as every weapon, for consistency. The actual "where on the canvas"
  math is a `Plane` intersection (`new Plane(canvas.forward, canvas.position)`) rather
  than a physics raycast against a collider — every box `KeyArtVillageStagingBuilder`
  builds has its collider stripped in favor of one root collider (matching
  `CottageBuilder`'s convention), so the canvas piece itself has no collider to hit.
  `canvas.forward` is correct because the canvas box is thin along local Z and the
  painted scenery sits just in front of that same face. The hit point is then converted
  to the canvas's own local unit-cube space (`InverseTransformPoint`) and clamped to
  `canvasHalfExtent` so stamps can't land off the edge of the canvas.
- `PaintingEasel` gained a static `AnyPaintingActive` flag, checked by
  `PickupStunWeapon`/`HitscanGun`/`BazookaWeapon` before firing on left-click — without
  it, clicking to paint while holding a weapon would also swing/fire that weapon, which
  would be a genuinely bad-feeling bug (e.g. launching a rocket while trying to paint).
- Not yet run or verified — no live Unity Editor/MCP connection this session.
  `Tools > Environment > Stage Key Art Village` needs to be re-run to pick up
  `CanvasPainter` on the prefab.

### Four painting stations with a foundation-only draw interaction

- User asked for 4 canvas+palette setups at the arena centre, plus a system where
  walking up and interacting starts "drawing." Asked how deep to build the drawing part
  given how large a real painting tool would be; user chose the simple placeholder: an
  E prompt and an in-place "painting" state, no actual paint/brush yet.
- `KeyArtVillageStagingBuilder`'s single centre easel (from earlier today) replaced with
  `PlaceFourPaintingStations`: 4 copies of the easel prefab in a 3.2m-radius ring under a
  new `Environment/PaintingStations` group, one per player, each rotated via
  `Quaternion.LookRotation(position.normalized, Vector3.up)` so its canvas (built facing
  the prefab's local +Z) points outward — a player approaching from outside the ring
  should see the painting, not the back of the frame. Cleans up both its own previous run
  and the old single-easel node from an earlier version of this tool.
- Added a wooden palette + 5 paint-dab spheres (`BuildPalette`) to the easel prefab,
  parented directly under the prefab root rather than under the already-non-uniformly-
  scaled palette board, so the dabs don't inherit a squash.
- New `Assets/Scripts/Environment/PaintingEasel.cs` (a runtime MonoBehaviour, added via
  `root.AddComponent<PaintingEasel>()` in the editor builder): E toggles a painting state
  when in range — disables `PlayerController` and zeroes the Rigidbody's velocity while
  active, re-enables it on a second E press. Explicitly does not touch the camera or
  paint anything; it's scoped as the interaction foundation only, matching what the user
  picked. Deliberately not namespaced, matching the rest of the codebase (nothing else
  here uses namespaces — first draft did and was corrected before finishing).
- Not yet run or verified — no live Unity Editor/MCP connection this session, same
  standing limitation as every key-art-direction entry today. Re-running
  `Tools > Environment > Stage Key Art Village` is required to see this; it hasn't been
  run since these changes.

### Comprehensive physics-system re-audit: 3 real fixes, 2 checked-clean

User asked for a full re-check of the physics system given how much of it changed today.
Read every script that touches `Rigidbody`/`RigidbodyConstraints`/torque
(`RocketProjectile`, `NukeStrike`, `HitscanGun`, `PickupStunWeapon`, `DummyInteraction`,
`PhysicsDummy`, `BipedAnimator`, `PlayerController`, `WanderDummyAI`, `StunnableActor`,
`StunMotionController`) and the live scene's Rigidbody settings, not just the files
already touched today.

**Fixed — `RocketProjectile.ApplyBlast` checked `body.isKinematic` after calling
`RegisterBlastImpact()`, not before (unlike `NukeStrike.ApplyBlast`, which already had
the correct order).** A kinematic body never receives the force/torque below regardless,
but `RegisterBlastImpact` still unfreezes its rotation constraints and arms
`StunnableActor`'s fall-tracking before that check. Concretely: a dummy grabbed via
`DummyInteraction` (kinematic while held) caught in a rocket's blast radius would get its
constraints stuck unfrozen and its fall-tracking armed with no way to naturally clear —
and since a kinematic body's ground-raycast state doesn't behave like a real fall, this
could misfire as a "landing" (playing the prone-and-get-up animation) the moment the
player later just drops it, with no blast actually involved. Reordered to check
`isKinematic` first, matching `NukeStrike`.

**Fixed — related edge case: grabbing a dummy mid-tumble left it armed even after being
picked up.** If a dummy is grabbed while genuinely mid-air-tumbling from a very recent
blast (a narrow but real timing window), `DummyInteraction.TryGrab` sets it kinematic but
never told `StunnableActor` its fall-tracking should stand down. Added
`StunnableActor.CancelBlastTracking()` (re-freezes constraints, clears the armed flag),
called from `TryGrab` right after going kinematic.

**Fixed — `WanderDummyAI` only skipped its `MoveRotation` call while tumbling (from
earlier today), not its velocity/jump steering too.** The AI's own horizontal-velocity
steering toward its wander target was still running during a blast's flight window
(`IsPhysicsTumbling` true, `IsStunned` still false until landing), partially fighting the
blast's launch velocity every `FixedUpdate` — a real, if subtle, "known and previously
left alone" issue from an earlier entry today, revisited and actually fixed this pass.
`FixedUpdate` now returns immediately while `IsPhysicsTumbling`, letting the blast's
impulse play out completely untouched, the same way it already fully returns while
`IsStunned`. `PlayerController` was deliberately left as-is — a player's own WASD input
influencing their air trajectory during a tumble is reasonable game feel, not a bug, and
is different from an autonomous AI unintentionally fighting physics.

**Checked, no issue: Rigidbody interpolation across every character.** The
interpolation-jitter risk flagged when `StunMotionController` first started writing
`transform.rotation` directly (part 9-10) — could fight physics interpolation and cause
visible snapping. Confirmed from the live scene/prefabs: `Player`,
`WanderingCloneDummy`, `WanderingCloneDummyV2`, `HumanBaseDummy`, and `AnimeGirlDummy` all
have `m_Interpolate: 0` (off) — no risk for any of them. `TrainingDummy` is the one
exception, with `m_Interpolate: 1` — the risk is real and still unverified for that one
object specifically, not the others.

**Checked, no issue: `BipedAnimator` (walk-cycle arm/leg swing) writes the same
Body/Head/Hip/Shoulder pivots `StunMotionController` does, on every character that has
both.** Worried this might fight the stun/knockdown system. Traced the actual order:
`BipedAnimator` writes in `Update()`, `StunMotionController` writes in `LateUpdate()`,
which always runs after every `Update()` in the same frame regardless of script order —
so `StunMotionController`'s pose always wins outright whenever it's active. When
inactive, it never touches those transforms at all (confirmed: the idle early-return
path only calls `RestoreBasePose()` once, on the exact transition frame, not every idle
frame after), leaving `BipedAnimator` free to run the walk cycle normally the rest of the
time. No conflict, no fix needed.

Not verified in Play Mode — no live Unity Editor/MCP connection in this session, same as
everything else today. This was a static re-read of the whole physics-touching surface,
not a live test.

### Reverted the velocity-settle wait; get-up now always passes through a prone pose

- User: the velocity-settle wait (previous entry, same day) felt wrong in practice.
  Reverted `StunnableActor` back to the simple immediate "grounded again after airborne"
  landing trigger — no `restTimer`, no velocity thresholds.
- In its place, a different fix for the same underlying problem (standing straight up
  from an arbitrary/awkward tumble angle looks bad): the get-up is now explicitly
  two-part. On landing, `StunMotionController` first blends from the actual tumbled
  rotation into a canonical **face-down prone pose** (`blastSettleDuration`, 0.2s), then
  rises from that known pose (unchanged rise duration/tremor-suppression/arm-reach logic
  from the previous passes). This sidesteps the "still visibly moving" problem the
  velocity wait was trying to solve without needing to wait for real physics to settle at
  all — the character always ends up in the same controlled prone pose regardless of how
  it actually landed.
- Implementation: generalised the existing `Falling` phase (previously only used by the
  in-place fake-fall) to serve both paths. Added `knockdownFallStartRotation` (the
  "start of the interpolation" reference — actual tumbled rotation for the blast path,
  current standing rotation for the fake-fall path, replacing the previous reuse of
  `knockdownStandingRotation` for that purpose) and a `risingIsBlastRecovery` flag that
  `UpdateKnockdown`'s `Falling`-complete branch reads to decide whether to continue to
  `Down` (fake-fall path, holds with tremor) or skip straight to `Rising` (blast path, no
  `Down` hold, tremor-free) using a `pendingBlastRisingDuration` computed at landing time
  and carried through the settle.
- `proneFacePitch` (88°) sign is unverified, same caveat as `knockdownPitchAngle` before
  it — could end up supine instead of prone once someone actually looks at it.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

### Blast landing now waits for the body to actually settle, not just first ground contact

- User suggestion: don't trigger the get-up the instant the tumbling body first touches
  the ground — wait until it's actually come to rest.
- `StunnableActor.Update`: while grounded and previously airborne, tracks a `restTimer`
  that only accumulates while both `Rigidbody.linearVelocity` and `angularVelocity` stay
  under new `restLinearVelocityThreshold` (0.6)/`restAngularVelocityThreshold` (1)
  fields, resetting to 0 the instant either is exceeded (still bouncing/rolling). Landing
  now additionally requires `restTimer >= restSustainDuration` (0.25s) before it counts,
  on top of the existing grounded/airborne/0.15s-grace checks.
- Explicitly reset `restTimer` in `RegisterBlastImpact` too, even though the existing
  `becameAirborne` reset already forces it to 0 on the next `Update` via the same branch
  — redundant but removes any dependency on that implicit path for a fresh blast.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

### Get-up animation now includes an arm-push-off-the-ground gesture

- User asked for the get-up motion to look more human: an arm bracing against the ground
  while standing, not just the whole body rigidly rotating upright.
- First pass: a fixed-angle shoulder swing weighted by rise progress. User immediately
  pushed back — wanted it to "actually" reach for the ground, not fake a canned angle.
- Second pass, `ComputeGroundReachRotation`: raycasts from beside the character (offset
  built from `knockdownStandingRotation` — the stable final upright orientation, not the
  root's current mid-tumble rotation, so the cast stays sensible through the whole rise)
  straight down to find a real ground point, then solves for the shoulder rotation that
  points the arm at it. Recomputed every frame through the root's *current* rotation
  (`transform.InverseTransformPoint`), so as the body rotates upright the arm keeps
  re-adjusting to stay pointed at that one world-space spot — approximating a hand that
  stays planted while the body rotates up around it, rather than an arm that sweeps
  through a fixed canned arc.
  - No elbow on this rig, so there's no real 2-bone IK: solved with
    `Quaternion.FromToRotation` between the rest-pose hand direction and the direction to
    the ground point, using a hand-offset distance (0.66) reused from
    `PickupStunWeapon.GetOrCreateMeleeSocket`'s already-measured `MeleeWeaponSocket`
    offset rather than guessing an arm length. Direction-only, so the single rigid
    forearm points *at* the ground point but only touches it if the true distance
    happens to match that fixed length.
  - Right shoulder rotation is now set directly (`rightShoulder.localRotation = ...`)
    instead of going through the shared `SetRotation` helper, since the aim result isn't
    expressible as a `baseRotation * Quaternion.Euler(offset)` composition the way every
    other pivot's motion is.
  - Torso lean (`armPushBodyLean`) is unchanged from the first pass — still a simple
    weighted angle, since there's no comparable "real target" for the torso the way
    there is for the hand.
- Given the CS0165 miss earlier today, re-read this method specifically for the same
  `out`-variable class of mistake before finishing, and deliberately used the older
  explicit `RaycastHit hit; if (Physics.Raycast(..., out hit, ...))` form instead of an
  inline `out RaycastHit hit` inside a ternary — technically safe either way per the C#
  spec, but not worth the risk of getting that spec detail wrong a second time blind.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session. No
  confirmation yet that the raycast offsets/hand-length numbers actually land the arm
  somewhere that reads correctly at this rig's proportions.

### Key-art village staging tool: hide sandbox ground/forest, widen cottages, add centre easel

- User asked to disable the ground/tree backdrop, widen the gap between "the houses" by
  40%, and place an easel + painting at the centre — continuing the REF-0005 key-art
  village direction from 2026-08-24 (`keyart_paintingthief_village_day_v01.png`: Moka/
  Flora/Kyamo/Leo houses around painters at easels).
- Checked the live scene first rather than assuming: `House_Moka.prefab`/`House_Leo.prefab`
  exist as assets but were never actually instantiated into `SampleScene` (no match for
  either name in the scene file) — `KeyArtReviewPlacer`'s menu item was written but
  apparently never run-and-saved. The only houses actually present are the four
  physics-sandbox `Cottage_North/East/South/West` at radius 30. Asked the user which
  "houses" they meant; they confirmed the four existing cottages, not the key-art houses.
- New `Assets/Scripts/Editor/KeyArtVillageStagingBuilder.cs`, following the
  `CottageBuilder`/`KeyArtHouseBuilder` pattern exactly (primitives + flat URP/Lit
  materials created on first run, `[MenuItem]` under `Tools > Environment`):
  - `Tools > Environment > Stage Key Art Village` — deactivates (not destroys)
    `Ground` and `Environment/ForestBackdrop`, scales each cottage's XZ position by 1.4x
    (scaling the position vector rather than picking an angle keeps each cottage on its
    exact existing radial line, so the door-faces-centre rotation stays correct with no
    recompute), and builds+places a small primitive painter's easel with a flat-primitive
    landscape "painting" (sky/hill/sun boxes) at the arena centre, with a collider since
    it sits in the playable area (same reasoning `CottageBuilder` already documents for
    the cottages).
  - `Tools > Environment > Restore Sandbox Ground` — the reverse, re-enabling both.
- Not yet run or verified — no live Unity Editor/MCP connection this session, same
  limitation as every prior key-art-direction entry in this log. Per this project's own
  established rule for that situation, not marking anything done in `CURRENT_STATE.md`
  until someone runs the menu item and confirms a clean console and correct-looking
  result.

### Fixed: knockdown fall silently skipped when a stun landed on an already-stunned actor

- User reported (in Korean) that the "get up" motion had disappeared — a hit just left
  the character standing there stunned/trembling with no fall. No live Unity connection
  this session (a `UnityMCP` server the user started mid-session never got its tools
  loaded into this conversation, even after reportedly restarting — flagged to the user
  as unresolved), so this had to be traced by static re-reading rather than reproduced.
- Root cause found in `StunMotionController.LateUpdate`: the fall was gated on the
  `stunned && !wasStunned` transition — i.e. only the very first hit that took the actor
  from unstunned to stunned could ever trigger a fall. A second hit landing while the
  actor was already stunned by something else (even something short and sub-threshold,
  like a club's 0.1s, or simply re-hitting before the previous stun fully expired) could
  never trigger it, no matter how long the new stun was — `IsStunned` never dipped back
  to false in between, so the transition this logic depended on never fired again. This
  exactly matches "get hit again -> just stands there stunned."
- Fix: added `StunnableActor.ConsumeJustAppliedStun(out duration)`, a one-shot signal set
  whenever a call to `ApplyStun` actually becomes the dominant stun (same condition that
  already governs `CurrentStunKind` — `duration >= stunRemaining` at call time).
  `StunMotionController` now triggers the in-place fall off of that signal instead of the
  stunned/not-stunned edge, additionally gated on `knockdownPhase == None` so a second
  qualifying stun while already knocked down just extends the hold rather than restarting
  the fall from a lying pose.
- Also moved `impactPulse = 1f` (the small recoil flash) onto the same
  `justAppliedStun` signal instead of the transition — every hit that actually extends
  the stun now gets a recoil pulse, not just the first one. Minor behavior improvement,
  not just a bug fix.
- Correction: this was recorded as "confirmed in Play Mode" based on the user saying
  "해결" (resolved) right after the fix, but that was wrong — the fix itself shipped a
  compile error (see the entry right below, same day) that would have blocked Play Mode
  entirely. The user's "해결" could not have been a Play Mode confirmation; don't trust a
  short acknowledgement as validation without checking the Console actually allowed Play
  Mode. Whether the underlying transition-edge bug is actually fixed is still unverified.
  Documented the narrower remaining edge case regardless: a qualifying stun landing
  exactly during the ~0.45s `Rising` animation still won't trigger a fresh fall (gated on
  `knockdownPhase == None`).

### Blast-landing recovery is now a slow tremor-free get-up, not a fall-then-stunned-shake

- User clarified: after a blast tumble lands, they don't want the "knocked down and
  stunned/trembling" look at all — just a slow standing-up motion, nothing else. Confirmed
  via question that this should only change the blast-landing path, not the existing
  taser/melee-stun in-place fall (which keeps its tremor as before).
- `StunMotionController`: the `justLandedFromBlast` rise now takes at least
  `blastRiseMinDuration` (1.2s new field) or the landing stun's own duration if longer
  (`Mathf.Max(blastRiseMinDuration, actor.StunRemaining)`), and a new
  `suppressWobbleForBlastRecovery` flag zeroes `stunWeight` (and the electric multiplier
  path, though blast landings are never `Electric` anyway) for that whole rise. Cleared
  the instant the rise completes, or defensively in the `physicsTumbling`/`OnDisable`
  paths. The non-blast fake-fall path is untouched — it still sets
  `suppressWobbleForBlastRecovery = false` explicitly so the two paths can't leak into
  each other.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session (still
  unresolved from earlier: `UnityMCP` shows "Connected" via `claude mcp list` but this
  session's tool registry never picked up its tools). Given the CS0165 miss earlier
  today, re-read the whole method after this edit specifically checking for the same
  class of mistake (stray `out var` used across statement boundaries) — none introduced
  here, but that's not a substitute for an actual compile.

### Fixed a real compile error: CS0165 unassigned `out` variable in StunMotionController

- User reported Unity's "All compiler errors have to be fixed before you can enter
  playmode!" dialog. No live Unity MCP connection this session (still — see repeated
  notes above), so found it by reading the actual Unity Editor log directly:
  `C:\Users\SSAFY\AppData\Local\Unity\Editor\Editor.log` (not the project's `Logs/`
  folder, which only holds AssetImportWorker/shader logs) had
  `Assets\Scripts\StunMotionController.cs(98,37): error CS0165: Use of unassigned local
  variable 'appliedStunDuration'`.
- Root cause: `bool justAppliedStun = actor != null && actor.ConsumeJustAppliedStun(out
  float appliedStunDuration);` — inline `out var` declarations are only guaranteed
  definitely-assigned within the same short-circuited boolean expression. Reading
  `appliedStunDuration` in a *later, separate* `else if` (gated on `justAppliedStun`,
  a different variable) doesn't count, even though it's logically impossible for
  `justAppliedStun` to be true without the assignment having happened — the C# compiler
  doesn't correlate value truth across two different variables, only tracks whether every
  code path reaching a point assigned the variable, and the `actor == null` short-circuit
  path never does.
- Fix: declare `float appliedStunDuration = 0f;` on its own line first, then pass it as
  a plain (non-inline) `out` argument. This is now the second time today a fix landed
  broken without a live Editor to catch it — worth being more conservative about `out`
  usage patterns across statement boundaries when working blind like this.

### Blast knockdown switched to real physics tumbling, matching TrainingDummy/crates

- User rejected the scripted lean from the previous entry: character flew through the
  air stiff and upright, only "falling over" once it touched ground. Wanted the same real
  physics tumble as `TrainingDummy` (confirmed this is the "yellow dummy" they meant —
  its `DummySoft.mat` base color is `(0.95, 0.62, 0.12)`, orange/yellow) and blast crates
  already have. Root cause: those have no Rigidbody rotation constraints, so the existing
  blast impulse torque in `RocketProjectile.ApplyBlast`/`NukeStrike` (already gated on
  `body.freezeRotation`) spins them for free; the player and wandering clones carry
  `RigidbodyConstraints.FreezeRotation` (112, confirmed by reading the serialized scene
  and `WanderingCloneDummy.prefab`) specifically so normal blasts don't tumble them during
  regular play.
- Fix: `StunnableActor.RegisterBlastImpact` (called by both weapons before applying
  force/torque) now lifts rotation constraints for the flight window
  (`IsPhysicsTumbling`), restored the instant landing is detected. Zero changes needed in
  `RocketProjectile.cs`/`NukeStrike.cs` — their torque application was already correctly
  gated on `body.freezeRotation`, so lifting the constraint just makes that existing code
  path fire.
- Caught before it shipped: `RegisterBlastImpact` runs for every body inside blast
  radius regardless of actual force received (it's called unconditionally at the top of
  `ApplyBlast`/the nuke equivalent, before the falloff/distance check). Without a
  safeguard, a character merely grazed by a distant explosion — never actually
  launched — would sit unconstrained for up to the full 10s safety timeout, vulnerable to
  tipping over from ordinary collisions. Added a short 0.25s "never left the ground"
  grace check that re-locks rotation immediately in that case.
- `StunMotionController`'s knockdown now branches on how the knockdown started:
  `ConsumeJustLandedFromBlast()` (one-shot, from `StunnableActor`) means physics already
  did the falling — just animate from whatever orientation it landed in (yaw kept, pitch/
  roll dropped) back to standing. No blast flight (e.g. taser at melee range) still uses
  the old fixed ~80° scripted lean from the previous entry, now reserved for that case
  only. Refactored `UpdateKnockdown` to read a stored `knockdownDownRotation` field
  instead of recomputing a fixed-angle formula, since the "down" pose is no longer always
  derivable from a formula (real tumbles land at an arbitrary orientation).
- Found and fixed a real bug this surfaced by tracing through `PlayerController.cs` and
  `WanderDummyAI.cs` again: both call `rb.MoveRotation` every `FixedUpdate` while moving,
  and `MoveRotation` ignores rotation constraints entirely. During the flight window
  (before landing stun sets `IsStunned`), holding a movement key — or a wandering dummy's
  own AI steering — would have forced the body back to upright yaw every physics step,
  cancelling the tumble. Both scripts now also skip that call while
  `StunnableActor.IsPhysicsTumbling`, not just while stunned.
- Known, deliberately unfixed: `WanderDummyAI`'s velocity-steering (separate from the
  rotation call just fixed) still runs during the flight window and will pull horizontal
  velocity back toward the wander direction, partially fighting the blast's launch
  velocity. Pre-existing behavior, not something this change introduced, and much less
  visually obvious than the rotation-fighting bug was — left alone.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session. This
  change modifies live Rigidbody constraints during gameplay; needs an actual look before
  trusting it, more than almost anything else today.

### Knockdown/get-up motion for long stuns, electric convulsion for the taser

- User asked if a hit-and-fly / fall-down / get-up motion was feasible, and wanted the
  taser stun specifically to look electric. Explained a real ragdoll doesn't fit: the
  player/dummies use `FreezeRotation` on purpose so blasts don't tumble them, and the rig
  is a 7-bone procedural setup (`ClayRigDriver`), not a physics-simulated skeleton.
  Proposed a fake procedural knockdown instead (root tip + return), which fits the
  project's existing style of doing every FX/motion in code rather than authored assets
  or physics.
- Asked the user when knockdown should trigger; they picked "any stun >= 1s, regardless
  of cause" over "blast-only."
- `StunnableActor.ApplyStun` gained a `StunKind` param (`Generic`/`Electric`, default
  `Generic`), stored as `CurrentStunKind` only when the call is the one actually setting
  `stunRemaining` (`duration >= stunRemaining`), so a short generic hit landing right
  after a taser shot can't clip the electric look short. Only the taser's call site in
  `PickupStunWeapon.cs` passes `Electric`.
- `StunMotionController` gained a `Falling -> Down -> Rising` state machine. Read
  `ClayRigDriver.cs` first to confirm the trick would actually work: it drives every bone
  pivot (`Body`/`Head`/`HipL`/`HipR`/`ShoulderL`/`ShoulderR`, all direct children of the
  character root) by measuring their rotation relative to that root, so rotating the root
  itself carries the whole rig over as one piece without touching the wobble code or
  `ClayRigDriver` at all. Also read `PlayerController.cs` and `WanderDummyAI.cs` to
  confirm both skip their own rotation code entirely while `IsStunned`, which is what
  makes it safe to drive the root's `transform.rotation` directly from
  `StunMotionController.LateUpdate` without something else fighting it that frame.
- Electric stun: reused the existing standing-wobble shake formulas, just scaled — 2.2x
  frequency, 1.6x amplitude — plus a small cyan spark (primitive sphere + point light,
  ~0.12s) every 0.18s, styled to match `PickupStunWeapon.CreateHitFlash`'s existing taser
  color. Combined with the knockdown lean this reads as convulsing on the ground.
- Flagged, not fixed: driving `transform.rotation` directly outside `FixedUpdate` can
  visibly jitter against Rigidbody interpolation if either the Player or a dummy has
  **Interpolate** enabled — no way to check without a live Editor. Also: re-stunning an
  actor mid-"Rising" recaptures a not-fully-upright rotation as the new "standing"
  reference and can compound into a steeper lean; rare and low-stakes, left unhandled.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session. This
  one needs an actual look before trusting it, more than the day's earlier changes.

### Run dust redesigned as a kicked burst, not appear-and-drift puffs

- User clarified the first pass read as footprint stamps rather than a dust-kick motion:
  puffs appeared roughly in place and drifted upward slowly, with no strong sense of
  being kicked by the foot.
- Reworked `RunDustEffect.Spawn`: 4 puffs per burst (was 2), launched with a fast initial
  velocity (1.8-3.2 vs 0.4-1.1) aimed backward opposite `moveDir` plus a randomised
  sideways scatter and upward lift, then bled off quickly by heavy drag (3.6 vs 1.8) so
  each puff snaps outward and hangs rather than flying off in a straight line. Scale ease
  raised (3.4 vs 2) so most of the growth happens immediately — a burst, not a slow
  inflate. Shortened duration slightly (0.28-0.42s vs 0.35-0.55s) for a snappier feel.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

### Running now kicks up ground dust

- User asked for a ground effect while running. Followed the same pattern
  `ExplosionEffect` already uses in this project: primitive spheres driven by `FxPart`
  (scale/color/velocity animated, self-destroying), rather than a Unity `ParticleSystem`
  asset — no precedent for particle system assets anywhere else in the project.
- New `RunDustEffect.cs` (static helper) spawns 2 small tan puffs per interval at the
  raycast-found ground point under the player. Its material is built at runtime in code
  (URP/Lit, transparent, matching how `FX_Smoke.mat` is configured) instead of an
  authored asset — this session has no live Unity Editor/MCP connection, so there was no
  way to wire up a material reference in the Inspector by hand; building it in code sidesteps
  that entirely.
- Wired into `PlayerController.FixedUpdate`: fires only while `IsRunning && grounded &&
  moveDir.sqrMagnitude > 0.01f`, throttled by `runDustInterval` (0.15s). No dust while
  walking, jumping, falling, or standing still.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

### Player movement split into walk (default) and run (Left Shift)

- User asked to treat the current speed as running and add a walking speed; clarified
  via a custom answer that walking should actually be the default (30% slower than
  current), running is a Left-Shift-held speed boost (50% faster than current), and
  wandering dummies should stay at walk pace since they're assumed to be carrying a
  drawing.
- "Current speed" was the scene's live `moveSpeed: 6` on `Player`, not the script's
  default of 5 — used 6 as the baseline per AGENTS.md (never trust a stale default over
  what's actually serialized). Walk = 4.2, run = 9.
- `PlayerController.moveSpeed` replaced with `walkSpeed`/`runSpeed` fields and an
  `IsRunning` property; `FixedUpdate` now picks `runSpeed` while Left Shift is held,
  `walkSpeed` otherwise. Grepped first to confirm no other script reads
  `PlayerController.moveSpeed`.
- Checked all four dummy prefabs (`WanderingCloneDummy`, `WanderingCloneDummyV2`,
  `HumanBaseDummy`, `AnimeGirlDummy`): `WanderDummyAI.moveSpeed` is 4.2 on every one,
  already exactly the new walk speed, so no dummy change was needed.
- Removing the field leaves `Player`'s old `moveSpeed: 6` as an orphaned line in
  `SampleScene.unity` — harmless (Unity ignores unknown serialized fields), cleared
  automatically the next time the Editor saves the scene.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

### Third-person free-look pitch capped at 85, not 90, looking straight down

- Follow-up to the entry below: user wants to look nearly straight down/up but flagged
  that a hard 90 is wrong — at exactly +/-90 the camera-to-target direction is parallel
  to `Vector3.up`, which is the degenerate case for `Quaternion.LookRotation` (undefined
  roll; the camera visibly snaps/flips). Changed `thirdPersonMinPitch`/`Max` to -85/85
  and added a comment explaining why 90 is avoided.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

### Third-person free-look pitch range widened to match first person

- User found the middle-mouse look-around pitch (-30 to 60) too restrictive and asked
  for the same range as first person. Changed `thirdPersonMinPitch`/`Max` defaults to
  -75/75, matching `minPitch`/`maxPitch`.
- Confirmed the scene's serialized `CameraPerspectiveController` on the Main Camera only
  stores `thirdPersonOffset` and `thirdPersonLookHeight` — the pitch-clamp fields aren't
  serialized there, so the new script defaults apply with no stale Inspector override.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

### Third-person camera orbit decoupled from the player's body rotation

- User corrected the previous entry below: pressing WASD must never change where the
  camera is looking. That entry had made the camera orbit follow `target.eulerAngles.y`
  (the player's facing, which `PlayerController` rotates to match movement direction),
  so strafing/backpedaling was visibly spinning the camera.
- Replaced that with a camera-owned `thirdPersonYaw`/`thirdPersonPitch` pair that has no
  read of the player's rotation at all — it is seeded once in `Awake` and from then on
  changes only while the middle mouse button is held. Released, it holds still (removed
  the "ease back to zero" behavior from the previous entry, since there is no longer a
  player-facing reference to ease back toward).
- Renamed `thirdPersonLookMinPitch`/`Max` → `thirdPersonMinPitch`/`Max`. Same default
  values, but a Unity field rename drops any previously serialized Inspector override —
  worth a quick check on the Main Camera if either was ever hand-tuned.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

### Middle-mouse hold now lets the player look around in third person

- Follow-up to the same-day auto-follow fix below: the user actually wanted direct mouse
  control, not just an automatic camera. Clarified via question that the trigger should
  be holding the middle mouse button (not always-on mouse look, to avoid breaking
  `WeaponAiming`'s cursor-position aim), and that middle-click should mean "look around,"
  not "switch first/third person" (V/C still owns that).
- `CameraPerspectiveController`: holding the middle mouse button in third person locks
  the cursor and feeds mouse delta into `thirdPersonLookYaw`/`thirdPersonLookPitch`
  (new pitch clamp fields `thirdPersonLookMinPitch`/`Max`), which are added on top of the
  player-yaw orbit from the earlier fix. Releasing unlocks the cursor and the look offset
  exponentially eases back to zero.
- Keyboard/movement untouched, as requested — `PlayerController` still reads
  `Camera.main.transform.forward`, so it automatically respects wherever the camera is
  currently looking.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

### Third-person camera now follows the player's yaw

- User reported the screen doesn't rotate in third person. Root cause:
  `CameraPerspectiveController.LateUpdate` added `thirdPersonOffset` straight to
  `target.position`, a fixed world-space offset regardless of which way the player faced
  (this was the documented design, not a regression).
- Confirmed with the user that the wanted fix was an automatic chase camera (offset
  rotates with player yaw), not mouse-driven orbit, since mouse-look in third person
  would conflict with `WeaponAiming`'s cursor-based aim.
- Fix: rotate `thirdPersonOffset` by `Quaternion.Euler(0, target.eulerAngles.y, 0)` before
  adding it to the target position. First-person mouse look is untouched.
- Not verified in Play Mode — no live Unity Editor/MCP connection in this session.

## 2026-08-24

### Second key-art house started: Leo house (script written, not yet run/verified)

- Added `Assets/Scripts/Editor/LeoHouseBuilder.cs`: `Tools > Environment > Build Leo House
  (Key Art)` builds a white-walled, red-gable-roofed house at
  `Assets/Prefabs/Environment/House_Leo.prefab`, reusing `CottageBuilder`'s gable-roof
  construction (already visually confirmed in `SampleScene`) rather than the new cone
  technique, since the first key-art house is still unverified. New `Env_Leo*` materials
  and `Assets/Models/Environment/LeoGable.asset` are authored by the script, on their own
  paths so this build does not resize the cottage's or any other house's gable mesh.
- Also not yet run or verified in the Editor, same MCP limitation as the Moka house.

### Key-art houses were never placed in the scene — added a review placer

- User checked scale by entering Play Mode, and reported no visible change. Root cause:
  `KeyArtHouseBuilder` and `LeoHouseBuilder` only ever wrote prefab **assets**; nothing had
  instantiated either one into `SampleScene`, so Play Mode was showing the original
  `Cottage` instances the whole time, not the new houses at any scale.
- Added `Assets/Scripts/Editor/KeyArtReviewPlacer.cs`:
  `Tools > Environment > Place Key Art Houses For Review` instantiates both prefabs under
  a new `Environment/KeyArtReview` node at (0,0,80) and (15,0,80) — past
  `outerTreeRadius` (69.12 m), so they sit in the open ground outside the forest ring and
  do not clip the cliff, canopy, or the cardinal-point cottages. Re-running it replaces the
  previous review copies instead of stacking duplicates.
- Scene is intentionally not auto-saved by the tool, since another agent may share this
  editor session (per the existing note in `HANDOFF.md`); the user can save manually once
  satisfied. This is a temporary review placement only, not a layout decision.
- User reported the (0,0,80)/(15,0,80) spot still wasn't visible (too far to spot without
  deliberately navigating there). Reworked the placer to use the existing cottage ring
  instead: read `Cottage_East`'s actual transform out of `SampleScene.unity` (position
  `(30, 0, ~0)`, rotation matching `Quaternion.LookRotation(position.normalized)`) and
  placed the two review houses at the unused intercardinal angles, radius 30, right next
  to the cottages the user already knows the location of.

### Leo house given a real walkable interior and a working door

- User asked for doors that actually open/close and let the player walk inside — the
  houses so far were solid boxes with a purely decorative door panel on the surface.
- Added `Assets/Scripts/Environment/HouseDoor.cs`: press E in range to toggle the door
  open/closed, following the exact interaction convention already used by `NukeButton`
  (proximity check against the `Player` object, `E` key, `OnGUI` prompt). It lives on a
  hinge pivot at the doorway's edge; rotating the hinge swings the attached door panel
  like a real hinge instead of spinning it in place.
- Reworked `LeoHouseBuilder` (the box-shaped house) from one solid wall box into a hollow
  shell: `FrontWallLeft`/`FrontWallRight`/`FrontLintel` (split around a 1.3 m-wide, 2.2 m
  doorway), `BackWall`, `LeftWall`, `RightWall`, and a `Floor` flush with y = 0 so there is
  no step at the threshold. Removed the old single blanket `BoxCollider` on the root —
  each wall segment now keeps its own default primitive collider instead, which is what
  actually makes the doorway gap enter-able. Added `AddSolidBox` (keeps the collider) next
  to the existing `AddBox` (decorative, no collider) to keep both used clearly.
- The door panel (`DoorPanel`, child of `DoorHinge`) keeps its default BoxCollider and
  gets a kinematic `Rigidbody` so the moving collider updates correctly, matching how
  `PickupStunWeapon` and `DummyInteraction` handle other moving held/kinematic objects in
  this project. Moved the round window from the (now split) front wall to the back wall.
- **Moka's round house is not touched.** Hollowing a cylindrical wall needs different
  geometry (a tube, not four flat panels) and is deliberately left for a separate step.
- Not yet verified in the Editor — same MCP limitation as every prior piece. User needs to
  re-run `Build Leo House (Key Art)` and `Place Key Art Houses For Review`, then walk up
  and press E.

### Scale turned down again to 2x

- User asked for 2x instead of 3x. Same one-line change in both builders
  (`Vector3.one * 2f`). Not yet confirmed by the user at this value.

### Scale settled at 3x; the visibility issue was a missed step, not scale or a bug

- User confirmed the 10x houses actually appeared correctly at the intended location
  (radius-30 cottage ring) once all three menu items — Build Moka, Build Leo, Place Key
  Art Houses For Review — were run in order. The "still not visible" reports at 4x had
  nothing to do with scale or a code bug: some of the three steps were being skipped or
  run out of order after each code change, so the scene either had no instances yet or
  had stale ones. No compile errors were ever involved.
- 10x then read as too large next to the existing content, so scale was set to 3x (down
  from 10x, and up from the original 1x) — `Vector3.one * 3f` in both `KeyArtHouseBuilder`
  and `LeoHouseBuilder`. Confirmed visible and placed; not yet judged on proportion at 3x.

### Scale raised from 4x to 10x at user request; flagged a likely non-scale root cause

- User reported the 4x version still wasn't visible and asked for 10x. Changed both
  builders to `Vector3.one * 10f`. Flagged to the user before they re-run: at 4x the wall
  alone was already ~10.4 m tall (~5 characters stacked), which should not be missable if
  actually placed, so "still not visible" more likely means a compile error is silently
  blocking the menu items (or the review placer script) from running at all, not that the
  houses are still too small. Asked the user to check the Unity Console for red errors
  before re-running. Not yet confirmed either way — no MCP connection this session.

### Both key-art houses scaled 4x at user request

- User judged the first pass too small next to the 2.2 m character scale. Added a uniform
  `root.transform.localScale = Vector3.one * 4f` to both `KeyArtHouseBuilder` and
  `LeoHouseBuilder` right before the prefab save, rather than re-deriving every literal
  dimension — it preserves every proportion exactly and is easy to re-tune (change one
  number) if 4x turns out to be too much once someone can actually see it. Neither prefab
  has been built or viewed yet, so this is still an estimate, not a measured fit.

### First key-art asset started: Moka house (script written, not yet run/verified)

- Added `Assets/Scripts/Editor/KeyArtHouseBuilder.cs`, an editor tool following the
  existing `CottageBuilder.cs` pattern: `Tools > Environment > Build Moka House (Key Art)`
  generates a round cream-walled house with a faceted rose-red cone roof, a round window,
  and a door, saved to `Assets/Prefabs/Environment/House_Moka.prefab`. New materials
  (`Env_Moka*`) and a generated roof mesh asset (`Assets/Models/Environment/MokaRoofCone.asset`)
  are authored by the script itself, since — unlike the cottage materials — none of these
  existed yet.
- Purely additive: does not touch `Cottage.prefab`, `SampleScene`, or any existing asset.
- **Not verified.** This Claude Code session has no Unity MCP connection (only Figma/Google
  Drive MCP servers are attached), so the menu item has not been run and the console has
  not been checked from this side. The cone triangle winding was verified by hand (cross
  product against a concrete 4-segment case, cross-checked against the sign convention
  already proven correct in `CottageBuilder.GableMesh`), but that is not a substitute for
  seeing it render. Per the user's request to build the key-art direction "small piece by
  piece," this is the first piece; do not mark it done in `CURRENT_STATE.md` until someone
  runs the menu item in the Editor and confirms a clean console and a correct-looking mesh.

### Day/night key art registered as visual-identity reference (REF-0005, REF-0006)

- User supplied two key-art images for the game's own concept (matches the working title
  and catchphrase already in `GAMEPLAY_SPEC.md`): a day village scene and a night
  "mayhem" scene, same location, animal-mascot cast (raccoon painter, deer, crow, corgi).
- Moved from `Client/Docs/Project/images/` into `Client/Docs/Project/References/Photos/` under the
  project's naming convention and registered as REF-0005 (day) / REF-0006 (night) in
  `REFERENCE_INDEX.md`, status `candidate`.
- Decision recorded in `GAMEPLAY_SPEC.md`: this style is intended to **replace** the
  clay-humanoid cast, and day/night are meant to be one scene with a lighting transition,
  not two scenes. No house, environment, or character asset has been built yet — this
  pass is documentation/reference registration only, at the user's explicit request, to
  avoid building ahead of a confirmed art direction.
- 100% photographic reproduction of the key art in real-time 3D is not feasible (painterly
  static illustration vs. an engine-rendered asset); the plan is a stylised interpretation
  matching silhouette, palette, and character design, the same approach used for the
  existing clay characters and forest backdrop.

### Unity editor downgraded to 6000.3.22f1 and project migrated

- The user downgraded the Unity Editor and moved the project into a fresh
  `6000.3.22f1` project folder (`specialized_project`), matching the version named in
  the planning record. Previous documentation (`AGENTS.md`, `PROJECT_OVERVIEW.md`) had
  recorded `6000.5.4f1` as authoritative and explicitly said not to downgrade for that
  reason alone; that guidance is superseded by this user decision and both files are
  updated to name `6000.3.22f1` as current.
- Migrated by copying `Assets/`, `Packages/` (manifest + lock), `ProjectSettings/`
  (except `ProjectVersion.txt`, which stays on the new project's `6000.3.22f1`),
  `Client/Docs/Project/`, `GeneratedAssets/`, `.claude/`, `.github/`, `AGENTS.md`, `CLAUDE.md`
  from the old `Mychatgptproject` folder. `Library/`, `Temp/`, `Logs/`, and
  `UserSettings/` were deliberately not copied — they are editor-regenerated caches and
  carrying them across an editor downgrade risks import corruption.
- Verified every copied area byte-identical to the source via `diff -rq`, except a
  nesting bug in `ProjectSettings/Packages/` (source folder landed one level too deep
  because the destination already had a same-named folder); content was identical so
  nothing was lost, and the stray nested folder was removed.
- Opening in `6000.3.22f1` hit a blocking Package Manager error: `Packages/manifest.json`
  and `packages-lock.json` (carried over from the `6000.5.4f1` project) referenced
  `com.unity.modules.physicscore2d`, a built-in module that only exists on `6000.5.4f1`+
  (2D physics was split into a separate core module there) and cannot be resolved on
  `6000.3.22f1`. This blocked package resolution entirely, which is the likely real cause
  of the movement-not-working report investigated earlier the same day, not the
  `PlayerController` input code (arrow keys were already wired correctly there).
- Fix: removed `com.unity.modules.physicscore2d` from both `manifest.json` and
  `packages-lock.json`; `com.unity.modules.physics2d` (which already covers 2D physics on
  6000.3) was left in place. Project does not use 2D physics either way.
- Confirmed by the user: Retry succeeded, packages resolved cleanly, and movement works
  in Play Mode on `6000.3.22f1`. The `6000.5.4f1` -> `6000.3.22f1` migration is complete.

### Product concept synchronized from planning record

- Promoted the decisions in the 2026-08-21 planning DOCX into the canonical overview
  and gameplay specification while preserving the DOCX as the source meeting record.
- Defined the target as a four-player, third-person social party game with a repeating
  day drawing, anonymous night mayhem, and morning peer-review loop.
- Documented sabotage, defence, reinforcement, painting theft and ownership, score
  transfer, item drafting, thief penalties, and the proposed hybrid Unity/C++ authority
  model. Clearly separated all of them from the currently implemented physics sandbox.
- Replaced resolved product questions with concrete open decisions around victory,
  disconnects, theft rules, item balance, chat and safety, progression, platforms,
  accessibility, moderation, visual direction, and audio direction.
- Recorded rather than applied the source-version conflict: the meeting note names Unity
  `6000.3.22f1`, but `ProjectVersion.txt` remains authoritative at `6000.5.4f1`.
- Updated the documentation index. No Unity runtime or asset file was changed.

## 2026-08-21

### Hitscan rifle added

- Added `Assets/Scripts/Combat/HitscanGun.cs` and `Assets/Prefabs/RiflePickup.prefab`,
  placed as `RiflePickup_1` and `RiflePickup_2` near the existing weapon pickups.
- **Hitscan, not a projectile** — the request was for a weapon with no bullet drop, and
  nothing travelling means nothing can fall. Measured: firing at a target 26.8 m away, the
  impact point matched the straight ray to 0.000000 m of vertical deviation. The trade is
  no lead on moving targets.
- Reuses the existing stack: `WeaponAiming` for the aim point (screen centre in first
  person, mouse cursor in third), `FxPart` for the tracer, muzzle flash and impact sparks,
  `CameraShake`, and `ExplosionAudio` pitched up 2.9x for the report.
- Follows the weapon conventions already in the scene: `E` to pick up, `G` to drop, the
  shared `WeaponSocket`, the one-weapon-at-a-time guard, and an `OnGUI` prompt. Fires while
  left mouse is held, on a 0.14 s cooldown.
- The ray skips the shooter's own hierarchy and the held gun, otherwise the muzzle sits
  inside the player capsule and every shot hits the player.
- Knockback started at 6.5 m/s per shot and was cut to **1.8 m/s** after testing: eight
  rapid shots launched a dummy 227 m clean off the ground plane. At 1.8 a three-shot burst
  moves a target 2.46 m and it stays in the arena.
- Fixed a warning found in testing: `PickUp` assigned velocity to a Rigidbody that was
  already kinematic, which Unity rejects. The assignment is now guarded.
- Added `Env_GunBody` and `Env_GunAccent` materials.
- Verified in Play Mode: pick up, fire, drop, all with a clean Console.

### Landing stun capped at 2 seconds

- `StunnableActor.maxLandingStun` reduced from 5 s to 2 s at the user's request.
- The script default alone was not enough: every scene object and prefab had `5`
  serialised, so changing the default would have left the running game unchanged. Updated
  five prefabs (`TrainingDummy`, `WanderingCloneDummy`, `WanderingCloneDummyV2`,
  `AnimeGirlDummy`, `HumanBaseDummy`) plus the `Player` scene object through the Unity API
  rather than hand-editing YAML.
- The formula is untouched: `min(maxLandingStun, fallHeight * stunSecondsPerMeter)` with
  `stunSecondsPerMeter` still 0.8. Short falls still scale — a 1 m drop is 0.8 s — and the
  cap only bites above a 2.5 m fall.
- Verified in Play Mode by dropping all nine actors 12 m: every landing reported exactly
  2.00 s, against 5.00 s before the change.

### Nuke button, air-dropped bomb, and mushroom cloud

- Added a big red button at (22, 0, 22), the north-east corner of the arena, under
  `Environment/NukeButton`. Walk within 3.5 m and press `E`, matching the pickup
  convention already used by `BazookaWeapon`. Twenty-second cooldown; the cap physically
  depresses and springs back so the state reads without UI.
- `FallingNuke` drops a fat-man silhouette from 150 m at a fixed 62 m/s. It falls
  kinematically rather than under physics so the timing is always the same and nothing can
  deflect it, and it carries no collider so it never enters weapon or blast queries on the
  way down.
- `NukeStrike` handles detonation: a 65 m blast, a screen flash, a ground shockwave ring,
  a fireball, tumbling debris, a long-lived scorch, and the mushroom cloud.
- The blast uses `ForceMode.VelocityChange` rather than `Impulse`, so mass does not decide
  who survives — a 7 kg dummy and a 1 kg player launch together. `falloffPower` is 0.55,
  deliberately below 1, so bodies out at the arena edge still fly.
- The mushroom cloud is a stem of smoke puffs that rise on a staggered delay, then a
  domed cap that blooms once the column has had time to reach the top. That delay is what
  makes it read as a mushroom rather than a ball of smoke. Cap puffs are spread with a
  square-root radial distribution so they fill the disc evenly, and the rim rolls outward
  while the centre only lifts.
- Everything the cloud spawns is cosmetic: no colliders, no Rigidbodies, no shadows.
  It reuses `FxPart`, `CameraShake`, `ExplosionAudio`, and the existing `FX_*` materials
  rather than introducing a parallel effect stack.
- Gave `ExplosionAudio.Play` an optional `pitchScale` so the nuke can boom an octave down.
  Existing callers are unaffected by the default.
- Added `Env_ButtonPedestal`, `Env_ButtonCap`, `Env_ButtonStripe` materials.
- Verified in Play Mode at 0.25 time scale: the bomb falls, detonates, and the cloud
  forms. All nine actors were displaced — Player 22.3 m, TrainingDummy 58.9 m, the rest
  5 to 15 m — and most picked up a landing stun. Everyone stayed inside the 90 m ground
  plane. Console clean.

### Arena widened again and four cottages placed

- Second 1.2x pass on the backdrop: `clearRadius` 28.8 to 34.56, `cliffRadius` 37.2 to
  44.64, `outerTreeRadius` 57.6 to 69.12, with counts scaled to match (`cliffSegments` 34
  to 41, trees 41/62 to 49/74, shrubs 48 to 58, rim canopy 26 to 31, patches 22 to 26).
- **Widened the `Ground` plane from scale 15 to 18**, 150 m to 180 m. This was forced:
  outer canopies already reached 73.8 m against a 75 m half-extent, so another 1.2x would
  have left the tree line hanging off the edge of the world. The plane carries a
  MeshCollider, so the walkable floor grew with it.
- Added `Assets/Scripts/Editor/CottageBuilder.cs` and `Assets/Prefabs/Environment/Cottage.prefab`:
  walls, gabled roof, two gable ends, door, two windows, and a chimney, about 6.3 m wide
  and 5.3 m tall against a 2.2 m character.
- Added four flat materials in the existing `Env_*` family: `Env_HouseWall`,
  `Env_HouseRoof`, `Env_HouseDoor`, `Env_HouseWindow`.
- Placed `Cottage_North/East/South/West` at radius 30 under `Environment/Cottages`, each
  turned so its door faces the arena centre.
- **The cottages carry colliders, unlike the backdrop.** They sit inside the playable area,
  so walking through one would read as a bug. One box on the root covers the walls; the
  roof overhang is deliberately left non-solid so nothing snags on it. Dummies now path
  around them and rockets detonate against them.
- Three bugs fixed while building the cottage: the roof slabs were rotated with the wrong
  sign and formed a valley instead of a peak; the procedural gable mesh was not serialised
  into the prefab, leaving `sharedMesh` null, so it now saves to
  `Assets/Models/Environment/CottageGable.asset` first; and winding the gable both ways
  made `RecalculateNormals` cancel the normals and render it black, so it is now
  single-sided with the back gable rotated 180 degrees.
- Backdrop renderers 940 to 1,107, still zero colliders. A `Physics.OverlapSphere` to 45 m
  returns the pre-existing gameplay objects plus the four cottages and nothing else.
- Verified in Play Mode: rays from the arena centre stop at 27.8 m on three of the four
  cottages, matching a 4.4 m deep house centred at 30 m. Console clean.

### Arena widened 20 percent

- Scaled the backdrop ring radii by 1.2: `clearRadius` 24 to 28.8, `cliffRadius` 31 to
  37.2, `outerTreeRadius` 48 to 57.6.
- Scaled the counts with them so the wall keeps its density — the circumference grew 20
  percent, and leaving the counts alone would have opened gaps between cliff segments.
  `cliffSegments` 28 to 34, `innerTreeCount` 34 to 41, `outerTreeCount` 52 to 62,
  `shrubClusterCount` 40 to 48, `rimCanopyCount` 22 to 26, `groundPatchCount` 18 to 22.
- Tied the overhead canopy's inner radius to `clearRadius` instead of a hardcoded 16, so
  it moves outward with the arena rather than hovering over the middle.
- Removed `innerTreeRadius`, a public field that was never read — the inner ring has
  always been driven by `clearRadius + 1`. It would have misled anyone tuning the arena.
- Clear floor radius grew from about 17 to about 21 metres; usable area is up roughly 44
  percent, since area scales with the square of the radius.
- Renderers went from 769 to 940. Colliders remain zero, and a `Physics.OverlapSphere`
  out to 60 m still returns only the 18 pre-existing gameplay objects.
- Everything still fits the 150 x 150 ground plane: the outermost trunk sits at 57.6 m
  against a 75 m half-extent.

### Two downloaded human models rigged and added

- Received `one_one.glb` (anime girl, textured) and `HUMAN.blend` (grey base mesh).
  **Neither was rigged** — no armature, no vertex groups — so neither could walk, be
  stunned, or take knockback as delivered.
- Moved both raw sources out of `Assets/` into `Client/Docs/Project/SourceModels/AnimeGirl/` and
  `Client/Docs/Project/SourceModels/HumanBase/`, and deleted the orphaned `.meta` files Unity had
  already generated. Left in place they would have added 26 MB of unreferenced PNGs and a
  43 MB GLB that Unity cannot read.
- Added `Client/Docs/Project/SourceModels/rig_humanoid.py`: one parameterised Blender script that
  joins the meshes, normalises to 2.2 m with feet at z = 0, measures joint positions from
  the geometry, builds the project's seven-bone rig, skins it, drops the arms from
  T/A-pose, and exports FBX plus textures.
- Weighting went through three attempts. Blender's bone-heat solver left 80,514 of 95,128
  vertices unweighted on the garment-layered girl. An axis-aligned falloff then
  under-weighted the arms to 0.64, so they only rotated part of the way and tore the
  sleeves open. The final scheme weights each vertex by inverse distance to the bone
  segments, which needs no per-model tuning and left zero unweighted vertices.
- Exported textures explicitly: GLB images arrive packed with no filepath, so the FBX
  exporter had been shipping none. Dropped the unused glTF roughness maps (URP wants
  smoothness in an alpha channel) and capped the 4K sources at 2048 on import.
- Added `AnimeGirlDummy.prefab` and `HumanBaseDummy.prefab` plus six URP materials for the
  girl and one flat material for the mannequin, all under `Assets/Materials/Characters/`;
  placed one of each in `SampleScene`. Scene roots went from 20 to 22.
- Verified in Play Mode: both walk, their rigs deform, and a rocket blast knocks them down
  with the full 5.00 s landing stun. Console clean.

### ClayHumanoidV2 characters added to the scene

- Added `Assets/Prefabs/WanderingCloneDummyV2.prefab`, a copy of the V1 wandering dummy
  with its `ClayVisual` subtree replaced by the V2 model. Component set is identical.
- Placed two instances in `SampleScene`: `ClayDummyV2_1` at (-5.5, 1, 4.5) and
  `ClayDummyV2_2` at (6.5, 1, -4.5). Scene roots went from 18 to 20.
- Interpreted the request as additive: V1 stays on the Player and the three original
  wandering clones, so both models are now visible in the game side by side.
- Verified in Play Mode that the V2 rig deforms and the dummies wander; Console clean.

### ClayHumanoidV2 built as an alternative character model

- Added a second, independent take on the `REF-0001` clay figure. Nothing in the
  existing V1 pipeline, the scene, or either character prefab was modified.
- New files only: `Client/Docs/Project/SourceModels/ClayHumanoidV2/create_clay_humanoid_v2.py`
  and `ClayHumanoidV2.blend`, plus `Assets/Models/Characters/ClayHumanoidV2.fbx`.
- Differences from V1, driven by the reference: an egg head that is taller than wide
  rather than a near-sphere; limbs built as true capsules with circular cross-sections
  and domed ends; a chest dome that gives a sloping shoulder line instead of a square
  bevelled box; shorter, stubbier arms hugging the body.
- V2 is 12,376 verts / 22,172 tris against V1's 16,812 / 30,164, about 26 percent lighter.
- The rig keeps V1's seven bone names and hierarchy, so V2 is a drop-in replacement for
  `ClayRigDriver` if it is ever adopted.
- Comparison render: `Assets/Screenshots/clay_v1_v2_compare.png` (V1 left, V2 right).
- The Player and `WanderingCloneDummy` still use V1. No swap was performed.

### Bazooka aiming, rocket arc, and smoke trail

- Added `WeaponAiming`, which resolves the aim point by casting from the camera and
  ignoring the shooter's own hierarchy.
- Fixed third-person aiming: it used `muzzle.forward`, and since the player body only
  yaws, every rocket flew dead horizontal. Third person now aims through the mouse
  cursor, which is already visible and unlocked in that mode.
- Fixed first-person aiming: firing along `camera.forward` from the muzzle sent the
  rocket on a path parallel to the crosshair, offset by the muzzle position. The launch
  direction is now muzzle-to-aim-point, so the shot converges on the reticle.
- Added a yellow cursor crosshair in third person while the bazooka is held, and updated
  the on-screen prompt to mention aiming.
- Clamped the aim screen point to the viewport after observing the cursor report
  coordinates outside the game view; unclamped it would extrapolate the ray beyond the
  camera frustum and send the shot somewhere unrelated to the crosshair. The crosshair is
  drawn from the same clamped point, so marker and rocket cannot disagree.
- Added `gravityScale` (0.35) applied in `FixedUpdate`, plus velocity-aligned rotation, so
  the rocket arcs and noses over. At 24 m/s the drop is about 0.3 m at 10 m and 1.2 m at
  20 m, which stays inside the 4.5 m blast radius across the arena.
- Added a `TrailRenderer` smoke trail to the Rocket prefab with a new `FX_RocketTrail`
  material. The trail is detached on detonation so it fades instead of vanishing.
- Camera controls, movement, and the camera rig were deliberately left unchanged.

### Stray edit-mode rockets removed from the saved scene

- While testing the explosion work, a scripted rocket spawn ran after a Play Mode session
  had silently ended, so two `Rocket(Clone)` objects were created in the **edit-mode**
  scene instead of a throwaway play session.
- Another agent saved `SampleScene.unity` before they were noticed, persisting them. Every
  Play Mode run then began with two phantom explosions as their six-second lifetimes ran out.
- Removed both and re-saved. Verified the scene back at 18 roots and confirmed
  `m_Name: Rocket(Clone)` no longer appears in the `.unity` file.
- Two rules came out of this and are now applied to every scripted spawn: guard on
  `Application.isPlaying` and abort otherwise, and verify the saved file on disk rather
  than trusting the in-memory scene. The two disagreed here — the loaded scene reported
  itself clean while the `.unity` file still contained the objects.

### Rocket explosion rebuilt

- Replaced `Rigidbody.AddExplosionForce` with a shaped falloff (`falloffPower`) plus an
  impulse torque, so unconstrained bodies tumble instead of sliding.
- Fixed a blast-direction bug: a body resting slightly below the blast centre was pushed
  straight into the ground. Direction is now measured from an origin sunk by
  `upwardsModifier`, matching Unity's own convention.
- Replaced the single expanding sphere with `ExplosionEffect`: core flash, ten fireball
  puffs, embers, rising smoke, a ground shockwave ring, tumbling debris, a fading scorch
  mark, and a decaying point light. Shipped as `Assets/Prefabs/FX/ExplosionEffect.prefab`
  with seven new transparent URP materials under `Assets/Materials/FX/`: `FX_Flash`,
  `FX_Fire`, `FX_Ember`, `FX_Smoke`, `FX_Shockwave`, `FX_Scorch`, `FX_Debris`.
- Added `FxPart` to animate each element's scale, tint, and ballistic motion, writing
  colour through a `MaterialPropertyBlock`.
- Added `CameraShake` on the Main Camera at execution order 200 so it layers on top of
  `CameraPerspectiveController`.
- Added `ExplosionAudio`, which synthesises the blast sound at runtime; no audio asset
  was added to the project.
- Removed the superseded `ExplosionVisual` class and the now-unused `explosionMaterial`
  and `visualDuration` fields from `RocketProjectile`.
- Fixed two defects found during testing: destroying the point light failed because URP
  attaches `UniversalAdditionalLightData`, and `FxPart` threw `ArgumentNullException`
  after a Play Mode domain reload cleared its `MaterialPropertyBlock`.
- Verified across four Play Mode sessions; the final run produced zero Console errors.

### Clay character surface and proportions polished

- Re-read `REF-0001` and identified the prior narrow waist, swollen shoulders, and
  metaball ripples as inconsistent with the hand-rolled clay reference.
- Replaced metaball-only construction with controlled rounded mesh forms, voxel fusion,
  and Laplacian surface polishing.
- Changed the silhouette to a large round head, nearly straight rounded torso, slimmer
  hanging arms, and softly separated capsule-like legs.
- Increased the final skinned mesh from 4,685 to 16,812 vertices while retaining the
  seven-bone rig and legacy-pivot animation bridge.
- Verified the Player and clone prefab references, forced a walking test in Play Mode,
  and confirmed zero Unity Console errors.

### Forest backdrop converted to organic curved meshes

- Replaced hard cylinder cliff tiers with custom rounded terrace meshes.
- Replaced two-part straight cylinder trunks with single smoothly bent tube meshes.
- Replaced perfect sphere canopies with asymmetric smooth organic blob meshes.
- Added generated-mesh cleanup during rebuilds to prevent orphaned editor mesh data.
- Rebuilt and saved `SampleScene`; renderer count dropped from 1,069 to 769 while
  preserving zero colliders and deterministic seed output.
- Corrected initial triangle winding after visual QA and confirmed a clean rebuild with
  zero Unity Console errors.

### Seamless rigged clay character installed

- Replaced the visible Player and wandering-clone primitive parts with one smooth
  Blender-generated body mesh based on approved reference `REF-0001`.
- Added a seven-bone armature and smooth vertex weights; widened the shoulder bridge
  after close-up review so the arms merge into the torso without ball-joint gaps.
- Added `ClayRigDriver` to transfer the existing `Body`, `Head`, `HipL/R`, and
  `ShoulderL/R` procedural motion onto the new skinned rig in `LateUpdate`.
- Kept all legacy pivots, colliders, scripts, and weapon sockets, but disabled their
  renderers. Updated the camera controller to hide/show only `ClayVisual`.
- Saved editable Blender source, rebuild script, FBX, rollback prefabs, and visual QA images.
- Tested idle and forced movement in Play Mode; the Unity Console reported no errors.

### Cartoon forest backdrop added to SampleScene

- Registered `Client/Docs/Project/References/Photos/forestview.png` as candidate reference `REF-0002`
  and used it for style direction only.
- Added `ForestBackdropBuilder`, an editor-time generator producing a terraced cliff ring,
  inner/outer tree rings, shrub clusters, an overhead rim canopy, and flat ground tone patches.
- Parented the result under the pre-existing empty `Environment` root as `ForestBackdrop`
  rather than adding a new scene root.
- Removed the collider from every generated primitive and disabled its shadow casting, so
  the backdrop stays out of physics queries and does not shade the arena.
- Added eleven `Env_*` URP/Lit materials plus `Skybox_ForestSky`, replaced the `Ground`
  built-in default material, and replaced the scene skybox.
- Extracted `CartoonTree`, `CliffTier`, and `ShrubCluster` prefabs for later hand placement.
- Play Mode entered and exited successfully with no game-code errors.

### Clay character visual reconstruction

- Registered `Client/Docs/Project/References/Photos/images (1).jpg` as approved reference `REF-0001`.
- Rebuilt the Player and wandering clone silhouette with a large sphere head, capsule torso,
  close-set arms, and short rounded legs.
- Hid separate shoulder/hip caps, hands, and feet while preserving their hierarchy objects.
- Preserved animation pivots, gameplay scripts, collider, and weapon socket names.
- Saved pre-change Player and wandering-clone backup prefabs under `Assets/Prefabs/Backups/`.
- Captured scene and Play Mode validation images in `Assets/Screenshots/`.
- Play Mode entered successfully and produced no game-code errors.

### Mandatory AI preflight added

- Required every AI to inspect the current target files and related Unity assets before editing.
- Required checks for current-state/handoff documents, newer filesystem changes, active scene,
  and live Unity Console when available.
- Required handoff records to distinguish files inspected, files changed, and validation performed.

### Documentation layout simplified

- Consolidated all project documentation and external references under `Client/Docs/Project/`.
- Reduced reference storage to `References/Photos/` and `References/Videos/`.
- Removed the empty legacy `Docs/`, `Reference/`, and nested `Art/` directory trees.
- Clarified that the active Unity game is under `Assets/`.

### Shared AI documentation introduced

- Added canonical cross-agent instructions in root `AGENTS.md`.
- Added project overview, architecture, gameplay, controls, current-state, and handoff documents.
- Added shared photo/video indexing and license-recording guidance.
- No Unity gameplay asset or source file was changed by these documentation updates.
