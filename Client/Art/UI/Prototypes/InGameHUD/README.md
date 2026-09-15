# 인게임 HUD v6 — 최신 develop 실사 / 잠금장치 UI 재설계

2026-09-16. 현재 산출물은 **HTML/PNG 프로토타입**이며 Unity C#/씬/프리팹 교체가 아니다.
사용자가 긍정적으로 평가한 팔레트·붓·지우개·굵기·되돌리기는 그대로 유지했다.
v4/v5 JS·CSS·PNG·검증 JSON은 이력이다. 현재 HTML은 hud-v6.js / hud-v6.css를 읽는다.

## 열기와 조작

- ingame-hud-prototype.html — 하단 ‘시안 조작’에서 11개 상태 선택.
- ingame-hud-prototype.html?scene=lock-choice — 잠금장치 선택부터 체험.
- ingame-hud-prototype.html?scene=qte — 자물쇠 QTE 직접 체험.
- ingame-hud-prototype.html?scene=lock-choice&kind=doorlock — 도어락 비교.
- 하단 ‘종류 바꾸기’는 시안용 도구이며 실제 게임의 버튼이 아니다.
- 선택: E 조용히 풀기 / G 유지 억지로 열기 / Esc 취소.
  HTML에서는 선택 버튼 클릭·강제 열기 버튼 길게 누르기도 제공한다(마우스 경로는 디자인 제안).
- QTE: 표시된 Q/W/E/R/A/S/D/F를 순서대로 입력. 잘못 누르거나 시간이 끝나면 선택으로 복귀.
- 그리기: 실제 월드 이젤의 종이 안에서 드래그. 1~8 색, B 붓, X 지우개, 휠 굵기, Ctrl+Z, F 종료/재진입.
- 평가: 페이즈 진입 시 자동 오픈, 좌우 탐색, 점수 0~10, 감상, 등록, Esc.
  기본은 현재 단독 씬처럼 오프라인. ‘평가 모드’에서 온라인 대기 동작과 비교할 수 있다.
- capture=1은 PNG 촬영용으로 QTE/장비 시간을 멈춘다. 실제 시간 체험에는 붙이지 않는다.

대표 이미지:
- ingame-hud-v6-qte-progress.png — 입력 중인 종이 메모 QTE / 실제 카운트다운.
- ingame-hud-v6-lock-choice.png / ingame-hud-v6-doorlock-choice.png — 두 해제 경로.
- ingame-hud-v6-lock-retry.png — 실패 후 선택으로 복귀.
- ingame-hud-v6-qte-1280.png / ingame-hud-v6-draw-1280.png — 720p 가독성.
- ingame-hud-v6-review-next.png — 평가 등록 후 다음 미평가 그림.

## 최신 프로젝트 확인

| 대상 | 확인 결과 |
|---|---|
| 로컬 HEAD / origin/develop | 모두 4892bbd. fetch로 확인. pull/merge/checkout 없음 |
| 평가 UI | a2739a5 / 588d66a: 목록 자동 오픈·최대 4점·좌우 이동·제출값 복원 |
| 전시장 | EvaluationLounge → EvaluationGallery 명칭/폴더/프리팹 참조 변경 반영됨 |
| 캐릭터 | d98d8e5 Humanoid 규격화 포함. 애니메이션 에셋은 이번 수정 대상 아님 |
| 연결 Editor | Client@c5c025f3 / Unity 6000.3.22f1 |
| 시작/종료 | StartScene, dirty=false, Play Mode 꺼짐 |

전날 README의 ‘로컬 f43e3d1, 최신 평가 미로드’는 당시 관찰이다.
이번에는 최신 코드가 실제 Unity에 로드되어 평가 화면까지 실행 확인했다.
문서 INGAME_UI.md와 사용자 REVIEW는 설계 참고로 읽었으며, 현재 코드와 충돌하는 내용은 사실로 취급하지 않았다.

## QTE — 바꾼 이유와 대응

기존 시안은 큰 황동 다이얼과 두꺼운 목재 받침 때문에 화구 중심 파티 게임보다 기계식 잠금 해제 장비처럼 보였다.
또한 6자 WASD / 12초 / 2단계는 현재 프로젝트와 무관한 가정이었다.

