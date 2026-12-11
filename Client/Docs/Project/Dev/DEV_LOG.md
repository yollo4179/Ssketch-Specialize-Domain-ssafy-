# Development Log

- 2026-12-09 — 입력 틱의 생성·UDP 송신·호스트 수신·디코딩·삽입·fallback을 대조하는 선택형 TSV 계측을 추가했다.
- 2026-12-09 — 개발 클라이언트에 F10 이동·점프 재생을 추가하고 호스트에서 게스트의 Held·Neutral별 지각 수신과 미관측 입력을 집계했다.

- 2026-09-23 — 우클릭 견착과 게스트 대각선 이동에서 보이던 카메라 떨림 경로를 보정.
  게스트 카메라가 물리 root 대신 `VisualRoot`와 같은 reconcile 표시 오프셋을 따라가게
  했고, 3인칭/견착 SphereCast에서는 자기 캐릭터와 장착 무기 콜라이더를 제외했다.
  Runtime C# 빌드 오류 0(기존 경고 5), 2인 Play Mode 육안 검증은 미실행.

- 2026-09-23 — 로켓런처 버그 넷 수정과 수평 넉백 추가. 호스트 판정 레이가 자기가 방금
  띄운 탄을 맞아 발밑에서 터지던 것(자기 부양 + 상대 무반응), 복제본 설정 전 이중 적용,
  비행 중 기절이 매 스냅샷 깜빡이던 것, 그림 드롭 시점이 호스트만 늦던 것을 고쳤다.
  직격이 수직으로만 밀던 문제는 `BlastProfile.ImpactPushRatio`로 탄 진행 방향의 수평
  성분을 더해 해결했다. 런타임·Editor·테스트 627개 컴파일 오류 0, 4인 Play Mode 확인.

- 2026-09-23 — 기절 시 그림을 놓는 규칙이 실행되지 않던 문제 수정.
  `PlayerInteractor.CheckCarryDisruption()` 호출이 `PlayerActionGate.CanInteract` 게이트
  아래에 있었는데 그 게이트가 기절을 막고 있어, 정확히 기절 중에만 드롭 코드가 돌지
  않았다. 호출을 게이트 위로 옮겼다. 아침 평가 UI 중 운반 감속이 갱신되지 않던 것도
  함께 해결된다.

- 2026-09-23 — 데스매치 Terrain의 열린 가장자리를 전용 절벽 옆면 메시로 보완. 프리팹과 빌더에 반영, 경계 오차 0/외향 법선/충돌체 없음 및 Unity 컴파일 확인.

- 2026-09-22 — 2인 테스트에서 엔딩 그림 불일치 수정. `EndingCelebration`이 `ChampionArtwork`를 읽던 것을 전체 매치 최고작 `BestPainting`으로 변경하고 최고작 라운드를 보존·표시.

- 2026-09-22 — 엔딩 대표작 점수 기준을 사람 평가 평균 5점 만점으로 통일. AI 점수 합산을 제거하고, 대표작 후보 저장 시 서버 평균의 소수값을 보존하며 엔딩 캡션을 `/ 5`로 수정. 합산 점수/패킷 변경은 적용하지 않음.

- 2026-09-22 — 데스매치 진입 시 마지막 라운드의 오늘의 주제·목표·DAY/시간 HUD가 남던 문제 수정. `PhaseController.IsDeathmatchRunning`을 `UI_DayStatus` 표시 조건에 추가.

- 2026-09-22 — 결투장에서 맨손 넉백이 시간에 따라 세지고, 기절시킨 순간 위로 띄우도록
  `DuelCombatEscalation`을 추가. 밀침 1.2 m/s 가 걷기 4 m/s 에 상쇄돼 장외가 성립하지
  않던 문제를, 피격 경직 없이 수치 가열과 띄우기로 풀었다. 결투장 밖에서는 꺼져 있어
  밤 페이즈는 그대로다. EditMode 테스트 7건 추가.

- 2026-09-22 — Humanoid 플레이어 5종에 `NicknamePlaceholder`를 추가하고,
  `PlayerNameplate`가 해당 마커를 따르도록 변경했다. 스킨 전환 시 마커 참조를 갱신하며,
  마커가 없는 프리팹은 기존 머리 뼈 기준을 사용한다. Runtime C# 빌드 통과,
  Unity Play Mode 시각 검증은 미실행.

- 2026-09-22 — 대기방 로컬 스킨 교체가 외형만 바꾸고 최초 캐릭터의
  `CharacterController` 설정을 유지하던 문제를 수정했다. 새 프리팹의 충돌체 설정을 기존
  컴포넌트에 적용한다. Runtime C# 빌드 통과, Unity Play Mode 미검증.

- 2026-09-22 — Humanoid 5종의 손 장착 아이템 상하 반전을 리그별 소켓 회전값으로
  보정했다. Legacy 리그 회전은 유지했다. Runtime/Editor C# 빌드 통과, Play Mode 미검증.

- 2026-09-22 — 그림 소유 관계와 무관하게 모든 그림 운반자의 걷기·달리기 속도를 70%로
  제한했다. 서버 확정 Holder를 호스트 권위 `CharacterMotor`와 로컬 게스트 예측에 연결하고,
  snapshot에 Carrying flag와 7000 basis point를 실어 호스트·게스트가 같은 속도를 계산한다.
  actor 재생성 시 현재 Holder 상태 복원, 드롭 시 100% 복구, 자기/남의 그림 원장 테스트를
  추가했다. Runtime·Editor 테스트 어셈블리 컴파일 통과; 멀티플레이 육안 검증은 미실행.

- 2026-09-22 — 평가 결과 패널을 `WindowRoot`, 페이즈 전환 Overlay와 시간 표시를
  `PopupRoot`로 편입했다. `PopupRoot`와 `ModalRoot` 사이에 `EscapeMenuRoot`를 추가하고
  `UI_InGameMenu`와 `UI_Settings`만 배치했다. 기존 ESC 배경 및 다른 레이어 동작은 유지했다.
  구형/열린 씬의 누락 Root 자동 복구와 InGameSandbox 직렬화 Root를 보완해 StartScene,
  웨이팅룸, 인게임 모두 같은 계층을 사용한다. Runtime·Editor 테스트 어셈블리 컴파일 통과,
  Root 순서·메뉴 부모·자동 복구 Editor 테스트 추가, Play Mode 시각 검증은 미실행.


- 2026-09-22 — Legacy 플레이어 애니메이션 쇼케이스를 유지하고, Humanoid 프리팹
  5종에 공용 `PlayerAnimations` 클립 11개를 재생하는 별도 씬 생성 도구와 Runtime
  컨트롤을 추가했다. 스킨 한 종/전체 비교, 클립 선택, 자동 순회를 제공한다.
  Runtime 495개 소스와 신규 Editor 빌더 C# 컴파일 통과; Unity Play Mode 미검증.
- 2026-09-22 — 변환된 `GunplayAttack`을 Humanoid 쇼케이스 생성기와 기존 저장 씬의
  클립 배열에 추가했다. 버튼·자동 순회에서 권총 공격을 재생한다.

- 2026-09-22 — 현재 플레이어 스킨 5종과 기본·방망이·권총 Animator를 한 화면에서
  비교하는 `PlayerAnimationShowcaseBuilder`/`PlayerAnimationShowcase` 도구 추가.
  외형만 복제한 독립 씬을 메뉴에서 생성하고 Play Mode에서 상체 동작, 무기 공격,
  피격·기절 및 자동 순회를 선택하도록 했다. Runtime 494개 소스와 신규 Editor 파일
  C# 컴파일 통과; Unity Play Mode 육안 확인은 미실시.

- 2026-09-21 — `UI_WeaponCooldown`을 밤 페이즈 전용으로 제한하고, 밤에 무기가 없으면
  보드 배경만 남긴 채 아이콘·이름·쿨다운 바·타이머·숫자를 모두 숨기도록 변경. 무기 재획득
  및 교체 시 현재 무기 시각 요소를 복원하며, 빈 장착 상태·아이콘 교체·낮/아침 전체 숨김
  Editor 테스트를 추가했다.

- 2026-09-21 — 인게임에서 호스트가 자진 퇴장하거나 연결이 끊긴 경우에만 남은 게스트에게
  작은 나무 프레임 경고 모달을 표시하고, 확인 후 방/연결을 정리해 Start 씬으로 복귀하도록
  구현. 서버의 선행 `GameLoopEnd(HostLeft)`를 Ending 결과 처리에서 제외해 팝업보다 결과
  씬 전환이 먼저 실행되지 않게 했으며, 확인 후 LoadingScene 없이 Start로 직접 복귀한다.
  HostLeft 서버 중단은 Playing에만 제한해 웨이팅룸 호스트 승계를 보존했다. 직접 복귀 직후
  `Transport is already active`로 게스트 재접속이 실패하던 transport 잔존 문제도 정리했다.

- 2026-09-21 — 설정 창 버그 4건 수정(`fix/settings-resolution-native-cap`, 커밋 4개, 미푸시).
  ① 해상도 목록 상한을 `Screen.currentResolution`(빌드에서는 실행 중 해상도)에서
  **모니터 네이티브**(`DisplayResolutions.NativeSize`)로 바꿈 — 빌드에서 1280×720으로 한 번
  내리면 목록이 한 칸으로 줄어 되돌릴 수 없던 문제. ② 바꾼 키 저장이 통째로 버려지던
  필터 제거(`"overridePath"`를 찾았는데 실제 키는 `"path"`), 정규화를 `SettingsService`로
  일원화. ③ 화면 모드에서 **전체화면 제거**(Windows 디스플레이 모드를 바꿔 바탕화면 배치가
  망가지고 복구되지 않음), 저장값 0은 1로 이관. ④ **수직동기화를 품질 레벨 뒤에 적용**
  (`vSyncCount`는 품질 레벨마다 저장되는 값이라 덮어써졌음) + `LogTag.Settings` 적용 로그.
  검증: `develop`(63d04c80) 병합 후 EditMode 전체 747개 실행 — 실패 9건은 병합 전(745개 중
  9건)과 같은 기존 실패이고 설정 관련 신규 실패 0. 실제 Windows 빌드를 만들어 5개 판으로
  실행하며 Win32로 창 크기를 재고 적용 로그와 대조했다(1280×720 실행 직후 테두리 없는 창이
  2880×1800으로 뜸, 품질 `높음`과 함께 켠 vsync가 1로 유지, `windowMode=0` 예전 파일이
  테두리 없는 창으로 이관). 온라인 매치·다중 모니터·바탕화면<네이티브 환경은 미검증.

- 2026-09-21 — 설정 조작 탭에 `소통 > 채팅`을 추가하고 T 고정 입력을 `Chat` InputAction으로
  이전. 재바인딩 값이 대기방 채팅 실행과 우측 키 안내에 함께 반영되며 기본·보조 키 저장을
  지원한다. InputAction 구조/ID 검사, Runtime 473개 소스와 변경 Editor 테스트 소스 컴파일,
  diff 검사를 통과했고 Unity Test Runner·Play Mode는 미실행.

- 2026-09-21 — 인게임의 F9 잠금장치 디버그 오버레이를 기능 플래그로 비활성화했다. 표시 문구와 입력 처리는 멈추지만 구현은 재활성화할 수 있도록 보존했다.

- 2026-09-21 — 아침 평가 시작 시 중앙 상단에 표시되던 전시장 안내 토스트를 제거했다. 평가 전시장과 공용 경보 토스트는 유지한다.

- 2026-09-21 — 그림 편집 시작·종료를 F에서 E로 통일하고 편집 중 ESC 종료 추가. 그림 입력
  소비로 종료 E가 주변 상호작용까지 연속 실행되는 것을 방지하고, 이젤·밤 보강 문구와
  상호작용 HUD 및 테스트 기대값을 E/ESC에 맞춤.

- 2026-09-21 — 그림 면의 원형 붓 커서를 기존 `brush_icon.png`를 재사용한 좌우 반전 붓으로
  교체. 붓 끝 핫스폿 보정, 그림 면에서만 OS 커서 숨김을 적용하고, 지우개도 기존
  `eraser_icon.png`의 상하 반전 이미지와 끝 핫스폿으로 교체. 두 커서 모두 96px.

- 2026-09-21 — 인게임 그림 편집 중 `PaintingSurface.Texture`를 조명 비적용 `RawImage`로
  월드 캔버스 화면 위치에 겹쳐 표시. 기존 입력·네트워크·저장 경로 유지. 런타임 473개 소스
  컴파일 및 diff 검사 통과, Unity Play Mode 시각 확인은 미실행.
- 2026-09-21 — 낙사 연출: 결투 장외 후 1.6초 낙하 → 원형 암전 → 관중석 이동, 메인 맵은 복귀 영역에서 50m 더 떨어진 뒤 암전 상태로 중앙 복귀. UISystem/UIManager 경로의 절차적 원형 메시를 사용하며 복귀 후 0.2초 유지/0.4초 밝아짐. 호스트 복귀를 Teleport로 표시하여 게스트 보간을 방지. 기존 결투 순위와 일반 맵 복귀 페널티는 유지.

- 2026-09-20 — 아이템 번호 체계 재편. `ePrefabId` 무기 번호를 등급·사용 여부 구간으로 모음
  (660 맨손 / 661~670 C / 671~680 B / 681~690 A / 691~700 미사용). 카탈로그도 구현된 6종을
  1~6으로 앞세우고 함정 3종을 맨 뒤(22~24)로 보냄. 서버 지급 범위를 11 → **6**으로 좁혀
  구현된 것만 균등 지급하도록 하고, 클라이언트 치환을 `(n+2)%10+1`에서
  `ImplementedItemCount` 기반으로 교체. 코드는 전부 enum 이름 참조라 수정 불필요했고,
  번호가 직렬화된 곳은 `WeaponCatalog.asset`·`CharacterModeCatalog.asset` 둘뿐.
  **Unity 컴파일·Play Mode 미실행. 서버 재빌드 필요.**

- 2026-09-18 — 렌더 지연으로 목표 입력 tick이 건너뛸 때 최대 3개 중간 tick을 직전 held
  입력으로 생성하고, Jump/Fire는 현재 목표 tick에만 한 번 기록하도록 수정. 게스트 예측도
  생성 명령 전체를 순서대로 실행하되 이미 확정된 tick은 재실행하지 않는다. 회귀 테스트
  5개 추가, Runtime/Editor 소스 컴파일 오류 0. 수정 빌드의 4클라이언트 로그에서 guest2
  일반 보정 빈도 약 58% 감소를 확인했다. 잔여 fallback 및 상대 화면 끊김 분석은
  `RUBBER_BANDING_POST_BACKFILL_LOG_ANALYSIS_2026-09-18.md` 참고. 열린 Unity 인스턴스 때문에
  배치 Test Runner는 실행하지 못했다.
- 2026-09-18: 실제 평가 프리팹을 격리된 UIRoot/UIManager로 렌더하는 `Open Review UI Preview` 에디터 창 추가. 상태 3종·해상도 5종 지원, 인게임 로직 변경 없음. Runtime/Editor 빌드 오류 0, 메뉴 직접 실행 미검증.
- 2026-09-18: 평가 UI 전용 임시 씬 Play Mode 메뉴 추가. 현재 씬 저장/복원, 실제 UIRoot·UIManager·EventSystem 기반 슬라이더·한줄평·등록·ESC 입력 체험을 제공하며 런타임 로직과 씬 에셋은 변경하지 않음. Runtime/Editor 빌드 오류 0, Unity 직접 실행 미검증.
- 2026-09-18: 평가 UI 미리보기의 ScoreMin 텍스트 높이 검증 예외로 빈 창이 뜨던 문제 수정. 창은 검증 경고와 무관하게 캡처하고 전체 검증 메뉴는 기존 엄격 검사를 유지.

- 2026-09-18: 평가 UI를 제공된 evaluate 전용 아트 5종 기반의 세로형 보고서로 교체. 그림은 배경 알파 구멍 뒤에 배치하고 기존 완료 버튼·0~5점·60자 입력 동작 유지. Runtime/Editor 빌드 오류 0, Unity 시각 검증 미실행.

- 2026-09-18: 메인 화면의 빈 나무 판자를 로딩 진행률 표시에 재사용. `로딩 중... N%`를 SetProgress와 동기화하고 밤 배경에는 기존 NightPaperTint 적용. Unity Play Mode 확인 미실행.

- 2026-09-18: `Tools/Game UI/Preview Loading Progress (5 Seconds)` 추가. LoadingScene Play Mode에서 실제 씬 전환 없이 5초간 0→100% 재생 후 최종 상태 유지. 메뉴 수동 검증 미실행.

- 2026-09-18: 로딩 이젤·paint·붓 그룹을 1.3배 확대하고 메인 배경 위에 밝은 회색 30% 반투명 베일 추가. Unity Play Mode 확인 미실행.

- 2026-09-18: 로딩 진입마다 메인 화면 낮/밤 배경을 50% 확률로 선택하도록 변경. 저장된 MainPageSkin 선택에는 영향 없음. Unity Play Mode 확인 미실행.

- 2026-09-18: LoadingScene 배경을 MainPageSkin 선택 상태와 같은 낮/밤 메인 화면 배경으로 연결. 동일 Sprite 에셋과 EnvelopeParent 화면 채우기 사용. Unity Play Mode 시각 확인 미실행.

- 2026-09-18: 로딩 화면의 청회색 전체 배경과 카메라 파란 클리어 제거. loading-paint를 이젤 도화지 안에 비율 유지 배치하고 마스크·붓 이동 범위 동기화. Unity Play Mode 시각 확인 미실행.

- 2026-09-18: LoadingScene의 태양·보조광·환경광·안개 및 UI 바깥 배경을 인게임 낮 조명 팔레트에 맞춤. Runtime 빌드 수행, Unity Play Mode 시각 확인 미실행.

- 2026-09-18: LoadingScene을 중앙 이젤 배경과 좌→우 페인트 공개 방식으로 교체. 진행 경계를 따라 위아래로 움직이는 붓 추가. Runtime·Editor 빌드 오류 0, Unity Play Mode 시각 확인 미실행.

- 2026-09-18: 평가 UI ESC 종료 후 카메라가 같은 ESC 입력으로 커서를 다시 풀 수 있는 실행 순서 문제 보완. RestoreGameplayCursor 및 프레임 검사 추가. Unity Play Mode 미실행.

- 2026-09-18: 밤 로고 가로 크기만 직전 결과의 0.8배로 조정. 세로·위치 유지, Unity 시각 확인 미실행.

- 2026-09-18: MainPageSkin에 밤 로고 크기 보정 추가. 낮 DaySize를 기준으로 밤 비율 조정, 낮 복귀 시 원본 비율 유지. Unity 시각 확인 미실행.

- 2026-09-18: 평가 UI OnEscape 재정의 및 직접 ESC 처리 통일로 공통 ESC 종료에도 커서 잠금·숨김 적용. Unity Play Mode 미실행.

- 2026-09-18: 평가 UI OnClosed에 커서 잠금·숨김을 명시하여 닫은 후 다음 좌클릭까지 커서가 남던 문제 수정. Runtime 빌드 오류 0(기존 경고 2개), 변경 diff 검사 통과, Unity Play Mode 미실행.

- 2026-09-18: 평가 카드 슬라이더·만점 문구·재생성 도구를 5점 기준으로 동기화, 평가 컷씬 제목 Y 6%→18%. Runtime 빌드 오류 0(기존 경고 2개), Unity Play Mode 미실행.


## 2026-09-20 — UI 피드백 5건 반영 (폰트 제외)

- 메인 메뉴 간판에서 "닉네임 변경"과 "설정" 자리를 맞바꿨다. 기울기는 버튼이 아니라
  자리를 따라가므로(0.8 / -0.7 / 0.65 / -0.6 / 0.55) 각도는 옮기지 않았다.
- 저장된 프로필이 없으면 메뉴 대신 닉네임 카드를 먼저 띄운다. 간판 넷이 꺼져 있어
  실제로 눌리는 것이 닉네임 하나뿐이었기 때문이다. 그때는 "취소"도 숨긴다.
- UI 버튼에 공통 클릭음을 붙였다. `UIBase`가 열릴 때 자기 밑의 `Button`을 훑어 걸고,
  목록 행처럼 나중에 찍히는 버튼은 만든 쪽에서 `UIClickSfx.Attach`를 한 번 더 부른다.
  `eSfxId.UI_BUTTON_CLICK`(100), `Shared/Audio/SFX/UI/ButtonClick.mp3`.
- 설정 모달 버튼 셋을 같은 종이 재질로 통일했다. 주행동만 목재라 혼자 튄다는 지적을
  받았고, §2.3의 "목재는 바깥 프레임과 하단 주요 버튼에만"을 거스르지 않도록 목재를
  늘리는 대신 주행동을 종이로 내렸다. 구분은 토글과 같은 방식(잎색 면 + 굵은 글씨 +
  조금 넓은 폭)이고 높이는 52/62 → 셋 다 56이다.
- 대기방 방 코드를 접힌 바에서 잘라 만든 `room-code-strip.png`로 바꿨다. 접힌 바 요약
  글은 고리 아래로 내리고(중심 y 73) 가운데 정렬했다. 쓰지 않게 된 `room-code.png`는
  지웠다(참조 0건 확인).
