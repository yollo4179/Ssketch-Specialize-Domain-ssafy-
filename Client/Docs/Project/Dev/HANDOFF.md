# AI Handoff

## 2026-12-09 — UDP 입력 틱 경로 대조

- 각 클라이언트에 별도 `-input-path-trace <파일>` 경로를 주면 입력 생성, UDP 송신 완료와
  실패, 호스트의 소켓 수신·디코딩·삽입, fallback과 프레임을 남긴다. 트레이스는 소켓
  버퍼나 입력 상태를 수정하지 않으며 쓰기 큐의 넘침은 별도 레코드로 기록한다.
- 2000과 2001의 시퀀스는 중계 앞뒤에서 다르다. 로그 대조 키는 방·월드·권위 세대·
  Entity·입력 틱이다. 송신 완료는 소켓 API 수용이고, 호스트 수신은 데이터그램 반환이다.
- 앞선 실험의 미관측 Held 124틱은 게스트별 49·36·39틱이었다. 해당 실험은 일반 입력의
  틱별 송신 기록과 fallback 틱 목록이 없어 최종 미도착 원인을 소급 분류할 수 없다.
- 실제 4인 인게임 F10 206.7906초 재검증에서 미관측 Held 93틱이 집계됐다. 9틱은
  생성 기록이 없었고 84틱은 생성됐으나 성공 송신 기록이 없었다. 네 프로세스의
  트레이스 누락은 0건이고, 호스트 삽입 기록을 비교한 결과는 기존 집계와 게스트별로 일치했다.

## 2026-12-09 — SSketch 인게임 F10 입력 계측

- 변경 범위는 `TestInputController`, 로컬 권위 입력 경로, `HostAuthorityWorldBridge`,
  `GuestFallbackInputDiagnostics`와 입력 로그 옵션이다. 로컬 캐릭터가
  `DontDestroyOnLoad`로 이동할 수 있으므로 F10 허용 여부는 활성 인게임 씬으로 판단한다.
- 호스트 F10이 연 206.7906초 동안 실제 확정된 게스트 틱을 별도로 센다. 지각 입력은
  해당 틱의 Resolve 시각과 입력 사본의 수신 큐 진입 시각을 같은 Stopwatch로 비교한다.
  관측이 끝날 때까지 수신된 사본이 없으면 미관측으로 남긴다.
- Unity Editor의 라이선스 오류로 새 Player를 빌드할 수 없어, 창모드 실측에는 같은 Unity 버전의
  기존 Development Player 자산과 해당 소스에 계측 변경을 합쳐 컴파일한 어셈블리를 사용했다.
  현재 체크아웃 C#은 별도로 컴파일했고, fallback 분류 검증 8개를 통과했다.
- 로컬 서버와 4개 창의 인게임 검증에서 호스트 키 입력 `automatic=0`과
  206.7906초 완결을 확인했다. 게스트 확정 틱 37,221개 중 실제 입력 36,815개,
  Held 387개, Neutral 19개였다. 인게임 측정 구간의 Jump 최초 삽입 165건은 모두 수용됐다.
- 집계 결과와 실험 조건은 저장소 루트의 [SSKETCH_INPUT_METRICS.md](../../../../SSKETCH_INPUT_METRICS.md)에 기록한다.

## 2026-09-23 — 우클릭 조준·게스트 대각선 이동 카메라 떨림 보정

- 증상은 두 경로였다. 게스트 reconcile은 물리 root를 즉시 되돌리고 `VisualRoot`에만
  0.15초 표시 오프셋을 적용했는데, `CameraTarget`은 물리 root의 자식이라 30Hz 확정 위치를
  그대로 따라갔다. 캐릭터는 부드러워도 배경은 W+A 이동 중 스냅샷 주기로 흔들릴 수 있었다.
- `HostAuthorityLocalCharacter.GetPresentationOffset()`이 해당 렌더 프레임의 표시 보정을
  한 번만 계산한다. 카메라 전략 컨텍스트가 같은 오프셋을 `CameraTarget`에 더해 1인칭,
  3인칭, 견착이 모두 캐릭터 외형과 같은 화면 위치를 따른다. 물리 root와 충돌 판정은
  기존처럼 즉시 확정 위치로 복원한다.
- 3인칭과 견착이 공유하는 SphereCast가 `_collisionMask = ~0`으로 자기
  `CharacterController`와 손에 든 무기 콜라이더도 후보에 넣고 있었다. 단일 SphereCast를
  NonAlloc 다중 hit 검사로 바꾸고 로컬 플레이어 계층을 제외한 가장 가까운 외부 장애물만
  선택한다. 벽 관통 방지는 유지한다.
- 변경 파일: `HostAuthorityLocalCharacter`, `PlayerCameraController`,
  `CameraStrategyContext`, `FirstPersonCameraStrategy`, `ThirdPersonCameraStrategy`, 관련 문서.
- 검증: `dotnet build Assembly-CSharp.csproj -v:q` 오류 0, 기존 경고 5개.
  Unity Play Mode와 실제 호스트/게스트 2인 접속은 실행하지 않았다. 우클릭 홀드 상태의
  정지·이동과 게스트 W+A/W+D 대각선 이동을 다음 육안 검증에서 확인해야 한다.

## 2026-09-23 — 로켓런처 버그 넷과 수평 넉백 추가

- **자기 부양 + 상대 무반응(같은 원인).** 호스트는 자기 공격을 같은 프레임에 판정하는데,
  연출용 로켓이 그 순간 총구에 생기고 `SphereCollider`를 단다. `TryFirstHit`이 자기 몸과
  든 무기만 건너뛰고 탄은 걸러내지 않아, 레이가 자기 로켓을 맞고 착탄점이 총구 앞으로
  잡혔다. 폭심이 발밑이니 본인이 뜨고, 멀리 있는 상대는 반경 밖이라 아무 일도 없었다.
  보이는 로켓은 물리로 계속 날아가 "탄은 정상"으로 보였다. 게스트는 입력이 호스트에
  닿을 때쯤 탄이 지나가 있어 증상이 없었다. → `IsProjectile` 검사 추가.
- **이중 적용 창.** `IsHostJudged`가 무기 복제본의 `IsConfigured`만 보므로 스폰 확정이
  늦으면 잠깐 false다. 그 사이 발사하면 로컬 탄과 호스트 확정이 겹친다. →
  `IsHostJudged || MatchIdentity.IsNetworked`.
- **수평 넉백.** `ResolveBlastCenter`가 직격 시 폭심을 대상 몸 중심에 두므로
  `targetCenter - (center - up*UpwardOffset)`가 위쪽 벡터 하나가 된다. →
  `BlastProfile.ImpactPushRatio`로 탄 진행 방향의 수평 성분을 더한다. 로컬 로켓은
  `transform.forward`, 호스트는 공격 방향을 넘겨 두 경로가 같은 값을 쓴다.
- **공중 기절 깜빡임.** `HostAuthorityWorldBridge`가 `IsIncapacitated`일 때
  `stunUntilTick = HostTick + ceil(StunRemaining * Hz)`를 싣는데, 비행 중에는 기절이
  시작 전이라 `StunRemaining`이 0이다. `Mathf.Max(1, ...)` 때문에 `지금+1틱`이 나가
  받는 쪽이 한 프레임 만에 풀고 다음 스냅샷에 다시 걸었다. 호스트 화면의 게스트는
  `IsIncapacitated`를 직접 읽어 정상이었고 당한 본인만 깜빡였다. →
  `IncapacitatedRemaining`이 `_pendingLandingStun`을 알려 준다.
- **그림 드롭 시점 불일치.** 드롭 판정이 `IsStunned`만 봐서 원래는 착지 후에 놓는 것이
  맞았는데, 게스트는 스냅샷이 `IsStunned`를 켜 줘 우연히 제때 놓고 있었다. 호스트는
  자기를 그 경로로 되돌리지 않아 혼자 늦었다. → `IsIncapacitated`로 바꿔 양쪽을 맞췄다.
- 바꾼 파일 7개: `BlastImpulse` · `RocketProjectile` · `HostAuthorityCombatPresenter` ·
  `CatalogWeapon` · `StunnableActor` · `HostAuthoritativeCharacter` · `PlayerInteractor`.
- 검증: 런타임·Editor·테스트 627개 소스 컴파일 오류 0. 4인 Play Mode에서 호스트·게스트
  양쪽 화면으로 전 항목 확인. 테스트용 임시 설정(밤 600초, 로켓런처 고정 지급)은
  되돌렸다.
- 남은 일: `ImpactPushRatio` 기본 1.0이 세거나 약하면 그 상수 하나만 조정하면 된다.
  수직과 맞먹게 하려면 `UpwardBoost`와 같은 값(2.0)을 주면 된다.

## 2026-09-23 — 기절 시 그림 드롭이 동작하지 않던 문제

- 증상: 밤에 그림을 들고 기절해도 그림을 계속 들고 있었다.
- 원인: 드롭 코드(`PlayerInteractor.CheckCarryDisruption`)는 있었지만 `Update()`에서
  `if (!PlayerActionGate.CanInteract) return;` **뒤**에 호출되고 있었다.
  `CanInteract => !IsUIBlocking && !IsIncapacitated` 이고 `IsIncapacitated`가
  `IsStunned || 날아가는 중` 이므로, 기절하면 `Update()`가 드롭 코드에 닿기 전에 반환했다.
  엣지 트리거라 기절이 풀린 뒤에도 엣지가 잡히지 않아 영영 실행되지 않았다.
- 조치: `CheckCarryDisruption()` 호출을 게이트 위로 한 줄 옮겼다. 로직은 그대로다.
  입력을 읽지 않는 함수라 게이트 위에서도 조작이 새지 않는다. 이유를 주석에 남겼다.
- 놓기 경로는 원래 정상이었다 — `Drop()` → `RequestRelease()` →
  `NetworkedCarryArbiter.HandleReleaseRequest()` → 서버 `DropAsync`. 중재자에는 기절
  차단이 없어 불리기만 하면 서버 확정까지 간다.
- 바꾼 파일: `Assets/Game/Features/Player/Runtime/PlayerInteractor.cs` 하나뿐이다.
- 검증: 런타임·Editor·테스트 627개 소스 컴파일 오류 0. Play Mode 미검증.
- 남은 일: (1) Play Mode에서 맨손 기절 드롭과 검거 토스트 확인. (2) 폭발로 날아가는
  동안에도 놓게 할지 결정 — 판정 조건을 `IsIncapacitated`로 바꾸면 되지만, 그림이
  피격 지점에 떨어질지 착지 지점에 떨어질지가 달라진다.

## 2026-09-23 — 데스매치 지형 가장자리 옆면 보완

- 확인: `DuelArenaBuilder`, `DuelArenaBootstrap`, 결투장 설정/프리팹. 낙사를 위해 외곽 장애물과 보조 바닥을 비활성화하지만 Terrain의 열린 옆면을 가리는 메시가 없었다.
- 변경: `DuelArenaBuilder`에 경계 높이 샘플 전체를 따라 아래로 이어지는 `TerrainEdgeSkirt` 생성과 `Repair Terrain Edges` 메뉴 추가. 전용 `DuelArenaEdgeSkirt.asset`을 `PF_DuelArena`에 저장하고 기존 `ObsidianSilhouette` 재질 사용. 재생성 시에도 적용하며 메시 GUID 유지. 충돌체는 추가하지 않았다.
- 검증: Unity 컴파일 후 Console 오류 0. 저장된 프리팹 메시 2,056 정점/2,048 삼각형, 지형 경계 오차 0, 외향 법선 내적 최소 0.99999994, 옆면 충돌체 0. `git diff --check` 통과. StartScene 유지, dirty=false. 실제 Play Mode 화면 및 온라인 낙사 재검증은 미실행.


## 2026-09-22 — 3D 엔딩 액자를 전체 최고점 그림으로 수정

- 원인: `MatchResult`에는 전체 최고작 `BestPainting`과 우승자 개인 최고작 `ChampionArtwork`가 따로 있는데, 3D `EndingCelebration`만 후자를 사용했다. 누적 우승자와 단일 최고작 작가가 다른 2인 테스트에서 다른 그림이 걸렸다.
- 수정: 3D 엔딩도 모든 참가자·모든 라운드의 `BestPainting`을 사용한다. 캡션은 `전체 최고점 작품`, 서버 사람 평가 평균 `/ 5`, 작가와 라운드를 표시한다.
- `BestPaintingRound`를 함께 보존하며 동점이면 먼저 기록된 작품을 유지한다. 에디터 엔딩 미리보기도 같은 전체 최고작 경로를 사용한다.

## 2026-09-22 — 엔딩 대표작 점수를 사람 평가 평균 5점 만점으로 통일

- AI 판정은 현재 대표작 선정과 점수에 반영하지 않는다. `PaintingReview.CombinedRoundScore`는 서버가 확정한 사람 평가 평균만 사용한다.
- 평가 입력은 1인당 0~5이고, 서버가 보내는 평균을 그대로 대표작 후보 점수로 보존한다. 4.5 같은 소수 평균을 정수로 반올림한 뒤 비교하던 경로를 수정했다.
- `EndingCelebration` 대표작 캡션은 `평점 x / 5`, 기존 IMGUI 최고작 캡션도 `x / 5점`으로 표시한다. 전체 라운드에서 우승자가 그린 작품 중 가장 높은 평균 작품을 고르는 동작은 유지한다.
- 서버 패킷 형식 변경 없음.

## 2026-09-22 — 데스매치 일반 페이즈 HUD 숨김

- `UI_DayStatus.Render()`가 `PhaseController.IsDeathmatchRunning`을 확인한다. 결투 무대가 열리면 오늘의 주제, 오늘의 목표, DAY/시간 카드 전체를 비활성화한다.
- 서버 데스매치는 일반 `CurrentPhase`를 직전 값으로 유지하므로 `IsMatchOver`나 페이즈 enum만으로 숨기면 안 된다. 실제 `DuelArenaStage.IsRunning`을 기준으로 삼았다.

## 2026-09-22 — 결투 데스매치가 끝나지 않는 문제: 넉백 가열과 기절 띄우기

- 증상: 맨손으로는 상대를 장외로 밀어낼 수 없어 결투가 사실상 끝나지 않았다.
- 원인: 밀침이 1.2 m/s 인데 걷기가 4 m/s 다. `CharacterMotor`가 넉백을 피격자 입력
  위에 더하므로(`horizontal + _externalVelocity`), 걸어 나오는 것만으로 상쇄된다.
  감쇠 4 m/s² 기준 한 대당 이동이 18cm 라, 시작 링 9m 에서 무대 끝 20m 까지 밀려면
  61대를 연속으로 맞혀야 했다.
- 문턱: 순 이동은 P(P-2w)/(2D) 이므로 밀침 P 가 상대 이동속도 w 의 두 배를 넘어야
  한다(걷기 8, 달리기 14). 감쇠 D 와 무관하며 D 는 거리만 정한다.
- 조치 1 — `DuelCombatEscalation` 신설. 결투 경과에 따라 밀침과 띄우기를 선형으로
  키운다. `DuelArenaStage`가 `TryOpen`에서 켜고 `Tick`으로 시간을 흘리며 `Close`에서
  끈다. 동시 장외 재시작(`Bout.Reset`)에서는 경과를 되감지 않는다 — 되감으면 같은
  교착이 처음부터 반복된다.
- 조치 2 — `BareHandAttack.ApplyImpact`에 `pushScale`·`launchSpeed` 인자를 추가했다.
  기절이 걸린 타격에서만 `ApplyMotorBlast`로 수직 속도를 더한다. 수평은 `PushBack`이
  이미 배율을 실어 밀었으므로 띄우기는 수직만 더한다.
- 피격 경직은 사용자 결정으로 넣지 않았다. 대신 띄우기가 같은 역할을 한다 — 공중
  가속 8 m/s²는 지상 12 m/s²보다 낮고, 착지까지 `IsIncapacitated`로 조작이 막힌다.
- 바꾼 파일: `DuelCombatEscalation.cs`(신규), `DuelCombatEscalationTests.cs`(신규),
  `DuelArenaConfig.cs`, `BareHandAttack.cs`, `DuelArenaStage.cs`,
  `HostAuthorityCombatPresenter.cs`, `PlayerBasicAttackState.cs`.
- 서버는 건드리지 않았다. 결투 순위는 호스트가 2303으로 제출하므로 전부 클라이언트
  범위다.
- 검증: `CompileClient.ps1` 런타임 495개 오류 0. Editor·테스트를 포함한 617개 소스
  동시 컴파일 오류 0. Unity Test Runner와 Play Mode는 실행하지 않았다.
- 남은 일: (1) Play Mode에서 실제 장외가 나는지, 띄우기 후 착지 기절이 제대로 걸리는지
  확인. (2) `DuelArenaFallCatcher`가 띄워 날아간 사람을 먼저 받아 버리지 않는지 확인.
  (3) 서로 안 맞히면 여전히 판이 끝나지 않는다 — 절대 상한은 아직 없다.

## 2026-09-22 — 캐릭터별 닉네임 배치 마커

- 현재 게임 카탈로그에 연결된 Humanoid 플레이어 프리팹 5종의 루트에
  `NicknamePlaceholder` 자식을 추가했다. 초기 높이는 각 캡슐 상단보다 0.8m 위이며,
  프리팹에서 마커의 로컬 위치를 옮겨 캐릭터별 닉네임 위치를 조절할 수 있다.
- `PlayerNameplate`는 마커가 있으면 그 월드 위치에 배치하고, 없는 구형 프리팹은
  기존 머리 뼈 + 1.0m 기준을 사용한다. 스킨 변경 시 `CharacterSkinSwapper`가 새 마커를
  외형과 함께 옮겨 이름표 참조를 다시 연결한다.
- Runtime C# 빌드 성공(기존 경고 6개). Unity Play Mode에서 실제 배치 확인은 미실시다.

## 2026-09-22 — 대기방 스킨 교체 시 CharacterController 설정 반영

- 로컬 스킨 변경은 프리팹 루트를 교체하지 않고 `CharacterSkinSwapper`가 외형만 옮기는
  경로였다. 따라서 처음 생성된 플레이어의 `CharacterController` 설정이 계속 남았다.
- 새 프리팹의 `CharacterController` 설정을 기존 컴포넌트에 복사하도록 수정했다.
  루트 참조를 유지하면서 반지름·높이·중심·경사·계단·skin width 등 스킨별 값을 반영한다.
  어느 한쪽에 컨트롤러가 없으면 외형도 교체하지 않고 경고를 남긴다.
- 현재 저장소의 돼지·강아지·고양이·병아리·토끼 프리팹은 주요 컨트롤러 수치가 같다
  (높이 1.65, 반지름 0.3, 중심 y 0.855, skin width 0.03). 스킨별 차이를 눈으로
  확인하려면 각 프리팹의 저장된 값을 다르게 설정해야 한다.
- `dotnet build Client/Assembly-CSharp.csproj --no-restore -v:q` 성공(기존 경고 6개).
  Unity Play Mode에서 스킨별 충돌체 전환과 호스트·게스트 동작 확인은 미실시다.

## 2026-09-22 — Humanoid 무기 상하 반전 보정

- `CharacterRig.ItemGripCorrection`을 손 본 기반 아이템 소켓에 적용한다.
  Humanoid 프리팹 5종은 `(0,0,180)`, Legacy는 기본 0이다. 원격 무기 소켓과
  Humanoid 아이템 쇼케이스도 동일하게 보정했다.
- `HumanoidPlayerMigration` 재실행 시에도 보정값이 유지된다. Runtime/Editor
  C# 빌드 오류 0. Unity Play Mode에서 외형 검증은 미실시다.


## 2026-09-22 — Humanoid 아이템 플레이 테스트

- `Assets/Game/Tools/Scenes/HumanoidItemGameplay{Pig,Dog,Cat,Chick,Bunny}.unity`를
  InGameSandbox 기반으로 추가했다. 실제 InGameEntryPoint가 플레이어를 생성하고
  오프라인에서 구현 아이템 7종을 배치한다.
- 테스트 씬에서만 G로 현재 아이템을 버리고 낮에도 장착 아이템을 사용할 수 있다.
  WASD/Shift/E/좌클릭 등은 기존 입력·상호작용·무기 로직을 따른다.
- `dotnet build Client/Assembly-CSharp.csproj --no-restore -v:q`: 오류 0,
  기존 경고 6. Unity Play Mode의 육안 및 입력 검증은 미실시.

## 2026-09-22 — 그림 운반 감속 30%

- 브랜치: `feature/slowdown-holding-paint` (`origin/develop` 최신 pull 후 분기).
- 감속 기준은 `PaintingLedger.CarryMoveSpeedRateBp = 7000` 한 곳이다. 자기/상대 그림 또는
  소유권 변경 여부를 보지 않고 `WorldObjectKind.Painting`의 현재 Holder 전부에 적용한다.
- `PaintingNetworkBridge`가 로컬을 포함한 Holder 집합을 `InGameEntryPoint`에 전달한다.
  `InGameEntryPoint`는 로컬 예측의 `HostAuthorityLocalCharacter`와 호스트 권위 actor의
  `CharacterMotor`, 원격 상체 운반 자세를 함께 갱신한다.
- `HostAuthorityWorldBridge`는 새 actor를 등록할 때 현재 Holder 상태를 복원하고, snapshot의
  Carrying flag와 `MoveSpeedRateBasisPoints`를 각각 운반 여부와 7000/10000으로 기록한다.
  따라서 호스트 권위 이동과 게스트 prediction/reconciliation이 같은 배율을 사용한다.
- `PaintingLedgerTests`에 자기 그림/남의 그림 모두 7000, 드롭 후 10000 복구 검증을 추가했다.
  Runtime과 Editor 테스트 어셈블리 C# 컴파일은 성공했다. Unity Test Runner와 실제 호스트·
  게스트 동시 플레이 확인은 남아 있다.
- 이전 작업의 `stash@{0}`은 건드리지 않았다. 작업 전부터 내용 diff 없이 수정 표시만 나는
  `InGameMenuController`, URP 설정 4종, `EditorBuildSettings`도 수정하지 않았다.

## 2026-09-22 — 평가 WindowRoot · 페이즈 전환 PopupRoot · ESC 메뉴 레이어 재배치

- 브랜치: `insert-recentUI-into-properLayer`.
- `EvaluationCutscene`은 결과 패널을 더 이상 자기 Transform 아래에 두지 않고
  `GameInstance.Current.Services.UI.Root.WindowRoot`에 생성한다. 독립 Canvas 정렬을 끄고
  전체 화면 RectTransform으로 맞추며, 컷신 파괴 시 이벤트 해제와 패널 파괴를 직접 한다.
- `PhaseTransitionCutscene`은 `Overlay`를 `PopupRoot`의 전체 화면 자식으로 생성한다.
  공용 Canvas를 사용하므로 기존 `sortingOrder=5000`은 없다. UIRoot는 씬보다 오래 사므로
  컷신 `OnDestroy`에서 외부 Overlay도 함께 제거한다.
- `UIRoot`에 `EscapeMenuRoot`를 `PopupRoot`와 `ModalRoot` 사이 순서로 추가했다.
  `UI_InGameMenu`와 `UI_Settings`는 `eUILayer.EscapeMenu`를 반환해 이 Root에 등록된다.
  별도 Dim 오브젝트를 만들지 않고 기존 `UI_InGameMenu` 프리팹의 배경을 그대로 사용한다.
- 에디터에 이미 열려 있던 씬이나 구형 직렬화 씬에서 `_escapeMenuRoot`가 null이어도
  `UIRoot.ValidateConfiguration()`이 같은 이름의 자식을 재연결하거나 새 Root를 생성한다.
  `InGameSandbox` 직렬화 계층에도 Root를 추가했다. StartScene의 영속 UIRoot, WaitingRoom의
  `SceneAppBootstrap` 런타임 UIRoot, InGameSandbox가 모두 같은 구성을 사용한다.
- `GameInstance`가 없는 평가 결과 독립 프리뷰는 `GameInstance.Instance`를 새로 만드는 대신
  `Current`를 확인하고 기존 AssetDatabase/자체 Canvas 경로로 fallback한다.
- 검증: Unity 컴파일 응답 파일을 사용한 Runtime 및 Editor 테스트 어셈블리 컴파일 성공.
  `InGameMenuTests`에 전체 Root 순서, ESC 메뉴 부모, 누락 Root 자동 복구 테스트를 추가했다.
  Unity Play Mode 육안 검증은 남아 있다.
- 작업 전부터 수정돼 있던 TMP 폰트 4종, URP 설정 4종, ProjectSettings 2종과 서버
  `GameLoopService.h`는 건드리지 않았다.

## 2026-09-22 — Humanoid 공용 클립 미리보기

- Unity 메뉴 `Tools/Player/Humanoid 공용 애니메이션 쇼케이스 씬 생성 및 열기`가
  `Assets/Game/Tools/Scenes/HumanoidAnimationShowcase.unity`를 생성한다. 돼지·강아지·
  고양이·병아리·토끼 Humanoid 프리팹과 `PlayerAnimations`의 공용 클립 11개만 사용한다.
- `GunplayAttack` 추가를 저장된 씬과 생성기에 모두 반영했다. 씬을 다시 생성하지 않아도
  `권총 공격` 버튼과 자동 순회에서 선택할 수 있다.
- 기존 `PlayerAnimationShowcase.unity`는 Legacy로 유지한다. 새 씬은 공용 클립의
  Humanoid 리타게팅 비교용이며, 실제 게임의 장착·스킨 네트워크 흐름은 실행하지 않는다.
  C# 컴파일은 통과했고 Unity Play Mode 육안 확인은 미실시다.

## 2026-09-22 — 플레이어 애니메이션 미리보기

- Unity 메뉴 `Tools/Player/애니메이션 쇼케이스 씬 생성 및 열기`를 실행하면
  `Assets/Game/Tools/Scenes/PlayerAnimationShowcase.unity`를 생성한다. Play Mode에서
  5종 스킨 선택/전체 비교, 기본·방망이·권총 모드와 각 동작을 전환할 수 있다.
- 씬은 게임 플레이어 프리팹의 외형과 Animator만 복제한다. 실제 게임의 스킨 변경
  네트워크나 이동 모터를 검증하는 도구는 아니다. Unity 메뉴 실행 및 화면 확인은 미실시다.

## 2026-09-21 — 밤 전용 무기 HUD와 배경-only 빈 상태

- `UI_WeaponCooldown`은 `PhaseController.Current`가 밤이고 매치가 진행 중이며 페이즈 전환
  컷신이 없을 때만 `_body`를 표시한다. 낮·아침·전환·매치 종료에는 전체 HUD가 숨는다.
- 밤에 장착 무기가 없으면 보드 배경은 유지하고 아이콘·이름 Sprite와 쿨다운 바·타이머·
  숫자 그룹을 모두 숨긴다. `_currentWeaponName`도 초기화해 다음 획득 시 시각 요소를 다시
  바인딩한다.
- 무기가 있으면 아이콘과 이름, 쿨다운 또는 탄약 표시를 복원하며 다른 무기로 바뀌면 해당
  `WeaponDisplayName`의 Sprite로 교체한다.
- `WeaponCooldownUITests`가 밤의 배경-only 상태, 권총→로켓런처 교체, 낮/아침 전체 숨김을
  프리팹 기준으로 고정한다. `CompileClient.ps1` Runtime 483개 소스와 해당 테스트를 포함한
  Editor 어셈블리 컴파일은 오류 0으로 통과했다. Unity Test Runner와 Play Mode 육안 확인은
  아직 하지 않았다.

## 2026-09-21 — 호스트 이탈 팝업 및 게스트 복귀

- `InGameMenuController`가 `RoomService.Changed`의 `PlayerLeft`를 구독한다. 퇴장 ID가 해당
  스냅샷의 기존 `HostPlayerId`와 같고 로컬 플레이어가 아닐 때만 호스트 이탈로 판정한다.
  따라서 일반 게스트 퇴장은 기존 동작을 유지한다.
- 실제 서버 순서는 `GameLoopEnd(HostLeft) → RoomLeave → HostChanged`다. 따라서
  `InGamePhaseCoordinator`는 HostLeft를 결과 화면 처리에서 제외하고,
  `InGameMenuController`가 GameLoopEnd 시점에 게스트 모달을 먼저 연다.
- `UI_HostDisconnectedModal`은 DayTheme의 `window_password_modal_blank`와
  `button_wood_blank`를 재사용하는 620×465 런타임 UIModal이다. UIManager 등록을 거치며
  ESC로 닫을 수 없다.
- 확인 시 `Room.LeaveAsync` 후 로그인 연결을 닫고 Start 씬으로 이동한다. 퇴장 요청 예외도
  씬 복귀를 막지 않는다. 이 경로만 `SceneFlowManager.LoadDirect`를 사용해 LoadingScene을
  생략한다. 호스트 자진 퇴장/연결 끊김, 게스트 퇴장, 호스트 승계 판정 테스트를 추가했다.
- 서버 `RoomHandler`의 HostLeft 중단 조건은 `RoomState::Playing`으로 제한했다. Waiting에서는
  권위 활성 여부와 무관하게 기존 HostChanged와 대기실 호스트 마이그레이션이 유지된다.
- 검증: 클라이언트 런타임 479개 소스와 변경 Editor 테스트 소스 컴파일 성공, 서버 Debug
  전체 빌드 오류 0, `ServerLifecycleTests`의 대기실 호스트 마이그레이션 포함 전 항목 통과.
- 직접 Start 복귀에서 발견된 재접속 실패는 원격 종료 시 논리 상태가 transport 소켓보다
  먼저 `Disconnected`가 되는 문제였다. `NetworkMessagePipeline.DisconnectAsync`와
  `LoginService.DisconnectAsync`가 상태와 무관하게 실제 transport 정리를 완료하도록 바꾸고
  원격 종료 후 재연결 회귀 테스트를 추가했다.

## 2026-09-21 — 설정 `소통 > 채팅` 키 리바인딩

- `PlayerControls.inputactions`에 `Chat` 버튼 액션을 추가했다. 기본 바인딩은 T이고 기존
  조작과 같은 빈 `Secondary` 슬롯을 둬 두 키를 설정할 수 있다.
- `UI_Settings.Controls` 맨 아래에 `소통 / 채팅`을 추가했다. 행은 기존 구조대로
  `BuildControls()`가 `UI_SettingsRowKeyBind`를 런타임 생성하므로 프리팹 수정은 없다.
- `WaitingRoomEntryPoint`의 고정 `Key.T` 조회를 런타임 `Chat` 액션으로 교체했다. 플레이어
  목록이 열린 동안에도 기존처럼 채팅을 열 수 있도록 해당 문맥에서만 UI 차단을 우회한다.
- `PlayerInputReader.GetBindingDisplayString`과 `InteractionPromptHint.keyLabel`을 추가해 우측
  조작 안내가 현재 Chat 기본/보조 바인딩을 표시하도록 했다.
- `InteractionPromptUITests`에 동적 키 라벨과 Chat override 저장·복원 사례를 추가했다.
- 검증: InputAction JSON 파싱 성공(17 actions / 46 bindings / 중복 ID 0), 조작 행 20개,
  `CompileClient.ps1` Runtime 473개 소스 성공, 변경 Editor 테스트 소스 Roslyn 컴파일 성공,
  `git diff --check` 통과. Unity Test Runner·Play Mode는 미실행이다.
- 보존: 작업 전부터 수정 중이던 `UI_Settings.prefab`, TMP 폰트 에셋 4종, URP/ProjectSettings
  파일은 수정하지 않았다.

## 2026-09-21 — F9 잠금장치 디버그 도구 비활성화

- `DrawingSliceBootstrap.EnableDoorLockDebugOverlay`를 `false`로 두고 `DoorLockDebugOverlay.Ensure()`를 플래그 뒤로 옮겼다.
- 오버레이 오브젝트가 생성되지 않으므로 좌측 상단 안내와 F9 입력이 함께 비활성화된다. 구현 파일은 보존했다.

## 2026-09-21 — 아침 평가 시작 토스트 제거

- `MorningReviewStage.Open()`의 평가 시작 `AlarmToast.Show(...)` 호출만 제거했다.
- 평가 전시장 생성과 상호작용, 도난·침입 공용 토스트는 변경하지 않았다.

## 2026-09-21 — 그림 편집 E 시작·종료 및 ESC 종료

- `PlayerInteractor.UpdateDrawing`이 F의 `Carry` 상태 대신 E의 `Interact` 상태를 읽는다.
  그림 면을 찾지 못한 경우에만 같은 E를 기존 일반 상호작용/집기 경로로 넘긴다.
- 그림 시작·종료 입력을 소비했는지 bool로 반환해, E로 편집을 끝낸 같은 프레임에 주변
  오브젝트까지 작동하는 이중 실행을 막았다. 편집 중 ESC도 동일한 종료 경로를 탄다.
- 인게임 메뉴 ESC 핸들러는 그림 편집 중 처리 완료를 반환하여 메뉴·다른 창의 동시 반응을
  차단한다. 키 상태 자체는 남으므로 `PlayerInteractor`가 같은 프레임에 편집을 종료한다.
- `PaintingEasel`, `PaintingTouchUp`, `IDrawInteractable` 문구와 상호작용 HUD의 그림 키를
  E로 맞췄으며 HUD 테스트 기대값도 F행에서 E행으로 변경했다.
- 런타임 컴파일과 diff 검사를 수행했다. Unity Play Mode에서 E 시작/E 종료/ESC 종료 및
  ESC 종료 시 메뉴가 열리지 않는지는 아직 직접 확인하지 않았다.

## 2026-09-21 — 그림 면 커서를 좌우 반전 붓으로 변경

- `DrawingHud`가 `PF_InGameDrawingPanel`의 기존 `BrushIcon`·`EraserIcon` Sprite를 커서에도
  재사용한다. 별도 리소스 로드나 이미지 복제는 없다.
- 붓 모드에서는 RectTransform X scale을 -1로 두고 pivot `(0.78, 0.8)`을 붓 끝 핫스폿으로
  사용한다. 지우개 모드는 Y scale을 -1로 두고 pivot `(0.3, 0.32)`을 흰 지우개 끝
  핫스폿으로 사용한다. 둘 다 96px다.
- 그림 면에서만 OS 커서를 숨기고 패널·바깥·종료·파괴 시 복원한다. 실제 Play Mode에서
  해상도별 붓 끝 정렬과 체감 크기 육안 확인은 남아 있다.

## 2026-09-21 — 인게임 드로잉 캔버스 색상 왜곡 방지

- 평가 UI가 쓰는 것과 같은 `PaintingSurface.Texture`를 드로잉 HUD의 비조명 `RawImage`로
  직접 표시한다. 고정 카메라가 캔버스 정면을 향한 뒤 월드 그림 면의 화면 사각형에 맞추므로
  기존 구도는 유지하면서 조명·포스트 프로세싱에 의한 그림 색 변화만 피한다.
- 미리보기는 `raycastTarget=false`이며 HUD 도구보다 뒤에 놓인다. 입력 UV 계산, 스트로크,
  Undo, 네트워크 바인딩, 완성 그림 데이터는 기존 월드 `PaintingSurface` 경로를 유지한다.
- `Tools/WireCheck/CompileClient.ps1`: 473개 런타임 소스 컴파일 통과. `git diff --check`
  통과. Unity 프로젝트가 PID 30020에서 열려 있고 두 스크립트 임포트는 확인했지만,
  DrawingSandbox/InGame Play Mode 시각 검증과 EditMode Test Runner는 실행하지 않았다.
- 작업 전부터 더티였던 ProjectConfig, 폰트 SDF, 렌더 설정, 서버 테스트 생성물과 추적되지
  않은 이미지·문서는 건드리지 않았다.
## 2026-09-21 — 낙하 후 원형 암전 / 복귀·관전 전환

- `FallTransitionPresenter` + `UI_FallTransition`(UISystem/UIManager) + `FallIrisGraphic`: 화면 가장자리부터 중앙의 원형 시야가 닫히고, 복귀/관전 전환 후 0.2초 검은 화면 유지 + 0.4초 밝아짐. 로컬 입력만 잠그며 중력 시뮬레이션은 계속한다.
- 결투: 판정 순서는 유지하고 장외 이후 관중석 이동/관전 카메라 전환을 1.6초 지연. 승부가 이미 결정돼도 대기 중 탈락자를 계속 처리한다. 재대결/종료에서 암전을 해제하고, 낙하 중에는 결투 HUD 결과를 숨긴다.
- 메인 맵: `MainMapFallRecovery`의 `_presentationFallDepth=50`으로 기존 복귀 영역 진입 후 실제 낙하 공간을 추가했다. 중력 -20에서 보통 추가 1~2초이며 속도에 따라 달라진다. 낙하 깊이 85%에서 완전히 암전하고 복귀를 가린다. 대기방 설정은 0으로 즉시 복귀 유지.
- 호스트 `CharacterMotor` 복귀 이벤트와 게스트의 표시 위치 모두 감시. 복귀 시 `HostAuthoritativeCharacter`가 기존 Teleport 플래그/상태 revision을 갱신하여 긴 복귀 보간을 방지한다. 패킷 형식 변경 없음.
- 실제 다중 클라이언트 낙사 검증은 별도 필요(현재 로컬 서버 로그인 시간 초과).

## 2026-09-18 — 입력 tick 1~3개 누락 backfill

- 원인: 렌더 `Update()` 사이에 목표 입력 tick이 여러 칸 전진해도 `PlayerInputStream.Record`가
  마지막 목표 tick 하나만 만들었고, 게스트 예측도 마지막 명령 하나만 실행했다.
- 변경: 직전 입력과 새 목표 사이의 중간 tick을 최대 3개까지 직전 held 상태로 생성한다.
  현재 프레임 상태와 Jump/Fire edge는 마지막 목표 tick에만 넣는다. `Publish`가 생성 수를
  반환하며 `HostAuthorityLocalCharacter`는 게스트에서 생성된 모든 명령을 순서대로 예측한다.
- 이미 호스트가 fallback으로 확정한 tick은 늦게 만들거나 예측하지 않는다. 생성 tick과
  확정 tick 중 더 최신인 경계 다음부터만 backfill한다.
- 네트워크: 기존 2000 batch/history 재전송을 그대로 사용한다. C++ 서버는 중계 역할을
  유지하고 Unity 호스트가 tick 차례에 물리를 확정한다. 패킷·서버 변경 없음.
- 테스트: `HostAuthorityServiceTests`에 3개 중간 tick 연속 생성 및 batch 포함, edge 단일
  기록, 4개 이상 공백 제한, uint wrap-around, 확정 tick 재실행 방지 사례를 추가했다.
- 검증: Unity가 생성한 Roslyn 응답 파일로 Runtime/Editor 전체 소스를 컴파일했고 오류 0,
  기존 경고만 확인했다. 수정 DLL이 포함된 빌드를 4클라이언트로 실행했고 guest2 일반 보정
  빈도가 이전 대비 약 58% 감소했다. guest2·guest3의 잔여 일반 보정 125건은 모두 같은 tick
  또는 직전 tick의 호스트 fallback과 연결됐다. Unity 프로젝트가 다른 인스턴스에서 열려
  있어 배치 Test Runner는 실행하지 못했다.
- 후속: 상대 화면에서 보이는 간헐적 끊김을 확정하려면 상세 fallback 로그를 1초 집계로
  경량화하고 snapshot 도착 간격·같은 프레임 수신·외삽 비율을 추가해야 한다. 전체 분석은
  `RUBBER_BANDING_POST_BACKFILL_LOG_ANALYSIS_2026-09-18.md`에 있다.
- 보존: 기존 폰트·UI texture meta·렌더 설정·서버 헤더 변경은 건드리지 않았다.

## 2026-09-18 — 평가 UI 임시 씬 Play Mode 체험

- `Tools > SSketch > Evaluation > Play Interactive Review Preview`를 누르면 현재 씬 구성을 기록하고 저장되지 않는 빈 씬으로 전환한 뒤 Play Mode에서 실제 평가 프리팹을 연다.
- 실제 `UIRoot`, `UIManager`, `EventSystem`을 사용하므로 슬라이더 드래그, 한줄평 입력과 글자 수, 평가 등록, ESC 닫기 흐름을 확인할 수 있다. 등록 결과는 Console에도 점수와 한줄평으로 남는다.
- Play Mode 종료 시 원래 열려 있던 씬 구성을 자동 복원한다. 게임 런타임 코드·씬 에셋·네트워크는 변경하지 않았으며, 저장되지 않은 씬은 안전한 복원이 불가능해 실행 전에 저장을 요구한다.
- Runtime/Editor dotnet 빌드 오류 0. 실제 Unity 메뉴 진입과 입력 체험은 아직 미검증이다.

## 2026-09-18 — 평가 UI 에디터 미리보기 창

- `Tools > SSketch > Evaluation > Open Review UI Preview` 메뉴를 추가했다. 별도 인게임 진입 없이 실제 평가 프리팹을 격리된 PreviewScene에서 UIRoot/UIManager로 열어 에디터 창에 표시한다.
- 일반, 긴 주제·60자 입력, 그림 없음 상태와 1280×720·1920×1080·2560×1440·1280×960·2560×1080 해상도를 선택할 수 있다.
- 미리보기는 테스트용 PaintingReview와 샘플 그림만 주입하며 현재 씬·게임 상태·네트워크를 수정하지 않는다. 기존 `Render and Verify Review`의 누락 스크립트·레이아웃·화면 이탈 검사도 그대로 수행한다.
- 후속 수정: ScoreMin/ScoreMax 높이 부족으로 캡처 전에 텍스트 검증 예외가 발생해 창이 비던 문제를 수정했다. 창 미리보기는 현재 화면을 우선 렌더하고, 엄격한 검증 실패는 기존 전체 검증 메뉴에서만 차단한다.
- Runtime/Editor 빌드 오류 0(기존 Editor 경고 21개). 프로젝트가 다른 Unity 인스턴스에 점유되어 메뉴 직접 실행은 미검증.

## 2026-09-18 — 평가 UI 전용 아트 적용

- `evaluate-background`를 720×900 세로형 카드 전면에 배치하고 실제 `PaintingImage`를 그보다 먼저 렌더해 좌측 알파 구멍 안에서만 보이도록 했다.
- `evaluate-input`, `evaluate-slider-background`, `evaluate-slider-progress`, `evaluate-slider-button`을 각각 한줄평과 Slider 구성요소에 연결했다. PNG 5종은 Sprite/No Mipmap/Clamp/NPOT None/Alpha Transparency로 정리했다.
- 평가 완료 버튼의 기존 Woodland 이미지와 제출 이벤트는 유지했다. 점수 0~5, 60자 제한, 재평가 복원, ESC 종료도 변경하지 않았다.
- `MorningReviewArtBuilder`와 프리팹을 같은 레이아웃으로 동기화하고, 렌더 검증기의 전후 계층 검사 및 5점 테스트 기대값을 정리했다.
- Runtime 빌드 오류 0, Editor 빌드 오류 0(기존 경고 21개). 프로젝트를 점유한 다른 Unity 인스턴스 때문에 Test Runner·Play Mode 렌더는 실행하지 못했다.

## 2026-09-18 — 로딩 진행률 나무 판자 표시

- 메인 화면 환영 UI가 사용하는 `select_blank_v4.png` Sprite를 LoadingScene에서도 직접 참조해 이젤 앞 하단에 배치했다.
- 판자 위 TextMeshPro 문구는 실제 UI_Loading.SetProgress 값에 맞춰 `로딩 중... 0%`부터 `로딩 중... 100%`까지 갱신된다.
- 무작위로 밤 배경이 선택되면 메인 화면의 낮 전용 판자를 밤에 재사용하는 것과 같은 `A7A3B4` 틴트를 적용한다.
- LoadingSceneBuilder도 씬 재생성 시 판자 Sprite 참조를 자동 연결한다.
- Runtime·Editor 빌드와 변경 파일 diff 검사를 수행. Unity Play Mode 시각 검증은 미실행.


## 2026-09-18 — 로딩 진행률 5초 미리보기 도구

- Unity 메뉴 `Tools/Game UI/Preview Loading Progress (5 Seconds)`를 추가했다. 수정 중인 씬의 저장 여부를 확인한 뒤 LoadingScene을 열고 Play Mode에 진입한다.
- 미리보기 세션에서는 실제 pending scene을 로드하지 않고 unscaled time 기준 5초 동안 UI_Loading.SetProgress를 0→1로 호출한다. 100% 도달 후 화면을 유지하므로 최종 상태를 확인한 뒤 Play Mode를 직접 종료하면 된다.
- SessionState 플래그는 미리보기 시작 시 한 번 소비한다. 일반 LoadingScene 진입은 기존 실제 SceneFlowManager 진행률을 계속 사용한다.
- Runtime·Editor 빌드와 변경 파일 diff 검사를 수행. 메뉴를 직접 눌러 보는 Unity Play Mode 검증은 미실행.


## 2026-09-18 — 로딩 이젤 확대·배경 회색 베일

- UI_Loading의 LoadingArtwork 그룹을 1.3배 확대했다. 이젤과 그 자식인 paint 마스크·그림·붓이 함께 확대되어 정렬과 진행 경계는 유지된다.
- 낮/밤 메인 배경 위, 이젤 아래에 밝은 회색 30% 알파의 BackdropVeil을 추가해 배경 대비를 낮추고 로딩 표시가 더 잘 보이게 했다.
- Runtime 빌드와 변경 파일 diff 검사를 수행. Unity Play Mode 해상도별 잘림·시각 검증은 미실행.


## 2026-09-18 — 로딩 낮·밤 배경 무작위 선택

- UI_Loading은 MainPageSkin의 저장된 낮·밤 선택을 읽지 않고, 초기화할 때마다 메인 화면 낮/밤 배경을 50% 확률로 선택한다.
- 로딩 화면의 무작위 선택은 PlayerPrefs를 변경하지 않아 메인 화면에서 사용자가 고른 스킨에는 영향을 주지 않는다.
- Runtime 빌드와 변경 파일 diff 검사를 수행. Unity Play Mode 반복 진입 분포·시각 검증은 미실행.


## 2026-09-18 — 로딩 배경을 메인 화면과 통일

- UI_Loading에 StartScene의 MainPageBackdrop이 사용하는 낮 `back_ground.png`와 밤 `night_background.png`를 직접 참조했다. 중복 리소스 복사 없이 같은 Sprite 에셋을 사용한다.
- 최초에는 MainPageSkin.PrefersNight를 따랐으나, 이후 요청에 따라 로딩 진입마다 낮/밤 중 하나를 무작위로 표시한다.
- 메인 화면과 동일하게 AspectRatioFitter.EnvelopeParent를 사용하여 원본 비율을 유지하면서 화면 전체를 덮는다. 이젤·paint·붓은 배경 위에 표시된다.
- LoadingSceneBuilder도 씬 재생성 시 두 배경 참조를 자동 연결하도록 갱신했다.
- Runtime·Editor 빌드와 변경 파일 diff 검사를 수행. Unity Play Mode 시각 검증은 미실행.


## 2026-09-18 — 로딩 이젤 배경 제거·도화지 맞춤

- UI_Loading의 화면 전체 청회색 LoadingBackdrop을 제거하고 LoadingScene 카메라의 파란 Skybox 클리어도 투명 SolidColor로 교체했다.
- loading-background 원본의 도화지 경계(x 152~934, y 249~952)를 720×960 UI 좌표로 환산했다. loading-paint는 원본 비율을 유지한 채 해당 도화지 안에 맞춰 축소·중앙 배치한다.
- 페인트 공개 마스크와 붓의 좌우 이동 범위도 축소된 paint 폭에 맞췄고, 붓의 상하 왕복 중심은 도화지 중앙으로 이동했다.
- Runtime 빌드와 변경 파일 diff 검사를 수행. Unity Play Mode 시각 검증은 미실행.


## 2026-09-18 — 로딩 씬 인게임 낮 조명 적용

- LoadingSceneEntryPoint 시작 시 해당 씬의 주 방향광을 인게임 DayNightController 낮 팔레트(낮 시작 09시의 태양 방향, 따뜻한 태양색 1.7)로 맞춘다.
- 인게임과 같은 푸른 보조 방향광 0.55, Flat 환경광, 낮 선형 안개 값을 적용한다. 로딩 씬에 방향광이 없으면 씬 수명에 종속된 태양광을 생성한다.
- Screen Space Overlay UI는 씬 Light를 받지 않는다. 이후 요청에 따라 이젤 바깥 UI 배경은 제거했다.
- Runtime 빌드와 변경 파일 diff 검사를 수행. Unity Play Mode 시각 검증은 미실행.


## 2026-09-18 — 로딩 화면 페인트 진행 연출

- UI_Loading이 loading-background를 화면 중앙에 표시하고, 실제 씬 로드 진행률에 따라 loading-paint를 왼쪽에서 오른쪽으로 마스킹해 드러낸다.
- 진행 경계에는 공용 붓 아이콘에서 만든 loading-brush를 배치했다. 붓은 진행률을 따라 좌우로 이동하며 unscaled time 기준으로 위아래 왕복·미세 회전한다.
- 기존 LoadingScene의 임시 Background/Slider/Label은 런타임 초기화 때 비활성화한다. LoadingSceneBuilder도 이후 재생성 시 빈 UI_Loading 루트만 만들도록 정리했다.
- Runtime 및 Editor dotnet build 오류 0. 기존 경고는 유지. Unity Play Mode 시각 검증은 미실행.


## 2026-09-18 — 평가 ESC 커서 재해제 방지

- 코드 확인: OnEscape→CloseRequested→CloseCard→OnClosed 연결은 존재. 메뉴가 ESC를 소유하지 않는 경우 카메라 Update도 ESC로 UnlockCursor를 호출하여 UI 종료 후 같은 프레임에 잠금을 다시 풀 수 있음.
- PlayerCameraController.RestoreGameplayCursor 추가: 잠금 억제 해제·잠금·숨김과 복귀 프레임 기록. 해당 프레임에는 카메라 ESC 잠금 해제 무시. UI_MorningReview.OnClosed에서 사용하여 Update 순서와 무관하게 종료 상태 유지.
- 검증: Runtime 빌드 및 변경 파일 diff 검사 수행. Unity Play Mode에서 재현·시각 검증 미실행.

- 2026-09-18: 밤 로고 가로 크기를 직전 결과의 0.8배(DaySize.x×0.8)로 추가 조정. 세로 크기·위치 유지. 변경 diff 검사 수행, Unity 시각 확인 미실행.

## 2026-09-18 — 낮·밤 메인 로고 크기 통일

- MainPageSkin에서 MainPageLogoDog의 표시 영역을 DaySize 기준으로 통일. 밤은 preserveAspect를 해제하여 낮 크기(현재 750×250)에 맞게 가로·세로 비율 보정, 낮은 원본 비율 유지.
- 기존 스킨별 위치 유지. 최초 밤 스킨 로드와 반복 토글 모두 Apply에서 같은 크기 적용. 프리팹 재생성 없이 기존 직렬화된 DaySize 사용.
- 검증: Runtime 빌드·변경 파일 diff 검사 수행. 실제 Unity 화면 확인 미실행.

## 2026-09-18 — 평가 카드 공통 ESC 처리

- UI_MorningReview.OnEscape를 재정의하여 GameInstance의 공통 ESC 처리에서도 CloseRequested→CloseCard→OnClosed(커서 잠금·숨김)으로 연결.
- 기존 Update의 ESC 입력도 OnEscape로 통일. 닫힌 상태는 무시하여 같은 프레임 중복 요청 방지.
- 검증: Runtime 빌드·변경 파일 diff 검사 수행. 실제 Unity Play Mode 미실행.

## 2026-09-18 — 평가 UI 종료 시 커서 복귀

- 확인: UI_MorningReview, MorningReviewStage, PlayerCameraController, CanvasPainter, InGameMenuController, UIBase의 종료·커서 처리.
- 원인: 평가 카드 종료는 SuppressCursorLock만 해제하여 카메라가 다음 좌클릭까지 커서를 잠그지 않았음.
- 변경: UI_MorningReview.OnClosed에서 Cursor.lockState=Locked, Cursor.visible=false를 즉시 적용. 제출·ESC·페이즈 종료 모두 공통 CloseCard 경로로 적용.
- 검증: Runtime dotnet build --no-restore 오류 0(기존 경고 2개), 변경 파일 diff --check 통과. Unity Play Mode 미실행.

## 2026-09-18 — 평가 UI 5점 만점·컷씬 제목 위치

- UI_MorningReview 런타임 슬라이더 최대값 5, 기존 평가를 다시 열 때 표시값도 0~5로 제한. 기본 선택값 5 유지.
- UI_MorningReview.prefab의 슬라이더·만점 문구(`/ 5`, `5점`) 및 MorningReviewArtBuilder 재생성 설정 동기화. 기존 GUID·참조 유지.
- EvaluationCutscene 그림 번호 제목 Y를 화면 높이 6%에서 18%로 내려 그림 위에 배치.
- 검증: Runtime dotnet build --no-restore 오류 0(기존 경고 2개), Editor 빌드와 변경 diff 검사 수행. Unity Play Mode 시각 확인 미실행. 네트워크 점수 규격·서버 집계는 변경하지 않음.


> ## ✅ 임시 변경 모두 원복됨 (2026-09-18)
>
> 무기 검증용으로 잠시 바꿨던 둘을 모두 되돌렸습니다. **남은 임시 변경 없음.**
>
> - 서버 `NightDurationSeconds` 300초 → **10초** 원복
>   (`GameLoopService.h`). 코드에 `TEMP_TEST_NIGHT_DURATION` 잔존 0건.
>   **되돌린 뒤에도 서버 재빌드가 필요합니다** — 헤더 상수라 `.obj`에 값이 박힙니다.
> - 진단 로그 채널(`HostAttack`·`HostObject`) → `false` 원복.
>
> 클라이언트는 서버가 준 남은 시간을 그대로 쓰므로(`PhaseController.ApplyServerPhaseStarted`)
> 이 값 때문에 클라이언트를 고칠 일은 없습니다.
>
> **서버 변경 범위 정정.** 예전에는 "밤 시간만 예외"로 적어 두었으나, 2026-09-18 사용자
> 승인으로 `MaximumNightItemDefinitionId`(밤 아이템 지급 범위)도 고쳤습니다. 이쪽은 임시가
> 아니라 **유지되는 변경**입니다. 서버는 여전히 역할 A 소유이므로 손대기 전에 승인을 받되,
> "밤 시간 하나뿐"은 더 이상 맞지 않습니다.

## 2026-09-21 — 설정 창 버그 4건 (`fix/settings-resolution-native-cap`)

`develop`(`337059cb`)에서 딴 브랜치이고 커밋 4개다. **아직 푸시도 MR도 하지 않았다.**
전부 2026-09-20에 만든 설정 창을 실제 **빌드에서** 눌러 보며 나온 것들이다 — 네 건 중
셋은 에디터에서는 아예 드러나지 않는다.

### 1. 해상도 목록 상한이 "모니터 네이티브"가 아니라 "실행 중 해상도"였다 (`18d8304e`)

- **증상:** 빌드에서 해상도를 1280×720으로 한 번 내리면, 다음에 설정을 열었을 때 목록이
  `HD` **한 칸**만 남는다. 올릴 칸이 없으니 **사용자가 해상도를 되돌릴 방법이 없다.**
  저장값도 `Snap`에 끌려 내려가 그 상태로 굳는다.
- **원인:** `Screen.currentResolution`을 목록 상한으로 썼다. 에디터에서는 바탕화면
  해상도라 멀쩡해 보이지만 **빌드에서는 "지금 실행 중인 해상도"다.**
- **수정:** `DisplayResolutions.NativeSize()` 신설 — `Screen.resolutions`(모니터가
  지원하는 전체화면 목록, 실행 중 해상도와 무관하게 고정)의 최댓값을 쓴다. 목록이 빈
  환경(가상 디스플레이·헤드리스)에서만 `currentResolution`으로 내려간다.
  `SettingsValues.CreateDefaults`의 기본 해상도와 "테두리 없는 창"이 넘기는 크기도 같은
  값으로 바꿨다 — 후자는 전체화면 1280×720에서 창을 바꿀 때 1280×720에 눌러앉던 경로다.

### 2. 바꾼 키가 저장 직전에 통째로 버려졌다 (`e7237021`)

- **증상:** 설정 창에서는 새 키가 보이는데 게임에서는 예전 키로 움직인다. 껐다 켜면 새
  키도 사라진다.
- **원인:** `UI_Settings.NormalizeOverrideJson`이 문자열에 `"overridePath"`가 있는지 보고
  없으면 빈 문자열로 만들었다. **InputSystem이 실제로 쓰는 키는 `"path"`다.** 그래서 항상
  버려졌다.
- **수정:** 내용 검사를 없애고, 정규화(공백뿐 → 빈 문자열)를 값의 주인인
  `SettingsService.SetInputOverrides` 하나로 옮겼다. `SaveBindingOverridesAsJson()`은
  오버라이드가 없으면 이미 빈 문자열을 돌려주므로 거를 이유가 없다.

### 3. 화면 모드에서 전체화면을 뺐다 (`3756bdc2`)

- **이유:** `ExclusiveFullScreen`은 Windows 디스플레이 모드를 실제로 바꾼다. 바탕화면
  아이콘 크기와 배치가 흐트러지고 **게임을 꺼도 돌아오지 않는다.**
- **수정:** 선택기는 `테두리 없는 창`/`창 모드` 2칸이다. 저장값은 1/2이고 **칸 번호(0/1)와
  다르므로** `UI_Settings.BuildDisplay`가 `modeValues` 표로 갈라 둔다. 0이 든 예전 파일은
  불러올 때 1로 이관한다(`ClampWindowMode`). `version`은 올리지 않았다 — 값 하나가
  이관될 뿐이라 파일 전체를 기본값으로 버릴 이유가 없다.

### 4. 수직동기화가 품질 레벨에 덮어써졌다 (`ecf270c5`)

- **증상:** 수직동기화를 켜고 `적용`해도 `vSyncCount`가 항상 0이다.
- **원인:** `vSyncCount`는 전역이 아니라 **품질 레벨마다 저장되는 값**이다.
  `QualitySettings.SetQualityLevel`이 그 레벨에 적힌 값(우리 프로젝트는 세 레벨 모두 0)으로
  덮어쓴다. `ApplyDisplay`가 vsync를 **먼저** 걸고 있었다.
- **수정:** 순서를 뒤집어 품질 레벨 다음에 건다. 같은 커밋에서 `LogTag.Settings`로
  **무엇을 실제로 걸었는지 한 줄 남긴다** — 화면 설정은 에디터가 건너뛰고 빌드는 들여다볼
  수 없어 같은 질문이 반복됐다. 기본은 꺼짐이다(탭을 그릴 때마다 찍어서 시끄럽다).

### develop 병합

`origin/develop` `63d04c80`을 이 브랜치로 받아 왔다(`aa6225c2`). 충돌은 `DEV_LOG.md` 한
곳뿐이었고 양쪽 항목을 모두 남겼다. develop 쪽 **`feat: 채팅 키 설정 기능 추가`** 가 같은
설정 창을 건드리지만(`UI_Settings`의 `Controls` 표에 `소통 > 채팅` 한 줄, 조작 탭 19행 →
20행), 이 브랜치가 고친 곳은 `BuildDisplay`·`ApplyDisplay`·오버라이드 저장 경로라 겹치지
않는다. `SETTINGS_UI.md`는 양쪽 변경이 자동 병합됐고 19행/20행 표기도 develop 쪽으로
일관되게 맞춰졌다.

### 검증 — 전체 테스트와 실제 빌드 실행

**1) EditMode 전체 스위트를 두 번 돌렸다** (MCP for Unity 브리지로 Test Runner 실행).

| 시점 | 결과 |
|---|---|
| 병합 전 | **745개 중 실패 9** |
| 병합 후 | **747개 중 실패 9** (develop이 테스트 2개 추가) |

실패 9건은 두 번 모두 같은 목록이고 전부 이 작업과 무관한 **기존 실패**다 —
`MorningReviewUITests` 4, `NightItemEquipmentTests` 2, `ReviewGalleryTests` 1,
`SkinChangePadTests` 2. **설정 관련 신규 실패는 0건이고 `SettingsServiceTests`는 전부
통과한다.**

**2) 실제 Windows 빌드를 만들어 여러 설정으로 실행하고 창을 측정했다.**
빌드는 MCP `manage_build`(StandaloneWindows64, 오류 0). 각 판마다 `Build/json/gameSettings.json`을
바꿔 쓰고 실행한 뒤, Win32 `GetClientRect`/`GetWindowRect`로 **실제 창 크기**를 재고
`Player.log`의 적용 로그를 읽었다(측정 프로세스는 DPI 인식을 켜 물리 픽셀로 잰다).

| 판 | 저장값 | 잰 클라이언트 영역 | 제목표시줄 | 적용 로그 |
|---|---|---|---|---|
| ① 창 모드 | 1280×720, vsync 끔, 낮음 | **1280×720** | 있음 | `1280×720 / Windowed / 수직동기화 0 / 품질 낮음` |
| ② 테두리 없는 창 | 1280×720 | **2880×1800** | 없음 | `2880×1800 / FullScreenWindow / 수직동기화 0 / 품질 보통` |
| ③ 창 모드 | 1920×1080, **vsync 켬**, **높음** | **1920×1080** | 있음 | `1920×1080 / Windowed / **수직동기화 1** / 품질 높음` |
| ④ 예전 파일 `windowMode=0` | 1600×900 | **2880×1800** | 없음 | `2880×1800 / **FullScreenWindow** / 수직동기화 1 / 품질 보통` |
| ⑤⑥ 창 모드 + 바꾼 키 | 1600×900 + `inputOverrides` | 1600×900 | 있음 | 실행 후에도 `inputOverrides` 보존 |

읽는 법:

- **②가 이번 수정의 결정적 증거다.** ① 직후에 돌렸기 때문에 Unity가 레지스트리
  (`HKCU\Software\TeamSSketch\SSketch`의 `Screenmanager Resolution Width/Height`)에
  **1280×720을 기억한 상태**였다. 실제로 그 값이 1280/720으로 박혀 있는 것을 확인했다.
  예전 코드는 여기서 `Screen.currentResolution`(= 기억된 1280×720)을 상한으로 잡아
  1280×720에 눌러앉았다. 지금은 2880×1800이 나온다.
- **③이 수직동기화 수정의 증거다.** 품질을 `높음`으로 함께 올렸는데도 `vSyncCount`가 1로
  남았다. 순서가 반대였을 때는 항상 0이었다.
- **④가 전체화면 제거·이관의 증거다.** `windowMode=0`인 예전 파일로 띄워도 테두리 없는
  창으로 떨어지고, **Windows 바탕화면 해상도는 2880×1800 그대로**였다(실행 전후 확인).
- ⑤는 가짜 바인딩 id를 넣어 `Could not override binding as no existing binding was found`
  경고가 났고, ⑥에서 `PlayerControls.inputactions`의 **진짜 Jump 바인딩 id**로 바꿔 넣자
  경고가 사라졌다 — 빌드가 `inputOverrides`를 실제로 읽어 적용한다는 뜻이다.
  (설정 창에서 키를 바꿔 **저장**하는 경로는 EditMode 왕복 테스트가 잠근다. 빌드에서 UI를
  눌러 보는 것까지는 하지 않았다.)
- 실행 로그에 예외·NullReference는 없었다(Vivox 403 제외 — 기존 사항).

**3) 적용 로그는 기본이 꺼짐인 것도 확인했다.** 위 로그를 보려고 `LogPrinter`의
`LogTag.Settings`를 **임시로** 켜서 빌드했고, 검증 뒤 되돌려 다시 빌드해 로그가 나오지
않는 것을 확인했다(판 ⑧). **임시 변경은 남아 있지 않다.**

**안 한 것:** 온라인 매치, 다른 모니터·다중 모니터, 바탕화면 해상도를 네이티브보다 낮게
둔 환경. Play Mode에서 설정 창 UI를 눌러 보는 것은 2026-09-20 항목의 결과를 그대로 둔다.

### 남은 위험 — 바탕화면 < 네이티브인 환경

지금 상한은 **모니터가 지원하는 최대 해상도**(`Screen.resolutions`의 최댓값)다. 이 개발
PC는 바탕화면이 곧 네이티브(2880×1800)라 차이가 없지만, **사용자가 Windows 바탕화면을
네이티브보다 낮게 쓰고 있으면** 목록에 바탕화면보다 큰 칸이 생긴다.

- 창 모드에서 그 칸을 고르면 **화면보다 큰 창**이 된다.
- 테두리 없는 창은 바탕화면보다 큰 렌더 해상도를 요구하게 된다(불필요한 부하).

`Display.main.systemWidth/systemHeight`가 빌드에서 무엇을 돌려주는지 재 본 뒤, 상한을
"바탕화면 크기, 못 읽으면 `Screen.resolutions` 최댓값"으로 바꾸는 편이 안전하다.
**재려면 이 PC의 바탕화면 해상도를 일시적으로 낮춰야 해서 하지 않았다.** 지금 코드는
"목록이 줄어 되돌릴 수 없는" 더 심한 증상을 막는 쪽으로 기울어 있다.

### 남은 일

1. **푸시와 MR이 남았다.** `develop`으로 여는 MR이고 템플릿은
   `.gitlab/merge_request_templates/Default.md`다. (이 PC에는 GitLab PAT가 없어 API로는
   못 연다 — 링크와 본문을 받아 웹에서 여는 방식이다.)
2. 위 "남은 위험"의 측정.
3. 작업 트리에 남아 있는 폰트 아틀라스·`.png.meta`·애니메이터 컨트롤러·`ProjectConfig`
   변경은 **이 작업과 무관한 Editor 부산물**이라 커밋하지 않았다. 테스트·빌드를 돌리면
   `ProjectSettings.asset`과 `PC_RPAsset.asset`이 줄바꿈만 바뀐 채로 또 나타나는데
   (내용 차이 0), Editor가 열려 있는 한 되돌려도 다시 생긴다.

## 2026-09-20 — UI 피드백 5건 반영 (폰트 제외)

- `feat/ui-feedback-polish`, origin에 푸시함. **develop에는 머지하지 않았다**(반대로
  develop을 이 브랜치로 받아 왔다 — 아이템 번호 재편 `c09a2501`). 피드백 6건 중 5건이고
  "게임 전체 폰트 개선"은 별도 브랜치에서 한다.
- develop을 머지할 때 `CURRENT_STATE.md` 한 곳만 충돌했다. 양쪽이 09-18 묶음 바로 아래
  같은 자리에 새 항목을 넣어서이고, 내용이 부딪힌 것이 아니라 둘 다 남겼다. 코드는 겹치지
  않는다 — develop은 ePrefabId·WeaponCatalog·NightItemEquipment 계열, 이 브랜치는 UI·오디오다.
- 재생성: 간판 순서는 `Tools/UI/Build Main Page V2`, 모달·종이 버튼은
  `Tools/SSketch/설정 UI 재생성`. **둘 다 돌려야** 씬/프리팹에 반영된다. 빌더 소스만
  고치고 끝내면 화면은 그대로다.
- `room-code-strip.png`는 손으로 그린 것이 아니라 `player-list-collapsed.png`를 잘라
  붙여 만들었다(왼쪽 마개+고리 둘 / 가운데 종이 늘림 / 왼쪽 모서리를 뒤집은 오른쪽 마개).
  다시 만들 일이 있으면 접힌 바의 landmark 값을 쓰면 된다 — 고리 4개 x 47~182,
  삼각형 x 583~635, 괘선 y 109, 종이 시작 x 14, 원본 644×119.
- **`GameInstance.Instance`는 없으면 `@GameInstance`를 만들고 `DontDestroyOnLoad`까지
  부른다.** 소리·로그처럼 있으면 좋고 없으면 넘어가는 자리에서는 새로 연
  `GameInstance.Current`(없으면 null, 만들지 않음)를 써야 한다. 이번에 `UIClickSfx`가
  `Instance`를 읽어 에디트 모드 테스트 1건을 깨뜨렸다가 고쳤다.
- 클릭음을 새 버튼에 따로 달 필요는 없다. `UIBase`가 열릴 때 훑는다. 다만 **화면이 열린
  뒤에 Instantiate하는 행**은 만든 쪽에서 `UIClickSfx.Attach(row.gameObject)`를 불러야
  한다(현재 설정 행·드롭다운 항목·방 목록 행·대기실 플레이어 행에 걸려 있다).
- 폰트 통일(피드백 6건 중 나머지 하나)은 이 브랜치에서 손대지 않았다. 별도 브랜치에서 한다.
- **미확인: Play Mode 실측을 하지 않았다.** 외관은 실제 스프라이트와 빌더 좌표·색값으로
  합성한 목업으로만 봤다. 접힌 바의 긴 제목 말줄임, 방 코드 띠의 6자리 숫자 실제 폭,
  모달 버튼 3개의 레이아웃 그룹 실측은 화면에서 확인이 남아 있다.
- 작업 전부터 있던 폰트 아틀라스·ProjectConfig·QualitySettings·PC_RPAsset·캐릭터
  컨트롤러·시작 화면 meta 변경은 건드리지 않았고 커밋에도 넣지 않았다.
- 옛 `room-code.png`는 지웠다. 되살리려면 커밋 `11a9655c` 이전에서 꺼내면 된다.

## 2026-09-20 — RightPanelUI 기반 인게임 그림 도구 패널

- `feat/ingame-drawing-ui`. 09-18의 원본 시안 분리판을 사용자가 준 RightPanelUI 패키지
  (`Downloads/unity_paint_tool_ui_package`) 기반으로 다시 만들었다(커밋 전 작업 교체).
- 재생성: `Tools/SSketch/InGame/Build Drawing Tool UI` → `Render Drawing Tool Preview`.
  선택 링 두 장은 `Art/UI/Source/DrawingPanel/make_selection_rings.py <패키지 RightPanelUI> <프로젝트 RightPanel>`로
  만든다. 패키지 원본 `Tools/selection_ring.png`는 알파가 0/255뿐이고 검정·순노랑 테두리 잔여가
  있어 그대로 쓰면 계단 현상이 난다.
- 붓 아이콘은 사용자 요청으로 지우개보다 작게(148 vs 184 단위) 둔다.
- 이전 판 잔여물(`Textures/DrawingTool/reference-tool-parts.png`, `drawing-panel-reference.png`)은 사용자 요청으로 삭제했다.
- 미확인: 16:9 외 화면비 실측, 온라인 매치, 밤 보강(Painting) 진입 시 패널 위치.
- 작업 전부터 있던 폰트/ProjectConfig/전투/캐릭터/시작 화면 meta 변경은 건드리지 않았다.

## 2026-09-20 — 설정 창 동작 검증 · 해상도 드롭다운 · 페이즈 시간 문서화

### 설정 창이 실제로 반영되는지 확인했다

Play Mode(StartScene)에서 설정 창을 열어 행을 직접 조작하고 결과를 확인했다.

- 화면 모드 선택기 → `windowMode` 반영. 해상도 드롭다운 5칸 → `1280×720 / 1600×900 /
  1920×1080 / 2560×1440 / 2880×1800` 저장 대상이 칸마다 정확히 대응.
- `적용` → `Apply()`가 `true`(15초 확인 필요)를 반환하고 `ConfirmDisplay()` 후
  `QualitySettings` 레벨이 `높음`, `vSyncCount`가 1로 실제 변경.
- 음량: `master 0 → -80dB`, `bgm 50 → -6.02dB`, `sfx 100 → 0dB`로 `GameAudioMixer`에
  반영. `AudioListener.volume`은 믹서가 있을 때 1로 고정되는 설계대로 동작.
- `Client/json/gameSettings.json`이 실제로 갱신되고, 검증 후 원래 값으로 복원했다
  (복원 결과가 원본 JSON과 동일함을 확인).
- 품질 3레벨(`낮음`/`보통`/`높음`)은 이름·shadow·전용 URP 에셋(`Low_RPAsset` /
  `PC_RPAsset` / `High_RPAsset`)까지 실제로 다르다.

**에디터에서는 화면 모드·해상도가 반영되지 않는 것이 정상이다.**
`SettingsService.ApplyDisplay`가 `Application.isEditor`에서 `Screen.SetResolution`
앞에 반환한다(에디터 창을 흔들지 않기 위함). 수직동기화·그래픽 품질은 그 앞에 있어
에디터에서도 즉시 반영된다. 주석으로 명시해 두었다.

### 찾아서 고친 버그 2건

1. **잠긴 설정 행을 마우스로는 그대로 바꿀 수 있었다.**
   `UI_SettingsRowBase.SetInteractable`이 포커스 버튼만 껐기 때문에, 테두리 없는 창에서
   비활성·자물쇠 표시된 해상도 행의 `‹ ›` 화살표가 계속 클릭됐다. 방향키만 막히고
   마우스는 통했다. `UI_SettingsRowSelector` / `UI_SettingsRowSlider` /
   `UI_SettingsRowToggle`이 `SetInteractable`을 덮어써 각자의 조작부까지 끈다.
2. **테두리 없는 창이 안내와 다르게 동작했다.**
   설정 창은 "테두리 없는 창에서는 바탕화면 해상도를 사용합니다"라고 안내하고 행을
   잠그는데, `Screen.SetResolution`에는 저장된 해상도를 그대로 넘기고 있었다. 이제
   `FullScreenWindow`일 때 `Screen.currentResolution`을 넘긴다.

### 해상도 설정을 16:9 표준 + 드롭다운으로 바꿨다

- 신규 `Assets/Game/App/Runtime/Settings/DisplayResolutions.cs`가 목록의 유일한 원본이다.
  `Standards` 배열: HD 1280×720 / HD+ 1600×900 / FHD 1920×1080 / QHD 2560×1440 /
  UHD 3840×2160.
- 이전에는 `Screen.resolutions`를 그대로 써서 **개발 PC에서 27칸**(4:3·5:4·16:10 혼재)이
  나왔다. 이제 **5칸**이다.
- 바탕화면보다 큰 표준은 뺀다. **바탕화면 해상도가 표준에 없으면 `모니터 기본` 한 칸을
  덧붙인다** — 개발 PC는 2880×1800(16:10)이라 이게 없으면 네이티브를 고를 수 없고 화면이
  늘어난다. 목록은 항상 폭 오름차순이다.
- 행 타입을 선택기 → **드롭다운**으로 바꿨다. 칸마다 `1920 × 1080 (FHD)`처럼 크기와 등급을
  함께 찍는다 — 선택기 값 칸(332px)에도 슬라이더 값 칸(58px)에도 이 문구는 안 들어간다.
- **펼친 목록은 행이 아니라 창이 들고 있다**(`UI_SettingsDropdownList`). 설정 행은 스크롤
  뷰 안이고 뷰포트에 `RectMask2D`가 걸려 있어서, 목록을 행의 자식으로 두면 아래로 펼친
  부분이 잘린다. TMP의 `TMP_Dropdown`도 같은 이유로 못 쓴다(펼친 목록을 드롭다운 자신의
  부모 아래에 붙인다). `UI_Settings`가 창 루트 아래에 목록 하나를 만들어 행들이 돌려 쓴다.
- **키보드는 목록을 열지 않는다.** 선택기와 같이 `←`/`→`로 값을 옮기고 양 끝에서 멈춘다.
  목록은 마우스로 펼치는 길이다.
- 신규 프리팹 2종을 `SettingsUIBuilder`가 만든다(`UI_SettingsRowDropdown.prefab`,
  `UI_SettingsDropdownList.prefab`). 이번에는 전체 재생성(`Tools/SSketch/설정 UI 재생성`)을
  돌리지 않고 **새 프리팹 2개만 생성하고 `UI_Settings.prefab`에 참조 두 줄만 추가**했다 —
  나머지 7개 프리팹의 fileID churn을 피하기 위해서다.
- **직렬화된 값이 바뀔 수 있다**: `SettingsService.Normalize`가 불러온 해상도를 목록 안의
  가장 가까운 값으로 스냅한다(`DisplayResolutions.Snap`). 목록에 없는 값이 남으면
  드롭다운이 가리키는 칸과 저장값이 어긋나 `변경됨`이 뜨지 않는데 화면은 다른 크기로
  뜬다. `SettingsValues.CreateDefaults`도 같은 스냅을 거친다. 예: 1366×768 → 1280×720.
- 규칙 소유 문서 `Docs/UI/SETTINGS_UI.md` §6.3·§7.1·신규 §9.2와 검증 체크리스트를 함께
  고쳤다(이전 규칙 "해상도 목록은 하드코딩하지 않는다"를 대체).

#### 만들면서 걸린 함정 둘 (다시 밟지 않기)

1. `UI_SettingsDropdownList.Awake`에서 `gameObject.SetActive(false)`를 불렀더니 **목록이
   열리자마자 닫혔다.** 프리팹이 이미 비활성으로 저장돼 있어 `Awake`는 `Open`이 켜는
   순간에야 처음 돌기 때문이다.
2. `SettingsUIBuilder.Panel` 헬퍼는 안쪽 면을 **만들 때의 크기로 고정**한다. 목록 상자는
   항목 수에 따라 열 때 높이가 정해지므로, 테두리만 길어지고 종이색은 처음 높이(100px)
   까지만 칠해졌다. 드롭다운 목록에서만 안쪽 면과 `Content`를 부모에 맞춰 늘어나게 바꿨다.

### 아침·점심·저녁 페이즈 시간이 어디서 정해지는지 문서화했다

시간의 주인이 **세 군데**다. 공동 작업자가 `PhaseConfig.asset`만 보고 헷갈리던 원인이다.

| 언제 | 주인 |
|---|---|
| 방에 들어가서 하는 멀티플레이 (기본 경로) | **C++ `GameLoopService.h`의 `constexpr` 4개** |
| 2900 미지원 구형 서버 fallback | `PhaseConfig.asset` → `InGameEntryPoint.ResolveHostPhaseSeconds` |
| 오프라인·단독 씬 | `PhaseConfig.asset` → `PhaseController.DurationFor` |

- 신규 문서 `Docs/Project/Dev/PHASE_TIMING.md` — 세 경로 표, 이름 대응표(서버 `Dawn` =
  클라이언트 `Morning` = 아침), 증상→원인 표, 관련 파일 목록.
- 주석을 넣은 곳: `GameLoopService.h`(영문 — 서버 소스는 전부 ASCII이고 `/utf-8`
  플래그가 없어 한글을 넣으면 C4828이 난다), `PhaseConfig.cs`, `PhaseController.cs`
  (`CurrentPhaseDuration` / 비율 필드 / `DurationFor`), `GamePhase.cs`(이름 대응표),
  `InGameEntryPoint.ResolveHostPhaseSeconds`.
- 서버 현재 값 10/10/20/10초는 **테스트 값**이고 기획 예산은 2:3:1 × 60초 = 120/180/60초다.
  `constexpr`이라 서버 재빌드가 필요하다는 점을 주석과 문서에 명시했다.
- **고치지 않고 문서에만 적어 둔 어긋남**: `PhaseController.CurrentPhaseDuration`이
  멀티플레이에서도 로컬 `PhaseConfig` 기준이라, 서버가 10초인데 에셋이 120초면 하늘이
  120초 페이스로 움직이다 10초에 끊긴다(노을이 거의 안 보인다). 고치는 방법은
  `PHASE_TIMING.md` §4에 적었다 — 연출 속도가 눈에 띄게 바뀌는 변경이라 합의 전에는
  손대지 않았다.

### 검증

- **Play Mode에서 드롭다운을 실제로 열어 확인했다.** 상자를 누르면 목록이 펼쳐지고
  **스크롤 뷰 경계에서 잘리지 않는다**(창 루트에 띄우므로). 5칸이 뜨고 고른 칸이 굵게 +
  잎색으로 표시되며, 고르면 값이 바뀌고 닫힌다. `←`/`→`는 목록 없이 값만 옮기고 양 끝에서
  멈춘다. Esc는 목록만 닫고 창은 남는다. 탭을 옮기면 닫힌다. 테두리 없는 창에서는 상자를
  마우스로도 못 펼친다. 스크린샷으로도 확인했다(저장소에는 남기지 않음).
- **EditMode 테스트 667개 중 656 통과.** `SettingsServiceTests`는 23/23 통과
  (기존 4건 + 신규 19건). 실패 11건은 엔딩 프리팹·애니 경로·MorningReviewUI·패드 4종으로
  2026-09-18 항목에서 stash 대조로 확인된 **기존 실패**와 같은 계열·같은 개수다.
  이번에 stash 대조를 다시 돌리지는 않았다(작업트리에 무관한 사용자 변경이 있어서).
- 신규 테스트 19건(TestCase 포함): 해상도 목록 10건(16:9 표준만 1 / 바탕화면 초과 제외 1 /
  네이티브 덧붙임 3 / 폭 오름차순 4 / 스냅 1), 품질 프리셋 이름 존재 1건, 저장 왕복 1,
  15초 확인 조건 1, 되돌리기 범위 1, 버리기 1, 탭별 기본값 1, 경계 클램프 1,
  손상 파일 1, 버전 불일치 1.
  테스트는 임시 경로 생성자(`SettingsService(string, SettingsValues)`)를 써서 실제
  `gameSettings.json`을 건드리지 않고, `QualitySettings`/`AudioListener`를
  SetUp/TearDown에서 복원한다.
- Unity 컴파일 오류 0(기존 경고만).
- **서버는 `GameLoopService.cpp`를 포함해 전부 컴파일 성공.** 링크만
  `LNK1104: Server.exe 파일을 열 수 없습니다`로 실패했는데, 검증 중 서버가 실행
  중이어서 exe를 덮어쓸 수 없었기 때문이다. 코드 변경은 주석뿐이다.
  **서버를 내리고 재빌드해 링크까지 확인하는 것은 아직 안 했다.**
- 서버 값 변경은 하지 않았다(주석만). 실제 페이즈 시간을 120/180/60으로 되돌리는 것은
  별도 결정 사항으로 남겼다.
## 2026-09-19 — 인게임 개울의 떠 있는 수면 가장자리 수정

- 원인: 수면 y=.52와 가장자리 지형 사이에 약 .38~.44m 간격이 있었다. 개울 끝 원판도 스트립과 겹쳤다.
- MainMapShorelineRepair가 주 개울 주변만 완만한 둑으로 보정하고, 둘레 샘플을 지형 안으로 매립한다. 끝부분은 겹치지 않는 바깥 반원으로 다시 구성했다. 영향받은 기존 식생/엄폐물의 바닥 높이도 보정한다.
- Tools > Main Map > Repair Floating Creek Edges. Wetlands 생성 과정에도 포함. 대기실 에셋은 변경하지 않는다.
- 검증: 실제 Sandbox에서 4개 개울 외곽 정점은 지형보다 최소 .157m 아래, 대표 횡단 지형 최대 경사 19.51도. 둑 위 2.1m 카메라 렌더 확인. 최종 캡처는 독립 PreviewScene의 MainMap_Shoreline_LowCamera.png.
- Play 도중 별개 HostAuthorityCharacterSpawner/PlayerInputReader NullReferenceException이 관측되어 전체 게임 무오류 또는 캐릭터 횡단 완료로 보고하지 않는다.


## 2026-09-18 — 아침→낮 시간 전환 UI

- PhaseTransitionCutscene의 시간 전환 UI 생성 조건에 Morning→Day 추가.
  기존 등장·퇴장 타이밍을 사용하며 화살표는 아침(오른쪽)에서 낮(왼쪽)으로 이동.
- 검증: Runtime dotnet build --no-restore 오류 0(기존 경고 2개), 변경 코드 diff --check 통과.
  Unity Play Mode 시각 확인 미실행.

## 2026-09-18 — 컷씬 시간 전환 UI

- UI_TimeTransition.cs와 meta 추가. PhaseTransitionCutscene의 낮→밤·밤→아침에서
  전용 오버레이 자식으로 생성하고 컷씬 진행률로 동기화, 컷씬 파괴 시 함께 정리.
- change-time-background 위에 time-icon UV 3등분과 낮/밤/아침 문구 배치.
  change-time-arrow를 180도 회전하여 아래에서 현재 시간 아이콘을 가리킴.
- 기본 3.5초 기준 0.70~1.19초 상단 등장, 1.26~2.31초 다음 시간으로 화살표 이동,
  2.56~2.98초 상단 퇴장. 마지막 검은 화면 전 UI 퇴장 완료.
- 방 생성 폰트 사용, 입력 차단 없음. 기존 컷씬 길이·서버 준비 게이트 동작 유지.
- 사용 에셋 2종의 mipmap/NPOT/alpha/Clamp 설정 정리, 기존 GUID 보존.
- 검증: 신규 소스를 포함한 Runtime dotnet build --no-restore 오류 0(기존 경고 2개),
  컷씬 코드 diff --check 통과. 실제 Unity Play Mode 애니메이션·해상도 시각 검증 미실행.

## 2026-09-18 — 인게임 HUD 배치 조정

- UI_DayStatus: TimeBackground 낮 (26,-21), 밤 (26,-85), DayBackground (33,-21),
  GoalBackground (-3.3,265) 적용. 기존 앵커/피벗 기준 anchoredPosition 좌표 사용.
- ThemeTitle·ThemeLabel Z 회전 낮 5.7도, 밤 10도. 밤 ThemeTitle 왼쪽 정렬,
  낮/아침에는 중앙 정렬과 낮 회전 복원. 제목을 enum 바인딩에 추가.
- 검증: Runtime dotnet build --no-restore 오류 0(기존 경고 2개), 변경 코드 diff --check 통과.
  Unity Play Mode 시각 검증 미실행.

## 2026-09-18 — 밤 인게임 HUD 배경

- UI_DayStatus에서 날짜·시간·목표·주제 배경의 -night 텍스처를 초기화 시 캐싱하고
  GamePhase.Night 진입 시 교체, 낮/아침에 기존 배경 복원. 매 프레임 Resources 로딩 없음.
- 밤 시간 배경은 3:1 비율에 맞춰 높이와 아이콘/문구 위치 조정. 밤 DAY 글자는 밝은 크림색 적용.
- 밤 PNG 4종에 기존 UI 임포트 설정을 사용한 새 meta 추가(기존 meta가 있으면 보존).
- 검증: Runtime dotnet build --no-restore 오류 0(기존 경고 2개), 변경 코드 diff --check 통과.
  Unity Play Mode의 페이즈 전환·레이아웃 시각 검증은 미실행.

## 2026-09-18 — 인게임 HUD 폰트 변경

- UI_DayStatus의 모든 텍스트에 방 생성 UI와 같은 RoomBrowserFonts(KCC-Ganpan SDF)를 적용.
- 검증: 신규 소스 포함 Runtime dotnet build --no-restore 오류 0, 기존 경고 2개.
  Unity Play Mode 시각 검증 미실행.

## 2026-09-18 — 인게임 날짜·시간·주제·목표 HUD

- UI_DayStatus.cs와 meta 추가, InGameEntryPoint에서 Fixed 레이어 등록 및 기존 씬 UI 정리 경로 연결.
- Resources/Art/UI/Extra의 제공된 배경 4종 사용. 좌측 상단 DAY 현재/전체와 페이즈 남은 시간,
  중앙 상단 오늘의 주제, 좌측 하단 오늘의 목표 배치. time-icon은 UV 3등분으로 낮/밤/아침 전환.
- PhaseController의 기존 IMGUI 표시 제거. CurrentGoal에 낮 준비 수와 아침 평가 수를 연결하며,
  목표 문구는 페이즈별 안내다. 별도 목표 할당 시스템은 추가하지 않았다.
- 컷신·매치 종료·컨트롤러 부재 시 숨김. 공용 TMP 폰트, 자동 글자 크기, raycastTarget=false 적용.
- 제공된 PNG meta GUID 유지, mipmap 해제·NPOT 원본 크기 유지·Clamp·alpha transparency 설정.
- 검증: 신규 소스를 임시 MSBuild targets로 포함한 Runtime dotnet build --no-restore 오류 0,
  기존 경고 2개. 수정 코드 diff --check 통과. Unity 제어 도구 없음: Console·Play Mode 시각 검증 미실행.
- 기존 사용자 폰트/서버/기타 파일 변경 보존.


## 2026-09-18 — 반복 자갈 바닥을 자연스러운 혼합 지면으로 변경

- MainMapGroundPaletteBuilder가 메인 Wetlands 전용 TerrainData/레이어를 만들어 잔디·흙·낙엽·소량 자갈 4종으로 칠한다. 이전 길의 83% 자갈 타일을 흙 중심으로 교체했다.
- 길 경계는 위치 노이즈로 흐트러뜨리고, 물가와 나무 아래에 다른 비율을 적용한다. 낙엽은 작은 군집으로 제한한다. 공유 서드파티/대기실 레이어는 수정하지 않는다.
- Tools > Main Map > Paint Organic Ground Palette에서 재적용한다. Wetlands 전체 재생성에도 포함된다.
- 검증: 높이 샘플 변경 0, TerrainCollider 데이터 일치, 4개 레이어 정상, 알파맵 가중치 합 오차 최대 1/255(저장 양자화), 실제 InGameSandbox Play 콘솔 오류 0. 물가/길 렌더 확인. 지형 충돌과 소품 배치는 유지한다.
- 캡처: Client/Art/references/MainMap_OrganicGround.png 및 MainMap_OrganicGround_Path.png.

## 2026-09-18 — 메인맵 생활 소품과 야생 정원 확장

- 현재 연결된 PF_MainVillageWetlands에 6종 테마 구역 15곳(화가 작업터·약초 좌판·목재 적치장·퍼골라 쉼터·우물·유적 정원), 꽃/버섯/허브류 326개 추가.
- MainMapVillageDressingBuilder가 고정 시드로 길·집·랜드마크·개울을 피해서 배치한다. 기존 환경 생성기도 이 단계를 호출한다. 지형과 기존 소품은 유지한다.
- 직접 조립한 차양·이젤·수레·통·상자·벤치·우물은 재질별 메시로 굽는다. 추가 렌더러 883→545개, 충돌체 228개. 기존 ThirdPartyUsed 식생/유적을 재사용했고 신규 패키지는 없다.
- 실제 InGameSandbox Play 및 작업터/좌판 이미지 확인. 길 위 캡슐 검사 108지점의 추가 장애물 0, 목재 엄폐벽 레이캐스트 3/3, 콘솔 오류 0. 온라인 다인/목표 기기 FPS 측정은 미실행.
- 재생성: Tools > Main Map > Dress Village with Workshops and Gardens. 결과 캡처: Client/Art/references/MainMap_Dressing_Workshop.png, MainMap_Dressing_Market.png.

## 2026-09-18 — 키 안내 여백·그리기 문구 정리

- UI_InteractionPrompt.cs: 오른쪽 위치 오프셋 -48→-20으로 조정(오른쪽으로 28 UI 단위 이동).
- PaintingEasel.cs: 그리기 시작 안내의 NetworkBinding.Status 접미사 제거.
- 검증: Runtime dotnet build --no-restore 오류 0(기존 경고 2개), 변경 파일 diff --check 통과.
  Unity Play Mode 시각 검증 미실행. 기존 사용자 변경 보존.


## 2026-09-18 — 우측 키 안내 간소화

- 확인·변경: UI_InteractionPrompt.cs, InteractionPromptUITests.cs. 이동·달리기·점프·ESC 행을
  공통 표시 목록에서 제외하고, 기본/추가 안내 구분선과 구간 간격을 제거했다.
- 배경 Panel을 초기화 시 비활성화하고 글자 최대 크기를 28→24, 최소 크기를 18→16,
  행 높이를 48→40으로 줄였다. 프리팹·키 입력 동작은 변경하지 않았다.
- 검증: Runtime/Editor dotnet build --no-restore 오류 0(Runtime 기존 경고 2개,
  Editor 경고 21개), 변경 파일 diff --check 통과.
  기존 UI 테스트의 표시/배치 기대값 수정. Unity Test Runner·Play Mode 시각 검증은 미실행.

## 2026-09-18 — V 키 안내 표시 누락 수정

- 확인: WaitingRoomEntryPoint의 V 안내 요청은 존재했으나 UI_InteractionPrompt.DisplayOrder에서
  V가 빠져 RenderHints가 해당 요청을 제외했다.
- 변경: DisplayOrder에 T 다음 V 추가, BasicKeyCount를 7로 조정해 기본 안내 구간에 포함.
- 검증: Runtime dotnet build --no-restore 오류 0(기존 경고 2개), 변경 파일 diff --check.
  실제 Unity Play Mode 표시 확인은 미실행.

## 2026-09-18 — WaitingRoom 음성 목록 정리

- 확인: UI_RoomVoice.cs·UI_RoomVoiceAccountRow.cs 및 meta, VoiceChatContracts.cs,
  WaitingRoomEntryPoint.cs, UI_InteractionPrompt.cs. 음성 오버레이는 코드로 생성된다.
- 변경: 음성 제목·마이크 버튼 제거, 연결 전 목록 숨김 및 목록 위치에 연결 중 상태 표시.
  IsInChannel 시 목록만 표시, 오류 상태 문구 유지. 우측 Default/PlayerList 키 안내에 V 토글 추가.
  eInteractionPromptKey.V는 기존 enum 값 보존을 위해 끝에 추가했다.
  마이크 그림 24 UI 단위 왼쪽 이동·닉네임 폭 축소, 비발화 alpha 및 배경 alpha 완화.
- 검증: Runtime dotnet build --no-restore 성공(오류 0, 기존 경고 2개), 변경 파일 diff --check.
  Unity 제어 도구 없음. 실제 Play Mode 레이아웃·Vivox 연결 전환·V 조작은 미검증.
- 문서: CURRENT_STATE.md·DEV_LOG.md 갱신. 기존 사용자 폰트/이미지 변경 보존.

## 2026-09-18 — WaitingRoom 채팅창 슬라이드

- 확인: UI_RoomChat.cs 및 meta·prefab, UI_WaitingRoom.cs의 플레이어 리스트 전환,
  WaitingRoomEntryPoint.cs의 T/ESC/메뉴 처리. Unity 제어 도구는 제공되지 않음.
- 변경: UI_RoomChat.cs에 기본 숨김 및 입력 포커스에 따른 상하 슬라이드·페이드 추가.
  0.14초·72 UI 단위, unscaledDeltaTime 사용. 재전환은 현재 위치/투명도에서 이어진다.
  숨김 중 수신·ESC 작성 내용 유지·다음 프레임 입력 활성화는 기존 흐름을 유지한다.
- 검증: dotnet build Client/Assembly-CSharp.csproj --no-restore 성공(오류 0, 기존 경고 2개).
  변경 파일 git diff --check 확인. Unity Console·Play Mode 시각/키 입력 검증은 미실행.
- 문서: CURRENT_STATE.md, DEV_LOG.md 갱신. 프리팹·씬·meta 변경 없음.


## 2026-09-18 — 미구현 밤 지급 아이템 교체

- 클라이언트 생성 시 1·2·3·4·5·9·10만 사용한다. 나머지는 `(기존 번호 + 2) % 10 + 1`로
  교체한다: 6→9(연막탄), 7→10(섬광탄), 8→1(전기 충격기), 11→4(권총).
- 수신 DTO/배정 서비스의 원본 번호는 보존한다. 생성·스폰·장착은 교체된 카탈로그 정의를 사용한다.
  등록 성공 시 기존/교체 번호를 LogWarning으로 한 번 남기고 지급 로그에도 두 번호를 출력한다.
- NightItemEquipmentTests에 전체 11개 번호 매핑 사례 추가. Unity 실제 지급 실행은 미검증.

## 2026-09-18 — 자동 지급 무기 장착 이벤트 구독 누락 수정

- 확정 원인: 2401 후 추가되는 Replica를 권총·방망이·바주카가 자동 지급 경로에서 구독하지 않았다.
  E 상호작용은 ResolveNetworkReplica를 호출하지만 자동 지급은 Replica에 직접 Pickup을 요청한다.
  따라서 모델 부착만 되고 PickUp/TryPickUp의 손 위치 보정·held 상태·장착 등록이 누락될 수 있었다.
- HitscanGun/PickupStunWeapon/BazookaWeapon의 Update에서 조기 반환 전에 Replica를 확인한다.
  NightItemEquipmentBinder는 생성 시점과 스폰 확정 시점 모두를 기준으로 한 프레임을 기다려
  구독 이후에 캐시 상태 재생과 자동 획득을 진행한다.
- 늦게 추가된 Replica 구독 및 중복 구독 방지 회귀 테스트 3종 추가.
  Runtime/Editor 빌드 오류 0. Unity Test Runner 실행과 실제 손 위치·클릭 사용 검증은 미실행.

## 2026-09-18 — 밤 지급 무기 로그

- NightItemEquipmentBinder의 신규 지급 오브젝트 등록 직후 로그 추가. 루프·라운드·
  플레이어·로컬 여부·아이템 정의 ID·무기 이름·actor/object EntityId를 출력한다.
  기존 중복 검사 이후 위치여서 매 프레임 출력하지 않는다. 장착 완료를 의미하는 로그는 아니다.
- LogTag/LogPrinter에 기본 활성화된 NightItem 카테고리를 추가했다. 다른 무기 로그 설정은 유지.
- 검증: Runtime dotnet 빌드 오류 0(기존 경고 2개), 변경 파일 diff --check.
  로그만 추가하여 별도 테스트는 추가하지 않았다. 실제 Unity 로그 출력은 미확인.

## 2026-09-18 — 밤 지급 EntityId·종료 commit 오류 원인 수정

- 확정 원인 1: 기존 계산 `base+2048+round*1024+actor`는 base=1024, round=1,
  actor=2일 때 로그와 같은 5122를 생성한다. EntityIdRange.WorldObjectEnd=4999라
  WorldObjectService.IsAcceptable에서 거부한다. 서버가 이 ID를 허용하더라도 클라이언트 계약 밖이다.
- 확정 원인 2: 만료 Drop을 OwnedHidden으로 보내지만 현재 서버 ParseObjectCommit는
  Equipped/Carried/WorldDynamic 분기만 승인한다. 나머지는 false를 반환하므로 2408 실패가 된다.
  뒤이은 2406 성공 결과의 sequence는 서버 interaction의 recorded sequence=0과 불일치해
  ValidateHostObjectInteractionResult에서 거부된다. 이 경로는 2407 응답을 보내지 않아 timeout으로 이어진다.
- 제공된 클라이언트 timeout request ID와 서버 거부 request ID는 다르므로 해당 첫 timeout의
  개별 요청 연관성은 확정하지 않았다. 2415는 분석·수정에서 제외했다.
- 수정: NightItemEntityIds와 meta, NightItemEquipmentBinder의 최초 참가자별 compact 슬롯,
  PaintingNetworkBridge의 예약 슬롯 건너뛰기, HostAuthorityWeaponObjectController의 종료
  WorldDynamic Drop, NightItemEquipmentTests의 서버 호환 기대값, NightItemEntityIdTests와 meta.
  숨김·만료 후 재획득 거부는 유지하고 서버/와이어 규격/EntityId 구간은 변경하지 않았다.
- 검증: Runtime/Editor dotnet 빌드 오류 0(기존 경고), 신규 ID NUnit 테스트 2개 독립 실행 통과,
  변경 파일 diff --check 통과. 실제 클라이언트 코덱으로 두 186B 프레임을 생성하고 서버의
  ParseObjectCommit 함수·packed record/enum 정의를 그대로 추출한 C++ harness에서
  OwnedHidden 거부/WorldDynamic 승인 재현. 임시 runner/harness는 제거했다.
- 미검증: 실제 서버 네트워크 왕복·Unity 장착/숨김 테스트 실행. 기존 ID 5122 오브젝트가
  남아 있는 진행 중 월드에서는 정상 ID로 자동 이관하지 않으므로 새 경기에서 재확인한다.

## 2026-09-18 — 밤 배정의 실제 획득·종료 숨김 연결

- 확인: CombatSliceBootstrap·WeaponCatalog/asset·IHeldItem·무기 4종·HeldItemUtility,
  HostAuthorityWeaponSpawnBinder/WeaponObjectController, ObjectReplica/ObjectService,
  EntityIdRegistry/Range, 서버 2408 handler의 요청 식별자·pending 요청 검증.
- 변경: NightItemEquipmentBinder와 meta, InGameEntryPoint, CombatSliceBootstrap,
  HostAuthorityWeaponSpawnBinder/WeaponObjectController, IHeldItem·무기 4종,
  ObjectReplica/ObjectService, NightItemEquipmentTests와 meta, 개발 문서 및 PACKET_SPEC의 구현 상태.
- 지급 시 각 플레이어/라운드별 무기를 생성한다. 호스트가 2400 스폰 → 2401 확정,
  해당 플레이어가 자동 2404 Pickup 요청 → 기존 호스트 2408/2409 확정으로 장착한다.
  직접 만든 requestId=0 장착 commit은 서버가 거부하므로 사용하지 않는다.
- 밤 PhaseEnd부터 모든 지급 오브젝트를 로컬 해제·비활성화한다. 만료 등록은 다음
  라운드까지 유지해 pending 장착 완료 후 보내는 Drop을 OwnedHidden으로 확정하고
  재획득을 거절한다. 홀스터/바닥에 놓인 무기도 포함하며 다음 라운드·월드·씬에서 파괴한다.
- 앱 ObjectService에 현재 월드 Spawn/최신 ObjectState 보관·재생을 추가했다.
  씬보다 패킷이 먼저 도착해도 캐릭터와 무기 초기화 후 장착을 재생한다.
- ID 이름표는 서버에 없어 카탈로그 앞 11개 슬롯을 현재 가정으로 사용한다.
  사용자에게 대응표 질문을 보냈으나 미응답. 매핑은 NightItemEquipmentBinder의 카탈로그
  조회 한 곳에 있다. 실제 이름표가 다르면 이 부분을 맞춰야 한다.
- 검증: Runtime/Editor dotnet 빌드 오류 0(기존 경고), 신규 Unity Editor 테스트 6개
  컴파일 확인, 변경 파일 git diff --check 확인. 임시 Editor 자동 실행 스크립트는 결과를
  받지 못해 제거했다. 테스트 실제 실행·활성 씬/Console 확인·Play Mode·서버 E2E는 미검증.
  신규 파일/기존 누락 파일은 임시 MSBuild targets로 포함했으며 생성 csproj는 수정하지 않았다.

## 2026-09-18 — 서버 밤 아이템 지급 수신

- 확인: 서버 GameLoopPacket.h·PacketIdentifier.h·GameLoopTypes.h·GameLoopService.cpp의
  2200 규격·정의 ID 1~11·PhaseStart 이후 지급 순서, 클라이언트 GameLoop 서비스·
  레지스트리·AppServices·기존 테스트.
- 변경: NightItemGrantedNotification.cs, NightItemGrantService.cs와 각 .meta,
  PacketModels.cs, MessageSerialization.cs, AppServices.cs, 기존 GameLoopProtocol/
  ClientService 테스트, PACKET_SPEC.md, 개발 상태·이력 문서.
- 서버에 이미 추가된 계약을 PACKET_SPEC에 기록했다. 서버 와이어 규격은 변경하지 않았다.
- 후속 연결: 소비자에 `INightItemGrantService`를 주입하여 `LocalGrant`/`Grants`를 조회하거나
  `Granted`/`Cleared`를 구독한다. 값은 현재 라운드 배정이며 소비 상태를 나타내지 않는다.
  인게임 생성·장착·인벤토리는 이번 범위 밖이다.
- 검증: Runtime/Editor dotnet 빌드 오류 0(기존 경고), 신규 NUnit 테스트 5개를 임시
  독립 .NET runner에서 실행하여 통과. 서버 21B 프레임·64비트 ID·TCP 전용 등록·
  잘못된 payload 거부, 플레이어별 배정·중복/충돌·이전 루프/라운드 차단·종료·
  Reset·새 루프·연결 종료/실패·Dispose 검증. 변경 파일 git diff --check 통과.
- 생성 csproj에 이번 파일과 기존 InteractionOutlineHighlight.cs가 누락되어 임시
  MSBuild targets로 포함하여 빌드했다. 생성 csproj는 수정하지 않았다.
  Unity 제어 도구가 없어 활성 씬·Console·Test Runner·Play Mode는 확인하지 못했다.
  실제 서버 수신은 미검증. AGENTS가 참조한 로컬 DayNightV5 문서는 없다.

## 2026-09-18 — feat/morning-review-ui 인계

- 최신 원격 develop fc9896bf에서 분기. 이전 에셋 브랜치는 원격 병합 완료. 평가 변경만 선별 커밋/푸시/Draft MR 대상으로 준비.
- 최신 코드에서 평가 테스트 32/32, 기본 HTML 25검사 통과. 이전 Unity 15렌더/격리 Play Mode 기록은 아래 절 참조.
- 확대 실행 50개 중 develop의 ReviewGallery 그림 강조 대상 테스트 1개 NullReferenceException. 원본 테스트/런타임 변경하지 않음.
- Server/Server.vcxproj Debug x64 빌드 성공. SolutionDir를 저장소의 Server/로 명시해야 include 경로가 맞는다. C4828 경고는 기존 소스.
- 코드/프리팹 충돌 없음. 개발 문서 3개는 양쪽 기록 보존. v10 시안/공용 폰트/캐릭터/무기/아트 메타는 커밋 제외.
- 남은 폰트 임포트/실서버 검증과 위 확대 테스트는 MR 해제 전 확인. 실제 develop 병합은 수행하지 않는다.


- 우측 안내의 기본 키 6종을 상단으로 정렬하고 두 섹션이 모두 있을 때만 HintSeparator를 표시한다.
  PlayerInteractor는 편집 UI의 좌클릭 드래그와 전투 상태의 공격/발사/3인칭 우클릭 조준을 추가한다.
  구분선 표시·단일 섹션 숨김 및 마우스 행의 Editor 회귀 테스트를 추가했다. Play Mode는 미실행.

## 2026-09-18 — 무기 양식 통일 3/3 완료 (로켓런처 이관)

야구방망이가 Play Mode(기절 횟수·돼지 모션·양쪽 화면 이펙트)로 확인된 뒤 착수했습니다.

**바꾼 파일**
- `Config/WeaponDefinition.cs` — `PooledProjectileId` 추가.
- `Runtime/CatalogWeapon.cs` — `TrySpawnPooledProjectile` 추가. 전용 투사체를 풀에서
  빌려 `RocketProjectile.Launch`로 쏘고, 풀이 없거나 전용 투사체가 아니면 공용 투사체로
  물러납니다. `Rent`가 위치를 안 받으므로 `Launch` 전에 총구로 옮깁니다.
- `Config/WeaponCatalog.asset` — 로켓런처: `NetworkDefinitionId` 606, 넉백 4,
  `BlastForce` 35, `BlastUpwardBoost` 2, `SelfRecoil` 0.8, `PooledProjectileId` 500.
- `Runtime/CombatSliceBootstrap.cs` — 배치 교체, `RocketLauncherDisplayName` 추가,
  죽은 `SpawnTestPickupIfMissing` 제거.
- `Runtime/HostAuthorityWeaponSpawnBinder.cs` — 마지막 타입 분기(바주카) 제거,
  죽은 `FindClub` 제거.

**수치 근거.** 전용 스크립트는 `BlastProfile.Rocket`(Force 35 · UpwardBoost 2)을 그대로
쓰고 발사 반동 `-방향 × 0.8`을 줬습니다. 카탈로그의 `BlastForce`/`BlastUpwardBoost`를
0으로 두면 `ResolveBlastForce()`가 `KnockbackSpeed × PlayerMass(3)` = 12로 계산해
폭발이 35에서 12로 **약해집니다.** 그래서 셋 다 명시값으로 옮겼습니다. 카탈로그에 있던
넉백 9는 적용된 적 없는 값이라 실제값 4로 내렸습니다.

**결과.** `CollectNetworkWeapons`가 `CatalogWeapon` 순회 하나만 남았습니다. 새 무기는
카탈로그에 `NetworkDefinitionId`만 넣으면 바인더를 고치지 않아도 멀티에 올라갑니다 —
`IHostAttackWeapon.HostNetworkDefinitionId`의 주석이 주장하던 상태에 드디어 도달했습니다
(다만 그 프로퍼티 자체는 여전히 소비처 0건이라, 정리하거나 바인더가 그것을 쓰도록
바꾸는 것이 남아 있습니다).

**확인 필요.** ① 로켓이 전과 같은 속도·궤적으로 날아가고 연기 트레일이 붙는지
② 폭발 반경·세기가 전과 같은지(약해지면 `BlastForce`) ③ 발사 반동이 남아 있는지
④ 2인에서 상대 화면에 로켓이 보이는지(정의 606) ⑤ 로켓이 두 발 날아가지 않는지
(`HostDrawsOwnShotLocally`는 전용 때와 같은 true).

**외형 — RPG7 모델 적용 (사용자 요청).**

⚠️ **또 프리팹을 잘못 읽었습니다.** `PF_PickupBazooka`의 `Visual` 실린더는
`m_IsActive: 0`(꺼짐)이고, 실제 외형은 루트에 중첩된 프리팹 인스턴스 `RPG7`이었습니다.
방망이 때(`PF_PickupClub` vs `PF_Temp_PickupClub`)와 같은 종류의 실수입니다.

> **다음 사람에게.** 전용 픽업 프리팹은 **임시 실린더를 꺼 두고 실제 모델을 중첩
> 프리팹으로 붙이는** 구조입니다. `m_Mesh`만 grep하면 꺼진 실린더가 잡혀 "모델 없음"으로
> 오해합니다. `m_SourcePrefab`과 `m_IsActive`를 함께 보고, 어떤 프리팹이 실제로 쓰이는지는
> **파일 이름이 아니라 `PrefabCatalog.asset` 매핑**으로 확인하십시오.

- `Model` ← `RPG7.prefab`(`02baef62b1bfedf40bb369fb7542b9e7`, 루트 `1411512464560164`).
  팩 `Low Poly Weapons VOL.1`은 `.gitignore` 대상이 아님을 확인했습니다.
- 인스턴스가 쓰던 값 그대로 `ModelScale 2`, `ModelLocalEuler (0,180,0)`.
  `ModelLocalPosition (0,0,-0.1)`은 원거리 루트 오프셋 상쇄분입니다.
- `LODGroup` 없음 → 방망이 때의 `ForceLOD` 처리는 불필요.

## 2026-09-18 — 로켓런처 조준·자폭 보정 (사용자 보고)

증상 ① 호스트가 쏘면 **자기가 즉시 넉백돼 공중으로 뜸** ② **착탄이 십자선보다 아래**.

원인(추정): `CatalogWeapon`이 투사체를 **카메라 전방 그대로** 쏘고 총구도 몸에서 0.35m
앞이었습니다. 총구가 카메라보다 아래라 궤적이 십자선 아래로 내려가고(②), 몸 가까이서
출발해 발밑 지형에 걸리면 폭발 반경 4.5m가 쏜 사람을 잡습니다(①). 전용 프리팹 시절
바주카는 총구가 **0.6m** 앞이었고 `WeaponAiming`으로 조준점에 **수렴**시켰습니다.

- `MuzzleForwardOffset` 추가 — 투사체 0.6m, 나머지 0.35m(기존값 유지).
- `ProjectileLaunchDirection` 추가 — `WeaponAiming.TryResolveAimPoint` +
  `ResolveLaunchDirection`으로 총구→조준점 수렴. **투사체 경로에만** 적용했습니다
  (근접·히트스캔은 판정을 카메라에서 하므로 건드리지 않았습니다).
- `HostMuzzlePosition`도 투사체일 때 같은 0.6m 앞을 돌려줍니다. 호스트와 클라이언트가
  다른 자리에서 쏘면 화면의 로켓과 확정 착탄점이 어긋납니다.
- 손에 드는 위치를 올렸습니다 — 로켓런처 `ModelLocalPosition.y` 0 → **0.2**.

⚠️ 섬광탄·연막탄도 투사체라 이 수렴 보정을 함께 받습니다. 던진 것이 십자선에 더
정확히 떨어지는 방향의 변화이지만 **손맛이 조금 달라질 수 있습니다** — 확인이 필요합니다.

**맨손 타격 이펙트가 호스트에서만 보이던 문제 (사용자 보고).**
`BareHandAttack.ApplyImpact`가 이펙트를 냈는데, 그 메서드는 **호스트에서만** 돌아갑니다
(`ResolveBareHandAttack`). 맨손은 무기 오브젝트가 없어 2708 의 무기 엔티티 자리에
**공격자 본인의 엔티티**가 실리므로, 원격의 `PresentWeaponResult`가
`_weapons.TryGet`에서 찾지 못해 아무것도 그리지 않았습니다.

- `ApplyImpact`에서 이펙트 호출을 빼고, `BareHandAttack.PresentHit`를 공개했습니다.
- `HostAuthorityCombatPresenter.PresentImpact`가 정의 번호 `BARE_HAND`일 때 이를 부릅니다.
  확정 하나당 한 번이라 호스트에서도 중복되지 않습니다.
- `ApplyImpact`의 `poolScope` 인자는 이제 쓰이지 않습니다(호출부 유지를 위해 남겨 둠).

### 기절 모션이 안 나오는 원인 — 리그 타입 불일치 (2026-09-18 확인)

**기절 클립이 Humanoid인데 캐릭터 리그가 Generic입니다.** Humanoid 클립은 Generic
아바타로 재타겟되지 않아, 재생은 되지만 뼈가 하나도 움직이지 않습니다.

| 에셋 | `animationType` |
|---|---|
| `Animation/ModularAnimalKnightsPolyart/Dizzy.fbx` (기절) | **3 = Humanoid** |
| `Animation/ModularAnimalKnightsPolyart/DefendGetHit.fbx` (피격) | **3 = Humanoid** |
| `Pig.fbx` · `Dog.fbx` 등 콘셉트 캐릭터 | **2 = Generic** |

UnityChan(Humanoid) 시절에 맞춰 만든 연출이 콘셉트 캐릭터(Generic)로 갈아타면서 깨진
것으로 보입니다. **무기 작업과 무관하며 이번 변경으로 생긴 회귀가 아닙니다.**

배제한 것: 클립 참조는 정상 해소, `SetStunned`는 호출됨(조작이 실제로 멈춤),
모드 컨트롤러 충돌 아님(맨손에서도 발생), 스킨 교체 시 Animator 재바인딩도 되어 있음.

**고치려면 두 가지가 필요합니다.**
1. 리그별 Generic 클립 **베이크** — `Modes/Bat/BatIdle_PigRig.anim` 계열을 만든 것과 같은
   파이프라인입니다. 현재 기절·피격용으로 베이크된 클립은 **하나도 없습니다**(검색 0건).
   Unity 에디터가 필요한 작업이라 코드로 대신할 수 없습니다.
2. **리그별 클립 선택** — `PlayerAnimationConfig`는 `_hitReactionClip`/`_stunClip`을
   각각 **하나씩만** 들고 있습니다. `CharacterModeCatalog.ResolveController`처럼
   기본 Animator Controller를 키로 리그별 클립을 고르는 표가 필요합니다.

콘셉트 캐릭터 컨트롤러(`PigPlayer.controller` 등)에는 기절/피격 상태도 트리거도 없어서
(상태: Idle·Walk·Carry·Draw·PickUp·HoldItem, 트리거: OnBaseAttack·OnJump·OnDash·OnPickUp·OnGround)
컨트롤러 전이로 우회하는 싼 방법도 없습니다.

지금까지 배제한 것: 기절 클립 참조 정상(`DefendGetHit`·`Dizzy` 둘 다 해소),
`SetStunned`는 `StunnableActor.IsIncapacitated`가 구동하며 기절 자체는 동작 중,
스킨 교체 시 `PlayerAnimatorDriver.Configure`로 Animator 재바인딩도 되어 있음.

확인한 재생 방식: `PlayReaction`이 **별도 `PlayableGraph`**(`AnimationPlayableOutput`)를
만들어 Animator 출력을 가로챕니다. 다음에 볼 곳은 그 그래프가 곧바로 깨지는 경로입니다 —
`Animator.Rebind()`(`CharacterModeContext.ApplyAnimatorController`, `CharacterRig.Rebind`)
또는 Animator 비활성/컬링. `PlayerAnimatorDriver.Configure`가 `_isStunned`를 초기화하지
않는 점도 함께 볼 것(기절 중 재구성되면 상태가 어긋납니다). 조사한 것 — 기절 클립 참조는 정상입니다
(`DefendGetHit.fbx`·`Dizzy.fbx` 둘 다 해소됨). `SetStunned`는 `StunnableActor.IsIncapacitated`가
구동하므로 무기 쪽 변경과 무관합니다. 다음에 볼 곳은 **Animator Controller 소유권 충돌**
입니다 — `PlayerAnimatorDriver.SetStunned`가 `runtimeAnimatorController`를 갈아끼워 반응
클립을 재생하는데, `CharacterModeContext.ApplyAnimatorController`(Bat/Gun 모드)도 같은
값을 씁니다. 모드 쪽이 덮어쓰면 기절 모션이 바로 사라집니다.

## 2026-09-18 — 전용 프리팹 방식 잔재 일괄 제거 (로켓런처 동작 확인 후)

로켓런처까지 Play Mode로 확인된 뒤, 전용 프리팹 방식의 흔적을 전부 지웠습니다.

**지운 스크립트 4개** — `HitscanGun.cs` · `PickupStunWeapon.cs` · `BazookaWeapon.cs` ·
`ICatalogTunedWeapon.cs` (+각 `.meta`).

**지운 프리팹 5개** — `PF_PickupClub` · `PF_Temp_PickupClub` · `PF_PickupPistol` ·
`PF_Temp_PickupPistol` · `PF_PickupBazooka` (+각 `.meta`).

**지운 코드** — `CombatSliceBootstrap`의 `SpawnLegacyPickup`, `ApplyCatalogTuning`,
`SpawnWeaponPickups`의 전용 프리팹 분기, `PickupStunWeapon` 중복 검사.

**지운 그 밖** — `PrefabCatalog.asset`의 `_id: 604/605/606`,
참조를 잃은 `BatAttack_PigRig_Humanoid.anim`.

**남긴 것** — `ePrefabId`의 `PICKUP_TASER/CLUB/PISTOL/BAZOOKA` 번호(아이템 번호로
계속 쓰이고, 재사용 방지 목적). `WeaponCatalog.FindByLegacyPickup`은 호출부가 없어졌지만
메서드는 남기고 주석으로 표시했습니다.

**삭제 전 확인** — 다섯 프리팹 모두 **씬 참조 0건**, `PrefabCatalog` 외 참조 없음.
삭제 후 해당 guid 잔존 참조 0건, 고아 meta 0건, 삭제한 네 타입의 **코드 참조 0건**
(남은 언급은 전부 주석). Unity는 꺼져 있어 `AssetDatabase` 대신 파일 삭제로 처리했습니다.

**결과.** 무기 스폰 경로가 `SpawnCatalogPickupIfMissing` 하나, 네트워크 수집이
`CatalogWeapon` 순회 하나만 남았습니다. 전기 충격기를 구현할 때 참고할 "다른 방식"이
저장소에 더 이상 없습니다.

## 2026-09-18 — 전기 충격기 전용 프리팹 삭제

미구현 무기라, 다른 무기가 전부 공용 픽업으로 통일된 뒤 이것만 전용 프리팹으로 남으면
나중에 구현할 때 기준이 헷갈리므로 지웠습니다(사용자 결정).

- 삭제: `Features/Combat/Prefabs/PF_PickupTaser.prefab` + `.meta`.
  Unity가 꺼져 있어 `AssetDatabase` 대신 파일 삭제로 처리했고, **먼저 참조를 전수
  확인**했습니다 — `PrefabCatalog.asset`의 `_id: 603` 한 곳뿐이었고 함께 지웠습니다.
  삭제 후 해당 guid 잔존 참조 0건, 고아 meta 0건을 확인했습니다.
- `WeaponCatalog.asset` 전기 충격기 `LegacyPickupId` → 0.
  `WeaponCatalog.cs`의 `ResetToDefaultRoster` 기본값에서도 `legacyPickup` 제거
  (안 지우면 "기본 20종으로 채우기"가 없는 프리팹을 다시 가리킵니다).
- `ePrefabId.PICKUP_TASER = 603`은 번호 재사용 방지를 위해 남기고 주석으로 사정을 적었습니다.
  `PickupStunWeapon`의 Taser 분기 코드 자체는 그대로입니다.

**부수 효과: `CombatSliceBootstrap.SpawnLegacyPickup`이 도달 불가능해졌습니다.**
전용 프리팹 분기 조건은 `LegacyPickupId != NONE && NetworkDefinitionId == NONE`인데,
`LegacyPickupId`가 남은 무기 셋(방망이 604·권총 605·로켓런처 606)은 전부
`NetworkDefinitionId`도 갖고 있어 조건이 성립하지 않습니다. 제거할지는 미결입니다
(제거하면 `PF_PickupClub`·`PF_Temp_*`·`PF_PickupBazooka`도 코드에서 완전히 분리됩니다).

## 2026-09-18 — 멀티 실플레이에서 나온 버그 2건 수정

**1. 호스트가 때릴 때만 기절이 2배로 쌓임** (사용자 보고: 방망이 첫 기절 7대→4대, 두 번째 4대→2대)

`CatalogWeapon.Melee`/`Hitscan`에 권위 세션 가드가 없어 로컬 판정과 호스트 확정이
중복 적용됐습니다. 호스트에서는 로컬 판정 대상이 곧 권위 액터이기 때문입니다.
`Features/Combat/Runtime/CatalogWeapon.cs`에 `if (IsHostJudged) return;` 두 곳 추가
(연출 뒤, 상태 변경 앞). **연출은 건너뛰지 않습니다** — `HostDrawsOwnShotLocally`가
true라 확정 알림이 다시 그리지 않기 때문입니다.

이관 이전부터 있던 결함입니다. 스턴건은 게이지 100(한 방)이라, 섬광탄·연막탄은
`StunSeconds` 0이라 증상이 보이지 않았습니다. 게이지 15인 방망이에서 처음 드러났고
권총(15)도 같은 상태였을 것입니다. **다음 사람 참고:** 새 무기를 `CatalogWeapon`에
올릴 때 로컬 판정과 호스트 확정이 겹치지 않는지 반드시 확인하십시오.

**2. 돼지 스킨만 방망이 모션 없음** (호스트·게스트 무관)

`Animation/Modes/Bat/animator_motion_bat.controller`의 `BasicAttack` 모션이
`BatAttack_PigRig_Humanoid.anim`을 가리켰는데 **그 클립은 본 경로 바인딩이 0개**입니다
(정상 클립은 20개). 옆에 있던 정상 클립 `BatAttack_PigRig.anim`
(`0626cec5c54ec454eacdceda8f979547`)으로 guid 하나만 교체했습니다.

원인 후보에서 제외한 것 — 카탈로그 돼지 항목 존재함, `PF_PigPlayer`가 해당 컨트롤러 사용,
레이어 이름 `Base Layer`/`UpperBody`로 타 컨트롤러와 동일, `OnBaseAttack` 전이 정상.
클립을 의심하기 전에 이 넷을 다시 확인하느라 시간을 썼으니 기록해 둡니다.

`BatAttack_PigRig_Humanoid.anim`은 이제 참조처가 없습니다(삭제 여부는 판단 필요).

**검증:** 둘 다 코드/에셋 수정만 했고 **컴파일·Play Mode 미실행**입니다.

## 2026-09-18 — 무기 양식 통일 2/3 (야구방망이 공용 픽업 이관)

권총 이관이 Play Mode로 확인된 뒤 착수했습니다(사용자 확인: 이펙트 양쪽 정상, 자세·위치 정상).

**바꾼 파일.**
- `Config/WeaponCatalog.asset` — 야구방망이: `NetworkDefinitionId` 604, 사거리 2.2, 넉백 2.2,
  `PooledImpactEffectId` 306(1초).
- `Runtime/CombatSliceBootstrap.cs` — 배치를 `SpawnCatalogPickupIfMissing`로 교체,
  `ClubDisplayName` 상수 추가, `SpawnTestPickupIfMissing`의 클럽 중복 검사 제거.
- `Runtime/HostAuthorityWeaponSpawnBinder.cs` — `PickupStunWeapon` 분기 제거.
  **남은 타입 분기는 바주카 하나.**
- `Runtime/CatalogWeapon.cs` — 90도 눕히기 조건을 `UsesPlaceholderShape && IsRanged`로 축소.

**수치 근거(손맛 보존).** 이관 전 클럽의 실제 유효값은 사거리 2.2(`_attackRange`),
넉백 2.2(`_clubPushStrength`), 쿨 0.8·기절 2초·게이지 15(카탈로그)였습니다. 카탈로그에
적혀 있던 사거리 3·넉백 4는 `Host*` 속성이 프리팹 값을 읽고 있어 **한 번도 적용된 적이
없는 값**이라, 그대로 두면 이관과 동시에 조용히 세졌을 것입니다.

**외형 — 실제 방망이 모델 지정 (사용자 요청).**

⚠️ **앞선 조사에서 프리팹을 잘못 봤습니다.** `PICKUP_CLUB`(604)은 `PF_PickupClub`이
아니라 **`PF_Temp_PickupClub`** 에 매핑돼 있습니다(`PrefabCatalog.asset` 38행). 전자는
내장 실린더라 "방망이는 회색 원기둥"이라고 적었는데, **실제로 쓰이는 후자는 Baseball
Bats 팩의 LOD_0 메시**입니다. `PF_PickupClub`은 아무 데서도 참조되지 않는 미사용
프리팹입니다. 다음 사람은 프리팹을 파일 이름이 아니라 `PrefabCatalog` 매핑으로 찾으십시오.

- 카탈로그 `Model` ← `Baseball_Bat_03.prefab` (`1a3588c093ba8e74fa25f9822468fdb2`,
  루트 GameObject `9123681797893705362`). 그 LOD_0은 기존 Visual과 메시 fileID
  (`5895419233873424726`)·머티리얼(`795ccf27…` = `M_Baseball_Bat_03`)이 동일합니다.
- **`Baseball Bats`는 `.gitignore` 목록에 없어 커밋되는 팩입니다.** 무시 규칙이 팩
  이름별이라 이 팩은 대상이 아닙니다 — 확인 후 참조했습니다.
- `ModelLocalPosition (0,0,0.05)`으로 근접 루트 오프셋 `(0,0,-0.05)`을 상쇄.
- `WeaponModelBuilder.Build`에 **`LODGroup.ForceLOD(0)`** 추가. 손에 든 무기는 화면 점유
  비율이 작아 LOD가 낮은 단계로 떨어지거나 마지막 임계 아래에서 사라집니다(이 팩 LOD_0
  임계 0.8). 컴포넌트를 지우면 LOD 자식이 전부 살아나 겹쳐 그려지므로 고정만 합니다.
  이 처리는 앞으로 LOD가 든 어떤 팩 프리팹을 무기 모델로 써도 그대로 적용됩니다.

**확인 필요.** 방망이를 들어 ① 세워 쥐는지(눕지 않는지) ② 명중 시 히트 이펙트가 나는지
③ 7대에 기절하는지(게이지 15) ④ 2인에서 상대 화면에 픽업·타격이 보이는지(정의 604).

## 2026-09-18 — 무기 양식 통일 1/3 (권총 공용 픽업 이관)

**목표.** 구현된 무기 6종의 구현 양식을 섬광탄·연막탄 방식(공용 픽업 `PICKUP_CATALOG_WEAPON`
+ `CatalogWeapon` + 카탈로그 정의)으로 통일한다. 전용 프리팹 방식이 남으면 스폰 바인더에
타입 분기가 계속 쌓인다. 앞으로 추가되는 아이템도 이 양식을 따른다.

**사용자 결정 3건 (2026-09-18).**
1. 카탈로그와 프리팹 수치가 어긋나면 **현재 손맛을 보존**한다 — 프리팹의 현재 동작을
   카탈로그로 복사하고, 밸런스 조정은 별도 작업으로 분리한다.
2. 로켓런처의 `RocketProjectile`(Pool·전용 트레일·핵 연출)은 `WeaponDefinition`에
   **전용 투사체 프리팹 필드를 추가**해 데이터로 지정하는 방식으로 보존한다.
3. **권총부터 파일럿**으로 옮겨 양식을 확정한 뒤 나머지에 같은 절차를 적용한다.

**바꾼 파일.**
- `Features/Combat/Config/WeaponDefinition.cs` — `[Header("사격 감각")]` 블록에 7개 필드 추가.
- `Features/Combat/Runtime/CatalogWeapon.cs` — `ApplySpread` / `ApplyFireFeedback` 신규,
  `SpawnTracer`가 정의값 사용, `Hitscan`을 RaycastAll + 자기 제외 필터 + `Painting.KnockLoose`로 보강.
- `Features/Combat/Config/WeaponCatalog.asset` — 권총 항목: `NetworkDefinitionId` 605,
  사거리 120, 탄창 8, 재장전 1.5, 산탄 0.8, 반동 0.35, 흔들림 0.09, 발사음 0.35/2.9, 탄도 0.055/0.07.
- `Features/Combat/Runtime/CombatSliceBootstrap.cs` — 권총 배치를 `SpawnCatalogPickupIfMissing`로
  교체, 죽은 권총 분기 제거, `SpawnWeaponPickups`의 전용 프리팹 조건에 `NetworkDefinitionId == NONE` 추가.
- `Features/Combat/Runtime/HostAuthorityWeaponSpawnBinder.cs` — `HitscanGun` 타입 분기 제거.

**확인한 사실.**
- `LegacyPickupId`가 아이템 번호와 전용 프리팹 지시를 겸한다. 권총은 605를 **유지해야**
  `ItemPrefabId`가 605를 돌려주고 `CharacterModeSelector`의 Gun 모드가 걸린다.
- `HitscanGun`을 참조하는 씬은 없다(프리팹 2개 안에만 존재). 따라서 씬에 미리 놓인
  전용 권총과 중복될 위험은 없다.
- 이관 전 권총의 실제 동작: 쿨 0.3·기절 2초·게이지 15(카탈로그) / 사거리 120·넉백 1.8·
  탄창 8·재장전 1.5·산탄 0.8·반동 0.35·흔들림 0.09·탄도 0.055/0.07(프리팹, 탄창·재장전은
  프리팹에 직렬화되어 있지 않아 클래스 기본값).

**검증 — 아무것도 돌리지 못했습니다.**
이 체크아웃에는 `Library/`가 없어(Unity로 한 번도 열지 않은 상태) `.csproj`가 생성되지
않았고, C# **컴파일조차 실행하지 못했습니다.** EditMode·Play Mode·2인 멀티 왕복 전부
미실행입니다. 다음 사람은 Unity를 열어 아래를 확인해야 합니다.

1. 컴파일 오류 0 (`WeaponDefinition` 신규 필드가 에셋에 정상 역직렬화되는지 포함).
2. 인게임에서 권총 픽업이 **한 개만** 생성되고 손에 들리는지, Gun 장착 애니메이션이 걸리는지.
3. 사격 감각 비교 — 산탄·반동·화면 흔들림·발사음·탄도 굵기가 이관 전과 같은지.
4. 집에 걸린 그림을 쏴서 떨어지는지(`Painting.KnockLoose` 경로).
5. 2인 접속에서 상대 화면에 권총 픽업과 발사 연출이 보이는지(정의 번호 605로 2400/2708 왕복).

**사용자 보고로 고친 것 (같은 날).** 이관 직후 **권총 착탄 이펙트가 나오지 않았습니다.**
원인은 카탈로그 권총 항목이 Epic Toon FX(`Bullet`) 프리팹을 guid로 참조하는데 **그 팩이
`.gitignore` 대상이라 저장소에 없어** 참조가 끊긴 것입니다. `CatalogWeaponFx.Play`는 프리팹이
null이면 조용히 넘어가므로 오류 없이 이펙트만 사라집니다(머즐도 함께 사라진 상태였습니다).

- `WeaponDefinition`에 `PooledMuzzleEffectId` `PooledMuzzleEffectSeconds`
  `PooledImpactEffectId` `PooledImpactEffectSeconds` 추가. **풀 번호가 있으면 팩 참조보다
  우선합니다** — 팩을 가진 사람과 아닌 사람이 다른 화면을 보지 않게 하기 위해서입니다.
- `CatalogWeapon`에 `PlayMuzzleEffect`/`PlayImpactEffect`/`LookAlong` 추가. 로컬 발사·근접
  명중·**2708 확정 연출**까지 이펙트 재생 네 자리를 전부 이 둘로 모았습니다. 확정 연출까지
  바꾼 것은 원격 플레이어 화면에서도 같은 증상이 나기 때문입니다.
- 카탈로그 권총: `PooledMuzzleEffectId` 305(`FX_HOVL_MUZZLE`, 0.5초),
  `PooledImpactEffectId` 306(`FX_HOVL_HIT`, 1.0초) — 이관 전 `HitscanGun`이 쓰던 값 그대로.
  두 풀은 `CombatSliceBootstrap.RegisterPools`가 계속 등록하고 있어 그대로 쓸 수 있었습니다.
- 주의: `PooledParticleEffect.Spawn`의 5번째 인자는 scale이 아니라 **lifetime**입니다.
  `HitscanGun`의 0.5f·1.0f는 크기가 아니라 지속 시간이었습니다.

⚠️ 남은 같은 계열 위험: `CatalogWeaponProjectile`의 폭발 이펙트는 아직 팩 참조
(`_weapon.ImpactEffect`)만 씁니다. 섬광탄·연막탄은 그 값이 비어 있어 지금은 무해하지만,
**로켓런처를 옮길 때 같은 증상이 재발합니다** — 그때 풀 경로를 함께 태워야 합니다.

**사용자 보고 2 — 들었을 때 총 방향이 이상함 (같은 날).** 이펙트 복구 뒤 권총이 옆으로
누워 들렸습니다. **다른 사람 화면에서는 정상**이라는 제보가 결정적이었습니다 — 원격 표시는
`CatalogWeapon.PickUp`/`LateUpdate`를 타지 않으므로, 로컬 장착 자세만 어긋난 것입니다.

- 원인: `PickUp`이 루트를 `Euler(90,0,0)`으로 눕힙니다. 이는 모델이 없을 때 쓰는 **임시
  원기둥**(긴 축 Y)을 앞으로 겨누게 하는 보정인데, `Model`이 있으면 그 형상은 숨겨지므로
  겨눌 대상이 없고 모델만 눕습니다. 이관 전 `HitscanGun`은 `localRotation = identity`였습니다.
- 수정: 조건을 `UsesPlaceholderShape`(`_modelInstance == null`)로 바꿔 모델이 있으면 루트를
  단위 회전으로 둡니다. 함정은 `BuildDisc`로 모델을 올리므로 자동 포함되어 기존 `IsTrap`
  예외를 대신합니다.
- 기준이 바뀌므로 옛 기준으로 적힌 모델 자세를 환산했습니다(`Rx(90)`: `(x,y,z)→(x,-z,y)`).
  스턴건 `(0,0,-0.1)/(270,0,0)` → `(0,0.1,0)/(0,0,0)`,
  섬광탄·연막탄 `(0,0.05,0.1)/(0,0,0)` → `(0,-0.1,0.05)/(90,0,0)`.
  권총은 `HitscanGun`이 쓰던 `(0,0.1,0.08)/(0,15,0)` 그대로입니다.

⚠️ **환산은 계산으로만 했고 눈으로 못 봤습니다.** 스턴건·섬광탄·연막탄을 들어 이전과
같은 외형인지 확인해야 합니다. 어긋나면 그 세 항목의 `ModelLocalPosition`/`ModelLocalEuler`만
인스펙터에서 맞추면 되고, 코드는 건드릴 필요가 없습니다.

**사용자 보고 3 — 총이 손에서 0.1m 앞으로 뜸 (같은 날, 예고했던 항목).**
`LateUpdate`가 원거리 무기 루트에 `(0,0,0.1)`을 주는데 `HitscanGun`은 루트가
`Vector3.zero`였던 차이입니다. 공용 오프셋은 스턴건·섬광탄·연막탄이 이미 맞춰져 있어
건드리지 않고, **권총 `ModelLocalPosition.z`만 `0.08` → `-0.02`** 로 내려 최종 위치를
이관 전과 같게 했습니다(루트 0.1 + 모델 -0.02 = 0.08).

**검증 상태 갱신 (사용자 Play Mode 확인).** 이관 작업의 대부분이 실제로 확인됐습니다.

| 항목 | 상태 |
|---|---|
| 착탄·총구 이펙트 | ✅ 정상 |
| 권총 장착 자세 | ✅ 정상 |
| 스턴건·섬광탄·연막탄 외형 | ✅ 이상 없음 (모델 자세 환산이 맞았음) |
| 손에서 뜨는 위치 | 수정함, **재확인 전** |
| C# 컴파일 로그 · EditMode | ❌ 미확인 |
| 2인 멀티 왕복 | ⚠️ "다른 사람 화면은 정상"으로 일부만 확인 |

**되돌리는 법.** `HitscanGun`과 `PF_PickupPistol`은 지우지 않았습니다.
`CombatSliceBootstrap`의 권총 배치 한 줄을 `SpawnTestPickupIfMissing(… PICKUP_PISTOL …)`로
되돌리고, 바인더에 `HitscanGun` 분기를 복원하고, 카탈로그의 `NetworkDefinitionId`를 0으로
되돌리면 이전 상태입니다.

**다음.** 방망이(`PickupStunWeapon` — Club 분기만 이관, 테이저는 보류 상태 유지) →
로켓런처(전용 투사체 필드 추가 후 이관). 셋이 끝나면 `CollectNetworkWeapons`는
`CatalogWeapon` 순회 하나만 남고, `IHostAttackWeapon.HostNetworkDefinitionId`의
"스폰 바인더가 이 값으로 무기를 모은다"는 주석이 비로소 사실이 됩니다(현재는 소비처 0건).

## 2026-09-18 — 상호작용 키 안내 목록·그림 대상 강조

- `UI_InteractionPrompt`는 `SetHints(source, hints)`로 호출 주체별 활성 키 목록을 원자적으로
  교체한다. UI는 E/F/Q/R/1/2 카탈로그 순서로 활성 항목만 우측에 렌더링하고, 같은 키는
  높은 priority 설명을 선택한다. `ClearHints(source)`는 해당 주체의 요청만 제거한다.
- `PlayerInteractor`는 기존 `·` 연결 문자열을 구조화된 항목으로 바꿨다. 낮 `PaintingEasel`의
  시작·종료 F 안내도 밤 보강과 같은 우측 목록을 사용한다. 월드 마커와 카메라 투영 코드는
  `UI_InteractionPrompt`에서 제거해 인게임 공간 안에 별도 UI를 배치하지 않는다.
- 기본 목록은 대기방·인게임 모두 WASD 이동, Shift 달리기, Space 점프, ESC 메뉴를 표시한다.
  대기방에는 T 채팅과 Tab 플레이어 목록도 추가되며, 채팅 입력 중에는 ESC 채팅 나가기만,
  목록에서는 Tab/ESC 닫기, 메뉴에서는 ESC 메뉴 닫기로 상태에 맞게 원자 교체한다. 인게임은
  그림 편집·평가 UI·컷신 동안 사용할 수 없는 기본 이동 묶음을 숨긴다.
- 외곽선은 `InteractionOutlineHighlight.cs`가 원본 sharedMaterials를
  저장하고 런타임 외곽선 머티리얼을 추가한다. 대상 변경·비활성화·파괴 시 원래 배열로 복구한다.
  셰이더는 `Shared/Resources/Shaders/InteractionOutline.shader`에서 로드한다.
- 외곽선 폭은 0.05, HDR 흰색 강도는 2.2다. `PlayerInteractor.ResolveHighlightTarget`이 낮
  `PaintingEasel`, 밤 `PaintingTouchUp`, 아침 `ReviewStand.InteractionHighlightTarget`을 같은
  강조 경로로 연결한다. ReviewStand는 렌더러 없는 트리거 앵커 대신 실제 평가 그림을 반환한다.
  `IDrawInteractable.IsEditing`이 true가 되는 실제 편집 UI 진입 뒤에는 강조 대상을 null로 바꿔
  원본 머티리얼을 복구한다. 온라인 편집 허가를 기다리는 `_opening` 동안은 강조를 유지한다.
- `ReadyPad`와 `SkinChangePad`도 자기 인스턴스를 source로 사용하므로 두 영역의 숨김 요청이
  서로 간섭하지 않는다. 신규 `InteractionPromptUITests`는 활성 행, 소스별 해제, 우선순위와
  이젤 F 및 WASD/ESC 기본 안내의 우측 목록 표시를 검사한다.
- 검증: Runtime 빌드 오류 0(기존 Combat 경고 2개), 신규 테스트를 포함한 Editor 빌드 오류 0
  (기존 경고 15개), 이번 변경 파일 대상 `git diff --check` 통과. Unity가 열린 상태여서 Editor 테스트 실행,
  Play Mode 배치 및 실제 URP 외곽선 외관은 확인하지 않았다.

## 2026-09-18 — 평가 입력 UI 적용

- develop e3e6fa19와 HEAD 15b81b02 평가 경로 동일 확인. 사용자 승인: 한 점 선택, 제출 후 닫기, 60자 유지.
- UI_MorningReview.cs/기존 prefab을 함께 전달한다. 새 CommentCountLabel/_presentationFont 바인딩 포함.
  생성/검증: MorningReviewArtBuilder.cs, MorningReviewPreviewRenderer.cs. PrefabCatalog/GUID 유지, 씬 수정 없음.
- 기존 테스트의 Collider 없는 Painting 생성을 보정. 추가 검증: 복원/취소/빈 상태/60자 실제 문자 입력/종횡비/패딩/겹침.
- Unity 15렌더, HTML49검사, EditMode32/32 통과. 격리 Play Mode 실제 Raycaster 트랙 클릭8점, 80자→60자,
  등록 닫힘/입력 차단 해제, QA 재오픈 복원, 가상 Keyboard ESC 닫힘 확인.
- 사용자 레이아웃 지적에 두 내부 패널 높이 통일, 버튼/안내 내부 배치, 안전 여백·컨트롤 겹침 검사 추가.
- 실서버/전체 게임 E2E/OS IME/Player 빌드는 미검증. 전달은 Docs/UI/WOODLAND_UI_INTEGRATION.md 최신 절.
- StartScene/Play Off/dirty=false 복원. 기존 폰트/캐릭터/무기/아트 메타 변경 보존. 전달 상태는 위 별도 브랜치 절 기준.
- 공용 HeritageCare SDF NativeFormatImporter 일관성 오류 기록/대상 재임포트 후 재발. 캐시 삭제/재생성하지 않음.
  컴파일/렌더/테스트 통과와 별개인 남은 환경 이슈로 전달한다. 상세는 적용 가이드에 기록.

## 2026-09-18 — 목재 대기실 시안 제거

- 결정: 대기실은 develop 구현이 기준(사용자 결정, 다른 작업자 담당). Woodland 에셋 범위에서 제외한다.
- 확인: develop 7615be57 병합 상태의 UI_WaitingRoom·UI_RoomVoice·UI_RoomChat·UI_WaitingRoomPlayerRow, WaitingRoomScene,
  Resources/Art/UI/Extra, 대기실 Visual 프리팹 4종의 참조처(씬·프리팹·코드 0곳), FrontendUiArtBuilder·UiArtPreviewRenderer, README·통합 가이드.
- 삭제: `Assets/Game/UI/WaitingRoom/Prefabs/Visuals/` 프리팹 4개와 meta, 폴더 meta,
  `Art/UI/Prototypes/InGameHUD/unity-v9-waiting{,-collapsed}-{1280,1920,2560}.png` 6개.
  develop의 UI_WaitingRoom·UI_RoomChat·UI_WaitingRoomPlayerRow 프리팹은 유지. 작업 시작 시 Unity가 꺼져 있어
  AssetDatabase 대신 git rm으로 prefab과 meta를 함께 지웠다. 참조 0곳을 먼저 확인했다.
- 코드: FrontendUiArtBuilder에서 Roster/RoomCode/Voice/Chat 생성, ActionVisual, Names 제거. Paths는 Ending/Session/Finish 3개.
  UiArtPreviewRenderer의 Paths 인덱스를 [0]=Ending, [1]=Session, [2]=Finish로 보정하고 waiting 모드를 제거했다.
- 문서: InGame/README.md와 WOODLAND_UI_INTEGRATION.md의 대기실 표·연결 절차·체크리스트를 제거하고 범위 제외에 대기실을 추가했다.
- 검증: Assembly-CSharp-Editor.csproj dotnet 빌드 오류 0(수정 파일 경고는 기존 CS0649 1건). Unity refresh 후
  Editor 어셈블리 재컴파일, Console 에러·경고 0, 에셋 DB의 WaitingRoom 프리팹은 develop 3개만 남음.
  삭제 에셋 GUID 잔존 참조 0, 고아 meta 0. 미실행: Build Develop UI Extensions, Render All Develop UI Previews(9개 예상), Play Mode.
- 남은 것: `unity-v9-verification.json`은 대기실 포함 15개 과거 실행 기록이며 재렌더 시 덮어쓴다.
  Woodland 아이콘(key/users/mic 등)은 공유 텍스처라 유지했다.

## 2026-09-17 — 최종 적용 범위 / 전달

- 방 목록·코드 입장·오류 UI는 수정/이식 금지. 기존 완료 구현 보존, 신규 RoomJoinVisual/관련 6개 PNG 제거.
- 최종 10개 프리팹 / 42개 PNG / 범위 내 15개 Unity 렌더 재검증 통과. HTML 189개 검사 결과 유지.
- 다른 작업자는 feat/ingame-ui-assets의 에셋 커밋까지 받은 뒤 WOODLAND_UI_INTEGRATION.md를 따른다.
  이전 890e9335 병합 커밋만으로는 에셋이 전달되지 않는다. 기존 무관한 dirty 변경은 커밋 대상에서 제외한다.
- 제거본 복구 위치: C:/Users/SSAFY/.codex/visualizations/2026/09/14/01a09fe3-21e3-7860-a601-a137710c575e/excluded-roomjoin-20260917.
- 아래 11개/21개 및 미커밋 문구는 정정 전 이력이다. 최신 범위는 이 항목과 적용 가이드를 따른다.

## 2026-09-17 — develop 통합 후 시각 에셋 인계

- 다른 작업자 적용 가이드: `Docs/UI/WOODLAND_UI_INTEGRATION.md` (전달 파일·화면별 연결·검증 순서).
  신규 에셋은 로컬 미커밋/미푸시이며 병합 커밋만으로 다른 PC에 전달되지 않는다.
- 브랜치 `feat/ingame-ui-assets`, HEAD 병합 `890e9335`, 포함된 develop `bfd56c7b`.
  충돌은 개발 문서만 양쪽 보존으로 해결했다. 기존 dirty 자산/공용 TMP 변경은 보존했다.
- 복구 백업: `C:/Users/SSAFY/.codex/visualizations/2026/09/14/01a09fe3-21e3-7860-a601-a137710c575e/pre-develop-bfd56c7b-20260917`.
  215개 파일과 SHA256 manifest.csv. 문서 한정 stash `c9f823a89ae7fb6bdd82337d9155f10bf07f2034`도 복구용으로 유지.
  이미 apply/충돌 해결했으므로 무심코 다시 적용하지 않는다.
- 사용자 승인으로 TMP 캐시 보류 해소. PNG 42 / 시각 프리팹 11 / Unity 렌더 21 / HTML 검사 189 통과.
  기준 문서 `Assets/Game/UI/InGame/README.md`, 비교 화면 `Art/UI/Prototypes/InGameHUD/unity-assets-gallery.html`.
- 코드 입장과 목록은 별개. 현 소스 JoinErrorToastDuration은 **1.5초**다. 아래의 2초 기록은 이전 이력이다.
  Tab 목록·독립 음성/채팅·방 코드·방장 강퇴·월드 패드·종료 두 경로를 시각 프리팹에 반영했다.
- 실제 OnGUI 교체와 네트워크 바인딩은 아직 하지 않았다. 다음 이식은 기존 enum 바인딩/리스너 해제 규칙대로,
  CanvasPainter/카메라/PadBase/EndingEntryPoint 동작을 변경하지 않고 Visuals를 중첩하는 방식으로 진행한다.
  프리팹 Build 도구는 생성본을 덮어쓰므로 수동 수정본은 Variant로 분리한다.


## 2026-09-17 — WaitingRoom 플레이어 목록 메모장 UI 적용

- `UI_WaitingRoom`은 펼친 `ContentRoot`의 기존 단색 `Image`를 투명화하고 런타임 `RawImage`로
  `Extra/player-list.png`를 표시한다. 패널은 원본 비율에 맞춘 520×635이며 메모장 장식 아래의
  필기 영역에 콘텐츠가 들어가도록 좌우 52, 상단 132, 하단 42 여백을 둔다.
- 접힌 `ToggleButton`은 560×103의 `player-list-collapsed.png`를 사용한다. 펼친 동안 접힘 바를
  숨기고 메모장이 같은 상단 위치를 차지하며, Tab으로 닫으면 접힘 바가 다시 표시된다.
- `UI_WaitingRoomPlayerRow`는 배경을 투명하게 하고 20pt 잉크색 텍스트를 사용한다. 역할 82,
  스킨 88, 강퇴 58 너비로 줄였으며 강퇴 버튼의 텍스트를 숨기고 `kick.png`를 표시한다.
- `RoomDetailsLabel`은 중앙 정렬하고 `방 ID·인원\n라운드·공개·상태`의 두 줄 문자열을 사용한다.
  `LayoutElement.preferredHeight`는 40에서 64로 늘렸다.
- 전환 효과는 `UI_WaitingRoom` 내부 코루틴과 런타임 `CanvasGroup` 두 개로만 구성했다. 현재
  패널을 0.14초/72px 위쪽으로 슬라이드·페이드 아웃한 뒤 대상 패널을 같은 위치에서 원위치로
  슬라이드·페이드 인한다. 연속 Tab 입력은 기존 코루틴을 중단하고 최신 목표 상태로 전환하며,
  최초 `Awake`에서는 즉시 접힌 상태를 적용한다.
- 가독성 보정: Collapsed 문구는 27pt Bold로 키우고 Y를 10px 내렸다. 메모장 내부의 Details는
  26pt, Status와 플레이어 행은 25pt, `PlayersHeaderLabel`은 27pt로 올리고 모두 Bold를 적용했다.
  행의 상태 표시 요소인 `RoleLabel`은 너비만 82에서 110으로 늘리고 기존 녹색/황갈색 상태색을
  복구했다. 요청한 `#EE3400`은 정보창 하단의 강퇴 결과용 `StatusLabel`에 적용하며
  `ShowStatus` 호출 후에도 같은 색을 유지한다.
- `kick.png`는 버튼 자식 `RawImage`에 `AspectRatioFitter.FitInParent`와 110:90 비율을 적용했다.
  버튼 클릭 영역과 가로 레이아웃 크기가 달라져도 이미지는 찌그러지지 않고 내부에 맞춰진다.
- 메모장 `RawImage`에만 Inspector 기준 Left `-26`, Right `-15`를 적용했다. 코드상 값은
  `offsetMin.x = -26`, `offsetMax.x = 15`이며 ContentRoot와 내부 행의 폭은 바꾸지 않는다.
- 새 PNG 3개의 `.meta`를 기존 Extra Texture 설정과 동일하게 추가했다. PNG는 현재 Git attribute
  조회에서 LFS filter가 지정되지 않은 상태다.
- 검증: Runtime/Editor C# 빌드 오류 0, 기존 경고 2/16개, `git diff --check` 통과.
  Unity Editor가 열려 있어 Play Mode 외관 검증은 실행하지 않았다.

## 2026-09-17 — WaitingRoom 방 코드 Wood Style 적용

- 변경: `UI_WaitingRoom.CreateRoomCodeLabel`이 만들던 우측 상단 남청색 `Image`를 전용
  `Resources/Art/UI/Extra/room-code.png` 기반 `RawImage` 명패로 교체했다.
- 레이아웃: 원본 2172×724의 약 3:1 비율과 걸이대 전체를 보존하는 420×140 명패 안에서
  22pt `방 코드` 캡션을 `(84, -80)`에 10.6도 기울여 배치하고, 45pt Bold 코드 숫자를
  `(137, -85)`에서 하단 종이 중앙에 표시한다. 패널은 우측 상단에서 22×15만큼 안쪽에 둔다.
  숫자에는 4pt 글자 간격과 말줄임 안전 처리를 적용하며 이미지 자체 그림자를 사용한다.
- 유지: `RoomCodes.IsValid` 판정, 6자리 `ToDisplayString`, 유효 코드가 없을 때 패널을 숨기는
  동작은 변경하지 않았다. 입력·음성·ESC 메뉴 경로에는 영향이 없다.
- 검증: Runtime/Editor C# 빌드 오류 0, 기존 경고 2/16개. `git diff --check` 통과.
  Unity Editor가 열려 있어 Play Mode의 실제 해상도별 외관은 확인하지 않았다.

## 2026-09-17 — WaitingRoom 음성 참가자 오버레이 개편

- 변경: `UI_RoomVoice`를 이동식 `UIDraggable` 창에서 `UIFixed` HUD로 바꾸고
  `WaitingRoomEntryPoint`가 `FixedRoot`에 생성하도록 했다. 화면 왼쪽 중앙에 고정되며 다른
  플레이 창처럼 포커스·드래그를 차지하지 않는다.
- 표시: `UI_RoomVoiceAccountRow`는 방장/준비 문구를 제거하고 목재 명패, 닉네임 이니셜,
  닉네임, 조립식 마이크 아이콘을 표시한다. 평상시 52% 알파, 음소거 70%, 발화 중 100%로
  전환하고 발화 중에는 연두색 강조선·아이콘·마이크를 사용한다.
- 상태: 원격 참가자는 기존 `VoiceParticipantSnapshot.IsSpeaking/IsMuted`를 사용한다. 로컬
  참가자는 `VoiceChatSnapshot.IsInputMuted`를 추가 합성해 V 단축키와 버튼 음소거가 즉시
  금지선으로 보인다. 음성 참가자 정보가 아직 없으면 연결 안 됨 상태로 흐리게 표시한다.
- 아트: 새 이미지 없이 `Resources/Art/UI/Export/DayTheme/button_wood_blank` 텍스처를
  `RawImage`에서 잘라 재사용했다. 기존 Vivox 서비스·이벤트·V 단축키 동작은 변경하지 않았다.
- 검증: `dotnet build Assembly-CSharp.csproj --no-restore` 오류 0, 기존 Combat 경고 2개.
  `git diff --check` 통과. Unity Editor가 열려 있어 Play Mode의 실제 배치·발화·음소거 외관은
  확인하지 않았다.

## 2026-09-17 — WaitingRoom ESC 공통 메뉴 적용

- 확인: `WaitingRoomEntryPoint`, `DevWaitingRoomStage`, `InGameEntryPoint`,
  `InGameMenuController`, `GameInstance`의 ESC 처리, 대기방 UI·씬과 관련 테스트·문서를 확인했다.
- 변경: 인게임 메뉴 설치를 `InGameMenuController.Install`로 공통화하고 WaitingRoom에서도
  같은 설치 프리팹을 생성한다. 메뉴가 열린 동안 대기방 단축키와 `LateUpdate` 커서 잠금을
  중단하며, 플레이어 목록의 선행 ESC 처리와 채팅 입력 포커스 해제는 유지한다.
- 입력 차단 보정: 채팅이 `PlayerInputReader.enabled`를 직접 끄던 경로를 제거하고
  `PlayerActionGate.IsChatBlocking`을 메뉴·다른 UI 차단과 합성했다. 메뉴 차단을 채팅 포커스보다
  먼저 검사하며, 메뉴가 열리면 남아 있는 채팅 포커스도 즉시 해제한다. 메뉴 닫기 다음 프레임의
  지연 해제 코루틴은 메뉴가 다시 활성화되면 취소하고 현재 `_active` 상태를 재검사한다.
- 채팅 상태 전이: `UI_RoomChat`만 채팅 세션과 `IsChatBlocking`을 소유한다. T로 시작하며 Enter는
  유효한 메시지를 전송한 뒤 종료하고 빈 메시지도 그대로 종료한다. ESC는 전송 없이 같은 종료
  함수를 호출한다. 활성화·해제 코루틴을 추적해 반대 전이가 오면 취소하고, TMP 및 EventSystem
  선택을 즉시와 다음 프레임에 정리한다. 대기방은 TMP 포커스 값으로 차단을 다시 켜지 않는다.
- 제거: WaitingRoom의 RoomLeavePad 직렬화 배치값, Stage 구성·생성 경로, 런타임 컴포넌트와
  bootstrap, 전용 테스트·meta 및 로그 태그를 제거했다. 숨겨진 기존 Actions UI는 ESC 메뉴가
  방 나가기를 담당한다는 용도로만 남아 있고 퇴장 이벤트 경로는 제거했다.
- 검증: 입력 차단 보정 후 Runtime C# 빌드 오류 0(기존 Combat 경고 2개), Editor C# 빌드
  오류 0(기존 경고 14개), `git diff --check`와 제거 대상 참조 검색 통과. 열린 Unity Editor 때문에 별도
  batch Play Mode 및 실제 ESC 메뉴 클릭 검증은 실행하지 않았다.

## 2026-09-17 — 왼쪽 그리기 팔레트 이미지 적용

- 확인: DrawingHud/CanvasPainter 및 meta, DrawingConfig.asset, v8-art의 palette.svg·palette@2x.png·meta·unity-sprites.json, 사용자 예시 이미지, UI 개발 규칙과 현재 상태. DayNightV5 로컬 문서는 없음. Unity 제어 도구가 없어 활성 씬·Console 확인은 수행하지 못함.
- 변경: DrawingHud의 세로 색상 목록을 기존 v8-art 나무 배경 위의 원형 색상 8개로 교체. 숫자 배지·선택 테두리·체크·호버 표시 추가. DrawingConfig 색상 값과 1~8 단축키는 유지.
- CanvasPainter.HandlePaintInput에서 팔레트 영역으로 진입하면 스트로크를 닫아 UI 클릭이 캔버스에 그려지지 않게 함. 같은 영역에서는 붓 커서를 숨김.
- 실제 검증: Runtime C# 빌드 오류 0, 기존 Combat 경고 2개. git diff --check 통과. Unity Play Mode의 외관·클릭·숫자 키 전환 검증은 미실행.
- 씬·프리팹·이미지·meta는 수정하지 않음. 기존 CanvasPainter가 DrawingHud를 자동으로 추가하므로 별도 Inspector 연결 없이 적용됨.
## 2026-09-17 — 대기실 복귀 후 재경기 상태 초기화

- 실제 로컬 서버 재경기에서 새 씬이 이전 Finished 스냅샷을 재생해 엔딩으로 되돌아가는 문제를 발견했다.
- Room.GameStarted에서 GameLoop 상태를 먼저 비우고, 종료 시 참가자 준비 표시도 서버와 같이 초기화했다.
- 클라이언트 회귀 테스트 14개, 서버 도메인 테스트 9개 그룹 통과. 실제 재생 결과와 범위는 [REMATCH_VERIFICATION.md](REMATCH_VERIFICATION.md)에 기록한다.

## 2026-09-17 — 엔딩 미리보기 Play 검증 완료

- 황금 의자/데스매치 의자 미리보기에서 4명 배치, 승자 식별, 의자 분기, 평점 9.4 표시와 카메라 이동을 확인했다. 최종 실행 콘솔 오류 0.
- Quick Playtest 자동 접속은 미리보기 동안만 끄고 종료 시 기존 설정으로 복원한다. 복원도 확인했다.
- 병행 반영된 캐릭터 카탈로그 연결은 유지했다. 신규 캐릭터 체형 보정과 온라인 전체 경기 검증은 이 시점에 미실행이었다.


## 2026-09-17 — 페이즈 전환 컷신과 극적인 하루

- **노을을 페이즈 안에서 사이로 옮겼다.** 밤 페이즈가 17시에 시작하는데 일몰이 19.2시,
  밤하늘 사진 교체가 19.9시라 **규칙상 밤인데 화면은 30초쯤 저녁**이었다("밤이 밝다"의
  정체). 이제 페이즈는 머무는 구간만 맡는다 — 낮 09~16시, 밤 21~26시, 아침(평가)
  06~07.5시. 그 사이(16→21, 26→30, 7.5→9)는 전환 컷신이 3.5초에 지나간다.
- `SkyPalette` 에 **자정(23.5시) 열쇠**를 추가했다. 밤 열쇠(19.8) 다음이 새벽(5.2)뿐이면
  그 사이가 통째로 보간되어 **밤이 갈수록 밝아진다.** 자정을 가장 어둡게 눌러(달빛 ×0.45,
  노출 ×0.62, 앰비언트 ×0.55) 밤 페이즈 한가운데가 바닥이 되게 했다. 보강·사보타주를
  하는 플레이 구간이라 형태는 보이는 선에서 멈췄다 — 더 어둡게/밝게는 그 배율만 만진다.
- `PhaseTransitionCutscene`(신규, `Features/Environment/Runtime/`)이 전환을 보여 준다.
  깊이가 더 높은 카메라를 따로 띄우고(플레이어 카메라를 뺏지 않는다 —
  `EvaluationCutscene` 과 같은 방식), 레터박스와 자막("해가 집니다" 등)을 얹고,
  `DayNightController.SweepTo` 로 하늘이 그 시간대를 **실제로 걸어가게** 한다.
- **하늘 스윕은 컷신이 끝나도 바로 놓지 않는다.** 온라인 전환에서는 컷신이 끝난 뒤에야
  서버에 준비를 알리고 다음 페이즈는 더 뒤에 시작하므로, 놓아 버리면 그 틈에 하늘이
  낮의 끝(16시)으로 되감긴다. `SweepTo(…, releaseOnPhase)` 가 페이즈가 바뀌는 것을 보고
  놓는다(6초 상한).
- **준비 신호는 컷신보다 먼저(2.6초) 보낸다.** 서버의 전환 대기 상한 5초는 *전환 시작*
  부터 도는데(`GameLoopService.cpp ScheduleTransitionTimeout`), 컷신 끝(3.5초)까지
  미루면 2906 전파·준비 왕복·페이즈 경계의 무거운 작업에 쓸 여유가 1.5초뿐이다. 화면은
  3.5초를 다 쓰되 준비만 앞당겨 여유를 2.4초로 벌렸다.
- 조작은 `PlayerActionGate.IsCutscenePlaying` 으로 막는다(이동·시선·행동). **메뉴
  플래그를 재활용하지 않았다** — 컷신 중 ESC 로 메뉴를 열었다 닫으면 메뉴 쪽이 그것을
  꺼서 잠금이 풀린다. `PhaseController.OnGUI` 도 컷신 동안 그리지 않는다. IMGUI 는
  카메라보다 뒤에 그려져 레터박스를 뚫고 올라온다(실제로 그렇게 나왔다).
- 붙인 자리: 온라인 `InGamePhaseCoordinator.CompleteTransitionAsync`, 오프라인
  `PhaseController.AdvancePhase`. `Dawn→EvaluationResult` 처럼 `GamePhase` 가 그대로인
  전환에서는 열지 않는다 — 하늘이 아무 데도 안 가는 3.5초를 기다리게 된다.
- 검증: EditMode `SkyClockTests` 7개 신규 + 기존과 함께 19/19 통과. 전체 602개 중 11개가
  실패하지만 **내 변경을 stash 하고 돌려도 같은 11개**라 기존 실패다(엔딩 프리팹, 애니
  경로, MorningReviewUI, 패드 4종). `InGameSandbox` 에서 오프라인 전환을 실제로 실행해
  레터박스·자막·HUD 숨김·조작 잠금·하늘 스윕(16→21시)·종료 후 해제를 스크린샷으로
  확인했다. **온라인(서버 전환)에서는 아직 못 돌려 봤다** — 2906 경로와 3.5초 대기가
  실제 매치에서 어떻게 보이는지는 확인 전.
- 컷신 카메라 각도는 -6도다. -18도로 두었더니 지평선이 화면 밖으로 밀려나고 하늘 사진의
  어두운 밑면이 화면 절반을 채웠다.

### 멀미 — 카메라를 돌리지 않는다 (사용자 피드백 반영)

- 첫 판은 카메라를 해가 지는 쪽으로 **천천히 돌렸다가 끝에서 되돌렸는데 멀미가 났다.**
  돌아오는 구간이 가는 구간보다 짧아(70% 가고 30% 만에 복귀) 마지막에 휙 채는 것이
  특히 나빴다.
- 지금은 **검은 화면 뒤에서 컷**한다. 0.3초 동안 어두워지고, 그 뒤에서 시점을 한 번 바꾸고,
  0.4초에 걸쳐 밝아진다. 보이는 동안 카메라는 **완전히 정지**(회전·이동 0)하고, 끝에서
  다시 어두워진 뒤 원래 각도로 돌려놓고 밝힌다 — 그래야 컷신 카메라가 사라질 때 드러나는
  플레이어 카메라의 그림과 같아 튀지 않는다.
- 레터박스도 스르륵 늘이지 않고 검은 화면 뒤에서 켜고 끈다. 막대가 자라는 것도 시야가
  움직이는 느낌을 준다.
- 검증(Play Mode, InGameSandbox): 고정 구간에서 15초 간격으로 카메라 회전을 두 번 읽어
  `(354.000, 160.038, 0.000)`으로 **소수점 셋째 자리까지 동일**함을 확인했다. 시각을 직접
  찍어 본 타임라인도 의도대로다 — `t=0.15 검은판 0.54 / 카메라 원위치`,
  `t=0.50 카메라 하늘(컷 완료)`, `t=중간 검은판 0`, `t=끝-0.4 검은판 0.40`,
  `t=끝-0.1 카메라 원위치 복귀`.
- 레터박스 높이는 앵커 비율로 잡는다. `Screen.height * 0.12`를 `sizeDelta`에 넣었더니
  `CanvasScaler`가 한 번 더 축소해 12%가 5.6%로 나왔다.

## 2026-09-17 — 서버 최종 평가 점수 2302 수신 연결

- 서버 EvaluationPacket.h, EvaluationBroadcaster.cpp 및 Server/docs/MATCH_RANKING_DEATHMATCH_PROTOCOL.md의 TCP 4바이트 헤더/7바이트 prefix/13바이트 entry 계약에 맞춰 DTO·codec·registry 추가.
- GameLoopClientService가 같은 판의 Status=3 결과만 보관하고 InGamePhaseCoordinator가 PhaseController.ApplyServerFinalScores로 전달. 씬 진입 전 수신·2901 선행 수신을 처리하며 Reset/새 판에서 비운다.
- 서버 누적 float 점수와 Rank를 MatchResult 및 Ending까지 반영. 데스매치 확정 순위를 점수로 재계산하거나 다시 로컬 데스매치를 시작하지 않는다.
- Runtime/Editor dotnet 빌드 및 diff 공백 검사 수행. 바이너리 레이아웃·잘못된 길이·서버 Rank·종료 후 수신/Reset 회귀 테스트 추가. NUnit 실행·Unity Play Mode·실서버 왕복은 미실행.
- 이번 범위는 최종 평가 점수 수신. Status=1/2는 최종 결과로 사용하지 않는다. 서버 Deathmatch 페이즈=4 및 호스트 2303 결과 제출은 미연결이므로 최상위 동점 판의 전체 진행은 후속 작업이 필요하다.
- 루트 PACKET_SPEC.md의 평가 절은 구형 계약이며 새 2302는 위 서버 소유 명세를 기준으로 연결. DayNightV5 로컬 문서는 현재 체크아웃에 없다.


## 2026-09-17 — 서버 최종 점수 패킷 연동 대기 경로

- 최종 점수 패킷 DTO가 정해지면 수신 목록을 `ServerFinalScoreEntry` 목록으로 변환해
  `new ServerFinalScoreSnapshot(gameLoopId, scores)`를 만들고
  `PhaseController.Current.ApplyServerFinalScores(snapshot)`을 호출하면 된다.
- 정상 2901은 서버 스냅샷이 없으면 Ending으로 이동하지 않는다. 최종 패킷은 마지막
  EvaluationResult에서 2901보다 먼저 보낼 예정이므로 정상 운영에서는 대기가 발생하지 않는다.
- 네트워크 최종 순위는 더 이상 `MatchParticipant.TotalScore`를 읽지 않는다. 로컬 누적과
  `BuildRanking`은 오프라인/레거시 경로 보존용이다.
- 서버 패킷에는 `GameLoopId`, `PlayerId`, 최종 누적 `float` 점수가 필요하다. 서버가 표시용
  정수를 확정하는 계약으로 바뀌면 스냅샷 생성 어댑터에서 변환 정책을 명시해야 한다.
- Runtime/Editor 빌드 성공. 실제 패킷 수신과 Unity Play Mode 검증은 패킷 추가 후 필요하다.

## 2026-09-17 — 평가 버튼 중복 패킷 최적화

- 확인: ReviewService, PaintingReview, ReviewMessages, UI_MorningReview.OnSubmitClicked,
  InGameEntryPoint.SubmitReview 및 기존 ReviewSubmissionTests.
- 변경: ReviewService의 마지막 성공 스냅샷 비교, 라운드/Reset 세대 검사 및 현재 입력과
  일치할 때만 전송 상태 표시. PaintingReview의 동일 입력 상태 보존. 누적 목록 규격은 유지.
- ReviewSubmissionTests에 동일 입력 반복·점수/한줄평 변경·전송 중 연타·이전 전송 완료 시
  변경 내용 상태 보존·실패 재시도·라운드/루프/Reset 초기화 테스트 6개 추가.
- 검증: dotnet build Client/Assembly-CSharp-Editor.csproj --no-restore -v quiet 성공,
  오류 0/기존 경고 16개. diff 공백 검사 통과. NUnit 실행/Play Mode/서버 왕복 미실행.
- Unity Editor 제어 도구는 제공되지 않았다. AGENTS의 DayNightV5 로컬 문서도 없어
  해당 계획 문서는 갱신하지 않았다. 기존 사용자/Editor 변경은 보존했다.

## 2026-09-17 — 메인 화면 낮·밤 스킨별 배경음악

- 메인 화면은 아무 곳이나 누르면 낮↔밤 그림이 바뀌는데(`MainPageSkin`) 곡은 하나뿐이라
  밤 화면에 낮 피아노가 흘렀다. 밤 곡을 짝으로 붙였다 — `Locations/Moonlit Forest -
  Main Loop`(126초, 달빛 숲).
- `START_MENU`(100) 는 이름만 `START_MENU_DAY` 로 바꾸고 **번호는 그대로 뒀다.** 밤은
  `START_MENU_NIGHT = 102` 로 받았다 — 101 이 이미 대기방이라 낮을 101 로 밀어 붙여
  쓰려면 번호를 다시 매겨야 하고, 그러면 카탈로그가 물고 있는 곡이 조용히 뒤바뀐다.
- `BgmPlan.TryResolve` 가 `mainPageNight` 를 받는다. **로비까지 밤을 따라간다** — 밤으로
  바꿔 두고 방 목록에 들어갔을 때 곡만 낮으로 돌아오면 같은 화면인데 음악이 뒤바뀐
  것처럼 들린다. 대기방·인게임·엔딩은 스킨과 무관하게 자기 곡을 쓴다(테스트로 고정).
- `BgmDirector` 는 `MainPageSkin.IsNight` 를 관찰한다. **`FindObjectsInactive.Include` 로
  찾는 것이 핵심** — 방 목록·방 만들기로 들어가면 `UI_StartBG` 가 통째로 꺼지고, 기본
  탐색은 꺼진 것을 건너뛰어 그 순간 스킨을 잃고 곡이 낮으로 돌아간다. 찾은 참조는 들고
  있다가 씬이 바뀔 때만 버린다.
- 시작 화면을 지나지 않고 들어온 경우(개발 중 로비에서 바로 Play)를 위해
  `MainPageSkin.PrefersNight` 정적 접근자를 추가했다 — 스킨이 `PlayerPrefs` 에 남겨 둔
  취향을 컴포넌트 없이 읽는다.
- 검증: EditMode `BgmPlanTests` **9/9** 통과(밤 곡 분리, 로비 승계, 게임 안까지 번지지
  않음 포함). Play Mode 로 StartScene 에서 `skin.Toggle()` 을 실제로 불러
  `START_MENU_DAY`(`Casual Menu PIANO LOOP` vol 0.48) → `START_MENU_NIGHT`
  (`Moonlit Forest - Main Loop` vol 0.91) → 다시 낮으로 **양방향 전환을 확인했다.**
  크로스페이드 후 소스는 한 개만 남고, Console 에러·경고 0. 테스트로 바뀐 PlayerPrefs
  취향은 낮(0)으로 되돌려 두었다.
- 바꾼 파일: `Core/IDs/eBgmId.cs`, `App/Runtime/Audio/BgmPlan.cs`,
  `App/Runtime/Audio/BgmDirector.cs`, `UI/StartScene/Runtime/MainPageSkin.cs`,
  `Infrastructure/Audio/Resources/AudioCatalog.asset`, `Tests/Editor/BgmPlanTests.cs`,
  `Docs/THIRD_PARTY_ASSETS.md`, `Docs/THIRD_PARTY_USED_LIST.md`.
  새 파일: `ThirdPartyUsed/Ultimate Game Music Collection/Locations/Moonlit Forest -
  Main Loop.ogg`.


## 2026-09-17 — 화면·페이즈별 배경음악 6곡

- 비어 있던 `eBgmId` 에 번호 6개를 채우고(화면 100·101, 페이즈 200~202, 특수 300),
  Ultimate Game Music Collection 에서 곡을 골라 `AudioCatalog.asset` 에 이었다.
  시작 화면·로비=`Casual Menu PIANO LOOP`, 대기방=`Playtime LOOP`,
  낮 그리기=`Calm Bright LOOP`, 밤=`Lurking LOOP`, 아침 평가=`Pizz Menu BASIC LOOP`,
  엔딩 컷씬=`Calm Ambient MINIMAL LOOP`.
- **재생 배선은 이미 다 있었다** — `AudioManager.PlayBgm`·`AudioRoot` 의 2소스 크로스페이드·
  `AudioCatalog.BgmEntry` 가 전부 구현돼 있고 부르는 곳만 없었다. 새로 만든 것은
  `App/Runtime/Audio/BgmPlan.cs`(어느 화면에 어떤 곡인지 정하는 순수 함수)와
  `BgmDirector.cs`(씬 전환 구독 + 페이즈 관찰) 둘뿐이다.
- **씬 에셋과 기존 스크립트를 하나도 고치지 않았다.** `BgmDirector` 는
  `RuntimeInitializeOnLoadMethod` 로 스스로 일어나고(`HostAuthorityPlaytestRunner` 와 같은
  이유), 페이즈는 `PhaseController` 를 고쳐 이벤트를 붙이는 대신 **밖에서 매 프레임
  관찰**한다(`DayNightController` 가 하늘을 맞추는 방식). 씬 여섯 개를 저장하지 않아도
  되고, 다른 세션이 편집 중인 `EndingScene`·`PhaseController.cs` 와 겹치지 않는다.
  **`PhaseController.Current` 만 씁니다** — `Instance` 는 없으면 만들면서
  `MatchResult.Clear` 를 불러 엔딩 성적표를 지운다.
- 로비가 시작 화면과 같은 번호(`START_MENU`)인 것은 의도다. 번호가 다르면 방 목록을
  열고 닫을 때마다 곡이 끊고 다시 시작한다. 로딩 화면과 개발용 씬(`NetworkTest`,
  샌드박스)은 `TryResolve` 가 false 를 돌려주어 **음악을 건드리지 않는다**(멈추지도
  않는다 — 멈추면 다음 씬에서 짧은 무음이 생긴다).
- 곡 파일은 `.wav`(합계 50.1MB, LFS 대상 아님)를 그대로 커밋하지 않고 libvorbis
  `-q:a 5` 로 변환해 `Assets/ThirdPartyUsed/Ultimate Game Music Collection/` 에 넣었다
  (합계 5.6MB). 임포트 설정은 6개 모두 Streaming + Vorbis + preload 끔. 카탈로그 Volume
  은 ffmpeg `ebur128` 로 -24 LUFS 에 맞춘 값이다. 근거와 절차는
  `Docs/THIRD_PARTY_ASSETS.md` 의 "사용 중 — Ultimate Game Music Collection" 절.
- 검증: EditMode `BgmPlanTests` 6/6 통과(씬별 매핑, 번호 구간 규약, **모든 번호가
  카탈로그에 연결됐는지**). Play Mode 로 StartScene 을 띄워 `AudioRoot.CurrentBgm ==
  START_MENU`, `Casual Menu PIANO LOOP` 가 `volume 0.48`·`loop` 로 실제 재생되는 것을
  확인했다. Console 에러 0.
  **대기방·인게임 낮/밤/평가·엔딩은 실제로 들어보지 못했다** — 방 입장과 서버 세션이
  필요하다. 그 네 자리는 매핑 테스트와 카탈로그 연결까지만 확인된 상태다.
- 새 파일: `App/Runtime/Audio/BgmPlan.cs`, `App/Runtime/Audio/BgmDirector.cs`,
  `Tests/Editor/BgmPlanTests.cs`, `ThirdPartyUsed/Ultimate Game Music Collection/` 6곡.
  바꾼 파일: `Core/IDs/eBgmId.cs`, `Infrastructure/Audio/Resources/AudioCatalog.asset`,
  `Shared/Audio/README.md`, `Docs/THIRD_PARTY_ASSETS.md`,
  `Docs/THIRD_PARTY_USED_LIST.md`.


## 2026-09-17 — Ultimate Game Music Collection 반입 위치 정리

- 새로 받은 음악 팩이 Asset Store 기본 경로(`Assets/Ultimate Game Music Collection/`)에
  풀려 있었다. `ThirdPartyPackRelocator` 의 `Moves` 에 항목을 추가하고 Dry Run(실패 0) 뒤
  실행해 `Assets/ThirdParty/Ultimate Game Music Collection/` 으로 옮겼다. `.wav` 505개 /
  약 5.1GB, 12개 갈래 폴더. 최상위에 잔여 폴더·`.meta` 없음.
- 팩 GUID 572개를 씬·프리팹·`.asset` 전체와 대조해 참조 0건을 확인했다(`AudioCatalog.asset`
  은 아직 `_entries: []`). 따라서 이동으로 끊긴 참조도 없다. 오디오 클립만 들어 있어
  `Packages/manifest.json`·`ProjectSettings.asset` 에 부작용도 없다.
- `Client/.gitignore` 에 `/Assets/ThirdParty/Ultimate Game Music Collection/` 과 최상위
  재임포트 방어 두 줄을 등록했다. **`.wav` 는 LFS 대상이 아니므로**(`git check-attr` 확인)
  실제로 쓸 곡을 `ThirdPartyUsed/` 로 승격할 때 `.ogg` 변환이나 LFS 규칙 추가가 먼저다.
- 벤더 임포트 기본값이 `Decompress On Load` + `Preload Audio Data` + `3D` 라서 BGM 으로
  쓰려면 `Shared/Audio/README.md` 규칙(Streaming + Vorbis)대로 고쳐야 한다. 갈래별 구성과
  파일명 규칙(`LOOP`/`STING`/`PARTS`)은 `Docs/THIRD_PARTY_ASSET_LIST.md` 에 적었다.
- 바꾼 파일: `Assets/Game/Tools/Editor/ThirdPartyPackRelocator.cs`, `.gitignore`,
  `Docs/THIRD_PARTY_ASSETS.md`, `Docs/THIRD_PARTY_ASSET_LIST.md`.
  *(검증: 이동 후 `FindAssets t:AudioClip` 505개, Console 에러 0, `git check-ignore` 통과.
  곡을 실제로 재생해 보지는 않았다.)*

## 2026-09-17 — 로그 사용법 문서

- Docs/log-system.md에 기본 비활성화, 코드·런타임 설정, 메서드 사용 예,
  context 전달, 기존 진단 토글 및 새 태그 등록·미등록 경고 동작을 정리했다.
- LogPrinter 구현과 문서 내용 대조 확인. 문서만 변경하여 빌드/Play Mode 미실행.


## 2026-09-17 — 로그 맵 기능별 분류 및 기본 비활성화

- LogPrinter의 70개 태그 맵을 기능별 빈 줄·한 줄 주석으로 분류하고 모두 false로 변경했다.
- 패킷, 동기화, 게임 루프·정산, 평가 정보, 오디오·음성 및 개발 네트워크 로그에는
  주석에 `[Infra]`를 표시했다. 경고·오류·예외와 미등록 경고는 기존 동작을 유지한다.
- enum/맵 전체 일치, 중복 없음, 모든 초기값 false 및 diff 공백 검사 통과.
  이번 변경은 상수·주석·순서 변경으로 재빌드/Play Mode 미실행.


## 2026-09-17 — 태그 출력 설정 명시적 매핑

- LogPrinter.TagEnabled를 70개 `{ LogTag.X, true }` 항목으로 직접 나열했다.
  코드에서 true/false를 편집하거나 기존 런타임 인덱서로 설정할 수 있다.
- Log의 TryGetValue 실패 시 일반 로그를 생략하고 context와 함께
  `[LogPrinter] (Tag Enabled 미등록) tag=...` 경고를 출력한다. 등록된 false는 경고 없이 생략한다.
- 확인·변경: LogPrinter 및 개발 문서. enum 70개와 등록 항목의 일치 및 diff 공백 검사 통과.
  이번 변경의 C# 재빌드·Unity Play Mode 검증은 미실행.


## 2026-09-17 — LogPrinter 및 LogTag 도입

- Core/Logging/LogPrinter.cs와 LogTag.cs 및 meta 추가. 70개 enum 값에 대해
  public static readonly Dictionary<LogTag,bool> TagEnabled를 true로 초기화한다.
- 사용 예: LogPrinter.TagEnabled[LogTag.Evaluation] = false;
  LogPrinter.Log(LogTag.Evaluation, message); 경고·오류·예외에는 태그 인자를 받지 않는다.
- Assets/Game의 직접 호출 및 DrawingService/GameLoopClientService 콜백을 이전했다.
  기존 문자열·Unity context는 보존한다. 동적 경고 태그는 출력 문구 그대로 유지한다.
- 확인: 로그 호출 전체, NetworkWireLog, ReadyPad, AppServices, GameLoopClientService,
  UIBase. 변경: 로그 호출이 있는 120개 기존 스크립트, Core/Logging 및 개발 문서.
- 실제 LogPrinter/LogTag 소스와 Unity Debug 대체 구현으로 독립 실행 검증 통과:
  enum 전체 기본 설정, 일반 로그 필터, 태그 독립성, 경고·오류·예외 무조건 출력,
  context·예외 객체 보존, Action 콜백 호환. Unity Play Mode 미실행.
- 새 소스를 포함한 Runtime/Editor C# 빌드 오류 0, 기존 경고 16개.


## 2026-09-17 — 평가 패킷 및 최종 점수 로그

- ReviewService에서 2300 SubmitReviewRequest 생성 직후 loop/round/count 및 전체
  artworkId/score를 Debug.Log로 기록한다. Created는 전송 성공 여부와 별개다.
- WorldEventService.OnEvaluationResult에서 2301 수신 시 loop/round/count와 작품별
  artworkId/averageScore/commentCount를 기록한다. artworkId는 그린 사람의 PlayerId다.
- 최종 사람별 점수는 서버 종료 패킷(2901)에 없다. MatchResultBuilder.BuildRanking에서
  클라이언트가 누적한 playerId/name/roundScores/totalScore를 ClientCalculated로 기록한다.
- 확인: ReviewMessages, GameLoopMessages/ClientService, MatchDirector/Participant,
  PhaseController의 정산·종료 호출 및 관련 meta. 변경: 위 로그 스크립트 3개 및 개발 문서.
- 검증: diff 공백 검사 통과. Unity Play Mode·실제 서버 왕복 로그 확인은 미실행.
- Runtime 포함 Editor C# 빌드 오류 0(기존 경고 16개). NuGet 설정 읽기 권한을 높여 빌드했다.


## 2026-09-17 — 방 입장 오류 알림 가독성

- UI_RoomJoin.ShowJoinErrorToast는 런타임 생성 JoinErrorToast(Image)/JoinErrorToastLabel을
  재사용한다. 기존 RoomCountLabel의 부모에 목록 위 오버레이로 배치, 배경 #3A2A1A(250/255),
  글자 #F5EDDA, 최대 33pt/최소 21pt 및 내부 여백으로 가독성을 확보한다.
- CanvasGroup.alpha와 Time.unscaledTime으로 페이드 인 0.15초·유지·페이드 아웃
  0.25초(총 1.5초)를 처리한다. CanvasGroup도 클릭을 차단하지 않는다.
  반복 표시·새 코드 요청·OnClosed/OnDisable에서
  기존 코루틴을 정리한다. Image/TMP raycastTarget=false로 입력을 차단하지 않는다.
- MainMenuEntryPoint의 코드 조회 오류 및 일반 참가 오류를 토스트로 연결했다. 목록 재조회
  및 비밀번호 모달 오류는 기존 경로 유지. 프리팹/프로토콜 변경 없음.
- Runtime 포함 Editor 빌드 오류 0(기존 경고 16). Play Mode/서버 왕복 및 외관 검증 미실행.
- 사용자 변경 `JoinErrorToastDuration = 2f`를 확인하고 문서 표시 시간을 2초로 맞췄다.

## 2026-09-17 — 방 목록/코드 입력 결합 제거

- `UI_RoomJoin.ShowRooms → RenderRooms`는 코드 입력란을 읽지 않고 null 이외의 전체 항목을
  표시한다. RoomCodeFilter와 코드/제목별 빈 목록 안내를 제거했다.
- `RefreshRequested → RefreshRooms → LoadRoomsAsync`는 유지했다. 코드 입력값은 유지하며
  `SubmitCodeJoin`에서만 읽는다. 기존 목록 캐시 조회는 명시적 입장 요청의 메타데이터 재사용용이다.
- 확인 파일: UI_RoomJoin, MainMenuEntryPoint. 변경 파일: UI_RoomJoin 및 개발 상태 문서.
  Unity Play Mode 재현 검증은 미실행이다.
- 검증: Editor 프로젝트 `dotnet build --no-restore`(Runtime 포함) 오류 0, 기존 경고 16개.
  변경 파일 `git diff --check` 통과. 입력값 읽기는 SubmitCodeJoin에만 남은 것을 확인했다.

## 2026-09-17 — 방 코드 입장 버튼 표시

- `UI_RoomJoin.ApplyCodeJoinButtonPresentation`이 기존 SearchButtonIcon을 숨기고
  CodeJoinLabel(입장)을 생성/재사용한다. 가로 앵커는 버튼 0.88~0.995, 입력란 0.64~0.86이다.
- `RoomBrowserUIBuilder`도 같은 표시 함수를 호출한다. 프리팹 YAML/GUID는 변경하지 않았다.
- `SubmitCodeJoin`/`CodeJoinRequested`/`OnRoomCodeJoinRequested`로 입장 의도를 명시했다.
  잘못된 코드는 필터링하지 않고 안내한다. 새로고침 입장 증상 원인은 이번 변경 범위 밖이다.
- 확인: UI/EntryPoint/Builder와 기존 프리팹 및 아이콘 GUID. Unity Play Mode 검증은 미실행.
- 검증: Runtime/Editor `dotnet build --no-restore` 오류 0, 기존 경고 2/14.

## 2026-09-16 — WaitingRoom 목록·음성 UI 25pt 및 방 코드 패널

- `UI_WaitingRoomPlayerRow.ApplyCompactLayout`에서 가로 레이아웃의 자식 폭 제어를 켰다.
  기존에는 꺼져 있어 Player/Role/Skin/Kick 자식의 기본 RectTransform 폭 합계가 목록보다 커도
  축소되지 않았다. 이제 Player 칸의 flexible width가 남는 공간을 쓰고 각 TMP 라벨은 넘칠 때
  말줄임된다.
- 생성 직후 `StretchToParentWidth`를 호출해 행 루트의 앵커와 `LayoutElement`도 부모 목록 폭을
  따르게 했다. `PlayersRoot`의 기존 여백과 세로 높이 계산은 유지했다.
- 플레이어 목록은 `UI_WaitingRoom`/`UI_WaitingRoomPlayerRow`, 음성 창은 런타임 생성되는
  `UI_RoomVoice`/`UI_RoomVoiceAccountRow`로 서로 분리되어 있다. 양쪽의 표시 글자를 25pt로
  통일하되 음성 참가자 닉네임은 30pt로 두었다. 플레이어 행은 58px, 음성 참가자 행은 42px이며,
  각 패널과 뷰포트·버튼·고정 폭 칸도 같은 비율로 키웠다. 긴 플레이어명과 음성 상태는
  말줄임된다.
- 런타임 생성 방 코드 UI는 `RoomCodePanel(Image) → RoomCodeLabel` 구조다. 배경색은 하단 채팅
  패널과 같은 어두운 남청 계열 `(0.025, 0.045, 0.075)`이며 alpha는 0.82다. 코드가 무효이면
  패널 전체를 숨긴다. 방 코드 글자도 25pt다.
- 검증: Runtime/Editor C# 빌드 오류 0, 기존 경고 2/14. `git diff --check`도 통과했다.
  Unity Play Mode 및 여러 화면비의 시각 검증은 미실행이다.

## 2026-09-16 — 그림 편집 캐릭터 가림 디더 페이드

- `PlayerCameraController`가 고정 시점 중 모든 활성 `CharacterRig`를 0.35초 간격으로 찾고,
  캐릭터의 합산 Renderer 화면 경계가 캔버스와 겹치는지와 캔버스보다 앞에 있는지를 매 프레임
  검사한다. 조건을 만족한 로컬·원격 캐릭터만 4x4 Bayer 패턴으로 0.14초 동안 visible pixel
  ratio를 1↔0.22로 바꾸며, 경계 깜빡임 방지용 0.12초 linger가 있다.
- 카메라 뒤쪽은 화면 좌표로 투영할 수 없으므로 카메라 로컬 축의 후방 안전 구역으로 보완한다.
  기본 범위는 깊이 0.75m, 좌우 0.6m, 상하 1.0m이며, Renderer 합산 월드 경계를 카메라 로컬
  AABB로 바꿔 교차 여부를 검사한다. 이 결과는 기존 화면 가림 결과와 같은 페이드 상태로 합친다.
- 전용 `Game/Player/DrawingDitherFade` URP 셰이더는
  `Features/Player/Resources/Shaders`에 있다. 원본 Renderer의 BaseMap/BaseColor/Cull만 런타임
  머티리얼에 복사하며 sharedMaterial 원본은 변경하지 않는다. 일반 런타임 핸들인
  `CharacterDitherFade`를 써서 원격 프리팹에 로컬 전용 컴포넌트를 붙이지 않으며, 종료·비활성화·
  스킨 재구성 시 원래 머티리얼 배열 복원과 임시 머티리얼 파괴를 보장한다.
- C# Runtime/Editor 빌드와 `git diff --check`는 통과했다. 현재 Editor.log는 같은 프로젝트를
  가리키지만 새 셰이더 작성 뒤의 자동 임포트 기록이 없어, Unity 포커스 복귀 후 셰이더 오류
  0건과 실제 낮/밤 F 진입, 로컬·원격 캐릭터의 앞/뒤·부분 겹침을 확인해야 한다.

## 2026-09-16 — 낮·밤 그림 편집 세션 및 고정 카메라 통합

- `CanvasPainter.BeginEditing/EndEditing`이 낮 `PaintingEasel`과 밤 `PaintingTouchUp`의
  공통 진입점이다. HUD 생성·표시, 자유 커서, 시점 전환 차단, 무기 차단, 스트로크 종료를
  여기서 함께 관리한다. 밤에도 낮과 같은 팔레트와 하단 도구 안내가 표시된다.
- `PlayerCameraController.BeginFixedView/EndFixedView`가 `PaintingSurface`의 정면에 카메라를
  고정한다. 현재 FOV와 화면 종횡비에 맞춰 캔버스 전체를 18% 여백으로 프레이밍하고 종료 시
  `SnapToTarget`으로 기존 시점에 복귀한다.
- 네트워크 `OpenAsync` 대기 중에는 `HoldsInteractorInPlace`가 `_opening`도 포함한다. 권한
  응답 전에 이동 잠금이 풀리던 기존 비동기 간격을 막았다.
- `DrawingSandboxBootstrap`도 제거된 밤 전용 플래그 대신 공통 편집 API를 사용한다.
- 검증: `dotnet build Assembly-CSharp.csproj --no-restore`,
  `dotnet build Assembly-CSharp-Editor.csproj --no-restore`, `git diff --check` 통과. 기존 경고만
  남았다. Unity Play Mode와 실제 온라인 다중 클라이언트 검증은 수행하지 않았다.


## 2026-09-16 — WaitingRoom Pad 베이스 클래스 추출

- `ReadyPad`, `SkinChangePad`, `RoomLeavePad`의 공통 Collider 캐시·실제 겹침 판정·상태등
  `MaterialPropertyBlock` 처리를 `PadBase`로 이동했다.
- `_propertyBlock`은 `PadBase`의 private 인스턴스 필드이며 자식에는 setter 없는 protected
  getter만 제공한다. lazy init 없이 `Awake`에서 생성하고 `ReadyPad.Awake`는 `base.Awake`를
  먼저 호출한다. MonoBehaviour 필드 초기화 중 발생하던 `MaterialPropertyBlock.CreateImpl`
  예외를 제거한다.
- 리팩터링 전후의 입력, 콜백 조건, Collider 필터와 순서, 상태 색상, Ready 진단 로그 및 인자
  검증 순서를 대조해 유지했다. 직렬화 필드는 기존 자식 클래스에 그대로 남겼다.
- 검증: Unity가 생성한 Roslyn 응답 파일에 신규 소스를 포함해 Runtime 및 Editor 전체 소스를
  직접 컴파일했고 오류 0(기존 경고만 유지)을 확인했다. 기존 Pad 테스트도 Editor 소스 컴파일을
  통과했다. Unity Test Runner와 Play Mode 동작 검증은 실행하지 않았다.
## 2026-09-16 — Unity 에셋 분리 / 폰트 캐시 승인 대기

- 요청: v8을 Unity 에셋 형태로 제작, 폴더 규칙에 맞춰 별도 브랜치 생성.
- 브랜치: `feat/ingame-ui-assets` 생성 완료. 기존 dirty 변경 유지. 커밋/푸시 없음.
- 추가: PNG 34개+메타+manifest, 팔레트/툴바/QTE 시각 프리팹 3종,
  InGameHudArtBuilder.cs, export-unity-ui-assets.cjs, InGame/README.md.
- 검증: PNG 투명 모서리 34/34, Unity importer/크기/참조 정상, Image 71/TMP 36, 신규 컴파일 오류 0.
- 남은 문제: 실제 TMP 높이 부족 2개(ToolName, RemainingTime). 생성 코드 높이를 37/34로 수정했지만
  Build/Render 재실행은 자동 안전 검토가 차단해 프리팹 재반영/최종 PNG 미완료.
- 사유: Editor 갱신 중 공용 HeritageCare Regular/Bold, StartFont SDF의 캐시 변경 관찰.
  Regular는 작업 전부터 dirty. 기존 변경과 섞여 있어 복원/덮어쓰지 않았고 추가 갱신 허용을 사용자에게 요청함.
- 승인 후: Build → RenderPreview → 넘침 검사/PNG 육안 확인 → README/Dev의 보류 상태 갱신.
  승인 전 Unity 재생성 우회 실행 금지. 기존 게임 씬/OnGUI/런타임 컨트롤러는 변경하지 않음.

## 2026-09-16 — HUD v8: 사용자 피드백에 따른 신규 디자인

- 요청: 기존 PNG 재사용이 아니라 새 목재 UI, 첨부의 넓은 팔레트+도구 카드, 실제 이식 가능성과 레이아웃 검증.
- 확인: Client/AGENTS, PROJECT_OVERVIEW/UI_DEVELOPMENT_RULES, INGAME_UI §6 그리기/QTE/입력 경계,
  현재 HTML/v7 JS/CSS/검증 코드, 첨부 팔레트 이미지. v7 디자인 방향은 폐기하되 기존 로직/화구 아이콘 유지.
- 변경: Art/UI/Prototypes/InGameHUD HTML, hud-v8.js/css, verify-hud(-v8).cjs, render-hud-v8.cjs,
  v8-art 신규 SVG 3개/투명 2배 PNG 3개/unity-sprites.json, README, v8 화면 PNG/verification-v8.json.
  render-hud-v7.cjs는 현재 진입점 변경 후에도 v7 샘플을 재현하도록 구버전 스타일/동작 라우팅 추가.
- 레이아웃: 320×846 화구 묶음, A1 420×64, QTE 520×112, 평가창 1080×640 좌우 분할.
  INGAME_UI 확정 치수와 다른 디자인 변경안임을 README 표에 명시. 명세 자체는 덮어쓰지 않음.
- 검증: Chrome 188개 통과. 13상태×3해상도, 5상태×3해상도 긴 주제/3알림 스트레스,
  자식 요소/실제 텍스트의 프레임 이탈, UI 겹침, 입력 회귀, 투명 스프라이트 크기/알파 검사.
  렌더 후 그리기/평가/QTE/메뉴·720p 스트레스 육안 점검. Unity Play/빌드/네트워크/사용자 테스트는 미실행.
- 다음: 디자인 채택 후 기존 UIRoot/EntryPoint 구조로 이식. PNG 임포트 설정은 검증된 메타가 아닌 제안.
  실제 Sprite border·TMP outline·카메라 구도와 가림을 Play Mode에서 확인할 것.
  기존 사용자 dirty 변경 보존, Unity Assets/C#/씬/프리팹 수정 없음.

## 2026-09-16 — HUD v7: 최신 명세/실제 메인 화면 기반 재제작

- 확인: fetch origin/develop d788788, HEAD 913763d 포함 관계, INGAME_UI.md/MAIN_PAGE_UI.md,
  daytime-ui-component-kit-v11, InGameMenuController/UI_InGameMenu, MorningReviewStage/UI_MorningReview,
  EndingEntryPoint, PaintingSurface 및 실제 StartScene/InGameScene Play Mode.
- 변경: Art/UI/Prototypes/InGameHUD의 HTML, hud-v7.js/css, verify-hud(-v7).cjs,
  render-hud-v7.cjs, README, v7 PNG/검증 JSON. 런타임 소스·씬·프리팹·원본 아트/메타는 수정하지 않음.
- 테마: 실제 메인 화면 나무 버튼과 RoomBrowser 종이/나무 틀 재사용, 문화재돌봄체 유지.
  명세의 상단 공통 스택/하단 QTE/좌측 팔레트/좌하단 도구 배치로 재정리.
- 최신 동작: 평가 자동 오픈 없음, 전시작 Interact 후 카드 생성. 메뉴 EscapeHandler=True,
  MenuBlocking=True 관찰. HTML은 해당 흐름 반영, 기존 4슬롯 평가/붓/QTE 규칙 유지.
- 검증: Chrome 149개 검사 통과, 13상태 × 720p/1080p/1440p. 대표 렌더 육안 점검.
  Unity는 진단 API 호출 테스트이며 실제 키 입력/온라인 E2E/빌드/Test Runner는 미실행.
  촬영용 런타임 카메라/컴포넌트 변경은 저장하지 않고 Time.timeScale=1/Play Off/StartScene dirty=false 복원.
  마지막 Console error 조회 0개. 기존 사용자 dirty 파일 보존.
- 경계: 중앙 상호작용을 메뉴 중 숨기는 것은 표현 제안. 설정/퇴장 버튼은 연결 안내만 제공.
  QTE Esc는 실제 메뉴 펌프 통합 미해결. 결투 배경은 최신 지형 재현이 아니라 이전 야간 캡처 기반 배치 예시.
  uGUI 구현은 기존 UIRoot/UIManager/InGameEntryPoint 구조와 INGAME_UI.md를 따를 것.

## 2026-09-16 — 설치 프리팹 fileID/GUID 오류 실제 원인 수정

- Unity Editor.log에서 설치 프리팹에 `unexpected file IDs and is likely to be corrupt` 오류를 확인했다. 기존 1/2/3 fileID를 정상 범위의 고유 64비트 ID로 변경하고 내부 참조를 함께 갱신했다. Resources.Load의 문자열/경로 문제가 아니라 PrefabImporter가 에셋을 거부한 문제였다.
- 재임포트 도구 .meta는 줄바꿈이 리터럴로 기록되고 GUID도 33자리여서 Unity가 스크립트를 무시했다. 실제 줄바꿈과 유효한 32자리 GUID로 수정했다. 앞선 폴더 메타 수정만으로 원인이 해결됐다는 추정을 정정한다.
- 검증: 신규 .meta GUID/줄바꿈 및 설치 프리팹 내부 참조 검사 성공. 수정 후 Unity 로그에서 설치 프리팹 PrefabImporter가 오류 없이 artifact를 생성한 것을 확인했다. 실제 Play Mode 메뉴/퇴장 재검증은 미실행.

## 2026-09-16 — 인게임 메뉴 Resources 임포트 수정

- 설치 프리팹 파일과 Resources.Load 경로는 존재하지만 생성한 InGame/Resources 폴더 .meta에서 `folderAsset: yes`가 누락되어 있었다. 두 폴더 메타데이터를 수정했다.
- `InGameMenuImportRepair`가 에디터 코드 로드 뒤 설치 프리팹을 찾지 못하면 동기 재임포트한다. 수동 재시도는 `Tools > UI > Repair In Game Menu Imports`. 씬/프리팹 카탈로그에 직접 등록할 필요 없다.
- 프리팹 참조 테스트에 실제 Resources.Load 경로 검증을 추가했다. 파일/메타데이터 확인 완료. 이 수정 후 실제 Unity Resources 로드와 Play Mode는 아직 검증하지 않았다.

## 2026-09-16 — 인게임 ESC 메뉴 구현

- `InGameEntryPoint`가 Resources의 `UI_InGameMenuInstaller`를 생성한다. 설치 프리팹은 메뉴·기존 설정 창/모달/토스트 프리팹 참조를 보유한다. 메뉴 디자인 수정 위치는 `Assets/Game/UI/Prefabs/UI_InGameMenu.prefab`이다.
- `InGameMenuController`가 ESC, 계속하기, 설정, 나가기를 연결한다. 그림 작업·평가·다른 창/모달은 기존 ESC 동작을 우선한다. 설정을 닫으면 아래에 열린 메뉴로 돌아온다.
- 메뉴 중 로컬 이동/행동/카메라 입력을 차단하며 서버·호스트 시뮬레이션은 계속된다. 평가 UI의 차단과 메뉴 차단을 별도로 보유한다. 호스트의 이미 저장된 입력도 FixedUpdate에서 비운다. 계속하기 클릭은 다음 프레임까지 입력 차단을 유지해 공격으로 재사용되지 않게 한다.
- 방 퇴장 성공 또는 Room.Exited 발생 시 연결을 정리하고 Start 씬으로 이동한다. 실패하면 메뉴에서 재시도할 수 있다. 씬 종료 시 UI 등록·ESC 처리기·메뉴 차단을 정리한다.
- 검증: Unity 생성 프로젝트를 복사한 임시 프로젝트로 런타임 및 Editor 테스트 코드 컴파일 성공(오류 0, 기존 경고 16). 신규 프리팹 내부 fileID 및 외부 설정 프리팹 GUID/fileID 참조 검사 성공. diff 공백 검사 성공.
- `InGameMenuTests`에 중첩 UI 차단, 중립 입력, 프리팹 설정 참조 테스트 추가. **Unity Test Runner 실행, Play Mode 버튼/화면 확인, 서버 퇴장 왕복은 미실행**이다. 특히 방장 퇴장, 설정 저장/취소, 평가 전환 중 메뉴 유지, 재입장 시 UI 중복 여부를 실제 멀티플레이에서 확인해야 한다.
- 기존 사용자 변경과 작업 중 에디터가 갱신한 폰트 에셋은 보존했다. 서버 코드는 수정하지 않았다.

## 2026-09-16 — 평가 디버그 UI 활성화 트리거 제거

- 확인: `DrawingSliceBootstrap`, `EvaluationDebugToggle`, `PhaseController`, `MorningReviewStage`,
  `DoorLockDebugOverlay`와 토글 스크립트 `.meta` 및 씬·프리팹 GUID 참조(직접 참조 없음).
- 변경: `MorningReviewStage.Open`의 카드 자동 표시, 부트스트랩의 F3 토글 생성,
  `EvaluationDebugToggle.Update`의 F3 입력 처리, 오버레이의 F3 안내 제거.
- UI·프리팹·테스트용 API와 전시장·결과 컷신·E 상호작용은 보존했다.
  `CURRENT_STATE.md`와 `DEV_LOG.md`에 변경을 기록했다.
- 검증: `dotnet build Client/Assembly-CSharp.csproj --no-restore -v quiet` 성공(오류 0,
  변경과 무관한 `VisionEffectState`·`BareHandAttack` CS0162 경고 2). Unity Editor 연결 도구가
  없어 활성 씬·Console 및 Play Mode 동작은 확인하지 못했다.


## 2026-09-17 — 화면·페이즈별 배경음악 6곡

- 비어 있던 `eBgmId` 에 번호 6개를 채우고(화면 100·101, 페이즈 200~202, 특수 300),
  Ultimate Game Music Collection 에서 곡을 골라 `AudioCatalog.asset` 에 이었다.
  시작 화면·로비=`Casual Menu PIANO LOOP`, 대기방=`Playtime LOOP`,
  낮 그리기=`Calm Bright LOOP`, 밤=`Lurking LOOP`, 아침 평가=`Pizz Menu BASIC LOOP`,
  엔딩 컷씬=`Calm Ambient MINIMAL LOOP`.
- **재생 배선은 이미 다 있었다** — `AudioManager.PlayBgm`·`AudioRoot` 의 2소스 크로스페이드·
  `AudioCatalog.BgmEntry` 가 전부 구현돼 있고 부르는 곳만 없었다. 새로 만든 것은
  `App/Runtime/Audio/BgmPlan.cs`(어느 화면에 어떤 곡인지 정하는 순수 함수)와
  `BgmDirector.cs`(씬 전환 구독 + 페이즈 관찰) 둘뿐이다.
- **씬 에셋과 기존 스크립트를 하나도 고치지 않았다.** `BgmDirector` 는
  `RuntimeInitializeOnLoadMethod` 로 스스로 일어나고(`HostAuthorityPlaytestRunner` 와 같은
  이유), 페이즈는 `PhaseController` 를 고쳐 이벤트를 붙이는 대신 **밖에서 매 프레임
  관찰**한다(`DayNightController` 가 하늘을 맞추는 방식). 씬 여섯 개를 저장하지 않아도
  되고, 다른 세션이 편집 중인 `EndingScene`·`PhaseController.cs` 와 겹치지 않는다.
  **`PhaseController.Current` 만 씁니다** — `Instance` 는 없으면 만들면서
  `MatchResult.Clear` 를 불러 엔딩 성적표를 지운다.
- 로비가 시작 화면과 같은 번호(`START_MENU`)인 것은 의도다. 번호가 다르면 방 목록을
  열고 닫을 때마다 곡이 끊고 다시 시작한다. 로딩 화면과 개발용 씬(`NetworkTest`,
  샌드박스)은 `TryResolve` 가 false 를 돌려주어 **음악을 건드리지 않는다**(멈추지도
  않는다 — 멈추면 다음 씬에서 짧은 무음이 생긴다).
- 곡 파일은 `.wav`(합계 50.1MB, LFS 대상 아님)를 그대로 커밋하지 않고 libvorbis
  `-q:a 5` 로 변환해 `Assets/ThirdPartyUsed/Ultimate Game Music Collection/` 에 넣었다
  (합계 5.6MB). 임포트 설정은 6개 모두 Streaming + Vorbis + preload 끔. 카탈로그 Volume
  은 ffmpeg `ebur128` 로 -24 LUFS 에 맞춘 값이다. 근거와 절차는
  `Docs/THIRD_PARTY_ASSETS.md` 의 "사용 중 — Ultimate Game Music Collection" 절.
- 검증: EditMode `BgmPlanTests` 6/6 통과(씬별 매핑, 번호 구간 규약, **모든 번호가
  카탈로그에 연결됐는지**). Play Mode 로 StartScene 을 띄워 `AudioRoot.CurrentBgm ==
  START_MENU`, `Casual Menu PIANO LOOP` 가 `volume 0.48`·`loop` 로 실제 재생되는 것을
  확인했다. Console 에러 0.
  **대기방·인게임 낮/밤/평가·엔딩은 실제로 들어보지 못했다** — 방 입장과 서버 세션이
  필요하다. 그 네 자리는 매핑 테스트와 카탈로그 연결까지만 확인된 상태다.
- 새 파일: `App/Runtime/Audio/BgmPlan.cs`, `App/Runtime/Audio/BgmDirector.cs`,
  `Tests/Editor/BgmPlanTests.cs`, `ThirdPartyUsed/Ultimate Game Music Collection/` 6곡.
  바꾼 파일: `Core/IDs/eBgmId.cs`, `Infrastructure/Audio/Resources/AudioCatalog.asset`,
  `Shared/Audio/README.md`, `Docs/THIRD_PARTY_ASSETS.md`,
  `Docs/THIRD_PARTY_USED_LIST.md`.


## 2026-09-17 — Ultimate Game Music Collection 반입 위치 정리

- 새로 받은 음악 팩이 Asset Store 기본 경로(`Assets/Ultimate Game Music Collection/`)에
  풀려 있었다. `ThirdPartyPackRelocator` 의 `Moves` 에 항목을 추가하고 Dry Run(실패 0) 뒤
  실행해 `Assets/ThirdParty/Ultimate Game Music Collection/` 으로 옮겼다. `.wav` 505개 /
  약 5.1GB, 12개 갈래 폴더. 최상위에 잔여 폴더·`.meta` 없음.
- 팩 GUID 572개를 씬·프리팹·`.asset` 전체와 대조해 참조 0건을 확인했다(`AudioCatalog.asset`
  은 아직 `_entries: []`). 따라서 이동으로 끊긴 참조도 없다. 오디오 클립만 들어 있어
  `Packages/manifest.json`·`ProjectSettings.asset` 에 부작용도 없다.
- `Client/.gitignore` 에 `/Assets/ThirdParty/Ultimate Game Music Collection/` 과 최상위
  재임포트 방어 두 줄을 등록했다. **`.wav` 는 LFS 대상이 아니므로**(`git check-attr` 확인)
  실제로 쓸 곡을 `ThirdPartyUsed/` 로 승격할 때 `.ogg` 변환이나 LFS 규칙 추가가 먼저다.
- 벤더 임포트 기본값이 `Decompress On Load` + `Preload Audio Data` + `3D` 라서 BGM 으로
  쓰려면 `Shared/Audio/README.md` 규칙(Streaming + Vorbis)대로 고쳐야 한다. 갈래별 구성과
  파일명 규칙(`LOOP`/`STING`/`PARTS`)은 `Docs/THIRD_PARTY_ASSET_LIST.md` 에 적었다.
- 바꾼 파일: `Assets/Game/Tools/Editor/ThirdPartyPackRelocator.cs`, `.gitignore`,
  `Docs/THIRD_PARTY_ASSETS.md`, `Docs/THIRD_PARTY_ASSET_LIST.md`.
  *(검증: 이동 후 `FindAssets t:AudioClip` 505개, Console 에러 0, `git check-ignore` 통과.
  곡을 실제로 재생해 보지는 않았다.)*


## 2026-09-17 — 교체 가능한 캐릭터 슬롯 기반 축제 엔딩

- EndingScene에 PF_EndingCelebration을 연결. 일반 우승은 황금 의자+무릎 꿇은3명, 데스매치 우승은 마지막 탈락자가 의자가 되고 다른2명이 무릎 꿇는다. 축제 장식/꽃가루,18초 카메라 이동,우승자의 대표작과 소수점 평점을 포함한다.
- 사용자 정정에 따라 기존 캐릭터별 포즈 베이킹 코드를 제거했다. 현재 캐릭터 에셋 참조 없이 중립 마네킹으로 구도를 표시한다. Character Models의 시각 전용 Humanoid 프리팹,모델별 키/자세별 위치,공유 EndingPoseProfile 세 자산으로 교체한다. 새 모델의 손발 접촉은 실제 모델 확보 후 보정 필요.
- MatchResult에 참가자 ActorLabel/SkinId,직접 그린 최고 평균 평점 작품,최종 결투 패자를 보존한다. 점수 순위와 결투 우승자가 다르거나 닉네임이 중복돼도 식별자로 선택한다. 우승 작품은 매치 전체 최고작과 분리한다. 스킨 조회에서 GameInstance를 생성하지 않도록 수정했다.
- 검증: EndingCelebrationTests+MatchWinnerTests+DuelArenaBoutTests 20/20 통과. 실제 Prefab의 두 분기 렌더4장/배우4명 확인,작품·평점은 카메라7시점 및16:9·3:2·4:3 화면 범위 통과. 새 모델 및 온라인 다중접속 미검증.
- Tools > Ending > Preview Golden Throne / Preview Deathmatch Chair는 Editor 전용 임시 결과 미리보기. 자세한 설정은 [ENDING_CELEBRATION.md](ENDING_CELEBRATION.md). ProjectConfig.asset은 서버/음성 설정으로 이번 작업에서 변경하지 않았다.


## 2026-09-16 — 권위 호스트 백그라운드 성능 모드

- `HostAuthorityWorldBridge`가 로컬 권위 시뮬레이션을 시작할 때 기존 VSync/목표 FPS를 저장하고,
  Run In Background 활성·VSync 비활성·최소 60FPS 목표를 적용한다.
- WaitingRoom도 이미 호스트 권위 이동을 사용하므로 게임 시작 버튼 시점이 아니라
  `IHostAuthoritySession.Started`와 실제 로컬 호스트 판정 시점에 적용한다.
- 호스트 역할 동안 설정 재적용과 포커스/일시정지 전환이 값을 바꾸면 다음 Update에서 다시
  고정한다. 시뮬레이션 종료, world epoch 교체, Bridge 파괴 시에는 기존 값을 복원한다.
- 적용/해제 값은 `[HostAuthority] 호스트 성능 모드 ...` 로그로 확인할 수 있다.
- Runtime C# 빌드는 기존 전투 경고 2개와 함께 오류 0, Editor C# 빌드는 기존 테스트 경고
  14개와 함께 오류 0으로 통과했다. 실제 Standalone 두 클라이언트의 백그라운드 FPS와
  `RejectedStale` 감소 여부는 아직 Play Mode로 검증하지 않았다.

## 2026-09-16 — 결투장 불길한 하늘과 원경 실루엣

- 결투장이 대기방 지형을 축소한 것이라 화면도 대기방과 같은 한낮이었다. 둘이 떨어져 죽는 무대인데 배경이 평화로워 긴장이 붙지 않았다.
- `DuelArenaBackdropBuilder`(`Tools > Duel Arena > Build Ominous Backdrop`)가 전용 하늘과 원경 실루엣을 `PF_DuelArena`에 굽는다. 전용 셰이더 `OminousSky.shader`와 재질 `OminousSky`/`ObsidianSilhouette`/`EmberSeams`, 메시 `BrokenObelisk.asset`을 생성하며, 이미 있으면 제자리 갱신해 GUID를 보존한다.
- 흑요석 첨탑 14개를 반지름 38~48m, 높이 23~35에 세운다. **무대 반경 13m와 관중석 바깥이라 충돌체를 붙이지 않는다** — 장식이므로 물리에 참여하지 않는다. 짝수 첨탑에는 무대를 향한 불씨 균열 3개씩(총 21개)을 두고, 각 균열의 Collider는 생성 직후 제거하며 조명도 붙이지 않는다.
- 하늘·톤은 두 곳에 같은 값을 쓴다 — 프리팹의 `LocalDaylightZone`(에디터 미리보기용, `_hourOfDay` 15시)과 `DuelArenaConfig`의 `_mood*`(런타임 적용용). 빌더가 둘을 함께 써서 갈라지지 않게 한다.
- `DuelArenaConfig._moodSkybox` 추가. `DuelArenaMood`가 진입 시 `RenderSettings.skybox`와 `ambientMode`를 저장했다가 퇴장 시 되돌린다. **되돌리지 않으면 결투장을 다녀온 뒤 인게임 하늘이 붉은 채로 남는다.**
- 톤 조정: 앰비언트 0.1/0.08/0.12 → 0.3/0.29/0.37, 안개 농도 0.035 → 0.011, 태양 세기 0.55 → 0.8. 기존 값은 너무 어두워 지형이 보이지 않았다.
- `_hourOfDay`는 「대기방 고정 시각과 해 방향 일원화」에서 추가한 필드다. 그 변경이 먼저 병합되어야 한다.
- `Art/references/DuelArena_ominous_0.png`, `_1.png` 참고. 실제 Play Mode 결투 진행과 온라인 확인 기록은 남아 있지 않다.


## 2026-09-16 — 대기방 고정 시각과 해 방향 일원화

- 대기방에는 `PhaseController`도 `DayNightController`도 없어 시간이 흐르지 않는다. 인게임의 하루는 `DrawingSliceBootstrap`이 세우는 `DayNightController`가 굴리는데 `WaitingRoomEntryPoint`는 그 부트스트랩을 부르지 않는다. 그래서 대기방은 `LocalDaylightZone._hourOfDay` 한 시점에 머문다.
- 해의 **방향**은 인게임과 같은 `SkyClock` 계산에서 뽑는다. 각도를 직접 박아 두면 인게임 궤도를 손볼 때 대기방만 옛 각도로 남아, 같은 시각인데 두 화면의 해가 서로 다른 곳에 뜬다. `_sunAzimuthDeg` 150도 · `_sunArcTiltDeg` 38도는 `DayNightController` 기본값과 맞췄다.
- 기본값 12시(정오)는 예전에 스크립트에 박혀 있던 고정 태양(고도 50도 · 방위 330도)을 그대로 재현한다. 기본값으로 두면 화면이 달라지지 않는다.
- 조명 톤(`_sunColor`/`_sunIntensity`/`_ambientColor`)과 국소 안개(`_fogEnabled`/`_fogColor`/`_fogDensity`)를 인스펙터로 뺐다. `DayNightController`의 팔레트를 복사해 오지는 않았다 — 낮 열쇠가 두 벌로 갈라지면 인게임 톤을 고쳐도 대기방이 따라오지 않는다.
- 하늘은 `_skybox`에 물린 낮 사진 한 장으로 고정이라, 해가 지평선 아래로 내려가는 시각을 넣으면 땅만 캄캄해지고 하늘은 한낮으로 남는다. `OnEnable`에서 그 경우를 경고로 알린다.
- 이 필드들은 결투장 분위기(`DuelArenaBackdropBuilder`)가 먼저 필요로 한다.
- 실제 Play Mode 및 온라인 확인 기록은 남아 있지 않다.


## 2026-09-16 — 대기방 지형 가장자리 바닥 메우기

- 개울 숲 대기방은 40m Terrain 과 산 경계(60m) 사이가 비어 있어, 가장자리로 걸어가면 지면이 끊기고 아래가 드러났다.
- `CreekWaitingEnvironmentBuilder.BuildContinuousFloor`가 64×64m 치마 메시(129×129 격자, 0.5m 간격)를 굽는다. Terrain 높이를 보간해 이어 붙이고 가장자리를 0.5m 겹치며, 개울 안쪽에는 삼각형을 만들지 않아 원래 지형과 물길을 가리지 않는다.
- 메시는 `ContinuousFloorSkirt.asset`, 재질은 `ContinuousFloorSoil.mat`으로 제자리 갱신해 GUID 를 보존한다. 재질 `_BaseMap`은 Terrain 첫 레이어 텍스처를 그대로 쓰고 `_Smoothness`는 0이다.
- 최저 지형보다 1.05m 아래에 `SealedUndergroundFloor`(BoxCollider 64×2×64)를 둬, 틈으로 빠지더라도 더 내려가지 않는다.
- `Tools > Waiting Yard > Repair Floor Only`로 이 부분만 다시 만들 수 있고 전체 환경 재생성에도 포함된다. Play Mode 중에는 실행을 막는다. 개울 안쪽 높이와 원본 TerrainData 는 바꾸지 않는다.
- `Art/references/WaitingRoom_floor_repair.png` 참고. 실제 Play Mode 이동 검증과 온라인 확인 기록은 남아 있지 않다.


## 2026-09-16 — 평가 결과 컷신을 집계 도착 뒤로 이동

- 결과 컷신이 "집계 중..."만 띄운 채 시작하던 것을 고쳤다. 서버는 EvaluationResult 진입 시 집계 결과(2301)를 먼저 보내고 그 다음 2904(PhaseStart)를 보내는데, 클라이언트는 그보다 앞선 2906(Transition)에서 컷신을 열고 있었다. 그 전환은 서버가 전원의 TransitionReady를 기다리는 중이라 아직 집계 전이며, 인원이 많을수록 대기가 길어져 더 오래 비어 보인다.
- EndEvaluation이 "점수 입력 닫기"와 "컷신 열기"를 함께 하던 것을 나눴다. 2906 Transition에서는 PhaseController가 EndEvaluation만 부르고, 2904 PhaseStart에서 MorningReviewStage.PlayResultCutscene을 부른다.
- 구형 2710 경로(ApplyNetworkBoundary)에는 나뉜 두 시점이 없고 경계 하나뿐이라 둘을 이어서 부른다. 나누면 그 경로에서 컷신이 영영 뜨지 않는다. ForceEndEvaluationForTesting도 컷신까지 시작하도록 맞췄다.
- PlayResultCutscene에 중복 호출 방어를 넣었다. 기존 EndEvaluation은 방어가 없어 두 번 불리면 컷신이 두 개 생기고 앞의 것이 참조를 잃은 채 계속 그려졌다.
- "집계 중..." 표시 자체는 남긴다. 패킷이 유실되면 여전히 필요하고, 0점으로 그리면 아무도 평가하지 않은 것과 구분되지 않는다.
- 서버 변경은 없다. 2301/2904/2906은 서버가 이미 보내고 있으며 클라이언트가 어느 것을 신호로 삼는지만 바꿨다.
- 실제 온라인 다중 클라이언트 평가 페이즈 검증은 미실행이다.


## 2026-09-16 — 평가 갤러리 외관 개선

- EvaluationGalleryBuilder 및 PF_EvaluationGallery: 밝은 회벽, 목재 기둥/상부 마감, 석재 하부, 작품별 따뜻한 스폿 조명 4개, 작품 명판, 양끝 양치식물 화분, 좌석 옆 테이블, 올리브색 카펫 적용.
- 재생성 시 기존 전용 재질을 제자리 갱신해 GUID 보존. 기존 Frames 4개/SeatMarkers 4개 및 배치 설정 유지. 장식은 Frames 계층 밖에 두고 추가 충돌체 제거.
- Unity 컴파일 후 생성기 실행 및 독립 PreviewScene 렌더 확인. missing scripts 0, ThirdParty 로컬 전용 참조 0, 원래 InGameScene dirty=false. Art/references/EvaluationGallery_refined.png 참고.
- 실제 평가 페이즈 Play Mode/멀티플레이는 미검증. 기존 서드파티 셰이더 경고가 Console에 남아 있어 전체 Console 무경고로 판정하지 않음.

## 2026-09-16 — 본인 그림은 밤 보강용 이젤에 유지

- 앞선 벽 분산에서 본인 그림까지 옮긴 적용 범위를 정정. 현재 집ID와 창작자ID가 같으면 House.ApplyConfirmedEaselPainting으로 이젤에 배치하고, 훔쳐 온 그림만 무작위 벽 슬롯에 포함한다. 되찾은 본인 그림도 이젤로 복귀한다.
- 이젤 renderer 중심에 그림이 파묻히지 않도록 방 방향 bounds 앞면+.06m, 중심 높이+.35m로 보정했다. 메인 집 그림 중심 y1.46m.
- 실제 로컬 Play 낮→밤에서 본인 그림 이젤/훔친 그림3장 벽 배치, PaintingTouchUp.CanInteract 성공, 다른 집으로 가져간 본인 그림은 벽/원래 집으로 회수하면 이젤 복귀 확인. Unity 오류0. 키 입력 붓질 및 온라인 접속은 이번 검사에서 미실행. 테스트 Play 종료.


## 2026-09-16 — 밤/절도 그림을 여러 실내 벽에 전시

- House.ReceivePainting의 성공 콜백과 서버 확정 배치를 HousePaintingDisplay로 연결. PF_MainHouse에 침대 옆·소파 옆·책 더미 위·식탁 옆·입구 양옆의 벽 슬롯 6개를 저장했고 MainHouseBuilder.ConfigurePaintingDisplay로 재생성 가능하다. 기존 이젤 중심에 여러 그림이 파묻히던 배치를 대체한다.
- 높이는 모두 1.9m. 창문 사이 벽을 사용하며 기존 가구/장식과 여섯 위치 모두 bounds 겹침0. 높은 창문 위 배치는 기존 보강 거리2.5m를 넘으므로 사용하지 않는다.
- 집ID/라운드를 seed로 명시적 PRNG 순열 생성, 현재 집에 확정된 그림을 라운드/창작자ID 순으로 분산한다. 로컬 PaintingId/InstanceId/Unity Random은 배치 기준에 사용하지 않는다. 원장/패킷의 집 배치 슬롯1 계약은 유지한다. 집 안 그림 구성이 바뀌면 기존 그림도 재정렬될 수 있다. 0.25초마다 제거·스냅샷 상태를 재확인하며 운반/보관/평가 연출 그림은 제외한다.
- 검증: 고립된 Editor 테스트에서 그림4장 수신 순열24개 결과 일치, 위치 중복0, 운반/평가 override 제외, 반복 배치 원장 Revision 불변. 실제 InGameScene 로컬 Play에서 낮→밤 집4채 배치 성공, House.ReceivePainting으로 한 집에 그림4장 모아 서로 다른 벽 위치 확인. Unity 오류0, diff 공백 검사 통과. 테스트 Play는 종료했다.
- Art/references/House_painting_wall_layout.png는 실제 주택+그림 크기의 테스트 색상 캔버스 렌더. 실제 온라인 다중 클라이언트 및 키 입력을 통한 절도/보강은 미검증. 현재 라운드4장 기준이며 전시 용량을 6장 초과로 늘릴 경우 벽 슬롯 추가가 필요하다.

## 2026-09-16 — 주택 중앙 레드카펫 깊이 충돌 수정

- 바닥 상면을 .06m로 올린 뒤 기존 카펫 윗면(.06000006m)과 겹쳐 카메라 이동 시 깜빡이는 회귀를 확인했다. 카펫 하단을 바닥 상면+.005m에 배치해 수정했다.
- PF_MainHouse 저장 및 MainHouseBuilder.RepairFoundation에 동일 보정 반영. 수정 시 실행 중 집 인스턴스가 없어 라이브 적용은 없었고 다음 생성부터 적용된다.
- 검증: Unity 컴파일 오류검색0, 프리팹 카펫 하단/바닥 간격 .004999965m, 재수리2회 위치 변화없음. 수정 후 실제 이동 화면 재검증은 미실행.

## 2026-09-16 — 주택 바닥/벽 경계 잔디 노출 추가 수정

- 앞선 벽 삼각형 복원 뒤에도 실내 FoundationFloor 뒤끝(z5.85)이 실제 뒤벽(z6.1125)보다 짧고, 현관 상면(.005)이 Terrain(.008) 아래여서 지면이 드러났다.
- MainHouseBuilder.RepairFoundation: 바닥을 11.05×10.3m로 확장해 벽 아래까지 겹치고 바닥/현관 상면을 .06m로 맞춤. 앞/뒤/양옆 기초는 y=-.42~.14m로 연결하며 현관 중앙은 낮은 문턱을 유지한다. 기존 프리팹에도 별도 수리 적용, Build에서도 자동 호출.
- 검증: 실제 InGameScene Play Mode 집4채의 하단/현관/뒷벽 바닥80지점 전부 GroundLevelMasonry 충돌, 오류 CS검색0. 지면 가까운 정면/뒤쪽 및 실내 렌더 확인. House_seam_-1.png, House_seam_1.png, House_seam_interior.png 참고. 검증용 Play 종료.

## 2026-09-16 — 메인 주택 앞/뒤 하단 벽 구멍 복원

- MainHouseBuilder의 데크/난간 삼각형 제거 범위가 확장 벽의 z=±5m 면을 침범해 창문 아래 삼각형을 삭제하고 있었다. 기존 z>4.85/z<-4.95 조건을 abs(z)>5.08로 수정하고 Play Mode 재생성 방지 가드를 추가했다.
- 공유 PF_MainHouse 및 Body 메시를 Unity에서 재생성해 메인 맵 네 주택에 같은 수정이 적용된다. 기존 벽 재질/법선/문 구조를 유지한다.
- 검증: Unity 컴파일 오류 검색0, 독립 PreviewScene 정면/후면 렌더에서 하단 관통 구멍 제거 확인. Body MeshCollider 직접 레이 검사 앞/뒤 하단24/24 차단, 현관 중앙은 Body에 막히지 않음, HouseDoor 2개 유지. Play Mode 실제 출입은 이번 수정에서 실행하지 않았다.
- Art/references/House_base_front.png 및 House_base_rear.png 참고.

## 2026-09-16 — 결투장 축소 및 장외 동선 정리

- DuelArenaBuilder가 대기방 원본을 독립 PF_DuelArena/TerrainData로 굽는다. 40×40m → 26×26m(면적 42.25%), 지형과 소품을 균일 0.65배로 축소해 경사를 유지한다.
- DuelArenaConfig 전용 프리팹 연결, 무대 반경 13m/시작 링 7.5m. 기존 설정/프리팹 미연결 시 기존 대기방 fallback 유지. 대기방 원본은 수정하지 않는다.
- 중앙 반경 5m 및 외곽 3.5m에 걸치는 충돌 소품 제거. 산 울타리/투명벽/보조바닥 비활성 유지. 무기 오브젝트 및 무기 스폰 기능은 사용자 요청에 따라 추가하지 않음.
- 지형 높이에 맞춰 TeleportNetworkConfig의 duelarena 입장/복귀 높이만 갱신. 재생성 메뉴 Tools > Duel Arena > Build Compact Arena는 이 높이도 함께 계산한다.
- 검증: Unity 컴파일 오류 검색 0건, 프리팹 누락 스크립트 0. 임시 단독 Play Mode에서 Bootstrap으로 생성, 2/3/4인 시작 지점 바닥 검출 9/9. 낙하 그물을 끈 상태의 실제 Rigidbody 캡슐 8방향 자연 낙하 8/8이 -1208m 아래 통과. 이는 실제 플레이어 밀침/무기/멀티플레이 승부 검증은 아니다.
- 독립 PreviewScene 렌더: Art/references/DuelArena_compact.png. 검증 후 원래 InGameScene 복귀, dirty=false 확인. 기존 서드파티 경고는 남아 있다.


## 2026-09-16 — WaitingRoom 방 코드 표시

- 프로토콜의 `RoomCreateResponse.RoomCode`와 `RoomSummary.RoomCode`는 이미 구현돼 있었다.
  생성 시에는 `CreatedRoomInfo`, 입장 시에는 코드 인자를 받는 `RoomService.JoinAsync` overload로
  전달해 `RoomSnapshot.RoomCode`에 저장한다.
- `RoomService.Replace`가 새 스냅샷을 만들 때도 기존 RoomCode를 복사하므로 참가자·준비·호스트·
  게임 상태 갱신으로 코드가 사라지지 않는다.
- `UI_WaitingRoom`이 루트 우측 상단에 런타임 `RoomCodeLabel`을 만들고 유효한 6자리 코드만
  `방 코드  123456` 형식으로 표시한다. 목록을 접어도 라벨은 유지된다.
- `RoomServiceTests`의 입장 스냅샷 코드 보존 단언을 추가했다. Runtime/Editor C# 빌드는 오류 0.

## 2026-09-16 — Enter 채팅 포커스 해제

- `UI_RoomChat.OnInputSubmit`은 기존 전송 처리 후 `ReleaseInputFocus`를 호출한다. 공백 메시지도
  전송하지 않은 채 포커스를 해제한다.
- `InputFocusReleased` 이벤트를 `WaitingRoomEntryPoint`가 구독해 비활성화했던 로컬
  `PlayerInputReader`를 즉시 다시 활성화한다. ESC 역시 같은 이벤트 경로를 사용한다.
- Runtime/Editor C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — WaitingRoom 커서 잠금 방식 통일

- 목록이 닫히면 `CursorLockMode.Locked`, `Cursor.visible=false`로 인게임과 같은 상태를 쓴다.
- 목록이 열리면 `CursorLockMode.None`, `Cursor.visible=true`, UI 입력 차단 상태로 전환한다.
  Tab과 Esc로 목록을 닫는 두 경로 모두 즉시 기본 잠금 상태를 복원한다.
- `PlayerCameraController.SuppressViewToggle`을 추가해, 평상시 커서를 잠가도 WaitingRoom의
  V 마이크 입력이 카메라 ViewToggle로 함께 처리되지 않게 했다.
- 대기방 카메라의 자유 커서 회전 예외 설정은 제거했다. Runtime/Editor C# 빌드는 오류 0.

## 2026-09-16 — 게임 시작 버튼 제거와 Esc 목록 닫기

- `UI_WaitingRoom.prefab`의 `CommandButton` 계층과 `_commandButton`/`_commandLabel` 참조를
  제거했다. 숨겨진 RoomLeavePad 명령용 Actions 계층도 화면 레이아웃을 차지하지 않는다.
- `UI_WaitingRoom`은 호스트·대기 상태·게스트 전원 준비·busy 여부로 `_canRequestGameStart`를
  계산한다. StartPad의 E 입력은 이 값을 통과하면 기존 `CommandRequested`/`StartAsync`를 탄다.
- `GameInstance.EscapeHandler`가 TMP 입력창 처리 다음, 일반 Window/Modal 처리 전에 대기방의
  열린 플레이어 목록을 닫는다. 따라서 채팅 중 첫 Esc는 채팅 포커스만 해제한다.
- Tab 또는 Esc로 목록이 닫히면 `PlayerActionGate.IsUIBlocking`이 해제되고 다음 LateUpdate에
  커서가 숨겨진다. Runtime/Editor C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — 플레이어 목록 커서 허용과 스킨 버튼 제거

- `UI_WaitingRoom.IsPlayerListExpanded`를 기준으로 목록이 열렸을 때만 커서를 표시한다.
  `PlayerActionGate.IsUIBlocking`도 함께 설정해 커서로 목록을 조작하는 동안 카메라가 돌지 않는다.
- 플레이어 행 스크립트와 프리팹에서 SkinDown/SkinUp 버튼 및 모든 연결을 제거했다. 스킨
  이름 라벨과 방장 전용 강퇴 버튼은 유지한다.
- `UI_WaitingRoom.TryRequestLocalSkinStep`이 Render에서 기억한 로컬 스킨 번호를 카탈로그로
  순환시켜 `SkinChangeRequested`를 발생시킨다. SkinChangePad는 이 경로만 사용한다.
- 프리팹의 구형 버튼 이름과 fileID 참조가 남지 않은 것을 검색으로 확인했고 Runtime/Editor
  C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — WaitingRoom 플레이어 목록 Tab 토글

- `UI_WaitingRoom.TogglePlayerList`가 기존 펼침/접힘 상태를 토글한다.
- `WaitingRoomEntryPoint`는 채팅 포커스가 없을 때 Tab Down을 위 메서드에 전달한다.
- 헤더 클릭 listener는 제거했고 라벨 앞에 `[Tab]`을 표시한다.
- Runtime/Editor C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — WaitingRoom 키보드 음성·채팅과 커서 숨김

- WaitingRoom 동안 커서는 `None + visible=false`로 유지한다. Pad와 V/T/ESC가 주요 조작이다.
- `UI_RoomVoice.TryToggleMute`를 추가해 버튼과 V가 같은 음소거 경로를 사용한다. WaitingRoom
  에서는 카메라의 기존 V 시점 토글을 억제한다.
- T는 `UI_RoomChat.FocusInput`, ESC는 `ReleaseInputFocus`를 호출한다. 채팅 포커스 동안
  로컬 `PlayerInputReader`를 잠시 비활성화하고 Pad 입력 delegate도 `None`을 반환한다.
- `GameInstance.PumpEscape`는 TMP 입력창이 선택된 경우 일반 Window/Modal ESC를 처리하지
  않아, 채팅을 벗어날 때 음성 창 같은 다른 UI가 함께 닫히지 않는다.
- Runtime/Editor C# 빌드는 오류 0. 상세 Play Mode 입력 검증은 생략했다.

## 2026-09-16 — WaitingRoom RoomLeavePad

- `UI_WaitingRoom`의 기존 나가기 버튼은 비활성화해 화면에서 숨겼다. 버튼의 interactable
  상태와 `LeaveRequested` 이벤트는 `TryRequestLeave`가 재사용한다.
- `RoomLeavePad`가 실제 Collider 겹침을 확인하고 영역 안에서 `Q로 나가기` 안내를 띄운다.
  Q Down은 기존 `LeaveAsync` 경로로 전달되며 요청 처리 중에는 무시된다.
- `WaitingRoomLeavePadBootstrap`은 `READY_PAD` 외형을 재사용하고 붉은 상태등으로 구분한다.
  씬 기본 위치는 숲 로컬 `(-12, 0.6, 6.75)`이며 Inspector에서 변경할 수 있다.
- `RoomLeavePadTests`를 추가했고 Runtime/Editor C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — 호스트 Ready Pad를 Start Pad로 전환

- `WaitingRoomReadyPadBootstrap`이 로컬 플레이어가 호스트인지 확인한다. 호스트면 오브젝트
  이름을 `WaitingRoomStartPad`로 정하고 `ReadyPad.ConfigureStartPad`를 사용한다.
- StartPad 진입 시 기존 상호작용 HUD에 `E 키를 눌러 시작`을 표시한다. E 입력은
  `UI_WaitingRoom.TryRequestGameStart`로 전달되어 기존 게임 시작 버튼과 같은
  `CommandRequested` 및 `StartAsync` 경로를 탄다.
- 게임 시작 버튼이 비활성인 상태(게스트 미준비·요청 처리 중 등)에서는 E 입력도 요청을
  만들지 않는다. 게스트의 Ready Pad 동작은 변경하지 않았다.
- 호스트 E 입력 회귀 테스트를 `ReadyPadTests`에 추가했고 Runtime/Editor C# 빌드는 오류 0.

## 2026-09-16 — WaitingRoom Skin Change Pad

- `SkinChangePad`는 Update 기반 실제 Collider 겹침으로 로컬 플레이어만 감지한다.
- 영역 안에서는 기존 상호작용 HUD로 좌우 화살표 안내를 띄우며, 입력은
  `UI_WaitingRoom.TryRequestLocalSkinStep`을 통해 기존 로컬 스킨 버튼 동작에 전달한다.
- 외형은 현재 `READY_PAD` 프리팹을 재사용하고 보라색 상태등으로 구분한다. 전용 옷장
  모델이 생기면 `WaitingRoomSkinChangePadBootstrap`의 생성 프리팹만 교체하면 된다.
- `SkinChangePadTests` 2건을 추가했다. Runtime/Editor C# 빌드는 오류 0이며, 요청에 따라
  Unity Test Runner와 Play Mode 상세 검증은 생략했다.

## 2026-09-16 — Ready Pad Update 기반 겹침 판정

- `ReadyPad`의 `OnTriggerEnter/Exit` 의존성을 제거했다. `Update`가 Pad Trigger들과 로컬
  플레이어 Collider들의 실제 겹침을 `Physics.ComputePenetration`으로 계산한다.
- 최초 Update도 겹침 상태를 적용하므로, Pad 밖에서 시작했는데 서버 준비 상태가 남아
  있다면 준비 해제를 요청한다. 상태가 유지되는 프레임에는 요청하지 않는다.
- `[ReadyPad]` 로그로 Collider 캐시 수, 겹침 상태 변화, 준비 요청 흐름을 확인할 수 있다.
- `ReadyPadTests`도 Trigger 메시지 직접 호출 대신 위치 이동 후 Update 판정을 검사하도록
  변경했다.
- Runtime 및 Editor C# 프로젝트 빌드는 오류 0으로 통과했다. Unity Test Runner와 실제
  Play Mode 겹침 판정은 아직 실행하지 않았다.

## 2026-09-16 — Ready Pad 수동 배치 설정

- `WaitingRoomEntryPoint` Inspector의 `Ready Pad Placement`에서 자동 배치를 끄고 Local
  Position, Yaw, Terrain 스냅 여부를 지정할 수 있다.
- 좌표는 `WillowCreekForest` 루트 기준이다. Terrain 스냅 사용 시 Local Position Y는
  지면으로부터의 오프셋이며, 지형을 찾지 못하면 기존 자동 배치로 fallback한다.
- 사용자 요청에 따라 별도 빌드·테스트·Play Mode 검증은 수행하지 않았다.

## 2026-09-16 — 대기방 Ready Pad 자동 준비 영역

- `PF_TeleportPad` 외형을 상속하고 `TeleportPad`를 제거한 `PF_ReadyPad` Variant을 추가했다.
  루트에 2.5×1.8×2.5m Trigger가 있고 `ReadyPad`는 생성 시 붙는다. `ePrefabId.READY_PAD(653)`과
  `PrefabCatalog`에 등록했다.
- `DevWaitingRoomStage`가 숲과 로컬 플레이어를 만든 뒤
  `WaitingRoomReadyPadBootstrap`을 호출한다. Bootstrap은 반경 13~17m의 평평하고 빈
  Terrain 지점을 찾아 Pad를 생성한다.
- 로컬 게스트의 첫 Collider 진입은 `SetReadyAsync(true)`, 마지막 이탈은
  `SetReadyAsync(false)`를 호출한다. 원격 Collider와 방장은 제외한다. 요청 중 경계를
  왕복하면 진행 중 요청 뒤 최종 희망 상태를 이어서 보낸다.
- `ReadyPadBuilder` 메뉴(`Tools/Waiting Room/Build Ready Pad`)도 추가했다. 향후 일반
  프리팹과 상태 발광판으로 다시 구울 수 있으며 카탈로그까지 갱신한다.
- `ReadyPadTests` 3건을 추가했다(첫 진입/마지막 이탈, 원격 무시, 부적격 사용자 무시).
  생성 C# Runtime/Editor 프로젝트 빌드는 오류 0(기존 경고 15). 프로젝트를 점유한 열린
  Unity Editor 때문에 Test Runner, 프리팹 Import 확인, Play Mode, 서버 왕복은 미실행이다.

## 2026-09-16 — 메인 맵 물길과 엄폐물 확장

- 추가 인게임 확인: 실행 중 InGameScene의 MapDressing이 WetlandTerrain을 사용하고 새 엄폐물33개가 생성된 것을 확인. 실제 Cottage 4채의 비트리거 충돌체와 신규 엄폐물 bounds 겹침0. MainMap_water_cover_ingame.png로 전체 통합 배치 렌더 확인. 사용자 Play와 플레이어 카메라는 유지하고 임시 촬영 카메라만 생성/제거했다.

- MainMapWetlandsBuilder / Tools > Main Map > Build Waterways and Dense Cover가 기존 PF_MainVillageNature에서 독립 Wetlands/PF_MainVillageWetlands 및 TerrainData를 생성하고 MapLayoutConfig.EnvironmentPrefab에 연결한다. 기반 프리팹/지형은 보존하며 재실행은 기반 원본에서 결정적으로 다시 만든다.
- 4개 굽이치는 개울(중심선 합계 약 216.5m), 수면 y=0.52m, 얕은 하상과 흙 강둑. 기존 Synty 물 ShaderGraph/청록 재질을 복제하고 유속 표현을 0.12로 조정했다. 실제 유체 시뮬레이션이나 물살에 의한 캐릭터 힘은 없다.
- 단단한 엄폐물 33개(바위/석벽/통나무)와 충돌 없는 물가 식생/작은 돌 420개 추가. 큰 엄폐물은 약 1.9~2.6m, 통나무는 1.35m. 원래 생성 식생 중 물에 잠기거나 횡단 출구를 막는 것만 파생 프리팹에서 제거.
- 기존 집/광장/랜드마크/쉼터 및 연결길을 피한다. 개울별 3개 횡단 구간은 양쪽 7m에 고정 장애물을 비워 둔다.
- 검증: Unity C# 컴파일 오류 검색 0. 단독 Play Mode 실제 CharacterController(높이1.8/반경0.35/경사45도) 스크립트 이동으로 양방향 물길 횡단 24/24, 엄폐물 Collider.Raycast 33/33 차단, 집 연결길 신규 엄폐물 침범0/기존 길 높이 변화0, 누락 스크립트0/로컬 ThirdParty 참조0. 실제 무기 발사/온라인 판정/FPS는 미검증.
- Art/references/MainMap_water_cover.png(전체), MainMap_water_cover_close.png(Play Mode 물가) 렌더 확인. 임시 검증 씬 종료 후 InGameScene 복귀 dirty=false.
- 기반 맵을 MainMapNatureBuilder/MainMapDetailBuilder로 다시 만들거나 고친 뒤에는 Wetlands 메뉴도 다시 실행해야 새 연결과 물길이 유지된다. 물가 수동 편집은 재생성 시 덮인다.

## 2026-09-16 — 최신 develop 실사 / HUD v6 잠금장치 UI 재설계

- 로컬/원격 develop 모두 4892bbd. fetch만 수행했고 merge/checkout/commit/push 없음.
  a2739a5 평가 UI, EvaluationGallery rename, d98d8e5 Humanoid 변경 확인. 기존 dirty 작업 보존.
- 연결 Unity MCP로 깨끗한 StartScene → InGameScene 오프라인 Play Mode 확인.
  기본 DoorLock 네 개는 None. 런타임에서만 다른 소유자 Padlock을 북쪽 문에 설치하고 Interact 두 번으로
  선택 안내/10키/5초 QTE를 확인했다. 플레이어 위치·카메라·시간·HUD를 진단용으로만 조정해 촬영했다.
- Morning 평가 자동 오픈, SubmitButton 이벤트로 다음 미평가, PreviousButton으로 8점 복원,
  네 점 완료 시 Day/Round 2/Card False 확인. Unity 키보드 E2E나 서버 왕복 테스트는 아님.
- Time.timeScale=1, Play Off, StartScene dirty=false 복원. 마지막 Console error 조회 0개.
- 프로토타입만 변경: HTML이 hud-v6.js/css 사용. 기존 화구 아트 그대로, 큰 황동 다이얼을 종이 메모/
  연필 밑줄/체크로 교체. 10문자·5/3초·1단계·실패 선택 복귀·G 홀드/경보·Esc를 실제 DoorLock에 맞춤.
  오프라인 네 점 완료는 다음 라운드, 온라인은 서버 대기로 구분. 탈옥 실제 진입부는 확인 못 해 시안 미추가.
- verify-hud-v6.cjs / verification-v6.json: 119개 통과, JS 오류 0. 3해상도 11상태 + 텍스트 넘침/
  실시간 타임아웃/키 반복/홀드 취소/평가 흐름 회귀. QTE/선택/720p 화구 PNG 육안 확인.
- 확인한 소스: Security/{DoorLock,QteRunner,QteSession,QteHud,SecurityRules,eQteKey},
  UI_MorningReview, MorningReviewStage, PhaseController, PlayerCameraController 및 최신 diff.
  README에 각 소스 대응·촬영 조건·현재/과거 검증을 분리. 이미지 unity-v6-*는 오늘, v5는 전날 자료.
- 변경 파일: Art/UI/Prototypes/InGameHUD/{ingame-hud-prototype.html,hud-v6.js,hud-v6.css,
  verify-hud.cjs,verify-hud-v6.cjs,verification-v6.json,README.md,새 PNG들}, Dev 상태 문서 3개.
- 다음 구현 시: 규칙은 재사용하고 UI만 Runner/Session/선택 상태에 연결. HTML 성공은 uGUI 교체 완료가 아님.
  Esc 단일 소비/커서 소유, 실제 온라인 평가 확정, 보강 그림 면 가림은 별도 검증 필요.

## 2026-09-15 — Unity 실사 기반 HUD v5 및 최신 develop 평가 UI 반영

- 사용자가 승인한 팔레트/붓 UI는 유지하고 별도 가로 화판·F→준비 완료 가정을 제거했다.
  현재 월드 세로 이젤의 투영 위치에만 HTML 붓질을 허용하고 F는 편집 종료/재진입으로 수정했다.
- Unity MCP에서 현재 HEAD f43e3d1의 InGameScene 오프라인 Play Mode를 확인했다.
  소유 PaintingStation_4의 Interact 전후 IsPainting/IsReady와 캔버스 잔존을 관찰했다.
  기존 1인칭 카메라 FOV 85에서 모서리 투영 좌표를 읽어 HTML에 사용했다.
- 촬영용 플레이어 위치/시간 고정과 HUD 숨김은 런타임에서만 수행했다. Night 중간 시각과
  Morning 진입 시점 캡처도 확보했다. 저장 없이 Play Mode 종료/StartScene 복귀, Console error 0.
- 사용자 요청으로 git fetch origin develop을 수행했다. 원격은 588d66a(a2739a5 평가 디버그 UI 병합),
  현재 로컬 HEAD는 f43e3d1이다. 기존 dirty 작업을 보존하려고 pull/merge하지 않았다.
- 원격 UI_MorningReview/MorningReviewStage/EvaluationDebugToggle/MorningReviewUITests를 확인해
  평가 자동 오픈·최대 4점 좌우 이동·등록 후 다음 미평가·완료 후 수정·끝 버튼 상태를 HTML에 반영했다.
  최신 원격 평가 UI는 현재 Unity에 미로드이므로 Unity 실행 검증과 혼동하지 말 것.
- Chrome 3해상도 10상태 및 입력 검사 92개 통과. 결과: Art/UI/Prototypes/InGameHUD/verification-v5.json.
  README에 실제 캡처 조건/원격 버전/제안과 미검증 경계를 기록했다. v4 JSON/PNG는 과거 이력이다.
- 코드에서 추가 확인: OpenAsync는 편집 권한 왕복이 아닌 CanDraw 즉시 검사, 색 선택은 지우개 해제,
  밤 보강/훼손은 동일 CanvasPainter 사용(Sabotage 지우개 제한). UI 프로토타입 외 런타임 변경 없음.
- 후속: 최신 develop을 팀 절차로 통합한 후 평가 UI Play Mode 검증. 집 내부 보강 촬영에서 관찰된
  이젤/가구의 그림 면 가림은 원인 미확정이며 별도 확인 필요. 상세 근거 이미지/한계는 README 참조.

## 2026-09-15 — 인게임 HUD v4 자체 점검 및 플레이 흐름 시안

- `Art/UI/Prototypes/InGameHUD/`의 HTML을 CSS/JS 분리형으로 갱신했다. 낮 탐색·그리기·준비,
  밤 탐색·운반·QTE, 아침 탐색·평가, 결과·결투의 10개 상태를 제공한다.
- `INGAME_UI.md`, 첨부 리뷰, DrawingConfig/CanvasPainter/PaintingEasel,
  PlayerInteractor/PlayerActionGate/UI_WeaponCooldown, ReviewStand/UI_MorningReview,
  QteHud를 대조했다. F 시작·종료, 실제 8색 순서·B/X/휠/Ctrl+Z, 조준 조건,
  탄약/재장전과 쿨다운의 구분, 운반 중 장비 차단을 시안에 반영했다.
- 실제 선 그리기·되돌리기, QTE 실패/성공·단계, 익명 4슬롯 평가 등록/수정 동작을 추가했다.
  목재/종이 테마를 밤에도 유지하고 QTE는 놋쇠로 통일했다. PNG를 다시 렌더했다.
- Chrome + Playwright `verify-hud.cjs`: 10개 상태 × 3개 16:9 해상도, 입력·상태·경계·주요 패널
  겹침 등 116개 assertion 통과, JS 오류 0. `verification-v4.json`과 README에 범위를 기록했다.
  720p 그리기, 평가, 긴 주제/경보 PNG를 육안 확인했다.
- 런타임 C#/씬/프리팹 및 원본 UI 명세·리뷰는 미변경. Unity Play Mode 신규 검증 없음.
  야간은 기존 낮 캡처의 색조 시뮬레이션, 배경은 잔여 OnGUI 제거용 CSS 확대(1.43배)다.
  집중형 화판·좌상단 토큰·준비 카드·표시 제한은 제안이며 아직 명세에 확정하지 않았다.
- 후속: 실제 야간 캡처·광원/효과 검증, 시안 채택 범위 합의 후 기존 uGUI/입력 서비스에 연결.
  설정/Esc, 실제 컷신·최종 결과, 네트워크 오류·피격/기절 등은 완료 범위가 아니다.

## 2026-09-15 — 인게임 HUD 리뷰 반영, 그리기 팔레트 v3

- `REVIEW_2026-09-15.md`의 팔레트·폰트·배율·상단 겹침 지적을 실제 코드와 대조했다.
  리뷰가 지목한 `HeritageCare.ttf`는 없고 실제 파일은 Regular/Bold 두 개라 그 경로로 연결했다.
- 팔레트는 실제 `DrawingConfig`의 8색 순서와 `CanvasPainter`의 B 브러시 순환, X 지우개,
  휠 연속 굵기, Ctrl+Z 입력을 반영했다. `nth-of-type` 좌표 버그를 없애고 색별 좌표를 독립시켰다.
- 목재 화구판 아래 종이 도구 선반을 붙여 안내가 월드 위에 뜨지 않게 했다. HTML에서 색,
  브러시 종류, 지우개, 굵기 조작이 가능하다. 좌측 42px 안전영역 안에 배치했다.
- UI 루트를 1920×1080 단일 좌표계로 만들고 뷰포트에 균등 배율해 16:9 Unity CanvasScaler와
  1280=0.667, 1920=1.0, 2560=1.333이 같아졌다. PNG 5종을 모두 다시 렌더했다.
- 상단은 flex 세로 흐름으로 바꿔 긴 주제가 2줄이 되어도 경보가 밀린다. 라운드 주제를
  페이즈 간 고정하고 QTE 문구를 실제 의미인 ‘잠금장치 해제’로 수정했다.
- 런타임 C#, 프리팹, `INGAME_UI.md`는 변경하지 않았다. 진행 토큰 위치나 알림 체계처럼
  팀 합의가 필요한 리뷰 항목은 프로토타입에서 임의 확정하지 않았다.

## 2026-09-15 — 평가 UI에서 라운드 그림 최대 4개 넘기기

- `MorningReviewStage.Open`이 전시를 만든 직후 평가 카드를 자동으로 연다.
- 카드는 전시장과 동일한 결정적 순서의 `PaintingReview` 목록을 받고, 좌우 버튼으로
  최대 네 점을 이동한다. 전시장 E 상호작용은 선택한 그림의 인덱스로 같은 카드를 연다.
- 그림별 등록값은 `PaintingReview`에 그대로 남고, 등록 후 다음 미평가 그림으로 이동한다.
  모두 등록하면 오프라인만 기존처럼 다음 페이즈로 진행하고 온라인은 서버 페이즈를 기다린다.
- 구형 프리팹에는 버튼이 없으므로 `UI_MorningReview.OnInitialize`가 제출 버튼 표현을
  복제해 `PreviousButton`과 `NextButton`을 만든 뒤 enum 바인딩한다.
- Editor/Development Build에서 F3으로 평가 카드를 토글한다. 이미 준비된
  `CurrentRoundPaintings`만 읽으며 그림·평가 목록·전시장을 만들거나 갱신하지 않는다.
  현재 평가 그림이 없으면 UI를 열지 않고 경고만 남긴다.
- `MorningReviewUITests` 2건을 추가했다. Runtime 및 Editor C# 프로젝트 빌드는 오류 0.
  기존 경고 15건은 남아 있다. 열린 Unity 인스턴스 때문에 Test Runner·Play Mode·실제
  멀티플레이 검증은 하지 못했다.

## 2026-09-15 — 연습용 이젤의 라운드 그림 혼입 차단

- 개울 숲의 `CreekEasel_0..3`은 자유 연습용이며 매치 그림을 생성하지 않는다.
- `PhaseController`의 이젤 순회는 `ParticipatesInMatch`인 정식 이젤만 처리한다.
- 완성 그림 생성은 실제 `MatchParticipant` 소유자만 허용하고, 소유자당 한 점으로 막는다.
- 라운드 귀속은 정식 이젤의 생성 결과에 즉시 부여한다. 미지정 그림을 일괄적으로 현재
  라운드에 넣던 경로는 제거했다.
- `MatchDirector.LockOwnership`은 현재 라운드와 참가자 여부를 재검사하고 창작자별 후보를
  한 점으로 정규화한다. 중복 후보에서는 네트워크 캔버스 연결 작품을 우선한다.
- 라운드 불일치·비참가자·동일 창작자 중복을 함께 넣는 회귀 테스트를 추가했다.
- 생성 csproj 기반 빌드는 NuGet 설정 접근 승인이 거절되어 실행하지 못했다. Unity Play
  Mode와 실제 멀티플레이 검증은 아직 필요하다.

## 2026-09-15 — 라운드별 그림 보관

- 라운드 종료 기준을 Dawn→EvaluateResult 진입이 아니라 EvaluateResult 종료로 옮겼다.
- 완료 그림은 Destroy하지 않고 비활성 보관하며, `MatchDirector.PaintingArchive`가 라운드별
  평가 정보와 실제 `Painting` 참조를 유지한다.
- `Painting.ShowArchived`/`HideArchived`로 과거 우수작을 읽기 전용 재전시할 수 있다.
- 보관 그림을 다시 활성화해도 현재 라운드 평가·생성·네트워크 매칭에는 섞이지 않는다.
- 다음 낮의 빈 캔버스 생성 시 전 라운드 네트워크 스트로크 사본을 한 번 초기화한다.
- 평가 기둥은 하단 네 슬롯만 그림에 사용한다. 현재 라운드 번호 필터를 소유권 잠금·그림
  생성·집 배치에 적용했고, 입력이 4개를 넘더라도 상단 장식 영역에는 배치하지 않는다.
- 4개 제한이 이전 그림을 먼저 남겨 현재 그림 이동 호출을 잘라내던 회귀를 수정했다.
  `PaintingReview`에 라운드를 스냅샷하고, 기둥에서 현재 라운드만 고른 뒤 제한·셔플한다.
  각 하단 슬롯의 실제 `round/paintingId/canvasId`는 Console 로그로 확인할 수 있다.
- 4명×3라운드=12개 보관 및 과거 그림 재전시 격리 회귀 테스트를 추가했다. 요청에 따라
  테스트 실행과 빌드는 생략했다.



## 2026-09-15 — "모른다"를 기본값으로 돌려주지 말 것

- `RoomCharacterResolver.ForEntity` 가 답을 모를 때도 `Fallback` 을 돌려줬다. 값을 쓰는
  쪽(`_prefabs.Create`)에는 맞는 동작이지만, **비교하는 쪽**에는 독이다.
  `HostAuthorityCharacterSpawner.Update` 가 매 프레임 `!= 서 있는 것` 으로 교체를
  판정하므로, 명단이 잠시 비면 멀쩡한 캐릭터를 갈아끼운다.
- 분리했다 — `TryForEntity(out)` 는 **답할 수 있을 때만** true, `ShouldReplace` 는
  **확실히 다를 때만** true. 값을 쓰는 곳은 `ForEntity` 를 그대로 쓰면 된다.
- **판정 주기가 짧을수록 위험하다.** 스포너는 매 프레임이라 명단이 한 프레임만 비어도
  깜빡인다. 브릿지는 `Room.Changed` 때만이라 덜하지만 퇴장 순간 같은 오판을 했다.
- 스킨 0 을 고른 사람은 `Fallback` 과 값이 같아 증상이 없다. **재현하려면 다른 스킨을
  고른 뒤 씬을 전환하거나 퇴장해야 한다.** 기본값과 같은 값으로 테스트하면 안 보인다.

## 2026-09-15 — 대기방 화판·거울 누락

- **지형을 옮길 때 그 위에 놓이는 것들도 같이 옮겼는지 확인할 것.** !164 에서 개울 숲을
  대기방으로 가져오면서 `CreekForestLoungeBootstrap` 호출을 빠뜨렸다. 그 Bootstrap 은
  숲 위에 화판 4개·거울 4개를 앉히는 것이고, 호출이 `InGameEntryPoint` 한 곳에만 있었다.
- 인게임과 **같은 Bootstrap·같은 인자**를 쓴다. 두 벌로 나누면 한쪽만 고쳐져 어긋난다.
- `WaitingYardConfig` 는 양쪽 다 비워 두고 기본값을 쓴다(`InGameScene` 도 `fileID: 0`).
  거울이 맡을 캐릭터 목록과 두 링 반지름이 그 안에 있으므로, 바꾸려면 **에셋 하나만**
  만들어 양쪽 씬에 같이 물리면 된다.
- 배치 보정은 Bootstrap 이 한다 — 숲은 개울과 비탈이 있어 링 좌표를 그대로 쓰면 물에
  잠기거나 뜬다. 스폰 자리 탐색과 같은 방식이라 따로 손댈 것이 없다.

## 2026-09-15 — 추격/숨기용 공간 보강 (Codex)

- 사용자: 술래잡기 요소에 비해 맵이 부족함. 장식 위주 배치에서 시야차단/양측탈출 보강.
- MainMapDetailBuilder.ApplyChaseCover와 생성 연동. 쉼터/유적4곳 엇갈린 돌담24개,
  집 측면 돌담16개. 기존 Synty StoneWall 재사용. 주요 길/현관은 비워 둔다.
- 실제 CC 검사에서 탈출 실패2곳은 기존 Terrain 급경사(약46~49도)가 원인.
  은신처 반경8m 바닥을 평탄화하고12m까지 섞어 해소. 생성 바위/나무도 탈출 공간에서 정리.
  나머지 식생은 수정 지면으로 높이 보정. 원본 대기실 Terrain은 수정하지 않는다.
- 최종 Play 독립 환경: 양측 탈출8/8(grounded), 돌담 시선 차단4/4, 주동선 침범0,
  Console0. 실제 게임 재미/술래 승률/멀티플레이는 미측정. MainMap_chase_cover.png 참고.


## 2026-09-15 — 대기방 상시 마우스 카메라 회전

- 대기방은 채팅·준비 UI 때문에 `PlayerCameraController.SuppressCursorLock`을 계속 켜며,
  기존 컨트롤러는 이 상태에서 마우스 입력을 전부 무시했다.
- 처음 적용했던 우클릭 홀드 방식은 불편하다는 피드백에 따라 제거했다.
  `PlayerCameraController.SetLookWhileCursorFree(true)`를 대기방 카메라에만 적용해,
  커서 표시·잠금 및 마우스 버튼 상태와 관계없이 기존 yaw/pitch 회전을 수행한다.
- 대기방 커서는 종전처럼 항상 표시되고 잠기지 않으므로 준비·채팅 UI도 그대로 조작한다.
- 대기방 `PlayerInputReader`와 카메라에도 `SettingsService`를 연결해 저장된 키 바인딩,
  마우스 감도와 FOV를 적용한다.
- `git diff --check`는 통과했다. Unity 프로젝트가 열린 상태였고 별도 `dotnet build`는
  NuGet 사용자 설정 읽기 권한이 허용되지 않아 실행하지 못했다. Play Mode 수동 확인이 필요하다.

## 2026-09-14 — 인게임 HUD 프로토타입 v2, 게임 UI 레퍼런스 반영

- 1차 시안이 큰 사각 카드 중심이라 웹 대시보드처럼 보이는 문제를 다시 검토했다.
- Overcooked 2의 가장자리 고정 토큰, Among Us의 순간 경보, Party Animals의 짧은 경기 배지,
  Passpartout 2의 물리 화구 UI를 참고했다. 그래픽은 복제하지 않고 정보 구조만 프로젝트의
  목재·종이·크레용 테마로 번역했다.
- 상단은 382px 페이즈 문장+타이머와 한 줄 주제표만 남기고, 진행은 좌상단 4인 토큰,
  사건은 단일 붉은 경보+`×N`, 팔레트는 비정형 화구, QTE는 잠금 다이얼로 교체했다.
  QTE가 켜지면 일반 `F` 프롬프트는 숨긴다.
- `Client/Art/UI/Prototypes/InGameHUD/`의 HTML, 1920×1080 3종과 1280×720·2560×1440
  검증 PNG, README를 갱신했다. 런타임 C#/Unity 프리팹은 변경하지 않았다.

## 2026-09-14 — 인게임 OnGUI HUD 개선 시각 프로토타입

- `Client/Docs/UI/INGAME_UI.md`의 배치 명세와 실제 런타임 `OnGUI` 7개를 대조하고,
  Unity 6000.3.22f1 `InGameScene`을 직접 Play Mode로 실행해 현재 화면을 캡처했다.
- 실제 캡처에서 상단 420px IMGUI 정보가 1920×1080에서도 작고 대비가 낮은 것을 확인했다.
  소스상 페이즈/주제/진행(y=10/54/86)과 Toast(y=62)의 겹침도 다시 확인했다.
- `Client/Art/UI/Prototypes/InGameHUD/`에 인터랙티브 HTML과 낮/밤 QTE/아침 PNG,
  1280×720·2560×1440 검증 렌더, Unity 기준 캡처를 추가했다. 목재→종이→크레용 띠의
  위계, 상단 단일 세로 스택, 하단 QTE, 좌측 팔레트/좌하단 도구 영역을 제안한다.
- Play Mode 캡처 직후 Console error/warning 0. HTML 렌더에서 세 해상도의 잘림·상단 겹침
  없음 확인. **uGUI 프리팹과 런타임 C#은 변경하지 않았으며 구현 완료가 아니다.**
- 확인한 주요 파일: `INGAME_UI.md`, `UI_DEVELOPMENT_RULES.md`, 디자인 킷 v11,
  `PhaseController.cs`, `ToastPresenter.cs`, `QteHud.cs`, `DrawingHud.cs`, `CanvasPainter.cs`.








## 2026-09-15 — 방 코드 입장이 안 되던 두 원인

- **"목록에 없을 때만 조회"는 틀린 최적화였다.** 서버 왕복을 아끼려고 그렇게 짰는데,
  공개방은 목록에 이미 있어서 코드를 넣어도 필터링만 되고 입장은 안 됐다. 사용자가
  기대하는 것은 "코드를 넣으면 들어간다"다. 지금은 코드가 유효하면 **항상 입장 경로**로
  가고, 목록에 있으면 그 요약을 재사용해 서버 왕복만 아낀다.
- **`async void` 에 `finally` 로 공유 상태를 치우지 말 것.** `JoinRoom(...)` 호출은 첫
  `await` 에서 바로 돌아오므로, 호출부의 `finally` 는 **JoinRoom 이 이미 설치한**
  `_loginCancellation` 을 파괴한다. 넘긴 뒤에는 `return` 으로 빠져나가고 토큰을 다시
  건드리지 않는다.
- 대신 **모든 이른 return 경로에서 토큰을 직접 치워야 한다.** `finally` 를 없앤 자리에
  실패 분기가 그냥 `return` 하면 `_loginCancellation` 이 남아 다음 조회가 막힌다.
  고치다가 새로 만들 뻔한 버그다.
- 증상 판별에 **클라이언트 `Player.log` 가 결정적이었다**
  (`%USERPROFILE%\AppData\LocalLow\DefaultCompany\My project\Player.log`).
  방 코드 관련 로그가 한 줄도 없어서 "조회 자체가 안 나갔다"가 바로 드러났다.
  서버 로그만 보면 "안 왔다"까지밖에 모른다.

## 2026-09-14 — 방 번호 입장 제거, 코드 전용

- 방 번호(`RoomIdentifier`)로 입장하는 경로를 뺐다. **연속된 값이라 찍어서 들어갈 수
  있다** — 로그만 봐도 `room_id=7, 9, 11, 12, 13…` 처럼 작은 수가 이어진다.
- 방 코드는 `RoomManager::AllocateRoomCodeLocked` 가 100000~999999 중 무작위로 뽑고
  방이 사라지면 회수한다. 입장 수단은 이쪽만 남긴다.
- 되돌린 범위는 입력 판정과 핸들러뿐이다. 1024/1025 코덱, `FindRoomByCodeAsync`,
  `PasswordRequired` 시 비밀번호 창을 여는 흐름은 그대로 둔다.
- 다시 넓힐 일이 있으면 **입장 자체를 열지 말고** 목록에서 고르게 하는 쪽을 먼저
  검토할 것.

## 2026-09-14 — 방 번호 입장 (코드 입장 후속)

- 직전 작업(1024 코드 조회)은 **6자리만** 코드로 인정했다. 사용자가 로그에서 본
  `room_id` 를 치면 `RoomCodes.IsValid` 를 통과하지 못해 제목 검색으로 빠지고, 화면에는
  "찾지 못했습니다" 만 떴다. **두 번호가 다른 값이라는 것이 드러나지 않는 UI** 였다.
- 이제 `UI_RoomJoin` 은 양수면 무조건 `RoomNumberSubmitted` 로 넘기고, 코드인지 번호인지
  판단은 방 서비스를 쥔 `MainMenuEntryPoint` 가 한다. 6자리 → 코드 조회 → 실패 시 번호로
  재시도 → 그래도 없으면 서버가 `RoomNotFound`.
- **범위로 미리 재단하지 말 것.** 방이 많아지면 `RoomIdentifier` 도 6자리가 된다.
- 이 경로는 MonoBehaviour 핸들러라 EditMode 로 직접 덮지 못했다. 실제 서버 왕복 확인이
  필요하다.

## 2026-09-14 — 퇴장 후 시계 probe 가 멈추지 않던 문제

- 증상: 서버 로그에 `[host_authority] [event:host_clock_binding_rejected] packet_id=2505`
  가 **1초 간격으로 무한히** 쌓인다. 방이 삭제된 뒤에도, 클라이언트가 재접속해
  엔드포인트가 바뀐 뒤에도 계속된다(실측 90초에 88건).
- 원인: `HostAuthoritySession` 은 **`IRoomService` 참조가 없었다.** `IsSimulating` 은
  2601 로만 꺼지는데 2601 은 **방에 브로드캐스트**라 이미 나간 사람에게는 오지 않는다.
  세션은 `GameInstance.cs:172` 가 매 프레임 `Tick()` 하는 앱 수준 객체라 씬·재접속을
  넘어 살아남는다.
- 2000 은 왜 멈췄나: 입력을 보내는 `HostAuthorityWorldBridge`·`HostAuthorityLocalCharacter`
  는 씬 오브젝트라 씬과 함께 죽는다. 앱 수준에서 나가는 것은 2505 뿐이었다.
- 고친 방식: 생성자 **맨 뒤**에 `IRoomService room = null` 을 붙여 기존 호출부와 테스트를
  깨지 않고, `Room.Exited` 에서 `World`·`SelfEntityIdentifier`·시간축을 비운 뒤
  `WorldChanged` 를 쏴 권위 브릿지도 같은 경로로 정리되게 했다.
  `AppCompositionRoot` 는 `room`(45줄)이 `hostSession`(62줄)보다 먼저 만들어져 그대로 넘긴다.
- 서버는 정상이었다. 바인딩 없는 엔드포인트의 패킷을 거부하는 것이 맞고, 거부를
  응답으로 알려주지 않으므로 **클라이언트가 보내기 전에 멈추는 것**이 유일한 해법이다.
- 미검증: 실제 서버에 붙어 퇴장 후 경고가 멎는지. EditMode 로만 확인했다.

## 2026-09-14 — 방 코드로 방 찾아 입장

- **서버에는 이미 있었다.** 1024/1025 핸들러와 `RoomManager::FindRoomByCode`, 코드 발급
  (100000~999999)까지 `6258fc6` 로 들어와 있었고 클라이언트 코덱만 없었다.
  `PACKET_SPEC.md` 에도 빠져 있어 이번에 함께 적었다.
- **1024 는 찾기만 한다.** 응답은 `RoomIdentifier` 뿐이라 제목도 비공개 여부도 없다.
  입장은 그 번호로 1005 를 따로 보내야 한다. 그래서 비공개 방은 미리 물어볼 수 없고,
  입장 시도 후 `PasswordRequired` 를 받으면 그때 비밀번호 창을 연다.
- 코드 칸의 기존 동작(목록 로컬 필터, 숫자가 아니면 제목 검색)은 그대로 두었다. 서버
  조회는 **로컬에서 못 찾았을 때만** 나간다 — 목록에 있는 방까지 왕복시킬 이유가 없다.
- **wire 헤더는 TCP 4바이트다**(`PacketHeader.Size == 4`, 서버 `TCPPacketHeader` 도 4).
  그런데 `PACKET_SPEC.md` §1.1 은 아직 "8바이트 헤더 + `sequence`" 로 적혀 있다.
  **§1.1 이 낡았다.** 이번에는 1024/1025 표만 추가하고 §1.1 은 건드리지 않았다 —
  공통 규약이라 팀 합의가 필요하다. `PacketGoldenTests.헤더는_8바이트이고...` 라는
  테스트 이름도 실제로는 4를 단언하고 있어 같이 정리해야 한다.
- 미검증: 실제 서버와의 왕복(코드로 찾아 들어가기), 비공개 방 비밀번호 흐름, 빌드.

## 2026-09-14 — 방 스킨으로 캐릭터 고르기

- 스킨 번호는 **서버가 검증하지 않는다.** `Player::m_skinIdentifier` 에 담아 1023 으로
  중계할 뿐이라 어떤 `uint32` 든 온다. 의미는 전적으로 클라이언트가 정하고, 표 밖의
  번호는 `CharacterSkinCatalog` 에서 0번으로 접는다. 패킷과 서버는 건드리지 않았다.
- **캐릭터를 만드는 곳이 세 곳이다.** `DevWaitingRoomStage`(로컬),
  `HostAuthorityWorldBridge`(권위 actor), `HostAuthorityCharacterSpawner`(원격 표시용).
  인게임까지 넷이 같은 `RoomCharacterResolver` 를 봐야 한다 — 한 곳만 빠지면 같은 사람이
  화면마다 다른 모습이 된다. 해석기를 새로 만들 때 fallback 을 그 씬의 기존 캐릭터로
  주면 표가 없어도 예전 동작이 된다.
- 표 **순서가 스킨 번호**다. 중간 삽입 금지, 새 캐릭터는 뒤에 붙일 것.
- 스킨 교체 반영 경로가 둘로 갈린다. 게스트는 스포너 `Update` 의 매 프레임 대조가
  잡고, 호스트는 `_room.Changed` 에서 권위 actor 를 내렸다 다시 등록한다(퇴장 때 쓰는
  경로 재사용). **자기 캐릭터는 어느 쪽도 즉시 갈아끼우지 않는다** — 카메라 타깃·입력
  리더·`HostAuthorityLocalCharacter` 바인딩을 다시 엮어야 해서 남겨 두었다.
- 인게임은 로컬 캐릭터에 **풀**을 쓴다(`_poolScope.Rent`). 해석된 프리팹이 풀에 없으면
  그 자리에서 등록한다 — 기존에 "다른 캐릭터를 고르면 등록한다"는 코드가 이미 있었다.
- 미검증: 실제 방에서 두 명 이상이 서로 다른 스킨으로 들어가 보는 Play, 네트워크 왕복,
  빌드. 서버가 필요해 이번에 돌리지 못했다.

## 2026-09-14 — 개울 숲 대기방 연결

- 대기방 자산은 이미 구워져 있었고 배선만 없었다. `PF_CreekWaitingRoom`,
  `CreekFallRecovery`, 산/투명벽, `WaitingDaySky` 는 그대로 쓰고 코드에서 호출만 붙였다.
  `WillowCreekBootstrap.EnsureBuilt` 가 `layout.EnvironmentPrefab` 을 우선 쓰므로
  배치표만 넘기면 구운 프리팹이 선다.
- `DevWaitingRoomStage` 의 조립 순서를 바꿨다. 개울 지형을 **먼저** 세우고 큐브 바닥은
  그 다음에 본다. 순서를 되돌리면 평평한 판이 개울과 비탈을 덮는다.
- 스폰이 이 작업의 핵심이었다. 개울이 원점을 가로지르는데 기존
  `NetworkCharacterSpawner.DefaultSpawnPoint` 는 원점 반경 3m 링 y=0 이다. 실측하니
  slot 0 은 경사 33도 둑, slot 2 는 `SM_Rock_Pile_02` 위 경사 66도였다.
- 고친 뒤에도 **세 경로가 같은 함수를 써야 한다.** 로컬 캐릭터,
  `HostAuthorityCharacterSpawner`, 그리고 `HostAuthorityWorldBridge` 의 권위 actor.
  브릿지는 스폰 자리를 받지 못했기에 `Func<int,Vector3>` 주입을 추가했다(미지정 시 기존
  원점 링 유지 — InGame 은 영향 없음).
- 탐색 조건은 실측값이다. 물 표면은 y=-1.2 평면 40x40, 복귀 평지 지면은 y=0.
  높이 밴드 0.6m 는 개울 바닥(약 -0.96m)을 걸러내려고 정했다. 조건을 느슨하게 하면
  물길 안에 선다.
- `PredictiveCharacterMotor`(게스트 예측)에는 낙하 복구가 없다. 복구는 호스트
  `CharacterMotor` 가 하고 확정 위치로 게스트가 재조정되는 구조다. 이 작업에서 바꾸지
  않았다.
- 미검증: 실제 방 입장 Play, 멀티 참가자 스폰 분산, 네트워크 왕복, 빌드.
  서버가 필요해 이번에 돌리지 못했다.
- **대기실과 인게임이 서로 다른 캐릭터를 들고 있었다.** `WaitingRoomScene` 은 100
  (UnityChanPlayer), `InGameScene` 은 107(`PF_PigPlayer`). 대기실을 107 로 맞췄다.
  두 씬이 선택을 각자 직렬화하고 있어 **또 어긋날 수 있다.** 한쪽을 바꾸면 다른 쪽도
  바꿔야 한다는 것을 `WaitingRoomEntryPoint` 툴팁에 적어 두었지만, 제대로 고치려면
  공용 설정 에셋 한 곳에서 읽게 해야 한다(미실시 — 팀 합의 필요).
- 방 스킨 id 는 `PlayerSkinChangeNotification` 으로 흐르고 `UI_WaitingRoomPlayerRow`
  까지 가지만, **어디서도 프리팹을 고르지 않는다.** 참가자별 캐릭터를 하려면 여기부터
  이어야 한다.

## 2026-09-14 — 중앙 문틈 및 수동 개폐 수정

- MainHouseBuilder가 문짝의 중앙 기둥 여백을 채우고, 문짝별 실제 사용 삼각형 경계로
  BoxCollider를 굽는다. 분리 메시에는 건물 전체의 미사용 정점이 남아 있으므로
  전체 vertices bounds를 충돌로 쓰지 않는다.
- 중앙 DoorLockAnchor를 프리팹에 포함. 기존 부트스트랩 잠금 설정과 E 열기/닫기 사용.
  HouseDoor._manualInteraction은 이 주택에만 true, 기존 환경 자동문은 유지.
- Play 독립 프리팹4개 회전 테스트: 닫힘 충돌z-4.02, E 호출 후 실내z1.70 통과,
  재호출 후 다시 차단. 양문±85도, 안팎 범위/잠금/Console0 확인.
  실제 키 입력/멀티플레이 미검증. 임시 테스트 오브젝트는 제거.

## 2026-09-14 — 오두막 데크 제거, 계단 없는 주택 (Codex)

- 후속 요청: 계단 없이 오두막보다 예쁜 실제 주택 느낌.
- MainHouseBuilder에서 원본 Body의 데크/계단/난간/하부 받침 삼각형 제거.
  기존 넓은 건물과 실내를1.2m 내려 새 바닥/평평한 현관 테라스로 연결했다.
  크림색 외벽, 코너 마감/돌 기단 추가. 창가 꽃과 현관 차양 유지.
  네 집 공통 프리팹/GUID 유지. 배달 존z-5.8 및 깃대y6.7로 높이 변경 반영.
- Play Mode 실제 UnityChan CC(1.65/0.3/step0.3)로 네 집 외부→실내 끝→외부
  왕복 및 grounded 확인. Console error/warning0. 네트워크/빌드 미실시.
- 최신 화면 `Art/references/MainHouse_ground_in_map.png`. 이전 MainHouse 사진은 과거 상태.

## 2026-09-14 — 기존 집을 참고한 메인 맵 확장 주택 (Codex)

- 요청: 기존 집 분위기를 참고한 더 넓고 예쁜 집 하나를 메인 맵 네 곳에 적용.
- 추가: `Tools/Editor/MainHouseBuilder.cs`, `Drawing/Prefabs/MainHouse/` 프리팹/메시/재질.
  원본 Big Cabin을 참조해 건축 메시만 X1.35/Z1.25로 굽고 가구는 위치만 확장.
  기존 넓은 입구 메시와 원본 재질/가구/Synty 꽃을 재사용했다. 차양/기둥/브레이스,
  창가 꽃 상자, 테라스 의자와 세이지 지붕을 추가. 공용 원본/지하 마을은 그대로다.
- 카탈로그641을 새 프리팹에 연결. grass HouseClearance8→12m.
  DrawingSliceBootstrap의 전역 House 검사 세 곳을 메인 Cottage 이름 검사로 수정:
  지하 장식용 집이 이미 있으면 메인 네 집이 아예 생성되지 않던 문제를 해결.
- 검증: Play Mode 동서남북 네 채 자동 생성/동일 크기16.20×7.50×17.21m 확인.
  실제 UnityChan CharacterController 값으로 각 집 계단→실내 z4.5→바깥 z-10.5 왕복.
  그림 슬롯은 새 이젤 위치(-4.16,2.31,0.26), 문2개, 누락 스크립트/비공개 의존성0.
  Console error/warning0. 수동 키보드 플레이, 네트워크 및 빌드는 미검증.
- 주의: 원본 건축 메시에는 안팎 면이 있어 RecalculateNormals는 상쇄된0 법선을 만든다.
  원본 법선을 역스케일로 보정해 보존한다. 생성기는 원본에서 다시 굽기 때문에
  새 프리팹 수동 편집 후 재실행하면 편집을 덮는다. 수정은 생성기에도 반영할 것.
- 시작 시 있던 폰트/RP 설정 변경과 작업 도중 추가된 별도 동물 에셋은 건드리지 않았다.

## 2026-09-14 — 주어진 에셋과 기존 숲 분위기에 맞춘 산 교체 (Codex)

- 요청: 직접 만든 산이 환경과 어울리지 않으므로 사용자가 제공한 에셋 활용.
- 확인: 최신 현황/인계, git 상태/로그, 활성 씬/Console, 생성기 전체 산 구간,
  ThirdPartyUsed의 Mountain_01/03, Boulder_01, Cluster_Large_01 프리팹/메시/재질,
  기존 숲의 Reference_LavenderCliff 사용 상태와 실제 크기. 원본 에셋은 수정하지 않음.
- 변경: CreekWaitingEnvironmentBuilder.BuildMountains를 에셋 조립으로 교체하고
  RefineMountains로 PF_CreekWaitingRoom의 산 계층만 갱신. 산24/기슭 바위40개,
  높이·회전·폭을 달리하고 기존 숲 절벽의 재질을 재사용. 직접 만든 산 메시 Renderer/Collider 제거.
  예전 메시/전용 재질 파일은 보존하지만 현재 프리팹에서는 사용하지 않는다.
- 안전: 에셋 MeshCollider와 정상 투명벽64개. 정상 경계는 반경30m, 바닥-10/상단75m.
  낮 조명/복귀/기존 내부 환경은 보존. 새 ThirdParty 반출/패키지 추가 없음.
- 검증: Play Mode 산기슭 y=2 충돌 raycast360/360, 정상벽 y=20 raycast360/360,
  CharacterController y=21에서 16방향 이동 시도 모두 차단. 누락 스크립트/재질 0,
  private ThirdParty 의존성0, Console error0. Art/references/WaitingForest_asset_mountains.png
  SRP 렌더 육안 확인. 실제 키 입력/멀티플레이/빌드는 미검증. Play Mode 종료.

## 2026-09-14 — 자연스러운 산 사면과 정상 투명벽 (Codex)

- 요청: 기존 산을 덜 어색하게 다듬고 꼭대기에서 넘어가지 못하도록 투명벽 추가.
- 확인: 최신 현황/인계/프리팹 규칙, git 상태/로그, 활성 InGameScene/Console,
  CreekWaitingEnvironmentBuilder 전체 산 생성부, MountainStone/프리팹 참조,
  FallRecoveryZone 및 LocalDaylightZone. 기존 관련 없는 폰트 변경 보존.
- 변경: 생성기 산 메시를 9단/64분할로 변경, 주기적으로 이어지는 비대칭 높이/폭과
  작은 사면 굴곡 추가. MountainFoothill/Lichen/Rock 재질 3개 및 meta 생성.
  ContinuousMountains 메시와 PF_CreekWaitingRoom의 산 계층만 Editor로 갱신했다.
  내부 식생/화판/거울 배치를 다시 생성하지 않도록 RefineMountains 메뉴를 추가했다.
- 정상 경계: Summit_Invisible_Barrier 아래 RidgeGuard_00~63. 각 능선 구간을 따라
  회전한 BoxCollider가 0.8m 여유로 겹친다. 바닥은 양끝 능선 최소 높이보다 3m 아래,
  상단은 로컬 y=75m. 렌더러 없음. 복귀/낮 조명 컴포넌트 유지 확인.
- 검증: Play Mode 로컬 y=20에서 벽 raycast 360/360. 캐릭터를 y=21, 능선 안쪽에 놓고
  16방향으로 각각 18m 이동 시도 → 16/16 차단. Console error 0, SRP 렌더 육안 확인
  (Art/references/WaitingForest_refined_mountains.png). 실제 키 입력/네트워크/빌드는 미실시.
  Play Mode는 종료했다. 기존 추락 복귀 코드는 이번 작업에서 변경하지 않았다.

## 2026-09-13 — 투명벽·추가 외곽 풍경 롤백 (Codex)

- 사용자 요청으로 직전 풍경 변경을 취소. 변경 전 Git 내용과 현재 diff를 확인하여
  CreekWaitingEnvironmentBuilder, ContinuousMountains, PF_CreekWaitingRoom 및
  해당 재생성에서 바뀐 Stable 재질의 AlphaToMask 값만 복원했다.
- 이전 요청인 추락 복귀는 유지. 복원한 프리팹에 FallRecoveryZone만 Unity Editor로
  다시 연결했다. LocalDaylightZone도 유지. 관련 없는 변경/커밋은 건드리지 않았다.
- 검증: 재임포트/컴파일 후 Console error 0. 프리팹 로드 검사에서 산맥/낮 조명/복귀
  컴포넌트 존재, Invisible_PlayArea_Boundary/Outside_Woodland_And_Rocks 부재 확인.
  이번 롤백에서는 Play Mode 보행 검증을 반복하지 않았다. Editor는 Play Mode 종료 상태.

## 2026-09-13 — 중앙 추락 복귀와 투명벽 너머 풍경 (Codex)

- 요청: 떨어지면 중앙으로 복귀. 작업 중 사용자 후속 지시로 이동 경계를 산에서 투명벽으로
  교체하고 바깥 풍경을 꾸밈. 두 요청 모두 반영했다.
- 확인: 최신 AGENTS/현황/인계/로그, 프리팹 규칙, git 상태/로그, 활성 씬/Console,
  CharacterMotor/CharacterMotorState/상태별 MoveVertical 호출, StunnableActor,
  WillowCreekLayout/Bootstrap/Lounge 및 생성기/프리팹 참조. 중앙 지형 높이와 캡슐 빈 공간 검사.
- 변경: FallRecoveryConfig.cs/CreekFallRecovery.asset, FallRecoveryZone.cs 및 meta,
  CharacterMotor.MoveVertical 복귀 처리, CreekWaitingEnvironmentBuilder, PF_CreekWaitingRoom,
  ContinuousMountains 메시와 풍경 재질. 새 외곽 나무/바위는 기존 ThirdPartyUsed 에셋 사용.
- 복귀 영역/지점은 설정 에셋에서 조정. 중앙 개울을 피해 로컬 (-2,0.3,4) 선택.
  모터의 낙하/외력 속도를 0으로 복원하고 carrying 및 시선 yaw를 유지한다.
  이동 tick 안에서 실행해 호스트 확정/예측 경로가 같은 처리를 수행한다.
- 바깥 풍경은 Outside_Scenery_Terrain/Outside_Woodland_And_Rocks(60개), 이동 제한은
  Invisible_PlayArea_Boundary(BoxCollider 4개, Renderer 0). 고정 낮 설정은 유지.
- 실제 검증: Play Mode 모터를 서로 다른 추락 위치 3곳(중앙 아래/맵 밖 70m/80m)에 놓고
  authoritative tick 실행 → 모두 (-2,0.3,4), 속도/외력 0, 소지 상태 유지. 100 tick 후
  (-2,0.01,4), grounded=true. 메인 y=0과 개울 y=-2는 복귀 비대상 확인.
  투명벽 raycast 360/360, 실제 CharacterController.Move 이탈 차단 16/16.
  Renderer 재질/셰이더 검사 이상 0, private ThirdParty 의존성 0, Console error 0.
  Play Mode SRP 캡처 Art/references/WaitingForest_scenery.png 육안 확인.
- 한계: 실제 서버 멀티플레이 왕복, 빌드, 성능 측정은 미실시. 시작 시 실행 중이던 Editor는
  코드 적용/검증을 위해 재시작했고, 종료 시 Play Mode를 껐다.

Updated: 2026-09-13
Agent/tool: Codex

> 양식은 `Client/Docs/Project/Templates/AI_HANDOFF_TEMPLATE.md`. 새 작업은 이 파일 **맨 위에**
> 새 절로 추가하고, 오래된 절은 그대로 남겨 둡니다.

---

## 2026-09-13 — 설정 UI 구현 진행 중 (`feat/settings-ui`)

### 한 일

- 팀 규칙에 맞춰 브랜치를 `feat/settings-ui`로 수정했다. 기존 작업 트리의 다른 변경은
  보존했고 커밋·푸시는 하지 않았다.
- 설정 상태 3벌·로컬 JSON 저장, 화면 설정 적용/복원, 기존 카메라 감도를 보존하는
  감도·FOV 적용, Vivox 장치/출력 음량 경계, InputAction override 복원 경로를 추가했다.
- 문화재돌봄체 TTF 2종을 원본과 SHA-256 일치 확인 후 추가하고 TMP 자동 생성기를 작성했다.
  공용 선택기의 비순환 옵션은 기존 방 UI 기본 동작을 유지한다.
- 키보드/마우스 조작을 16개 InputAction으로 모으고 기본·보조 키 19행, 금지/경고/중복,
  비우기와 JSON override 저장을 구현했다. 직접 G/숫자키/카메라 키를 읽던 플레이어 코드는
  새 액션을 사용한다(개발 전용 `DevWaitingRoomStage` G키는 범위 밖으로 유지).
- 프리팹 7종을 만드는 `Tools/SSketch/설정 UI 재생성` 빌더와 시작 씬 자동 연결을 추가했다.
  고정 제목 `설정`+탭 설명, 문화재돌봄체, 중앙 토글, 키 머리말, 스크롤, 하단 버튼,
  확대 모달, 실선 없는 배치와 정지 화면 기반 배경 흐림을 포함한다.
- 품질 낮음/보통/높음 URP 복제·설정, AudioMixer 3그룹/노출 음량, Vivox 장치·볼륨,
  표시 단계 비속어 필터를 연결했다.

### 실제 검증

- Unity 6000.3.22f1 MCP 연결과 활성 StartScene은 확인했다. 별도 로컬 NuGet 설정으로
  `Assembly-CSharp.csproj`와 `Assembly-CSharp-Editor.csproj`를 컴파일해 새 오류 0개를
  확인했다(에디터 경고 11개는 기존 deprecated packet/미사용 test event 경고).
- InputAction JSON 파싱 성공, Player 맵 16 action/44 binding, 설정 탭 항목 수
  화면 4/조작 19/소리 8/게임플레이 3을 소스에서 확인했다.
- Unity 편집기는 백그라운드 상태에서 `external_changes_dirty=true`라 새 스크립트를 아직
  import하지 않았다. 따라서 빌더 실행, 프리팹/품질/믹서 생성, Unity Console 및 Play Mode는
  아직 검증하지 못했다.

#### 이후 추가 확인 (같은 날, 빌더 실행 뒤)

- **빌더를 실행하기 전까지 설정 창이 열리지 않았다.** `MainMenuEntryPoint`에 새로 생긴
  `_settingsView`/`_settingsModal`/`_settingsToast`가 씬에서 비어 있어
  `MainMenuEntryPoint.cs:87` 가드가 `InvalidOperationException`을 던졌고, `Start()`가 거기서
  끊겨 `RegisterAll`과 이벤트 구독이 전부 실행되지 않았다. 그래서 설정뿐 아니라 **메인
  메뉴의 모든 버튼이 무반응**이었다. 코드 문제가 아니라 빌더 미실행이 원인이다.
- `Tools/SSketch/설정 UI 재생성`을 StartScene에서 실행해 해소했다. 현재는 프리팹 7종,
  `GameAudioMixer`, `ProfanityWordList`, `Low/High_RPAsset`, 품질 3단계(낮음·보통·높음),
  StartScene 연결이 모두 생성·반영된 것을 파일로 확인했다.
- **`BindActiveStartScene()`은 활성 씬이 StartScene일 때만 동작한다.** 다른 씬에서 빌더를
  돌리면 프리팹만 생기고 씬 연결은 경고만 남긴 채 건너뛰므로 위 증상이 그대로 남는다.
  다음 사람이 같은 함정에 빠지지 않도록 적어 둔다.

### 남은 범위

**2026-09-13 Play Mode 1차 검증 완료.** 아래 「Play Mode 검증 결과」를 먼저 보고,
그 뒤 남은 항목을 본다.

### Play Mode 검증 결과 (2026-09-13, StartScene)

Console 오류 **0건**, 경고 0건으로 아래를 확인했다.

- 설정 버튼 → 창 열림. 탭별 행 수 화면 4 / 조작 19 / 소리 8 / 게임플레이 3.
- 조작 탭 그룹 머리말 3개(이동·행동·카메라), `기본 키`/`보조 키` 머리말, QTE 안내 한 줄.
  다른 탭에서는 모두 꺼진다.
- 키 표시 W/S/A/D·Left Shift·Space·Left Button·E, 보조 키 `없음`.
- 해상도 행이 테두리 없는 창에서 잠기고 설명이 바뀐다. 값은 실측 모니터 해상도.
- TMP 텍스트 34개 **전부** 문화재돌봄체. 폴백 0건.
- 변경 → `변경됨` 표시 + `적용` 활성화 → `json/gameSettings.json` 기록.
- Vivox 로그인 전에도 예외 없이 `시스템 기본 출력/입력`으로 표시.
- 모달 3종이 각자 기호 스프라이트로 뜬다(reset=icon_revert, discard=icon_pencil,
  revert=icon_monitor). revert만 15초 카운트다운이 돈다.

이때 **결함 두 개를 찾아 고쳤다.**

1. 모달 기호와 `변경됨`의 `✎`가 전부 `□`로 보였다. 문화재돌봄체에 `↶ ✎ ▣ ✓` 글리프가
   없다. 스프라이트 3종을 만들어 교체했다 (`Docs/UI/SETTINGS_UI.md` §11.5).
2. 기본값 복원 모달의 본문이 비어 있었다. 문구를 넣었다.

### 설정 항목이 화면에 하나도 안 보이던 문제 (2026-09-13, 실기 확인 후 수정)

빌더까지 돌린 뒤에도 **설정 목록이 통째로 비어 보였다.** 머리말·탭·하단 버튼은 나오는데
행만 전부 사라졌다. 코드 조회로는 행이 활성이고 좌표·크기도 정상이라 원인이 드러나지
않았고, `ScreenCapture`로 Game View를 실제로 찍어 보고 나서야 확인됐다.

**원인은 목록 잘라내기에 쓴 `Mask`였다.** `Mask`는 마스크 그래픽이 실제로 그려져야
스텐실이 기록되는데, 그래픽 알파를 `0.001`로 두고 있었다. UI 정점 색은 **8비트로
양자화**되므로 `0.001 × 255 = 0.255 → 0`이 되고, 마스크 셰이더의 `clip(a - 0.001)`이
모든 픽셀을 버린다. 스텐실이 비니 마스크 **안쪽**(행 목록)만 전부 잘려 나갔다.
바깥에 있던 헤더·탭·하단 버튼이 멀쩡했던 이유가 이것이다.

`RectMask2D`로 바꿨다. 그래픽 없이 사각형으로 잘라내므로 이 문제가 없고 스크롤 뷰의
표준 방식이다. 뷰포트 `Image`는 휠 스크롤 입력을 받으려고 알파 0으로 남겨 뒀다
(레이캐스트는 알파와 무관하다).

> **교훈: UI가 안 보일 때 코드 조회만으로 판단하지 말 것.** `activeInHierarchy`,
> `rect`, `color.a`가 전부 정상인데도 화면에는 없을 수 있다. `ScreenCapture.CaptureScreenshot`
> 으로 실제 프레임을 찍어 보는 편이 빠르다.

### 아직 검증하지 못한 것

- 1280×720·2560×1440 배치. 검증은 기본 Game View 해상도 하나에서만 했다.
- 실제 마우스·키보드 입력 경로. 이번 확인은 `onClick.Invoke()`로 코드에서 눌렀으므로
  포커스 이동, 방향키 행 이동, 스크롤, 드래그는 사람이 직접 눌러 봐야 한다.
- **조작 19행 실제 반영.** 하드코딩하던 G(무기 버리기)·숫자 1/2(아이템 전환)·F1/F2/V·
  휠 클릭·우클릭을 전부 새 InputAction으로 옮겼다. 이동·공격·그리기·시점 전환·아이템
  전환·잠금장치 QTE를 하나씩 눌러 회귀가 없는지 봐야 한다. 이번 변경에서 **회귀 위험이
  가장 큰 곳**이다.
- 품질 3단계의 낮·밤 조명 연출(`DayNightController`), 오디오 믹서 노출 파라미터 실제 반응,
  Vivox 로그인 전/후 장치 목록.
- **오디오는 지금 들어서 확인할 수 없다.** 프로젝트에 게임 오디오 클립이 0개라 믹서
  골격만 만든 상태다. 음량 슬라이더가 dB에 닿는지는 믹서 인스펙터로만 볼 수 있다.
- **서체가 화면마다 다르다.** 설정 창만 문화재돌봄체이고 시작 화면·방 UI는 KCC 간판체다.
  의도한 중간 상태이며 전면 교체는 후속 작업이다 (`Docs/UI/SETTINGS_UI.md` §11.4).
- `UI_SettingsBackdropBlur`는 **이름과 달리 블러가 아니다.** Game View 캡처 확대가 여백까지
  늘려서 반투명 색 베일로 대체했다. 실제 블러가 필요하면 별도 처리가 필요하다.
- `ProjectSettings/QualitySettings.asset`이 바뀌었다(레벨 2개 → 3개). **팀 전원이 공유하는
  파일**이므로 pull 후 품질 인덱스를 참조하던 코드가 있으면 깨질 수 있다. 현재 저장소에서
  인덱스 참조는 찾지 못했다.

---

## 2026-09-13 — 작은 개울 숲 대기방 표시/산 경계/밝기 수정 (Codex)

- 대상: 실행 때 생성되는 `WillowCreekForest`와 거울/화판 대기 공간. 처음에는 활성 씬의
  큰 `WillowCreek`를 대상으로 검사했으나 런타임 텔레포트 경로와 투명벽 구현을 확인하고
  작은 숲으로 범위를 정정했다. 큰 마을에 잠시 넣었던 산/조명/식생 변경은 복원했다.
- 확인: Client AGENTS, 개요/현황/인계/로그, 프리팹 규칙/서드파티 규칙, git status/log,
  InGameEntryPoint의 실제 생성 경로, WillowCreekLayout 및 meta, WillowCreekBootstrap,
  CreekForestLoungeBootstrap, TeleportPad/노선, DayNightController, 원본 및 LOD 재질/셰이더,
  큰/작은 맵의 실제 렌더. 누락 메시/재질은 검출되지 않아 식생 표시를 안정화했다.
- 변경: WillowCreekLayout.cs/asset에 환경 프리팹 참조; WillowCreekBootstrap은 해당 프리팹
  생성 후 Physics.SyncTransforms 수행. 새 CreekWaitingRoom 폴더에 프리팹/산 메시/재질/낮 하늘,
  LocalDaylightZone.cs, CreekWaitingEnvironmentBuilder.cs 및 meta. 기존 배치표는 재생성 원본으로 보존.
- 산은 40m 지형에 맞춰 안쪽 반경 17.5m~19m부터 시작하고 가파른 사면에 MeshCollider를 사용.
  이전 AntiFall_Boundary 투명벽은 새 프리팹 경로에서 생성하지 않는다. 경계가 없는 예전
  배치표를 쓰는 fallback 경로는 기존 안전벽을 유지한다.
- 식생 전용 재질에서 큰/작은 바람 변형과 AlphaToMask를 끄고 상세 LOD 유지 거리를 늘렸다.
  씬 전역 시간/날씨는 그대로 두고 카메라 렌더 구간에서만 대기방을 낮으로 표현한다.
  지상 맵이 지하 대기방에 그림자를 드리우지 않도록 이 렌더 구간의 방향광 그림자는 끈다.
- 실제 검증: 최종 산 360/360 raycast; Play Mode 실제 CharacterController.Move 16/16 방향
  외곽 이탈 차단; TeleportPad.Interact 진입 (11,-898.6,2), 복귀 (-11.8,0.2,0).
  최종 런타임 누락 스크립트/재질 0, 투명벽 없음. 자정 시각으로 변경한 렌더에서도 밝기 유지.
  렌더 후 skybox/ambient/fog/sun/intensity 원복 5/5 확인. 컴파일 종료 및 Console error 0.
  전체 재컴파일에서 기존 테스트/서드파티 obsolete 경고는 있음. 실제 키보드 E, 서버/멀티플레이,
  빌드/성능은 미검증. 작업 종료 시 Play Mode는 껐다.
- 화면: Client/Art/references/WaitingForest_before.png, WaitingForest_after.png, WaitingForest_night.png.
  SRP SingleCameraRequest를 이용한 Play Mode 진단 카메라 캡처다.
- 최종 의존성 검사에서 로컬 전용 ThirdParty 참조 27개를 발견하여 Unity MoveAsset으로
  ThirdPartyUsed/Synty에 GUID 유지 반출했다. 최종 의존성 186개 중 private 참조 0.
  추가 모델/FX/셰이더/재질/텍스처 및 meta는 THIRD_PARTY_USED_LIST에 기록. 브랜치 feat/willow-map-expansion 에 커밋했다.
- 저장소: 구운 레퍼런스 메시 `Prefabs/WillowCreek/Reference/`(938MB)는 `.gitattributes` 의
  LFS 대상이 아니어서 커밋하지 않고 `.git/info/exclude` 로 로컬에만 두었다. 이 폴더만
  참조하던 씬의 비활성 `WillowCreek_Legacy_Inactive` 는 Missing Prefab 으로 보인다.
  런타임 경로는 배치표를 쓰므로 동작에는 영향이 없다. Unity 에서 이 오브젝트를 지우는 것이 남은 일이다.

---

## 2026-09-12 — 기존 Drawing 서버 계약에 맞춘 클라이언트 연동

### 한 일

- 서버 코드는 변경하지 않았다. 기존 서버가 stroke/clear 송신자를 notification에서 제외하는
  계약에 맞춰 로컬 stroke/clear는 송신 성공 뒤 직접 반영하고, 원격 알림과 undo는 중계로 반영한다.
- 2800을 `DrawingService.ApplyServerPhase`로 직접 전달해 2600/2710과 갈라져 있던 편집
  권한을 서버의 Day/Night/Morning 세 phase에 맞췄다.
- Day 종료 때 online canvas의 현재 원장을 별도 `PaintingSurface`에 복제한다. live binding은
  이젤에 남고, 완성 snapshot은 local touch-up 없이 2400/2401 Object Entity에 연결된다.
- `PaintingNetworkBridge`의 임시 무작위 creator를 제거하고 이젤 owner label과 Room Entity를
  일치시켰다.
- 삭제된 `HostCanvasAuthority.cs`를 참조하던 WireCheck를 현재 2100~2105 계약 검사로 교체했다.

### 검증

- `dotnet run --project Tools/WireCheck/WireCheck.csproj --no-restore`: **ALL CHECKS PASSED**.
- Unity 6000.3.22f1 batch mode 프로젝트 로드/C# 컴파일: **성공**, exit code 0.
- Unity Editor Play Mode 및 실제 2-client E2E는 이 환경에서 실행하지 않았다.

### 남은 범위

- 서버가 draw/clear 요청자에게 결과나 echo를 보내지 않으므로 서버가 조용히 거부한 요청을
  클라이언트가 판별할 수 없다. 현재 구현은 기존 계약에 맞춘 optimistic local 반영이다.
- 진행 중 방 재접속 Drawing snapshot/replay는 기존 서버 계약에 없다.
- wire에는 brush kind/spray seed가 없어 원격 spray가 실선으로 보인다. 이는 양쪽 패킷과
  `PACKET_SPEC.md`를 함께 바꾸는 기획 결정이 필요하다.

---

## 2026-09-11 — 확장 맵 엘리베이터 연결 및 복귀 수정 (Codex)

- 원인 확인: InGameScene의 WillowCreekPad_Return 목적지가 작은 맵 도착점
  (12.5,-603.5274,6)으로 잘못 저장되어 복귀가 제자리 이동이었다.
- InGameScene에 PF_WillowVillage를 (0,-605.28,0), 루트명 WillowCreek으로 배치.
  기존 작은 맵은 WillowCreek_Legacy_Inactive로 보존/비활성화하고 좁은 WillowCreek_Bounds도 비활성화.
  이미 비활성인 WillowCreekVillage와 기존 관련 코드/에셋은 유지했다.
  진입 목적지 (1.8,-603.68024,0), 중앙 복귀 승강장 (0,-603.90024,0),
  복귀 목적지 (-11.8,0.2,0). 문구는 버드나무 마을 / 메인 마을.
- 최초 Play 검증에서 지하 Terrain 콜라이더 위치가 물리에 반영되기 전 메인 바닥 존재
  검사가 통과하여 DevelopmentGround 생성을 건너뛰는 현상을 재현했다.
  InGameEntryPoint.CreateGroundIfMissing에 Physics.SyncTransforms를 추가한 뒤 바닥 생성/접지 확인.
- 확인: 위 씬 직렬화 및 라이브 계층, 새 프리팹과 Terrain/House/HouseDoor 참조,
  TeleportPad 및 prefab/meta, WaitingYardBootstrap, PlayerInteractor 검색 로직,
  CharacterMotor, InGameEntryPoint 해당 메서드/meta, 현황/인계/아키텍처/프리팹 규칙, git status/log.
- 변경: InGameScene.unity, InGameEntryPoint.cs의 동기화 1줄 및 설명, 개발 문서 3개와 배치 규칙.
  씬은 Unity Editor Undo/PrefabUtility/SaveScene으로 수정; 기존 다른 변경 보존.
- 검증: 컴파일 종료, Play Mode에서 실제 로컬 캐릭터를 TeleportPad.Interact로 왕복 이동,
  도착 후 접지 및 PlayerInteractor의 복귀 승강장 검색 확인. 키보드 E 입력 자체와 멀티플레이는 미검증.
  확장 지형 120×120, 활성 집4, 누락 스크립트0, Console error/warning 조회0.

## 2026-09-11 — WillowVillage 확장 맵과 가구 포함 주택 4채 (Codex)

- 요청: 최근 레퍼런스 맵 확대, 구멍/추락 요소 제거, main 맵을 참고한 가구 포함 집 4채.
- 결과: `Assets/Game/Features/Environment/Prefabs/WillowVillage/PF_WillowVillage.prefab`.
  120×120m로 40×40m 레퍼런스 대비 면적 9배. 연속 Terrain, 최대 수심 0.35m의 얕은 물,
  중앙 연결 흙길, 분홍/노랑 버드나무와 숲, 외곽 산을 배치했다.
  네 모서리 (±34, 1.5, ±34)에 중앙을 바라보는 Big Cabin 4채, 각 가구 23개.
  네 방향 충돌 경계(높이 100m)와 하부 안전 바닥을 포함한다.
- 집 중앙 문설주의 0.2m 폭 충돌이 진입을 막아 전용 `Cabin_Body_WideEntrance.asset`에서
  해당 삼각형 4개만 제거하고 새 맵의 MeshFilter/MeshCollider에 적용했다. 원본 집은 보존.
- 전용 TerrainData와 메시 포함 새 맵 폴더 약 2.6MB. 대형 합성 풀 메시 대신 Terrain detail 사용.
  분홍/노랑 버드나무 LOD 색도 맞췄다. 의존성 115개(프리팹31/FBX40/텍스처23/재질12/terrainlayer9)를
  AssetDatabase.MoveAsset으로 ThirdPartyUsed에 GUID 유지 이동. 최종 private ThirdParty 의존성 0.
- 확인한 파일: AGENTS, 개요/현황/인계, PREFAB_AUTHORING_RULES, ASSET_SELECTION,
  THIRD_PARTY_ASSETS/USED_LIST, WillowCreekLayout 설정·스크립트·TerrainData·meta,
  메인 MapLayoutConfig, House/HouseDoor, Big Cabin 프리팹과 Body 메시 및 직접 의존성.
- 변경: WillowVillage 폴더와 meta, 위 ThirdPartyUsed 의존성과 meta, 이 현황/인계/로그,
  PREFAB_AUTHORING_RULES, THIRD_PARTY_USED_LIST. 렌더는 `Art/references/WillowVillage_overview.png`,
  `WillowVillage_interior.png`. 기존 InGameEntryPoint/InGameScene 및 타 작업의 Layout/Bootstrap은 보존.
- 실제 검증: Terrain holes 0, 지면 raycast 3,364/3,364, 경계 raycast 16/16 통과.
  Editor 임시 프리팹 씬에서 문을 열고 CharacterController.Move로 네 집 모두 외부→내부 진입,
  외곽 이동 차단 확인. 누락 스크립트/메시/재질 0, unsupported shader 0. Unity 재컴파일 종료 확인.
  전경/실내 Editor 렌더를 열어 육안 확인했다.
- 검증 한계: 실제 Play Mode 조작, 자동 문 열기, 소유권/네트워크/배달 연결, 성능은 미검증.
  공유 Editor 우선순위를 지키며 활성 InGameScene이나 Play 상태를 변경하지 않았다.
  Console에는 기존 WillowCreek 배치표 경고와 진단 중 nonconvex MeshCollider에 ClosestPoint를
  호출하여 발생한 경고가 남아 있다. 이후 CapsuleCast/Raycast로 진단을 교체했으며 Console을 지우지 않았다.
- 사용: 독립 프리팹이며 메인 씬 자동 교체/런타임 등록은 하지 않았다. Terrain 때문에 회전 0,
  스케일 1로 배치하고 기존 지형과 겹치지 않게 사용. 다음 검증은 실제 인게임 이동/문 상호작용.

## 2026-09-11 — 레퍼런스 기반 WillowCreek 독립 환경 프리팹 (Codex)

- 요청: `Art/references/basic.png` 분위기를 Unity 프리팹으로 제작. MCP 충돌 시 이 작업이 최하위 우선순위.
- 결과: `Assets/Game/Features/Environment/Prefabs/WillowCreek/PF_WillowCreek.prefab`.
  36×36m 지형, 굽은 얕은 개울, 흙길, 분홍 버드나무와 황금색 자작나무, 바위·징검다리,
  풀·꽃 군락·갈대·수련. 1,006 Renderer / 59 Collider. 각 계층은 Inspector에서 편집 가능.
- 선택 조명: 같은 폴더 `PF_WillowCreek_Daylight.prefab` (따뜻한 Directional Light,
  ACES/노출/약한 Bloom Volume). 기존 태양과 중복되지 않게 사용. 카메라 URP Post Processing을
  켜야 Volume 효과가 보임. 메인 프리팹은 씬 조명에 반응하므로 사진과 완전히 같은 룩을 보장하지 않음.
- 사용: Project에서 메인 프리팹을 씬으로 드래그. 바닥 자체가 포함되어 기존 바닥과 겹치지 않는 곳에 배치.
  물은 시각 요소이며 수영/물 상호작용 로직 없음. 카탈로그/런타임 스폰 연결은 추가하지 않음.
- 확인한 파일: 루트 및 Client AGENTS, PROJECT_OVERVIEW, CURRENT_STATE, HANDOFF,
  PREFAB_AUTHORING_RULES, Pool, ASSET_MANAGEMENT_IMPLEMENTATION, ASSET_SELECTION,
  THIRD_PARTY_ASSETS, 기존 ThirdPartyUsed/Synty/PolygonNature 프리팹·메쉬·머티리얼·meta 의존성,
  reference PNG. git status/log와 live InGameScene/Console 확인.
- 변경: 위 WillowCreek 폴더와 meta (새 프리팹·지형/물 메쉬·전용 머티리얼·지면 색 텍스처·Volume),
  `Art/references/WillowCreek_preview.png`, 이 핸드오프/현재 상태/개발 로그 및 프리팹 규칙의 사용 메모.
  기존 씬, 공용 코드, 벤더 에셋과 다른 작업자의 변경은 수정하지 않음.
- 실제 검증: Unity Editor에서 SaveAsPrefabAsset 후 별도 preview scene으로 다시 로드,
  누락 스크립트/메쉬/머티리얼 0, 지원되지 않는 셰이더 0, gitignore된 ThirdParty 의존성 0.
  지면 Collider.Raycast 3지점 성공. URP PreviewRenderUtility 렌더를 눈으로 확인.
  컴파일 종료 확인. 기존 테스트 예외와 서드파티 obsolete 경고가 Console에 남아 있음.
  첫 수동 캡처 정리에서 `Releasing render texture that is set as Camera.targetTexture!` 1건 발생;
  이후 PreviewRenderUtility.Cleanup 방식으로 전환해 재캡처 완료. Console은 지우지 않음.
- 미검증: 공유 Editor 우선순위를 존중하여 Play Mode 전환/보행/성능 프로파일링은 하지 않음.
  다른 작업의 컴파일 중 API 조회가 거절된 때에는 기다렸고 서버 재시작/씬 전환은 하지 않음.
  미리보기는 Editor 렌더이며 게임 플레이 캡처가 아님. 1,006 Renderer이므로 대량 반복 배치 전 성능 확인 필요.

---

## 2026-09-10 (19차) — 비밀번호 모달 외곽만 확대하도록 정정

### 정정 사유

18차에는 `PasswordWindow`를 키운 뒤 `Content`의 상대 앵커를 그대로 두어 내부 입력창과
버튼까지 함께 커졌다. 사용자가 요청한 것은 내부 레이아웃 확대가 아니라, 기존 레이아웃을
담는 외곽 창과 여백의 확대였다.

### 한 일

- `PasswordWindow`는 960×648로 유지했다.
- `Content`를 `x=0.17168~0.82832`, `y=0.2208~0.8192`로 조정해 실제 크기를 확대 전
  약 630×388로 복원했다. 제목·안내·입력창·버튼의 실제 크기는 유지되고 외곽 여백만
  늘어난다.
- 상단 자물쇠의 위쪽 앵커를 `1.00`에서 `0.94`로 내려 찢어진 양피지 경계와 나무
  프레임을 침범하지 않게 했다.
- 프리팹 테스트에 외곽 창과 내부 Content 앵커를 함께 고정했다.

### 검증

- Unity MCP로 빌더를 명시적으로 재가져온 뒤 프리팹을 재생성했다.
- EditMode `RoomBrowserUIPrefabTests` **3/3 통과**
  (`ae8ecb4d578045849074200e33dedd55`).
- 2560×1440 Game View 실측: 창 960×648, Content 630.4×387.8, 입력칸
  592.6×62.0. 자물쇠가 양피지 안쪽에 들어오고 제목과 분리된 것을 확인했다.
- 재생 종료 후 Unity Console 오류 0건.

---

## 2026-09-10 (18차) — 목록 하단 동선·비밀번호 모달 크기 보정

### 요청

방 목록의 뒤로 가기 버튼을 왼쪽으로 옮기고 표와 간격을 넓히며, 방 제목 열을 가운데
정렬한다. 비밀방 비밀번호 입력 모달은 내부 배치를 바꾸지 않고 창을 확대한다.

### 한 일

- 목록 뒤로 가기 버튼을 `RoomListWindow` 기준 좌하단 `x=0.09~0.28`,
  `y=0.09~0.19`에 배치했다. 표와 버튼 사이 실측 간격은 38.2px다.
- 열 머리말 `방 제목`과 각 행의 방 제목을 모두 가운데 정렬했다.
- 비밀번호 창을 1920×1080 Canvas 기준 829.44×570.24에서 **960×648**로 확대했다.
  내부 텍스트·입력창·버튼의 상대 배치는 유지했다.
- 프리팹 회귀 테스트에 버튼의 부모/앵커, 두 제목 정렬과 모달 크기 계약을 추가했다.

### 검증

- Unity MCP로 프리팹 재생성, Unity 6000.3.22f1 컴파일·Console 오류 0건.
- EditMode `RoomBrowserUIPrefabTests` **3/3 통과**
  (`c176b7e7770746e08d8887911bd62fee`).
- 2560×1440 Game View에서 3행 목록과 비밀번호 모달을 직접 표시했다. 버튼 좌측 배치,
  38.2px 간격, 헤더·행 제목 가운데 정렬, 960×648 모달을 확인했다.
- 범위 밖 폰트·메인 화면 텍스처 importer dirty state는 보존했다.

---

## 2026-09-10 (17차) — 생성 폼·목록 상하 정렬 보정

### 요청

생성 폼의 위아래 쏠림과 하단 여백 부족, 입력칸/선택기의 서로 다른 폭, 생성·목록 화면
좌상단 제목 간격, 검색 영역과 목록 표 사이의 과도한 여백을 수정.

### 한 일

- 생성 화면의 작은 머리말을 아래로 옮기고, 네 필드를 제목과 버튼 사이에 균등 재배치했다.
- 하단 버튼을 위로 올려 종이의 찢어진 경계와 간격을 확보했다.
- 네 컨트롤의 공통 슬롯을 `x=0.32~0.96`으로 정의했다. 입력칸 자식만 94%로 줄이던 계산을
  제거해 방 이름·라운드·공개 여부·비밀번호의 폭과 오른쪽 끝을 통일했다.
- 목록 화면의 작은 머리말을 아래로 옮기고 표 전체를 높이 변화 없이 위로 이동했다.
- 생긴 하단 공간이 버튼 높이를 수용하므로 `뒤로 가기`를 게시판 밖에서 표 아래 안쪽으로
  옮겼다.
- 프리팹 테스트에 위 앵커 계약을 추가했다.

### 검증 상태

- 수정 소스 `git diff --check` 통과.
- Unity MCP로 `Tools/SSketch/Room Browser UI 재생성`을 실행해 프리팹을 갱신했다.
- Unity 6000.3.22f1 컴파일 오류 0건, EditMode `RoomBrowserUIPrefabTests` **3/3 통과**
  (`4246947d7ebe4fa78f6d3eface621dbe`).
- 2560×1440 Game View에서 생성 화면과 빈 목록을 직접 표시해 확인했다. 생성 화면의 네
  컨트롤은 모두 479.8px로 같았고, 목록 표는 검색 영역 가까이 올라가며 뒤로 버튼은
  게시판 안쪽 하단에 겹침 없이 배치됐다.
- 재생 종료 후 Unity Console 오류 0건을 확인했다.
- 기존 폰트·메인 화면 텍스처 importer 등 범위 밖 dirty state는 보존했다.

---

## 2026-09-10 (16차) — Room Browser 실행 피드백 2차 보정

### 요청

15차 결과를 먼저 커밋한 뒤, 생성 창의 압축감과 입력칸 침범, 한글 비밀번호 마스킹,
방 목록 머리말과 빈 목록 안내 배치를 수정.

### 기준 커밋

- 15차 실행 피드백: `3a51ad9` (`fix(ui): 방 브라우저 뒤로 가기와 생성 레이아웃을 보정한다`)

### 한 일

- 생성 창을 1920×1080 기준 **1056×950.4**로 확대하고 글자 크기는 유지했다.
- 방 이름·비밀번호 입력칸만 선택 컨트롤보다 6% 짧게 만들어 오른쪽 종이 여백을 확보했다.
- `RoomPasswordValidator.ValidateInputCharacter`를 추가해 생성·비밀방 입장 입력칸 모두
  ASCII 영문/숫자만 받도록 했다. 기존 제출 검증은 그대로 남겼다.
- 방 목록 머리말을 `게임 참가`로 바꾸고, 빈 목록 안내를 표 본문 중앙의 42px 굵은
  상태 라벨로 확대했다.

### 검증

- Unity 6000.3.22f1 컴파일 오류 0건.
- EditMode `RoomBrowserUIPrefabTests` **3/3 통과**
  (`ecd33436497d4467b0d5b9cd7212b6fb`).
- Play Mode 실측: 생성 창 1056×950.4, 입력칸 479.25px, 선택기 509.84px.
- 생성·입장 비밀번호 입력 콜백에서 한글은 `\0`, ASCII는 원문자 반환을 확인.
- 빈 목록 화면에서 `게임 참가`, 42px 중앙 안내를 Game View로 확인.
- 기존 캐릭터·폰트·렌더링 설정 등 범위 밖 dirty state는 보존했다.

---

## 2026-09-10 (15차) — Room Browser 실행 피드백 보정

### 요청

14차 결과를 먼저 커밋한 뒤, 실제 실행에서 확인한 생성 창의 압축감·퇴로 부재·선택기
화살표 정렬과 방 목록 뒤로 가기 후 메인 화면이 영구 비활성화되는 문제를 수정.

### 기준 커밋

- 14차 v3 UI: `2989270` (`feat(ui): 방 브라우저 화면을 v3 시안에 맞춘다`)

### 한 일

- 생성 창을 1920×1080 기준 780×700에서 **892.8×820.8**로 확대했다.
- 숨겼던 `CreateBackButton`을 `방 만들기` 버튼 왼쪽에 표시했다. 요청 중에도 뒤로 갈 수
  있고, 이 경우 `_loginCancellation`을 취소한 뒤 화면을 닫는다.
- `UIWindow.OnEscape`, `UIManager.TopWindow`를 추가하고 `GameInstance`의 중앙 Esc 처리를
  모달 우선 → 최상단 창 순서로 확장했다. `UI_CreateRoom`은 Esc를 `BackRequested`로 보낸다.
- 라운드/공개 선택기의 삼각형을 26×26에서 42×42로 키우고 pivot을 중심으로 바꿔
  양쪽을 같은 높이와 간격으로 정렬했다.
- 목록 초기 로딩 성공 시 `_startView.ShowMainMenu()`로 busy 상태를 해제한다. 뒤로 가기
  처리에도 같은 복구를 넣어 로딩 문구와 모든 버튼 비활성 상태가 남지 않게 했다.

### 검증

- Unity 6000.3.22f1 컴파일 오류 0건.
- EditMode `RoomBrowserUIPrefabTests` **2/2 통과**
  (`e1fb37173aeb41dc9b26eacb38e948db`, 최종 재검증).
- Play Mode 실측: 생성 창 892.8×820.8, 뒤로 버튼 활성, 화살표 42×42와 대칭 위치 확인.
- 최상단 창에 Esc 전달: `UI_CreateRoom.IsOpen true → false`, 이후 TopWindow는
  `UI_StartBG`.
- 목록 로딩 busy를 강제로 재현한 뒤 실제 `BackButton.onClick` 실행:
  `MakersButton`·`ExitButton false → true`, `UI_RoomJoin.IsOpen=false`, 환영 문구에
  `불러오는 중`이 남지 않음을 확인.

---

## 2026-09-10 (14차) — 최신 develop 기준 Room Browser UI v3 정정

### 요청

최신 develop을 반영한 작업트리에서 `SSketch_Room_Browser_UI_Work_Spec_v3_1.docx`와
첨부 원본 시안 3장을 최종 지시로 삼아 방 생성, 방 목록, 비밀방 비밀번호 입력 화면을
Unity에 연결해 다시 보정.

### 한 일

- 문서가 수정 전 화면으로 명시한 v10/rb_* 이미지를 목표에서 제외하고,
  `Docs/UI/References/room-*-target.webp` 3장을 최종 기준으로 저장했다.
- `KCC-Ganpan.ttf`와 동적 TMP 에셋 생성기, 런타임 적용 헬퍼를 추가했다. 세 화면의 모든
  TMP 텍스트는 `KCC-Ganpan SDF`를 사용하며 기존 `StartFont`는 사용하지 않는다.
- `RoomBrowserUIBuilder`를 v3 레이아웃으로 고쳤고 같은 메뉴로
  `UI_StartRoomFlow.prefab`, `UI_StartRoomRow.prefab`을 재생성했다. 생성 화면은 회색
  filled 컨트롤과 작은 삼각형, 강한 단일 생성 버튼을 사용한다.
- 목록을 장식 행이 아닌 선이 보이는 5열×5행 표로 바꾸고 자물쇠를 셀 중앙에, 상태 pill을
  셀 대부분 크기로 배치했다. `ScrollbarArt`는 표 밖 우측에 놓고 입력을 받지 않는다.
- 6개 fixture에서 `ContentSizeFitter`가 다음 프레임에 위치를 바꾸던 문제를 고쳐 목록을
  연 직후 항상 1~5행부터 보이게 했다.
- 비밀번호 모달을 1920×1080 기준 829.44×570.24로 맞추고 딤을
  `rgba(74,70,64,0.60)`, 큰 자물쇠·입력칸·단일 실루엣 버튼으로 보정했다. 기존
  Esc/Enter와 이벤트/직렬화/roomIdentifier 계약은 유지했다.
- `RoomBrowserUIPrefabTests`를 추가해 폰트, 기본 비활성 루트, 숨겨진 생성 뒤로 버튼,
  딤 입력 차단, 모달 크기, 표 선·열·pill 구조를 회귀 검사한다.

### 검증

- Unity 6000.3.22f1 / Unity MCP에서 스크립트 컴파일 오류 0건.
- EditMode `RoomBrowserUIPrefabTests`: **2/2 통과**
  (`6c329a9b1065491cac28131612d792fa`, 최종 재검증).
- `StartScene` Play Mode Game View에서 생성 화면, 5행 목록, 6행 목록의 첫 5행과 스크롤,
  비밀번호 모달·실제 배경 딤을 직접 확인했다. Game View는 2560×1440, Canvas Scaler는
  1920×1080 기준이다.
- 최소 지원 해상도는 프로젝트에 정의되지 않아 별도 검증하지 않았다. 서버/패킷 왕복은
  변경하지 않았고 이번 UI 수정으로 재실행하지 않았다.
- 기존 캐릭터 컨트롤러·프리팹, `StartFont SDF.asset`, URP/ProjectSettings 등 범위 밖
  dirty state는 보존했다.

---

## 2026-09-10 (13차) — 방 생성·목록·비밀번호 모달 시안 정합성 보정

### 요청

첨부 시안 3장과 같도록 엉성하게 남아 있던 방 생성, 비밀방 입장 비밀번호 입력,
방 목록 화면을 Unity에 직접 연결해 수정.

### 한 일

- `RoomBrowserUIBuilder`가 기존 `Content` 자식을 재사용하며 옛 비밀번호 배경을 남기던
  문제를 고쳤다. 이제 빌더가 소유하는 자식은 매번 지우고 재생성하며, 이름 탐색도
  직계 자식/명시 경로만 사용한다.
- 큰 투명 여백이 든 목록·행·버튼·입력·선택기·상태 칩·스크롤 PNG를 실제 아트 영역으로
  잘라 Sprite 서브에셋으로 임포트한다. 선택기 원본에 이미 든 화살표와 별도 화살표가
  겹치던 문제도 제거했다.
- 방 목록을 5행 높이와 동일한 5열 비율로 재배치하고 잠금 아이콘, 대기/게임 중 칩,
  우측 목재 스크롤 레일, 보드 밖 `뒤로 가기` 간판을 시안 위치로 옮겼다.
- 비밀방 비밀번호 입력창과 방 생성 비밀번호 입력창에 잠금 아이콘용 왼쪽 패딩을 적용했다.
  정상 목록이 표시될 때는 시안에 없는 방 개수 문구를 숨긴다.
- Unity 메뉴 `Tools/SSketch/Room Browser UI 재생성`으로
  `UI_StartRoomFlow.prefab`과 `UI_StartRoomRow.prefab`을 실제 갱신했다.

### 검증

- Unity 6000.3.22f1 / Unity MCP 연결 상태에서 스크립트 컴파일 성공, UI/컴파일 오류 0건.
  테스트 종료 뒤 Vivox Editor 자격 증명 요청에서 HTTP 403이 4건 발생했으나 스택은
  `com.unity.services.vivox/Editor/VivoxApiClient.cs`이며 이번 UI 코드와 무관하다.
- EditMode `RandomJoinRoomSelectorTests`, `RoomServiceTests`: **9/9 통과**.
- 프리팹 계층 82개 오브젝트 확인: 세 화면 루트 기본 비활성, 중복
  `PasswordFieldBackground` 없음, `CreatePasswordInput`·`ScrollbarArt` 각 1개.
- 1920×1080 Screen Space Camera로 세 프리팹을 Unity에서 오프스크린 렌더해 시안과 비교.
  렌더 파일은 저장소 밖 Codex visualization 작업 폴더에 두었다.
- 기존 캐릭터 애니메이터/프리팹, StartFont, URP/ProjectSettings 변경은 다른 작업의
  dirty state로 판단해 수정하지 않았다.

---

## 2026-09-09 (12차) — 방 만들기·방 목록 낮 테마와 6자리 방 코드

브랜치: `feat/room-create-list-ui` (`origin/develop` `8984d7c` 위)

### 요청

시안 3장(`Client/Art/UI/Mockups/`)대로 방 생성·방 목록을 다시 만들 것. 명세를 먼저 쓰고
열린 질문을 해소한 뒤 구현.

### 명세

`Client/Docs/UI/ROOM_BROWSER_UI.md` 를 이 세 화면의 소유 문서로 새로 만들었습니다.
`MAIN_PAGE_UI.md` §4는 그쪽을 가리키는 한 문단으로 줄여 서로 경쟁하지 않게 했습니다.

결정 사항: 게임 호스트→방 만들기 / 온라인 플레이→방 목록 / 게임 참가→랜덤 참가 유지,
라운드는 `gameModeIdentifier`에 3·5, 최대 인원 4 고정, 방 코드는 서버 6자리 발급,
Esc는 `UIModal` 가상 훅 + 바깥에서 호출.

### 한 일

- **UI 4종 재작성** — `UI_CreateRoom`, `UI_RoomJoin`, `UI_StartRoomRow`,
  `UI_RoomPasswordModal`. 선택기(`UIOptionSelector`)와 검증기(`RoomTitleValidator`,
  `RoomPasswordValidator`)를 새로 두고, 세 화면에 흩어져 있던 비밀번호 판정 복사본을
  하나로 모았습니다.
- **방 제목 문자 규칙을 클라이언트에 도입** — 서버 `Room::ValidateRoomTitle`이 한글·영문·
  숫자·공백만 받는데 클라이언트가 검사하지 않아 느낌표 하나로 서버까지 갔다 왔습니다.
- **Esc** — `UIModal.OnEscape` 가상 훅, `UIManager.TopModal`, 입력은 `GameInstance`가 한 곳에서
  읽고 맨 위 모달에만 전달합니다. 모달마다 키를 읽으면 여러 개가 함께 닫힙니다.
- **방 만들기가 메인 메뉴를 닫지 않게** 함(시안대로 우측에 겹침). 대신 뒤쪽 간판이
  눌리지 않도록 `UI_StartBG.SetMenuInteractable`로 잠급니다.
- **6자리 방 코드 (서버 포함)** — `RoomTypes.h`에 범위 상수, `Room`에 코드 보관,
  `RoomManager`가 살아 있는 방 사이 유일성을 지켜 발급하고 방이 사라지면 회수합니다
  (역인덱스 `m_roomIdsByCode`, 재시도 상한 10회). 와이어는 `RoomSummaryPrefix` 14→18,
  `S2CRoomCreateResponsePacket` 16→20.
- **`PACKET_SPEC.md`의 기존 누락 3건 기록** — `creatorEntityIdentifier`(§1001),
  `hostNickname`(§1003), `entityIdentifier`(§1005). 셋 다 양쪽 코드에는 있는데 문서에만
  없었고, §1005는 그 때문에 뒤 offset이 2씩 밀려 있었습니다.
- DayTheme PNG 16장을 `Assets/Game/UI/RoomBrowser/Textures/`로 들이고
  `RoomBrowserUIBuilder`(에디터 메뉴 `Tools/SSketch/Room Browser UI 재생성`)를 만들었습니다.

### 검증 — 실제로 돌린 것

- C++ **Debug x64 전체 빌드 통과**. `static_assert(RoomSummaryPrefix == 18)`,
  `S2CRoomCreateResponsePacket == 20`이 컴파일 단계에서 레이아웃을 확인해 줍니다.
  새 경고 없음(DummyClient `pch.h`의 C4067은 기존 것).
- `Server.exe` + `DummyClient.exe`로 **실제 왕복**: 방 생성 성공, 서버 로그에
  `room_code=243098`(6자리 범위 안). 방 목록 응답 `RoomCount: 1 / PacketSize: 48`로
  18바이트 프리픽스 확인. 종료 시 `room_deleted`까지 확인.
- 골든 바이트는 손으로 세지 않고 독립 스크립트로 재계산해 대조했습니다.

### 검증 — 하지 못한 것

- **Unity는 하나도 돌리지 못했습니다.** 이 세션 내내 UnityMCP가 ConnectionRefused였습니다.
  컴파일, EditMode(`PacketGoldenTests` 포함), Play Mode, 프리팹 재생성 전부 미확인입니다.
- 그래서 `RoomBrowserUIBuilder`는 **한 번도 실행되지 않은 스크립트**입니다. 프리팹의 자식
  이름이 바인딩 enum과 맞는지도 아직 확인되지 않았습니다.

### 다음 사람이 할 일

1. Unity를 열어 컴파일 → `Tools/SSketch/Room Browser UI 재생성` 실행 → Console 확인.
2. `PacketGoldenTests` EditMode 실행.
3. StartScene Play Mode에서 서버를 띄우고 방 생성·목록·검색·비밀방 참가를 눌러 볼 것.
4. **밤 스킨 미해결** — 메인 화면에는 낮/밤 전환이 있는데 방 창은 낮 한 벌뿐입니다.
5. `gameModeIdentifier`를 라운드로 쓰는 건에 대해 서버 담당 확인을 받을 것
   (`ROOM_BROWSER_UI.md` §3.2의 SceneIdentifier 겹침 위험).

---

## 2026-09-10 (11차) — 마을 아래에 대기 마당을 만들고 텔레포트로 연결

### 요청

"지금 맵 아래에 대기방을 만들어 줄 수 있어? 누구나 그림 그릴 수 있는 화판 4개가 있고,
사방이 산으로 높게 막혀 있으며, 스킨을 바꿀 수 있는 거울이 4개. 에셋이 있으면 활용하고.
텔레포트 장치를 만들어서 테스트하기 좋게 임시로." → 이어서 "이거 프리팹으로 만들어야
하는 건 알지?"

### 먼저 확인한 것

- **대기실 자체는 이미 있습니다** — `WaitingRoomScene` + `DevWaitingRoomStage`(지형·캐릭터
  조립) + `UI_WaitingRoom`(스킨 변경 요청). 그래서 "맵 아래 + 텔레포트"로 만들지, 기존
  씬을 꾸밀지 물어 **맵 아래**로 정했습니다.
- **`SkinId` 는 서버로 보내는 숫자일 뿐 캐릭터 외형과 연결된 코드가 없습니다.**
  `LOCAL_PLAYER_CAT/DOG/BUNNY/CHICK/PIG/BLACKCAT` 프리팹은 카탈로그(101~107)에 있는데
  스킨 번호로 고르는 곳이 없습니다. 거울은 그 연결을 처음 만드는 셈이라, **로컬 외형만**
  바꾸고 서버에는 알리지 않습니다(규약이 생기면 거기서 함께 보내면 됩니다).

### 만든 것

| 파일 | 역할 |
|---|---|
| `Features/WaitingYard/Config/WaitingYardConfig.cs` + `.asset` | 배치 수치. `MapLayoutConfig` 처럼 파생값은 프로퍼티, 어긋난 값은 `OnValidate` 가 경고 |
| `Features/WaitingYard/Runtime/WaitingYardBootstrap.cs` | 마당 프리팹을 지하에 놓고 거울·승강장에 값 주입 |
| `Features/WaitingYard/Runtime/SkinMirror.cs` | 거울 하나 = 캐릭터 한 종 |
| `Features/WaitingYard/Runtime/TeleportPad.cs` | 승강장 (**임시**) |
| `Features/WaitingYard/Prefabs/PF_WaitingYard / PF_SkinMirror / PF_TeleportPad` | 형상 |
| `Tools/Editor/WaitingYardBuilder.cs` | 위 프리팹 3장을 설정값대로 조립 + 카탈로그 등록 |

`ePrefabId` 650/651/652 추가, `PrefabCatalog` 등록, `InGameEntryPoint` 에
`_waitingYardConfig` · `_buildWaitingYard` 추가 후 `InGameScene` · `InGameSandbox` 에 연결.

### 왜 이렇게 했는가 (되짚을 만한 판단 셋)

1. **마당은 프리팹 한 장.** 절차적으로 조립하면 Project 창 썸네일로 확인할 수 없습니다
   (PREFAB_AUTHORING_RULES 2-1). 대신 **좌표는 설정이 진실**이어야 하므로 조립을
   에디터 도구가 설정을 읽어서 합니다 — 반경을 바꾸고 메뉴를 다시 누르면 프리팹이
   따라옵니다. 산 스케일은 마을과 같이 실측해서 맞추므로 산 프리팹을 갈아도
   "산 폭 > 이웃 간격" 보장이 유지됩니다.
2. **거울은 캐릭터를 다시 만들지 않습니다.** 로컬 플레이어에는 EntryPoint 가 붙인
   `PlayerInteractor`, 카메라 추적 대상, 호스트 권위 바인딩이 걸려 있어 프리팹을 새로
   만들면 그 연결을 전부 다시 걸어야 합니다. 그래서 루트는 두고 `CharacterRig.VisualRoot`
   아래만 교체하고, 새로 만든 `CharacterRig.Rebind` 로 외형·Animator·머리·양손을 한 번에
   다시 겁니다(하나만 바꾸면 무기가 옛 뼈에 붙습니다).
3. **화판은 `_freeDraw` 플래그.** 마을 이젤은 페이즈(낮/밤)와 소유권을 봅니다. 마당에는
   낮도 밤도 라운드도 없어 그 규칙을 그대로 두면 아무것도 못 그립니다. 별도 클래스를
   만드는 대신 `PaintingEasel` 에 기본값 false 인 플래그를 하나 두었습니다.

### 걸렸던 것 — 도착 지점 정면이 두 번 막혔다

처음에는 승강장에서 내리면 **이젤 뒷판**이 정면을 가렸고(링 0도에 이젤), 이젤 링을 45도
돌리자 이번엔 **거울**이 같은 자리를 막았습니다(거울 링이 0도). 두 링을 모두 45도로
맞춰 180도 방향(들어오는 길)을 비웠습니다. Play Mode 에서 앞으로 밀어 보기 전까지는
드러나지 않는 종류의 문제라, 배치를 바꾸면 **걸어서 들어와 보는 것**을 권합니다.

### 검증 — 실제로 돌린 것과 안 돌린 것

**돌린 것**

- 컴파일 0건. 빈 씬에 `PF_WaitingYard` 인스턴스화 → 누락 스크립트 0 · 누락 머티리얼 0,
  구성(바닥·산 14·화판 4·거울 4·승강장 1) 확인.
- `InGameSandbox` Play Mode 전 구간: 마을 승강장(14,0,0) → 마당 도착(0,-300,-15) →
  중심 쪽으로 20.8m 보행 → 계속 밀어 중심 22.5m 에서 산이 막음(안쪽 면 24m) →
  화판 4개 전부 `CanInteract=true` → 거울 4개로 고양이·강아지·토끼·병아리 교체(외형
  계층이 실제로 바뀌는 것을 `CharacterRig.VisualRoot` 이름으로 확인) → 돌아가는
  승강장으로 마을(16.5,0,0) 복귀.
- 마을 승강장 자리가 장식 바위에 막히지 않는지 캡슐로 확인(겹침 0, 사방 접근 가능).

**안 돌린 것**

- **키보드 E 로 직접 눌러 보지는 않았습니다.** 코드에서 `Interact()` 를 호출해
  검증했습니다. `PlayerInteractor` 의 탐색 반경·프롬프트 표시까지는 확인하지 않았습니다.
- 화판에서 실제로 붓질해 그림을 그려 보지 않았습니다(상호작용 가능까지만 확인).
- 멀티플레이·호스트 권위 상태에서의 거울 동작은 확인하지 않았습니다. 원격 캐릭터의
  외형은 바뀌지 않습니다 — 로컬 전용입니다.

### 다음 사람이 할 것

1. 키보드로 한 바퀴 돌아 볼 것(E 프롬프트가 제대로 뜨는지).
2. 스킨을 서버와 잇는다면 `SkinMirror.Interact` 에서 `IRoomInteractionService.ChangeSkinAsync`
   를 함께 호출하고, `SkinId ↔ ePrefabId` 표를 어디에 둘지 정할 것.
3. 정식 대기실 흐름이 붙으면 `TeleportPad` 와 `WaitingYardBootstrap.BuildVillagePad`,
   `InGameEntryPoint._buildWaitingYard` 를 지울 것.

## 2026-09-09 (10차) — 오두막 4채에 실내 가구를 넣음

### 요청

"메인 맵에 내가 직접 들어갈 수 있는 집을 만들어 줘. 너가 직접 에셋을 활용해서 만들면
좋고. 인테리어까지 되면 좋겠어." → 범위는 **4채 전부**, 컨셉은 **화가의 작업실 + 살림**
(선택지로 확인받음).

### 먼저 확인한 것 — 집은 이미 있었다

만들기 전에 `Features/Drawing` 과 `Features/Map` 을 읽어 보니 필요한 것이 대부분 있었다.

- `DrawingSliceBootstrap.BuildVillage` 가 반경 48m 링에 오두막 4채(`COTTAGE_CABIN_BIG` /
  `COTTAGE_CABIN_SMALL` 교차)를 문이 마을 중심을 보도록 세운다.
- `HouseDoor` 가 다가가면 문을 열고, `DoorLock` 이 라이벌 집에 자물쇠/도어락을 단다.
- `HouseDoorSplitter` 의 variant 표에 오두막 2종이 `Enterable = true, HasFloor = true` 로
  적혀 있다 — 문 구멍이 있고, 벽 안쪽 면(backface)을 추가했고, 기둥 위 바닥과 계단이
  벤더 메쉬에 이미 있다.
- 그런데 `Interior` 컨테이너에는 `InteriorLight`(점광원) 하나뿐, **가구가 0개**였다.

즉 "들어갈 수 있는 집"은 이미 완성돼 있었고, 비어 있던 것은 인테리어뿐이었다.

### 실측값 (눈대중 대신 잰 것)

프리뷰 씬에 프리팹을 올리고 `Physics.queriesHitBackfaces = true` 로 레이캐스트했다.

| | 바닥 y | 실내 x | 실내 z | 천장 | 문 구멍 |
|---|---|---|---|---|---|
| Small | 1.02 | -1.69 ~ 1.88 | -0.74 ~ 3.08 | 4.67 | -Z, x -1.0~-0.3 (폭 0.8m) |
| Big | 1.20 | -3.80 ~ 4.00 | -3.50 ~ 4.69 | 6.88 | -Z 중앙 2짝, x -1.0~0.9 |

두 오두막 모두 **기둥 위에 올라앉아 있어 바닥이 지면(y=0)이 아니다.** 문 앞에는 0.17m
단차의 계단이 있어 플레이어 `stepOffset` 0.30m 로 오를 수 있다.

### 바꾼 것

- **새 파일** `Assets/Game/Tools/Editor/CottageInteriorBuilder.cs` —
  `Tools > Third Party > 7. 오두막 실내 가구 배치`. 오두막별 배치표를 들고
  `Interior/Furniture` 를 지웠다 다시 만든다(몇 번 눌러도 같은 결과).
  **도구로 만든 이유**: `HouseDoorSplitter.SplitAll` 이 `Interior` 를 통째로 지우므로
  (같은 파일 420행) 문 분리를 다시 돌리면 손으로 놓은 가구는 사라진다.
- **프리팹 2개** `PF_CottageCabin_Small`(가구 10점) · `PF_CottageCabin_Big`(23점).
- **에셋 반출** polyperfect 가구 18종 + 의존성을 `ThirdPartyUsed/` 로
  (`GetDependencies` → `MoveAsset`). 목록은 `Docs/THIRD_PARTY_USED_LIST.md`.

### 되돌린 판단 두 개 (남겨 둘 가치가 있는 것)

1. **`Furniture_M`(현대 가구) → `Fantasy_M`(목재).** 처음에 옷장·책장·의자·체커 러그를
   `Furniture_M` 에서 골랐는데 렌더해 보니 **흰색 모던 가구가 통나무집 안에서 튀었다.**
   `ASSET_SELECTION.md` 가 중세 집 때 겪었다고 적어 둔 그 톤 불일치와 같은 종류다.
   같은 팩 `Fantasy_M` 에 목재 침대·의자·탁자·책장·카펫이 다 있어 전량 교체했다.
   소파만 남겼다(Fantasy 에 소파가 없고 크림색이라 튀지 않는다).
2. **벽난로 제거.** 이 팩의 Fireplace 3종은 전부 야외 모닥불(돌무더기+장작)이다.
   실내 난방기로 보이지 않아 촛대·샹들리에로 대체했다.

### 걸렸던 것 — Small 오두막은 가구 하나가 동선을 좌우한다

첫 배치(12점)에서 **문 안쪽에서 걸어 닿는 면적이 2.4m2** 였다. 3.6 x 3.8m 방에서
플레이어 반지름 0.3m 만큼 모든 콜라이더 둘레가 부풀기 때문이다(침대 하나가 halo 포함
4.4m2 를 먹는다). 침대를 뒷벽에 가로로 눕히고 큰 주전자·책장을 빼서 10점으로 줄이니
**4.7m2** 가 됐고 침대 옆·이젤 앞·방 중앙에 모두 걸어 닿는다. Big 은 29.6m2 로 넉넉하다.

### 검증 — 실제로 돌린 것과 안 돌린 것

**돌린 것**

- 컴파일: 에러 0건 (기존 경고만).
- 자동 기하 검사(프리뷰 씬): 벽 관통 · 천장 관통 · 바닥 아래로 꺼짐 · 가구끼리 겹침 ·
  문 앞 통로 침범 → **최종 0건.**
- 물리 검사: 실제 플레이어 `CharacterController`(r 0.30, h 1.65, step 0.30)와 같은
  캡슐로 문 통과 판정과 보행 가능 영역 flood fill.
- 실내 렌더 캡처 2장(URP 는 `Camera.Render()` 가 비어 나와 Unity 6의
  `Camera.SubmitRenderRequest` 를 써야 한다).

- **Play Mode 실보행 (`InGameSandbox`)**: 실제 `LocalPlayer_UnityChan` 을 문 밖에 세우고
  게임 모터와 같은 순서(수평 Move → 수직 Move)로 걸려 보았다.
- **네 채 Big 전환 후 재확인(최종)**: 마을 4채가 모두 `Building_Cabin_Big_Body` 로,
  각각 가구 23점을 달고 생성된다. `Cottage_North` 에 문 밖 로컬 z=-5.94 에서
  방 안쪽 z=+4.24 까지 **걸어 들어가는 것을 확인**했고, 실내와 마을 전경을 게임 화면으로
  캡처했다. 산·나무와 겹치지 않는 것도 전경 캡처로 확인했다.

**안 돌린 것**

- 그림 배달(`House` 트리거)·도어락과 가구의 상호작용은 확인하지 않았다. 가구는 전부
  `Interior` 밑의 장식이고 트리거를 건드리지 않지만, 실제로 눌러 보지는 않았다.
- 밤 조명은 확인하지 않았다.

### Play Mode 에서 드러난 것 — Small 오두막은 실제로는 못 들어간다

가구와 무관한 **기존 형상 문제**를 찾았다. 인테리어 자체는 양쪽 다 정상이다.

- **Big(`Cottage_East`) 정상.** 문 밖 로컬 z=-4.8 에서 방 끝 z=+4.2 까지 걸어 들어갔고
  좌우 이동도 막힘이 없다.
- **Small(`Cottage_North`) 막힘.** 계단은 오른다(y 0 → 1.02). 그런데 **문턱 z≈-0.6 에서
  멈춘다.** 통과 폭이 캐릭터 지름 0.60m 대비 0.75~0.80m 뿐인데 그 자리에 바닥보다
  **0.25m 높은 문턱**이 겹쳐 있다. `stepOffset` 을 0.30 → 0.50 으로 올려도, 문턱에 27도
  경사 BoxCollider 를 대 줘도 통과하지 못했다(둘 다 임시로 시험하고 원복했다).

  즉 `HouseDoorSplitter` variant 표의 `Enterable = true` 는 **Small 에 대해서는 사실이
  아니다.** 이 문서를 읽는 사람이 "들어갈 수 있다"고 적힌 것만 보고 넘어가지 않도록
  `CURRENT_STATE.md` 에도 같은 내용을 적어 두었다.

### 다음 사람이 할 것

1. **밤 조명을 볼 것** — 아래 "확인 완료" 참고. 실내가 낮에도 어두운 편이다.
2. 밤에 실내가 얼마나 어두운지 볼 것. `InteriorLight` 는 점광원 하나(intensity 2.2)이고
   촛대·샹들리에는 지금 **불빛이 없는 장식**이다. 어두우면 촛대에 작은 point light 를
   달면 된다.

## 2026-09-09 (9차) — 로고를 낮·밤 공용으로, 그리고 크기 축소

### 요청

"로고가 낮 밤 위치가 좀 많이 다른거같아 검증 시작" → "ssketch 써진 왼쪽 상단 로고
사이즈만 조절하면 될꺼같아" → "로고 크기가 낮 밤일때 계속 달라지는데?"

### 처음에 본 것 (부분적으로만 맞았다)

로고 상자는 870×290, 즉 **3:1** 이었습니다(낮 그림 2172×724 에 맞춘 값). 밤 그림은
1991×789 = **2.523:1** 이라 `preserveAspect` 가 높이를 채우고 폭을 731.8 로 줄입니다.
Unity 의 `preserveAspect` 는 가운데가 아니라 **피벗 기준**으로 밀기 때문에
(`rect.x += (oldWidth - newWidth) * pivot.x`) 피벗 (0,1) 인 로고는 왼쪽에 붙습니다.
그래서 밤 로고 **종이**가 낮보다 왼쪽으로 24px, 폭 11% 작게 나왔습니다.

`night_logo.png` 를 2373×791(3:1)로 패딩해 종이를 맞췄고, 실측으로 종이 왼쪽 끝이
낮 30/34/32 · 밤 30/35/40 까지 붙었습니다(고치기 전 밤 19/24/28). **그런데 사용자는
여전히 크기가 다르다고 했고, 그 말이 맞았습니다.**

### 실제 원인

두 그림을 같은 상자(750×250)에 렌더해 잉크만 뽑아 겹쳐 봤습니다(빨강=낮, 파랑=밤).

- 밤 "SSketch" 는 위로 올라가 있고 왼쪽이 더 크다
- 낮은 오른쪽 "ch" 가 더 멀리 뻗는다
- 밤 부제("Sketch Together…")가 낮 부제("Draw Together…")보다 확실히 크고 높다

**두 로고는 같은 그림의 변형이 아니라 따로 그린 그림입니다.** 글자 폭과 자간 자체가
달라서 어떤 배율·평행이동으로도 겹치지 않습니다. 캔버스 여백으로 종이를 맞추면
종이만 맞고 글자가 어긋납니다 — 사용자가 본 것이 그것입니다.

### 한 일

1. **패딩을 되돌렸습니다.** `night_logo.png` 는 `Art/`·`Assets/` 양쪽 다 원본(1991×789)
   그대로입니다.
2. **로고만 밤 그림을 쓰지 않습니다.** `ConfigureSkin` 의 로고 항목에서 Night 를 null 로
   두어 낮·밤 모두 `Logo_dog_v2` 를 씁니다. 사용자가 고른 선택지입니다.
   안 쓰게 된 `NightLogoPath` 상수와 임포터 호출은 지웠습니다.
3. **로고 상자를 870×290 → 750×250** 으로 줄였습니다. 290 일 때 로고 아래끝(y 301)과 맨
   위 간판이 보이기 시작하는 지점(y 288)이 13px 밖에 안 떨어져 붙어 보였습니다. 이제 53px.

### 정한 것과 이유

**`MinCanvasScaleGuard._maxCompensation` 은 1.02 로 두었습니다.** 상자를 줄여 1.105 까지
올릴 여지가 생겼지만, 올리면 작은 창에서 보정이 로고를 도로 키웁니다 — 1.10 이면
750×250 이 825×275 가 되어 예전 870×290 과 별 차이가 없어집니다. 실제로 1.10 을 넣어
게임 뷰(895×484)에서 그렇게 되는 것을 확인한 뒤 되돌렸습니다.

**밤 로고를 버린 것이 아닙니다.** `night_logo.png` 는 그대로 있고 참조만 없습니다
(참조가 없으면 빌드에도 안 들어갑니다). 다시 그릴 때의 조건은 **캔버스 3:1** 과
**낮 로고와 같은 글자 위치·크기** 입니다. 그 두 가지가 맞으면 `ConfigureSkin` 의
로고 항목에 `NightLogoPath` 를 되돌려 넣기만 하면 됩니다.

### 검증

- 빌더 재실행 성공, Console 에러 0건.
- Play 모드에서 낮·밤 모두 로고 스프라이트 `Logo_dog_v2`, 박스 750×250, scale 1.02,
  색 흰색으로 **완전히 동일**함을 확인 — 토글해도 움직일 수 없는 상태입니다.
- 낮·밤 캡처 확인. 밤 배경 위에서도 낮 로고가 튀지 않습니다(간판들도 같은 밝기).
- 취향값은 쓰지 않았습니다(`Apply(..., remember: false)`) — 다음 실행은 낮.

### 확인하지 못한 것

- **빌드**, **다른 해상도**. 다만 로고가 작아져 맨 위 간판과의 여유가 13px → 53px 로
  늘었으므로 세로가 짧은 창에서 먼저 깨지던 자리는 나아졌습니다.
- 밤 배경에서 낮 로고를 **톤다운할지** 정하지 않았습니다. 지금은 원본 밝기 그대로입니다.
  닉네임 간판·환영 상자처럼 `NightTint`(#A7A3B4)를 걸 수도 있습니다 — 스왑 한 줄입니다.

### 7차 정정 — PNG 는 LFS 를 탑니다

7차의 "확인하지 못한 것"에 *"`.gitattributes` 의 LFS 대상은 `*.tga/*.fbx/*.psd/*.ai` 뿐이라
PNG 는 LFS 를 타지 않는다"* 고 적혀 있는데 **틀렸습니다.** `.gitattributes` 가 두 개이고,
저장소 루트의 것만 그렇습니다 — `Client/.gitattributes` 가 `*.png` 를 포함합니다.
`git check-attr filter -- <경로>` 로 확인했고, 이번에 들어온 밤 텍스처 10장 전부
`filter: lfs` 로 나옵니다. 이미 커밋돼 있는 `select_host.png` 도 저장소에는 LFS
포인터로 들어가 있습니다. 커밋 전에 팀이 정할 문제가 아니었습니다.

---

## 2026-09-09 (8차) — 낮/밤 전환을 "화면 아무 곳이나 클릭"으로

### 요청

"누르면 버튼이 안 보여, 그냥 메인화면의 버튼을 제외한 아무 부분이나 누르면 밤으로
바뀌게 해줘."

### 한 일

7차가 우상단에 만든 `DayNightToggleButton`(빌트인 UISprite 회색 상자)을 지우고, 화면을
덮는 투명 버튼 `SkinToggleArea` 로 바꿨습니다. 간판·팝업을 뺀 아무 곳이나 누르면
낮/밤이 바뀝니다.

- `MainPageUIBuilder.ConfigureSkin` — 옛 버튼을 `DestroyImmediate` 로 지우고(빌더가
  `GetOrCreate` 라 이름이 같지 않으면 옛 오브젝트가 씬에 남습니다) `SkinToggleArea` 를
  만듭니다. 화면 전체 스트레치, `color = clear`, `raycastTarget = true`,
  `transition = None`, `navigation = None`.
- `SendBackdropToBack` — 배경을 0번으로 내린 뒤 `SkinToggleArea` 를 **1번**으로 놓습니다.
- `MainPageSkin` — `_toggleButton`/`_toggleLabel`/`_toggleBackground` 와 토글 색 4개를
  걷어내고 `_toggleArea` 하나로 줄였습니다. `using TMPro` 도 필요 없어져 제거.

### 정한 것과 이유

**클릭 영역을 맨 위가 아니라 배경 바로 위에 깝니다.** uGUI 는 맨 위 그래픽이 클릭을
먼저 먹습니다. 그래서 간판(자식 12번 `MenuPanel` 안)·닉네임 카드(9번)·제작진 판(13번)이
모두 이 영역(1번)보다 위에 있어, 그것들을 누르면 원래 동작만 하고 스킨은 그대로입니다.
"버튼을 제외한 아무 부분"이 코드 조건문이 아니라 **그리는 순서로** 지켜집니다.

**`transition = None` 으로 둡니다.** `UI_StartBG.OnInitialize` 가 자식 버튼 전부에
공통 호버 색을 걸기 때문에, ColorTint 를 켜 두면 화면 전체가 눌린 색으로 덮입니다.

**투명해도 클릭은 받습니다.** uGUI 레이캐스트는 알파를 보지 않습니다
(`alphaHitTestMinimumThreshold` 를 설정했을 때만 봅니다).

**의도치 않은 클릭도 `PlayerPrefs` 에 저장됩니다.** 그대로 두었습니다 — 그 클릭은 화면이
눈에 띄게 바뀌므로 사용자가 본 상태와 다음에 뜰 상태가 어긋나지 않습니다.

### 검증

- 재컴파일 에러 0건(경고는 전부 ThirdParty·테스트의 기존 것), `Tools/UI/Build Main
  Page V2` 재실행 성공, StartScene 저장됨.
- 씬 구조 확인: 자식 0 `MainPageBackdrop` → 1 `SkinToggleArea`(raycast on) → 2 로고 …
  12 `MenuPanel` → 13 `CreditsPanel`. 옛 `DayNightToggleButton` 없음.
- Play 모드에서 `EventSystem.RaycastAll` 로 맨 위 대상 확인 — 간판 세 곳(호스트·온라인
  플레이·종료)은 각 간판이, 로고·환영 상자·빈 배경·우상단(옛 버튼 자리)은
  `SkinToggleArea` 가 맨 위.
- 실제 `pointerClick` 3회로 낮 → 밤 → 낮 → 밤 전환과 `PlayerPrefs` 기록(1) 확인.
- 낮·밤 캡처 2장(895×484)으로 버튼이 사라졌고 스킨이 갈리는 것을 눈으로 확인.
- 테스트로 켠 밤 취향값은 지웠습니다 — 다음 실행은 낮으로 시작합니다.

### 확인하지 못한 것

- **빌드**, **다른 해상도**. 7차와 같습니다.
- 화면에 "누르면 바뀐다"는 **안내가 없습니다.** 버튼이 사라져 발견 가능성은 오히려
  떨어졌습니다. 필요하면 작은 힌트 문구나 첫 진입 시 한 번만 뜨는 안내를 붙여야 합니다.
- 7차 절의 "오른쪽 위 토글 버튼" 서술은 그때의 기록이라 그대로 두었습니다.
  지금 상태는 `CURRENT_STATE.md` 를 보십시오.

---

## 2026-09-09 (7차) — 메인 화면 밤 스킨

### 요청

"메인페이지를 하나 더 만들어야 하는데 `Client/Art/UI/main_canvas` 밑에 night main canvas가
있어." 이어서 정한 것 넷: **① 같은 StartScene 에서 낮/밤 전환**(화면을 늘리지 않음),
**② 전환은 화면의 토글 버튼으로 수동**, **③ 온라인 플레이 = 방 목록, 제작진 = 팝업**,
**④ 밤 세트에 없는 닉네임 간판은 낮 것을 어둡게 톤다운**.

### 한 일

- 밤 그림 8장(`night_background/logo/host/enter/online/config/maker/exit`)과, 낮 원본
  폴더에만 있고 `Assets/` 로 들어오지 않았던 `select_online`·`select_maker` 2장을
  `UI/StartScene/Textures/MainPage(/Night)` 로 반입.
- `UI/StartScene/Runtime/MainPageSkin.cs` 신규 — 이미지별 낮·밤 스프라이트 짝을 들고
  한 번에 갈아 끼웁니다. 오른쪽 위 토글 버튼이 바꾸고 선택은 `PlayerPrefs` 에 남습니다.
- `MainPageUIBuilder` 확장 — 간판 7장 배치, 제작진 판(`CreditsPanel`) 조립, 토글 버튼
  생성, `MainPageSkin` 의 짝 채우기.
- `UI_StartBG` — `CreditsPanel`·`CreditsCloseButton` 바인딩, `ShowCredits()`, 그리고
  상태 문구를 환영 상자에 띄우는 `RenderWelcome()`.
- `MainMenuEntryPoint.OnMakersRequested` 가 로그 대신 실제로 판을 엽니다.
- `MinCanvasScaleGuard` NRE 수정(아래 참고).

### 정한 것과 이유

**화면을 하나 더 만들지 않았습니다.** 버튼과 흐름이 낮·밤에 완전히 같아서, 화면을 두 벌로
늘리면 버튼 하나를 고칠 때 두 곳을 고쳐야 하고 한쪽만 고친 채 넘어가는 일이 반드시
생깁니다. 바뀌는 것은 **그림뿐**이라 스킨 컴포넌트가 맞습니다.

**짝을 코드가 아니라 컴포넌트에 직렬화했습니다.** 런타임이 경로 문자열로 에셋을 찾지
않게 하려는 것입니다(`UI_DEVELOPMENT_RULES.md` 9절). 채우는 것은 빌더이므로 배치의
주인은 여전히 도구 하나입니다.

**간판이 5장 → 7장이 되면서 기둥을 내리고 간격을 좁혔습니다**(y -55 → -85, 간격
106 → 92). 처음에는 간격만 96 으로 줄였는데, 캡처를 보니 맨 위 간판이 로고의
"Draw Together, Play Together" 줄을 덮고 있었습니다. 아래쪽(환영 상자까지)에 여유가
있어 기둥 전체를 내리는 쪽으로 해결했습니다.

**간판 글자와 동작이 한 곳에서 엇갈립니다 — 알고 넘어가야 합니다.** 요청대로 "온라인
플레이"를 방 목록에 붙였는데, 방 목록은 원래 "게임 참가"(`JoinRoomButton`)가 하던
일입니다. 겹치므로 남는 "게임 참가" 간판을 그동안 꺼져 있던 **랜덤 참가**에 붙였습니다.
바꾸려면 `ConfigureMenu` 에서 두 줄의 스프라이트 경로만 맞바꾸면 됩니다.

**제작진 이름은 커밋 로그에서 뽑았습니다** (`MainPageUIBuilder.CreditNames`).
표기·역할은 팀이 확인해 고쳐야 합니다.

### 인게임에서 드러난 것 둘

1. **연결 안내가 어디에도 보이지 않았습니다.** "랜덤 참가 중..."은 버튼 안 라벨에 쓰는데
   간판에 그림이 깔린 뒤로 그 라벨들은 전부 꺼져 있고, 연결 상태를 적던 `StatusLabel` 은
   닉네임 카드 안이라 메인에서는 가려집니다. 메인에서 늘 보이는 자리가 환영 상자뿐이라
   그 자리를 상태 표시로 함께 쓰게 했습니다.
2. **`MinCanvasScaleGuard` 가 플레이 진입 때 NRE 를 냈습니다.** `OnValidate` 가
   `OnEnable` 보다 먼저 돌면 `_rect` 가 비어 있습니다. 이 작업 이전부터 있던 것이지만
   메인 화면 콘솔에 그대로 뜨므로 함께 고쳤습니다(캔버스와 같은 늦은 초기화).

### 검증

- 재컴파일 에러 0건, `Tools/UI/Build Main Page V2` 실행 성공, StartScene 저장됨.
- Play 모드에서 캡처로 확인: 낮 스킨(간판 7장이 로고·환영 상자와 겹치지 않음), 밤 스킨
  (배경·로고·간판 6장이 밤 그림으로, 닉네임 간판과 환영 상자는 톤다운), 제작진 팝업.
- 실제 `onClick` 으로 눌러 확인: 토글(낮 → 밤 → 낮, `PlayerPrefs` 0/1 기록),
  제작진 버튼(`MakersRequested` → 판 열림) → 닫기 → 다시 열기.
- 콘솔을 비우고 다시 플레이 진입해 **에러·경고 0건** 확인.
- 테스트로 켰던 밤 취향값은 지웠습니다 — 다음 실행은 낮으로 시작합니다.

### 확인하지 못한 것

- **빌드**. 에디터에서만 확인했습니다.
- **다른 해상도**. 캡처는 895×484 게임 뷰 하나뿐입니다. 간판 일곱 장이 로고와 환영 상자
  사이에 들어가는 여유가 크지 않으므로, 16:9 가 아닌 창에서 한 번 더 봐야 합니다.
- 설정(`SettingsButton`)은 여전히 로그만 찍습니다 — 이번 범위 밖입니다.
- 새로 들여온 PNG 10장이 약 17MB 입니다. `.gitattributes` 의 LFS 대상은
  `*.tga/*.fbx/*.psd/*.ai` 뿐이라 **PNG 는 LFS 를 타지 않습니다.** 커밋 전에 팀이
  정할 문제입니다.

---

## 2026-09-09 (6차) — 아침 평가를 마을 한가운데 기둥으로

### 요청

"기존 아침 평가는 UI를 띄워주는 형태잖아. 아침에는 가운데에 기둥을 하나 놓고, 거기에
그림을 4방향으로 걸어서 그 상태에서 각각의 그림에 평가를 남기고 점수를 주는 기능."

### 한 일

아침이 시작되면 마을 한가운데(원점)에 돌기둥이 서고 그 라운드의 그림 네 점이 동/북/서/남
면에 걸립니다. 그림 앞에 서서 `E`를 누르면 **그 한 점의** 평가 카드가 열리고, 점수를
등록하면 카드가 닫힙니다. 네 점을 모두 평가하면 아침 타이머를 기다리지 않고 라운드가
넘어갑니다(예전 슬라이드쇼의 완료 조건과 같습니다).

신규 — `Features/Match/Runtime/`:

- `ReviewPillar` — 기둥을 세우고 그림을 걸고, 다 평가했는지 셉니다.
- `ReviewStand` — 그림 한 점 앞의 `IInteractable`(E). 트리거 구를 그림 정면으로 0.5m
  밀어 두었습니다.
- `MorningReviewStage` — 기둥과 카드의 조립·정리. MonoBehaviour가 아니고
  `PhaseController`가 소유합니다.

수정:

- `UI_MorningReview` — 큐(네 점 슬라이드쇼)를 걷어내고 **한 점짜리 카드**로. 이미 낸
  점수·한줄평을 되살려 수정할 수 있고, ESC로 점수 없이 닫힙니다. 이벤트가
  `ReviewCompleted`/`Submit` → `Submitted`/`CloseRequested`로 바뀌었습니다(완료 판정은
  이제 화면이 아니라 기둥이 압니다). **프리팹은 건드리지 않았습니다** — 바인딩 이름
  그대로 씁니다.
- `PhaseController` — `_reviewView`가 `_reviewStage`로. `OpenMorningReview(uint slotSeed)`
  하나만 늘었고, 아침 HUD에 "평가 n / 4" 줄을 붙였습니다.
- `ePrefabId.REVIEW_PILLAR = 646` + `PrefabCatalog.asset` 3줄. 프리팹은 이미 커밋돼 있는
  polyperfect `Fence_Wall_Pillar_Empire`(경계 담장에 쓰다 만 것)를 가리킵니다 — 새 에셋을
  들여오지 않았습니다. ID를 `BOUNDARY_WALL_PILLAR`와 나눠 둔 이유는 쓰임이 달라서입니다.

### 정한 것과 이유

**자리 순열은 씨앗으로 정합니다.** `MatchDirector.LockOwnership`이 만드는 목록은
`FindObjectsByType` 순서라 클라이언트마다 다를 수 있습니다. 그대로 걸면 같은 "북쪽 그림"이
사람마다 다른 작품이 됩니다. 그래서 (PlayerId, 라벨)로 결정적으로 정렬한 뒤
`MatchPhaseMap.PromptSeed(ruleRevision, roundNumber)`로 섞습니다 — 주제를 넷이 같게 뽑는
그 씨앗입니다. **정렬 순서를 그대로 쓰지 않고 섞는 이유는 익명성**입니다. 고정이면 같은
사람의 그림이 매 라운드 같은 방향에 서서 세 라운드면 원작자가 드러납니다.

셔플은 xorshift32를 직접 씁니다. `UnityEngine.Random`은 전역 상태라 다른 곳의 난수 흐름을
바꾸고, `System.Random`은 같은 씨앗이 같은 수열을 낸다는 보장이 계약에 없습니다.

**평가 수정은 막지 않았습니다.** 서버 계약(`EVALUATION_ROUND_CONTRACT.md` §4-3)이 같은
(제출자, 대상, 라운드)를 덮어쓰기로 정의하므로, 다시 눌러 고치는 것이 규칙과 어긋나지
않습니다. 자리 문구가 "평가 수정 (8점)"으로 바뀝니다.

**그림은 화면만 옮깁니다.** `Painting.ApplyConfirmedPlacement`만 부르고 원장은 건드리지
않습니다 — 소유권은 밤이 끝날 때 `LockOwnership`이 이미 확정했고, 여기서 다시 정하면
정산 근거가 둘이 됩니다. 그림을 기둥의 자식으로 붙이지도 않았습니다: 붙이면 기둥을 치울 때
함께 사라지는데, 아침이 끝나는 순서가 `CloseMorningReview → CommitRound →
CaptureRoundBest → Destroy(painting)`이라 사진을 뜨기 전에 그림이 없어질 수 있습니다.

### 인게임에서 고친 것 두 가지

단위 테스트가 아니라 **캡처를 보고** 나온 문제입니다.

1. **그림이 면에서 20cm 떠 있었다** — 기둥이 팔각이라 X면 반너비(0.73)와 Z면(0.845)이
   다른데, 렌더러 바운즈의 최대치를 네 방향에 똑같이 썼습니다. 걸 높이에서 바깥→중심으로
   레이캐스트해 **실제 면까지** 재도록 바꿨습니다. 기둥 자신의 콜라이더만 인정하고,
   방금 만든 콜라이더가 물리 씬에 없을 수 있어(Unity 6 기본값 `autoSyncTransforms=false`)
   쏘기 전에 `Physics.SyncTransforms()`를 부릅니다.
2. **그림이 너무 높았다** — 1.75m로 잡았더니 윗변이 기둥이 좁아지는 목까지 올라가 뒤가
   비어 보였습니다. 메시 정점을 높이 20cm 띠로 나눠 재 보니 곧은 몸통이 원본 기준
   y 0~1.4(배율 1.6에서 0~2.24)라, 걸 높이를 1.35m로 낮췄습니다.

### 검증

- **EditMode 473건 통과** (실패 0, 건너뜀 6 — 전부 기존 `[Ignore]`인
  `UdpMovementIntegrationTests`). 신규 `ReviewPillarTests` 6건: 들어온 순서가 달라도 같은
  자리, 같은 씨앗 반복 호출 동일, 라운드마다 순열 변화, 구성 보존, 빈 항목 처리,
  **자리 문구에 원작자가 나오지 않음**.
- **Play 모드 실측**(`InGameScene`, 오프라인). 1라운드: 기둥이 원점에 서고 그림 4점이
  네 방향에 걸림 → 카드 열림(제목·주제·"그림 1 / 4"·슬라이더 0~10 확인) → 8/4/5/10점
  제출 → 네 번째에서 라운드가 `Day` 2라운드로 넘어가고 참가자 누적 점수 5/8/10/4로 정산
  → 다음 프레임에 기둥·스탠드·그림이 전부 정리됨. 2라운드에서도 기둥이 다시 섬.
- 그림 앞 1.5m와 2.6m 양쪽에서 `PlayerInteractor`와 같은 방식으로 찾았을 때
  `ReviewStand`가 잡히는 것을 확인 — 집기(3m)보다 평가가 먼저 걸립니다.
- ESC 경로: 카드가 닫히고 점수는 남지 않으며 `PlayerActionGate.IsUIBlocking`이 풀림.
- Console 에러·경고 **0건**(이 작업 관련).

### 확인하지 못한 것

- **두 클라이언트 동시 접속.** 자리 순열이 실제로 넷이 같은지는 단위 테스트가 고정할
  뿐, 실제 방에서는 확인하지 않았습니다. 창의 "참가용 실행 인자 복사"로 두 개를 띄우면
  됩니다.
- 오프라인 2라운드부터는 라이벌 그림이 더 생성되지 않아(`EnsureRivalPaintings`가 죽어
  있음) 기둥에 한 점만 걸립니다. 이 작업 범위 밖의 기존 상태입니다.
- 수감(구치소행) 처리 — `EVALUATION_ROUND_CONTRACT.md` §6이 남겨 둔 그대로입니다.
  수감자에게 평가창이 열리면 안 된다는 규칙은 아직 없습니다.

---

## 2026-09-09 (5차) — 밤하늘 행성 제거

> **베이스 정정.** 이 작업은 `feat/map-dressing` 위에서 했는데 그 브랜치는 이미
> develop 에 병합돼 15 커밋 뒤처져 있었습니다. `feat/sky-day-cycle` 을 develop 에서
> 새로 따 리베이스했고, 그 과정에서 제가 넣었던 `PhaseController.Existing` 을 버리고
> develop 이 먼저 넣은 **`PhaseController.Current`** 를 쓰도록 바꿨습니다 — 같은
> 개념이고 develop 쪽 문서가 더 낫습니다(`Instance` 를 건드리면 `MatchResult.Clear`
> 가 불려 성적표가 지워진다는 경위까지 적혀 있습니다).

### 요청

"목성 없애줄 수 있어?" — 3차에서 넣은 가스 행성을 걷어낼 것.

### 한 일

절반만 끄지 않고 **완전히 제거**했습니다. 재질만 비우면 쓰이지 않는 필드와 메서드가
남아 다음 사람이 "이건 왜 있지" 를 다시 묻게 됩니다.

- `SkyBodies.cs` — `ConfigurePlanet` / `SetPlanet`, 행성 필드 4개, `LateUpdate` 의
  `Place` 호출, `OnDestroy` 의 재질 해제 제거.
- `DayNightController.cs` — `Planet` 헤더와 직렬화 필드 5개(`_planetDiscMaterial`,
  `_planetAngularSizeDeg`, `_planetDirectionEuler`, `_planetDiscColor`,
  `_planetDiscBrightness`), `EnsureSkyBodies` 의 `ConfigurePlanet` 호출,
  `ApplySkyBodies` 의 `SetPlanet` 호출 제거. `EnsureSkyBodies` 의 조기 반환 조건도
  해·달 두 개만 보도록 되돌림.
- `PF_DayNightConsole.prefab` — 관련 직렬화 5줄 제거.
- 에셋 삭제 — `Env_SkyBody_Planet.mat`, `Env_Planet_GasGiant.png` (`.meta` 포함,
  `AssetDatabase.DeleteAsset` 으로 지워 고아 `.meta` 없음).

### 검증

- 재컴파일, Console 에러 0건. 리플렉션으로 `_planetDiscMaterial` 필드와
  `SkyBodies.ConfigurePlanet` 메서드가 **둘 다 사라진 것**을 확인.
- Play 모드 22시: 하늘 원반이 **2개**(SunDisc 비활성 / MoonDisc 활성)로 줄었고, 행성이
  있던 방향(고도 30·방위 310)이 비어 있음을 캡처로 확인. 달·별·성운은 그대로.
- `Assets/Game` 전체에서 남은 행성 참조 0건(무관한 `DoorPlaneTolerance`,
  `BuildingGalleryBuilder` 의 키워드 목록 제외).

### 캡처할 때 걸린 함정 (다음 사람을 위해)

시각을 리플렉션으로 박고 `ApplyLighting` 을 한 번 부르면, 하늘 사진이 바뀌는 시각에서는
**크로스페이드가 막 시작한 상태(`_skyboxBlend = 0`)** 라 A 쪽(이전 하늘)이 찍힙니다.
밤을 찍었는데 낮 하늘이 나오면 이것입니다. 캡처 전에 `_blendSkybox` 의 `_Blend` 를 1로
밀고 `_skyboxBlend` 도 1로 맞추십시오.

### 되살리려면

절차적 행성 지도 생성 코드는 이 저장소에 없습니다. 다시 넣으려면 지도를 새로 만들어야
합니다(값 노이즈로 위도 띠 + 대적점을 그린 뒤 `SkyBody` 셰이더에 `_SphereMap = 1` 로
물리는 방식이었습니다).

---

## 2026-09-09 (4차) — 실제 페이즈 진행과 빌드 검증, 셰이더 스트립 버그 발견·수정

### 요청

"실제 페이즈 진행, 빌드 확인해줘."

### 1. 실제 페이즈 진행 (시각을 손으로 박지 않음)

Play 모드를 켜고 게임이 스스로 도는 동안 2~3초 간격으로 상태를 찍었습니다. 105 + 30
샘플, 총 약 12분. 시각·페이즈·하늘 사진·블렌드·해/달 세기를 한 줄로 기록했습니다.

**시각 계산이 페이즈 진행률과 정확히 맞습니다.** 예: t=24.6초, 낮 남은 시간 95.3초 →
진행률 20.6% → `Lerp(8, 17, 0.206)` = 9.85시, 로그 값과 소수점까지 일치.

| 사건 | 관측 |
|---|---|
| Day → Night | t=122.8초(길이 120초), 시각 17.19시 — **끊김 없음**. 낮이 17시에 끝나고 밤이 17시에 시작하도록 구간을 붙여 둔 설계가 실제로 확인됨 |
| 해 → 달 인계 | 18.34시 해 0.18/달 0.99 → 18.53시 해 0.03/달 0.97 → 18.72시 해 0.00/달 0.84. 그림자 방향이 튀지 않고 교대 |
| 하늘 Day → Dusk | 18.72시(`DuskSkyStartHour` 18.6). **`blend=0.74` 로 크로스페이드 진행 중인 순간을 포착** — A=Day Sun Mid Clear, B=Day Sun Sunset Clear |
| 하늘 Dusk → Night | 19.92시(`NightSkyStartHour` 19.9). `blend=0.15`, B=Space_Nebula_BlueRed |
| Night → Morning → Day | 한 바퀴를 마저 돌아 t=631.1초에 Day 재시작, 시각 8.13시(`DayStartHour` 8) |

- **Console 에러 0건** (전체 구간).
- 성능: `ApplyCelestial+ApplyLighting` 1회 **0.012ms**, 200회 반복 **GC 증가 0B**, 82fps.
- 하늘 원반은 3개(해·달·행성)이고 지평선 아래인 것은 `SetActive(false)` 로 꺼져 있음을
  확인(정오에는 SunDisc 만 활성).

이전 절들의 "실제 페이즈 진행 미확인" 항목은 이걸로 닫힙니다.

**3차 절의 관찰 하나를 정정합니다.** 거기서 `PlayerInputReader:84` 등 NullReferenceException 이 "반복된다"고 적었는데, 콘솔을 비우고 12분을 통째로 돌린 이번 관측에서는 **한 건도 나오지 않았습니다.** 3차 때 본 것은 그 세션에서 Play 중에 도메인 리로드를 일으킨 뒤 남은 잔해였을 가능성이 큽니다. 상시 발생하는 문제로 취급하지 마십시오.

### 2. 빌드 — 그리고 그 과정에서 찾은 진짜 버그

Windows64 개발 빌드 2회. 둘 다 **에러 0**, 우리 코드(`Assets/Game/`) 경고 **0건**
(52건은 전부 URP·Unity Services·ThirdParty).

**`SkyboxBlend` 셰이더가 빌드에서 통째로 스트립되고 있었습니다.** 원인은 이 셰이더를
런타임 `Shader.Find` 로만 찾았다는 것입니다 — 어떤 에셋도 셰이더를 가리키지 않으니
Unity 가 빌드에서 뺐고, `Shader.Find` 가 null 을 돌려주면 `TryStartSkyboxBlend` 가
false 를 반환해 **조용히 예전 컷 방식으로 되돌아갑니다.** 에디터에서는 멀쩡하고
빌드에서만 크로스페이드가 사라지는, 눈으로는 못 잡는 종류입니다.

빌드 산출물을 직접 뒤져 확인했습니다.

| 셰이더 | 빌드 1 (수정 전) | 빌드 2 (수정 후) |
|---|---|---|
| `Game/Environment/SkyBody` | 포함 | 포함 |
| `Game/Environment/SkyboxBlend` | **없음** | **포함** |

수정: `Env_SkyboxBlend.mat` 를 만들고 `DayNightController._skyboxBlendMaterial` 에
직렬화해 프리팹에 물렸습니다. 참조 사슬이 InGameScene → PrefabCatalog →
PF_DayNightConsole → 재질 → 셰이더로 이어져 빌드에 포함됩니다. 필드가 비면 예전처럼
`Shader.Find` 로 떨어지므로 에디터 동작은 유지됩니다.

**해·달 원반(`SkyBody`)은 처음부터 안전했습니다** — 프리팹이 `Env_SkyBody_*.mat` 를
직접 참조하고 있어서입니다. 같은 이유로 `Env_SkyBody_Planet.mat` 도 안전합니다.

### 검증한 것 / 안 한 것

**한 것:** 위 실시간 관측, 빌드 2회, 빌드 바이너리 문자열 대조, 콘솔 경고 분류,
프리팹→카탈로그→씬 참조 사슬 추적.

**안 한 것:** 빌드된 실행 파일을 **띄워 보지는 않았습니다.** 셰이더가 데이터에 들어간
것은 확인했지만 빌드 실행 중 하늘이 실제로 크로스페이드하는지는 미확인입니다.
서버 미기동이라 네트워크 진행(`NetworkControlled`) 경로도 여전히 미확인입니다.

### 곁다리 관찰

- 두 번째 낮이 약 30초 만에 끝났습니다. `PhaseController.ToggleLocalReady` /
  `RivalsAutoReady` 로 "전원 준비"가 즉시 성립한 것으로 보입니다. 하늘과 무관한
  기존 게임 로직이고 하늘은 그 짧은 낮도 정상적으로 따라갔습니다.
- 빌드 산출물 `Build/SkyCheck`, `Build/SkyCheck2` 가 각 696MB 남아 있습니다.
  `Build/` 는 `.gitignore` 대상이라 저장소에는 영향이 없습니다. 지우셔도 됩니다.

---

## 2026-09-09 (3차) — 해·달·행성 텍스처, 성운 밤하늘, 스카이박스 크로스페이드

### 요청

"남은 것들 진행 + 해·달을 실제보다 크게, 생생한 사진으로 + 밤에는 별만이 아니라 행성·
(사건의) 지평선 같은 것도."

### 한 일

1. **해·달 원반에 실제 사진** — `SkyBody` 셰이더에 표면 텍스처를 넣었습니다. 평면
   매핑(원반 사진)과 구면 매핑(등장방형 지도를 공에 감아 투영, `_Spin` 회전) 두 방식.
   - 달: NASA SVS *CGI Moon Kit* LROC 색 지도 1k → 구면 매핑. 바다·크레이터가 보입니다.
   - 해: NASA SDO/AIA 304Å 촬영본 → 평면 매핑. 파장별 가짜색이라 `_Saturation` 0.1 로
     밝기 무늬만 남기고 색은 팔레트 태양색이 줍니다. 리니어로 읽으면 밝기가 0.08 밖에
     안 돼 `_SurfaceGain` 7 로 끌어올렸습니다. `Blend SrcAlpha One` 이 원반 경계에
     밝은 링을 만들어 `One One` 사전곱으로 바꿨습니다.
   - 크기: 해 7→11도, 달 6→9도(원반은 그 0.72배). 지평선 근처 감광(`_sunDiscHorizonDim`
     0.5)과 팔레트 세기 감광(`_sunDiscDimPower` 2) 추가.
   - 텍스처는 `Assets/Game/Features/Environment/Textures/` (공공저작물, 출처는
     `Docs/THIRD_PARTY_USED_LIST.md`).
2. **행성** — 절차적으로 만든 가스 행성 띠무늬 지도(`Env_Planet_GasGiant.png`, 값 노이즈
   +대적점)를 같은 셰이더로 구면 매핑. `SkyBodies.ConfigurePlanet/SetPlanet` 신설,
   `DayNightController` 에 `_planetDisc*` 필드(고도 30·방위 310·16도). 해가 진 만큼
   (`_nightBlend`) 나타납니다. 해·달보다 먼저 그리도록 renderQueue 2999.
3. **밤하늘 교체** — 맑음 밤 `Night Moon Mid Clear` → **`Space_Nebula_BlueRed`**(성운+별),
   구름 밤 → `Space_Nebula_NuminousGlow`, 폭풍 밤 → `Space_InTheVortex`(소용돌이 —
   "사건의 지평선" 에 가장 가까운 것). 팩에 블랙홀 하늘은 없습니다. 10개 후보를 4방향
   시트로 캡처해 골랐습니다. 안 쓰게 된 밤하늘 3장(24파일)은 `Allsky/` 로 되돌리고 새
   3장(6파일)을 승격 — 승격 합계 424MB.
4. **스카이박스 크로스페이드** — `Game/Environment/SkyboxBlend` 셰이더(큐브맵 A/B,
   `_Blend`, 틴트·노출은 Skybox/Cubemap 과 같은 이름). `DayNightController.
   TryStartSkyboxBlend` 가 사진 하늘끼리의 교체를 전부 이 재질 하나로 처리하고
   `_skyboxFadeDuration`(2.5초)에 걸쳐 넘깁니다. 절차적 하늘 등 `_Tex` 가 없는 재질은
   예전 복제 컷으로 떨어집니다. 이걸로 "아침 컷이 튄다" 항목이 닫혔습니다 — 날씨
   전환의 중간 지점 교체도 같은 이득을 봅니다.

### 확인한 파일

`SkyBody.shader`, `SkyBodies.cs`, `DayNightController.cs`, `PF_DayNightConsole.prefab`,
`WeatherConfig.asset`, `InGame_Volume`(Bloom·Tonemapping 값), `Client/.gitattributes`,
AllSky 후보 10종.

### 검증

- 재컴파일 5회, 마지막 Console 에러 0건(셰이더 오류 `unity_ColorSpaceDouble` 은 URP
  HLSL 에 없어 상수 4.5948 로 대체 후 해소).
- Play 모드 캡처: 정오 해(흰 원반, 링 없음), 17.7시 지평선 해, 22시 달(크레이터),
  22시 행성+성운, 새벽 컷 블렌드 0/0.5/1 세 장(부드럽게 넘어감), 정오 하늘 정상.
- 픽셀 판독으로 정오 해 중심이 파이프라인 최대 백색(0.87 — LiftGammaGain 이 눌러 둔
  값)에 닿는 것을 확인.

**안 한 것:** 실제 페이즈 진행으로 크로스페이드가 2.5초 동안 흘러가는 것을 눈으로 본
게 아니라 `_Blend` 를 손으로 박아 세 장을 찍었습니다. 날씨 전환 + 크로스페이드 조합
미확인. 테스트·빌드 미실행.

### 이번 세션의 실수 (재발 방지)

- **Play 모드를 켠 채 셰이더를 재컴파일**해 도메인 리로드가 Play 중에 일어났고,
  `_palette`·`WeatherController.Instance` 가 null 이 되어 화면이 검게 나왔습니다.
  재질 저장도 같이 날아갔습니다. 컴파일 전에는 반드시 Play 를 끕니다.
- `DeleteAsset` 직후 `SaveAssets` 를 부르니 직전 `SetFloat` 가 유실됐습니다. 재질
  저장과 에셋 삭제는 따로 합니다.

### 남은 문제

1. 지평선의 해가 여전히 흰색입니다. `_sunDiscHorizonDim` 을 0.12 까지 내리면 뿌연 하늘에
   묻혀 사라지고, 0.5 면 하얗게 탑니다. 주황 표면이 보이려면 지평선 부근 안개색을
   더하지 않는 방식(원반을 안개 앞에 그리거나 별도 합성)이 필요합니다.
2. Tonemapping 은 `None` 그대로입니다. 해가 어차피 백색으로 타는 게 맞아 두었습니다.
3. Play 중 `PlayerInputReader.ReadFrame:84`, `HostAuthorityCharacterSpawner:105`,
   `HostAuthorityLocalCharacter:175` 에서 NullReferenceException 이 반복됩니다.
   하늘 작업과 무관하고 이전부터 있던 것으로 보이나 원인은 확인하지 않았습니다.
4. 승격 424MB 중 268MB(Space Planet A·Epic Sunset B·Mammatus Day Dark)는 기존 선택.

### 커밋 전에 갈라야 하는 곁다리

- `StartFont SDF.asset`(TMP 아틀라스 자동 재생성), `Art/references/basic.png`.

---

## 2026-09-09 (이어서) — 시간대별 노을 하늘 도입과 AllSky 승격

### 요청

"보이는 결과를 더 손봄"의 후속. 남은 문제 1번(일출·황금빛 하늘이 탁함)을 시간대용
`DuskSky` 칸을 더해 해결하고, 그 과정에서 발견한 AllSky 미추적 문제를 함께 처리할 것.

### 앞선 판단을 하나 정정합니다

앞 절에서 "황금빛·일출에 하늘이 탁한 회녹색"이라고 적었는데, **일부는 카메라 방향
탓이었습니다.** 처음 캡처는 해를 등지고 찍은 것이고, 해를 등진 저녁 하늘은 실제로도
회청색입니다. 해 쪽(방위 150도)을 보고 다시 찍으니 낮 사진에 따뜻한 틴트가 얹힌 화면도
그런대로 봐줄 만했습니다. 그래도 노을 사진을 쓰는 쪽이 확실히 낫습니다.

### 한 일 (1) — 하늘 사진을 낮/밤 2단에서 낮/저녁/밤 3단으로

- `SkyClock.eSkyPhase{Day,Dusk,Night}` + `SkyPhaseOf(hour)` 신설. `UsesNightSky` 제거.
- `WeatherConfig.WeatherEntry.DuskSky` 추가. `SkyOf(index, eSkyPhase)`로 교체하고,
  비었으면 DaySky로 대체하도록 했습니다.
- `DayNightController.UseNightSky` → `SkyPhase`. `WeatherController` 두 곳도 교체.
- `WeatherConfig.asset` 10개 항목 전부 채움 — 7개는 자기 낮 하늘과 같은 결의 노을
  하늘, **노을·황혼·우주 3개는 비움**. 그 셋은 그 자체가 하나의 하늘인 날씨라
  시간대에 따라 바뀌면 안 됩니다.

### 한 일 (2) — 사진 교체 시점을 "안 튀는 지점"으로 옮김

사진 교체는 크로스페이드가 아니라 한 프레임 컷입니다. 그래서 두 사진이 가장 비슷해
보이는 순간을 캡처로 찾았습니다.

| | 처음 | 최종 | 왜 |
|---|---|---|---|
| 저녁 컷 | 17.4시 | **18.6시** | 17.4시는 땅이 아직 한낮이라 파란 하늘 → 호박색으로 확 튐. 18.6시는 둘 다 어둑해 거의 안 보임 |
| 아침 컷 | 7.8 → 6.9시 | **6.2시** | 저녁과 대칭. 저녁은 해가 진 뒤 노을 사진으로 바꾸니, 아침은 해가 뜨기 전 낮 사진으로 돌아옴 |

18.5시와 18.7시를 나란히 찍어 이음매가 밝기 변화 없이 색조만 도는 것을 확인했습니다.
**아침 컷(6.1↔6.3시)은 아직 눈에 띕니다.** 다만 그 구간은 해가 지평선을 넘느라 팔레트
자체가 급변하는 때고(실시간 약 4초), 사진 컷이 주된 원인이 아니라 여기서 멈췄습니다.

### 한 일 (3) — AllSky 하늘 168개를 `ThirdPartyUsed/`로 승격

`Assets/Allsky/`는 `.gitignore` 151~152줄로 무시되고 추적 파일이 0개였습니다. 즉
**새로 클론하면 하늘이 전부 Missing**이었습니다.

- `WeatherConfig`가 참조하는 머티리얼 24개 + 직접 텍스처 144개 = **168개 파일 446MB**를
  `AssetDatabase.MoveAsset`으로 `Assets/ThirdPartyUsed/AllSky/`로 이동.
  Dry Run 168/168 통과 후 실행, 실패 0건.
- `Client/.gitattributes`에 이미 `assets/thirdpartyused/**/*.png` LFS 규칙이 있어
  **`.gitattributes` 수정 없이 자동으로 LFS를 탑니다.** `git check-attr`로 확인했습니다.
- 원본 팩 5.2GB는 `Assets/Allsky/`에 그대로 남고 계속 무시됩니다.

**중간에 스스로 만든 문제 하나:** 처음 고른 노을 하늘이 Mammatus Sunset A(101MB),
Cold Sunset(76MB), Deep Storm Sunset(62MB), Deep Dusk(48MB)라 승격 대상이 722MB로
불어났습니다. 같은 결의 `Day Sun Sunset` 계열(3~12MB)로 바꿔 **제 추가분을 288MB에서
22MB로** 줄였습니다. 룩 차이는 캡처로 확인했을 때 무시할 만합니다.

### 검증

- 재컴파일 3회, Console 에러 0건.
- `SkyPhaseOf` 경계값 확인: 5.0 Night / 6.1 Dusk / 6.3 Day / 12 Day / 18.5 Day /
  18.7 Dusk / 20 Night / 23 Night.
- 승격 후: 하늘 27슬롯 전부 경로가 `ThirdPartyUsed/AllSky/`로 해석, Allsky 잔류 0,
  참조 끊김 0, 텍스처 연결 27/27.
- Play 모드에서 12·19·22시 캡처 — 분홍(머티리얼 유실) 없이 정상 렌더.

**안 한 것:** 여전히 시각을 박아 넣고 봤을 뿐 실제 페이즈 진행으로 흘려보지 않았습니다.
날씨 10종을 각각 세 시간대로 돌려 본 것도 아닙니다(맑음만 확인). 테스트·빌드 미실행.

### 남은 문제

1. **해·달 원반이 작고 밋밋합니다.** `InGame_Volume`의 Tonemapping이 `None`이라 HDR이
   롤오프 없이 흰색으로 잘립니다. 게임 전체 룩이 바뀌는 변경이라 손대지 않았습니다.
2. **승격 용량 446MB 중 268MB가 기존 하늘 3장입니다** — Space Planet A(99MB),
   Epic Sunset B(86MB), Mammatus Day Dark(83MB). 각각 우주·노을·비 날씨의 하늘이라
   교체하면 그 날씨의 룩이 바뀝니다. 팀 판단이 필요합니다.
3. 밤 사진에 달이 이미 찍혀 있어 우리 달과 겹칠 수 있습니다.
4. 아침 하늘 컷(6.2시)이 아직 눈에 띕니다. 제대로 없애려면 스카이박스 크로스페이드가
   필요합니다.

### 커밋 전에 갈라야 하는 곁다리

- `Assets/Game/Shared/Fonts/Resources/Fonts/StartFont SDF.asset` — TMP 동적 아틀라스
  자동 재생성. 하늘 작업과 무관합니다.
- `Art/references/basic.png` — 무시 규칙 없이 `Assets/` 밖에 있습니다.

---

## 2026-09-09 — 하루 하늘 시스템의 밤·일몰을 실제 화면과 대조해 보정

### 요청

낮/밤 2단 보간을 24시간 하늘로 바꾸는 작업(워킹트리, 미커밋)을 이어받아
**보이는 결과를 손볼 것.**

### 이어받은 상태

`feat/map-dressing`에 미커밋으로 올라와 있었습니다. 컴파일은 이미 통과한 상태였고
(`Editor.log`에 `error CS` 0건), InGame 진입도 한 번 돌아 있었습니다.

- 신규: `SkyClock.cs`(페이즈→시각·해 궤도), `SkyPalette.cs`(8열쇠 팔레트),
  `SkyBodies.cs`(카메라 추종 해·달 원반), `Shaders/SkyBody.shader`,
  `Materials/Env_SkyBody_{Sun,Moon}.mat`
- 개편: `DayNightController.cs`, `PhaseController.{Current,CurrentPhaseDuration}`,
  `WeatherController`가 `NightBlend >= 0.5` 대신 `UseNightSky`를 봄

### 확인한 파일

`SkyClock.cs`, `SkyPalette.cs`, `SkyBodies.cs`, `SkyBody.shader`,
`DayNightController.cs`(전문), `PhaseController.cs`, `WeatherController.cs`,
`WeatherConfig.cs`, `GamePhase.cs`, `PF_DayNightConsole.prefab`,
씬 9개의 `m_Sun`, `Editor.log`.

### 어떻게 봤는가

UnityMCP가 세션 시작 시 `ConnectionRefused`로 잡혀 도구 목록에 없었습니다. 서버 자체는
살아 있었으므로(`127.0.0.1:8080` LISTENING) HTTP JSON-RPC로 직접 붙어 `execute_code`로
검사했습니다. Play 모드에서 리플렉션으로 `_hourOfDay`를 시각별로 박고
`ApplyCelestial`/`ApplyLighting`/`SkyBodies.LateUpdate`를 부른 뒤 카메라를
RenderTexture로 렌더해 PNG로 떨어뜨리는 방식입니다. **한 프레임 안에서 끝나므로
`Update`가 시각을 되돌리기 전에 캡처됩니다.**

### 찾은 것과 고친 것

| # | 증상 | 원인 | 고침 |
|---|---|---|---|
| 1 | 밤하늘이 완전한 검정. 별이 하나도 안 보임 | `_nightSkyTint`(0.04,0.06,0.14)와 `_nightExposure` 0.2는 **절차적 하늘 시절 값**. 지금은 이미 어두운 밤 사진에 곱해져 사진을 통째로 죽임 | 틴트 (0.55,0.60,0.75) · 노출 1.0. `.cs` 기본값과 프리팹 양쪽 |
| 2 | 일몰(19.2시)에 하늘만 한밤중, 산등성이만 주황 | 밤 사진이 18.9시에 켜지는데 팔레트는 20.8시까지 일몰(노출 0.55·주황 틴트). 별 사진에 그 값이 곱해짐 | 팔레트 밤 열쇠 20.8→19.8, `NightSkyStartHour` 18.9→19.9. 사진 교체가 팔레트가 밤에 닿은 **뒤에** 오도록 |

1번은 0.2 / 0.6 / 1.0 / 1.4 네 단계를 실제로 캡처해 골랐습니다. 0.6은 여전히 탁한
자주빛이고, 1.4는 하늘이 땅보다 밝아 한밤중이 초저녁으로 보입니다.

### 검증

`refresh_unity` 후 재컴파일 확인(`SkyClock.NightSkyStartHour`가 19.9로 살아 있음,
`isCompiling=False`), Console 에러 0건. Play 모드에서 카메라를 `Euler(2,150,0)`으로
고정하고 5.2·6.6·12·17.8·19.2·19.9·20.8·0시를 캡처해 눈으로 대조했습니다.

- 19.2시 — 지평선 호박색에서 위로 남보라로 올라가는 제대로 된 일몰
- 19.9시 — 사진이 바뀌는 시점. 노출 1.00으로 들어와 이음매가 크게 튀지 않음
- 20.8시 — 남색 하늘 + 달빛 받은 지형. 예전의 검은 공백과 다름

**안 한 것:** 실제 게임 진행으로 페이즈를 흘려보며 본 것이 아니라 시각을 박아 넣고
봤습니다. 페이즈 스킵 시 따라잡기(`_transitionDuration`) 구간은 미확인입니다.
테스트 미실행, 빌드 미실행, 서버 미기동.

### 남은 문제 (안 고침 — 판단이 필요합니다)

1. **황금빛(17.8)·일출(6.6)에 하늘이 회색으로 뜹니다.** 사진 하늘은
   `Color.Lerp(Color.gray, skyTint, 0.5f)`로 틴트를 받는데, 파란 사진에 따뜻한 틴트를
   곱하면 노을색이 아니라 탁한 회녹색이 됩니다. 사진을 시간대별로 더 두거나 지평선
   그라디언트를 따로 얹어야 풀립니다 — **어느 쪽이든 에셋 결정이라 손대지 않았습니다.**
2. **해·달 원반이 작고 밋밋합니다.** `InGame_Volume`의 Tonemapping 모드가 `None`이라
   HDR 값이 롤오프 없이 흰색으로 잘립니다. 원반이 "빛나는 것"이 아니라 흰 점으로
   보이는 주된 이유입니다. 톤매핑 변경은 게임 전체 룩이 바뀌므로 사용자 결정입니다.
3. 밤 사진(`Night Moon Mid Clear`)에 **달이 이미 찍혀 있습니다.** 우리가 그리는 달과
   방향이 어긋나면 달이 둘로 보일 수 있습니다.
4. `SkyClock.MoonDirection`과 `DayNightController.NightBlend`는 이제 호출처가 없습니다.

### 곁다리 — 커밋 전에 갈라야 합니다

- `Assets/Game/Shared/Fonts/Resources/Fonts/StartFont SDF.asset` (±800줄) — TMP 동적
  아틀라스가 자동 재생성된 것으로, 하늘 작업과 무관합니다.
- `Art/references/basic.png` — 무시 규칙 없이 `Assets/` 밖에 있습니다.

### 다음 할 일

1. 위 "남은 문제" 1·2에 대해 방향을 정할 것.
2. 곁다리 두 건을 뺀 채 하늘 시스템을 커밋하고 MR을 열 것 (`develop` 직접 푸시 금지).

---

## 2026-09-08 — 패킷 ID 재분류와 C2H/H2C 방향 표기

### 확정한 ID 배치

- Communication의 Chat/Voice를 `800~806`으로 옮겼다.
- InGame은 Player State `2000~2003`, Day/Drawing `2100~2105`, Object `2400~2407`,
  Host `2500~2508`, LifeCycle `2600~2605`, Common `2700~2712`로 정리했다.
- 서버 `PacketIdentifier.h`의 현재 숫자를 최종 기준으로 유지했다. 서버가 쓰는 Object
  `2400~2403`과 StateEffect `2703~2706`을 보존하고, 클라이언트 전용 WorldObject는
  `2404~2407`, WorldCommand는 `2707~2712`로 이어 배치해 ID/payload 충돌을 제거했다.
- 호스트가 논리적 대상인 경로는 `C2H`, 호스트가 확정해 클라이언트로 보내는 경로는
  `H2C` prefix와 주석으로 표시했다. 실제 relay hop은 payload/handler 동작을 바꾸지 않았다.
- 미사용 `CreateGameSessionRequest/Response`는 제거했고 legacy `3003/3004` fixture만
  런타임 비활성 상태로 보존했다.

### 함께 맞춘 곳

- 저장소 루트 `PACKET_SPEC.md`, Unity `PacketId`/헤더 판별/가짜 서버/골든 테스트,
  C++ handler와 UDP dispatch의 enum 참조, 서버 네트워크 문서를 같은 번호로 갱신했다.
- `10000 = 100%`, 서버 포트 `10000` 같은 비패킷 숫자는 변경하지 않았다.

### 검증

- `Client/Tools/WireCheck`: 145 assertions 통과.
- C++ `Server` Debug x64 빌드 통과.
- Debug `HostAuthorityRoomTests`: 통과.
- `git diff --check`: whitespace error 없음(줄바꿈 변환 경고만 존재).
- Unity Editor 컴파일/Play Mode와 실제 다중 클라이언트 E2E는 미실행.

---

## 2026-09-08 — origin/develop 병합 및 GameStart JobQueue 충돌 해결

### 병합 기준

- `origin/develop`의 최신 `eb33c14`를 작업 브랜치에 병합했다.
- develop의 UI·콘셉트 캐릭터·`ProjectConfig` 조립과 Room JobQueue 흐름을 우선 적용했다.
- 호스트 권위 기능에 필요한 capability 검사, `StartHostAuthority`, 이전 WaitingRoom UDP
  정리, 9103 context 전송은 develop의 Room Job 내부로 옮겨 보존했다.
- `DEV_LOG.md`와 `HANDOFF.md`는 어느 쪽 기록도 삭제하지 않고 순서대로 합쳤다.

### 검증

- 서버 Debug x64 전체 빌드: 통과.
- Debug `HostAuthorityRoomTests`: 통과.
- 클라이언트 런타임·에디터 C# 컴파일: 경고 0, 오류 0.
- 호스트 권위·방 상태·상호작용·이동 회귀: **137 tests 통과**.
- 실제 Unity 두 클라이언트의 GameStart·퇴장 E2E는 미실행.

---

## 2026-09-08 — 게스트 퇴장 뒤 snapshot state reject 및 권위 stall 보정

### 요청과 로그

- 게스트 Player 2가 `07:07:23.057`에 방을 나간 뒤 23ms부터 호스트의 모든 3103이
  `host_snapshot_state_rejected`가 됐다.
- 거부 수가 약 30Hz로 증가했고, 정상 수락 누계 `accepted_count=10345`가 멈춘 뒤 3초/8초
  silence와 10초 `host_snapshot_stalled`가 이어졌다.

### 원인

- TCP 명단과 `WorldSnapshotService`에서는 퇴장 Entity를 제거했지만
  `HostAuthorityWorldBridge._actors`와 `HostWorldRunner.Simulation`에는 actor가 남았다.
- 호스트가 이후 3103에도 이미 Room에서 삭제된 Entity를 포함했고, 서버는 알 수 없는
  캐릭터가 하나라도 든 snapshot 전체를 상태 검증에서 거부했다.
- `count`와 `accepted_count`는 제한값이 아니라 진단 누계다. 1000/10000개 상한에 걸린 문제가
  아니며, `timeout_ms=10000`은 연속 거부 뒤 권위 세션이 종료된 후속 조건이다.

### 한 일

1. TCP Entity 명단에서 제거된 캐릭터에 `HostWorldRunner.UnregisterActor`를 호출한다.
2. 같은 처리에서 브리지 `_actors`와 `_remoteActors`를 정리하고 원격 GameObject를 파괴한다.
3. 등록 해제된 Entity가 다음 권위 snapshot에서 제외되는 회귀 테스트를 추가했다.
4. 실제 `room_left → state_rejected → silent → stalled` 로그와 제한값 오해를 트러블슈팅
   문서에 기록했다.

### 검증

- Unity 생성 런타임 C# 프로젝트: 경고 0, 오류 0.
- Unity 생성 에디터 C# 프로젝트: 기존 미사용 이벤트 경고 2, 오류 0.
- 호스트 권위·방 상태·상호작용·이동 회귀: **137 tests 통과**.
- 실제 두 Unity 클라이언트에서 게스트 퇴장 뒤 15초 이상 snapshot이 계속 수락되는지는
  아직 Play Mode로 확인해야 한다.

---

## 2026-09-08 — 3000틱 snapshot malformed 및 권위 stall 보정

### 요청과 로그

- 정상 snapshot 1500개와 `last_host_tick=3000` 이후 3103이 매번
  `host_snapshot_malformed`가 되고, 10초 뒤 `host_snapshot_stalled`가 발생했다.
- 그 뒤 게스트의 9111이 계속 `host_clock_context_rejected`로 거부됐다.

### 원인

- `CharacterController`의 수평 Move가 직전 Below 충돌 플래그를 지울 수 있는데, 권위 모터와
  예측 모터가 수평 Move 뒤의 `isGrounded`만 보고 음수 수직 속도를 초기화했다.
- 바닥 위에서도 중력 `-20`이 60Hz로 누적돼 약 50초인 3000틱 뒤 수직 속도가 서버 허용치
  `-1000`을 넘었다. 서버가 이후 snapshot 전체를 거부해 마지막 정상 상태에서 동기화가
  멈췄다.
- 클라이언트 시계 Tick은 `HasWorld`만 검사해 9106 이후에도 종료된 context로 probe를 보냈다.

### 한 일

1. 수평 Move 전 접지 상태를 저장해 수직 계산에서 수평 Move 뒤 상태와 함께 사용한다.
2. 권위 `CharacterMotor`와 `PredictiveCharacterMotor`가 같은 수직 속도 계산을 공유한다.
3. 맵 이탈 같은 별도 접지 실패에도 속도가 발산하지 않도록 낙하 종단속도를 50m/s로 제한한다.
4. `HostAuthoritySession.Tick()`은 실제 시뮬레이션 중에만 9111을 보낸다.
5. 서버 malformed 로그에 실패한 캐릭터의 `host_tick`, `entity_id`, `invalid_field`를 추가했다.
6. `isGrounded`와 `CollisionFlags.Below`의 의미, 수정 전후 코드 및 서버 거부 흐름을
   `Docs/Project/Troubleshooting/CHARACTER_CONTROLLER_IS_GROUNDED_AND_BELOW.md`에 상세히 정리했다.

### 검증

- C# 런타임: 경고 0, 오류 0.
- C# 에디터: 기존 미사용 이벤트 경고 2, 오류 0.
- 호스트 권위·이동·방 상태·UDP 회귀: **136 tests 통과**.
- 수평 Move 뒤 접지=false 조건을 3002틱 반복해도 수직 속도가 `-2~-3m/s`에서 유지되고,
  실제 공중 낙하는 `-50m/s`에서 제한되는 테스트 포함.
- C++ Debug x64 서버 빌드와 Debug `HostAuthorityRoomTests`: 통과.
- 실제 Unity 두 클라이언트의 3000틱 이상 재현은 새 클라이언트·서버 빌드로 확인해야 한다.

---

## 2026-09-08 — 서버 재시작 뒤 UDP 정지 복구 및 서버 진단 로그

### 요청

- 서버를 끊었다 다시 올려도 게스트 화면의 호스트는 공중에 멈추고, 호스트 화면의 게스트는
  움직이지 않는 상황을 복구한다.
- 같은 상황에서 서버가 거부·중단 원인을 로그로 출력하게 한다.

### 원인

- Windows 연결형 UDP 소켓은 닫힌 서버 포트의 ICMP 응답을 `WSAECONNRESET(10054)`으로
  전달한다. 클라이언트 receive loop가 이를 영구 실패로 종료했기 때문에 TCP와 서버가
  복구돼도 기존 UDP 소켓은 더 이상 `3104`를 받지 않았다.
- 서버에는 호스트 권위 코드의 channel 로그 호출이 있었지만 `host_authority` 채널을 등록하지
  않아 실제 파일과 콘솔에 출력되지 않았다. 패킷이 어느 검증에서 버려지는지도 알 수 없었다.

### 한 일

1. Windows `SIO_UDP_CONNRESET`을 비활성화하고 10054/`ConnectionRefused`를 일시 오류로
   처리해 receive loop와 UDP 소켓을 유지했다.
2. 실제 loopback UDP 서버를 닫고 같은 포트로 다시 연 뒤 기존 클라이언트가 송수신을
   재개하는 회귀 테스트를 추가했다.
3. 서버에 `host_authority` 채널을 등록해 전용 `host-authority.log`, 중앙 `server.log`,
   콘솔에 동시 출력하게 했다.
4. 입력·snapshot·시계의 malformed, binding/context/sequence reject와 relay/IOCP socket
   failure를 종류별 1초 rate limit으로 기록했다.
5. 첫 유효 패킷 이후 input/snapshot이 3초 이상 끊기면 5초 간격으로 silence 로그를 남기고,
   인게임 snapshot 10초 stall로 권위 세션을 종료할 때도 context와 마지막 tick을 기록했다.
6. `Server/docs/troubleshooting/` 폴더를 만들고 증상별 로그 해석과 재현 절차를 작성했다.

### 검증

- C# 런타임 프로젝트: 경고 0, 오류 0.
- C# 에디터 프로젝트: 기존 미사용 이벤트 경고 2, 오류 0.
- 호스트 권위·방 상태·상호작용·UDP 회귀: **133 tests 통과**. 실제 Windows UDP 포트 종료와
  동일 포트 재바인딩 테스트 포함.
- C++ Debug x64 서버 빌드: 경고 0, 오류 0.
- Release-next `HostAuthorityRoomTests`: 통과.
- 실행 중인 기존 Release 서버는 사용자를 끊지 않기 위해 교체하지 않았다. 새 로그는 새
  서버 바이너리로 재시작한 뒤 생성된다.

---

## 2026-09-08 — 플레이 도중 UDP 입력 동기화 중단 보정

### 요청

- 점프를 많이 누른 뒤인지 확실하지 않지만, 플레이 도중 어느 순간부터 UDP 전달과 이동
  동기화가 끊긴 것처럼 보이는 문제를 고친다.

### 원인

- 클라이언트는 9111 probe를 1Hz로 보냈지만 서버 dispatch가 3101/3103만 받아 모두 버렸다.
  9112/9113 DTO·codec·호스트 응답도 실행 경로에 없어서 실제 서버에서는 시계 왕복이 한 번도
  성립하지 않았다.
- 게스트는 9105 수신 시각만 기준으로 tick을 계속 올렸다. 호스트 프레임이 밀리면 추정 tick이
  실제보다 앞서고, 미래 입력 256개가 `HostInputBuffer`를 채운 뒤 새 조작이 capacity reject될
  수 있었다. 점프 bit 자체의 오류보다는 연속 조작 중 시간축 오차가 드러난 것이다.

### 한 일

1. 명세와 양쪽 packet ID/구조체/DTO/codec/registry에 9111~9114 전체 경로를 확정했다.
2. 서버는 9111 요청 actor의 endpoint·TCP session·room·epoch를 검증해 현재 호스트에게
   9112로 보내고, 9113 발신자가 현재 호스트인지 재검증해 요청 actor에게 9114로 보낸다.
3. Unity 호스트는 마지막 완료 물리 tick과 같은 단조 시계의 수신·송신·tick 종료 시각을
   9113에 채운다. 다른 actor나 역전된 시각의 9114는 게스트가 버린다.
4. 게스트의 목표 입력 tick을 최신 `LastResolvedInputTick + 12` 이하로 제한해 clock/ACK가
   흔들려도 권위 입력 버퍼를 포화시키지 않는다. 제한 중 Jump/Fire edge는 보존한다.
5. 기존 이동·점프 트러블슈팅 문서에 재현 조건, 진단값, 장시간 수동 검증 절차를 추가했다.

### 검증

- C# 런타임 프로젝트: 경고 0, 오류 0.
- C# 에디터 프로젝트: 기존 미사용 이벤트 경고 2, 오류 0.
- 호스트 권위·방 상태·상호작용·이동 회귀: **132 tests 통과**.
- WireCheck: **145 assertions 통과**.
- C++ Debug x64 전체 빌드와 Debug `HostAuthorityRoomTests`: 통과.
- 실행 중인 Release 서버에는 실제 이용자가 있어 종료·교체하지 않았다. 따라서 새 바이너리의
  9111~9114 실제 왕복과 Unity 호스트/게스트 장시간 점프 연타는 아직 Play Mode 확인이 필요하다.

---

## 2026-09-08 — 웨이팅룸 epoch 재시작 예외·준비 상태 보정

### 요청

- 상대방이 방장인 방에서 `HostAuthorityWorldBridge.OnSimulationStarted()`의 null 예외를
  제거하고, 게스트가 누른 준비 상태가 상대 화면에 갱신되게 한다.

### 원인

- 명단 변경 시 새 `9103`과 `9105`가 같은 Pump에서 처리됐다. 기존 Runner를 `Destroy`한 뒤
  프레임 종료 전에 같은 `[DisallowMultipleComponent]`를 다시 추가해 반환값이 `null`이 됐다.
- 준비 알림 대상 PlayerId가 아직 로컬 Room 명단에 없으면 `RoomService.UpdatePlayer()`가
  상태를 버렸고, 이후 되살릴 전체 Room snapshot이 없었다.

### 한 일

1. `HostWorldRunner`와 로컬 `HostAuthoritativeCharacter`를 Bridge 수명 동안 보존하고 epoch마다
   시뮬레이션·revision을 재설정한다. Runner는 비활성화로 물리 소유권을 반납한 경우에만
   다음 epoch 설정을 받는다.
2. actor 등록과 입력 tick binding이 끝난 뒤에만 Runner와 `_running`을 활성화한다.
3. 호스트 역할을 잃으면 3104 기반 원격 표시 spawner를 다시 활성화한다.
4. 명단에 없는 PlayerId의 준비 알림을 보류하고 참가 알림에 병합하며 방 경계에서 비운다.
5. 준비 알림 선행 순서를 고정하는 `RoomServiceTests` 회귀 테스트를 추가했다.

### 검증

- C# 런타임 프로젝트: 경고 0, 오류 0.
- C# 에디터 프로젝트: 기존 미사용 이벤트 경고 2, 오류 0.
- 호스트 권위·방 상태·상호작용·이동 회귀: **130 tests 통과**.
- Release `DummyClient2` 2소켓 E2E: 게스트 `1010` 요청, 요청자 `1011` 응답, 방장 `1012`
  준비 알림과 양쪽 채팅 수신 통과.
- 실제 두 Unity 클라이언트에서 입장 직후 준비/해제와 Runner 재시작은 아직 Play Mode 확인이 필요하다.

---

## 2026-09-08 — 로컬 이동 Animator 지연·떨림 추가 보정

### 요청

- 로컬에서 움직일 때 애니메이션 반응이 늦고 심하게 떨리는 문제를 고친다.

### 원인

- 게스트는 새 입력 tick과 reconcile 시점의 `RemoteAnimatorDriver`가 로컬 Animator를
  갱신했고, 물리 호스트는 `HostAuthoritativeCharacter`도 같은 Animator를 권위 tick에서
  다시 썼다. 렌더 프레임의 최신 입력과 이전 tick 상태가 `Speed`를 번갈아 덮을 수 있었다.
- 로컬 프리팹 Animator가 `CullUpdateTransforms`인데 1인칭은 모든 Renderer를
  `forceRenderingOff`로 숨겨, 가시성에 따라 뼈 갱신이 멈추거나 따라잡을 수 있었다.
- 권위 모터는 수평·외력과 수직을 두 번의 `CharacterController.Move`로 실행하지만 예측
  모터는 합친 대각 Move 한 번을 사용해 경사·접지 충돌 결과가 달랐다.
- reconcile이 진행 중인 실제 VisualRoot offset 대신 예측 물리 위치에서 새 offset을
  만들고, 과거 확정 위치와 현재 선행 예측 위치를 직접 비교해 정상 이동도 오차로 봤다.

### 한 일

1. `HostAuthorityLocalCharacter`가 매 렌더 프레임의 `PlayerInputFrame`으로 이동·달리기와
   점프/착지 edge를 직접 표시한다.
2. 로컬 reconcile은 Animator를 갱신하지 않고, 로컬 물리 host actor에도 Animator writer를
   주지 않아 로컬 표시의 writer를 하나로 제한했다.
3. 인게임과 개발 대기실의 로컬 Animator를 `AlwaysAnimate`로 설정했다. 원격 캐릭터의
   컬링 정책은 바꾸지 않았다.
4. 예측 모터를 권위 모터와 같은 수평→수직 Move 순서로 바꾸고, restore 직후에는 snapshot의
   접지 flag를 점프 가능 판정에 사용한다.
5. reconcile은 입력 재실행 뒤의 실제 현재 위치로 보정 거리를 재며, 보정 직전
   `VisualRoot.position`에서 화면 offset을 이어 그리도록 바꿨다.
6. 트러블슈팅 문서에 추가 원인과 최종 writer·reconcile 규칙을 반영했다.

### 검증

- C# 런타임 프로젝트: 경고 0, 오류 0.
- C# 에디터 프로젝트: 기존 `RoomServiceTests` 미사용 이벤트 경고 2, 오류 0.
- 새 어셈블리 기준 호스트 권위·이동·프로토콜 회귀: **124 tests 통과**.
- 실제 Play Mode에서 입력 시작/정지와 1인칭↔3인칭 전환 체감은 아직 확인이 필요하다.

---

## 2026-09-08 — 호스트 권위 이동·점프 트러블슈팅 문서화

### 요청

- 이동하지 않는 것처럼 보이는 게스트 로컬 플레이어와 호스트 점프 순간이동·Terrain 끼임
  문제를 별도 폴더의 Markdown 문서로 정리한다.

### 한 일

1. `Docs/Project/Troubleshooting/` 폴더를 만들었다.
2. `HOST_AUTHORITY_MOVEMENT_AND_JUMP.md`에 데이터 흐름, 여섯 가지 원인, 적용 수정,
   자동 검증, 두 클라이언트 수동 재현 절차와 증상별 진단 순서를 기록했다.
3. Animator 정지와 실제 `transform.position` 정지를 구분해, 후자의 경우 입력·세션·tick부터
   확인하도록 명시했다.

### 검증

- 구현 커밋 `5b618c5`의 diff와 회귀 테스트 124개 결과를 문서 내용과 대조했다.
- 새 코드 실행은 없으며 실제 호스트·게스트 두 빌드 Play Mode 검증은 여전히 필요하다.

---

## 2026-09-08 — 호스트 권위 이동·점프 표시 및 입력 보정 (`test/host-authority-intergration`)

### 요청

- 게스트 로컬 캐릭터가 움직여도 걷기 모션이 재생되지 않는 문제를 고친다.
- 오른쪽 이동 시 정면을 본 채 미끄러지지 않고 이동 방향으로 몸을 돌린다.
- 호스트 점프가 게스트 화면에서 여러 번 순간이동한 뒤 Terrain에 끼고 위치가 멈추는 현상과
  점프 키가 늦거나 누락되는 현상을 보정한다.

### 한 일

1. 정지된 `OfflinePlayerController` 대신 `HostAuthorityLocalCharacter`가 예측 상태를
   `RemoteAnimatorDriver`에 적용해 게스트 자신의 걷기·달리기·점프 Animator를 갱신한다.
2. `FaceCameraDirection == false`일 때 권위 `CharacterMotor`와 `PredictiveCharacterMotor`가
   동일한 yaw 계산으로 이동 벡터를 바라보게 했다. 확정 snapshot 재조정 때 방향 규칙도 같다.
3. `PlayerInputStream`이 같은 tick 명령을 먼저 기록한 뒤 들어온 Jump/Fire edge를 다음 새 tick
   명령에 실제로 담을 때까지 보존한다. 같은 tick 명령의 불변성과 짧은 입력 보존을 함께 지킨다.
4. 30Hz snapshot에서 기본 80ms 보간 지점을 잃지 않도록 호스트 버퍼를 3개에서 8개로 늘렸다.
   외삽 시 접지 상태의 음수 Y 속도를 제거해 표시 모델이 Terrain 아래로 내려가는 것을 막았다.
5. 게스트 표시 스포너가 호스트 권위 월드 시작으로 비활성화되면 기존 표시 캐릭터와 예측 충돌
   캡슐을 모두 제거해 같은 Entity의 이중 충돌체가 남지 않게 했다.

### 검증

- Unity 생성 런타임 프로젝트: 성공(경고/오류 0).
- Unity 생성 에디터 프로젝트: 성공(기존 `RoomServiceTests` 미사용 이벤트 경고 2건, 오류 0).
- 호스트 권위·상호작용·이동 프로토콜 회귀 runner: **124 tests 통과**.
  - 같은 tick에 늦게 들어온 점프 edge의 다음 tick 보존
  - 30Hz/80ms snapshot 보간 범위
  - 접지 상태 음수 Y 외삽 차단
  - 오른쪽 이동 yaw와 바라보는 방향 기준 전진 Animator 입력
- 이미 열려 있던 Unity Editor 프로세스는 중단하지 않았다. 실제 호스트/게스트 2개 실행본의
  Play Mode 체감 검증은 아직 필요하다.

---

## 2026-09-07 — 7061 인게임 생명주기 알림 수신 복구 (`test/host-authority-intergration`)

### 요청

- 서버가 보낸 25바이트 `GameLifecycleNotification(7061)`을 Unity가 미등록 패킷으로
  건너뛰며 경고하는 문제를 고친다.

### 한 일

1. 서버에 이미 구현된 `7060~7063` 계약을 `PACKET_SPEC.md`에 반영하고, 클라이언트에
   packet ID, DTO, codec, TCP registry 등록을 복구했다.
2. 7061 payload를 서버와 같은 `WorldContext(12) + lifecycleRevision(4) + phase(1) +
   effectiveTick(4) + randomSeed(4)`의 25바이트로 읽는다.
3. `HostAuthoritySession`이 현재 world의 새 revision만 반영한다. 같은 revision·같은 내용은
   멱등 처리하고, 세대 불일치·오래된 revision·같은 revision의 내용 충돌은 버려 진단값에 남긴다.
4. 7061의 `Teardown`은 게임 단계 알림일 뿐 즉시 물리 시뮬레이션을 끄지 않는다. 권위 물리
   종료 책임은 기존 `9106 SimulationEndedNotification`에 유지했다.

### 검증

- Unity 생성 런타임 프로젝트: 성공(경고/오류 0).
- Unity 생성 에디터 프로젝트: 성공(기존 미사용 이벤트 경고 2건, 오류 0).
- 호스트 권위/상호작용 회귀 runner: **110 tests 통과**.
- WireCheck: **145 assertions 통과**. 7060~7063 전체 프레임 크기와 7061 서버 골든 벡터 포함.
- C++ Release `HostAuthorityRoomTests`: 통과.
- 실제 호스트/게스트 연결 Play Mode에서 경고 소멸과 단계 전환 체감은 아직 확인해야 한다.

---

## 2026-09-07 — 호스트 입력 지연·게스트 플레이어 관통 보정 (`test/host-authority-intergration`)

### 요청

- 인게임 호스트가 입력보다 한 박자 늦게 움직이는 현상을 줄인다.
- 게스트가 다른 플레이어를 계속 밀 때 화면상 관통한 뒤 키를 놓으면 이전 위치로 돌아오는
  예측/확정 불일치를 막는다.

### 한 일

1. 로컬 호스트의 `PlayerInputStream`을 실행 중인 `HostWorldRunner.NextTick`에 바인딩했다.
   새 명령은 `HostAuthorityWorldBridge`가 즉시 같은 권위 입력 버퍼에 제출한다.
2. 3101 서버 송신은 그대로 유지했다. 돌아온 3102가 같은 tick·내용이면 기존
   `HostInputBuffer` 중복 판정이 제거하므로 물리가 두 번 적용되지 않는다.
3. 게스트의 원격 표시 캐릭터에 비활성 `CharacterController`와 분리된 충돌 캡슐을 만들었다.
   물리 root/캡슐은 최신 확정 위치를 따르고, 자식 시각 모델만 보간 위치를 따른다.
4. 원격 명단·충돌 프록시 동기화를 로컬 캐릭터보다 먼저 실행하고, 변경된 프레임에 한 번만
   `Physics.SyncTransforms`를 호출해 그 프레임의 `CharacterController.Move`가 최신 충돌을 본다.

### 검증

- Unity 생성 런타임 `Assembly-CSharp.csproj`: 성공(경고/오류 0).
- Unity 생성 에디터 `Assembly-CSharp-Editor.csproj`: 성공(기존 미사용 이벤트 경고 2건).
- 호스트 권위/상호작용 회귀 runner: **105 tests 통과**. 로컬 빠른 경로의 정확한 tick·단일
  발행과 서버 loopback 중복 무효화를 포함한다.
- 실제 서버에 Unity 호스트/게스트 두 실행본을 붙인 Play Mode 체감 검증은 아직 필요하다.

---

## 2026-09-07 — 웨이팅룸 참가자 이동과 인게임 권위 전환 (`test/host-authority-intergration`)

### 요청

- 같은 방 참가자가 웨이팅룸에서 서로 보이고 움직인 뒤 인게임에서도 다시 만나게 한다.
- 폐기된 3003/3004 좌표 업로드는 살리지 않고 3101~3104 입력 기반 경로를 사용한다.

### 한 일

1. 서버가 전원 v3 capability를 확인한 방에 웨이팅룸용 `9103/9105` 권위 세션을 연다.
2. 참가·퇴장·강퇴 때 Room 명단과 권위 호스트를 기준으로 새 epoch를 발급해 이전 UDP를
   차단한다. 웨이팅룸 권위 세션은 Room 상태를 `Waiting`으로 유지해 추가 입장을 허용한다.
3. GameStart 때 웨이팅룸 datagram을 비우고 새 인게임 권위 context와 ready barrier로
   교체한다.
4. `DevWaitingRoomStage`에 `HostAuthorityLocalCharacter`,
   `HostAuthorityCharacterSpawner`, `HostAuthorityWorldBridge`를 연결했다. 실제 Room 슬롯으로
   로컬/원격 캐릭터를 배치하며 구형 좌표 컴포넌트는 주석 상태로 보존했다.

### 검증

- Unity 생성 `Assembly-CSharp.csproj` 컴파일: 성공(경고/오류 0).
- 호스트 권위/상호작용 회귀 runner: **104 tests 통과**.
- C++ Release `HostAuthorityRoomTests`: 통과. 웨이팅룸 시작·재협상 멱등성·입장 허용·명단
  변경 epoch·대기 중 timeout 제외·GameStart epoch 교체를 포함한다.
- 실제 서버와 Unity 두 실행본을 연결한 E2E는 아직 미확인이다. 실행 중인 기존 서버는 새
  바이너리를 사용하지 않으므로 종료 후 다시 빌드/실행해야 한다.

---

## 2026-09-07 — 인게임 호스트 권위 입력 relay/Unity 물리 연결 (`test/host-authority-intergration`)

### 요청

- 인게임 이동을 클라이언트 좌표 업로드가 아니라 입력 기반 호스트 중계로 실제 연결한다.
- 좌표 패킷 지원을 제거한다.
- 호스트 권위 패킷과 핸들러에 방향, 신뢰 경계, 검증 이유를 주석으로 남긴다.

### 한 일

1. 클라이언트에 `PlayerInputBatchNotification`(3102), `HostWorldSnapshotRequest`(3103)
   DTO/codec/registry를 추가했다.
2. `HostAuthorityWorldBridge`를 추가해 현재 방 참가자를 Unity 호스트 물리 월드에 등록하고,
   서버가 actor를 확정한 3102만 소비해 `HostWorldRunner`에서 물리를 진행한 뒤 3103을
   30Hz로 송신한다. TCP Room 명단의 EntityId를 `WorldSnapshotService`에 먼저 등록하므로
   게스트는 정상 3104를 unknown으로 버리지 않고 기존 보간 표현으로 소비한다.
3. `InGameEntryPoint`에서 `LocalCharacterStateReporter`와 `NetworkCharacterSpawner`를 더 이상
   붙이지 않는다. 3003/3004는 기본 registry와 C++ UDP dispatch에서도 제거했다.
4. C++ 서버는 표준 v3 크기(`WorldContext` 12B, input 22B, character 91B, body 62B)와
   3101~3104를 사용한다. 3101은 endpoint→Session→Room EntityId를 검증해 호스트에게만
   3102로 전달하고, 3103은 현재 호스트/epoch/단조 snapshot 검증 뒤 3104로 broadcast한다.
5. 9101 capability를 TCP 연결 직후 자동 실행해 GameStart 이전에 참가자 지원 여부가
   확정되도록 했다. 미협상 참가자가 있으면 구형 좌표 방식으로 fallback하지 않는다.
6. 클라이언트/서버에서 어긋나 있던 공통 상호작용 ID를 구현 계획 기준 `7000~7002`로 통일했다.
7. 패킷/핸들러 주석에 3101→3102, 3103→3104 방향, actor 위조 방지, host 출처 검증,
   `WorldContext` epoch fencing, UDP datagram/inputTick 중복 처리 책임을 명시했다.

### 검증

- `dotnet run --project Client/Tools/WireCheck/WireCheck.csproj`: 전체 통과(137 assertions).
- Unity 생성 C# 프로젝트 MSBuild: 런타임 성공, 에디터 성공(기존 미사용 이벤트 경고 2건).
- 호스트 권위/상호작용/legacy 비활성 회귀 runner: **104 tests 통과**.
- `Server/Server.slnx` Debug x64 전체 빌드 성공.
- `Server/Binary/Tests/Debug/HostAuthorityRoomTests.exe`: 통과.
- Unity batch 실행은 라이선스 클라이언트 실행 후 Package Manager IPC 연결 실패로 종료했다.
  따라서 실제 2~4 클라이언트 Play Mode/E2E는 미확인이다.

### 남은 일

- `HostAuthorityWorldBridge`의 3103 body 목록은 현재 비어 있다. 동적 Rigidbody 등록/캡처 필요.
- 권총/방망이의 fire 입력을 `HostAuthoritativeCharacter.InputResolved`에서 소비해 호스트 명중
  판정과 7013/7014 트랜잭션으로 연결해야 한다. 지금 완료된 것은 이동/캐릭터 충돌 경로다.
- 서버의 7011~7016 WorldCommand relay 및 9111/9114 clock probe 처리가 아직 없다.
- Unity Package Manager/라이선스 환경을 복구한 뒤 실제 서버와 2~4 클라이언트로 E2E할 것.

---

## 2026-09-07 - 기절 게이지 (`feat/stun-gauge`)

### 요청

사용자 제안 — "각 플레이어마다 보이지 않는 게이지를 두고, 공격당하면 게이지가 차올라
가득 찰 경우 기절. 맨손 10, 야구방망이·권총 15, 스턴건·전기 충격기 100. 기절이 풀리면
0이 아닌 50으로 초기화되며 시간이 지남에 따라 서서히 감소(1초당 1)."

기획서 §4.1의 "기본적으로는 손발을 통해 상대를 공격하며, 일정 횟수 이상 공격에 성공할
경우 대상을 기절시킬 수 있습니다"를 수치로 옮긴 것입니다.

### 분기 기준

이 브랜치는 `develop`이 아니라 **`feat/item-effects`에서 분기**했습니다.
두 작업이 `CatalogWeaponDamage.cs`와 `WeaponCatalog.asset`을 함께 고쳐,
develop에서 따로 파면 충돌이 확정적이기 때문입니다.
`feat/item-effects`가 먼저 머지되어야 합니다.

### 한 일

1. `StunGauge` — 누적·감쇠 규칙. UnityEngine 비의존이라 테스트로 검증합니다.
2. `WeaponDefinition.StunImpact` 추가. **기본값 100**이므로 값을 적지 않은 기존 항목은
   예전처럼 한 방에 기절시킵니다 — 기존 동작이 바뀌지 않습니다.
3. `StunnableActor`가 게이지를 보유. `ApplyStunImpact`가 새 진입점이고, 기절 중에는
   감소를 멈추며 깨어난 순간 50으로 되돌립니다.
4. `CatalogWeaponDamage.ApplyDirect`가 게이지를 거치도록 변경. 폭발 감쇠에 누적량도
   포함시켰습니다.
5. 카탈로그에 사용자 지정값 반영 — 전기 충격기 100 / 스턴건 100 / 야구방망이 15 / 권총 15.

### 설계 판단

- **`StunSeconds`가 0인 아이템은 게이지를 올리지 않습니다.** 연막탄·섬광탄이 여기
  해당하며, 기획서 §7.1의 "방해용 아이템을 골랐다면 기절은 손발로"와 맞습니다.
- **가득 찬 뒤 또 맞아도 기절이 겹치지 않습니다.** 겹치면 최대 기절 3초(§7.3)를
  넘어서게 됩니다.
- **폭발 감쇠를 누적량에도 적용**했습니다. 반경 끝에서 스친 사람이 정면 피격과 같은
  양을 받으면 안 됩니다.

### 알려진 한계

⚠️ **맨손 값(10)은 아직 쓰이지 않습니다.** `PlayerBasicAttackState`가 애니메이션만
재생하고 **명중 판정이 없습니다**(CHS-019 미착수). 상수는 `StunGauge.BareHandImpact`에
준비해 두었으므로 판정이 붙을 때 연결하면 됩니다. 이 브랜치만으로는
"맨손 10대에 기절"이 게임에서 일어나지 않습니다.

### 검증

**한 것** — Roslyn 컴파일(런타임 275 / 에디터 35 소스, 경고 0),
게이지 규칙 단언 **25개 실행 전부 통과**(`StunGaugeTests` 14건 포함).

**하지 않은 것** — Unity Test Runner, Play Mode. **실제로 때려서 기절시켜 본 적이
없습니다.** 특히 야구방망이 7대·맨손 10대가 실제 전투에서 적절한지, 초당 1 감소가
너무 느리거나 빠르지 않은지는 조작해 봐야 압니다.

### 다음 사람이 할 일

1. Unity에서 실제로 때려 보고 7대·10대 감각을 확인할 것.
2. 게이지가 보이지 않으므로 **디버그 표시**가 있으면 조정이 쉽습니다.
   `StunnableActor.StunGauge.Ratio`를 읽으면 됩니다.
3. CHS-019 맨손 명중 판정을 붙일 때 `StunGauge.BareHandImpact`를 연결할 것.

---

## 2026-09-07 - 아이템 시야 방해 효과 (`feat/item-effects`)

### 요청

"문 · 그림 · 아이템 동작 구현" 중 **아이템**. 다만 사용자 결정으로 **드래프트와
러버밴딩은 제외**하고 아이템 효과만 진행했습니다.

### 제외한 이유 (사용자 결정)

ITM-016 순위별 등급 출현 확률표가 기획 미정입니다. 러버밴딩 추첨 규칙 자체를 정할 수
없으므로 ITM-001(3개 중 1개 선택) · ITM-002(러버밴딩) · ITM-003 · ITM-004는
**논의 대상으로 남겨 두고 착수하지 않았습니다.**

### 한 일 - ITM-014 시야 방해

1. `WeaponDefinition`에 `BlindSeconds` / `SmokeSeconds` / `SmokeRadius` 추가.
   **기본값 0이라 기존 20종의 동작은 변하지 않습니다.**
2. `VisionEffectState` - 회복 규칙. UnityEngine 비의존이라 테스트로 검증합니다.
   섬광과 연막을 따로 세고, 약한 효과가 강한 효과를 덮어쓰지 않습니다.
3. `PlayerVisionEffects` - 화면 표현(OnGUI 프로토타입). 섬광은 백화, 연막은 회색 감쇠.
4. `SmokeCloud` - 착탄 지점의 연막. 안에 있는 사람에게 매 프레임 짧은 효과를 갱신해,
   밖으로 나가면 자동 회복됩니다. 던진 사람도 자기 연막에 갇힙니다.
5. 연결 - 섬광은 `CatalogWeaponDamage.ApplyDirect`(근접·히트스캔·폭발이 모두 지나는
   단일 통로), 연막은 `ApplyBlast`. `ScaledByFalloff`에 `BlindSeconds`를 추가해
   폭발형 섬광이 반경 끝에서도 정면 피격과 같아지지 않게 했습니다.

### 설계 판단

- **기절을 대체하지 않고 따로 겁니다.** EXC-007이 "상위 등급 아이템일수록 기절이 없어
  검거가 불가능해지는 역방향 밸런스"를 지적했으므로, 시야 방해가 기절 자리를 차지하면
  같은 문제가 커집니다.
- **카탈로그 에셋을 손대지 않았습니다.** `WeaponCatalog.asset` YAML을 직접 편집하는 것은
  `AGENTS.md`가 경계하는 작업이고, 수치는 밸런스 결정이라 기획 몫입니다.

### 카탈로그 항목 추가 (기획서 대조 후 보강)

기획서 §4.2를 확인한 결과 **연막탄(C)·섬광탄(C)이 목록에 있는데 에셋에만 누락**돼
있었습니다. 사용자 확인 — "C등급 아이템이 부족하여 기획서에 추가했는데 현재 누락되어
있음". 그래서 `WeaponCatalog.asset`에 두 항목을 추가했습니다.

| 항목 | 등급 | 설정값 (초기값) |
|---|---|---|
| 연막탄 | C | `SmokeSeconds 8` · `SmokeRadius 6` · `BlastRadius 0`(밀지 않음) · 쿨타임 8 |
| 섬광탄 | C | `BlindSeconds 2.5` · `BlastRadius 8`(범위 판정용) · 쿨타임 8 |

- 둘 다 `Behavior=Projectile`, `StunSeconds 0`, `KnockbackSpeed 0`입니다 —
  기절·넉백을 주지 않는 순수 방해 아이템입니다.
- 이펙트 프리팹은 `{fileID: 0}`으로 비워 두었습니다. `CatalogWeaponFx`가 null을
  건너뛰므로 동작에 지장이 없고 `WeaponCatalogAutoFill`로 채우면 됩니다.
- **YAML을 직접 편집했습니다.** Unity Editor를 쓸 수 없어서인데, 기존 항목은 한 줄도
  건드리지 않고 같은 형태의 리스트 원소 두 개만 추가했습니다(diff 36줄 전부 추가).
  Unity가 열릴 때 정상 임포트되는지 확인이 필요합니다.
- 등급 분포가 A 3 / B 5 / C 4가 되어, 앞서 우려한 "C등급 전투 아이템이 하나뿐" 문제는
  해소됐습니다.

**수치는 밸런스 확정값이 아닙니다.** 조작해 보고 조정해야 합니다.

### 검증

**한 것** - Roslyn 컴파일(런타임 274 / 에디터 34 소스, 경고 0),
회복 규칙 단언 **17개 실행 전부 통과**.

**하지 않은 것** - Unity Test Runner, Play Mode. 카탈로그 값이 없어
**연막·섬광을 실제로 맞아 본 적이 없습니다.** 화면 불투명도(0.92 / 0.78)와
페이드 0.6초는 눈으로 맞춰 보지 않은 초기값입니다.

### 다음 사람이 할 일

1. Unity에서 카탈로그가 정상 임포트되는지 확인하고 실제로 맞아 볼 것.
   화면이 너무 하얗거나 너무 옅으면 `PlayerVisionEffects`의 상수 두 개를 조정.
   지속 시간·반경도 초기값이므로 함께 조정.
2. 기획에 **ITM-016 확률표**를 요청할 것. 그게 나와야 드래프트를 시작할 수 있습니다.
3. 남은 아이템 - ITM-013 이동수단(선택), ITM-010 약(패널티 시스템이 없어 선행 불가).
4. ITM-019(아이템 습득의 즉시 확정 제거)는 이번 범위에서 빠졌습니다.
   그림 쪽 `IPaintingAuthority`와 같은 패턴으로 붙이면 됩니다.
## 2026-09-07 — 권위 제어 ID 원복과 인게임 이동 더미 비활성화 (`test/host-authority-intergration`)

### 요청

- 통신 설계 표준안과 서버 구현에 맞춰 클라이언트 권위 제어 패킷을
  `7001~7007`에서 `9101~9107`로 되돌린다.
- 인게임 엔트리 포인트에서 돌아다니는 더미를 삭제하지 않고 주석 처리한다.

### 한 일

- `ProtocolCapabilityRequest`부터 `MembershipChangeNotification`까지 표준안 원본
  `9101~9107`로 변경했다. 월드 명령 `7011~7016`은 그대로 유지했다.
- v3 TCP 8바이트 헤더 판정을 `4101~4106`, `7011~7016`, `9101~9107`의 명시적
  세 구간으로 바꿔, 비워진 `7001~7007`이 잘못 8바이트 헤더로 해석되지 않게 했다.
- 독립 루프백 호스트의 권위/시작 알림을 `9103/9105`로 변경하고 TCP 알림 프레임에
  8바이트 헤더와 `sequence=0`을 기록하도록 맞췄다.
- `InGameEntryPoint`의 `WhaleBootstrap.EnsureBuilt`와 `CatBootstrap.EnsureBuilt` 호출만
  주석 처리했다. 더미 구현과 정적 `MapDressingBootstrap`은 보존했다.
- `PACKET_SPEC.md`, 코드 주석, 에디터 테스트, `WireCheck` 기대값을 함께 갱신했다.

### 검증

- `git diff --check`: 오류 없음(Windows 줄바꿈 경고만 존재).
- `dotnet run --project Client/Tools/WireCheck/WireCheck.csproj`: 전체 통과,
  Drawing/Host Authority 137개 단언 통과.
- Unity Editor/Test Runner와 실제 C++ 서버 연동은 실행하지 않았다.

---

## 2026-09-07 — 문 잠금장치와 QTE, Toast 큐 (`feat/door-lock-qte`)

### 요청

"문 · 그림(오브젝트) · 아이템 동작 구현" 중 **클라이언트 작업 명세의 착수 1~3번**
(QTE 컴포넌트 → UIToast Queue → 잠금장치·문 상태기계)을 git flow 브랜치에서 진행.

### 선행 확인

- 로컬 `develop`이 `origin/develop`보다 **17커밋 뒤처져 있어** 먼저 병합했습니다.
  로컬 전용 커밋 13개는 전부 머지 커밋이라 내용 충돌이 없었습니다.
- 작업 전 로컬 수정 35건(머티리얼·`InGameScene.unity`)은 **stash에 보관**했습니다
  (`stash@{0}` — "wip: 로컬 머티리얼/씬 변경"). 이 작업과 무관하므로 복원 여부는
  소유자 판단입니다.
- **겹치는 원격 브랜치 2개를 확인했습니다.**
  - `feature/client-host` — 호스트 권위 기반(`HostWorldRunner` 등). 제안 패킷
    `3101/3102` 충돌을 **이미 해결**해 입력 배치를 `3200~3203`으로, 상호작용을
    `7000~7002`로 옮겨 두었습니다.
  - `feature/drawing-connection` — Canvas `4101~4106`, WorldCommand `7101~7106`,
    Capability `7901~7907`을 이미 잡았습니다.
  - 두 브랜치 모두 `DoorLock` / `Qte*` / `ToastQueue`는 건드리지 않아 이번 작업과
    코드 충돌이 없습니다. 다만 `DrawingSliceBootstrap.cs`는 양쪽이 수정하므로
    병합 시 충돌이 예상됩니다.

### 한 일

1. **`Features/Security/` 슬라이스 신설** — 잠금장치와 QTE. 파일 15개.
   - `QteSession`이 자물쇠·도어락·탈옥 세 용도를 한 상태기계로 처리합니다.
     규칙이 "제한 시간 안에 순서대로, 틀리면 처음부터"로 셋 다 같고 파라미터만
     다르기 때문입니다.
   - 확정 수치를 `SecurityRules`에 근거 ID와 함께 고정했습니다.
   - `QteSession`은 UnityEngine 비의존입니다. 시간을 호출자가 넘깁니다.
2. **`UI/Runtime/Toast/` 신설** (CLI-009) — `ToastQueue`가 큐잉·병합·순차 표시를
   맡고, `AlarmToast`는 문구를 만들어 넣는 정적 헬퍼가 됐습니다.
3. **`DoorLock`** — `IInteractable`. `Closed / Open / Locked` 3상태이며 파괴 없음.
   상태 변경은 `ApplyAuthoritativeState` 하나로만 통과시켜, 나중에 `DoorChange`
   수신부로 바꿀 때 빠지는 경로가 없게 했습니다.
4. **입력 충돌 2건 수정** (`PlayerInteractor`) — 잠금 중에도 돌던 `UpdateCarry`와
   `UpdateHeldItemHotkeys`를 막았습니다. R(던지기)이 QTE 시퀀스 키와 겹쳐,
   해제를 시도하다 들고 있던 그림을 집어던지는 문제가 있었습니다.
5. **테스트 2종** — `QteSessionTests`, `ToastQueueTests`.

### 결정과 근거

- **키 시퀀스는 호스트/서버가 발급합니다**(사용자 확정). 클라가 만들면 화면에 뜨기
  전에 정답을 알 수 있습니다. 와이어가 없어 `LocalQteChallengeSource`가 임시로
  만들되, 이것은 조작감 확인용이지 보안 경계가 아니라고 코드에 명시했습니다.
- **문에 내구도·파괴 상태를 만들지 않았습니다**(사용자 확정). 와이어의
  `DoorChange.durability`와 `state=3 broken`은 쓰지 않습니다.
- **"처음부터"의 범위는 단계가 아니라 챌린지 전체**로 잡았습니다. PEN-007이
  "한 번이라도 실패하면 처음부터"라고 명시했기 때문입니다.
- **억지로 열기는 G 2초 홀드로 가정했습니다.** E 홀드는 쓸 수 없습니다 —
  `PlayerInteractor`가 이미 E 홀드 1초를 그림 절도(CHS-006)에 쓰고 있어서, 라이벌
  집 앞에서 E를 누르면 절도와 강제 개방이 동시에 진행됩니다. **판정 방식 자체가
  기획 미확정**이므로 확정되면 고쳐야 합니다.
- **`HouseDoor`는 건드리지 않았습니다.** 거리 기반 연출이고 규칙과 무관합니다.

### 검증

**한 것** — `QteSession`, `ToastQueue`와 그 의존 타입 11개를 저장소 밖으로 복사해
`dotnet` (`LangVersion 9.0`)으로 컴파일하고, EditMode 테스트와 같은 단언을 콘솔
러너로 실행했습니다. **85개 단언 전부 통과**했고 컴파일 경고·오류는 없었습니다.

**하지 않은 것 (중요)**

- **Unity 컴파일을 하지 않았습니다.** UnityMCP가 `ConnectionRefused`입니다.
  따라서 `DoorLock`, `QteRunner`, `QteHud`, `ToastPresenter`, `AlarmToast`,
  `DrawingSliceBootstrap`, `PlayerInteractor` 등 **UnityEngine에 의존하는 파일은
  컴파일조차 확인하지 못했습니다.**
- Unity Test Runner를 돌리지 않았습니다. 위 85개는 같은 단언을 콘솔에서 돌린 것이지
  Test Runner 실행 결과가 아닙니다.
- Play Mode에서 실제로 문 앞에 서서 QTE를 눌러 보지 않았습니다. **조작감·난이도·
  프롬프트 가독성은 전부 미검증**입니다.
- `.meta` 파일을 손으로 만들었습니다(GUID는 무작위 생성). Unity가 처음 열릴 때
  받아들이는지 확인하지 않았습니다.

### 다음 사람이 할 일

1. Unity를 열어 컴파일과 Console을 확인하고, `InGameScene`에서 밤에 라이벌 집
   문 앞에 서서 QTE를 실제로 눌러 볼 것. 5초/3초가 실제로 칠 만한지 확인.
2. 기획에 **억지로 열기 판정 방식**을 확정 요청할 것 (CHS-018). 지금은 가정입니다.
3. 기획에 **CHS-018 문구 수정**을 요청할 것 — 시트는 "물리적으로 파괴하면 경보"이나
   확정 사항은 "파괴 없음"입니다.
4. 와이어가 붙으면 `QteChallengeService.SetSource`에 서버 발급 구현을 끼우고,
   `DoorLock.ApplyAuthoritativeState`를 `DoorChange` 수신부로 연결할 것.
5. 아이템 드래프트(ITM-001)가 붙으면 `DrawingSliceBootstrap.InstallDoorLock`
   테스트 픽스처를 제거할 것.
> 아래 항목은 병합 전 초기 작업 기록입니다. 현재 상태는 위의 최신 아이템 항목과
> `CURRENT_STATE.md`를 기준으로 하며, 연막탄·섬광탄은 현재 카탈로그에 추가되어 있습니다.

## 2026-09-07 - 아이템 시야 방해 효과 (`feat/item-effects`)

### 요청

"문 · 그림 · 아이템 동작 구현" 중 **아이템**. 다만 사용자 결정으로 **드래프트와
러버밴딩은 제외**하고 아이템 효과만 진행했습니다.

### 제외한 이유 (사용자 결정)

ITM-016 순위별 등급 출현 확률표가 기획 미정입니다. 러버밴딩 추첨 규칙 자체를 정할 수
없으므로 ITM-001(3개 중 1개 선택) · ITM-002(러버밴딩) · ITM-003 · ITM-004는
**논의 대상으로 남겨 두고 착수하지 않았습니다.**

### 한 일 - ITM-014 시야 방해

1. `WeaponDefinition`에 `BlindSeconds` / `SmokeSeconds` / `SmokeRadius` 추가.
   **기본값 0이라 기존 20종의 동작은 변하지 않습니다.**
2. `VisionEffectState` - 회복 규칙. UnityEngine 비의존이라 테스트로 검증합니다.
   섬광과 연막을 따로 세고, 약한 효과가 강한 효과를 덮어쓰지 않습니다.
3. `PlayerVisionEffects` - 화면 표현(OnGUI 프로토타입). 섬광은 백화, 연막은 회색 감쇠.
4. `SmokeCloud` - 착탄 지점의 연막. 안에 있는 사람에게 매 프레임 짧은 효과를 갱신해,
   밖으로 나가면 자동 회복됩니다. 던진 사람도 자기 연막에 갇힙니다.
5. 연결 - 섬광은 `CatalogWeaponDamage.ApplyDirect`(근접·히트스캔·폭발이 모두 지나는
   단일 통로), 연막은 `ApplyBlast`. `ScaledByFalloff`에 `BlindSeconds`를 추가해
   폭발형 섬광이 반경 끝에서도 정면 피격과 같아지지 않게 했습니다.

### 설계 판단

- **기절을 대체하지 않고 따로 겁니다.** EXC-007이 "상위 등급 아이템일수록 기절이 없어
  검거가 불가능해지는 역방향 밸런스"를 지적했으므로, 시야 방해가 기절 자리를 차지하면
  같은 문제가 커집니다.
- **카탈로그 에셋을 손대지 않았습니다.** `WeaponCatalog.asset` YAML을 직접 편집하는 것은
  `AGENTS.md`가 경계하는 작업이고, 수치는 밸런스 결정이라 기획 몫입니다.

### 알려진 한계 - 중요

⚠️ **지금은 실제로 발동하지 않습니다.** 카탈로그 20종 중 연막탄·섬광탄 항목이 없고
어느 항목에도 시야 수치가 들어 있지 않습니다. Unity에서 `WeaponCatalog.asset`에 항목을
추가하고 `BlindSeconds` / `SmokeSeconds` / `SmokeRadius`를 채워야 동작합니다.
**코드 경로는 완성되어 있고 데이터만 비어 있는 상태입니다.**

### 검증

**한 것** - Roslyn 컴파일(런타임 274 / 에디터 34 소스, 경고 0),
회복 규칙 단언 **17개 실행 전부 통과**.

**하지 않은 것** - Unity Test Runner, Play Mode. 카탈로그 값이 없어
**연막·섬광을 실제로 맞아 본 적이 없습니다.** 화면 불투명도(0.92 / 0.78)와
페이드 0.6초는 눈으로 맞춰 보지 않은 초기값입니다.

### 다음 사람이 할 일

1. Unity에서 카탈로그에 연막탄(C) · 섬광탄(C)을 추가하고 수치를 채운 뒤 실제로
   맞아 볼 것. 화면이 너무 하얗거나 너무 옅으면 상수 두 개를 조정.
2. 기획에 **ITM-016 확률표**를 요청할 것. 그게 나와야 드래프트를 시작할 수 있습니다.
3. 남은 아이템 - ITM-013 이동수단(선택), ITM-010 약(패널티 시스템이 없어 선행 불가).
4. ITM-019(아이템 습득의 즉시 확정 제거)는 이번 범위에서 빠졌습니다.
   그림 쪽 `IPaintingAuthority`와 같은 패턴으로 붙이면 됩니다.

---

## 2026-09-07 - 그림 운반 원장과 요청/확정 분리 (`feat/painting-ledger`)

### 요청

"문 · 그림 · 아이템 동작 구현" 중 **그림**. 클라이언트 작업 명세의 착수 4번
(그림 ID 원장화 · 즉시 확정 제거).

### 착수 전 조사 - 범위가 절반으로 줄었습니다

`origin/feature/drawing-connection`(백성수, `f39417f`)을 먼저 읽었습니다.
**Canvas·Stroke 쪽은 이미 구현되어 있습니다** - `DrawingService`(스트로크 원장,
canvasRevision, resync), `DrawingLease`(편집 임대), `HostCanvasAuthority`(호스트 검증),
`CanvasEditMode`(Original/Sabotage/Reinforce), `NetworkCanvasBinding`(uint paintingId/canvasId).
DRW-014~019 · DRW-032/033 · CHS-013/014/015가 그쪽 소유입니다.

그 브랜치가 **손대지 않은 것**만 이번 범위로 잡았습니다 - `Painting.cs`, `House.cs`,
`PlayerInteractor.cs`는 전혀 수정되지 않았습니다(확인함).

### 한 일

1. **원장 도입** - `PaintingLedger`가 `paintingId -> canvasId · creator · carrier ·
   lastSecuredHouse · state · revision`을 들고 단일 writer로 확정합니다(CHS-028).
   UnityEngine 비의존이라 테스트로 규칙을 그대로 검증합니다.
2. **`Painting`의 속성을 파생값으로 전환** - `OwnerLabel` / `CurrentHouse` / `LastHouse`
   / `StolenHoldSeconds`가 이제 원장에서 계산됩니다. **기존 호출부 8곳(MatchDirector,
   PhaseController, PaintingTouchUp, PaintingReview, CanvasPainter 등)은 고치지
   않았습니다** - 진실의 위치만 옮기고 인터페이스는 유지하는 쪽을 택했습니다.
3. **요청/확정 분리**(ITM-019) - 집기·놓기·절도 홀드·배치가 전부
   `IPaintingAuthority`를 지나고, 화면 반영은 콜백 안에서만 일어납니다.
   `PlayerInteractor.TryGrab`/`ReleaseHeldCarryable`을 요청부와 반영부
   (`AttachCarryable`/`DetachCarryable`)로 쪼갰습니다.
4. **절도 홀드 점유** - 예전에는 두 사람이 각자 타이머를 돌리다 먼저 채운 쪽이
   가져갔습니다. 지금은 홀드 시작이 원장 명령이라 한 명만 점유합니다.
5. **`House.ReceivePainting`** - 배치를 요청하고 확정된 경우에만 화면을 옮깁니다.
   `Painting.SetHouse`는 삭제하고 `ApplyConfirmedPlacement`로 대체했습니다.
6. **`PaintingActors`** - 라벨(string) ↔ 행위자 ID(uint) 대응표. `MatchDirector`를
   건드리지 않으려고 참가자 순서로 ID를 계산합니다.

### 작업 중 발견해 고친 결함 1건

`Painting.CreateFromCanvas`는 `AddComponent<Painting>()`(= Awake에서 원장 등록) 뒤에
`SetOwnerLabel`을 부릅니다. 등록 시점의 창작자는 프리팹 기본값 "Player"라서,
채우기만 하는 `ResolveCreator`로는 **라이벌 3명의 그림이 전부 로컬 플레이어 것으로
기록**됩니다. 그러면 자기 그림을 훔치는 판정이 되어 절도 홀드가 걸리지 않습니다.
`AssignCreator`(덮어쓰기)를 따로 두어 해결했습니다.

### 결정과 근거

- **운반 감속 수치를 바꾸지 않았습니다** — 그리고 이후 확인 결과 <b>그게 맞았습니다.</b>
  기획서 §7.3과 CHS-008의 "10%"는 문서가 뒤처진 것이고, 10%로는 감속이 체감되지 않아
  30%로 상향한 것이 현재 의도입니다. 다만 확정값은 아니며 맵 확정 시 재조정됩니다.
  값은 `PaintingLedger.CarryMoveSpeedRateBp`와 `PlayerMovementConfig._carrySpeedMultiplier`
  두 곳에 있습니다.
- **"처음부터"의 범위** 등 나머지는 요구사항 문구를 그대로 따랐습니다.
- **Canvas 쪽은 건드리지 않았습니다.** `drawing-connection` 소유입니다.

### 검증

**한 것**
- Roslyn 컴파일(Unity csproj 참조 재사용) - 런타임 278 소스 / 에디터 34 소스,
  `/warn:2` 기준 **경고 0건**.
- 원장 규칙 단언 **44개 실행, 전부 통과**(`PaintingLedgerTests`와 같은 단언을
  UnityEngine 없이 콘솔에서 실행).

**하지 않은 것**
- Unity Test Runner, Play Mode. **실제로 집고 훔치고 놓아 보지 않았습니다.**
- `.meta`는 손으로 만들었습니다(GUID 무작위).
- 요청/확정 분리 뒤 조작 반응이 느려졌는지 확인하지 않았습니다. 로컬 확정은 동기라
  체감 차이는 없어야 하지만 실측하지 않았습니다.

### 다음 사람이 할 일

1. Unity에서 컴파일·Console 확인 후 밤에 라이벌 집에서 실제로 훔쳐 볼 것.
   특히 **라이벌 그림에 절도 홀드가 정상적으로 걸리는지**(위 결함 지점).
2. ~~기획에 CHS-008 감속률 확정 요청~~ — **해소됨.** 30%가 의도된 값이며 기획서
   §7.3과 요구사항 시트의 "10%"를 갱신하면 됩니다.
3. `feature/drawing-connection` 머지 후 `NetworkCanvasBinding.PaintingId`와
   `Painting.PaintingId`를 하나로 합칠 것. 지금은 서로 다른 출처입니다.
4. 와이어가 붙으면 `PaintingAuthorityService.SetAuthority`에 호스트 구현을 끼울 것.

### 남은 충돌 예상

`DrawingSliceBootstrap.cs` - `feat/door-lock-qte`와 `feature/drawing-connection`
양쪽 모두 이 파일을 수정합니다.

---

## 2026-09-07 — 콘셉트 캐릭터 5종 실루엣 로프트로 재제작 + Unity 반입

### 결과

`image (10)~(14)` 턴어라운드 시트 기준으로 Dog / Cat / Chick / Bunny / Pig 5종을 다시 만들고
Unity까지 반입했습니다. `InGameScene`에서 실제로 플레이어로 나옵니다.

| 종 | 정점 | 삼각형 | 본 | 클립 | 리그 |
|---|---:|---:|---:|---:|---|
| Dog | 5,415 | 5,604 | 18 | 6 | Generic |
| Cat | 5,949 | 4,932 | 18 | 6 | Generic |
| Chick | 4,206 | 3,876 | 18 | 6 | Generic |
| Bunny | 5,749 | 5,924 | 18 | 6 | Generic |
| Pig | 5,082 | 4,924 | 18 | 6 | Generic |

프리팹 5 · Animator Controller 5 · Avatar Mask 5 · `PrefabCatalog` 등록 5(`ePrefabId` 103~107)
전부 생성·검증했습니다.

### 왜 방식을 바꿨나

처음에는 타원체·박스를 쌓았습니다. **정면은 맞아도 측면이 계속 무너졌고 Dog 하나로 다섯 번
반복해도 수렴하지 않았습니다.** 부위별 깊이(Y)를 정면과 따로 지정할 수단이 없는 것이 원인이라,
정면·측면 외곽선을 동시에 받는 `Client/Tools/Blender/silhouette_loft.py`를 새로 만들었습니다.
방법과 함정은 `Client/Docs/CONCEPT_SHEET_MODELING.md`가 소유합니다.

### ⚠️ 남은 일 — 우선순위 순

**1. 대부분이 커밋되지 않았습니다 (가장 위험)**

| 경로 | 상태 |
|---|---|
| `Features/Player/Prefabs/ConceptCharacters/` | 미커밋 (프리팹 5) |
| `Features/Player/Animations/ConceptCharacters/` | 미커밋 (컨트롤러 5 + 마스크 5) |
| `Tools/Blender/silhouette_loft.py` | 미커밋 |
| `Docs/CONCEPT_SHEET_MODELING.md` | 미커밋 |
| `Models/ConceptCharacters/*.fbx`, `Art/ConceptCharacters/` | 추적 중이나 전부 수정 상태 |

**이 카테고리는 실제로 한 번 유실된 전례가 있습니다.** 프리팹·컨트롤러·마스크 15개가 미커밋
상태에서 삭제돼 휴지통에도 없었고, `ConceptCharacterUnityBuilder.cs`가 살아남은 덕분에만
복구됐습니다. 재생성 수단이 없는 산출물은 미커밋으로 두지 마십시오.

**2. 검증되지 않은 항목**

- Animator가 6클립을 **실제로 전환**하는지. Idle만 확인했고 Draw / Carry / HoldItem / PickUp 미확인
- 걷기 보폭과 이동 속도가 맞는지 (`chibi_rig.stride_speed` 미검증). 발 미끄러짐 여부
- 5종을 동시에 배치했을 때의 성능
- Unity Avatar 매핑은 **확인 대상이 아닙니다** — Generic 리그라 휴머노이드 Avatar가 없습니다

**3. 알려진 품질 한계**

- 시트는 실제 조형된 메시를 렌더한 것이라 100% 재현되지 않습니다. 실루엣·비율·색 배치까지가
  이 방법의 사정권이고, 특히 **Dog 측면의 귀가 시트보다 두껍습니다**
- **Dog 귀가 z 0.82까지 내려와 `rigid_above_z`(0.96)보다 아래입니다.** 머리에 고정되지 않아
  머리를 크게 돌리는 연출에서 귀 아래쪽이 따라오지 않습니다. 걷기 정도에서는 드러나지 않습니다
- 기존 `UnityChanPlayer`는 Humanoid + `unitychanAvatar`라 **이 5종과 애니메이션을 공유하거나
  리타게팅할 수 없습니다.** 캐릭터별 전용 컨트롤러를 쓰는 구조입니다

---

## 2026-09-07 — UnityMCP 재연결 후 런타임 검증 (테스트·씬 흐름·빌드)

### 요청

`CURRENT_STATE.md`에 "미확인"으로 남아 있던 항목을 실제로 돌려서 채울 것.

### 한 일 / 결과

1. **EditMode 테스트 189개 실행 → 4개 실패.**
   상세는 `CURRENT_STATE.md`의 "테스트" 절. 4건 모두 문서·에셋 작업과 무관한 기존 실패.
2. **씬 흐름 Play Mode 실측.** `SceneFlow.Load()`로
   Start → Lobby → WaitingRoom → InGame → Ending 전 구간 전이 성공, **Console 에러 0건**.
   런타임 서비스(`GameInstance`/`Services`/`SceneFlow`/`UI`/`Login`/`Lobby`/`Room`)
   전부 non-null 확인. `eSceneId` 6개 모두 `CanStreamedLevelBeLoaded == true`.
3. **Windows64 개발 빌드 실행** (출력은 scratchpad, 저장소 밖).

### 이번에 드러난 문서 오류 2건 (고쳤습니다)

| 잘못 쓴 내용 | 실제 | 고친 곳 |
|---|---|---|
| 와이어 헤더가 8바이트라고 단정 | **TCP 4바이트 / UDP 8바이트**로 코드가 갈라져 있고 `PACKET_SPEC.md`와 어긋남 | `PROJECT_OVERVIEW.md`, `CURRENT_STATE.md` |
| `AppFlowManager — 씬/상태 전이` | `AppFlowManager`는 **빈 클래스**. 실제 전이는 `SceneFlowManager` | `PROJECT_STRUCTURE.md` |

### ⚠️ 팀 결정이 필요한 사안

**`PACKET_SPEC.md`와 코드의 헤더 규격이 다릅니다.** 문서는 8바이트 단일 헤더, 코드는
TCP 4바이트 + UDP 8바이트. 코드 주석은 `PACKET_SPEC.md`가 폐기 처리한
`CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md`를 근거로 인용하고 있어, 두 문서가 서로를
낡았다고 가리키는 상태입니다. 테스트도 절반만 4바이트로 옮겨져 2건이 실패합니다.

`AGENTS.md` 규칙대로 **문서를 먼저 고쳐 합의한 뒤** 코드·테스트를 맞춰야 하며,
서버 담당자와 함께 정할 사안이라 이번에는 손대지 않았습니다.

### 검증한 것 / 안 한 것

- **안 한 것:** UI·서버로 구동되는 실제 사용자 흐름(전이를 코드로 강제했습니다),
  서버 기동, Vivox 통화, PlayMode 테스트, 성능 프로파일링.

### 다음 할 일

1. 헤더 규격을 서버 담당자와 합의하고 `PACKET_SPEC.md` → 코덱 → 테스트 순으로 정렬.
2. `PlayerMovementService`의 퇴장 처리 결함 수정
   (`입장과_퇴장이_원격_목록에_반영된다`).
3. `UdpMovementIntegrationTests` 두 번째 datagram 미도달 원인 확인 (throttle 의심).
4. 미사용으로 판명되면 `AppFlowManager`, `Fusion/` 스텁 6종, `MyWorldEntryPoint` 정리.

---

## 2026-09-07 — 콘셉트 시트 기반 로우폴리 캐릭터 5종 1차 모델·리그 제작

### 요청

`Client/Art/image (10).png`부터 `image (14).png`까지의 정면·측면·후면 콘셉트 시트를
기준으로, 기존 Bunny/BlackCat 메시를 재사용하지 않고 신규 캐릭터를 제작.

### 한 일

- Dog / Cat / Chick / Bunny / Pig의 신규 경량 메시와 공통 18본 리그를 절차적으로 제작.
- 첫 공통 체형 시안은 콘셉트와 차이가 커 폐기하고, Dog V2 승인 기준으로 나머지 4종도
  각각 독립 실루엣으로 재제작. 머리·몸·팔다리에 부드러운 스킨 셰이딩 적용.
- 캐릭터별 `.blend` 원본을 `Art/ConceptCharacters/<이름>/`, Unity용 FBX를
  `Assets/Game/Features/Player/Models/ConceptCharacters/`에 생성.
- Walk / Idle / Carry / Draw / HoldItem / PickUp 6개 액션을 각 FBX에 포함.
- 재현 가능한 생성·검증 스크립트 `Tools/Blender/concept_characters_build.py`,
  `concept_characters_verify.py` 추가.
- 정지 및 Walk 7프레임 미리보기 렌더로 의상 노출과 기본 웨이트 변형 확인.

### 검증

- Blender 5.1에서 FBX 5개를 빈 씬에 재임포트. 전부 단일 메시·단일 아머처·18본·6액션.
- 최종 정점/면: Dog 643/867, Cat 1328/1971, Chick 736/1206,
  Bunny 1804/3181, Pig 1172/1857.
- Unity가 생성한 `.meta`에서 5개 모두 `animationType: 2`(Humanoid), 임포트 경고 문자열 없음.
- Unity Avatar Configure의 매핑 유효성 및 실제 Animator 재생은 아직 미확인.

### 다음 할 일

1. Unity Inspector에서 각 Avatar 매핑이 초록색인지 확인하고 필요하면 본 매핑을 고정.
2. 프로젝트의 플레이어 Animator/컨트롤러에 한 캐릭터를 연결해 6개 클립을 Play Mode 검증.
3. 콘셉트 시트와 비교해 비율·의상·얼굴 디테일을 2차 보정하고 프리팹화.

## 2026-09-07 — 문서 위치를 Client/ 아래로 이동, 신규 에셋팩 5종 정리

### 요청

"나는 Client만 건드리는데 다른 걸 뭘 건드렸냐" — 확인 결과 저장소 루트에 `AGENTS.md`,
`CLAUDE.md`, `ProjectDocs/`를 새로 만든 것이 사용자 담당 범위를 벗어나 있었습니다.
전부 `Client/` 아래로 옮기고, 같은 김에 새로 임포트된 에셋팩도 정리하기로 했습니다.

### 한 일

1. **문서 이동**
   - `AGENTS.md` → `Client/AGENTS.md`, `CLAUDE.md` → `Client/CLAUDE.md`
   - `ProjectDocs/` → `Client/Docs/Project/` (21개 파일)
   - 두 진입점 문서를 **클라이언트 범위로 다시 작성**했습니다. 서버 규칙을 직접
     서술하던 부분을 빼고 "서버는 `Server/AGENTS.md`가 지침, 문서는 `Server/docs/`에만"
     이라는 포인터로 줄였습니다. 패킷은 양쪽 작업이라는 점만 남겼습니다.
   - 본문 경로 표기(`ProjectDocs/…` → `Client/Docs/Project/…`)와 상대 링크를 전부
     갱신했습니다. 단, 아카이브 배너의 "원본 위치: `specialized_project/ProjectDocs/`"는
     프로토타입 워크스페이스 실제 경로라 그대로 뒀습니다.
   - 저장소 루트는 이제 이 작업 이전 상태 그대로입니다. `Server/`는 처음부터 무변경.
2. **신규 에셋팩 5종** (합계 622MB, 세션 중 사용자가 임포트)
   - `Client/.gitignore`에 원본 경로와 `ThirdParty/` 목적지 양쪽 규칙 추가.
     `git check-ignore`로 10개 경로 전부 무시되는 것 확인.
   - `ThirdPartyPackRelocator`의 이동 목록에 5건 등록. `asset_store`는 벤더 폴더가
     아니라 `key_lock` 팩 하나를 감싼 껍데기라 껍데기를 빼고
     `Assets/asset_store/key_lock` → `Assets/ThirdParty/key_lock`으로 잡았고,
     빈 `Assets/asset_store`는 `LeftoverFolders`에 넣었습니다.
3. `PROJECT_OVERVIEW.md` 기술 표에 사용자가 추가한 패키지(Cinemachine, Newtonsoft,
   Burst/Mathematics, 개발 도구류) 반영. `CURRENT_STATE.md`에 에셋팩 현황 절 추가.

### 검증한 것 / 안 한 것

- **한 것:** 팩별 용량·파일수·내용 조사, 각 팩 GUID 40개 표본으로 `Assets/Game` 역참조
  검색(**5팩 전부 0건**), `git check-ignore` 10경로 확인, 이동 후 `git status`에
  622MB가 사라진 것 확인, 마크다운 링크 전수 재검사.
- **에셋 이동 실행 (UnityMCP 재연결 후 추가 수행).** 사용자가 `/mcp`로 재연결한 뒤
  실제로 옮겼습니다:
  1. `mcpforunity://instances` / `project/info`로 대상이
     `S15P21D204/Client`(Unity 6000.3.22f1)인지, 재생·컴파일 중이 아닌지 확인.
  2. `refresh_unity(force, compile)` → Console 에러·경고 **0건**.
  3. `Tools > Third Party > 1. Dry Run` → `성공 5 / 건너뜀 6 / 실패 0`.
  4. 본 실행. `Relocate()`의 `EditorUtility.DisplayDialog`가 Unity 메인 스레드를 막아
     MCP 호출이 멈추므로, `execute_code` + 리플렉션으로 같은 `Run(dryRun:false)`를
     직접 호출했습니다. **확인 다이얼로그를 우회한 것이며**, 이동 자체는 사용자가
     명시적으로 지시한 작업입니다.
  5. 검증: 5개 폴더 모두 `Assets/` 최상위에서 사라지고 `ThirdParty/` 아래에 용량
     그대로 존재, 최상위 고아 `.meta` 0건, 목적지 `.meta`에 GUID 정상 존재,
     Console 에러 0건(경고는 전부 기존 ARTnGAME SkyMaster 것),
     `git check-ignore` 5경로 무시 확인.

- **여전히 안 한 것:** 빌드, Play Mode, 테스트 실행, 서버 왕복. `CURRENT_STATE.md`의
  나머지 "검증되지 않은 것" 항목은 그대로 남아 있습니다.

### 남은 위험 / 다음 할 일

1. `key_lock`의 64MB/47MB 노멀맵 — `ThirdPartyUsed/`로 승격한다면 `.png`가 LFS를 안
   타므로 텍스처 축소나 LFS 규칙 추가가 먼저입니다.
2. `ProjectSettings/Packages/com.unity.testtools.codecoverage/Settings.json`이 무시되지
   않은 채 남아 있습니다. 커밋 여부 판단 필요.
3. `Client/Art/image (10)~(14).png` 5장이 `Assets/` 밖 `Client/Art/`에 무시 규칙 없이
   있습니다. Unity가 인식하지 않는 경로입니다 — 의도한 위치인지 확인 필요.
4. `Client/CLAUDE.md`는 저장소 루트에서 Claude를 실행하면 시작 시 자동 로드되지 않고,
   `Client/` 아래 파일을 건드릴 때 읽힙니다. 실사용상 문제는 거의 없지만 알고 계실 것.
5. `Assets/Game/Tests/Editor/RoomServiceTests.cs`에 미사용 이벤트 경고 2건
   (`FakeNetworkClient.Faulted`, `.StateChanged`) — 우리 코드의 유일한 경고입니다.

---

## 2026-09-07 — 프로토타입 워크스페이스 문서를 팀 저장소로 이관

### 요청

상위 폴더(`specialized_project/`)의 에이전트 지침과 `Client/Docs/Project/`를 이 저장소 안으로
옮기되, 현재 저장소 구조에 맞게 고칠 것.

### 배경

이 저장소에는 루트 `AGENTS.md`/`CLAUDE.md`가 없었고, Claude가 실제로 읽던 지침은 상위
폴더의 것이었습니다. 그 지침은 단독 프로토타입(`Assets/Scripts/`, `SampleScene.unity`,
물리 전투 샌드박스)을 기준으로 쓰여 있어 이 저장소와 경로·구조가 전부 달랐습니다.
상위 폴더 `HANDOFF.md` 자신도 "part 17부터는 `S15P21D204/Client`에서 작업했고
`CURRENT_STATE.md`의 경로를 믿으면 안 된다"고 경고하고 있었습니다.

### 작업 전 확인한 파일

- 상위: `CLAUDE.md`, `AGENTS.md`, `Client/Docs/Project/README.md`, `PROJECT_OVERVIEW.md`,
  `Dev/CURRENT_STATE.md`, `Dev/HANDOFF.md`, `Technical/ARCHITECTURE.md`,
  `Design/GAMEPLAY_SPEC.md`, `References/REFERENCE_INDEX.md`, 폴더별 용량
- 이 저장소: `README.md`, `PACKET_SPEC.md`, `.gitignore`, `.gitattributes`,
  `.gitlab-ci.yml`, `.gitlab/merge_request_templates/Default.md`, `Server/AGENTS.md`,
  `Client/Docs/` 목록, `Client/Docs/PROJECT_STRUCTURE.md`,
  `Client/ProjectSettings/ProjectVersion.txt`, `Client/Packages/manifest.json`,
  `Client/Assets/Game/` 디렉터리 트리, `Core/IDs/eSceneId.cs`,
  `Features/{Drawing,Match}/Runtime/` 목록, `Infrastructure/Network/` 하위,
  `Server/Server/` 트리, `git branch -a`

### 한 일

1. `AGENTS.md`(루트) 신규 작성 — 모노레포 구조, 문서 소유권 표, 프리플라이트,
   저장소 경계, 브랜치 규칙, 검증 체크리스트.
2. `CLAUDE.md`(루트) 신규 작성 — `AGENTS.md`로 보내는 얇은 진입점.
3. `Client/Docs/Project/` 신설:
   - `PROJECT_OVERVIEW.md` — 재작성 (실제 패키지 버전·씬·기능 폴더 기준)
   - `Design/` — `GAMEPLAY_SPEC.md`, `[완전판] SSketch — 게임 기획서.md`,
     `BLACKCAT_MODELING.md` 이관 (깨진 링크 수정)
   - `Technical/ASSET_분류기준문서.md` — 이관 (원본명 `2 ASSET_분류기준문서.md`)
   - `Templates/` — 3종 이관
   - `Dev/CURRENT_STATE.md`, `HANDOFF.md`, `DEV_LOG.md` — 이 저장소 기준으로 신규 작성
   - `Archive/Prototype/` — 프로토타입 시절 문서 8종 보존, 전부 상단에 경고 배너
4. `Client/Docs/PROJECT_STRUCTURE.md` — 낡은 "UnityChan Mafia" / `Assets/_Project` 서술을
   실제 `Assets/Game/` 구조로 교체.

### 의도적으로 가져오지 않은 것

- `.docx` 원본 2종(13.7MB), Design/References 이미지(4.9MB), `SourceModels/`(79MB).
  → 사용자 결정. 원본은 `specialized_project/ProjectDocs/`에 그대로 있습니다.
  `.gitattributes`의 LFS 대상은 `tga/fbx/psd/ai`뿐이라 `.docx`는 LFS를 안 타고
  그대로 커밋됐을 것이라는 점도 근거.
- `Client/Docs/Project/Pool.md` — `Client/Docs/Pool.md`에 이미 있고 내용이 다릅니다
  (Client 쪽이 최신). 중복을 만들지 않기 위해 생략.
- 프로토타입 `Technical/*.md` 3종은 승격하지 않고 `Archive/`로만 보존.
  현재 클라이언트 구조는 `Client/Docs/LIRI_ARCHITECTURE.md`가 설명합니다.

### 검증한 것 / 안 한 것

같은 날 재검증 패스를 한 번 더 돌렸습니다.

**한 것**

- 아카이브 8개 파일의 줄 수를 원본과 대조 — 전부 `원본 + 배너 8줄`, 잘림 없음.
- 원문 이관 5개 파일 `cmp` 바이트 동일 확인. `GAMEPLAY_SPEC` / `BLACKCAT_MODELING`만
  의도한 링크 수정 때문에 다름.
- 새 문서 11개의 마크다운 상대 링크 전수 검사 — 깨진 링크 0건.
- 씬 ↔ 진입점 매핑을 `.unity`의 스크립트 GUID ↔ `*.cs.meta` 대조로 검증 (7/7 일치).
- `EditorBuildSettings.asset` 등록 씬 6개 확인, `SceneCatalog.cs` 전문 확인.
- `Fusion/` 6개 파일 전문 확인, `Assets/Game` 전체 Fusion 참조 grep.
- `.gitignore`의 서드파티 정책과 `git ls-files` 실제 추적 결과 대조.
- `PrefabFactory` / `PoolScope` / `PrefabCatalog` / `ThirdPartyPackRelocator` 실재 확인.
- 폴더 목록(Features 12, Infrastructure 11, Core 5, UI/Runtime 5) 실제와 대조.

**재검증에서 고친 오류 6건** — 아래 "발견한 오류" 절 참고.

**안 한 것:** Unity Editor를 열지 않았고, 빌드·Play Mode·테스트 실행·서버 기동을 하지
않았습니다. `CURRENT_STATE.md`의 내용은 전부 **정적 소스 트리 관찰**이며 런타임 검증이
아닙니다.

### 재검증에서 발견하고 고친 오류

| # | 잘못 쓴 내용 | 실제 | 고친 곳 |
|---|---|---|---|
| 1 | "서드파티 팩은 커밋하지 않는다"만 서술 | `ThirdPartyUsed/`에 **골라서 커밋하는** 절차가 별도로 있고 683개가 추적 중. `UnityChan`/`Photon`/`ImportedAssets`는 의도적 커밋 예외 | `AGENTS.md`, `PROJECT_STRUCTURE.md`, `CURRENT_STATE.md` |
| 2 | Fusion 클래스 5개 | 6개 (`ReconnectFlow` 누락). `ls \| head`로 잘린 목록을 그대로 씀 | `PROJECT_OVERVIEW.md`, `CURRENT_STATE.md` |
| 3 | Fusion을 "빈 스텁"이라고만 서술 | `SceneLoading/FusionSceneLoader`는 스텁이 아니라 `UnitySceneLoader`로 위임하는 실코드 | 위와 동일 |
| 4 | "2026-08-24에 `6000.5.4f1`에서 다운그레이드" | 프로토타입 문서에서 옮겨온 주장. **이 저장소 이력으로는 확인되지 않음** | `PROJECT_OVERVIEW.md` |
| 5 | Start 씬 진입점을 `MainMenuEntryPoint / MainMenuController`로 병기 | GUID 대조 결과 씬이 참조하는 것은 `MainMenuEntryPoint` 하나 | `PROJECT_OVERVIEW.md`, `CURRENT_STATE.md` |
| 6 | 빌드 등록 씬·테스트 개수를 "미확인"으로 남김 | 확인 가능했음. 씬 6개 등록(`NetworkTest` 제외), 테스트 파일 23개 | `PROJECT_OVERVIEW.md`, `CURRENT_STATE.md` |

원인은 대체로 같습니다 — **프로토타입 문서의 서술을 이 저장소에서 확인하지 않고 옮겼거나,
`head`로 잘린 명령 출력을 전체 목록으로 착각**했습니다.

### 위험 요소

- `Client/Docs/PROJECT_STRUCTURE.md`는 다른 팀원이 쓴 문서입니다. 이번에 크게 고쳤으므로
  MR에서 해당 팀원의 확인을 받는 편이 좋습니다.
- 새 `AGENTS.md`의 규칙(브랜치, LFS, `AssetDatabase.MoveAsset`)은 관찰과 기존 문서에서
  끌어낸 것이지 팀이 합의한 문서가 아닙니다. 팀 규칙과 다르면 `AGENTS.md`를 고치십시오.
- `Fusion/` 스텁과 `MyWorldEntryPoint`처럼 용도가 불분명한 코드가 남아 있습니다.

### 다음 할 일

1. 팀에서 `AGENTS.md` 내용을 검토하고 사실과 다른 규칙을 고칠 것.
2. Unity를 열어 `CURRENT_STATE.md`의 "검증되지 않은 것" 절을 실제 실행 결과로 채울 것.
3. 미사용으로 판명되면 `Infrastructure/Network/Fusion/` 스텁과 `MyWorldEntryPoint`를
   정리할 것.

## 2026-09-17 — 재매치 시 아침 평가 UI 중복 등록 수정

- 원인: `UIManager`와 `UIRoot`는 `GameInstance` 아래에서 씬보다 오래 사는데,
  `MorningReviewStage.Dispose()`가 `UI_MorningReview`의 이벤트만 해제하고 UI 등록과
  GameObject를 남겼다. 다음 매치가 같은 타입을 등록하면 중복 등록 예외가 발생했다.
- 수정: `Dispose()`가 카드를 `UIManager.Unregister()`한 뒤 파괴한다.
- 방어: `EnsureCard()`는 등록 성공 후에만 `_card`를 확정하며, 등록 도중 실패하면 부분
  등록을 되돌리고 생성한 GameObject를 파괴한다. 따라서 실패 뒤 초기화되지 않은 카드의
  `_titleLabel`을 접근하던 후속 `NullReferenceException`도 차단한다.
- 검증: `dotnet build Client/Assembly-CSharp.csproj --no-restore` 오류 0. 기존 전투 코드의
  CS0162 경고 2건은 유지. Unity Play Mode에서 실제 게임 완료→메인→방 재생성 경로는
  아직 미검증이다.
# 2026-09-15 — 그림 오브젝트 광장→집→평가 이동

- `CanvasPainter.FinishPainting`의 온라인 복제를 제거했다. 낮에 보던 CanvasFrame/Canvas와
  그 PaintingSurface·NetworkCanvasBinding을 그대로 새 `Painting` 루트에 옮긴다.
- 광장 `PF_PaintingStation`은 받침대로 남고, 다음 낮에 새 Canvas/Frame과 같은 owner의
  NetworkCanvasBinding을 다시 만든다.
- 이동한 Painting에는 온라인 밤 보강/사보타주가 연결되며, 밤→아침 경계에서 진행 중인
  stroke와 touch-up을 닫는다.
- `ReviewPillar`는 동일 Painting에 평가 표시 override를 건다. 늦은 2409가 집/손으로 다시
  끌어가지 못하고, 콜라이더 및 운반 자세도 평가 동안 비활성이다.
- 2900 경로의 Dawn→EvaluationResult에서 평가 정리/정산이 빠져 있던 경계도 연결했다.
- EditMode 회귀 테스트 2개를 `ReviewPillarTests`에 추가했다. 열려 있던 Unity Editor에서
  런타임·Editor 테스트 어셈블리 재컴파일과 domain reload 성공을 확인했다. 별도 batch Test
  Runner, Unity Play Mode, 실제 멀티플레이는 미검증이다.

## 2026-09-18 — WaitingRoom 채팅창 아트 교체

- `UI_RoomChat`을 우하단 460×410 목재 외곽/종이 안쪽 프레임 구조로 변경했다.
- 입력창은 `Resources/Art/UI/Export/DayTheme/room_row_paper_blank.png`의 투명 여백을
  제외한 스프라이트를 9-slice로 사용하고, 전송 버튼과 텍스트를 갈색 계열로 맞췄다.
- 프리팹 로컬 참조에 누락·중복 ID가 없고 `git diff --check`를 통과했다.
  `dotnet build Assembly-CSharp.csproj`는 이번 변경과 무관하게 생성된 csproj가
  `EndingCelebration`, `PhaseTransitionCutscene` 소스를 포함하지 않아 실패했다.
  Unity Play Mode 및 실제 해상도별 육안 검증은 아직 하지 않았다.
- 2026-09-21: 일반 인게임 `UI_DayStatus`의 오늘의 주제 카드를 화면 우측 상단 기준으로 배치했다. 340px 카드에 우측 26px, 상단 16px 여백을 유지한다.

## 2026-09-21 — 엔딩 이동 버튼 이미지 적용

- 전달받은 `Exit_waitingRoom.png`, `Exit_Main.png`를 엔딩 전용 경로
  `Assets/Game/UI/Ending/Textures/`에 영문 역할명으로 배치했다.
- `EndingEntryPoint`의 기존 대기방/메인화면 클릭 동작과 Enter 대기방 복귀는 유지하고,
  버튼 표시만 제공 이미지로 교체했다. 버튼은 1920×1080 기준 우측 48px·하단 24px,
  세로 8px 간격으로 배치되며 다른 UI와 같은 기하 평균 배율을 사용한다. 후속 피드백으로
  두 버튼의 표시 크기를 최초 적용 크기의 75%로 줄였다.
- 원본 PNG의 큰 투명 여백은 파일을 변경하지 않고 UV로 제외해 참고 이미지에서 보이는
  크기와 클릭 영역을 맞췄다. `EndingScene`에 텍스처를 직접 연결했고 엔딩 빌더도 재생성 시
  같은 참조를 복원한다.
- 검증: Unity Bee 응답 파일로 Runtime/Editor Roslyn 컴파일 각각 성공(기존 경고만 유지),
  원본/프로젝트 PNG SHA-256 동일, GUID 중복 없음, `git diff --check` 통과.
  Play Mode 육안 확인과 실제 버튼 클릭·씬 전환은 미실행이다.
## 2026-09-21 — 밤 페이즈 UI 배경 밝기

- `UI_DayStatus`와 `UI_TimeTransition`처럼 코드로 직접 생성되는 UI의 밤 관련 배경 이미지에 0.65 RGB 틴트를 적용했다.
- 프리팹 기반 UI는 사용자 요청에 따라 수정하지 않고 위치만 식별했다.
- 정적 C# 빌드 성공(오류 0, 기존 경고 6). Unity Play Mode 시각 확인은 아직 수행하지 않았다.
## 2026-09-22 — 평가 결과 화면 조작

- 확인: `EvaluationResultPanel`, `EvaluationCutscene`, `MorningReviewStage`, `ReviewGallery`, `ReviewStand`, 결과 프리팹의 기존 사용자 편집. 닫기 버튼은 프리팹에 있었지만 스크립트 참조가 비어 있었고, 결과 페이즈 동안 평가대 상호작용이 꺼져 있었다.
- 변경: 마지막 그림으로 넘기는 순간 닫기 버튼/ESC 활성화, A/D/ESC 키 안내, 닫은 뒤 평가대 E로 해당 그림부터 재열기. 사용자의 기존 프리팹 위치·이미지 변경은 유지했다.
- 검증: `dotnet build Assembly-CSharp.csproj --no-restore -v:q` 성공(기존 경고 6개). Unity Play Mode에서 버튼 클릭·키 입력·재진입의 실제 화면 동작은 아직 확인하지 못했다.
- 후속 수정: 결과 패널에 생성하던 A/D/ESC 텍스트를 제거했다. `InGameEntryPoint`가 컷신 상태에 따라 기존 `UI_InteractionPrompt`의 A/D 및 ESC 항목을 갱신한다. Runtime/Editor C# 빌드 성공(기존 경고만), Unity Test Runner와 Play Mode는 미실행이다.

## 2026-09-22 — 평가하기 점수 표기

- `UI_MorningReview`의 초기·복원·슬라이더 점수 문구와 프리팹 초기 텍스트를 `N점`으로 통일하고 기존 EditMode 기대값을 갱신했다.
- 정적 검색과 `git diff --check`로 확인했다. Unity Play Mode와 EditMode 테스트 실행은 미검증이다.

## 2026-09-22 — 밤 주제 제목 위치

- `UI_DayStatus`의 밤 `오늘의 주제` 제목 좌표를 `(56.3, -74.1)`로 조정했다. 낮 좌표는 유지했다.
- 코드 확인과 `git diff --check`로 검증했다. Unity 화면 확인은 미실행이다.

## 이전 계획 — 입력 송신 경계 계측 (완료)

최근 4인 F10 측정(run-1209073722)의 84개 생성 후 미송신 Held 중 Jump 최초 송신 요청 ±250ms 사례는 2개(Entity 4)였다. 초당 60틱 호스트와 30Hz 배치는 33.33ms마다 전송하며 기본 리드 2틱도 33.33ms다. 이 계획은 아래 `run-1209085507` 재측정으로 완료했다. 생성 시 주기 예정, 실제 제출, 소켓 호출·완료, ACK 선제 제거를 측정했으며, 별도 Unity Editor 빌드는 라이선스 오류(198)로 막혀 기존 빌드와 매칭한 런타임에 계측 코드를 반영해 실행했다.
## 입력 송신 타이밍 — 재측정 완료

`run-1209085507`은 4인 InGameScene에서 실제 F10으로 206.7906초 측정했다. 91 Held unseen 중 81개는 생성됐고 10개는 미생성이다. 생성된 81개는 모두 마감 1~30ms 전에 생성됐고, 78개의 주기 예정은 마감 전/동시였다. 그럼에도 81개 모두 sendQueued 전에 ACK에서 제거됐다. 입력률은 99.05%, trace 드롭 0. 이번 결과는 게스트 Update가 주기 타이머를 처리하기 전 ACK가 이력을 제거하는 실행 순서와 부합한다. 개별 게스트 프레임 시간을 틱 단위로 보려면 Guest Update frame 이벤트도 같은 trace에 추가해야 한다.
## ACK 선제 제거 실험 결과

호스트 ACK의 `LastResolvedInputTick`은 해당 tick의 `ResolveTick`과 snapshot 이후 기록된 확정값이다. ACK 이후 unsent history를 첫 배치 제출까지 보존하는 실험에서 unseen Held는 91→11로 줄었지만, 77틱이 모두 `RejectedStale`였다. 총 Held fallback과 실제 입력률은 거의 같아 변경은 되돌렸다. 다음 조사에서는 송신 타이머 예정 시각 전후 게스트 Update와 host ACK 수신 순서를 프레임 단위로 계측한다. 결과 파일은 `Client/Build/fallback-arrival/run-1209091946/`에 있다.
## 2026-12-09 — 입력 지표 분모와 틱 종료

- F10 벤치마크 구간을 호스트 틱 12,407개(시작 포함, 종료 경계 제외)로 고정했다. 요약 로그는 start/endHostTick, hostTicks, guestCount를 기록한다.
- 창 모드 4인 실행(run-1209110410)에서 12,407틱 × 게스트 3명 = 37,221 슬롯을 확인했다. 실제 입력 36,838(98.97%), Held 370(0.99%), Neutral 13(0.03%). 종료 뒤 5초 수신 유예와 로그 분석까지 완료했다.
- 컴파일 재검증은 Client/Library 참조 아티팩트가 현재 없어 실행하지 못했다. 실행은 직전 생성된 개발용 DLL로 수행됐고, 런타임 로그에서 tick-count 경계 및 summary 메타데이터를 확인했다.
## 2026-12-09 — 송신 예약 프레임 경계 보정

- `PlayerInputStream.Publish`에서 다음 송신 예약까지의 시간이 직전 Publish 프레임 간격의 절반 이하로 예상되면 현재 프레임에서 배치를 제출한다. InputSendHz와 ACK 이력 삭제 정책은 바꾸지 않았다.
- 기존 trace에서 최초 송신 전 ACK 제거 93건 중 82건은 생성 시 송신 예정까지 9ms 이내였다.
- 새 4인 F10 실행(run-1209112512)은 `[60, 12,467)` 호스트 12,407틱, 37,221 입력 슬롯. 실제 입력 36,862(99.04%), Held 354, Neutral 5, Held 미관측 57, 최초 송신 전 ACK 제거 trace 55건이다. 직전 동일 조건 표본은 실제 입력 98.97%, Held 미관측 99였다.
- 정기 배치 평균 간격은 전후 약 33.6ms로 유지됐다. 미관측 감소 42틱 중 Held 전체 감소는 16틱이므로, 일부는 늦은 관측으로 이동했다. 반복 실행으로 변동 범위를 확인할 필요가 있다.
- 수정한 매칭 Development Player 어셈블리는 Unity Roslyn 컴파일 성공(기존 경고 2건) 후 실행했다. 창 모드 4인 F10 및 틱 범위·분모 검산을 완료했다.
## 2026-12-09 — RejectedStale 원인 분리

- `HostInputBuffer`의 기존 aggregate `Stale`에 `StaleAfterFallback`, `StaleDuplicate`, `StaleUnclassified`를 추가했다. 최근 4,096 resolved tick의 fallback 종류와 첫 지각 도착 여부를 추적한다. 오래된 분류 이력은 unknown으로 남긴다.
- 창 모드 4인 실행(run-1209114704)에서 새 로그 필드 기록을 확인했다. F10 `[68,12,475)` 12,407틱, 3게스트, 37,221 입력 슬롯. 204개의 게스트별 완결 요약 창 합산은 stale 11,461 = after-fallback 175 + duplicate 11,286 + unclassified 0이다.
- `HostInputBufferTests`에 실제 입력 중복, fallback 후 첫 늦은 입력과 그 재전송, 추적 창을 벗어난 stale 사례를 추가했다. 개발용 Runtime 어셈블리는 기존 Unity 경고 2건으로 컴파일 성공했고 인게임 요약 로그까지 확인했다. EditMode NUnit 실행은 하지 않았다.
- Fallback tick을 호스트·게스트 TSV에서 world/authority/entity/inputTick으로 교차 대조했다. Held 미관측 85 중 78개는 client `created` 이후 `removedBeforeSend`에 해당했고, 7개는 created 로그가 없었다. Neutral 미관측 3개도 모두 created 로그가 없었다. 상세 결과 `run-1209114704/fallback-path-result.json`.- 호스트·게스트 input-path trace 4개는 모두 `closed=0`, dropped 0으로 닫혔다. 