| 실제 코드 | v6 대응 |
|---|---|
| SecurityRules.SequenceLength = 10, 키 풀 Q/W/E/R/A/S/D/F | 10칸 모두 표시. 방향키 미사용 |
| 자물쇠 5초 / 도어락 3초, 둘 다 1단계 | 실제 제한 시간과 단일 성공으로 해제 |
| DoorLock.Choosing → E로 Qte | ‘조용히 풀기’ 선택 단계를 복원 |
| QteSession 실패 → Runner.Restarted → DoorLock.OnQteFailed | 자동 재입력이 아니라 선택 화면으로 복귀. 실패 횟수 유지 |
| 선택에서 G 홀드: 자물쇠 1초 / 도어락 2초 | 홀드 진행선, 해제하면 초기화, 완료 시 경보 안내 |
| QTE 중 G 강제 열기 불가 | 선택 단계에서만 허용 |
| DoorLock.Update의 Esc | 선택·QTE 모두 취소. QteRunner 자체가 Esc를 처리한다고 기술하지 않음 |
| 자기 집은 QTE 없이 열림 | 이 시안은 ‘남의 집’ 상황으로 명시 |

표현 변경:
- 황동 다이얼·원형 게이지·큰 목재 덩어리 제거.
- 기존 문화재돌봄체 + 작은 종이 메모 + 종이테이프 + 연필 밑줄.
- 완료는 체크, 다음 입력은 진한 글자/밑줄, 대기는 일반 글자. 색상만으로 구분하지 않음.
- 숫자 초 + 가는 시간선. 마지막 30%는 차분한 적갈색 경고, 과한 점멸 없음.
- 문 앞에서 장비 패널/다른 상호작용 안내를 숨겨 QTE와 시야 확보.
- 배경은 임의 생성한 문이 아니라 현재 Unity의 실제 문 앞 캡처.
- 키 문자열은 로컬 시안 데이터. 첫 예시는 Unity에서 관찰한 FAFQDWFSFD이며 이후 시도는 다른 예시로 전환.
  서버 발급·랜덤성·실제 문 애니메이션을 연결했다고 주장하지 않는다.

탈옥은 SecurityRules/QteSession에 3초 × 연속 3단계 규칙이 있다.
그러나 이번 씬/Features에서 실제 탈옥 상호작용 진입부를 확인하지 못했으므로 가상의 탈옥 화면은 추가하지 않았다.
잠금장치 실패 시 ‘선택 복귀’는 DoorLock의 동작이며 모든 QteSession 사용처의 공통 규칙이 아니다.

## Unity에서 실제로 확인한 것

1. 깨끗한 StartScene 확인 후 InGameScene 오프라인 Play Mode 진입.
2. DoorLockAnchor 네 개가 기본 None 상태였다.
   테스트 중에만 북쪽 문 (0,0,44.48)에 다른 소유자/Padlock을 Configure했다.
3. 플레이어를 테스트 위치 (0,0,41.8)에 배치하고 기존 FirstPerson 카메라(FOV 85)를 사용.
   런타임 위치 구동을 잠시 중단했다. 자동 시점 전환/실제 키보드 접근 테스트가 아니다.
4. DoorLock.Interact() 두 번 호출하여 Choosing 안내와 Qte 진입을 확인.
   실제 생성 문자열 10개와 5초 제한을 읽고 unity-v6-qte-before.png로 촬영.
5. 야간 페이즈 중간 시각으로 이동, 광원 반영 후 HUD/프롬프트를 런타임에서만 숨겨
   unity-v6-door-clean.png 촬영. 최종 합성은 이 이미지에 별도 야간 색조나 흐림을 추가하지 않는다.
6. AdvancePhase로 Morning 진입 → UI_MorningReview.IsOpen=true, ‘그림 1 / 4’.
   unity-v6-evaluation-current.png는 실제 최신 임시 평가 UI다.
7. 실제 SubmitButton.onClick 호출 → 그림 2 / 4.
   PreviousButton.onClick 호출 → 방금 제출한 8점 복원.
   네 점 등록 완료 → Day / Round 2 / Card=False 관찰.