- 폰트 통일(피드백 6건 중 나머지 하나)은 이 작업 범위가 아니다. 별도 브랜치에서 한다.
- 검증: 컴파일 오류 0. EditMode 735개 중 9건 실패이며 stash 대조로 전부 기존 실패임을
  확인했다. develop(아이템 번호 재편)을 머지한 뒤 다시 돌려 734개 중 **같은 9건**임을
  확인했다(개수가 준 것은 아이템 범위를 11 → 6으로 좁히며 TestCase 하나가 사라졌기 때문). 작업 중 만든 회귀 1건(`UIClickSfx`가 `GameInstance.Instance`를 읽어 에디트
  모드에서 `@GameInstance`를 생성)은 `GameInstance.Current`를 새로 열어 고쳤다.
  Play Mode 실측은 미실행.


## 2026-09-20 — RightPanelUI 기반 인게임 그림 도구 패널

- 그림 도구 HUD를 RightPanelUI 에셋 패널로 교체, 그림 면 오른쪽 여백 자동 맞춤, 편집 중 가운데 주제 카드 숨김.
- 패키지 selection_ring의 이진 알파·배경 잔여 픽셀을 정리하고 같은 색 프로파일로 팔레트 선택 링을 생성.
- 컴파일 오류 0, DrawingToolUITests 4/4, InGameSandbox Play Mode 2560x1440 확인.


## 2026-09-20 — 설정 창 동작 검증 · 해상도 드롭다운 · 페이즈 시간 문서화

- 설정 창 전 항목을 Play Mode에서 확인. 잠긴 행을 마우스로 바꿀 수 있던 버그와
  테두리 없는 창이 저장 해상도를 넘기던 버그 2건 수정.
- 해상도를 16:9 표준 5칸(HD/HD+/FHD/QHD/UHD, + 필요 시 바탕화면 네이티브)으로 줄이고
  선택기 → 드롭다운으로 교체. 신규 `DisplayResolutions.cs`가 목록의 유일한 원본.
  펼친 목록은 스크롤 뷰 마스크에 잘리지 않도록 창 루트에 하나만 두고 행들이 돌려 쓴다.
  불러온 해상도는 목록 값으로 스냅한다(직렬화된 값이 바뀔 수 있음).
- 페이즈 시간의 주인이 세 곳(C++ `GameLoopService.h` / `PhaseConfig.asset` 두 경로)임을
  주석과 신규 `Docs/Project/Dev/PHASE_TIMING.md`로 정리.
- 검증: EditMode 667개 중 656 통과(`SettingsServiceTests` 23/23, 실패 11건은 기존 실패).
  서버는 전부 컴파일 성공, 링크만 실행 중인 exe 때문에 LNK1104.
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

- 2026-09-18 — 우측 키 안내 오른쪽으로 28 UI 단위 이동, 그리기 시작 안내의 서버 연결 상태 제거.
  Runtime 빌드 오류 0(기존 경고 2개), Unity Play Mode 미검증.


- 2026-09-18 — 우측 이동·달리기·점프·ESC 안내 행 제거, 기본/추가 목록 통합,
  구분선·어두운 배경 제거 및 글자 크기 28→24·행 높이 48→40 축소.
  Runtime 빌드 오류 0(기존 경고 2개), Unity Play Mode 미검증.

- 2026-09-18 — 우측 키 안내 DisplayOrder의 V 누락 수정 및 기본 키 구간 7개로 조정.
  Runtime 빌드 오류 0(기존 경고 2개), Play Mode 미검증.

- 2026-09-18 — WaitingRoom 음성 제목·마이크 버튼 제거 및 우측 V 키 안내 추가.
  연결 완료 전에는 연결 중 상태만 표시, 마이크 왼쪽 이동 및 비발화 배경 투명도 완화.
  Runtime 빌드 오류 0(기존 경고 2개), Play Mode 미검증.

- 2026-09-18 — WaitingRoom 채팅창을 T 입력 시 아래에서 위로 표시하고 Enter/ESC/포커스 해제 시
  아래로 숨기는 0.14초 슬라이드·페이드 추가. Runtime 빌드 오류 0, Play Mode 시각 검증 미실행.

- 2026-09-18 — 밤 지급의 미구현 아이템을 지정 공식으로 교체하고 경고 로그 추가.
  6→9, 7→10, 8→1, 11→4이며 나머지 유효 번호는 유지. 원본 배정 번호 보존,
  실제 생성·스폰 정의와 지급 로그는 교체 번호 반영. 전체 11개 매핑 테스트 추가.

- 2026-09-18 — 자동 지급 시 권총·방망이·바주카의 늦은 Replica 구독 누락 수정.
  Update에서 구독하고 스폰 확정 뒤 한 프레임을 기다려 기존 장착 확정 처리로 연결한다.
  구독/중복 구독 회귀 테스트 3종 추가. Runtime/Editor 빌드 오류 0, Unity 실행 검증 미실행.

- 2026-09-18 — 밤 지급 시 무기 이름·정의 ID·플레이어·라운드·EntityId 로그 추가.
  NightItem 태그 기본 활성화, 신규 오브젝트마다 1회 출력.

- 2026-09-18 — 밤 지급 오류 확정 원인 수정: 5122 등 오브젝트 구간 밖 ID를 30개 예약 슬롯으로
  변경하고 그림 할당 충돌 방지. 서버가 거부하는 OwnedHidden 종료 commit을 정상 WorldDynamic
  Drop으로 변경(로컬 숨김 유지). ID 테스트 2개 통과, 실제 C++ 서버 파서로 기존 거부/수정 승인
  재현, Runtime/Editor 빌드 오류 0. 실제 서버 왕복·Unity 플레이 미검증.

- 2026-09-18 — 서버 밤 배정을 플레이어별 무기 생성·자동 획득/호스트 장착 확정에 연결.
  밤 종료 해제·숨김·OwnedHidden 확정·늦은 장착 억제와 Spawn/State 재생 추가.
  필드 테스트 배치를 대체했다. ID 1~11은 현재 카탈로그 앞 11개 슬롯으로 잠정 매핑.
  Runtime/Editor 빌드 오류 0, 신규 Editor 테스트 6개 컴파일 확인. 실제 테스트·Play Mode·E2E 미검증.

- 2026-09-18 — 서버 2200 밤 아이템 지급 DTO·코덱·TCP 등록과 앱 수명 배정 서비스 추가.
  플레이어별 조회·이벤트·중복 차단·라운드/경기/연결 종료 정리 구현. 인게임은 미연결.
  Runtime/Editor 빌드 오류 0, 신규 NUnit 테스트 5개 독립 실행 통과. Play Mode·서버 수신 미검증.
  
- 2026-09-18 — 최신 develop fc9896bf 기반 feat/morning-review-ui 분리. 평가 32/32·HTML25검사·서버 Debug 빌드 통과.
  확대 검사에서는 develop ReviewGallery 강조 대상 테스트 1개 NRE 발생. Draft MR에 제약 기록, 무관 변경 제외.


- 2026-09-18 — **[임시 원복]** 서버 `NightDurationSeconds`를 300 → **10**으로 되돌림.
  무기 검증이 끝나 임시 변경을 모두 정리했다. 코드에 `TEMP_TEST_NIGHT_DURATION` 잔존 0건.
  반영에는 서버 재빌드 필요. 진단 로그 채널도 앞서 `false`로 원복했다.

- 2026-09-18 — 전기 충격기 전용 프리팹(`PF_PickupTaser`) 삭제. 미구현 무기라 통일된 양식과
  섞이면 헷갈리기 때문. `PrefabCatalog`의 603 항목, 카탈로그 `LegacyPickupId`, 기본 로스터의
  `legacyPickup`까지 함께 정리. 번호 603은 재사용 방지로 enum에 남김. 잔존 참조·고아 meta 0건.
  부수 효과로 `SpawnLegacyPickup`이 도달 불가능해짐(제거 여부 미결).

- 2026-09-18 — 로켓런처 카탈로그 `Model`에 실제 `RPG7` 프리팹 지정(스케일 2 · Y 180°).
  `PF_PickupBazooka`는 임시 실린더를 끄고 RPG7을 중첩 프리팹으로 붙여 쓰고 있었다
  (앞선 "내장 실린더" 기록은 비활성 자식만 보고 판단한 오류).

- 2026-09-18 — 로켓런처를 공용 픽업 + 카탈로그 정의로 이관(양식 통일 3/3 완료). `WeaponDefinition`에
  `PooledProjectileId`를 추가해 전용 로켓 투사체(Pool·트레일·폭발 연출)를 데이터로 지목.
  폭발 세기·반동을 명시값(35/2/0.8)으로 옮겨 이관 전과 동일하게 유지. 스폰 바인더의
  무기 타입 분기가 전부 사라져 `CatalogWeapon` 순회 하나만 남음. 죽은 코드
  `SpawnTestPickupIfMissing`·`FindClub` 제거. 외형은 공용 임시 형상으로 바뀜(전용 쪽도
  실제 모델이 아닌 실린더였음). **컴파일·Play Mode 미실행.**

- 2026-09-18 — 돼지 스킨 방망이 공격 모션 수정. `animator_motion_bat.controller`의
  `BasicAttack`이 본 경로 바인딩 0개인 `BatAttack_PigRig_Humanoid.anim`을 가리키고 있었다.
  정상 클립 `BatAttack_PigRig.anim`으로 교체(guid 1개 변경). Play Mode 미확인.

- 2026-09-18 — 호스트가 때릴 때 기절 게이지가 2배로 쌓이던 문제 수정. `CatalogWeapon`의
  근접·히트스캔에 권위 세션 가드(`IsHostJudged`)가 없어 로컬 판정과 2707/2708 확정이
  중복 적용됐다(호스트에서는 로컬 대상이 곧 권위 액터). 연출은 유지하고 기절·넉백·
  그림 떨어뜨리기만 건너뛴다. 이관 이전부터 있던 결함이며 게이지 15인 방망이에서 처음 드러남.

- 2026-09-18 — **[임시]** 멀티플레이 무기 검증을 위해 서버 `NightDurationSeconds`를
  10 → 300으로 상향. `GameLoopService.h`의 `TEMP_TEST_NIGHT_DURATION` 표시. 원본 줄을 주석으로
  남겨 두었고 **커밋 전 되돌려야 함**. 반영에는 서버 재빌드 필요. 클라이언트 변경 없음.

- 2026-09-18 — 야구방망이 카탈로그 `Model`에 실제 방망이 프리팹(`Baseball_Bat_03`) 지정.
  `PICKUP_CLUB`(604)이 `PF_PickupClub`이 아니라 `PF_Temp_PickupClub`에 매핑돼 있어 원래부터
  팩 메시를 쓰고 있었음(앞선 "회색 원기둥" 기록은 미사용 프리팹을 본 오류). 해당 팩은
  `.gitignore` 대상이 아님을 확인. 근접 루트 오프셋 상쇄로 `ModelLocalPosition (0,0,0.05)`,
  `WeaponModelBuilder`에 `LODGroup.ForceLOD(0)` 추가(손에 든 무기가 LOD로 사라지는 것 방지).

- 2026-09-18 — 야구방망이를 공용 픽업 + 카탈로그 정의로 이관(양식 통일 2/3). 카탈로그에만
  있고 적용된 적 없던 사거리 3·넉백 4를 실제 유효값 2.2·2.2로 맞추고, 명중 이펙트를
  `FX_HOVL_HIT`(306) 풀 경로로 지정. 90도 눕히기를 원거리 임시 형상에만 걸도록 축소.
  스폰 바인더의 `PickupStunWeapon` 분기 제거 — 남은 타입 분기는 바주카 하나.
  외형은 공용 임시 형상이라 0.15m 위로 올라가고 색이 달라짐(실제 모델 도입은 사용자 판단).
  **컴파일·Play Mode 미실행.**

- 2026-09-18 — 권총이 손에서 0.1m 앞으로 뜨던 문제 수정. `LateUpdate`가 원거리 무기 루트에
  주는 `(0,0,0.1)`을 `HitscanGun`(루트 0)이 쓰지 않았던 차이. 공용 오프셋은 두고 권총
  `ModelLocalPosition.z`만 0.08 → -0.02. 사용자 Play Mode로 이펙트·장착 자세·기존 3종
  외형은 정상 확인, 이 수정은 재확인 전.

- 2026-09-18 — 장착 시 총이 누워 들리던 문제 수정. `CatalogWeapon.PickUp`의 90도 보정은
  모델이 없을 때의 임시 원기둥 전용인데 모델 무기에도 걸려 모델만 눕고 있었다. 조건을
  `_modelInstance == null`로 바꾸고(함정 예외 흡수), 옛 기준에 맞춰 적혀 있던 스턴건·
  섬광탄·연막탄의 모델 위치/회전을 현재 외형이 유지되도록 환산. 원격 화면은 이 경로를
  타지 않아 정상이었다. **컴파일·Play Mode 미실행, 세 무기 외형 육안 확인 필요.**

- 2026-09-18 — 권총 착탄/머즐 이펙트 소실 수정. 카탈로그가 참조하던 Epic Toon FX 팩이
  `.gitignore` 대상이라 저장소에 없어 guid 참조가 끊긴 것이 원인. `WeaponDefinition`에
  풀 이펙트 번호·지속 4개 필드를 추가하고(팩 참조보다 우선) 권총을 `FX_HOVL_MUZZLE`(305)·
  `FX_HOVL_HIT`(306)로 복원. `CatalogWeapon`의 이펙트 재생 4곳을 헬퍼 둘로 통합(2708 확정
  연출 포함). **컴파일·Play Mode 미실행.**

- 2026-09-18 — 권총을 전용 프리팹(HitscanGun)에서 공용 픽업 + 카탈로그 정의로 이관(무기 양식
  통일 1/3). `WeaponDefinition`에 산탄·자체반동·화면흔들림·발사음·탄도 7개 필드를 추가하고
  `CatalogWeapon`이 히트스캔에서 자기 제외 필터와 `Painting.KnockLoose`를 수행하도록 보강.
  카탈로그 권총 수치는 이관 전 실제 동작을 복사(사거리 120·탄창 8·재장전 1.5). 스폰 바인더의
  HitscanGun 타입 분기 제거. **C# 컴파일·Play Mode 모두 미실행**(Library 없음, Unity 미기동).

- 2026-09-18 — 기본 조작을 상단, 추가 상호작용을 하단으로 정렬하고 조건부 가로 구분선 추가.
  그림 편집 좌클릭 드래그와 전투 공격·발사·우클릭 조준 안내 및 Editor 회귀 테스트 추가.
  Runtime/Editor 빌드 오류 0(기존 경고 17개). 테스트 실행·Play Mode 시각 검증은 미실행.

- 2026-09-18 — 중앙 하단 단일 상호작용 문구를 호출 주체별 활성 요청 기반 우측 키 목록으로
  교체. 대기방 발판과 인게임 E/F/Q/R/1/2 안내를 구조화하고, 이젤 F는 화면 좌표 추적 마커와
  원본 머티리얼 복구형 흰색 외곽선으로 분리. Runtime/Editor 빌드 오류 0, 신규 Editor 테스트
  컴파일과 변경 파일 diff 검사 확인. Unity 테스트 실행과 Play Mode 외관 검증은 미실행.
- 2026-09-18 — 상호작용 외곽선 폭을 0.05로 두 배 확대하고 HDR 흰색 강도를 2.2로 상향.
  밤의 그림 보강/훼손과 아침 평가 그림도 같은 강조 경로에 연결하고, 평가 앵커가 실제 그림을
  강조 대상으로 반환하는 회귀 테스트를 추가. Runtime/Editor 빌드 오류 0, Play Mode 미실행.
- 2026-09-18 — 낮 이젤과 밤 그림 보강/훼손에서 캔버스 편집 UI 진입 시 상호작용 외곽선을
  해제하도록 `IDrawInteractable.IsEditing` 계약을 추가. 온라인 편집 허가 대기 중 강조는 유지.
  Runtime/Editor C# 빌드 오류 0(기존 경고 2/15개), Play Mode 미실행.
- 2026-09-18 — 낮 이젤의 `그리기 시작`·`그리기 종료` F 안내를 밤 보강과 같은 우측 키 목록으로
  통일하고, 인게임 공간을 추적하던 월드 마커·카메라 투영 코드를 제거. 관련 Editor 테스트 갱신.
  Runtime/Editor C# 빌드 오류 0(기존 경고 2/15개), Play Mode 미실행.
- 2026-09-18 — 대기방·인게임 우측 안내에 WASD 이동, Shift 달리기, Space 점프, ESC 메뉴를
  추가하고 대기방 T 채팅·Tab 명단 안내를 연결. 채팅/명단/메뉴 진입에 따라 닫기 안내로 교체하고
  인게임 편집·평가·컷신에는 이동 안내를 숨긴다. Runtime/Editor 빌드 오류 0, Play Mode 미실행.

- 2026-09-18 — develop 단일 그림 평가를 유지해 UI_MorningReview를 목재/종이 스타일로 적용.
  60자 카운터/원본 비율/내부 여백·겹침 검사 추가, HTML 목록 탐색 제거. Unity15렌더·HTML49검사,
  격리 Play Mode 제출·재평가·ESC 확인. 실서버/전체 게임 E2E/Player 빌드 미검증.
  최종 EditMode32/32 통과. 공용 HeritageCare 폰트 임포트 일관성 오류는 재임포트 후에도 남아 인계에 기록.

- 2026-09-18 — develop 대기실을 기준으로 삼아 목재 대기실 시안 프리팹 4개·렌더 PNG 6개와 생성/미리보기 코드를 제거.
  Editor dotnet 빌드 오류 0, Unity Console 에러·경고 0. 미리보기 재렌더·Play Mode 미실행.


## 2026-09-18 — BGM 커밋이 이력에 두 벌 보이는 이유 (기록만, 조치 없음)

`git log` 에서 배경음악 작업이 **같은 제목으로 두 번** 보인다. 헷갈릴 자리라 남긴다.

```
8d84446a  Merge branch 'feat/bgm-playlist' into 'develop'   ← MR !236
├ f6037b8d  feat(audio): 화면·페이즈별 배경음악 6곡 연결      ┐ 최종본
└ 70631c45  chore(assets): 음악 팩 ThirdParty 이동과 무시 규칙 ┘
  b8bffbf0  feat(audio): 화면·페이즈별 배경음악 6곡 연결      ┐ 앞선 판
  766cc0ec  chore(assets): 음악 팩 ThirdParty 이동과 무시 규칙 ┘
```

**복사본이 아니라 같은 패치의 재적용이다.** 하나의 워킹트리를 세 갈래(BGM·엔딩·데스매치)로
나누는 과정에서, 브랜치에 `origin/develop` 을 들인 뒤(`c99ffc33`) 같은 변경을 그 위에 다시
얹었다. `git patch-id` 가 서로 다르다 — 음원과 코드는 같고 `DEV_LOG.md` · `HANDOFF.md` 의
hunk 만 문맥 차이로 갈린다(앞: 702/17줄, 뒤: 701/7줄).

**결과 트리는 정상이다.** 머지가 트리를 하나로 합치므로 음원 8곡이 각각 하나씩만 들어가
있다. 파일이 두 벌 들어간 것이 아니다.

**이력은 재작성하지 않는다.** `develop` 은 보호 브랜치이고 force push 가 막혀 있으며
(`push=No one`, `allow_force_push=false`), 고치려면 팀 전원이 clone 을 맞춰야 한다. 얻는 것이
로그 가독성뿐이라 비용이 맞지 않는다. 브랜치를 갈라 푼 경위가 이력에 남는 편이 낫다.

관련 작업 기록: S15P21D204-524(일반 BGM, MR !236) · S15P21D204-521(결투 BGM, MR !242).

- 2026-09-17 — 사용자 범위 정정: 방 목록/코드 입장/오류 시안과 신규 프리팹 제거, 기존 구현 보존.
  최종 PNG 42 / 시각 프리팹 10 / Unity 15개 렌더 재검증 통과. 적용 가이드 갱신, 사용자 요청에 따라 선별 커밋/푸시.

- 2026-09-17 — origin/develop bfd56c7b pull 및 문서 충돌 해결, 병합 890e9335.
  기존 변경 215개 백업/병합 후 비문서 해시 보존. 폰트 캐시 사용자 승인 후 검증 재개.
  새 목재 스타일 PNG 42개/시각 프리팹 11개, 코드 입장·대기실·종료 이동·고정 시점 배치 반영.
  Unity 실제 화판 카메라 실측, 21개 uGUI 렌더/HTML 189검사 통과. 런타임 OnGUI 교체·푸시 없음.

- 2026-09-16 — `feat/ingame-ui-assets` 생성. 신규 PNG 34개 Unity Sprite 임포트/9-slice 설정,
  팔레트·툴바·QTE 시각 프리팹 3종과 재생성 도구 추가. 71 Images/36 TMP 참조 및 임포트 검사 통과.
  TMP 높이 부족 2개는 생성 코드 수정, 프리팹 재반영/최종 렌더는 공용 폰트 캐시 변경에 대한 승인 대기로 보류.
  기존 씬/게임 로직/OnGUI 미교체, 커밋/푸시 없음. 상세 InGame/README 소유.

- 2026-09-16 — HUD v8: 기존 UI PNG 재사용을 폐기하고 새 목재/종이 SVG·투명 PNG 제작.
  첨부의 넓은 팔레트와 도구 카드 복원, 내부 텍스트/3알림 스트레스 포함 Chrome 188검사 통과.
  실제 이식용 레이아웃 변경표/스프라이트 설정 제공. Unity 런타임 미변경.

- 2026-09-16 — HUD v7: develop d788788/INGAME_UI 명세와 Unity 실제 메인 화면·메뉴·전시장 확인.
  기존 나무/종이 아트 재사용, A/T 스택·팔레트·툴바·QTE 재배치, 평가 E 진입/메뉴 흐름 반영.
  Chrome 149검사 통과. HTML/PNG만 변경, Unity 런타임 에셋 미변경 및 StartScene 복원.

- 2026-09-16 — HUD v6: develop 4892bbd 및 Unity 실제 문/QTE·평가 목록 확인. 황동 다이얼을
  종이/연필 표현으로 교체하고 10문자·5/3초·단일 단계·선택 복귀·강제 열기 경보를 실제 규칙에 맞춤.
  기존 화구 유지, 오프라인/온라인 평가 완료 구분. HTML 검사 119개 통과. Unity 런타임 에셋 미변경.

- 2026-09-15 — HUD v5: Unity 월드 이젤/편집 종료 동작 실사, 기존 붓 UI 유지 및 가로 화판/자동 준비 제거.
  원격 develop 588d66a 평가 목록 흐름을 HTML에 반영. 92개 브라우저 검사 통과, Unity 런타임 미변경.

- 2026-09-15 — 인게임 HUD v4 자체 점검: 조작 화판·운반·QTE 실패/단계·익명 4슬롯 평가·결과/결투를
  10개 상태로 보완. 3해상도 Chrome 검사 116개 통과. 프로토타입만 변경했으며 Unity 신규 검증 없음.

- 2026-09-15 — 인게임 HUD 리뷰 반영 및 화구 팔레트 v3. 실제 DrawingConfig/CanvasPainter와
  색 1~8, B/X/휠/Ctrl+Z를 맞추고 연속 굵기·도구 선반·독립 색 좌표로 재설계.
  HeritageCare Regular/Bold 연결, Unity CanvasScaler 동일 배율, 상단 세로 흐름도 적용.

- 2026-09-17 — WaitingRoom 플레이어 목록을 `Extra/player-list.png` 세로형 메모장으로 교체하고
  좌우 폭·열 너비를 축소. 접힘 상태에 `player-list-collapsed.png`, 강제퇴장 버튼에 `kick.png`를
  적용. 방 상세 정보를 중앙 정렬 2행으로 바꾸고 Tab 전환에 위쪽 순차 슬라이드·페이드를 추가.
  Collapsed 문구를 27pt로 키워 10px 내리고 목록 텍스트를 5pt 확대·Bold 처리했으며 행 상태색을
  기존 색으로 복구하고 하단 StatusLabel을 `#EE3400`으로 변경. 강퇴 아이콘은 110:90 비율을
  유지하도록 보정하고 메모장 배경만 Left -26/Right -15만큼 확장. 강제퇴장 이벤트는 유지.
  Runtime/Editor C# 빌드 오류 0, 기존 경고
  2/16개, diff 검사 통과. Play Mode 미실행.

- 2026-09-17 — WaitingRoom 우측 상단 방 코드에 전용 `Extra/room-code.png` 걸이식 목재
  명패를 적용하고 원본 비율을 보존한 채 22pt 기울임 캡션과 45pt 6자리 숫자를 종이에 배치.
  코드 유효성·숨김 동작은 유지. Runtime/Editor C# 빌드 오류 0, 기존 경고 2/16개, diff 검사 통과.
  Play Mode 미실행.

- 2026-09-17 — WaitingRoom 음성 UI를 왼쪽 고정 목재 명패 오버레이로 개편. 참가자 이니셜·이름·
  마이크를 평상시 반투명으로 표시하고 Vivox 발화 중 선명도·연두색 강조를 적용했으며,
  원격/로컬 음소거와 미연결 상태에 금지선을 표시. Runtime C# 빌드 오류 0, 기존 경고 2개,
  diff 검사 통과. Unity Play Mode 외관·발화 검증은 미실행.

- 2026-09-17 — WaitingRoom에 인게임과 같은 ESC 메뉴 설치 프리팹을 적용하고 메뉴 중
  대기방 입력·커서 충돌을 차단. RoomLeavePad 배치·런타임·테스트와 전용 퇴장 이벤트 제거.
  채팅 차단을 `PlayerInputReader.enabled` 변경에서 공통 `PlayerActionGate` 상태로 교체하고,
  메뉴 진입 시 채팅 포커스를 정리하며 지연된 메뉴 차단 해제의 재활성화 경합을 방지.
  채팅 세션을 명시적 상태로 변경해 T 시작, Enter 전송·종료, 빈 Enter 종료, ESC 취소·종료를
  단일 경로로 처리하고 TMP 포커스 코루틴 경합과 다음 프레임 재차단을 제거.
  Runtime/Editor C# 빌드 오류 0, 기존 경고 2/14개, diff 검사 통과. Play Mode 미실행.

- 2026-09-17 — DrawingHud에 v8-art 나무 팔레트 이미지·원형 색상 8개·선택 체크·숫자 배지 적용, 기존 색상 인덱스와 단축키 유지 및 팔레트 클릭 붓질 차단. Unity Play Mode 미실행.
## 2026-09-17 — 대기실 복귀 후 재경기 상태 초기화

- 실제 로컬 서버 재경기에서 새 씬이 이전 Finished 스냅샷을 재생해 엔딩으로 되돌아가는 문제를 발견했다.
- Room.GameStarted에서 GameLoop 상태를 먼저 비우고, 종료 시 참가자 준비 표시도 서버와 같이 초기화했다.
- 클라이언트 회귀 테스트 14개, 서버 도메인 테스트 9개 그룹 통과. 실제 재생 결과와 범위는 [REMATCH_VERIFICATION.md](REMATCH_VERIFICATION.md)에 기록한다.

## 2026-09-17 — 엔딩 미리보기 Play 검증 완료

- 황금 의자/데스매치 의자 미리보기에서 4명 배치, 승자 식별, 의자 분기, 평점 9.4 표시와 카메라 이동을 확인했다. 최종 실행 콘솔 오류 0.
- Quick Playtest 자동 접속은 미리보기 동안만 끄고 종료 시 기존 설정으로 복원한다. 복원도 확인했다.
- 병행 반영된 캐릭터 카탈로그 연결은 유지했다. 신규 캐릭터 체형 보정과 온라인 전체 경기 검증은 이 시점에 미실행이었다.


- 2026-09-17 — 서버 권위 최종 점수용 패킷 독립 스냅샷과 GameLoopEnd 결합 경로 추가.
  네트워크 최종 순위의 로컬 누적 의존 제거, float 점수 표시·PlayerId 매핑·동점 처리 및
  검증 테스트 추가. Runtime/Editor C# 빌드 오류 0, Unity batch 테스트는 열린 Editor로 미실행.

- 2026-09-17 — 평가 2300을 마지막 성공 목록과 비교해 동일 점수/한줄평 및 연타 전송 생략.
  변경 시 누적 목록 전송·실패 재시도 유지, 회귀 테스트 6개 추가. C# 빌드 오류 0,
  기존 경고 16개 및 diff 검사 통과. NUnit 실행/Play Mode/서버 왕복 미실행.


- 2026-09-17 — LogPrinter 태그 맵을 기능별 주석으로 분류, 시스템 그룹 `[Infra]` 표시 및
  70개 일반 로그 초기값 false 적용. 맵 완전성·중복·초기값·diff 검사 통과.


- 2026-09-17 — LogPrinter의 태그 설정을 명시적 true/false 맵으로 변경하고 미등록 태그는
  출력 생략 및 경고 처리. enum/맵 일치·diff 검사 통과, 이번 변경 재빌드/Play Mode 미실행.


- 2026-09-17 — LogPrinter/LogTag 도입 및 Assets/Game 로그 호출 공통화. 일반 로그만
  TagEnabled로 필터하며 모든 태그 기본 true. 경고·오류·예외 전달 및 필터 독립 검증 통과.


- 2026-09-17 — 평가 목록(2300) 생성·라운드 결과(2301) 수신·클라이언트 최종 누적 점수에
  `[Evaluation]` Unity 로그 추가. 그림/참가자 ID와 점수 기록. Play Mode/서버 왕복 미검증.


- 2026-09-17 — 방 입장 오류 토스트에 0.15초 페이드 인· 유지·0.25초 페이드 아웃을
  적용했다(전체 1.5초/실시간). 글자 자동 크기 범위를 18~30pt에서 21~33pt로 확대했다.
  Runtime 포함 Editor 빌드 오류 0(기존 경고 16), Play Mode 외관 미검증.

- 2026-09-17 — 방 코드/참가 오류를 갈색 배경·크림색 글자의 토스트로 분리했다.
  표시 시간은 최초 4초에서 사용자 조정으로 2초로 단축했다.
  반복 오류 타이머 갱신, 창 닫힘 정리, 클릭 통과 적용. 목록/비밀번호 오류는 기존 처리 유지.
  Runtime 포함 Editor 빌드 오류 0(기존 경고 16), Play Mode 미검증.

- 2026-09-17 — 방 코드 입력란을 방 목록 표시에서 분리했다. RenderRooms는 서버 목록 전체를
  표시하며 코드/제목 필터와 관련 안내를 제거했다. 코드 입력은 입장 버튼/Enter 전용이고,
  새로고침은 입력을 유지한 채 전체 목록만 갱신한다. Play Mode 재현은 미실행.

- 2026-09-17 — 방 코드 돋보기 버튼을 넓은 `입장` 텍스트 버튼으로 대체하고,
  코드 오류 안내 및 내부 CodeJoin 요청 이름을 정리했다. 기존 입장·새로고침·프로토콜은 유지.
  프리팹은 런타임 표시 갱신, Builder도 동일 처리. Unity Play Mode 검증은 미실행.

- 2026-09-16 — 별도 스크립트로 관리되는 WaitingRoom 플레이어 목록과 음성 채팅의 글자를
  25pt로 통일하고 음성 참가자 닉네임만 30pt로 키웠다. 패널·행·뷰포트·버튼도 함께 조정하고,
  플레이어 행은 목록 폭에 맞추며 긴 문구는 말줄임 처리한다. 우측 상단 방 코드도 25pt와
  어두운 남청색 반투명 패널을 사용하며,
  코드가 없으면 패널도 숨긴다. Runtime/Editor C# 빌드 오류 0, 기존 경고 2/14;
  Play Mode 시각 검증은 미실행.

- 2026-09-16 — 그림 편집 고정 카메라와 캔버스 사이를 실제로 가리는 모든 로컬·원격
  `CharacterRig`에 22% 도트 실루엣을 적용하도록 URP 디더 페이드를 확장했다. 화면 경계 겹침과
  깊이로 대상을 고르고, 후보 재탐색과 짧은 판정 유지로 입장·스킨 교체·경계 깜빡임을 처리한다.
  원본 sharedMaterials 보존과 런타임 복제본 정리는 `CharacterDitherFade`가 담당한다. C# 양
  어셈블리 빌드와 diff 검사 통과; Unity 셰이더 임포트 및 다중 Play Mode 외관은 미검증.
- 2026-09-16 — 화면 투영이 불가능한 카메라 뒤쪽 0.75m에 좁은 후방 안전 구역을 추가했다.
  캐릭터 Renderer 합산 경계가 이 구역에 닿으면 기존 가림 판정과 같은 디더 상태를 사용해,
  외형이 카메라 평면을 통과하기 전에 미리 페이드한다.

- 2026-09-16 — 낮 이젤과 밤 보강/훼손을 `CanvasPainter` 공통 편집 세션으로 통합했다.
  F 진입 시 캔버스 전체가 보이는 정면 고정 카메라, 자유 커서, 팔레트·붓 커서·하단 도구
  안내를 동일하게 적용하고 종료 시 기존 시점으로 복귀한다. 온라인 편집 승인 대기 중 이동
  잠금도 유지한다. Runtime/Editor C# 빌드 및 diff 공백 검사 통과, Play Mode 미실행.

- 2026-09-16 — `ReadyPad`, `SkinChangePad`, `RoomLeavePad`의 공통 Collider 겹침 판정과 상태등
  처리를 `PadBase`로 추출했다. `MaterialPropertyBlock`은 private 인스턴스 필드와 setter 없는
  protected getter로 두고 lazy init 없이 `Awake`에서 생성한다. 기존 입력·콜백·색상·로그 동작은
  유지했으며 Runtime/Editor 전체 소스 컴파일 오류 0, Unity Test Runner와 Play Mode는 미실행이다.


- 2026-09-16 — 평가 카드의 페이즈 진입 자동 표시와 F3 입력·자동 생성·안내를 제거했다.
  UI·프리팹과 전시장·E 상호작용은 보존. Runtime C# 빌드 오류 0, 기존 경고 2; Play Mode 미실행.


## 2026-09-17 — 교체 가능한 캐릭터 슬롯 기반 축제 엔딩

- EndingScene에 PF_EndingCelebration을 연결. 일반 우승은 황금 의자+무릎 꿇은3명, 데스매치 우승은 마지막 탈락자가 의자가 되고 다른2명이 무릎 꿇는다. 축제 장식/꽃가루,18초 카메라 이동,우승자의 대표작과 소수점 평점을 포함한다.
- 사용자 정정에 따라 기존 캐릭터별 포즈 베이킹 코드를 제거했다. 현재 캐릭터 에셋 참조 없이 중립 마네킹으로 구도를 표시한다. Character Models의 시각 전용 Humanoid 프리팹,모델별 키/자세별 위치,공유 EndingPoseProfile 세 자산으로 교체한다. 새 모델의 손발 접촉은 실제 모델 확보 후 보정 필요.
- MatchResult에 참가자 ActorLabel/SkinId,직접 그린 최고 평균 평점 작품,최종 결투 패자를 보존한다. 점수 순위와 결투 우승자가 다르거나 닉네임이 중복돼도 식별자로 선택한다. 우승 작품은 매치 전체 최고작과 분리한다. 스킨 조회에서 GameInstance를 생성하지 않도록 수정했다.
- 검증: EndingCelebrationTests+MatchWinnerTests+DuelArenaBoutTests 20/20 통과. 실제 Prefab의 두 분기 렌더4장/배우4명 확인,작품·평점은 카메라7시점 및16:9·3:2·4:3 화면 범위 통과. 새 모델 및 온라인 다중접속 미검증.
- Tools > Ending > Preview Golden Throne / Preview Deathmatch Chair는 Editor 전용 임시 결과 미리보기. 자세한 설정은 [ENDING_CELEBRATION.md](ENDING_CELEBRATION.md). ProjectConfig.asset은 서버/음성 설정으로 이번 작업에서 변경하지 않았다.


- 2026-09-16 — WaitingRoom부터 동작하는 로컬 권위 호스트에 Run In Background, VSync 비활성,
  최소 60FPS 목표를 역할 수명 동안 강제하고 종료 시 기존 값을 복원하도록 구현했다. 설정 UI와
  포커스 전환 뒤에도 조건을 유지한다. Runtime/Editor C# 빌드는 기존 경고만 남고 오류 0으로
  통과했다. Standalone 백그라운드 성능은 아직 실측하지 않았다.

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

- 2026-09-15 — 평가 페이즈가 시작되면 해당 라운드 그림 최대 4개를 목록 UI로 자동 표시하고,
  기존 제출 버튼 표현을 복제한 좌우 버튼으로 이동하도록 변경했다. 제출값 복원·다음 미평가
  그림 이동·전시장 선택 인덱스 재진입을 연결했다. Editor/Development Build의 F3 평가 카드
  토글은 기존 평가 목록만 읽고 어떠한 그림이나 전시장도 생성하지 않는다. UI 회귀 테스트
  2건을 작성했으며 생성
  C# Runtime/Editor 프로젝트 빌드는 오류 0으로 통과했다. Unity Test Runner와 Play Mode는
  프로젝트를 점유 중인 다른 Editor 인스턴스 때문에 실행하지 못했다.

- 2026-09-15 — 평가 후보 필터를 생성 경계와 소유권 잠금 경계에서 이중 검증하도록 보강했다.
  정식 이젤이 생성한 그림에만 라운드를 부여하고, 평가 목록은 현재 라운드·실제 참가자·
  창작자당 한 점만 허용한다. 중복 시 네트워크 캔버스가 연결된 작품을 우선하고 ID로
  결정성을 보장한다. 필터 회귀 테스트를 추가했다. 로컬 NuGet 설정 접근 승인이 거절되어
  생성 csproj 기반 컴파일 검증은 실행하지 못했다.

- 2026-09-15 — `PaintingEasel.ParticipatesInMatch`로 정식 게임 이젤과 자유 연습용
  이젤을 구분했다. 라운드 종료·완성 그림 생성·새 라운드 캔버스 준비·솔로 더미 채색은
  정식 이젤만 처리한다. 동일 소유자 이젤이 중복되어도 한 점만 생성하도록 생성 직후
  소유자 집합도 갱신한다. 요청에 따라 테스트와 빌드는 생략했다.

- 2026-09-15 — Dawn과 EvaluateResult 종료 뒤 현재 그림을 파괴하지 않고 라운드별로
  비활성 보관하도록 변경. `PaintingArchive`와 읽기 전용 재전시 API를 추가하고, 과거 그림을
  활성 전시해도 현재 라운드 평가·생성·네트워크 매칭에서 제외되게 했다. 새 라운드 캔버스의
  네트워크 스트로크 사본도 초기화한다. 평가 기둥은 현재 라운드 그림 최대 4개를 하단에만
  배치하고 상단은 장식으로 유지한다. 4개 제한 전에 현재 라운드를 고르도록 게시 순서를
  바로잡아 집의 현재 그림에 이동 호출이 누락되던 회귀도 수정했다. 회귀 테스트는 작성했으나
  요청에 따라 실행·빌드는 생략했다.

- 2026-09-15 — 스킨 교체 오판 수정. 해석기가 "모른다"와 "기본 캐릭터다"를 같은 값으로
  돌려줘, 방 명단이 비는 순간 원격 캐릭터가 기본 캐릭터로 갈아끼워졌다. TryForEntity·
  ShouldReplace 로 분리하고 호출부 두 곳을 바꿨다. 테스트 추가, EditMode 533개 0 실패.

- 2026-09-15 — 대기방에 화판·거울 복구. CreekForestLoungeBootstrap 호출이 인게임에만
  있어 개울 숲을 대기방으로 옮길 때 빠졌다. DevWaitingRoomStage 에서 숲을 세운 뒤 부른다.

- 2026-09-15 — 술래잡기 보강: 은신처4/집측면 돌담40개, 양쪽 탈출 공간과 경사 개선.
  Play CC 탈출8/8·시선차단4/4·주동선침범0 확인. 실제 추격 밸런스 미검증.

- 2026-09-15 — 대기방 카메라를 커서 표시·잠금 및 버튼 상태와 관계없이 마우스 이동에
  반응하도록 변경. 우클릭 홀드 방식은 제거하고 기존 UI 커서를 유지한다. 대기방에도
  저장된 키 바인딩·마우스 감도·FOV를 연결했다.








- 2026-09-15 — 방 코드 입장 동작 수정 두 건. 6자리 코드를 거르지 않고 바로 입장하도록
  바꾸고(공개방은 목록에 있어 조회 경로를 안 탔다), JoinRoom 의 취소 토큰을 조회
  핸들러 finally 가 Dispose 하던 문제를 고쳤다. 실 서버·빌드본 입장 확인.

- 2026-09-14 — 방 입장을 6자리 코드 전용으로 되돌림. 방 번호는 연속 값이라 찍어서
  남의 방에 들어갈 수 있어 입장 수단에서 제외한다.

- 2026-09-14 — 방 참가 화면 숫자 입력이 방 번호도 받도록 확장. 6자리는 코드 조회(1024)를
  먼저 하고, 실패하거나 6자리가 아니면 RoomIdentifier 로 바로 입장한다.

- 2026-09-14 — 퇴장 후 시계 probe 무한 전송 수정. HostAuthoritySession 이 Room.Exited 를
  구독해 월드·시간축을 비운다. 2601 은 방 브로드캐스트라 나간 사람에게 오지 않는 것이
  원인. 테스트 2개 추가, EditMode 532개 0 실패.

- 2026-09-14 — 방 코드 입장 구현. 1024/1025 코덱·RoomService.FindRoomByCodeAsync 추가하고
  목록에서 못 찾은 코드를 서버에 조회해 입장한다. PACKET_SPEC 에 1024/1025 기재.
  PasswordRequired 면 비밀번호 창을 연다. 골든 3개 추가, EditMode 530개 0 실패.

- 2026-09-14 — 방 스킨으로 캐릭터 선택. CharacterSkinCatalog·RoomCharacterResolver 추가하고
  로컬·권위 actor·원격 표시·인게임이 같은 표를 보게 묶었다. 0 돼지/1 강아지/2 고양이/
  3 병아리/4 토끼. 대기실 UI 를 이름 표시와 순환 선택으로 교체. EditMode 7개 통과.

- 2026-09-14 — 개울 숲을 대기방으로 연결. WaitingRoomScene EntryPoint 에
  WillowCreekLayout 을 물려 `PF_CreekWaitingRoom` 을 세우고, 큐브 바닥/메인 맵 장식은
  개울이 섰을 때 건너뛴다. 스폰을 원점 링에서 지형 탐색으로 교체 — 고정 링은 네 자리 중
  둘이 33도 개울 둑과 66도 바위 더미 위였다. 권위 actor 스폰 자리도 같은 함수로 묶었다.
  에디터 실측으로 네 슬롯 경사 4.5~15.2도·물 위 1.0~1.3m 확인. Play/네트워크 미검증.