8. Time.timeScale=1 복원, Play Mode 종료, StartScene 로드, dirty=false 확인.
   마지막 Console error 조회 0개. 기존 warning 0이라고 주장하지 않는다.

위 조작은 진단용 API/버튼 이벤트 호출이다. Unity 물리 키 입력·멀티플레이 E2E 검증은 아니다.
씬·프리팹·런타임 소스는 저장/수정하지 않았고 기존 dirty 파일을 보존했다.

## 평가 UI 정합성

- 자동 첫 그림 오픈, 최대 4점, 이전/다음 끝 비활성, 다음 미평가로 이동, 제출값 복원 유지.
- 등록하지 않은 편집값은 탐색 시 버린다(현재 UI_MorningReview와 동일).
- 기존 v5의 ‘모두 제출해도 언제나 열린 채 대기’는 불완전한 설명이었다.
- 오프라인: MorningReviewStage.Completed → PhaseController.AdvancePhase.
  다음 라운드 낮으로 전환. 마지막 라운드는 최종 결과로 끝남.
- 온라인: NetworkControlled이면 로컬 AdvancePhase가 무시됨. 서버 페이즈 종료 전까지 수정 가능.
  온라인 경로는 소스 확인 및 HTML 시뮬레이션이며 이번 Unity 네트워크 검증이 아니다.
- 전시장 명칭은 현재 EvaluationGallery 기준. 실제 그림을 다시 생성하는 가짜 F3 기능은 만들지 않음.
- 결과 점수·다음 라운드 주제는 표시 예시. 서버 확정 데이터가 아니다.

## 검증

verify-hud.cjs → verify-hud-v6.cjs. 설치된 Chrome + Playwright 사용.
verification-v6.json: **119개 assertion 통과, JavaScript 오류 0**.

- 11상태 × 1280×720 / 1920×1080 / 2560×1440: 안전 영역·주요 패널 겹침.
- QTE 10칸·시간·실패 선택 복귀·재시도·단일 단계 성공·키 반복 무시·Esc 취소.
- 실제 시간 3초 경과 후 실패, G 홀드 2초 경보, 홀드 해제 초기화, QTE 중 G 차단.
- QTE/선택 패널 내부 텍스트 넘침 검사 및 720p PNG 육안 확인.
- 기존 화구 입력·월드 투영·F 종료 후 획 유지·평가 제출/복원/오프라인/온라인 흐름 회귀.
- QTE 진행/선택/720p 그리기 PNG를 육안 확인.

Unity Test Runner, 빌드, 서버 왕복 검증은 실행하지 않았다.

## 유지한 범위와 구현 시 주의

- 화구는 hud-v4.css → hud-v5.css 상속 그대로. v6 CSS는 잠금장치 UI만 변경.
- 그리기 배경은 v5에서 측정한 실제 세로 이젤. 모서리 UV:
  (.40307945,.166481525), (.5969206,.166481525),
  (.59472096,.6092316), (.40527907,.6092316).
- HTML 붓질/스프레이/지우개는 근사 표현. 실시간 raycast·네트워크 그림·카메라 이동 미연결.
- 그리기/일반 밤/아침 배경은 전날 v5 캡처를 재사용. 모두 오늘 다시 촬영했다고 주장하지 않는다.
- 장비/결투/결과 수치는 배치 비교용 샘플. 새 Humanoid 애니메이션 검증과 무관.
- v5 집 내부 보강 촬영에서 관찰한 그림 면 가림 현상은 별도 미해결.
- uGUI 구현 시 QteSession/SecurityRules를 바꾸지 말고 표시를 기존 Runner/Session에 연결.
  DoorLock 선택 상태와 QteSession 상태는 구분하고 입력 차단/커서 소유는 기존 경로를 재사용.
- 최신 INGAME_UI.md의 Esc 펌프 개선안과 현재 DoorLock 직접 Esc 처리를 구분해야 한다.
  HTML에서 취소가 된다고 Unity의 중복 Esc 소비 문제가 해결된 것은 아니다.
- 16:9 세 해상도만 검증. 런타임 UI 시스템 통합은 다음 구현 단계다.