- 2026-09-14 — 대기실 캐릭터를 인게임과 일치시킴(100 UnityChan -> 107 PF_PigPlayer).
  두 씬이 각자 캐릭터를 들고 있어 어긋나 있었다. CC 규격·부품 동일해 무대 영향 없음.

- 2026-09-14 — 메인 집 문틈 제거, DoorLock E 상호작용과 양개문 연동,
  문짝 충돌 추가. Play 네 방향 닫힘/열림/재닫힘 이동 검사 및 프롬프트 확인.

- 2026-09-14 — 후속 주택 수정: 계단/높은 데크/난간 제거, 건물과 실내를1.2m 내려
  지면 진입 구조로 변경. 크림 외벽/돌 기단/평평한 현관 테라스, 네 집 공통 적용.
  Play CC 네 집 왕복/착지 및 Console0 확인.

- 2026-09-14 — 메인 맵 공용 확장 주택: 기존 Cabin 바닥 면적 약1.7배, 세이지 지붕,
  현관 차양/꽃 상자/테라스 좌석, 가구 재배치. 카탈로그641을 네 집에 공통 적용.
  지하 House 때문에 메인 집 생성이 생략되는 검사 수정. Play 네 집 생성 및 CC 출입 왕복,
  슬롯/참조/Console 확인. 네트워크/빌드 미실시.

- 2026-09-14 — 대기방 산 에셋 교체 — 기존 POLYGON Nature 산24/바위40 및 숲 절벽 재질 재사용.
  생성 산 메시를 제거하고 정상 투명벽/복귀/낮 유지. Play Mode 충돌·이탈 차단·렌더 확인.

- 2026-09-14 — 대기방 산 — 다단 사면/서로 다른 능선/기슭·바위 색으로 형태 개선,
  정상에만 64개 투명 충돌벽 추가. Play Mode 정상 이탈 차단 360방향 raycast/16방향 이동 검증.

- 2026-09-13 — 사용자 롤백 요청 — 투명벽/추가 외곽 풍경을 취소하고 이전 산맥 복원.
  추락 복귀와 고정 낮은 유지. 프리팹 구성/컴파일 확인, Play Mode 재검증은 미실시.

- 2026-09-13 — 대기방 후속 변경 — 투명벽 4개와 외곽 숲/바위 60개·낮은 산 풍경,
  추락 시 중앙 평지 복귀(낙하/넉백 초기화). Play Mode 추락 3곳 착지, 경계360/이동16 확인.

- 2026-09-13 — 작은 개울 숲 대기방 — 식생 표시 안정화, 투명벽을 충돌 산맥으로 교체,
  카메라 영역별 고정 낮 조명. 최종 프리팹 연결 및 Play Mode 왕복/360방향 경계/
  16방향 캐릭터 차단/자정 렌더/메인 환경 복원 확인. 빌드·멀티플레이 미검증.

- 2026-09-11 — 환경/이동 — InGameScene 개울 경로에 확장 맵 연결, 복귀 좌표 수정.
  초기 바닥 검사 전 Physics.SyncTransforms 추가. Play Mode 왕복/접지/상호작용 검색 검증.

- 2026-09-11 — 환경 — 120×120m `PF_WillowVillage` 제작: 연속 바닥/외곽 충돌,
  가구 포함 주택 4채, 전용 넓은 입구 메시. Nature 의존성115개를 GUID 유지하여 ThirdPartyUsed로 이동.
  Editor 지면/경계/주택 진입 및 렌더 검증 완료. 실제 Play Mode/성능 미검증, 기존 메인 씬 보존.

- 2026-09-11 — 환경 — POLYGON Nature 레퍼런스 기반 `PF_WillowCreek`와 선택형 낮 조명 프리팹 제작.
  기존 씬/코드는 보존. Editor 렌더·누락 참조·지면 raycast 검증, Play Mode/성능 미검증.


이 저장소에서 일어난 **실질적 변경**을 시간순으로 짧게 남깁니다. 최신 항목이 위입니다.
자세한 맥락과 검증 내역은 `HANDOFF.md`, 현재 상태는 `CURRENT_STATE.md`에 있습니다.

한 줄 형식: `날짜 — 영역 — 무엇을 왜 (검증 여부)`

> 프로토타입 시절(팀 저장소 이전)의 로그는 `Archive/Prototype/Dev/DEV_LOG.md`에
> 보존돼 있습니다. 그 로그의 파일 경로는 이 저장소에 적용되지 않습니다.

---

- **2026-09-13 — UI/Settings — 명세 기반 설정 UI와 실제 적용 경로 구현 진행.**
  `feat/settings-ui`에서 상태/저장, 화면·품질·오디오·Vivox·카메라·채팅 표시 필터,
  InputAction 19행 리바인딩, 문화재돌봄체와 프리팹 7종 빌더를 추가했다.
  *(검증: 런타임/에디터 C# 컴파일 오류 0, InputAction JSON 구조 확인. Unity import·빌더·Play Mode는 미실행.)*

- **2026-09-12 — Drawing/Client — 기존 서버 계약에 클라이언트 연동.** 서버 코드는 변경하지
  않고, 2800을 편집 권한의 기준으로 연결했다. 서버가 송신자를 제외하는 2101/2103은
  로컬 송신 성공 시 반영하고 다른 참가자의 알림은 서버 원장 순서로 적용한다. online Day
  종료 snapshot → Painting → 2400/2401 연결과 정확한 creator 매핑도 복구했다.
  *(검증: Unity 6000.3.22f1 batch C# 컴파일 및 WireCheck 통과.)*

- **2026-09-10 — UI — 비밀번호 모달 외곽만 확대하도록 정정.** 18차에는 창과 Content가
  함께 커져 여백 비율이 바뀌지 않았다. 창은 960×648로 유지하되 Content 실제 크기를
  확대 전 약 630×388로 복원해 제목·입력창·버튼은 그대로 두고 프레임 여백만 늘렸다.
  상단 자물쇠도 양피지 경계 안으로 내렸다. *(검증: Unity 재생성, EditMode 3/3,
  Game View 실측, Console 오류 0.)*

- **2026-09-10 — UI — 목록 하단 동선·제목 정렬과 비밀번호 모달 크기 보정.** 목록 뒤로
  버튼을 게시판 왼쪽 아래로 옮기고 표와 38.2px 간격을 확보했다. 열 머리말과 행의 방
  제목은 모두 가운데 정렬했으며, 비밀번호 창은 내부 상대 배치를 유지한 채 1920×1080
  기준 960×648로 확대했다. *(검증: Unity 프리팹 재생성, 컴파일·Console 오류 0,
  EditMode 3/3, 2560×1440 Game View 실측.)*

- **2026-09-10 — UI — 생성 폼·목록 상하 정렬 보정.** 생성 머리말을 제목 쪽으로 내리고
  네 필드를 제목과 버튼 사이에 균등 배치했으며 버튼을 올려 하단 종이 여백을 확보했다.
  네 설정 컨트롤은 공통 `x=0.32~0.96` 슬롯을 써 폭을 통일했다. 목록 머리말도 내리고
  표를 위로 올린 뒤 확보된 하단에 뒤로 버튼을 넣었다. *(검증: Unity 프리팹 재생성,
  컴파일·Console 오류 0, EditMode 3/3, 2560×1440 Game View 화면·Rect 실측.)*

- **2026-09-10 — UI — Room Browser 실행 피드백 2차 보정.** 생성 창을 1056×950.4로
  확대하면서 글자 크기는 유지했고, 방 이름·비밀번호 입력칸만 6% 줄여 종이 여백을
  확보했다. 생성·입장 비밀번호는 입력 단계에서 ASCII 영문/숫자 외 문자를 거부한다.
  목록 머리말은 `게임 참가`로 바꾸고, 빈 목록 안내를 표 본문 중앙의 42px 굵은 글씨로
  확대했다. *(검증: Unity 컴파일 오류 0, EditMode 3/3, Play Mode 화면·Rect 실측.)*

- **2026-09-10 — UI — Room Browser 실행 피드백 보정.** 생성 창을 892.8×820.8로 키우고
  생성/뒤로 버튼을 나란히 배치, Esc도 뒤로 동작하게 했다. 선택기 화살표는 42×42와
  중심 pivot으로 확대·정렬. 목록 초기 로딩 성공/뒤로 가기 때 메인 busy 상태를 해제해
  `방 목록을 불러오는 중...`과 전체 버튼 비활성이 남는 버그를 수정했다. *(검증: Unity
  컴파일 오류 0, EditMode 2/2, Play Mode에서 Esc 닫기 및 busy 버튼 false→true 실측.)*

- **2026-09-10 — UI — Room Browser v3 정정본을 최신 develop 상태에 재적용.** 첨부 원본
  시안 3장을 최종 기준으로 등록하고, KCC 간판체 전용 동적 TMP 폰트, 방 생성 filled
  컨트롤·단일 버튼, 선이 보이는 5열×5행 목록, 큰 상태 pill·외부 스크롤 레일,
  830×570 비밀번호 모달과 60% 딤을 프리팹에 반영. 6개 fixture를 열 때 첫 5행 대신
  2~6행이 보이던 다음 프레임 레이아웃 문제도 수정했다. *(검증: Unity 컴파일 오류 0,
  EditMode `RoomBrowserUIPrefabTests` 2/2 통과, 2560×1440 Game View에서 생성·5/6행 목록·
  비밀번호 모달 확인. Canvas 기준 1920×1080.)*

- **2026-09-10 — 맵 — 마을 아래(y -300)에 대기 마당을 만들고 텔레포트로 연결.** 사용자 요청
  ("맵 아래에 대기방, 누구나 그릴 수 있는 화판 4개, 사방이 산, 스킨 바꾸는 거울 4개,
  테스트용 텔레포트"). 마당 전체를 프리팹 한 장(`PF_WaitingYard`)으로 만들고
  `WaitingYardBootstrap` 이 마을 지하에 놓습니다 — 형상은 프리팹, 값은 `WaitingYardConfig`,
  조립은 `Tools > Waiting Yard > 대기 마당 프리팹 다시 만들기` 입니다
  (PREFAB_AUTHORING_RULES 2-1/2-2). 구성: 바닥, 산 14개(마을과 같은 실측 스케일 방식),
  화판 4개, 거울 4개, 승강장. **거울은 `SkinId`(서버 값)가 아니라 로컬 외형만 바꿉니다** —
  스킨 번호와 캐릭터 프리팹을 잇는 규약이 아직 없어서, 캐릭터를 새로 만들지 않고
  `CharacterRig.VisualRoot` 아래 외형 계층만 교체하고 `CharacterRig.Rebind` 로 참조를
  다시 겁니다(프리팹을 다시 만들면 PlayerInteractor·카메라·네트워크 연결을 전부 다시
  걸어야 합니다). 화판은 `PaintingEasel._freeDraw` 를 새로 만들어 페이즈·소유권 검사를
  건너뜁니다(마을 이젤은 기본 false 그대로). 승강장(`TeleportPad`)은 **임시**이며
  `InGameEntryPoint._buildWaitingYard` 로 끌 수 있습니다.
  *(검증: 컴파일 0건. 빈 씬 인스턴스화에서 누락 스크립트·머티리얼 0건. InGameSandbox
  Play Mode 에서 마을 승강장 → 마당 도착 → 마당을 20.8m 가로질러 걷기 → 산이 22.5m 에서
  막는 것 → 화판 4개 전부 그리기 가능 → 거울 4개로 고양이·강아지·토끼·병아리 교체 →
  돌아가는 승강장으로 마을 복귀까지 전부 확인. 실제 키 입력(E)이 아니라 코드로
  Interact() 를 호출해 검증했습니다.)*

- **2026-09-09 — 맵 — 마을 오두막 4채에 실내 가구를 넣음.** 사용자 요청("맵에 내가 직접
  들어갈 수 있는 집을 만들어 줘, 인테리어까지"). 들어가는 것 자체는 이미 되어 있었다 —
  `HouseDoorSplitter` 가 오두막 2종을 `Enterable = true` 로 처리해 문 구멍·벽 안쪽 면·
  기둥 위 바닥과 계단이 다 있었고, `Interior` 컨테이너에 점광원 하나만 있고 **가구가 0개**
  였다. 그 빈 곳을 채웠다. 새 에디터 도구 `CottageInteriorBuilder`
  (`Tools > Third Party > 7. 오두막 실내 가구 배치`)가 배치를 소유한다 — 손으로 끌어다
  놓으면 `HouseDoorSplitter.SplitAll` 이 `Interior` 를 지울 때 같이 사라지기 때문이다.
  가구는 polyperfect `Fantasy_M` 목재 계열 18종을 `ThirdPartyUsed` 로 반출해 썼다
  (`Furniture_M` 현대 가구는 흰색이라 통나무집에서 튀어 되돌렸고, 이 팩의 Fireplace 3종은
  전부 야외 모닥불이라 촛대·샹들리에로 대체했다). Small 은 처음 배치에서 보행 면적이
  2.4m2 로 줄어 문 앞에서 갇혔고, 침대를 뒷벽에 눕히고 가구를 12→10점으로 줄여 4.7m2 로
  넓혔다. *(검증: 프리뷰 씬에서 벽 관통·천장 관통·가구 겹침·문 앞 통로 침범 자동 검사
  0건, 실제 플레이어 캡슐(r0.30 h1.65)로 문 통과와 보행 가능 영역 flood fill 확인,
  실내 렌더 캡처, `InGameSandbox` Play Mode 에서 실제 캐릭터로 걸어 보기.)*
  **Play Mode 에서 기존 문제를 하나 찾았다 — Small 오두막은 실제로는 못 들어간다.**
  Big 은 문 밖에서 방 끝까지 걸어 들어가지는데, Small 은 문 통과 폭이 캐릭터 지름 0.60m
  대비 0.75~0.80m 뿐인 자리에 0.25m 높은 문턱이 겹쳐 `stepOffset` 0.50 이나 경사
  콜라이더로도 못 넘는다. 가구와 무관한 형상 문제다. 사용자 결정으로
  `DrawingSliceBootstrap.CottageVariants` 를 **네 채 모두 `COTTAGE_CABIN_BIG`** 으로 바꿨다
  (집에 들어가는 것이 밤 규칙의 전제라 절반이 못 들어가면 규칙이 성립하지 않는다).
  Small 프리팹과 그 실내는 남겨 뒀다 — 충돌만 고치면 되돌릴 수 있다.

- **2026-09-10 — UI — 방 생성·방 목록·비밀방 비밀번호 모달을 첨부 시안에 맞게 보정.**
  Unity MCP로 빌더를 실행해 프리팹을 직접 갱신. 투명 여백 Sprite 크롭, 잔존 자식 제거,
  중복 화살표 제거, 5행 목록/상태 칩/잠금/스크롤/외부 뒤로 가기 배치를 적용하고 정상
  목록의 불필요한 방 개수 문구를 숨김. *(검증: Unity 컴파일 오류 0,
  EditMode 9/9 통과, 1920×1080 Unity 오프스크린 렌더 3종 확인.)*

- **2026-09-09 — UI·패킷·서버 — 방 만들기/방 목록 낮 테마 재구성과 6자리 방 코드 도입**
  (`feat/room-create-list-ui`). 시안 3장과 낮 테마 컴포넌트 킷에 맞춰 `UI_CreateRoom`(라운드
  3/5·공개 여부 선택기, 입력창 오류 상태), `UI_RoomJoin`(5열 목록, 방 코드 검색, 행 전체가
  버튼), `UI_StartRoomRow`, `UI_RoomPasswordModal`을 다시 씀. 라운드는 와이어에 필드가 없어
  `gameModeIdentifier`에 3/5를 싣기로 함 — 이 값이 `GameStartNotification.SceneIdentifier`로
  나가고 3·5가 `WaitingRoom`·`Ending`과 겹치는 위험은 `ROOM_BROWSER_UI.md` §3.2에 기록.
  방 코드는 서버 담당 허가를 받아 **서버까지 함께** 구현(`RoomSummaryPrefix` 14→18,
  `S2CRoomCreateResponsePacket` 16→20). 그 과정에서 `PACKET_SPEC.md`에 원래 빠져 있던
  `creatorEntityIdentifier`·`hostNickname`·`entityIdentifier` 세 필드를 기록. Esc 처리를 위해
  `UIModal.OnEscape` 가상 훅과 `UIManager.TopModal`을 더하고 입력은 `GameInstance`가 한 곳에서
  읽게 함. (검증: C++ Debug x64 전체 빌드 통과, 서버-DummyClient 실제 왕복으로 방 생성
  `room_code=243098`과 목록 `PacketSize: 48` 확인. **Unity 쪽은 UnityMCP 미연결로 컴파일·
  테스트·Play Mode 모두 미확인.**)
- **2026-09-09 — UI — 로고를 낮·밤 공용으로 바꾸고 크기를 줄임.** 사용자 지적("로고
  크기가 낮 밤일때 계속 달라진다"). 처음에는 캔버스 비율 문제로 보고 `night_logo.png` 를
  2373×791(3:1)로 패딩해 종이 위치를 맞췄으나, 두 잉크를 같은 상자에 겹쳐 보니 **두 그림이
  같은 그림의 변형이 아니라 따로 그린 그림**이었다 — 글자 크기·자간·부제 크기가 모두 달라
  어떤 배율·위치로도 겹치지 않는다. 패딩을 되돌리고(원본 복원) 로고만 밤 그림을 쓰지 않게
  했다(`ConfigureSkin` 의 로고 항목 Night = null). 이제 낮·밤 모두 `Logo_dog_v2` 를 같은
  상자에 그려 전혀 움직이지 않는다. `night_logo.png` 는 참조가 없어 빌드에 안 들어간다.
  함께 로고 상자를 870×290 → **750×250** 으로 줄였다 — 290 일 때 로고 아래끝과 맨 위 간판
  사이가 13px 뿐이었고 이제 53px 이다. `MinCanvasScaleGuard._maxCompensation` 은 1.02 로
  유지했다(올리면 작은 창에서 보정이 로고를 도로 키워 줄인 효과가 사라진다).
  *(검증: 빌더 재실행 성공·Console 0건, Play 모드에서 낮·밤 모두 로고 스프라이트가
  `Logo_dog_v2`·박스 750×250·색 흰색으로 동일함을 확인, 낮·밤 캡처. 빌드·다른 해상도는
  미확인.)*

- **2026-09-09 — UI — 메인 화면 낮/밤 전환을 우상단 버튼에서 "화면 아무 곳이나 클릭"으로
  교체.** 사용자 요청 — 배경 그림이 화려해 우상단 버튼을 찾지 못했다. `DayNightToggleButton`
  을 지우고 화면을 덮는 투명 버튼 `SkinToggleArea` 를 배경 바로 위(자식 1번)에 깔았다.
  간판보다 아래라 간판 클릭은 그대로 원래 동작만 한다. `MainPageSkin` 의 토글 라벨·배경·
  색 6개 필드는 쓰임이 없어져 제거하고 `_toggleArea` 하나로 줄였다.
  *(검증: 재컴파일 에러 0건, 빌더 재실행 성공, Play 모드에서 `EventSystem.RaycastAll` 로
  간판 3곳은 간판이·로고/환영 상자/빈 배경/우상단은 `SkinToggleArea` 가 맨 위임을 확인,
  실제 pointerClick 3회로 낮→밤→낮→밤 전환과 PlayerPrefs 기록 확인, 낮·밤 캡처.
  테스트로 켠 취향값은 지웠다. 빌드·다른 해상도는 미확인.)*

- **2026-09-09 — UI — 메인 화면에 밤 스킨과 간판 두 장을 추가.** 사용자 요청. 화면을
  하나 더 만들지 않고 같은 StartScene 의 그림만 바꾸는 `MainPageSkin` 을 넣고, 오른쪽 위
  토글로 낮/밤을 전환한다(선택은 PlayerPrefs 에 남는다). 꺼져 있던 `RandomJoinButton`·
  `MakersButton` 을 켜 간판이 5장 → 7장이 됐고, "제작진"은 씬 안 `CreditsPanel` 을
  띄운다. 간판이 늘어 기둥을 내리고(-55 → -85) 간격을 좁혔다(106 → 92) — 안 그러면 맨 위
  간판이 로고를 덮는다. 밤 그림 8장과 낮 online/maker 2장을 `Assets/` 로 반입.
  *(검증: 재컴파일·Console 0건, Play 모드에서 낮·밤·제작진 팝업 캡처, 토글과 제작진
  버튼을 실제 onClick 으로 눌러 상태 전환 확인. 빌드는 미확인.)*

- **2026-09-09 — UI — `MinCanvasScaleGuard` 의 플레이 진입 시 NRE 수정.** `OnValidate` 가
  `OnEnable` 보다 먼저 돌면 `_rect` 가 비어 있어 예외가 났다. 캔버스와 같은 방식으로 늦게
  채운다. *(검증: 콘솔을 비우고 다시 플레이 진입, 에러 0건.)*

- **2026-09-09 — 평가 — 아침 평가를 전체 화면 슬라이드쇼에서 마을 한가운데 기둥으로 옮김.**
  사용자 요청. 아침이 시작되면 원점에 `ReviewPillar`가 서고 그 라운드의 그림이 네
  방향으로 걸리며, 그림 앞에서 `E`를 누르면 그 한 점의 평가 카드가 열린다. 자리 순열은
  주제와 같은 씨앗의 결정적 셔플이라 넷이 같은 순서를 보고 라운드마다 바뀐다(익명성).
  `UI_MorningReview`는 한 점짜리 카드로 바뀌고 진행·순서는 `MorningReviewStage`가 쥔다.
  프리팹은 기존 polyperfect 담장 기둥을 `REVIEW_PILLAR`(646)로 새로 등록해 쓴다.
  *(검증: EditMode 473건 통과(신규 `ReviewPillarTests` 6건 포함, 실패 0), Play 모드에서
  1·2라운드를 실제로 돌려 기둥 생성 → 4점 평가 → 라운드 정산 → 기둥·그림 정리까지 관측,
  Console 에러 0건. 두 클라이언트 동시 접속은 미확인.)*

- **2026-09-09 — 환경 — 밤하늘 행성을 완전히 제거.** 사용자 요청. 재질만 비우면 죽은
  필드·메서드가 남으므로 `SkyBodies.ConfigurePlanet/SetPlanet`, `DayNightController` 의
  `_planet*` 필드 5개와 호출부, 프리팹 5줄, 그리고 `Env_SkyBody_Planet.mat` ·
  `Env_Planet_GasGiant.png` 에셋까지 지웠다. 달·별·성운은 그대로.
  *(검증: 재컴파일·Console 0건, 리플렉션으로 필드/메서드 소멸 확인, Play 22시 캡처에서
  원반 2개(해·달)만 남고 행성 자리가 빈 것을 확인.)*

- **2026-09-09 — 검증 — 하늘 시스템을 실제 페이즈 진행과 빌드로 확인, 셰이더 스트립 버그 수정.**
  시각을 박지 않고 12분간 실제로 돌려 Day→Night→Morning→Day 한 바퀴를 관측: 시각이
  페이즈 진행률과 소수점까지 일치, 전환에서 끊김 없음, 크로스페이드가 진행 중인 순간
  (blend 0.74/0.15)까지 포착, Console 에러 0건, 조명 갱신 0.012ms·GC 0B. Windows64 빌드
  2회 모두 에러 0·우리 코드 경고 0. 그 과정에서 `SkyboxBlend` 가 `Shader.Find` 로만
  참조돼 **빌드에서 스트립되던 것**을 발견(에디터만 정상, 빌드에선 컷으로 되돌아감) —
  `Env_SkyboxBlend.mat` 을 만들어 프리팹에 물려 해결, 빌드 바이너리 대조로 확인.
  *(검증: 실제 실행·빌드 2회. 빌드된 exe 실행과 네트워크 진행 경로는 미확인.)*

- **2026-09-09 — 환경 — 해·달에 NASA 사진(LROC 달 지도·SDO 태양)을 입히고 행성·성운
  밤하늘·스카이박스 크로스페이드를 넣음.** `SkyBody` 셰이더에 평면/구면 텍스처 매핑과
  표면 게인, 사전곱 합성 추가(경계 링 제거). 절차적 가스 행성 지도를 만들어 밤에 띄움.
  맑음/구름/폭풍 밤하늘을 성운·소용돌이로 교체(승격 424MB). 새 `SkyboxBlend` 셰이더로
  사진 교체를 2.5초 크로스페이드해 아침 컷을 없앰. *(검증: Console 0건, Play 캡처 —
  정오·지평선 해, 달, 행성, 블렌드 0/0.5/1. 실제 페이즈 진행·날씨 전환 조합·빌드 미확인.)*

- **2026-09-09 — 환경 — 하늘 사진을 낮/밤 2단에서 낮/저녁/밤 3단으로 넓히고 AllSky를 승격.**
  `SkyClock.eSkyPhase`와 `WeatherConfig.DuskSky` 신설, 날씨 10종 중 7종에 노을 하늘을
  물리고 노을·황혼·우주는 비웠다(그 자체가 하나의 하늘). 사진 교체는 크로스페이드가
  아니라 컷이라 두 사진이 가장 비슷한 지점으로 옮겼다 — 저녁 17.4→18.6시, 아침 7.8→6.2시.
  그리고 `Assets/Allsky/`가 무시 폴더라 클론하면 하늘이 전부 Missing이던 것을 고쳤다:
  참조 168파일 446MB를 `ThirdPartyUsed/AllSky/`로 MoveAsset(기존 LFS 규칙에 자동 적용).
  *(검증: 재컴파일 3회·Console 0건, 경계값 확인, 승격 후 참조 27/27 정상, Play 모드 캡처.
  실제 페이즈 진행과 날씨 10종 전수는 미확인. 테스트·빌드 미실행.)*

- **2026-09-09 — 환경 — 하루 하늘 시스템의 밤·일몰을 실제 캡처와 대조해 보정.**
  밤하늘이 검정이던 원인은 `_nightSkyTint`/`_nightExposure`가 절차적 하늘 시절 값이라
  밤 사진에 곱해져 죽인 것 → (0.55,0.60,0.75)·1.0. 일몰에 하늘만 한밤중이던 원인은
  밤 사진이 18.9시에 켜지는데 팔레트는 20.8시까지 일몰이라 별 사진에 주황이 곱해진 것
  → 밤 열쇠 19.8시, `NightSkyStartHour` 19.9시. 노출 후보 4단계를 캡처해 골랐다.
  *(검증: 재컴파일·Console 0건 + Play 모드에서 시각 8지점 고정 카메라 캡처 육안 대조.
  페이즈를 실제로 흘려보낸 확인과 테스트·빌드는 미실행.)*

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


- 2026-09-16 — 기존 서버 6자리 방 코드를 생성 응답과 방 목록/검색 기반 입장 흐름에서
  `RoomSnapshot`까지 보존하고, WaitingRoom 우측 상단에 표시하도록 구현했다. 방 상태 변경
  이후에도 코드를 유지하며 유효하지 않은 코드는 표시하지 않는다. RoomService 회귀 단언을
  추가했고 Runtime/Editor C# 빌드는 오류 0으로 통과했다.

- 2026-09-16 — WaitingRoom 채팅에서 Enter 전송 직후 입력 포커스를 해제하고 캐릭터 입력
  차단도 즉시 복원하도록 변경했다. 빈 메시지의 Enter도 ESC처럼 채팅을 벗어난다.
  Runtime/Editor C# 빌드는 오류 0으로 통과했다.

- 2026-09-16 — WaitingRoom의 평상시 커서를 인게임과 동일한 `Locked + hidden`으로 변경하고,
  플레이어 목록이 열린 동안만 `None + visible`을 사용하도록 수정했다. V 마이크 단축키의
  카메라 시점 전환 차단은 별도 게이트로 분리했다. Runtime/Editor C# 빌드는 오류 0으로
  통과했다.

- 2026-09-16 — WaitingRoom 프리팹과 스크립트에서 하단 게임 시작 버튼을 제거하고,
  StartPad가 사용할 시작 가능 조건과 기존 `StartAsync` 경로는 유지했다. 플레이어 목록이
  열린 상태에서는 Tab뿐 아니라 Esc로도 닫히도록 전역 Esc 처리보다 먼저 연결했다.
  Runtime/Editor C# 빌드는 오류 0으로 통과했다.

- 2026-09-16 — Tab 플레이어 목록이 열린 동안만 커서를 표시하고 카메라 회전을 막도록
  변경했다. 플레이어 행 스크립트와 프리팹의 SkinDown/SkinUp 버튼 및 연결을 제거하고,
  SkinChangePad의 순환 계산은 `UI_WaitingRoom`의 로컬 스킨 상태로 옮겼다. Runtime/Editor
  C# 빌드는 오류 0으로 통과했다.

- 2026-09-16 — WaitingRoom 플레이어 목록을 헤더 클릭 대신 Tab으로 펼치고 접도록 변경했다.
  상단 요약 라벨에 `[Tab]` 안내를 추가하고 채팅 입력 중에는 토글하지 않는다.
  Runtime/Editor C# 빌드는 오류 0으로 통과했다.

- 2026-09-16 — WaitingRoom에서 V로 기존 마이크 음소거를 토글하고, T로 채팅 입력에
  포커스하며 ESC로 빠져나오도록 연결했다. 채팅 중 캐릭터·Pad 입력을 차단하고 대기방의
  V 카메라 토글을 억제했다. 대기방 커서는 항상 숨기며 Runtime/Editor C# 빌드는 오류
  0으로 통과했다.

- 2026-09-16 — 기존 방 나가기 버튼을 숨기고 `RoomLeavePad`로 대체했다. 영역 안에서
  `Q로 나가기`를 안내하며 Q 입력은 기존 `LeaveRequested`와 `LeaveAsync` 경로를 그대로
  사용한다. 수동·자동 배치 설정과 입력 회귀 테스트를 추가했고 Runtime/Editor C# 빌드는
  오류 0으로 통과했다.

- 2026-09-16 — 호스트에게 Ready Pad를 Start Pad로 전환했다. 영역 진입 시 기존 상호작용
  HUD에 `E 키를 눌러 시작`을 표시하며, E 입력은 WaitingRoom의 기존 게임 시작 버튼 이벤트와
  `StartAsync` 경로를 그대로 사용한다. 게스트 Ready Pad 동작은 유지했다. 호스트 입력 테스트를
  추가했고 Runtime/Editor C# 빌드는 오류 0으로 통과했다.

- 2026-09-16 — WaitingRoom에 `SkinChangePad`를 추가했다. 영역 진입 시 기존 상호작용 HUD로
  좌우 화살표 안내를 표시하고, 입력을 기존 WaitingRoom 스킨 버튼 및 서버 요청 경로에
  연결했다. 별도 외형 변경 로직은 추가하지 않았다. Runtime/Editor C# 빌드는 오류 0이며
  상세 Play Mode 검증은 생략했다.

- 2026-09-16 — Ready Pad 준비 판정을 `OnTriggerEnter/Exit` 이벤트 방식에서 매 Update의
  실제 Collider 겹침 검사 방식으로 교체했다. Bounds로 후보를 거른 뒤
  `Physics.ComputePenetration`으로 판정하며, 겹침 상태가 바뀔 때만 준비 요청을 갱신한다.
  Runtime 및 Editor C# 프로젝트 빌드는 오류 0으로 통과했다.

- 2026-09-16 — `WaitingRoomEntryPoint` Inspector에서 Ready Pad의 자동/수동 배치,
  숲 기준 Local Position, Yaw, Terrain 스냅을 선택할 수 있게 했다. 수동 스냅 위치가
  Terrain 밖이면 기존 자동 배치로 fallback한다. 요청에 따라 별도 검증은 생략했다.

- 2026-09-16 — 대기방 개울 숲에 `PF_ReadyPad`를 생성하도록 연결했다. Teleport Pad 외형을
  상속하되 순간이동 기능을 제거하고 Trigger 기반으로 로컬 게스트의 첫 진입/마지막 이탈을
  기존 `SetReadyAsync(true/false)`에 연결했다. 원격 Collider·방장은 제외하고 빠른 경계
  왕복도 최종 상태가 보존되도록 직렬화했다. 테스트 3건을 추가했으며 생성 C#
  Runtime/Editor 빌드는 오류 0. 열린 Unity가 프로젝트를 점유해 Test Runner·Play Mode·
  서버 왕복은 미검증이다.

## 2026-09-16 — 메인 맵 물길과 엄폐물 확장

- 추가 인게임 확인: 실행 중 InGameScene의 MapDressing이 WetlandTerrain을 사용하고 새 엄폐물33개가 생성된 것을 확인. 실제 Cottage 4채의 비트리거 충돌체와 신규 엄폐물 bounds 겹침0. MainMap_water_cover_ingame.png로 전체 통합 배치 렌더 확인. 사용자 Play와 플레이어 카메라는 유지하고 임시 촬영 카메라만 생성/제거했다.

- MainMapWetlandsBuilder / Tools > Main Map > Build Waterways and Dense Cover가 기존 PF_MainVillageNature에서 독립 Wetlands/PF_MainVillageWetlands 및 TerrainData를 생성하고 MapLayoutConfig.EnvironmentPrefab에 연결한다. 기반 프리팹/지형은 보존하며 재실행은 기반 원본에서 결정적으로 다시 만든다.
- 4개 굽이치는 개울(중심선 합계 약 216.5m), 수면 y=0.52m, 얕은 하상과 흙 강둑. 기존 Synty 물 ShaderGraph/청록 재질을 복제하고 유속 표현을 0.12로 조정했다. 실제 유체 시뮬레이션이나 물살에 의한 캐릭터 힘은 없다.
- 단단한 엄폐물 33개(바위/석벽/통나무)와 충돌 없는 물가 식생/작은 돌 420개 추가. 큰 엄폐물은 약 1.9~2.6m, 통나무는 1.35m. 원래 생성 식생 중 물에 잠기거나 횡단 출구를 막는 것만 파생 프리팹에서 제거.
- 기존 집/광장/랜드마크/쉼터 및 연결길을 피한다. 개울별 3개 횡단 구간은 양쪽 7m에 고정 장애물을 비워 둔다.
- 검증: Unity C# 컴파일 오류 검색 0. 단독 Play Mode 실제 CharacterController(높이1.8/반경0.35/경사45도) 스크립트 이동으로 양방향 물길 횡단 24/24, 엄폐물 Collider.Raycast 33/33 차단, 집 연결길 신규 엄폐물 침범0/기존 길 높이 변화0, 누락 스크립트0/로컬 ThirdParty 참조0. 실제 무기 발사/온라인 판정/FPS는 미검증.
- Art/references/MainMap_water_cover.png(전체), MainMap_water_cover_close.png(Play Mode 물가) 렌더 확인. 임시 검증 씬 종료 후 InGameScene 복귀 dirty=false.
- 기반 맵을 MainMapNatureBuilder/MainMapDetailBuilder로 다시 만들거나 고친 뒤에는 Wetlands 메뉴도 다시 실행해야 새 연결과 물길이 유지된다. 물가 수동 편집은 재생성 시 덮인다.

- 2026-09-15 — 평가 페이즈가 시작되면 해당 라운드 그림 최대 4개를 목록 UI로 자동 표시하고,
  기존 제출 버튼 표현을 복제한 좌우 버튼으로 이동하도록 변경했다. 제출값 복원·다음 미평가
  그림 이동·전시장 선택 인덱스 재진입을 연결했다. Editor/Development Build의 F3 평가 카드
  토글은 기존 평가 목록만 읽고 어떠한 그림이나 전시장도 생성하지 않는다. UI 회귀 테스트
  2건을 작성했으며 생성
  C# Runtime/Editor 프로젝트 빌드는 오류 0으로 통과했다. Unity Test Runner와 Play Mode는
  프로젝트를 점유 중인 다른 Editor 인스턴스 때문에 실행하지 못했다.

- 2026-09-15 — 평가 후보 필터를 생성 경계와 소유권 잠금 경계에서 이중 검증하도록 보강했다.
  정식 이젤이 생성한 그림에만 라운드를 부여하고, 평가 목록은 현재 라운드·실제 참가자·
  창작자당 한 점만 허용한다. 중복 시 네트워크 캔버스가 연결된 작품을 우선하고 ID로
  결정성을 보장한다. 필터 회귀 테스트를 추가했다. 로컬 NuGet 설정 접근 승인이 거절되어
  생성 csproj 기반 컴파일 검증은 실행하지 못했다.

- 2026-09-15 — `PaintingEasel.ParticipatesInMatch`로 정식 게임 이젤과 자유 연습용
  이젤을 구분했다. 라운드 종료·완성 그림 생성·새 라운드 캔버스 준비·솔로 더미 채색은
  정식 이젤만 처리한다. 동일 소유자 이젤이 중복되어도 한 점만 생성하도록 생성 직후
  소유자 집합도 갱신한다. 요청에 따라 테스트와 빌드는 생략했다.

- 2026-09-15 — Dawn과 EvaluateResult 종료 뒤 현재 그림을 파괴하지 않고 라운드별로
  비활성 보관하도록 변경. `PaintingArchive`와 읽기 전용 재전시 API를 추가하고, 과거 그림을
  활성 전시해도 현재 라운드 평가·생성·네트워크 매칭에서 제외되게 했다. 새 라운드 캔버스의
  네트워크 스트로크 사본도 초기화한다. 평가 기둥은 현재 라운드 그림 최대 4개를 하단에만
  배치하고 상단은 장식으로 유지한다. 4개 제한 전에 현재 라운드를 고르도록 게시 순서를
  바로잡아 집의 현재 그림에 이동 호출이 누락되던 회귀도 수정했다. 회귀 테스트는 작성했으나
  요청에 따라 실행·빌드는 생략했다.

- 2026-09-15 — 스킨 교체 오판 수정. 해석기가 "모른다"와 "기본 캐릭터다"를 같은 값으로
  돌려줘, 방 명단이 비는 순간 원격 캐릭터가 기본 캐릭터로 갈아끼워졌다. TryForEntity·
  ShouldReplace 로 분리하고 호출부 두 곳을 바꿨다. 테스트 추가, EditMode 533개 0 실패.

- 2026-09-15 — 대기방에 화판·거울 복구. CreekForestLoungeBootstrap 호출이 인게임에만
  있어 개울 숲을 대기방으로 옮길 때 빠졌다. DevWaitingRoomStage 에서 숲을 세운 뒤 부른다.

- 2026-09-15 — 술래잡기 보강: 은신처4/집측면 돌담40개, 양쪽 탈출 공간과 경사 개선.
  Play CC 탈출8/8·시선차단4/4·주동선침범0 확인. 실제 추격 밸런스 미검증.

- 2026-09-15 — 대기방 카메라를 커서 표시·잠금 및 버튼 상태와 관계없이 마우스 이동에
  반응하도록 변경. 우클릭 홀드 방식은 제거하고 기존 UI 커서를 유지한다. 대기방에도
  저장된 키 바인딩·마우스 감도·FOV를 연결했다.

- 2026-09-14 — 인게임 HUD 프로토타입 v2. Overcooked 2·Among Us·Party Animals·
  Passpartout 2의 정보 밀도와 물리 UI 방식을 참고해 대형 카드 스택을 제거하고,
  상단 문장/단일 경보 리본/화구 팔레트/잠금장치 QTE로 재설계. HTML·5개 PNG·README 갱신.

- 2026-09-14 — 인게임 OnGUI HUD를 실제 Unity Play Mode 화면과 대조해 개선 프로토타입 제작.
  `Art/UI/Prototypes/InGameHUD/`에 상태 전환 HTML, 1920×1080 낮/밤/아침 PNG,
  1280×720·2560×1440 검증 렌더를 추가. 런타임 C#/프리팹은 미변경.








- 2026-09-15 — 방 코드 입장 동작 수정 두 건. 6자리 코드를 거르지 않고 바로 입장하도록
  바꾸고(공개방은 목록에 있어 조회 경로를 안 탔다), JoinRoom 의 취소 토큰을 조회
  핸들러 finally 가 Dispose 하던 문제를 고쳤다. 실 서버·빌드본 입장 확인.

- 2026-09-14 — 방 입장을 6자리 코드 전용으로 되돌림. 방 번호는 연속 값이라 찍어서
  남의 방에 들어갈 수 있어 입장 수단에서 제외한다.

- 2026-09-14 — 방 참가 화면 숫자 입력이 방 번호도 받도록 확장. 6자리는 코드 조회(1024)를
  먼저 하고, 실패하거나 6자리가 아니면 RoomIdentifier 로 바로 입장한다.

- 2026-09-14 — 퇴장 후 시계 probe 무한 전송 수정. HostAuthoritySession 이 Room.Exited 를
  구독해 월드·시간축을 비운다. 2601 은 방 브로드캐스트라 나간 사람에게 오지 않는 것이
  원인. 테스트 2개 추가, EditMode 532개 0 실패.

- 2026-09-14 — 방 코드 입장 구현. 1024/1025 코덱·RoomService.FindRoomByCodeAsync 추가하고
  목록에서 못 찾은 코드를 서버에 조회해 입장한다. PACKET_SPEC 에 1024/1025 기재.
  PasswordRequired 면 비밀번호 창을 연다. 골든 3개 추가, EditMode 530개 0 실패.

- 2026-09-14 — 방 스킨으로 캐릭터 선택. CharacterSkinCatalog·RoomCharacterResolver 추가하고
  로컬·권위 actor·원격 표시·인게임이 같은 표를 보게 묶었다. 0 돼지/1 강아지/2 고양이/
  3 병아리/4 토끼. 대기실 UI 를 이름 표시와 순환 선택으로 교체. EditMode 7개 통과.

- 2026-09-14 — 개울 숲을 대기방으로 연결. WaitingRoomScene EntryPoint 에
  WillowCreekLayout 을 물려 `PF_CreekWaitingRoom` 을 세우고, 큐브 바닥/메인 맵 장식은
  개울이 섰을 때 건너뛴다. 스폰을 원점 링에서 지형 탐색으로 교체 — 고정 링은 네 자리 중
  둘이 33도 개울 둑과 66도 바위 더미 위였다. 권위 actor 스폰 자리도 같은 함수로 묶었다.
  에디터 실측으로 네 슬롯 경사 4.5~15.2도·물 위 1.0~1.3m 확인. Play/네트워크 미검증.

- 2026-09-14 — 대기실 캐릭터를 인게임과 일치시킴(100 UnityChan -> 107 PF_PigPlayer).
  두 씬이 각자 캐릭터를 들고 있어 어긋나 있었다. CC 규격·부품 동일해 무대 영향 없음.

- 2026-09-14 — 메인 집 문틈 제거, DoorLock E 상호작용과 양개문 연동,
  문짝 충돌 추가. Play 네 방향 닫힘/열림/재닫힘 이동 검사 및 프롬프트 확인.

- 2026-09-14 — 후속 주택 수정: 계단/높은 데크/난간 제거, 건물과 실내를1.2m 내려
  지면 진입 구조로 변경. 크림 외벽/돌 기단/평평한 현관 테라스, 네 집 공통 적용.
  Play CC 네 집 왕복/착지 및 Console0 확인.

- 2026-09-14 — 메인 맵 공용 확장 주택: 기존 Cabin 바닥 면적 약1.7배, 세이지 지붕,
  현관 차양/꽃 상자/테라스 좌석, 가구 재배치. 카탈로그641을 네 집에 공통 적용.
  지하 House 때문에 메인 집 생성이 생략되는 검사 수정. Play 네 집 생성 및 CC 출입 왕복,
  슬롯/참조/Console 확인. 네트워크/빌드 미실시.

- 2026-09-14 — 대기방 산 에셋 교체 — 기존 POLYGON Nature 산24/바위40 및 숲 절벽 재질 재사용.
  생성 산 메시를 제거하고 정상 투명벽/복귀/낮 유지. Play Mode 충돌·이탈 차단·렌더 확인.

- 2026-09-14 — 대기방 산 — 다단 사면/서로 다른 능선/기슭·바위 색으로 형태 개선,
  정상에만 64개 투명 충돌벽 추가. Play Mode 정상 이탈 차단 360방향 raycast/16방향 이동 검증.

- 2026-09-13 — 사용자 롤백 요청 — 투명벽/추가 외곽 풍경을 취소하고 이전 산맥 복원.
  추락 복귀와 고정 낮은 유지. 프리팹 구성/컴파일 확인, Play Mode 재검증은 미실시.

- 2026-09-13 — 대기방 후속 변경 — 투명벽 4개와 외곽 숲/바위 60개·낮은 산 풍경,
  추락 시 중앙 평지 복귀(낙하/넉백 초기화). Play Mode 추락 3곳 착지, 경계360/이동16 확인.

- 2026-09-13 — 작은 개울 숲 대기방 — 식생 표시 안정화, 투명벽을 충돌 산맥으로 교체,
  카메라 영역별 고정 낮 조명. 최종 프리팹 연결 및 Play Mode 왕복/360방향 경계/
  16방향 캐릭터 차단/자정 렌더/메인 환경 복원 확인. 빌드·멀티플레이 미검증.

- 2026-09-11 — 환경/이동 — InGameScene 개울 경로에 확장 맵 연결, 복귀 좌표 수정.
  초기 바닥 검사 전 Physics.SyncTransforms 추가. Play Mode 왕복/접지/상호작용 검색 검증.

- 2026-09-11 — 환경 — 120×120m `PF_WillowVillage` 제작: 연속 바닥/외곽 충돌,
  가구 포함 주택 4채, 전용 넓은 입구 메시. Nature 의존성115개를 GUID 유지하여 ThirdPartyUsed로 이동.
  Editor 지면/경계/주택 진입 및 렌더 검증 완료. 실제 Play Mode/성능 미검증, 기존 메인 씬 보존.

- 2026-09-11 — 환경 — POLYGON Nature 레퍼런스 기반 `PF_WillowCreek`와 선택형 낮 조명 프리팹 제작.
  기존 씬/코드는 보존. Editor 렌더·누락 참조·지면 raycast 검증, Play Mode/성능 미검증.


이 저장소에서 일어난 **실질적 변경**을 시간순으로 짧게 남깁니다. 최신 항목이 위입니다.
자세한 맥락과 검증 내역은 `HANDOFF.md`, 현재 상태는 `CURRENT_STATE.md`에 있습니다.

한 줄 형식: `날짜 — 영역 — 무엇을 왜 (검증 여부)`

> 프로토타입 시절(팀 저장소 이전)의 로그는 `Archive/Prototype/Dev/DEV_LOG.md`에
> 보존돼 있습니다. 그 로그의 파일 경로는 이 저장소에 적용되지 않습니다.

---

- **2026-09-13 — UI/Settings — 명세 기반 설정 UI와 실제 적용 경로 구현 진행.**
  `feat/settings-ui`에서 상태/저장, 화면·품질·오디오·Vivox·카메라·채팅 표시 필터,
  InputAction 19행 리바인딩, 문화재돌봄체와 프리팹 7종 빌더를 추가했다.
  *(검증: 런타임/에디터 C# 컴파일 오류 0, InputAction JSON 구조 확인. Unity import·빌더·Play Mode는 미실행.)*

- **2026-09-12 — Drawing/Client — 기존 서버 계약에 클라이언트 연동.** 서버 코드는 변경하지
  않고, 2800을 편집 권한의 기준으로 연결했다. 서버가 송신자를 제외하는 2101/2103은
  로컬 송신 성공 시 반영하고 다른 참가자의 알림은 서버 원장 순서로 적용한다. online Day
  종료 snapshot → Painting → 2400/2401 연결과 정확한 creator 매핑도 복구했다.
  *(검증: Unity 6000.3.22f1 batch C# 컴파일 및 WireCheck 통과.)*

- **2026-09-10 — UI — 비밀번호 모달 외곽만 확대하도록 정정.** 18차에는 창과 Content가
  함께 커져 여백 비율이 바뀌지 않았다. 창은 960×648로 유지하되 Content 실제 크기를
  확대 전 약 630×388로 복원해 제목·입력창·버튼은 그대로 두고 프레임 여백만 늘렸다.
  상단 자물쇠도 양피지 경계 안으로 내렸다. *(검증: Unity 재생성, EditMode 3/3,
  Game View 실측, Console 오류 0.)*

- **2026-09-10 — UI — 목록 하단 동선·제목 정렬과 비밀번호 모달 크기 보정.** 목록 뒤로
  버튼을 게시판 왼쪽 아래로 옮기고 표와 38.2px 간격을 확보했다. 열 머리말과 행의 방
  제목은 모두 가운데 정렬했으며, 비밀번호 창은 내부 상대 배치를 유지한 채 1920×1080
  기준 960×648로 확대했다. *(검증: Unity 프리팹 재생성, 컴파일·Console 오류 0,
  EditMode 3/3, 2560×1440 Game View 실측.)*

- **2026-09-10 — UI — 생성 폼·목록 상하 정렬 보정.** 생성 머리말을 제목 쪽으로 내리고
  네 필드를 제목과 버튼 사이에 균등 배치했으며 버튼을 올려 하단 종이 여백을 확보했다.
  네 설정 컨트롤은 공통 `x=0.32~0.96` 슬롯을 써 폭을 통일했다. 목록 머리말도 내리고
  표를 위로 올린 뒤 확보된 하단에 뒤로 버튼을 넣었다. *(검증: Unity 프리팹 재생성,
  컴파일·Console 오류 0, EditMode 3/3, 2560×1440 Game View 화면·Rect 실측.)*

- **2026-09-10 — UI — Room Browser 실행 피드백 2차 보정.** 생성 창을 1056×950.4로
  확대하면서 글자 크기는 유지했고, 방 이름·비밀번호 입력칸만 6% 줄여 종이 여백을
  확보했다. 생성·입장 비밀번호는 입력 단계에서 ASCII 영문/숫자 외 문자를 거부한다.
  목록 머리말은 `게임 참가`로 바꾸고, 빈 목록 안내를 표 본문 중앙의 42px 굵은 글씨로
  확대했다. *(검증: Unity 컴파일 오류 0, EditMode 3/3, Play Mode 화면·Rect 실측.)*

- **2026-09-10 — UI — Room Browser 실행 피드백 보정.** 생성 창을 892.8×820.8로 키우고
  생성/뒤로 버튼을 나란히 배치, Esc도 뒤로 동작하게 했다. 선택기 화살표는 42×42와
  중심 pivot으로 확대·정렬. 목록 초기 로딩 성공/뒤로 가기 때 메인 busy 상태를 해제해
  `방 목록을 불러오는 중...`과 전체 버튼 비활성이 남는 버그를 수정했다. *(검증: Unity
  컴파일 오류 0, EditMode 2/2, Play Mode에서 Esc 닫기 및 busy 버튼 false→true 실측.)*

- **2026-09-10 — UI — Room Browser v3 정정본을 최신 develop 상태에 재적용.** 첨부 원본
  시안 3장을 최종 기준으로 등록하고, KCC 간판체 전용 동적 TMP 폰트, 방 생성 filled
  컨트롤·단일 버튼, 선이 보이는 5열×5행 목록, 큰 상태 pill·외부 스크롤 레일,
  830×570 비밀번호 모달과 60% 딤을 프리팹에 반영. 6개 fixture를 열 때 첫 5행 대신
  2~6행이 보이던 다음 프레임 레이아웃 문제도 수정했다. *(검증: Unity 컴파일 오류 0,
  EditMode `RoomBrowserUIPrefabTests` 2/2 통과, 2560×1440 Game View에서 생성·5/6행 목록·
  비밀번호 모달 확인. Canvas 기준 1920×1080.)*

- **2026-09-10 — 맵 — 마을 아래(y -300)에 대기 마당을 만들고 텔레포트로 연결.** 사용자 요청
  ("맵 아래에 대기방, 누구나 그릴 수 있는 화판 4개, 사방이 산, 스킨 바꾸는 거울 4개,
  테스트용 텔레포트"). 마당 전체를 프리팹 한 장(`PF_WaitingYard`)으로 만들고
  `WaitingYardBootstrap` 이 마을 지하에 놓습니다 — 형상은 프리팹, 값은 `WaitingYardConfig`,
  조립은 `Tools > Waiting Yard > 대기 마당 프리팹 다시 만들기` 입니다
  (PREFAB_AUTHORING_RULES 2-1/2-2). 구성: 바닥, 산 14개(마을과 같은 실측 스케일 방식),
  화판 4개, 거울 4개, 승강장. **거울은 `SkinId`(서버 값)가 아니라 로컬 외형만 바꿉니다** —
  스킨 번호와 캐릭터 프리팹을 잇는 규약이 아직 없어서, 캐릭터를 새로 만들지 않고
  `CharacterRig.VisualRoot` 아래 외형 계층만 교체하고 `CharacterRig.Rebind` 로 참조를
  다시 겁니다(프리팹을 다시 만들면 PlayerInteractor·카메라·네트워크 연결을 전부 다시
  걸어야 합니다). 화판은 `PaintingEasel._freeDraw` 를 새로 만들어 페이즈·소유권 검사를
  건너뜁니다(마을 이젤은 기본 false 그대로). 승강장(`TeleportPad`)은 **임시**이며
  `InGameEntryPoint._buildWaitingYard` 로 끌 수 있습니다.
  *(검증: 컴파일 0건. 빈 씬 인스턴스화에서 누락 스크립트·머티리얼 0건. InGameSandbox
  Play Mode 에서 마을 승강장 → 마당 도착 → 마당을 20.8m 가로질러 걷기 → 산이 22.5m 에서
  막는 것 → 화판 4개 전부 그리기 가능 → 거울 4개로 고양이·강아지·토끼·병아리 교체 →
  돌아가는 승강장으로 마을 복귀까지 전부 확인. 실제 키 입력(E)이 아니라 코드로
  Interact() 를 호출해 검증했습니다.)*

- **2026-09-09 — 맵 — 마을 오두막 4채에 실내 가구를 넣음.** 사용자 요청("맵에 내가 직접
  들어갈 수 있는 집을 만들어 줘, 인테리어까지"). 들어가는 것 자체는 이미 되어 있었다 —
  `HouseDoorSplitter` 가 오두막 2종을 `Enterable = true` 로 처리해 문 구멍·벽 안쪽 면·
  기둥 위 바닥과 계단이 다 있었고, `Interior` 컨테이너에 점광원 하나만 있고 **가구가 0개**
  였다. 그 빈 곳을 채웠다. 새 에디터 도구 `CottageInteriorBuilder`
  (`Tools > Third Party > 7. 오두막 실내 가구 배치`)가 배치를 소유한다 — 손으로 끌어다
  놓으면 `HouseDoorSplitter.SplitAll` 이 `Interior` 를 지울 때 같이 사라지기 때문이다.
  가구는 polyperfect `Fantasy_M` 목재 계열 18종을 `ThirdPartyUsed` 로 반출해 썼다
  (`Furniture_M` 현대 가구는 흰색이라 통나무집에서 튀어 되돌렸고, 이 팩의 Fireplace 3종은
  전부 야외 모닥불이라 촛대·샹들리에로 대체했다). Small 은 처음 배치에서 보행 면적이
  2.4m2 로 줄어 문 앞에서 갇혔고, 침대를 뒷벽에 눕히고 가구를 12→10점으로 줄여 4.7m2 로
  넓혔다. *(검증: 프리뷰 씬에서 벽 관통·천장 관통·가구 겹침·문 앞 통로 침범 자동 검사
  0건, 실제 플레이어 캡슐(r0.30 h1.65)로 문 통과와 보행 가능 영역 flood fill 확인,
  실내 렌더 캡처, `InGameSandbox` Play Mode 에서 실제 캐릭터로 걸어 보기.)*
  **Play Mode 에서 기존 문제를 하나 찾았다 — Small 오두막은 실제로는 못 들어간다.**
  Big 은 문 밖에서 방 끝까지 걸어 들어가지는데, Small 은 문 통과 폭이 캐릭터 지름 0.60m
  대비 0.75~0.80m 뿐인 자리에 0.25m 높은 문턱이 겹쳐 `stepOffset` 0.50 이나 경사
  콜라이더로도 못 넘는다. 가구와 무관한 형상 문제다. 사용자 결정으로
  `DrawingSliceBootstrap.CottageVariants` 를 **네 채 모두 `COTTAGE_CABIN_BIG`** 으로 바꿨다
  (집에 들어가는 것이 밤 규칙의 전제라 절반이 못 들어가면 규칙이 성립하지 않는다).
  Small 프리팹과 그 실내는 남겨 뒀다 — 충돌만 고치면 되돌릴 수 있다.

- **2026-09-10 — UI — 방 생성·방 목록·비밀방 비밀번호 모달을 첨부 시안에 맞게 보정.**
  Unity MCP로 빌더를 실행해 프리팹을 직접 갱신. 투명 여백 Sprite 크롭, 잔존 자식 제거,
  중복 화살표 제거, 5행 목록/상태 칩/잠금/스크롤/외부 뒤로 가기 배치를 적용하고 정상
  목록의 불필요한 방 개수 문구를 숨김. *(검증: Unity 컴파일 오류 0,
  EditMode 9/9 통과, 1920×1080 Unity 오프스크린 렌더 3종 확인.)*

- **2026-09-09 — UI·패킷·서버 — 방 만들기/방 목록 낮 테마 재구성과 6자리 방 코드 도입**
  (`feat/room-create-list-ui`). 시안 3장과 낮 테마 컴포넌트 킷에 맞춰 `UI_CreateRoom`(라운드
  3/5·공개 여부 선택기, 입력창 오류 상태), `UI_RoomJoin`(5열 목록, 방 코드 검색, 행 전체가
  버튼), `UI_StartRoomRow`, `UI_RoomPasswordModal`을 다시 씀. 라운드는 와이어에 필드가 없어
  `gameModeIdentifier`에 3/5를 싣기로 함 — 이 값이 `GameStartNotification.SceneIdentifier`로
  나가고 3·5가 `WaitingRoom`·`Ending`과 겹치는 위험은 `ROOM_BROWSER_UI.md` §3.2에 기록.
  방 코드는 서버 담당 허가를 받아 **서버까지 함께** 구현(`RoomSummaryPrefix` 14→18,
  `S2CRoomCreateResponsePacket` 16→20). 그 과정에서 `PACKET_SPEC.md`에 원래 빠져 있던
  `creatorEntityIdentifier`·`hostNickname`·`entityIdentifier` 세 필드를 기록. Esc 처리를 위해
  `UIModal.OnEscape` 가상 훅과 `UIManager.TopModal`을 더하고 입력은 `GameInstance`가 한 곳에서
  읽게 함. (검증: C++ Debug x64 전체 빌드 통과, 서버-DummyClient 실제 왕복으로 방 생성
  `room_code=243098`과 목록 `PacketSize: 48` 확인. **Unity 쪽은 UnityMCP 미연결로 컴파일·
  테스트·Play Mode 모두 미확인.**)
- **2026-09-09 — UI — 로고를 낮·밤 공용으로 바꾸고 크기를 줄임.** 사용자 지적("로고
  크기가 낮 밤일때 계속 달라진다"). 처음에는 캔버스 비율 문제로 보고 `night_logo.png` 를
  2373×791(3:1)로 패딩해 종이 위치를 맞췄으나, 두 잉크를 같은 상자에 겹쳐 보니 **두 그림이
  같은 그림의 변형이 아니라 따로 그린 그림**이었다 — 글자 크기·자간·부제 크기가 모두 달라
  어떤 배율·위치로도 겹치지 않는다. 패딩을 되돌리고(원본 복원) 로고만 밤 그림을 쓰지 않게
  했다(`ConfigureSkin` 의 로고 항목 Night = null). 이제 낮·밤 모두 `Logo_dog_v2` 를 같은
  상자에 그려 전혀 움직이지 않는다. `night_logo.png` 는 참조가 없어 빌드에 안 들어간다.
  함께 로고 상자를 870×290 → **750×250** 으로 줄였다 — 290 일 때 로고 아래끝과 맨 위 간판
  사이가 13px 뿐이었고 이제 53px 이다. `MinCanvasScaleGuard._maxCompensation` 은 1.02 로
  유지했다(올리면 작은 창에서 보정이 로고를 도로 키워 줄인 효과가 사라진다).
  *(검증: 빌더 재실행 성공·Console 0건, Play 모드에서 낮·밤 모두 로고 스프라이트가
  `Logo_dog_v2`·박스 750×250·색 흰색으로 동일함을 확인, 낮·밤 캡처. 빌드·다른 해상도는
  미확인.)*

- **2026-09-09 — UI — 메인 화면 낮/밤 전환을 우상단 버튼에서 "화면 아무 곳이나 클릭"으로
  교체.** 사용자 요청 — 배경 그림이 화려해 우상단 버튼을 찾지 못했다. `DayNightToggleButton`
  을 지우고 화면을 덮는 투명 버튼 `SkinToggleArea` 를 배경 바로 위(자식 1번)에 깔았다.
  간판보다 아래라 간판 클릭은 그대로 원래 동작만 한다. `MainPageSkin` 의 토글 라벨·배경·
  색 6개 필드는 쓰임이 없어져 제거하고 `_toggleArea` 하나로 줄였다.
  *(검증: 재컴파일 에러 0건, 빌더 재실행 성공, Play 모드에서 `EventSystem.RaycastAll` 로
  간판 3곳은 간판이·로고/환영 상자/빈 배경/우상단은 `SkinToggleArea` 가 맨 위임을 확인,
  실제 pointerClick 3회로 낮→밤→낮→밤 전환과 PlayerPrefs 기록 확인, 낮·밤 캡처.
  테스트로 켠 취향값은 지웠다. 빌드·다른 해상도는 미확인.)*

- **2026-09-09 — UI — 메인 화면에 밤 스킨과 간판 두 장을 추가.** 사용자 요청. 화면을
  하나 더 만들지 않고 같은 StartScene 의 그림만 바꾸는 `MainPageSkin` 을 넣고, 오른쪽 위
  토글로 낮/밤을 전환한다(선택은 PlayerPrefs 에 남는다). 꺼져 있던 `RandomJoinButton`·
  `MakersButton` 을 켜 간판이 5장 → 7장이 됐고, "제작진"은 씬 안 `CreditsPanel` 을
  띄운다. 간판이 늘어 기둥을 내리고(-55 → -85) 간격을 좁혔다(106 → 92) — 안 그러면 맨 위
  간판이 로고를 덮는다. 밤 그림 8장과 낮 online/maker 2장을 `Assets/` 로 반입.
  *(검증: 재컴파일·Console 0건, Play 모드에서 낮·밤·제작진 팝업 캡처, 토글과 제작진
  버튼을 실제 onClick 으로 눌러 상태 전환 확인. 빌드는 미확인.)*

- **2026-09-09 — UI — `MinCanvasScaleGuard` 의 플레이 진입 시 NRE 수정.** `OnValidate` 가
  `OnEnable` 보다 먼저 돌면 `_rect` 가 비어 있어 예외가 났다. 캔버스와 같은 방식으로 늦게
  채운다. *(검증: 콘솔을 비우고 다시 플레이 진입, 에러 0건.)*

- **2026-09-09 — 평가 — 아침 평가를 전체 화면 슬라이드쇼에서 마을 한가운데 기둥으로 옮김.**
  사용자 요청. 아침이 시작되면 원점에 `ReviewPillar`가 서고 그 라운드의 그림이 네
  방향으로 걸리며, 그림 앞에서 `E`를 누르면 그 한 점의 평가 카드가 열린다. 자리 순열은
  주제와 같은 씨앗의 결정적 셔플이라 넷이 같은 순서를 보고 라운드마다 바뀐다(익명성).
  `UI_MorningReview`는 한 점짜리 카드로 바뀌고 진행·순서는 `MorningReviewStage`가 쥔다.
  프리팹은 기존 polyperfect 담장 기둥을 `REVIEW_PILLAR`(646)로 새로 등록해 쓴다.
  *(검증: EditMode 473건 통과(신규 `ReviewPillarTests` 6건 포함, 실패 0), Play 모드에서
  1·2라운드를 실제로 돌려 기둥 생성 → 4점 평가 → 라운드 정산 → 기둥·그림 정리까지 관측,
  Console 에러 0건. 두 클라이언트 동시 접속은 미확인.)*

- **2026-09-09 — 환경 — 밤하늘 행성을 완전히 제거.** 사용자 요청. 재질만 비우면 죽은
  필드·메서드가 남으므로 `SkyBodies.ConfigurePlanet/SetPlanet`, `DayNightController` 의
  `_planet*` 필드 5개와 호출부, 프리팹 5줄, 그리고 `Env_SkyBody_Planet.mat` ·
  `Env_Planet_GasGiant.png` 에셋까지 지웠다. 달·별·성운은 그대로.
  *(검증: 재컴파일·Console 0건, 리플렉션으로 필드/메서드 소멸 확인, Play 22시 캡처에서
  원반 2개(해·달)만 남고 행성 자리가 빈 것을 확인.)*

- **2026-09-09 — 검증 — 하늘 시스템을 실제 페이즈 진행과 빌드로 확인, 셰이더 스트립 버그 수정.**
  시각을 박지 않고 12분간 실제로 돌려 Day→Night→Morning→Day 한 바퀴를 관측: 시각이
  페이즈 진행률과 소수점까지 일치, 전환에서 끊김 없음, 크로스페이드가 진행 중인 순간
  (blend 0.74/0.15)까지 포착, Console 에러 0건, 조명 갱신 0.012ms·GC 0B. Windows64 빌드
  2회 모두 에러 0·우리 코드 경고 0. 그 과정에서 `SkyboxBlend` 가 `Shader.Find` 로만
  참조돼 **빌드에서 스트립되던 것**을 발견(에디터만 정상, 빌드에선 컷으로 되돌아감) —
  `Env_SkyboxBlend.mat` 을 만들어 프리팹에 물려 해결, 빌드 바이너리 대조로 확인.
  *(검증: 실제 실행·빌드 2회. 빌드된 exe 실행과 네트워크 진행 경로는 미확인.)*

- **2026-09-09 — 환경 — 해·달에 NASA 사진(LROC 달 지도·SDO 태양)을 입히고 행성·성운
  밤하늘·스카이박스 크로스페이드를 넣음.** `SkyBody` 셰이더에 평면/구면 텍스처 매핑과
  표면 게인, 사전곱 합성 추가(경계 링 제거). 절차적 가스 행성 지도를 만들어 밤에 띄움.
  맑음/구름/폭풍 밤하늘을 성운·소용돌이로 교체(승격 424MB). 새 `SkyboxBlend` 셰이더로
  사진 교체를 2.5초 크로스페이드해 아침 컷을 없앰. *(검증: Console 0건, Play 캡처 —
  정오·지평선 해, 달, 행성, 블렌드 0/0.5/1. 실제 페이즈 진행·날씨 전환 조합·빌드 미확인.)*

- **2026-09-09 — 환경 — 하늘 사진을 낮/밤 2단에서 낮/저녁/밤 3단으로 넓히고 AllSky를 승격.**
  `SkyClock.eSkyPhase`와 `WeatherConfig.DuskSky` 신설, 날씨 10종 중 7종에 노을 하늘을
  물리고 노을·황혼·우주는 비웠다(그 자체가 하나의 하늘). 사진 교체는 크로스페이드가
  아니라 컷이라 두 사진이 가장 비슷한 지점으로 옮겼다 — 저녁 17.4→18.6시, 아침 7.8→6.2시.
  그리고 `Assets/Allsky/`가 무시 폴더라 클론하면 하늘이 전부 Missing이던 것을 고쳤다:
  참조 168파일 446MB를 `ThirdPartyUsed/AllSky/`로 MoveAsset(기존 LFS 규칙에 자동 적용).
  *(검증: 재컴파일 3회·Console 0건, 경계값 확인, 승격 후 참조 27/27 정상, Play 모드 캡처.
  실제 페이즈 진행과 날씨 10종 전수는 미확인. 테스트·빌드 미실행.)*

- **2026-09-09 — 환경 — 하루 하늘 시스템의 밤·일몰을 실제 캡처와 대조해 보정.**
  밤하늘이 검정이던 원인은 `_nightSkyTint`/`_nightExposure`가 절차적 하늘 시절 값이라
  밤 사진에 곱해져 죽인 것 → (0.55,0.60,0.75)·1.0. 일몰에 하늘만 한밤중이던 원인은
  밤 사진이 18.9시에 켜지는데 팔레트는 20.8시까지 일몰이라 별 사진에 주황이 곱해진 것
  → 밤 열쇠 19.8시, `NightSkyStartHour` 19.9시. 노출 후보 4단계를 캡처해 골랐다.
  *(검증: 재컴파일·Console 0건 + Play 모드에서 시각 8지점 고정 카메라 캡처 육안 대조.
  페이즈를 실제로 흘려보낸 확인과 테스트·빌드는 미실행.)*

## 2026-09

- **2026-09-08 — 플레이어/애니메이션 — PigRig 5종 공통 Bat/Gun 모드와 번호 기반 상태 전략 추가.**
  Club(604)은 UnityChanRPG IDLE/공격을 5종 Generic 리그로 베이크한 Bat 변형과 오른손 소켓을,
  Pistol(605)은 각 모델 기본 컨트롤러에서 공격만 Gunplay로 바꾼 Gun 변형을 사용하며
  좌클릭 발사/타격과 공격 트리거를 결합했다.
  *(검증: 임시 Unity 에셋 생성 성공, 런타임 C# 오류·경고 0, 에디터 오류 0·기존 경고 2,
  에셋 참조 정적 검증. 본 프로젝트 Test Runner/Play Mode는 미실행.)*

- **2026-09-08 — 네트워크/프로토콜 — 패킷 ID를 1000/100 단위 분류와 C2H/H2C 표기로 통일.**
  Chat/Voice `800~806`, InGame `2000~2712`로 서버·클라이언트·명세·테스트를 동기화하고,
  서버 기준 Object/StateEffect 뒤에 클라이언트 전용 ID를 이어 붙여 payload 충돌을 없앴다.
  *(검증: WireCheck 145 assertions, C++ Debug Server 빌드, HostAuthorityRoomTests 통과.
  Unity Play Mode/E2E는 미실행.)*

- **2026-09-08 — 통합 — develop 우선으로 UI·캐릭터·JobQueue 변경 병합.**
  `GameInstance`의 필수 `ProjectConfig` 조립과 develop의 Room Job 단일 writer를 유지했다.
  게임 시작 capability 검증·`StartHostAuthority`·UDP epoch 정리·9103 전송은 같은 Room Job
  내부로 합쳐 호스트 권위 기능과 퇴장·준비 경합 방지를 함께 보존했다.
  *(검증: 서버 Debug x64 빌드, HostAuthorityRoomTests, 클라이언트 런타임·에디터 컴파일,
  호스트 권위 회귀 137 tests 통과. Unity 2클라이언트 E2E는 미실행.)*

- **2026-09-08 — 호스트 권위/수명 — 게스트 퇴장 actor를 Runner에서도 즉시 등록 해제.**
  TCP Room 명단에서 나간 Entity를 snapshot 목록만이 아니라 `HostWorldRunner`, 브리지 actor
  표와 원격 GameObject에서도 같은 프레임에 제거한다. 나간 캐릭터가 3103에 계속 포함돼
  `state_rejected → silent → stalled`로 이어지던 경로를 차단했다.
  *(검증: C# 런타임 오류 0, 에디터 기존 경고 2·오류 0, 관련 회귀 137 tests 통과.
  실제 Unity 2클라이언트 퇴장 E2E는 미실행.)*

- **2026-09-08 — 문서 — CharacterController 접지 유실과 3000틱 동기화 중단 상세화.**
  `CollisionFlags.Below`와 읽기 전용 `isGrounded`의 차이, 두 번의 Move 사이에서 접지가
  사라지는 순서, 기존·수정 코드, 내부 Y 속도가 서버 `-1000` 제한에 걸리는 계산과 회귀
  테스트, 방 생성·입장부터 `malformed → silent → stalled` 및 종료 후 context reject까지의
  실제 로그 타임라인을 별도 트러블슈팅 문서에 정리했다.
  *(문서 검증: 현재 `CharacterMotor`, `PredictiveCharacterMotor`, `UdpService` 및 테스트와 대조.)*

- **2026-09-08 — 호스트 권위/물리 — 3000틱 수직 속도 발산과 snapshot stall 보정.**
  수평 CharacterController Move 전 접지를 보존해 바닥 위 중력 누적을 막고, 실제 낙하는
  50m/s 종단속도로 제한했다. 9106 이후 시계 probe를 중단하며 서버 malformed 로그에는
  실패한 host tick·Entity·필드를 출력한다.
  *(검증: C# 런타임 오류 0, 에디터 기존 경고 2·오류 0, 회귀 136 tests, C++ Debug 빌드와
  HostAuthorityRoomTests 통과. Unity 2클라이언트 3000틱 이상 체감은 미실행.)*

- **2026-09-08 — 네트워크/진단 — 서버 재시작 뒤 UDP 자동 복구와 호스트 권위 로그 추가.**
  Windows UDP 10054를 연결 종료가 아닌 일시 datagram 유실로 처리해 같은 포트의 서버가
  돌아오면 기존 소켓으로 입력·snapshot 송수신을 재개한다. 서버에는 전용 로그 채널과
  패킷 거부·socket/relay 실패·input/snapshot silence 진단을 추가하고 트러블슈팅 문서를
  새 폴더에 정리했다.
  *(검증: C# 런타임 오류 0, 에디터 기존 경고 2·오류 0, 회귀 133 tests, C++ Debug 빌드,
  Release-next HostAuthorityRoomTests 통과. 새 Release 서버 교체와 Unity 2클라이언트 체감은
  미실행.)*

- **2026-09-08 — 호스트 권위/UDP — 누락된 호스트 시계 relay와 미래 입력 포화 방지.**
  서버와 클라이언트에 9111→9112→9113→9114 왕복을 연결해 게스트 tick을 실제 Unity 호스트의
  완료 tick으로 재보정한다. 최근 3104 ACK보다 입력을 최대 12틱까지만 앞세워 응답 유실이나
  호스트 프레임 지연이 256칸 입력 버퍼 포화와 이후 조작 거절로 이어지지 않게 했다.
  *(검증: C# 런타임 오류 0, 에디터 기존 경고 2·오류 0, 회귀 132 tests, WireCheck 145개
  단언, C++ Debug 전체 빌드와 HostAuthorityRoomTests 통과. 새 서버 바이너리의 실제 Unity
  2클라이언트 UDP 왕복은 재시작 없이 미실행.)*

- **2026-09-08 — 호스트 권위/방 상태 — 명단 epoch 재시작 예외와 준비 표시 유실 보정.**
  같은 프레임에 `9103→9105`가 이어질 때 지연 파괴 중인 Runner를 다시 추가해 `null`이 되던
  경로를 제거하고, Runner·로컬 actor를 epoch마다 재설정해 재사용한다. 명단보다 먼저 받은
  준비 알림은 보류했다가 참가 알림에 병합해 상대 화면의 준비 상태가 남도록 했다.
  *(검증: C# 런타임 경고/오류 0, 에디터 기존 경고 2·오류 0, 회귀 130 tests 통과.
  Release `DummyClient2` 2소켓 준비 응답·상대 알림 E2E 통과. 실제 Unity 2클라이언트
  Play Mode 재검증은 필요.)*

- **2026-09-08 — 호스트 권위 — 로컬 이동 Animator의 지연·떨림 제거.**
  로컬 Animator를 원격 상태·권위 tick writer에서 분리하고 매 렌더 프레임 입력을 단일
  writer로 즉시 적용한다. 1인칭에서 Renderer를 숨겨도 로컬 뼈 갱신이 컬링되지 않게 했다.
  예측/권위 모터의 수평→수직 충돌 순서를 맞추고 reconcile 직전 실제 VisualRoot 위치를
  이어 그려 30Hz 확정마다 발생하던 로컬 위치 톱니 떨림도 막았다.
  *(검증: C# 런타임 컴파일 경고/오류 0, 에디터 기존 경고 2·오류 0, 회귀 124 tests 통과.
  실제 Play Mode 체감 검증은 필요.)*

- **2026-09-08 — 문서 — 호스트 권위 이동·점프 동기화 트러블슈팅 작성.**
  게스트 로컬 Animator 정지, yaw 불일치, 입력 edge 유실, 부족한 snapshot 버퍼, 접지 Y 외삽,
  중복 충돌체를 원인별로 정리하고 수동 재현·완료 판정과 증상별 진단 순서를 남겼다.
  *(문서 검증: 구현 커밋 `5b618c5`와 관련 회귀 테스트 124개 결과 대조.)*

- **2026-09-08 — 호스트 권위 — 게스트 걷기·이동 방향 회전과 점프 입력·표시 동기화 보정.**
  게스트 예측 캐릭터가 Animator를 직접 갱신하고, 카메라 고정 설정이 아니면 권위/예측 모터가
  모두 이동 방향을 바라보게 했다. 같은 tick 뒤쪽에 들어온 점프 edge는 다음 명령까지 보존하며,
  30Hz snapshot 버퍼 확장과 접지 Y 외삽 차단으로 점프 중 순간이동·Terrain 끼임 경로를 줄였다.
  권위 전환 때 남던 표시 충돌체도 함께 제거한다.
  *(검증: C# 런타임/에디터 컴파일 오류 0, 관련 회귀 124 tests 통과. 실제 2클라이언트
  Play Mode 체감 검증은 미실행.)*

- **2026-09-07 — 네트워크/인게임 — 미등록이던 7061 게임 생명주기 알림 수신 복구.**
  서버의 기존 7060~7063 계약을 명세와 클라이언트 ID·DTO·codec·TCP registry에 반영하고,
  현재 world의 새 lifecycle revision만 세션 상태로 적용하도록 했다. 이제 25바이트 7061을
  `Unhandled packet`으로 건너뛰지 않는다.
  *(검증: C# 런타임/에디터 MSBuild 성공, WireCheck 145 assertions, 호스트 회귀 110 tests,
  C++ Release HostAuthorityRoomTests 통과. 실제 2클라이언트 Play Mode는 미실행.)*

- **2026-09-07 — 호스트 권위 — 호스트 로컬 입력 지연과 게스트의 원격 플레이어 관통 보정.**
  호스트 명령을 권위 Runner의 다음 tick에 즉시 넣고 서버 loopback은 기존 입력 버퍼에서
  중복 제거합니다. 게스트는 원격 캐릭터의 최신 확정 위치에 충돌 캡슐을 두고 시각 모델만
  보간해, 로컬 예측이 상대를 관통한 뒤 snapshot에서 되돌아오는 현상을 막습니다.
  *(검증: C# 런타임/에디터 MSBuild 성공, 호스트 회귀 105 tests. 실제 2클라이언트
  Play Mode 체감 검증은 미실행.)*

- **2026-09-07 — 호스트 권위 — 같은 방 참가자의 웨이팅룸 이동과 인게임 전환 연결.**
  서버가 Waiting 상태에서도 `9103/9105` 권위 세션을 열고 명단 변경마다 epoch를 갱신하며,
  `DevWaitingRoomStage`가 3101 입력·Unity 호스트 물리·3104 확정 snapshot을 사용합니다.
  GameStart는 웨이팅룸 UDP를 비운 뒤 새 인게임 context로 교체합니다.
  *(검증: C# 런타임 MSBuild 경고/오류 0, 호스트 회귀 104 tests, C++ Release
  HostAuthorityRoomTests 통과. 실제 2클라이언트 E2E는 미실행.)*

- **2026-09-07 — 호스트 권위 — 인게임 이동을 3101 입력 relay와 Unity 호스트 물리로 연결.**
  C++ 서버가 actor/host/WorldContext를 검증해 3101→3102, 3103→3104로 중계하고,
  `HostAuthorityWorldBridge`가 방 참가자를 한 물리 월드에서 시뮬레이션해 확정 snapshot을
  보냅니다. 구형 3003/3004 실행 경로는 registry·엔트리·서버 dispatch에서 제거했고,
  capability를 연결 직후 협상하도록 바꿨습니다. 공통 상호작용 ID도 양쪽 `7000~7002`로
  통일했으며 패킷/핸들러에 신뢰 경계와 epoch/중복 처리 주석을 추가했습니다.
  *(검증: C# 런타임/에디터 MSBuild 성공, WireCheck 137 assertions, 호스트 회귀 104 tests,
  C++ Debug x64 전체 빌드 및 HostAuthorityRoomTests 통과. Play Mode/E2E는 UPM IPC 실패로 미실행.)*

- **2026-09-07 - 전투 - 기절을 한 방 판정에서 누적 게이지로 전환 (`feat/stun-gauge`).**
  기획서 §4.1의 "일정 횟수 이상 공격 성공 시 기절"을 수치로 옮겼습니다. 가득 100,
  기절 해제 후 50에서 재시작, 초당 1 감소, 맨손 10 / 방망이·권총 15 / 스턴건류 100.
  `WeaponDefinition.StunImpact` 기본값이 100이라 기존 항목의 동작은 바뀌지 않습니다.
  맨손 값은 명중 판정이 없어 아직 연결되지 않았습니다.
  *(검증: Roslyn 컴파일 런타임 275 / 에디터 35 소스 경고 0, 게이지 규칙 단언 25개 통과.
  **Unity Test Runner·Play Mode 미실행.**)*

- **2026-09-07 - 아이템 - 시야 방해 효과(연막탄·섬광탄) 추가 (`feat/item-effects`).**
  ITM-014 대응으로 `WeaponDefinition`에 시야 수치 3개(기본값 0)를 넣고, 섬광은 기존
  피격 통로에, 연막은 폭발 처리에 연결했습니다. 회복 규칙은 UnityEngine 비의존
  상태기계로 분리했습니다. 기획서 §4.2에 있으나 에셋에
  누락돼 있던 연막탄(C)·섬광탄(C)을 카탈로그에 추가해 실제로 동작하게 했습니다
  (수치는 초기값). 드래프트·러버밴딩(ITM-001/002/016)은 확률표 미정이라
  착수하지 않았습니다.
  *(검증: Roslyn 컴파일 런타임 274 / 에디터 34 소스 경고 0, 회복 규칙 단언 17개 통과.
  **Unity Test Runner·Play Mode 미실행.**)*
- **2026-09-07 — 네트워크/인게임 — 권위 제어 ID를 표준안 `9101~9107`로 원복하고
  이동 더미를 엔트리 포인트에서 비활성화.** 월드 명령 `7011~7016`은 유지했으며,
  8바이트 헤더 범위·루프백 호스트·테스트·`PACKET_SPEC.md`를 함께 변경했습니다.
  `InGameEntryPoint`에서는 고래/고양이 생성 호출만 주석 처리하고 구현은 보존했습니다.
  *(검증: WireCheck 전체 및 Host Authority 137개 단언 통과. Unity/서버 연동 미실행.)*

- **2026-09-07 — 잠금장치·QTE — 문 해제 QTE와 Toast 큐 신규 구현
  (`feat/door-lock-qte`).** `Features/Security/` 슬라이스를 새로 만들어 자물쇠(5초)·
  도어락(3초)·탈옥(3초 x 3회) QTE를 한 상태기계로 처리하고, CLI-009 Toast 큐·병합을
  붙여 다중 침입 경보 유실을 없앴습니다. 키 시퀀스 생성 주체는 호스트/서버로 합의해
  교체 지점(`QteChallengeService`)만 열어 두고 임시 로컬 발급자를 씁니다. 문에 파괴
  상태·내구도는 두지 않았습니다(기획 확정). 기존 `HouseDoor` 연출은 손대지 않았습니다.
  상호작용 흐름은 기획 확정에 맞춰 접근 → 선택(QTE / 억지로 열기) → 결과이며,
  QTE 실패는 선택 단계로 복귀하고 성공은 경보 없이 통과합니다. 억지로 열기는 잠금 종류별로 자물쇠 1초·도어락 2초입니다.
  *(검증: Unity 비의존 로직을 dotnet으로 컴파일해 단언 85개 실행, 전부 통과.
  **Unity 컴파일·Play Mode·Test Runner는 미실행** — UnityMCP 연결 불가.)*
- **2026-09-07 - 그림 - 운반·절도·배치를 원장 기반으로 전환 (`feat/painting-ledger`).**
  소유권과 집 배치의 진실을 씬 오브젝트 참조에서 `PaintingLedger`(uint ID)로 옮기고,
  집기·놓기·절도 홀드를 요청/확정 구조로 분리했습니다(ITM-019). 점수 귀속은 현재
  위치가 아니라 마지막 유효 집을 따르며(CHS-007), 경쟁 요청은 한 명에게만 성공합니다.
  `Painting`의 기존 속성은 원장 파생값으로 남겨 호출부를 깨지 않았습니다.
  운반 감속 수치는 기존 동작(30% 감소)을 유지했고 CHS-008과의 불일치는 기획 확인 대상입니다.
  *(검증: Roslyn 컴파일 런타임 278 / 에디터 34 소스 경고 0, 원장 규칙 단언 44개 통과.
  **Unity Test Runner·Play Mode 미실행.**)*

- **2026-09-07 — 캐릭터 — 5종을 콘셉트 시트와 수치 대조해 형태·비율·색을 전면 보정.**
  시트와 렌더를 같은 높이로 리사이즈해 목을 검출하고 머리·몸 비율을 재는 방식으로
  네 가지를 고쳤다. (1) 5종이 같은 얼굴이던 문제 — 눈 좌표를 손으로 적지 않고
  `FACE_LAYOUT` 비율에서 계산, 곡면 위에 눕히는 `head_point` 신설. (2) 주둥이가
  "붙인 공"으로 보이던 문제 — `ellipsoid`가 셰이딩을 강제로 부드럽게 칠하던 것이 원인.
  (3) 귀·모자 — Pig 귀가 머리 옆면 판이었고 Cat·Bunny 챙이 모자 안에 파묻혀 있었다.
  (4) 두상·몸 비율 — 종별 `HEAD_EXPONENT`/`HEAD_SCALE`/`BODY_SCALE` 도입.
  Dog 몸통 평균폭이 시트 .309 대비 .440 이었던 것이 .308 로 맞았다.
  *(검증: 4방향 + Walk 렌더, FBX 5종 전수 통과. Unity Play Mode 는 미실행.)*
- **2026-09-07 — 리깅 — 늘어진 귀 고정 방식을 좌표 박스에서 정점 그룹으로 교체.**
  Dog 귀를 시트 길이(z 1.57~0.66)로 늘리자 `rigid_boxes` 범위가 팔과 겹쳐 어떤
  임계값으로도 가를 수 없게 됐다. 만들 때 `__head_rigid` 정점 그룹으로 표시하고
  `bind_weights(rigid_group=...)`가 그대로 읽는다. `rigid_boxes`·`HANGING_EARS` 제거.
  `BODY_SCALE` 도입에 맞춰 `scaled_bones(lateral)`로 본 좌표도 함께 축소.
  *(검증: 5종 Walk 프레임 렌더에서 전단·지연 없음.)*
- **2026-09-07 — 아트 — 미리보기 렌더 설정 오류로 팔레트를 두 번 오진.**
  Blender 4부터 기본 뷰 트랜스폼이 AgX 라 채도가 눌려 병아리 노랑이 카키로 보였다.
  `Standard`로 바꾸고 노출(900/450 → 560/280)·스페큘러(0.5 → 0.10)를 잡은 뒤에야
  비교가 가능해졌고, 실제로 틀린 값은 `orange`·`pink`·`teal`·`burgundy` 넷과
  Dog 털에 옷 색(`cream2`)을 쓴 것 하나였다.

- **2026-09-07 — 캐릭터 — 콘셉트 시트 5종을 실루엣 로프트 방식으로 재제작하고 Unity 반입.**
  타원체 적층 방식이 측면에서 계속 무너져 `Tools/Blender/silhouette_loft.py`(정면·측면 외곽선
  동시 입력)를 신설. 5종 정점 4.2k~5.9k / 18본 / 6클립. 프리팹·컨트롤러·마스크·카탈로그
  등록까지 완료. 방법은 `Docs/CONCEPT_SHEET_MODELING.md`에 문서화.
  *(검증: 4방향 렌더 + Play Mode 진입. 클립 전환·보폭·성능은 미검증 — HANDOFF 참고.)*
- **2026-09-07 — 검증 — UnityMCP로 런타임 검증 수행, 문서 오류 2건 수정.**
  EditMode 테스트 189개 실행(4개 실패 — 헤더 규격 2건, 이동 로직 2건),
  Play Mode에서 Start→Lobby→WaitingRoom→InGame→Ending 전 구간 전이 성공(에러 0건),
  Windows64 개발 빌드 실행. 문서의 "8바이트 헤더" 단정과 "AppFlowManager가 씬 전이를
  담당"이 사실과 달라 수정. **`PACKET_SPEC.md`와 코드의 헤더 규격 불일치는 팀 결정 필요.**
  *(검증: 실제 실행. 서버 미기동이라 사용자 흐름·동기화는 여전히 미확인.)*
- **2026-09-07 — 캐릭터 아트 — 콘셉트 시트 기반 Dog/Cat/Chick/Bunny/Pig 5종의 신규
  경량 메시·18본 리그·FBX 제작.** 기존 Bunny/BlackCat 메시 재사용 없음. 공통 체형
  1차 시안은 폐기하고 Dog V2 기준의 종별 독립 실루엣과 부드러운 스킨 셰이딩으로 재제작.
  각 FBX에 Walk/Idle/Carry/Draw/HoldItem/PickUp 6액션 포함.
  *(검증: Blender 5.1 재임포트 및 정지/걷기 렌더. Unity Play Mode는 미실행.)*
- **2026-09-07 — 에셋 — 신규 임포트 팩 5종(622MB)을 `ThirdParty/` 아래로 이동 완료.**
  `Client/.gitignore`에 원본·목적지 양쪽 규칙 추가, `ThirdPartyPackRelocator` 이동
  목록에 5건 등록(`asset_store` 껍데기 제거 포함) 후 Unity에서 실행.
  Dry Run 성공 5/실패 0, 본 실행 후 Console 에러 0건, 고아 `.meta` 0건, GUID 유지.
  *(검증: Unity Console + 파일시스템 + `git check-ignore`. 빌드·테스트는 미실행.)*
- **2026-09-07 — 문서 — 루트에 있던 `AGENTS.md`/`CLAUDE.md`/`ProjectDocs/`를 `Client/`
  아래로 이동.** `Client/AGENTS.md`, `Client/CLAUDE.md`, `Client/Docs/Project/`.
  두 진입점 문서를 클라이언트 범위로 재작성(서버 규칙은 `Server/AGENTS.md` 포인터로 축소).
  본문 경로와 상대 링크 전면 갱신, 저장소 루트는 무변경으로 복구.
- **2026-09-07 — 문서 — 프로토타입 워크스페이스의 에이전트 지침과 `Client/Docs/Project/`를 이
  저장소로 이관.** 루트 `AGENTS.md`/`CLAUDE.md` 신규 작성, `Client/Docs/Project/` 신설(Design·
  Technical·Templates 이관, Dev 3종 신규 작성, 프로토타입 문서는 `Archive/Prototype/`에
  배너 붙여 보존), `Client/Docs/PROJECT_STRUCTURE.md`를 실제 `Assets/Game/` 구조로 교체.
  바이너리(.docx·이미지·SourceModels 98MB 중 대부분)는 이관하지 않음.
  *(검증: 파일 시스템 확인만. Unity·서버 미실행.)*
- **2026-09-07 — 문서 — 위 이관 결과 재검증 및 사실 오류 6건 수정.** 아카이브 무결성
  (줄 수 대조), 원문 동일성(`cmp`), 상대 링크 전수 검사(깨짐 0건), 씬↔진입점 GUID 대조
  (7/7)를 수행. 서드파티 커밋 정책(`ThirdPartyUsed/`), Fusion 파일 수(5→6),
  `FusionSceneLoader` 성격, Unity 다운그레이드 미확인 주장, Start 씬 진입점,
  빌드 등록 씬·테스트 개수를 수정. 상세는 `HANDOFF.md`.
  *(검증: 정적 확인만. 여전히 Unity·서버 미실행.)*
# 2026-09-15 — 같은 그림의 광장→집→평가 이동

- 온라인 낮 종료의 Canvas 복제를 제거하고 실제 CanvasFrame/Canvas 및
  NetworkCanvasBinding을 `Painting`으로 넘겼다.
- 집에서는 같은 그림을 밤 보강·사보타주 대상으로 쓰고, 아침에는 같은 인스턴스를 평가
  기둥 표시 override로 옮긴다. 평가 중 2409 위치 덮어쓰기·재집기·운반 자세를 차단했다.
- 다음 낮 빈 캔버스 바인딩 복구와 2900 평가 종료 정리를 연결하고 EditMode 테스트 2개를
  추가했다. Unity 런타임/Editor 어셈블리 컴파일 및 domain reload 성공. Test Runner와
  Play Mode/멀티플레이는 미실행.
2026-09-16: 인게임 ESC 메뉴 프리팹/설정 재사용/로컬 입력 차단/방 퇴장 연결 구현. 런타임·Editor 코드 컴파일과 프리팹 참조 검사 완료, Play Mode·서버 검증 미실행.
2026-09-16: 인게임 메뉴 Resources 폴더 메타데이터 누락 수정, 에디터 재임포트/로드 확인 도구와 Resources 경로 회귀 검사 추가. 실제 Unity 실행 미검증.

2026-09-16: Unity 로그로 설치 프리팹의 잘못된 fileID와 재임포트 도구의 잘못된 GUID/줄바꿈 확인 및 수정. 수정 후 PrefabImporter 정상 임포트 확인.
2026-09-17: `MorningReviewStage.Dispose()`가 평가 카드를 UIManager에서 해제하고 파괴하도록 수정. 카드 생성은 등록 성공 후 필드에 확정하고 실패 시 부분 등록과 GameObject를 정리해, 재매치의 중복 등록 및 후속 null 바인딩 예외를 차단. Runtime C# 빌드 오류 0, Unity Play Mode 미검증.

- 2026-09-17: 서버 2302 최종 평가 점수 TCP 수신 연결. 서버 Rank 엔딩 반영 및 회귀 테스트 추가. 데스매치 2303 전송은 미연결.

# 2026-09-17 — Ultimate Game Music Collection 서드파티 규칙대로 정리

- Asset Store 기본 경로(`Assets/Ultimate Game Music Collection/`, wav 505개 5.1GB)로 풀린
  음악 팩을 `Tools > Third Party` 이동 도구(`AssetDatabase.MoveAsset`)로
  `Assets/ThirdParty/Ultimate Game Music Collection/` 으로 내렸다. GUID 유지 확인.
- `.gitignore` 에 `ThirdParty/` 경로와 최상위 재임포트 방어 경로를 등록했다. 참조는
  씬·프리팹·`AudioCatalog` 전체에서 0건이라 끊긴 것은 없다.
  *(검증: Dry Run 실패 0 → 이동 후 클립 505개 재확인, Console 에러 0. Play Mode 미실행.)*
- 같은 팩에서 6곡을 골라 화면·페이즈별 배경음악을 붙였다. `eBgmId` 번호 6개와
  `AudioCatalog` 연결, 그리고 `App/Runtime/Audio/` 의 `BgmPlan`(매핑)·`BgmDirector`(씬·
  페이즈 관찰) 두 파일이 전부다 — 재생 배선(`AudioManager.PlayBgm`, `AudioRoot`
  크로스페이드)은 이미 있었고 부르는 곳이 없었을 뿐이다. 씬 에셋과 `PhaseController` 는
  건드리지 않았다.
  *(검증: `BgmPlanTests` 6/6, Play Mode 로 StartScene 실제 재생 확인. 대기방·인게임·
  엔딩은 서버 세션이 필요해 못 들어봤다.)*
- 메인 화면 낮·밤 스킨에 곡을 짝으로 붙였다. `START_MENU`(100) 는 이름만
  `START_MENU_DAY` 로 바꾸고 밤은 `START_MENU_NIGHT = 102` 로 받았다(번호 재배치 금지).
  밤 스킨은 로비까지 따라가고, 대기방·인게임·엔딩에는 번지지 않는다.
  *(검증: `BgmPlanTests` 9/9, Play Mode 에서 `MainPageSkin.Toggle()` 로 낮↔밤 양방향
  전환과 크로스페이드를 실제로 확인.)*

# 2026-09-17 — 페이즈 전환 컷신

- 노을을 페이즈 안에서 사이로 옮기고(낮 09~16 / 밤 21~26 / 아침 06~07.5), 그 사이를
  `PhaseTransitionCutscene` 이 3.5초에 지나간다. 자정 팔레트 열쇠를 더해 밤 한가운데가
  가장 어둡다.
- 온라인은 컷신을 띄운 뒤 2.6초에 TransitionReady 를 보낸다 — 서버의 5초 상한이 전환
  시작부터 돌기 때문에 컷신 끝까지 미루면 여유가 1.5초뿐이다.
  *(검증: `SkyClockTests` 7개 포함 19/19 통과, InGameSandbox 오프라인 전환 스크린샷 확인.
  온라인 매치 미검증.)*
- 컷신에서 멀미가 난다는 피드백을 받아 카메라 왕복 회전을 걷어냈다. 검은 화면 뒤에서
  시점을 컷하고, 보이는 동안에는 카메라가 완전히 멈춰 있다.
  *(검증: 고정 구간 15초 간격 두 표본이 소수점 셋째 자리까지 동일. 끝에서 원래 각도로
  복귀하는 것까지 타임라인으로 확인.)*

- **2026-09-18 — WaitingRoom 채팅창 아트 교체.** `UI_RoomChat`에 v8 목재/종이 9-slice
  프레임을 조립하고, 지정한 `room_row_paper_blank` 입력 배경과 갈색 전송 버튼·어두운
  메시지 색을 적용했다. 프리팹 참조 정적 검사 통과, Play Mode는 미검증.
- 2026-09-21: `UI_DayStatus` 오늘의 주제 카드를 상단 중앙에서 우측 상단으로 이동했다. 우상단 앵커와 좌상단 피벗을 사용해 우측 26px, 상단 16px 여백으로 배치했다.
- **2026-09-21 — 엔딩 UI — 결과 화면 이동 버튼을 전달받은 이미지로 교체.**
  엔딩 전용 `UI/Ending/Textures`에 두 PNG를 배치하고, 대기방 버튼 위·메인화면 버튼 아래의
  우측 하단 세로 구성으로 변경했다. 기존 클릭/Enter 동작은 유지했으며 투명 여백은 렌더 UV로
  제외했다. 후속 피드백으로 두 버튼 표시 크기를 75%로 축소했다.
  *(검증: Runtime/Editor Roslyn 컴파일 성공, 에셋 해시·GUID·diff 검사 통과.
  Play Mode/실제 씬 전환 미검증.)*
## 2026-09-21 — 밤 UI 배경 밝기 하향

- `UI_DayStatus.ApplyBackgrounds`가 밤 배경 텍스처를 선택할 때 배경 `RawImage` 네 개에 65% 밝기를 적용하도록 변경했다.
- `UI_TimeTransition`은 전환의 시작 또는 도착 페이즈가 밤이면 `change-time-background`만 65% 밝기로 표시한다.
- `dotnet build Assembly-CSharp.csproj --no-restore`: 성공, 오류 0, 기존 경고 6.
## 2026-09-22 — 평가 결과 화면 닫기와 재진입

- 마지막 그림으로 넘기는 순간 닫기 버튼과 ESC를 활성화하고 A/D/ESC 안내를 표시했다. 닫은 뒤 평가대 E 입력으로 선택한 그림부터 결과 화면을 다시 열도록 연결했다. C# 빌드 성공, Play Mode 미검증.
- 후속 수정: 키 안내의 표시 위치를 결과 패널에서 공용 `UI_InteractionPrompt`로 옮겼다.

## 2026-09-22 — Humanoid 아이템 플레이 테스트

- Humanoid 5종의 실제 이동·아이템 플레이 테스트 씬을 InGameSandbox 기반으로 추가했다.
  구현 아이템 7종 배치와 오프라인 전용 G 버리기·낮 사용을 허용한다.

## 2026-09-22 — 평가하기 점수 표기

- 점수 라벨의 `숫자 점` 공백을 제거해 프리팹과 런타임 모두 `N점`으로 표시한다.

## 2026-09-22 — 밤 주제 제목 위치

- `UI_DayStatus`의 밤 주제 제목 좌표를 `(56.3, -74.1)`로 조정했다.

## 2026-12-09 — 입력 배치 시각 추적 보강

- `PlayerInputStream`에서 배치가 UDP 전송 경로에 제출될 때 `sendQueued`, `UdpTransport`에서 소켓 API 호출 직전에 `socketSend`를 기록한다. 기존 `sent`는 소켓 API 완료 시각이며, 이미 기록 중인 틱별 `created`와 함께 생성부터 소켓 완료까지 비교할 수 있다.
- 현재 서버 설정은 시뮬레이션 60Hz, 입력 송신 30Hz다. 배치 간격 33.33ms는 기본 입력 리드 2틱(33.33ms)과 같다. 실제 게스트 로그의 nextLead는 재측정 중 대부분 3틱, 일부 4틱이었다(RTT 보정 포함).
- 기존 84개 생성 후 미송신 Held 틱 중 Jump 최초 송신 요청과 250ms 이내인 경우는 2개(Entity 4)였다. 이후 새 계측을 포함한 4인 F10 재실행 결과는 아래 측정 항목에 기록했다.
- 추가 대조: 기존 `run-1209073722`의 게스트 `created` UTC와 호스트 `fallback` UTC를 Entity/InputTick으로 매칭했다. Δ=확정−생성으로 보면 미관측 84틱 모두 확정 전에 생성됐다. 생성 여유는 3~55ms, Backfill 61틱은 3~31ms, 일반 23틱은 13~55ms였다. 80/84틱은 33.3ms 이내, 22/84틱은 16.7ms 이내였다. 생성 뒤 마감까지의 짧은 여유는 확인되지만 송신주기 대기와 프레임 지연은 아직 분리되지 않는다.
## 2026-12-09 — 송신 예정 시각과 실제 제출 측정

- `created` trace에 생성 순간 다음 주기 배치 예정까지 남은 시간(`periodicDueInMs`)을 기록하고, 주기/Jump 제출 사유, `sendQueued`, `socketSend`, `sent`, ACK에 의한 `removedBeforeSend`, 이력 초과 제거를 추가 기록했다.
- 창 모드 4인 인게임 F10 재측정 206.7906초 완료(run-1209085507). F10 직접 시작, 204/204 호스트 집중 창, 60.002Hz. 네 trace 정상 종료, 로그 드롭 0.
- 미관측 Held 91개 중 81개 생성, 10개 미생성. 생성된 81개는 모두 호스트 확정 1~30ms 전 생성. 78개는 주기 예정 시각이 확정 전/동시였고 3개는 확정 후 예정이었다. 81개 모두 확정 전 배치 제출 기록이 없고, 모두 첫 송신 요청 전에 ACK로 이력에서 제거됐다(호스트 확정 후 1~41ms).
- 실제 입력률 99.05%(36,867/37,221)로 선행 실행 98.91%, 99.07%와 비슷했다. 78개는 Update/ACK 처리 타이밍 지연에 부합하지만, 초 단위 Update 요약만으로 개별 렌더 프레임 히치 여부는 분리되지 않는다.
## 2026-12-09 — ACK 선제 이력 제거 실험

- 순서 확인: 호스트 `ResolveTick(N)` 완료 후 `LastResolvedTick=N`이 snapshot에 기록되고, 게스트 `WorldSnapshotService`가 snapshot 값을 `MarkResolved`에 전달한다. ACK가 확정 진행 tick보다 앞서는 오류는 확인되지 않았다.
- 미송신 history를 ACK 후 첫 batch 제출까지 보존하는 실험을 같은 4인 206.7906초 F10 조건으로 실행했다(run-1209091946). Held unseen 91→11이었지만 보존된 77개가 모두 stale 거절됐다. 실제 Held는 347→343, 실제 입력률은 99.05%→99.06%로 거의 변하지 않았다. unseen 감소는 late 관측으로의 이동이므로 변경을 되돌렸다.
- 실험 실행 최대 호스트 프레임 시간은 99.7ms로 직전 59.0ms와 달랐다. 4틱 차이를 개선 효과로 단정하지 않는다. 입력 이력 제거 정책은 원래대로 복구했고 송신 타이밍 계측은 유지한다.
- 로그 검증 보충: 실험 실행 네 TSV 모두 `closed=0`, dropped 0으로 저장 완료. 단, 테스트 변경이 호스트 로컬 입력 stream에도 적용되어 host trace에 `ackDeferredUnsent` 424,597건(약 61MB)이 발생했다. 이 진단 부하가 프레임 타이밍에 영향을 줬을 수 있으므로 Held 347→343의 차이는 개선 효과로 해석하지 않는다. 77건의 stale rejection 분류는 개별 입력 로그에서 확인했다. 실험 변경은 되돌리고 baseline runtime을 재컴파일했다.
## 2026-12-09 — 입력 지표 분모와 틱 종료

- 루트 `SSKETCH_INPUT_METRICS.md`에서 12,407 호스트 틱과 37,221 입력 슬롯을 분리 표기하고 기존 98.91% 지표의 분모를 명시했다.
- F10 종료를 호스트 틱 범위로 검증한 별도 창 모드 측정은 12,407틱 × 게스트 3명이며 실제 입력 98.97%, Held 0.99%, Neutral 0.03%였다(run-1209110410).
## 2026-12-09 — 송신 예약 프레임 경계 보정

- `PlayerInputStream.Publish`가 예정 시각을 다음 프레임으로 넘길 가능성이 있는 경우에만 정기 batch를 현재 프레임에 제출하도록 했다. 평균 배치 간격은 33.6ms로 유지됐다.
- 동일 호스트 틱 범위 12,407개에서 입력 적용은 98.97%→99.04%, Held 미관측은 99→57, Held fallback 전체는 370→354였다. 일부 미관측 감소는 늦은 입력으로 관측된 것이므로 반복 비교가 필요하다. 결과는 `SSKETCH_INPUT_METRICS.md`에 기록했다.
## 2026-12-09 — RejectedStale 원인 분리

- 호스트 stale 합계는 유지하면서 fallback 후 첫 지각 도착, 중복 재전송, 추적 범위 밖 미분류 stale을 별도 계측한다. 4인 F10 측정에서 게스트별 204개 요약 창은 11,461 = 175 + 11,286 + 0으로 분류됐다(run-1209114704).
- `HostInputBufferTests`에 stale 분류 경계 사례를 추가했다. 빌드와 실제 로그 출력을 확인했고 EditMode 테스트는 실행하지 않았다.
- `run-1209114704` Held 미관측 85틱을 게스트 송신 trace와 교차 조인: 78틱은 ACK 후 첫 송신 전 이력 제거, 7틱은 생성 로그 없음. Neutral 미관측 3틱은 모두 생성 로그가 없었다.