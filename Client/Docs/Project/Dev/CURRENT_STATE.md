# Current Implementation State

## 2026-09-26 — 방을 만들 때 인공지능 평가자 설정을 서버에도 보냄 (초안, 역할 A 검토 전)

- 1000 `RoomCreateRequest` 에 `roomOptions`(1바이트, bit0 = 인공지능 평가자)를 문자열 앞에
  추가했다. 서버는 방에 이 값을 저장하고, 끈 방에서는 방장이 보낸 AI 판정(2304)을 받지 않는다
  (`Room::SubmitAiEvaluation`). 모르는 비트는 `InvalidPacket`. 방 생성 뒤에는 바뀌지 않는다.
- 이전에는 설정이 방장 클라이언트에만 있어, 방장 클라이언트를 고치면 AI 를 끈 방에도 점수를
  넣을 수 있었다. 판정을 할지 정하는 것은 여전히 방장 클라이언트(`AiEvaluatorRoomSetting`)다.
- 와이어 변경이라 클라이언트와 서버를 함께 배포해야 한다. 옛 클라이언트의 방 만들기는 새
  서버에서 길이가 맞지 않아 거부된다.
- 검증: 서버 기본 테스트 13개·수명주기 모드 3개(`--painting-flow` 에 AI 끈 방 거부·켠 방 수락
  확인 추가)·패킷 테스트, Release 서버 빌드. 클라이언트 골든 테스트에 AI 켠 방 바이트와 모르는
  비트 거부를 추가했다.

## 2026-09-26 — AI 판정 재검증 후 수정

- 판정 프록시(`AiService/server.py`)
  - PNG가 아니거나 한 변이 1024px를 넘는 그림은 헤더만 보고 거부한다(압축 폭탄 방지).
    칠한 면적은 픽셀 목록 대신 색별 개수로 센다.
  - GMS 한 번 6초, 재시도 포함 12초 안에 끝낸다. 게임 쪽 요청 제한 15초보다 짧다.
  - 이상한 본문(객체가 아닌 JSON, 깨진 UTF-8, 문자열이 아닌 필드)은 400, 처리 중 예외는
    500 JSON으로 돌려준다. 모델 점수의 NaN·무한대는 0점, `"false"` 같은 문자열 참/거짓을
    바르게 읽는다(채점 로봇 포함). 백지 계산은 한 번만 한다. 토큰은 상수 시간 비교.
- 배포: 스크립트를 `AiService/deploy/`로, AI 설정값을 `ai:deploy` Job 변수로 옮겼다.
  `.gitlab/ci/**`가 바뀌면 게임 서버가 재배포되기 때문이다. 서비스 파이썬에서
  `import PIL`이 안 되면 서비스를 멈추기 전에 실패한다. 실패하면 이전 소스로 되돌리고 서비스를
  다시 띄우며, 같은 이름이 다른 실행 파일로 등록된 서비스는 지우고 다시 설치한다.
- 클라이언트
  - 배포 빌드는 설정 에셋과 상관없이 게임 서버 호스트의 8765로 판정을 요청한다(에셋 주소는
    에디터에서만). 판정 준비 중 예외가 씬 시작을 깨지 않는다.
  - 판정을 보내고 받을 때 그 라운드 그림만 다룬다. 엔딩 기록의 AI 점수는 서버가 받아들인
    판정만 쓴다(호스트 화면에만 거부된 점수가 보이던 문제).
  - 결과 화면: 크게 보기는 Space만 쓰고(Enter는 버튼 제출과 겹침), W/S/Space를 누르면 UI
    포커스를 푼다. 조작 안내의 오른쪽 끝을 종이 안으로 당겼다. 한줄평이 다섯 줄이면 마지막
    줄을 10px 내려 간격을 벌렸다(약 57px).
- 서버: 2304 묶음에 방을 나간 사람의 그림이 있어도 묶음 전체를 버리지 않고 그 항목만
  빼고 받는다(뺀 항목은 2305에도 싣지 않는다). 평균 테스트를 "AI를 빼면 4.0, 넣으면
  3.0"처럼 AI 산입 여부가 갈리는 값으로 바꾸고, 거부된 묶음이 일부도 남지 않는지 확인한다.
- 검증: 프록시 오프라인 검사 28개 통과, 서버 기본 테스트 13개·패킷 테스트 통과, 다른 세션
  변경을 뺀 깨끗한 작업 트리에서 수명주기 모드 3개 통과와 Release 서버 빌드 성공. 핸들러의
  항목 걸러 받기는 자동 테스트가 없다(실제 2~4인 E2E 미수행).

## 2026-09-26 — AI 판정 프록시를 배포 서버(EC2)에 올리는 준비

- CI `ai:deploy`가 `master`에서 `AiService/**`가 바뀌면 판정 프록시를 게임 서버와 같은
  EC2에 WinSW 서비스 `ssketch-ai`(TCP 8765)로 배포한다(`AiService/deploy/deploy-ai.ps1`).
  사전 준비(Python 설치, EC2 보안 그룹 8765, CI 변수 `GMS_KEY`·`AI_CLIENT_TOKEN`)는
  `.gitlab/ci/README.md`에 있다.
- 게임은 판정 설정 에셋이 없으면(배포 빌드) `ProjectConfig.ServerHost`의 8765로 판정을
  요청하고, 요청마다 `X-SSketch-Token` 헤더를 붙인다(`ArtworkEvaluationConfig.DefaultClientToken`).
- 프록시 방어(배포 서버에서만 켬): 토큰 불일치 401, IP당 분당 120회 초과 429, persona 없는
  요청 거부, `/credit`은 같은 PC만. 토큰은 빌드에서 꺼낼 수 있어 완전한 보호가 아니다.
- 검증: 모의 모드 프록시로 401·400·429·/credit 동작 확인, 클라이언트 컴파일 오류 0,
  CI 설정 GitLab lint 통과, 배포 스크립트 PowerShell 문법 검사 통과. 실제 EC2 배포는 아직
  실행되지 않았다(`master` 병합과 위 사전 준비가 필요).

## 2026-09-26 — 결과 화면 한줄평 W/S 선택·펼쳐 보기

- 결과 컷신에서 W/S(또는 ↑/↓)로 한줄평을 고른다. A/D(←/→)는 지금처럼 그림을 넘긴다.
  그림을 넘기면 첫 한줄평이 다시 골라진다. AI 평가는 항상 맨 아래 줄이다.
- 고른 줄만 펼친다: 줄바꿈을 켜고, 칸(약 58px)에 안 들어가면 25pt에서 16pt까지 줄이며,
  굵게 표시한다. 나머지 줄은 한 줄로 접어 25pt·조금 흐리게 두고 넘치면 "…"로 끝난다.
  이전에는 모든 줄이 한 줄(약 15~16자)에서 "…"로 잘려, 사람 한줄평(최대 60자)과 AI 줄
  대부분을 끝까지 읽을 수 없었다.
- 프리팹은 그대로이고 `EvaluationResultPanel`이 글자 설정을 바꾼다. 입력은
  `EvaluationCutscene.ReadCommentStep`.
- 고른 줄은 그 줄의 배경 그림(RawImage)에 따뜻한 색을 입혀 강조한다. 한줄평 제목 오른쪽에
  "W/S 선택 · Space 크게 보기" 안내를 작은 글씨로 붙인다(제목 라벨 복제).
- Space로 고른 한줄평을 크게 본다. 한줄평 목록 자리(첫 줄 위~마지막 줄 아래)를 결과 창
  종이 그림으로 덮고 머리말("한줄평 N / 전체" 또는 "AI 평가")과 전체 문장을 30pt(넘치면
  18pt까지)로 보여 준다. 크게 본 채로 W/S를 누르면 다음·이전 한줄평으로 바뀐다. Space 또는
  Esc로 닫고(Esc는 결과 화면보다 확대를 먼저 닫는다), A/D로 그림을 넘기면 바로 닫힌다.
  버튼보다 아래 층이라 이전·다음·닫기 버튼은 계속 보인다. 확대 상자는 처음 열 때 코드로 만든다.
- 검증: 컴파일 오류 0. 실제 화면에서 펼친 줄의 글자 크기·간격(특히 다섯 줄 배치)은 확인하지
  않았다.

## 2026-09-25 — AI 평가자 페르소나 10명

- 깐깐한 평론가, 다정한 선생님, 여백의 선비, 색깔 요정, 형용사 탐정, 추상화 큐레이터,
  사실주의 장인, 개그 심사위원, 동화 작가, 채점 로봇 R-5. 성격·말투와 **채점 기준이 각자
  다르다**(예: 여백의 선비는 백지에 2점, 색깔 요정은 한 색이면 최대 2.5점, 형용사 탐정은
  형용사 단서가 없으면 최대 2점). 기준은 `AiService/personas.py`에 있다.
- 페르소나는 0~5점(0.5 단위)으로 답하고 프록시가 0.5점 단위 정수(0~10)로 바꿔 돌려준다.
  게임 서버·패킷은 그대로다. `persona`가 없는 요청은 기존 기본 규칙(측정된 0~10)을 쓴다.
- 라운드마다 한 페르소나가 그 라운드 그림을 모두 채점한다. 누가 채점할지는 판 씨앗으로
  계산하므로(`AiJudgePersonas.ForRound`) 모든 클라이언트가 같은 이름을 알고, 한 판 안에서
  겹치지 않는다. 결과 화면 AI 줄은 `[여백의 선비] 2.0점 · 한줄평`이다. 기기 내 판정기가
  대신 채점한 그림에는 페르소나 이름을 붙이지 않는다.
- id·순서는 `AiJudgePersonas.cs`와 `personas.py`가 같아야 하며 `AiJudgePersonasTests`가
  둘을 비교한다.
- 2026-09-26: 페르소나마다 말투 규칙(말버릇·어미·문장 틀)을 넣었다. 예시는 게임 주제 단어를
  쓰지 않는다(쓰면 모델이 예시를 그대로 베낀다). 이모지는 게임 글꼴에 없어 금지한다.
- 2026-09-26: 프록시가 칠한 면적을 계산해 **백지일 때만** "이 그림은 백지다"를 모델에 알린다
  (Pillow 필요, 없으면 생략). 그림이 있을 때 비율("약 5%")을 알리면 모델이 빈 그림으로 읽어
  점수가 무너져서 알리지 않는다.
- 2026-09-26: 판정 모델을 `gpt-4.1-nano`로 바꿨다(사용자 결정). `gpt-4o-mini`보다 기준·40자
  규칙을 가끔 어긴다(백지 최소 점수 무시, 한줄평이 40자에서 잘림, 로봇 시작 말 누락).
  `gpt-5-nano`는 temperature 0.2를 거부해 쓰지 않는다.
- 2026-09-26: 백지면 모델 답과 무관하게 페르소나의 `blank_score`(기준표의 백지 점수)를
  쓴다(matched=false, seen 비움). 한 줄 평은 모델 것을 쓴다. 한 줄 평이 120바이트를 넘으면
  한도 안의 마지막 문장 끝(. ! ? ~)에서 자르고, 문장 끝이 없으면 "..."을 붙인다.
  검증: 백지를 10명에게 채점시켜 10명 모두 기준표 점수, 한 줄 평 중간 끊김 0건.
- 2026-09-26: 동화 작가 기준을 상한("최대 3점")이 아닌 최소 점수가 있는 단계표로 바꿨다
  (명사가 보이면 2.5점 이상). nano가 잠든 고양이에 0.5점을 주던 것이 2.5~3점이 됐다.
- 2026-09-26: 채점 로봇은 모델이 예/아니오 세 가지(matched·adjective·clean)만 판정하고,
  점수(명사 3 + 형용사 1 + 깔끔한 선 1, 0~5점)와 문장("분석 결과: … N점. 삐빅.")은 프록시가
  만든다(`personas.compose_robot`). 페르소나별 응답 형식(`json_format`)을 둘 수 있게 했다 —
  공통 형식에 없는 칸은 모델이 빼먹는다.
- 검증: GMS로 백지와 "잠든 고양이" 그림을 10명에게 채점시켜 기준대로 점수가 갈리는 것을
  확인했다(백지: 선비 2.0·큐레이터 1.5·선생님 1.0·평론가 0 / 고양이: 색깔 요정 2.5 ~ 탐정·
  선생님 4.5). 페르소나 기준은 `eval/run_eval.py`로 측정하지 않았다.

## 2026-09-25 — 방 만들기에 "인공지능 평가자" 켜기/끄기

- 방 만들기 창에 라운드 선택 아래 "인공지능 평가자" 줄(끄기/켜기, 기본 끄기)을 추가했다.
  라운드·공개 여부와 같은 `UIOptionSelector`·글꼴·나무 버튼을 쓰도록
  `RoomBrowserUIBuilder`가 만든다. 다섯 줄은 네 줄 때와 같은 범위(0.745~0.235)에 줄 높이
  0.09로 놓는다. 라벨이 7글자라 넘칠 때만 26pt까지 자동으로 줄인다.
- **서버로 보내지 않는다.** 방 생성 패킷(1000)에 자리가 없어, 방 생성이 성공하면 만든
  사람의 클라이언트가 방 ID와 함께 기억한다(`AiEvaluatorRoomSetting`). 호스트가 이 값이
  켜져 있을 때만 판정한다(`AiReviewCoordinator`). 대기실에서 방장이 바뀌어 시작한 경기는
  새 방장이 값을 모르므로 꺼진 채(사람 평균만)로 진행된다. 경기 중 방장 이탈은 경기를 끝낸다.
- 판정 설정 에셋(`ArtworkEvaluationConfig`)이 없는 PC에서도 켜기를 고르면 기본값
  (`127.0.0.1:8765`)으로 판정한다. 에셋의 `Enabled`를 끄면 방 설정과 무관하게 판정하지 않는다.
- 프리팹 `UI_StartRoomFlow.prefab`은 `Tools/SSketch/Room Browser UI 재생성`을 실행해야
  바뀐다. 실행 전의 옛 프리팹에서는 이 줄이 없고 AI 평가자는 꺼진 채로 동작한다.
- 검증: 런타임·Editor 어셈블리 컴파일 오류 0. `AiEvaluatorRoomSettingTests` 추가,
  `RoomBrowserUIPrefabTests`에 새 줄 검사 추가. 프리팹 재생성·Test Runner·화면 확인은 미실행.

## 2026-09-25 — 한 판 안에서 주제 명사가 겹치지 않는다

- 멀티플레이 라운드 주제는 `RoundPrompt.Roll(seed, matchSeed, roundNumber)`로 뽑는다.
  판 씨앗(`WorldSeed.Current`, 서버 `GameStartInfo.RandomSeed`)으로 명사 순서를 한 번
  섞고(피셔-예이츠) 라운드 번호 순서대로 꺼내므로, 명사 수(100)만큼의 라운드까지 같은
  명사가 다시 나오지 않는다. 형용사는 라운드 씨앗으로 따로 뽑아 겹칠 수 있다.
- 이전 라운드를 기억하지 않고 계산만으로 정하므로 중간에 들어온 사람도 같은 주제를 본다.
  오프라인 `Roll()`은 그대로(직전 단어만 피함)다.
- 검증: 런타임·Editor 어셈블리 컴파일 오류 0. `RoundPromptNoRepeatTests`(판 씨앗 5종 ×
  100라운드 무중복, 같은 입력 같은 주제, 3라운드 명사 상이, 판마다 순서 변경)를 추가했으나
  Test Runner 실행은 아직 하지 않았다.

## 2026-09-25 — AI 판정을 평가자 한 명으로 평균에 포함

- 아침(서버 `Dawn`)이 시작되면 **방 호스트**가 라운드 그림을 AI로 판정해 2304로 보낸다.
  서버가 받아들인 판정만 2305로 방 전체에 돌아가고, 각 `PaintingReview`에 한 줄 평과
  AI가 본 것이 적힌다(`AiReviewCoordinator`, `InGameEntryPoint`가 생성·해제).
- **평균은 서버가 낸다.** `EvaluationService.FinalizeRound`가 AI를 평가자 한 명으로
  세어 (사람 점수 합 + AI 점수) ÷ (사람 수 + 1)을 2301 `AverageScore`에 싣는다. 2301
  와이어 형식은 그대로다. 클라이언트 순위·엔딩은 이 평균을 그대로 쓴다.
- AI 점수는 **0.5점 단위**(0~10 = 0~5점)다. 판정 규칙(`AiService/server.py`)의 측정된
  0~10 눈금을 유지하고 서버가 평균에 넣을 때 절반으로 읽는다(`PaintingReview.AiScorePoints`).
- 판정 실패, 판정 꺼짐, 아침이 끝난 뒤 도착 → 그 그림은 사람 평균만 쓴다(0점 처리 아님).
  서버는 호스트·`Dawn`·같은 루프/라운드가 아니면 2304를 거부하고 방송도 하지 않는다.
  사람 평가가 없고 AI만 있으면 AI 점수가 평균이다.
- 판정기 순서는 GMS(프록시) → 기기 내 Quick Draw. 기기 내는 접미사 5종만 알아서 앞에
  두면 형용사가 판정되지 않는다. 칠한 넓이 채점(Coverage)은 실제 점수로 쓰지 않는다.
- 결과 화면(`EvaluationResultPanel`)은 서버가 받아들인(2305) 판정만 보여 준다. 사람
  한줄평 뒤에 같은 모양의 줄로 번호 칸 `AI`, 내용 `3.5점 · 한줄평`을 붙이고, 인원 표시를
  `4명 + AI`로 바꾼다. 4명이 모두 한줄평을 쓰면 마지막 줄을 복제해 5줄을 원래 첫 줄~마지막
  줄 사이에 고르게 놓는다(프리팹은 그대로). 호스트가 로컬로만 가진 거부된 판정은
  `PaintingReview.HasConfirmedAiScore`로 걸러 보이지 않는다.
- 판정은 `Infrastructure/AI/Resources/ArtworkEvaluationConfig.asset`의 `_enabled`로 켠다.
  현재 값은 0(꺼짐)이라 켜기 전에는 AI 없이 사람 평균만 쓴다.
- 검증: 서버 `ServerLifecycleTests` 전체 통과(AI 합산 케이스 추가 — 평가자 한 명 산입,
  AI만 있는 그림, 판정 없는 그림, 잘못된 묶음 전체 거부, 재판정 덮어쓰기, 확정 후 거부).
  서버 본체와 클라이언트 `Assembly-CSharp` 컴파일 오류 0. 실제 경기에서 2304→2305→2301
  흐름과 평균 반영은 Play Mode로 확인하지 않았다.

## 2026-09-24 — 그림 주제 pool 확대 (조합 100 → 4,000)

- 명사(접미사) 10 → 100개, 형용사(접두사) 10 → 40개로 늘렸다. 기존 20개는 그대로
  두었다. 명사는 동물 25 · 음식 15 · 사물 22 · 탈것 10 · 건물·장소 8 · 자연 10 · 캐릭터 10.
- 기준은 `PromptConfig.cs` 주석에 있다. 60초 낙서로 알아볼 수 있는 명사, 그림 단서로
  드러낼 수 있고 어느 명사에 붙어도 되는 형용사, 뜻이 둘로 읽히는 단어 제외, 전체 이용가.
- 게임이 읽는 값은 `PromptConfig.asset`이고, `PromptConfig.cs`의 배열은 에셋이 없을 때
  쓰는 대체값이다. 두 곳을 같은 순서로 맞췄다. 주제는 씨앗으로 순번을 뽑으므로 풀이 다른
  빌드끼리 한 방에 섞이면 4인이 서로 다른 주제를 본다.
- 가장 긴 주제가 "선글라스 낀 아이스크림"(11자)으로 이전 최장("화가 난 해파리", 8자)보다
  길다. 오늘의 주제 카드에서 넘치는지는 Play Mode 확인이 필요하다.
- 검증: 에디터 재컴파일 오류 0. 에셋은 Inspector Reset으로 코드 초기값을 적용해 저장했고,
  저장된 에셋과 코드 배열이 40 / 100개로 순서까지 일치함을 스크립트로 비교했다.
  Play Mode에서 실제 주제가 새 pool에서 뽑히는지와 카드 폭은 확인하지 않았다.

## 2026-09-23 — 조준·게스트 이동 카메라 떨림 보정

- 게스트 로컬 카메라는 호스트 snapshot 재조정 때 즉시 바뀌는 물리 root가 아니라,
  캐릭터 외형과 동일한 reconcile 표시 오프셋을 적용한 위치를 따라간다. 물리 판정 위치는
  즉시 확정 상태로 복원하되 캐릭터와 카메라는 같은 화면 위치를 이어 그린다.
- 표시 오프셋 계산은 렌더 프레임당 한 번만 수행한다. `HostAuthorityLocalCharacter`와
  `PlayerCameraController`의 `LateUpdate` 순서가 달라도 둘이 같은 값을 사용한다.
- 3인칭·견착 카메라의 벽 관통 방지 SphereCast는 로컬 플레이어 루트 아래의
  `CharacterController`, 캐릭터 콜라이더, 손에 든 무기 콜라이더를 제외하고 가장 가까운
  외부 장애물만 사용한다. 우클릭 조준 중 자기 무기 애니메이션 때문에 카메라 거리가
  프레임마다 바뀌는 경로를 제거했다.
- `Assembly-CSharp.csproj` 빌드 오류 0, 기존 경고 5개. Unity Play Mode에서 원거리 무기
  우클릭 홀드와 게스트의 W+A 대각선 이동을 실제 2인 접속으로 확인하는 검증은 미실행이다.

## 2026-09-23 — 로켓런처: 명중 판정·수평 넉백·공중 기절

- 호스트가 로켓을 쏠 때 자기가 공중으로 뜨고 맞은 상대는 밀리지 않던 문제가 사라졌다.
  호스트의 명중 판정 레이가 방금 자기가 띄운 탄에 맞아 착탄점이 총구 앞으로 잡히던
  것이었다. `TryFirstHit`이 투사체를 건너뛴다.
- 로켓에 맞으면 탄이 날아온 방향으로도 밀린다. 직격은 폭심이 맞은 사람의 몸 중심이라
  방사 성분이 수직만 남아, 가만히 선 상대가 제자리에서 솟구치기만 했다. `BlastProfile`의
  `ImpactPushRatio`(기본 1.0)가 수평 성분을 더한다. 수직은 `UpwardBoost`로 한 번 더
  곱해지므로 1.0에서도 수직이 2배 세다.
- 공중으로 날아가는 동안 기절이 깜빡이지 않는다. 호스트가 스냅샷에 싣던 남은 기절
  시간이 비행 중 0이라 `지금+1틱`으로 나가 매 스냅샷마다 켜졌다 꺼졌다 했다.
  `StunnableActor.IncapacitatedRemaining`이 착지할 때 걸 예정인 시간을 대신 알려 준다.
- 그림을 든 채로 폭발에 맞으면 호스트·게스트 모두 **맞는 순간** 그림을 놓는다. 드롭
  판정이 `IsStunned` 대신 `IsIncapacitated`(기절 + 착지 대기)를 본다. 그림은 착지
  지점이 아니라 피격 지점에 떨어진다.
- 무기 복제본이 설정되기 전에 쏴도 로컬 탄이 사람을 밀지 않는다(`MatchIdentity.IsNetworked`
  를 함께 본다). 호스트 확정과 겹쳐 쏜 사람만 두 배로 날아가던 창을 막는다.
- 런타임·Editor·테스트 627개 소스 컴파일 오류 0. 위 네 항목은 4인 Play Mode에서
  호스트·게스트 양쪽 화면으로 확인했다.

## 2026-09-23 — 기절하면 들고 있던 그림을 놓는다

- 밤에 그림을 든 채로 기절하면 그 순간 그림을 놓는다. 남의 그림을 도난 판정 시간 이상
  들고 있었다면 검거 토스트도 함께 뜬다.
- 규칙 자체는 `PlayerInteractor.CheckCarryDisruption`에 이미 있었으나 호출이
  `PlayerActionGate.CanInteract` 게이트 **아래**에 있어 실행되지 않았다. 그 게이트가
  막는 조건에 기절이 포함되어, 기절 중에만 드롭 규칙이 돌지 않는 구조였다.
- 호출을 게이트 위로 옮겼다. 이 함수는 입력을 읽지 않으므로 조작이 새지 않는다.
- 함께 고쳐진 것: 그림 운반 감속(`_motor.SetCarrying`)도 같은 함수 안에 있어 아침 평가
  UI가 떠 있는 동안 갱신이 멈췄었다. 이제 항상 갱신된다.
- 폭발 넉백으로 날아가는 경우는 여전히 착지 후에 놓는다. `ApplyMotorBlast`가 기절 시작을
  착지 시점으로 미루고 `IsPhysicsTumbling`도 켜지 않기 때문이며, 판정 조건을
  `IsIncapacitated`로 바꿀지는 미결이다.
- 런타임·Editor·테스트 627개 소스 컴파일 오류 0. Play Mode 육안 확인은 하지 않았다.

## 2026-09-22 — 결투 가열: 맨손 넉백 증가와 기절 시 띄우기

- 결투장에서만 맨손 밀침이 시간에 따라 커진다. 기본값은 60초에 걸쳐 2.5 m/s → 11 m/s 다.
  평소 값 1.2 m/s 로는 걷기(4 m/s)에 상쇄돼 밀려나지 않았다 — 넉백이 피격자 입력 위에
  더해지는 구조라, 밀침이 상대 이동속도의 두 배를 넘어야 순 이동이 생긴다.
- 맨손으로 기절시킨 순간 위로도 띄운다. 기본값은 60초에 걸쳐 4 m/s → 9 m/s 다.
  `StunnableActor.ApplyMotorBlast`를 거치므로 기절 시작이 착지 시점으로 미뤄지고, 착지
  전까지 조작이 막힌다. 공중 가속이 8 m/s²뿐이라 걸어서 되돌아 나올 수 없다.
- 피격 경직은 넣지 않았다. 조작감을 해치지 않기로 한 결정이다.
- 결투장 밖에서는 배율 1 · 띄우기 0 이라 밤 페이즈 동작은 그대로다.
  `DuelArenaStage.Close`가 `DuelCombatEscalation.Reset`을 부른다.
- 수치는 `DuelArenaConfig`의 `결투 가열` 항목에서 조정한다. 무기(방망이·권총 등) 넉백은
  건드리지 않았다.
- 런타임 495개, Editor·테스트 포함 617개 소스 컴파일 오류 0. EditMode 테스트 7건을
  추가했다. Unity Test Runner 실행과 Play Mode 육안 확인은 하지 않았다.

## 2026-09-22 — 캐릭터별 닉네임 위치

- 게임 카탈로그의 Humanoid 플레이어 프리팹 5종은 루트 자식 `NicknamePlaceholder`의
  위치로 이름표 중심을 지정한다. 프리팹에서 마커 위치를 개별 조정할 수 있다.
- 스킨 변경 시 새 마커로 참조를 갱신한다. 마커가 없는 구형 프리팹은 머리 뼈 + 1.0m를
  사용한다. Runtime C# 빌드 통과, Unity Play Mode 시각 검증은 아직 필요하다.


## 2026-09-22 — Humanoid 아이템 손 장착 회전

- Humanoid 플레이어 프리팹 5종의 `CharacterRig`에 손 소켓 회전 보정 `(0,0,180)`을
  지정했다. 로컬·원격 장착과 아이템 애니메이션 쇼케이스에 반영한다.
- Runtime/Editor C# 빌드 오류 0. 실제 Play Mode 시각 검증은 아직 필요하다.


## 2026-09-22 — Humanoid 아이템 플레이 테스트

- `HumanoidItemGameplay{Pig,Dog,Cat,Chick,Bunny}.unity`는 기존 인게임 샌드박스
  맵과 실제 플레이어/아이템 로직으로 이동, 달리기, E 줍기, G 버리기,
  좌클릭 사용을 시험하는 오프라인 씬이다. 구현된 카탈로그 아이템 7종을
  게임의 공용 픽업으로 배치한다.
- C# 컴파일은 통과했다. Unity Play Mode에서 실제 조작 검증은 아직 필요하다.


## 2026-09-22 — 그림 운반자 이동속도 30% 감소

- 그림의 창작자·소유자·운반자 관계와 무관하게, 그림을 들고 있는 모든 플레이어는
  걷기와 달리기 속도의 70%로 이동한다. 단일 기준값은
  `PaintingLedger.CarryMoveSpeedRateBp = 7000`이다.
- 서버 확정 `WorldObjectState.HolderEntityIdentifier`를 운반 여부의 기준으로 사용한다.
  로컬 `PlayerInteractor`뿐 아니라 호스트가 시뮬레이션하는 원격 actor의
  `CharacterMotor`에도 상태를 전달한다.
- 호스트 snapshot은 운반 중인 actor에 `MoveSpeedRateBasisPoints=7000`과 Carrying flag를
  싣는다. 게스트 예측 모터도 같은 값을 사용하고, 로컬 Holder 확정 직후에는 다음 snapshot을
  기다리지 않고 0.7 배율을 먼저 반영한다.
- 호스트 actor가 늦게 생성되거나 스킨/권위 전환으로 다시 만들어져도 현재 Holder 목록에서
  운반 상태를 복원한다. 내려놓으면 배율은 10000(100%)으로 돌아간다.
- 자기 그림과 남의 그림을 각각 드는 원장 테스트에 7000 적용 및 드롭 후 10000 복구를
  추가했다. Unity 생성 응답 파일 기준 Runtime·Editor 테스트 어셈블리 컴파일은 오류 0으로
  통과했다. 실행 중인 Unity와 겹치지 않게 별도 Test Runner/멀티플레이 육안 검증은 미실행이다.

## 2026-09-22 — 평가·페이즈 전환·ESC 메뉴 UI Root 레이어 편입

- 평가 입력 카드 `UI_MorningReview`에 이어 평가 결과 `UI_EvaluationResultPanel`도 공용
  `UIRoot.WindowRoot` 아래에서 표시한다. 결과 컷신 카메라는 기존처럼 씬 오브젝트가
  소유하고, 화면만 Window 레이어로 분리했다.
- 평가 결과 프리팹의 과거 독립 Canvas 정렬값은 WindowRoot 아래에서 비활성화한다. 부모
  Canvas의 배율과 형제 순서를 따르므로 이후 더 높은 레이어의 UI가 정상적으로 앞에 온다.
- `PhaseTransitionCutscene`의 레터박스·자막·암전·`UI_TimeTransition`은
  `UIRoot.PopupRoot` 아래에서 표시한다. 런타임의 독립 Canvas와 `sortingOrder=5000`은
  제거해 공용 Root 순서를 우회하지 않는다.
- `PopupRoot`와 `ModalRoot` 사이에 `EscapeMenuRoot`를 추가했다. `UI_InGameMenu`와
  `UI_Settings`만 이 레이어에 등록하며, ESC 메뉴 프리팹에 이미 있는 반투명 배경과 기존
  동작은 그대로 유지한다. Fixed/Window/Popup/Modal/Toast/System의 기존 역할은 바꾸지 않았다.
- 새 필드가 없는 구형/열린 씬에서도 초기화가 중단되지 않도록 `UIRoot` 검증 단계에서
  `EscapeMenuRoot`를 찾아 연결하거나 자동 생성한다. StartScene에서 이어지는 웨이팅룸·인게임,
  `WaitingRoomScene` 직접 실행의 런타임 UIRoot, 직렬화 UIRoot를 쓰는 `InGameSandbox`가 모두
  같은 레이어 순서를 사용한다.
- 두 컷신 UI는 영속 UIRoot로 옮겨진 만큼 소유 컷신이 끝날 때 명시적으로 파괴한다. 공용
  앱이 없는 독립 에디터 프리뷰는 종전 자체 Canvas fallback을 유지한다.
- `StartScene` 직렬화 계층과 런타임 생성 계층 모두
  `Fixed → Window → Popup → EscapeMenu → Modal → Toast → System` 순서다.
- Unity가 생성한 응답 파일로 Runtime과 Editor 테스트 어셈블리를 컴파일해 오류 0을 확인했다.
  EscapeMenuRoot 형제 순서, ESC 메뉴 등록 위치, 누락 Root 자동 복구를 확인하는 Editor 테스트를
  추가했다.
  Unity Play Mode에서 실제 화면 겹침을 보는 검증은 아직 수행하지 않았다.

## 2026-09-22 — Humanoid 공용 클립 쇼케이스

- `Tools/Player/Humanoid 공용 애니메이션 쇼케이스 씬 생성 및 열기`는
  `Assets/ThirdParty/Characters/Humanoid/Prefabs`의 돼지·강아지·고양이·병아리·토끼
  프리팹 5종만 배치해 `HumanoidAnimationShowcase.unity`를 별도로 생성한다.
- `PlayerAnimations`의 공용 Humanoid `.anim` 11개를 각 캐릭터 Animator에 Playables로
  재생한다. 스킨 한 종/전체 비교, 클립 선택, 자동 순회를 지원한다. 기존
  `PlayerAnimationShowcase.unity`와 기존 재생 구현은 Legacy로 유지한다.
- 추가된 `GunplayAttack`은 생성 메뉴와 저장된 `HumanoidAnimationShowcase.unity`의
  선택 목록·자동 순회에 반영했다.
- 신규 Runtime 포함 495개 소스와 신규 Editor 빌더 C# 컴파일은 통과했다. Unity 메뉴 실행과
  Play Mode에서 5종 리타게팅의 육안 확인은 아직 하지 않았다.

## 2026-09-22 — 플레이어 애니메이션 쇼케이스 도구

- `Tools/Player/애니메이션 쇼케이스 씬 생성 및 열기` 메뉴가 현재 스킨 카탈로그의
  돼지·강아지·고양이·병아리·토끼 프리팹 외형을 복제해 독립 테스트 씬을 만든다.
  플레이어 루트의 입력·이동·네트워크 컴포넌트는 씬에 복제하지 않는다.
- Play Mode의 화면 버튼으로 스킨 한 종/전체 비교, 기본·방망이·권총 컨트롤러 전환,
  대기·걷기·집기·운반·그리기·아이템 들기·무기 공격·피격/기절 및 자동 순회를 볼 수 있다.
  기본 컨트롤러에는 점프·달리기·맨손 공격 전용 상태가 없음을 화면에 표시한다.
- `CompileClient.ps1`로 신규 Runtime 파일을 포함한 494개 소스를 컴파일했고, 신규
  Editor 빌더 파일도 별도 C# 컴파일에 통과했다. Unity에서 메뉴 실행과 Play Mode 육안
  확인은 아직 하지 않았다.

## 2026-09-21 — 밤 전용 무기 HUD 및 빈 장착 상태

- `UI_WeaponCooldown`은 실제 밤 페이즈에서만 보인다. 낮·아침, 페이즈 전환 연출,
  매치 종료 중에는 무기를 들고 있어도 HUD 본체 전체를 숨긴다.
- 밤에 장착 무기가 없으면 보드 배경만 유지하고 무기 아이콘·이름·쿨다운 바·타이머·숫자를
  모두 비운다.
- 같은 무기를 다시 들거나 다른 무기를 획득하면 현재 `WeaponDisplayName`에 대응하는
  아이콘과 이름 및 쿨다운 정보를 다시 표시한다.
- 프리팹 기반 Editor 회귀 테스트가 빈 장착 상태, 무기 교체, 비(非)밤 HUD 숨김을 검증한다.
- `CompileClient.ps1` Runtime 483개 소스와 새 테스트를 포함한 Editor 어셈블리 컴파일은
  오류 0으로 통과했다. Unity Test Runner와 Play Mode 육안 확인은 실행하지 않았다.

## 2026-09-21 — 밤 페이즈 코드 생성 UI 배경 밝기 조정

- 코드로 조립되는 `UI_DayStatus`의 날짜·시간·목표·주제 배경 이미지는 밤 페이즈에서 RGB 밝기 65%를 적용하고, 낮/아침에는 원래 밝기로 복원한다.
- 코드로 조립되는 `UI_TimeTransition`은 밤으로 진입하거나 밤에서 이탈하는 전환에서 배경판에만 RGB 밝기 65%를 적용한다. 아이콘·화살표·텍스트는 가독성을 위해 원래 밝기를 유지한다.
- 프리팹 기반 밤 UI는 직접 수정하지 않았으며, `UI_WeaponCooldown.prefab`, `UI_InteractionPrompt.prefab`, `PF_InGameDrawingPanel.prefab`, `UI_InGameMenu.prefab`에서 별도로 조정할 수 있다.
- `dotnet build Assembly-CSharp.csproj --no-restore` 성공(오류 0, 기존 경고 6).

## 2026-09-21 — 인게임 호스트 이탈 시 게스트 복귀

- 인게임에서 기존 호스트의 `PlayerLeft`가 수신된 경우에만 남은 게스트의 입력을 막고
  `호스트가 끊겼습니다.` 확인 모달을 표시한다. 일반 게스트 퇴장과 호스트 승계 알림은
  이 모달을 열지 않는다.
- 서버가 `PlayerLeft`보다 먼저 보내는 `GameLoopEnd(HostLeft)`도 즉시 감지한다. 이 종료
  사유는 정상 경기 결과가 아니므로 Ending 씬 전환 대상에서 제외한다.
- 모달은 기존 DayTheme 나무 프레임·버튼 에셋을 재사용해 참조 이미지보다 조금 작은
  620×465 크기로 런타임 생성하고 `UIManager`의 Modal 레이어에 등록한다.
- 확인하면 방 퇴장을 요청한 뒤 연결을 정리하고 기존 인게임 나가기와 동일하게 Start 씬으로
  복귀한다. 이 복구 경로는 LoadingScene을 거치지 않고 Start 씬을 직접 로드한다. 서버가
  방을 먼저 정리했거나 퇴장 요청이 실패해도 복귀는 계속한다.
- 서버의 HostLeft 경기 중단은 `RoomState::Playing`에서만 실행한다. Waiting 상태에서 호스트가
  나가면 기존 `Room::Leave → HostChanged → 권위 재구성`으로 다음 참가자에게 방장을 넘긴다.
- 원격 종료가 먼저 관측돼 네트워크 상태만 `Disconnected`가 된 경우에도 TCP/UDP transport
  정리를 끝낸 뒤 Start 씬으로 이동한다. 직접 복귀 직후 재접속할 때 발생하던
  `Transport is already active` 오류를 방지한다.

## 2026-09-21 — 대기방 채팅 키 리바인딩

- 설정 `조작` 탭은 기존 `이동 / 행동 / 카메라`에 `소통` 그룹을 추가했고, `채팅` 행을
  포함해 총 20행이다. 기본 키는 T이며 기본·보조 슬롯을 모두 재바인딩할 수 있다.
- `PlayerControls.inputactions`의 `Player` 맵에 `Chat` 액션을 추가했다. 대기방은 더 이상
  고정 `Key.T`를 읽지 않고 `PlayerInputReader`의 런타임 액션을 읽으므로, 적용·저장된
  `inputOverrides`가 실제 채팅 열기에 반영된다.
- 대기방 우측 `채팅` 조작 안내도 현재 유효한 Chat 바인딩 이름을 표시한다. 기본 슬롯을
  비우고 보조 키만 지정한 경우에도 보조 키가 표시된다.
- 정적 검증: InputAction JSON 파싱 성공(액션 17, 바인딩 46, 중복 ID 0), 설정 조작 행
  20개 확인, Runtime 473개 소스 컴파일 성공, 변경한 Editor 테스트 소스 컴파일 성공,
  `git diff --check` 통과. Unity Test Runner와 Play Mode 실제 입력 검증은 아직 하지 않았다.

## 2026-09-21 — F9 잠금장치 디버그 오버레이 비활성화

- 인게임 조립 시 `DoorLockDebugOverlay`를 생성하지 않도록 기능 플래그를 껐다. 좌측 상단 F9 안내와 F9 디버그 표시가 모두 나타나지 않는다.
- 디버그 구현은 삭제하지 않았으며 `DrawingSliceBootstrap.EnableDoorLockDebugOverlay`를 켜면 다시 사용할 수 있다.

## 2026-09-21 — 아침 평가 시작 안내 제거

- 아침 평가 전시장은 기존처럼 생성하지만, 시작 시 중앙 상단에 표시되던 "마을 한가운데 전시장" 토스트는 더 이상 표시하지 않는다.
- 도난·침입 경보가 사용하는 공용 `AlarmToast`와 `ToastPresenter` 동작은 유지한다.

## 2026-09-21 — 그림 편집 시작·종료 키 변경

- 낮 이젤 그리기와 밤 그림 보강·훼손의 시작/종료 키를 F에서 공용 상호작용 키 E로
  변경했다. `PlayerControls`의 Interact가 이미 E이므로 InputAction 에셋은 바꾸지 않았다.
- 편집 중에는 ESC로도 종료할 수 있다. E/ESC로 그림 입력을 처리한 프레임에는 같은 E가
  주변 상호작용이나 아이템 줍기로 이어지지 않도록 소비한다.
- `InGameMenuController`도 그림 편집 중 ESC를 처리 완료로 반환해 같은 키로 메뉴나 다른
  UI가 함께 반응하지 않게 한다.
- 그림 면과 일반 상호작용이 동시에 범위에 있으면 기존 그림 우선 처리 순서대로 E 안내와
  외곽선도 그림 면을 우선한다. 편집 안내는 `E : ... 종료 (ESC)`로 표시한다.

## 2026-09-21 — 드로잉 붓 커서 적용

- 그림 면 위의 기존 원형 붓 커서를 `brush_icon.png`의 좌우 반전 이미지로 교체했다.
  붓 끝을 입력 좌표에 맞추고 96px로 표시한다.
- 지우개 모드도 기존 원형 대신 `eraser_icon.png`의 상하 반전 이미지를 사용한다. 흰 지우개
  끝을 입력 좌표에 맞추고 96px로 표시한다.
- 커스텀 커서가 보일 때만 OS 커서를 숨기며, 도구 패널·캔버스 밖과 편집 종료 시 즉시
  복원한다.
- 프리팹·이미지 복제 없이 드로잉 패널에 이미 연결된 `BrushIcon`·`EraserIcon` Sprite를
  재사용한다.

## 2026-09-21 — 드로잉 중 조명 비적용 캔버스 UI

- `CanvasPainter`가 현재 `PaintingSurface.Texture`를 조명 적용 전 미리보기로 공개한다.
- `DrawingHud`는 편집 중 평가 화면과 같은 `RawImage`에 이 텍스처를 표시하고, 고정 시점의
  월드 그림 면 화면 좌표에 매 프레임 맞춘다. UI는 raycast를 받지 않아 기존 월드 평면 입력,
  스트로크·네트워크·저장 경로는 바뀌지 않는다.
- 런타임 C# 473개 소스 컴파일과 `git diff --check`를 통과했다. 열려 있는 Unity Editor가
  수정 스크립트를 임포트한 것은 확인했으나 DrawingSandbox/InGame Play Mode 육안 확인은
  수행하지 않았다.
- 2026-09-23: 데스매치 전용 프리팹에 지형 높이에 맞춘 절벽 옆면 메시를 추가했다. 가장자리 아래의 빈 단면을 가리며 충돌체 없이 기존 장외 낙하를 유지한다. Unity 컴파일/경계 메시 검증 완료, Play Mode 육안 확인 미실행.

- 2026-09-22: 3D 엔딩 액자는 우승자 개인 최고작이 아니라 모든 참가자·모든 라운드 중 서버 사람 평가 평균이 가장 높은 그림을 전시한다. 점수는 `/ 5`, 작가와 라운드도 함께 표시한다.

- 2026-09-22: 엔딩 대표작은 AI 없이 서버의 사람 평가 평균 0~5만 사용한다. 전체 라운드 중 우승자의 최고 평균 작품을 전시하며 소수 평균을 보존하고 `/ 5`로 표시한다.

- 2026-09-22: 데스매치 무대가 열려 있는 동안 `UI_DayStatus` 전체(오늘의 주제·목표·DAY/시간)를 숨긴다. 결투 종료 뒤에는 기존 HUD 표시 조건으로 돌아간다.

- 2026-09-21: 결투 장외 후 관전 전환을 1.6초 지연하고 원형 암전/복귀 페이드를 추가했다. 메인 맵은 복귀 영역 아래 50m 낙하 공간을 추가하여 실제 낙하 후 암전 상태에서 복귀한다. 일반 맵 복귀/대기방 즉시 복귀/결투 판정 테스트 9개 통과. 다중 접속 낙사는 미검증.

- 2026-09-18: Unity 메뉴 `Tools > SSketch > Evaluation > Play Interactive Review Preview`를 추가했다. 저장된 현재 씬 구성을 보관하고 빈 임시 씬에서 실제 `UIRoot`/`UIManager`/`UI_MorningReview`와 EventSystem을 Play Mode로 구동해 슬라이더, 60자 한줄평, 등록, ESC 닫기를 입력으로 확인한다. 종료하면 이전 씬 구성을 복원하며 런타임 코드는 변경하지 않았다. Runtime/Editor 빌드 오류 0, Unity 메뉴 직접 실행은 미검증.
- 2026-09-18: Unity 메뉴 `Tools > SSketch > Evaluation > Open Review UI Preview`에서 실제 `UI_MorningReview` 프리팹을 런타임과 같은 UIRoot/UIManager 경로로 렌더해 에디터 창에 표시한다. 일반·긴 주제/60자·그림 없음 상태와 5개 해상도를 전환할 수 있으며 인게임 상태는 변경하지 않는다. Runtime/Editor 빌드 오류 0. Unity 메뉴 직접 실행은 미검증.
## 2026-09-19 — 인게임 개울의 떠 있는 수면 가장자리 수정

- 원인: 수면 y=.52와 가장자리 지형 사이에 약 .38~.44m 간격이 있었다. 개울 끝 원판도 스트립과 겹쳤다.
- MainMapShorelineRepair가 주 개울 주변만 완만한 둑으로 보정하고, 둘레 샘플을 지형 안으로 매립한다. 끝부분은 겹치지 않는 바깥 반원으로 다시 구성했다. 영향받은 기존 식생/엄폐물의 바닥 높이도 보정한다.
- Tools > Main Map > Repair Floating Creek Edges. Wetlands 생성 과정에도 포함. 대기실 에셋은 변경하지 않는다.
- 검증: 실제 Sandbox에서 4개 개울 외곽 정점은 지형보다 최소 .157m 아래, 대표 횡단 지형 최대 경사 19.51도. 둑 위 2.1m 카메라 렌더 확인. 최종 캡처는 독립 PreviewScene의 MainMap_Shoreline_LowCamera.png.
- Play 도중 별개 HostAuthorityCharacterSpawner/PlayerInputReader NullReferenceException이 관측되어 전체 게임 무오류 또는 캐릭터 횡단 완료로 보고하지 않는다.


## 2026-09-20 — UI 피드백 반영: 간판 순서 · 첫 실행 닉네임 · 클릭음 · 모달 버튼 · 방 코드

사용자 UI 피드백 6건 중 5건을 반영했다. 남은 하나(게임 전체 폰트 개선)는 이 작업 범위가
아니며 별도 브랜치에서 한다.

### 메인 메뉴 간판 순서

위에서부터 게임 호스트 / 게임 참가 / **닉네임 변경 / 설정** / 종료다. 이름부터 정하고
방에 들어가는 흐름인데 설정이 그 사이에 끼어 있었다.

기울기는 버튼이 아니라 **자리**를 따라간다. 0.8 / -0.7 / 0.65 / -0.6 / 0.55 로 방향이
번갈아 서며 아래로 갈수록 완만해지는 리듬이라, 버튼을 옮기면서 각도까지 들고 가면
기둥이 한쪽으로 쏠려 보인다. `MainPageUIBuilder.ConfigureMenu`가 좌표와 각도를 직접
박으며, 고친 뒤 `Tools/UI/Build Main Page V2`를 돌려야 씬에 반영된다.

### 첫 실행이면 닉네임 카드가 먼저 뜬다

`MainMenuEntryPoint`가 시작할 때 `UI_StartBG.ShowNicknameSetupIfMissing()`을 부른다.
프로필이 있으면 아무 일도 하지 않으므로 두 번째 실행부터는 바로 메뉴가 보인다.

닉네임이 없는 동안 `ApplyProfileNickname`이 만들기·참가·랜덤참가·설정 간판을 전부 꺼
두어, 전에는 메뉴가 떠도 실제로 눌리는 것이 닉네임 간판 하나뿐이었다. 프로필이 없을
때는 카드의 "취소"도 숨긴다 — 돌아갈 메뉴가 없기 때문이다. 이름을 한 번 정한 뒤로는
되돌릴 자리가 생기므로 다시 보인다.

### UI 버튼 클릭음

`UIBase.Initialize`와 화면을 열 때마다 `UIClickSfx.Attach(gameObject)`가 자식 `Button`을
전부 훑어 리스너를 건다. 버튼을 얻는 경로가 `GetButton`과 `[SerializeField]` 둘로 갈려
있어 한쪽만 고치면 나머지 절반이 조용하기 때문이다. 같은 버튼에 두 번 걸리지 않도록
`UIClickSfxMark` 컴포넌트를 표시로 남긴다.

화면이 열린 뒤에 찍히는 버튼은 이 훑기에 안 잡히므로 만든 쪽에서 한 번 더 부른다 —
설정 행(`UI_SettingsRowBase.Configure`), 드롭다운 항목, 방 목록 행, 대기실 플레이어 행.

소리는 `eSfxId.UI_BUTTON_CLICK`(100번, UI 구간의 첫 번호)이고 클립은
`Shared/Audio/SFX/UI/ButtonClick.mp3`, `AudioCatalog`에 volume 0.5 / pitchJitter 0.04로
등록돼 있다. `AudioManager.PlaySfx`를 거치므로 설정의 효과음 볼륨이 먹는다.

`GameInstance.Current`를 새로 열었다. 기존 `Instance`는 없으면 `@GameInstance`를 만들고
`DontDestroyOnLoad`까지 부르는데, 버튼 한 번 눌렀다고 게임 인스턴스가 생겨서는 안 되고
에디트 모드 테스트에서는 그 자체가 오류다. 부수 효과를 감당할 수 없는 자리는 `Current`를
쓴다(없으면 null, 만들지 않음).

### 설정 모달 버튼 셋이 같은 재질이다

기본값 복원·미저장 경고·해상도 확인 세 모달이 한 프리팹(`UI_SettingsModal`)이라 함께
바뀐다. 셋 다 종이(`PaperDeep` 면 + `ToggleBorder` 테두리)이고 높이는 56으로 같다.

주행동만 `Leaf` 면 + `LeafDark` 테두리 + 굵은 글씨 + 폭 244다. 재질을 바꾸지 않고
잎색과 굵기로 고른 쪽을 표시하는 **토글과 같은 방식**이다. 가운데 자리(되돌릴 수 없는
선택)는 붉은 글씨를 유지한다.

목재로 통일하지 않은 것은 `SETTINGS_UI.md` §2.3이 "목재는 바깥 프레임과 하단 주요
버튼에만"이고 검토서 P1이 "목재 자산 과다 사용"을 이미 지적했기 때문이다. 방 목록의
비밀번호 모달은 취소·확인이 둘 다 목재라 그 자체로 통일돼 있고, 갈려 있던 것은 이
모달뿐이었다. 설정 창 하단의 "뒤로 가기"·"적용"은 목재 그대로다(§2.3의 "하단 주요 버튼").

### 방 코드가 대기방 노트와 같은 띠다

대기방의 시각 언어는 나선 제본 노트다 — 접힌 바도 펼친 목록도 같은 노트인데 방 코드만
걸이식 목재 명패였다. `room-code-strip.png`를 접힌 바(`player-list-collapsed.png`)에서
잘라 만들었다: 왼쪽 둥근 마개와 고리 둘 + 가운데 깨끗한 종이 + 왼쪽 모서리를 뒤집은
오른쪽 마개. 종이결·테두리·고리 간격·괘선이 전부 같은 그림에서 나온다.

접힌 바의 ▼는 뺐다 — 여기서는 펼칠 것이 없어 화살표가 있으면 누르라는 뜻이 된다.
판은 311×103으로 접힌 바와 높이가 같다. 글자는 고리(패널 좌표 41~86)와 괘선(94) 사이에만
놓는다.

접힌 바 요약 글도 함께 내렸다. 고리가 그림 높이의 45%(바 103 기준 y 46)까지 내려오는데
글상자 위가 18이라 27pt 글자가 y 48부터 시작해 고리 끝에 바로 붙어 있었다. 글상자를
고리 아래로 내리고(위 48, 아래 5 → 중심 73) 가운데 정렬로 바꿨다. **왼쪽 여백은 그대로
58이다** — 겹치는 것이 세로라서 여백을 밀면 긴 제목만 일찍 잘리고 붙는 건 그대로다.

쓰지 않게 된 `Resources/Art/UI/Extra/room-code.png`는 지웠다. GUID
`4063bf81f354615439e99569eb9cb0d4`를 물고 있는 프리팹·씬·에셋이 없고 문자열 경로 참조도
없음을 확인한 뒤 지웠으며, 에디터를 새로 고쳐 빠진 참조 경고가 없음을 확인했다.
`Docs/Project/Dev`의 2026-09-17 항목 셋은 그날의 기록이므로 고치지 않았다.

### 폰트는 이 작업 범위가 아니다

피드백 6건 중 남은 하나인 "게임 전체 폰트 개선"은 여기서 손대지 않았다. 별도 브랜치에서
진행한다.

### 검증

- Unity 컴파일 오류 0(기존 경고만).
- **EditMode 735개 중 9건 실패.** 바꾼 소스를 stash하고 다시 돌려 **같은 9건**이 나오는
  것을 확인했다 — `MorningReviewUITests` 4, `NightItemEquipmentTests` 2,
  `ReviewGalleryTests` 1, `SkinChangePadTests` 2로 전부 기존 실패다.
- develop(아이템 번호 재편, `c09a2501`)을 머지한 뒤 다시 돌렸다. **734개 중 같은 9건**으로
  실패 목록이 그대로다. 개수가 하나 준 것은 develop이 아이템 범위를 11 → 6으로 좁히며
  `NightItemEquipmentTests`의 TestCase 하나가 사라졌기 때문이고, 그 파일이 기존 실패 2건을
  안고 있지만 실패 내용은 바뀌지 않았다.
- 작업 중 회귀 1건을 만들었다가 고쳤다. `UIClickSfx.Play`가 `GameInstance.Instance`를
  읽어 `MorningReviewUITests`의 버튼 클릭 시뮬레이션에서 `@GameInstance`가 생기고
  `DontDestroyOnLoad`가 에디트 모드 오류로 잡혔다. `GameInstance.Current`로 바꿔 해결.
- **Play Mode 실측은 하지 않았다.** 외관 확인은 실제 스프라이트와 빌더의 좌표·색값으로
  합성한 목업으로 했다. 화면에서 직접 본 것이 아니므로 실기 확인이 남아 있다.
- 작업 전부터 더티였던 폰트 아틀라스·ProjectConfig·QualitySettings·PC_RPAsset·캐릭터
  컨트롤러·시작 화면 meta는 건드리지 않았고 커밋에도 넣지 않았다.


## 2026-09-20 — 아이템 번호 체계 재편

만들어진 순서대로 번호가 붙어 있어 번호만으로는 그 무기가 무엇인지 알 수 없었습니다.
등급과 사용 여부로 구간을 나눴습니다.

**`ePrefabId` 무기 번호 (660~700)**

```
660       맨손
661~670 C  야구방망이 661 · 연막탄 662 · 섬광탄 663 · 자물쇠 664
671~680 B  권총 671 · 전기충격기 672 · 도어락 673 · 약 674
681~690 A  스턴건 681 · 로켓런처 682 · 이동수단 683
691~700 미사용  시야함정 691 · 속박함정 692 · 폭발함정 693
```

새 무기는 자기 등급 구간의 다음 빈 번호를 씁니다. 등급이 바뀌면 번호도 옮기고 그 자리는
비워 둡니다. 옛 번호 **603~606은 재사용하지 않습니다**(환경 오브젝트 대역이라 애초에
무기가 있을 자리가 아니었습니다).

**카탈로그 인덱스** — 서버가 밤 아이템을 이 1-based 인덱스로 지급하므로 **순서가 계약**입니다.

```
 1~6   구현      야구방망이·권총·로켓런처·스턴건·섬광탄·연막탄
 7     구현예정   전기 충격기
 8~11  미구현    자물쇠·도어락·약·이동수단
12~21  데모 변형 10종
22~24  미사용    함정 3종
```

**지급 범위** — 서버 `MaximumNightItemDefinitionId` 11 → **6**. 구현된 6종이 각 1/6로
균등하게 나옵니다. 예전에는 11까지 뽑고 클라이언트가 치환해서 **확률이 치우쳤습니다** —
접혀 온 번호가 얹히는 아이템만 더 자주 나왔습니다. 기획서의 순위 역전 확률은 서버 소유이므로
분포를 정하는 자리도 서버가 맞습니다.

클라이언트의 `ResolveImplementedItem`은 없애지 않고 **안전장치로** 남겼습니다(서버만 먼저
배포되는 경우). `(n+2)%10+1`(3칸 순환)은 카탈로그 순서가 바뀌면 조용히 틀린 답을 내므로
`ImplementedItemCount` 기반으로 바꿨습니다. 전기 충격기를 구현하면 **양쪽 상수 하나씩**만
고치면 됩니다.

**바꾸기 쉬웠던 이유.** 코드가 전부 `ePrefabId.PICKUP_CLUB` 같은 **이름**으로 참조하고
있어 숫자를 고칠 곳이 없었고, 번호가 직렬화된 곳은 `WeaponCatalog.asset`과
`CharacterModeCatalog.asset` **둘뿐**이었습니다. 서버도 무기 번호를 범위 검사하지 않습니다
(`WeaponDefinitionIdentifier == 0`만 봅니다).

⚠️ **미검증** — Unity 컴파일·Play Mode 모두 미실행입니다. 서버는 헤더 상수라 **재빌드 필요**.
확인할 것: 새 enum 이름 4개(`PICKUP_PADLOCK`·`DOORLOCK`·`MEDICINE`·`MOUNT`), 장착 모션
전환(661 Bat / 671 Gun), 밤 아이템이 6종만 나오는지.



## 2026-09-21 — 설정 창: 화면 설정이 빌드에서 실제로 어떻게 동작하는가

`fix/settings-resolution-native-cap` 기준이다. **아래 네 가지는 2026-09-20 항목의 서술을
덮어쓴다.** 규칙의 주인은 `Docs/UI/SETTINGS_UI.md` §7.1·§8.5다.

- **화면 모드는 두 칸뿐이다** — `테두리 없는 창`(저장값 1) / `창 모드`(저장값 2).
  전체화면(`ExclusiveFullScreen`)은 뺐다. Windows 디스플레이 모드를 실제로 바꿔서 바탕화면
  아이콘 배치가 흐트러지고 게임을 꺼도 돌아오지 않기 때문이다. 0이 든 예전
  `gameSettings.json`은 불러올 때 1로 이관된다(`version`은 그대로 2다).
  **선택기 칸 번호(0/1)와 저장값(1/2)이 다르다** — `UI_Settings.BuildDisplay`의
  `modeValues` 표를 거치지 않고 칸 번호를 넘기면 조용히 틀린다.
- **해상도 목록의 상한과 "테두리 없는 창"이 쓰는 크기는 모니터 네이티브다**
  (`DisplayResolutions.NativeSize` = `Screen.resolutions`의 최댓값).
  `Screen.currentResolution`은 **빌드에서 "지금 실행 중인 해상도"라 쓰면 안 된다** —
  개발 PC에서는 2880×1800이 상한이고, 1280×720으로 실행 중이어도 목록은 그대로 5칸이다.
- **수직동기화는 품질 레벨을 건 뒤에 걸린다.** `vSyncCount`는 품질 레벨마다 저장되는
  값이라 순서가 반대면 `SetQualityLevel`이 0으로 덮어쓴다.
- **바꾼 키는 `SaveBindingOverridesAsJson()` 문자열 그대로 저장된다.** 내용을 보고 거르지
  않는다. 예전 필터가 `"overridePath"`를 찾았는데 실제 키는 `"path"`라 바꾼 키가 전부
  버려지고 있었다.

**실제 빌드에서 찍힌 값**(`LogTag.Settings`, 2026-09-21):
`화면 적용: 2880×1800 / FullScreenWindow / 수직동기화 1 / 품질 보통`,
`화면 적용: 1920×1080 / Windowed / 수직동기화 0 / 품질 보통`.
이 로그는 **기본이 꺼짐**이다 — 보려면 `LogPrinter`의 `LogTag.Settings`를 켜고 개발 빌드를
만든다. 빌드 로그는 `%USERPROFILE%\AppData\LocalLow\TeamSSketch\SSketch\Player.log`.

**검증 상태**: EditMode 전체 스위트를 `develop` 병합 전후로 두 번 돌렸다 — 병합 전 745개
중 실패 9, 병합 후 747개 중 실패 9로 **같은 기존 실패 목록**이고 설정 관련 신규 실패는
없다. 실제 Windows 빌드를 만들어 창 모드·해상도·수직동기화·예전 파일 이관을 판별로 실행해
**창 크기를 Win32로 직접 재고** 적용 로그와 대조했다(`HANDOFF.md` 2026-09-21 항목의 표).
특히 1280×720으로 실행한 **직후** 테두리 없는 창으로 띄워 2880×1800이 나오는 것을 확인했다 —
Unity가 레지스트리에 1280×720을 기억한 상태였으므로, 예전 코드라면 거기 눌러앉았을 자리다.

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
   `FullScreenWindow`일 때 바탕화면 해상도를 넘긴다.
   *(2026-09-21 정정: `Screen.currentResolution`이 아니라 `DisplayResolutions.NativeSize`다.
   빌드에서 currentResolution 은 실행 중 해상도라 낮은 해상도에 눌러앉았다. 위 항목 참고.)*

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

- 2026-09-18: 평가 입력 UI를 `Resources/Art/UI/Extra/evaluate`의 전용 배경·입력·슬라이더 에셋으로 교체했다. 실제 그림은 배경보다 뒤에서 좌측 투명 구멍에 표시하며, 0~5점 슬라이더·60자 한줄평·기존 평가 완료 버튼 동작은 유지한다. Runtime/Editor 빌드 오류 0. Unity가 다른 인스턴스에서 프로젝트를 점유해 Play Mode 렌더 검증은 미실행.

- 2026-09-18: LoadingScene은 이젤 앞 하단의 메인 화면 나무 판자 위에 `로딩 중... N%`를 표시하고 실제·미리보기 진행률과 동기화한다. 밤 배경에서는 판자에 메인 화면과 같은 밤 틴트를 적용한다. Unity Play Mode 시각 검증 미실행.

- 2026-09-18: Unity 메뉴 `Tools/Game UI/Preview Loading Progress (5 Seconds)`로 LoadingScene을 열어 실제 씬 전환 없이 5초 동안 0→100% 로딩 연출을 확인할 수 있다. 100% 상태는 Play Mode 종료 전까지 유지된다. 메뉴 수동 검증 미실행.

- 2026-09-18: LoadingScene의 이젤·paint·붓은 기존 대비 1.3배 크기이며, 낮/밤 메인 배경 위에는 밝은 회색 30% 반투명 베일을 표시한다. Unity Play Mode 해상도별 시각 검증 미실행.

- 2026-09-18: LoadingScene은 진입할 때마다 메인 화면의 낮/밤 배경 Sprite 중 하나를 50% 확률로 선택해 비율 유지 화면 채우기로 표시한다. MainPageSkin 저장값은 변경하지 않으며, 이젤·paint·붓은 배경 위에 표시한다. Unity Play Mode 시각 검증 미실행.

- 2026-09-18: LoadingScene의 전체 색 배경과 파란 카메라 클리어를 제거했다. loading-paint는 비율을 유지하며 이젤 도화지 안에 배치되고, 공개 마스크와 붓 이동 범위도 paint 폭을 사용한다. Unity Play Mode 시각 검증 미실행.

- 2026-09-18: LoadingScene은 인게임 낮 시작 시점과 같은 태양 방향·색·세기, 보조광, 환경광, 안개를 적용한다. Unity Play Mode 시각 검증 미실행.

- 2026-09-18: LoadingScene은 중앙 loading-background 위에서 loading-paint가 실제 로드 진행률만큼 왼쪽부터 드러난다. 붓이 진행 경계를 따라 좌우 이동하고 위아래 왕복한다. Unity Play Mode 시각 검증 미실행.

- 2026-09-18: 평가 UI 종료 시 RestoreGameplayCursor로 커서 잠금·숨김 적용 및 복귀 프레임 기록. 같은 프레임의 카메라 ESC 재해제 방지. Unity Play Mode 검증 미실행.

- 2026-09-18: 메인 화면 밤 로고 표시 영역은 (DaySize.x×0.8, DaySize.y). 밤은 비율을 조정해 채우고 낮은 preserveAspect 유지. 최초 로드·토글 공통 적용, 위치 유지. Unity 시각 확인 미실행.

- 2026-09-18: 평가 UI 공통 OnEscape 처리 추가. 직접 ESC 감지와 GameInstance 공통 디스패치가 동일한 종료·커서 복귀 경로 사용. Unity Play Mode 미실행.

## 2026-09-20 — RightPanelUI 기반 인게임 그림 도구 패널

- 그림 편집 HUD를 승인된 RightPanelUI 패키지(목재 판·주제 카드·8색·붓/지우개·굵기·Undo)로
  교체했다. Sprite는 `Assets/Game/UI/InGame/Textures/DrawingTool/RightPanel`, 프리팹은
  `Resources/Drawing/PF_InGameDrawingPanel`(600x958 설계 단위, 오른쪽 가운데 고정).
- `DrawingHud`가 매 프레임 실제 그림 면의 화면 영역(`CanvasPainter.TryGetSurfaceScreenRect`)을
  읽어 패널을 그림 면 오른쪽 여백에 균일 축소(0.5~1.0)한다. 16:9에서 약 0.95배.
- 화면 색 순서는 빨·주·노·초/파·보·흰·검이며 DrawingConfig 팔레트 인덱스(0=검정)로 매핑한다.
  네트워크 인덱스와 숫자키 1~8 대응은 그대로다.
- 붓 버튼: 지우개 중이면 붓으로 복귀, 이미 붓이면 다음 붓 종류(B 키와 동일). 기본 붓이 아닐 때만
  붓 아래 종이 꼬리표로 종류를 표시한다. 지우개 버튼은 지우개를 켠다(X 키는 기존대로 토글).
- 그림 편집 중(`PaintingEasel.AnyPaintingActive`)에는 `UI_DayStatus` 가운데 "오늘의 주제" 카드를 숨긴다.
- 검증: 컴파일 오류 0, `DrawingToolUITests` 4/4 통과. InGameSandbox Play Mode(2560x1440)에서
  이젤 진입, 가운데 주제 숨김, 8칸 색 매핑, 붓/지우개/붓 종류, 슬라이더, 획 후 Undo 활성을 확인.
  16:9 외 화면비, 온라인 매치, 밤 보강 경로는 미확인.

## 2026-09-18 — 평가 UI 종료 시 커서 복귀

- 평가 UI가 제출·ESC·페이즈 종료로 닫히면 커서를 즉시 Locked/숨김 상태로 복귀한다. 추가 좌클릭 불필요.
- Runtime 빌드 오류 0(기존 경고 2개), 변경 파일 diff 검사 통과. 실제 Unity Play Mode 확인 미실행.

## 2026-09-18 — 평가 UI 5점 만점·컷씬 제목 위치

- 평가 카드 입력 범위 0~5점, 만점 표시 `/ 5`와 `5점`. 기본 선택값 5 유지. 런타임·프리팹·재생성 도구 설정 일치.
- 평가 컷씬 그림 번호 제목을 화면 높이 18% 위치에 표시(기존 6%).
- Runtime 빌드 오류 0(기존 경고 2개). Unity Play Mode 시각 확인 미실행. 네트워크 점수 규격·서버 집계는 기존 유지.

## 2026-09-18 — 렌더 지연 시 입력 tick 1~3개 backfill

- `PlayerInputStream`은 연속된 목표 입력 사이에 최대 3개 tick이 비면 직전에 관찰한 held
  입력(이동·달리기·상호작용 유지·조준)을 각 중간 tick의 불변 명령으로 생성한다.
- 현재 프레임 입력은 마지막 목표 tick에만 기록한다. Jump/Fire와 shotId도 그 tick에만
  한 번 기록하므로 backfill 횟수만큼 반복되지 않는다.
- `Publish`는 새로 생성한 명령 수를 반환하고, 게스트 로컬 예측은 그 명령들을 오래된
  순서대로 모두 `_motor.Step`한다. 생성 명령은 기존 history/batch 재전송 경로로 서버를
  거쳐 Unity 물리 호스트에 전달된다. 와이어 규격과 C++ 서버는 변경하지 않았다.
- 호스트가 fallback으로 이미 확정한 tick은 backfill하거나 로컬에서 다시 실행하지 않는다.
  마지막 생성 tick과 마지막 확정 tick 중 더 최신인 경계 다음부터만 채운다.
- 3개보다 긴 공백은 오래된 입력을 대량 재실행하지 않고 현재 목표 tick 하나만 생성한다.
- 회귀 테스트 5개(연속 tick·전송 batch, edge 단일 기록, 긴 공백 제한, uint wrap,
  확정 tick 재실행 방지)를 추가했다.
  Unity Roslyn으로 Runtime/Editor 전체 소스 컴파일 오류 0(기존 경고만 확인). 프로젝트가 다른
  Unity Editor에서 열려 있어 배치 Test Runner 실행은 차단됐다.
- 수정 DLL이 포함된 4클라이언트 빌드 실행에서 guest2의 일반 보정 빈도는 이전 대비 약 58%
  감소했다. guest2·guest3의 잔여 보정 125건은 모두 같은 tick 또는 직전 tick의 호스트
  fallback과 연결됐다. 상대 화면의 간헐적 끊김은 원격 snapshot 도착/보간 계측이 추가로
  필요하며 자세한 내용은 `RUBBER_BANDING_POST_BACKFILL_LOG_ANALYSIS_2026-09-18.md`에 기록했다.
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

- 2026-09-18: 우측 키 안내를 오른쪽으로 28 UI 단위 이동(오프셋 -48→-20).
  이젤의 그리기 시작 안내에서 서버 연결 상태 접미사를 제거했다.
  Runtime 빌드 오류 0(기존 경고 2개), Unity Play Mode 미검증.


## 2026-09-18 — 우측 키 안내 간소화

UI_InteractionPrompt는 이동·달리기·점프·ESC 행을 표시하지 않는다. 나머지 안내는 구분선과
구간 간격 없이 한 목록으로 표시한다. 어두운 배경 Panel은 비활성화하며 글자 최대 크기는
24(기존 28), 최소 크기는 16(기존 18), 행 높이는 40(기존 48)이다. 키 입력 동작은 유지한다.
Runtime 빌드 오류 0(기존 경고 2개). Unity Play Mode 시각 검증 미실행.

## 2026-09-18 — WaitingRoom 음성 목록 정리

V 키 표시 누락 수정: UI_InteractionPrompt.DisplayOrder에 V를 추가하고 기본 키 구간을 7개로 조정했다.

음성채팅 제목·마이크 버튼을 제거하고 우측 기본/플레이어 목록 키 안내에 V 마이크 켜기/끄기를 추가했다.
채널 연결 완료(IsInChannel) 전에는 참가자 목록 대신 같은 위치에 “음성채팅 연결 중”을 표시하고,
연결 완료 후에만 목록을 표시한다. 오류 시에는 연결 오류 문구를 표시한다.
마이크 그림을 왼쪽으로 24 UI 단위 이동하고 닉네임 폭을 조정했다.
비발화 참가자 alpha는 .52→.85, 배경 alpha는 .62→.86으로 완화했다.
Runtime 빌드 오류 0(기존 경고 2개). Unity Play Mode 시각/연결 전환 검증 미실행.

## 2026-09-18 — WaitingRoom 채팅창 슬라이드

채팅창은 기본 숨김이며 T 입력 시 아래에서 위로 나타난다. Enter 전송, ESC 취소,
입력 포커스 해제 및 메뉴 열기 시 아래로 사라진다. 플레이어 리스트와 같은 0.14초·72 UI 단위의
SmoothStep 슬라이드에 페이드를 적용했다. 숨김 중에도 메시지를 수신하며 ESC는 작성 내용을 유지한다.
Runtime C# 빌드 오류 0(기존 경고 2개). 실제 Unity Play Mode 시각 검증은 미실행.


- 밤 지급 아이템 생성은 1·2·3·4·5·9·10만 허용한다. 미구현 번호는
  `(기존 번호 + 2) % 10 + 1`로 교체(6→9, 7→10, 8→1, 11→4)하고 LogWarning을 남긴다.
  서비스 원본 번호는 보존하며 실제 생성/스폰은 교체 정의를 사용한다. 11개 매핑 테스트 추가.

- 2026-09-18 자동 지급 장착 수정: 권총·방망이·바주카는 Update에서 늦게 추가된 Replica를
  구독하여 E 획득과 같은 장착 확정 함수를 실행한다. 스폰 확정 후에도 한 프레임을 기다려
  구독 전에 캐시 상태 재생/자동 획득이 진행되지 않도록 했다. 회귀 테스트 3종 추가,
  Runtime/Editor 빌드 오류 0. 실제 Unity 테스트 실행·손 위치·클릭 사용은 미검증.

## 2026-09-18 — 밤 아이템 배정 수신·서비스

- 지급 오브젝트 생성 시 `[밤 아이템][지급]` 로그에 루프·라운드·플레이어·로컬 여부·
  아이템 정의 ID·무기 이름·캐릭터/아이템 EntityId를 출력한다. `LogTag.NightItem`은 기본 활성화.

- `2200 NightItemGrantedNotification` DTO·17B payload 코덱·TCP 등록 구현.
- `AppServices.NightItems` (`INightItemGrantService`)에서 `Grants`, `LocalGrant`,
  `TryGetGrant`, `Granted`, `Cleared`를 제공한다. 로컬·원격 플레이어 배정을 보관한다.
- 밤 PhaseStart 이후 현재 루프·라운드의 최초 배정만 적용한다. 중복·충돌은 무시한다.
  밤 이후에도 보관하며 다음 라운드·새 루프·경기 종료·GameLoop Reset에서 정리한다.
  방 퇴장·새 경기·연결 종료/실패의 GameLoop Reset도 반영한다.
- 2026-09-18 후속 연결: InGameEntryPoint가 NightItemEquipmentBinder를 생성한다.
  서버 배정마다 플레이어별 오브젝트를 생성하고, 자동 획득 요청 → 기존 호스트 판정 →
  장착 확정으로 연결했다. 같은 정의도 플레이어마다 서로 다른 EntityId를 사용한다.
  기존 필드 테스트 아이템 배치 대신 밤 지급을 사용한다.
- 밤 PhaseEnd(2905)부터 장착·홀스터·내려놓은 지급 아이템을 해제하고 비활성화한다.
  종료 드롭은 호스트에서 WorldDynamic·빈 Equipment/Inventory 상태로 확정한다.
  현재 서버 2408 파서는 OwnedHidden을 허용하지 않아 로컬 숨김과 네트워크 Drop을 분리한다.
  늦은 장착 확정은 revision만 반영하며 모델/소켓/로컬 장비를 되살리지 않는다.
  다음 라운드·경기 종료·씬 종료·월드 교체 시 생성 오브젝트와 등록을 정리한다.
- 씬보다 일찍 받은 Spawn/State를 앱 서비스에서 보관하고 캐릭터/무기 초기화 후 재생한다.
- 지급 EntityId는 DynamicEntityBase+512부터 5라운드×6인 총 30개 슬롯을 예약한다.
  기본 base=1024이면 1536~1565다. 최초 참가자 EntityId 정렬 순서로 슬롯을 고정한다.
  오브젝트 구간(1000~4999) 밖의 base/라운드/슬롯은 거부하며 그림 할당기도 예약 구간을 건너뛴다.
- ID 대응은 별도 서버 이름표가 없어 현재 카탈로그 앞 11개 슬롯을 1-based로 사용한다.
  순서: 전기 충격기, 스턴건, 방망이, 권총, 로켓런처, 시야/속박/폭발 함정, 연막탄,
  섬광탄, 자물쇠. 대응표 확인 질문은 미응답이며 이 가정은 추후 확인이 필요하다.
  함정 제외라는 이전 배치 정책과 달리 현재 서버 지급 범위의 모든 ID를 연결한다.
  자물쇠는 기존 카탈로그 표현을 받으며 별도 잠금 규칙을 추가하지 않았다.
- 검증: Runtime/Editor .NET 빌드 오류 0, 신규 NUnit 테스트 5개 독립 실행 통과.
  Unity Test Runner·Play Mode·실제 서버 수신은 미검증.
- 후속 검증: Runtime/Editor 빌드 오류 0. 신규 Unity Editor 회귀 테스트 6개
  (무기 4종 홀스터 해제·숨김, pending 장착 종료, 만료 후 숨김 확정/재획득 차단) 컴파일 확인.
  Editor 자동 refresh 기반 임시 실행을 시도했으나 결과가 없어 실제 실행은 미확인.
- 원인 수정 검증: EntityId 회귀 테스트 2개 독립 NUnit 실행 통과, Runtime/Editor 빌드 오류 0.
  클라이언트 코덱으로 생성한 동일 크기 186B 종료 프레임을 서버 소스의 실제 ParseObjectCommit와
  packed record 정의를 추출한 C++ harness에 입력: OwnedHidden 거부, WorldDynamic 승인.
  실제 서버 왕복과 Unity 실행은 아직 미검증.

## 2026-09-18 — 평가 UI 별도 MR 준비

- `origin/develop fc9896bf` 기반 `feat/morning-review-ui`. 평가 변경만 선별하며 기존 v10/폰트/캐릭터 변경은 로컬 보존.
- 개발 문서 충돌 3개는 양쪽 기록 보존. 코드/프리팹 충돌 없음. 평가 테스트 32/32, 기본 HTML 25검사 통과.
- 서버 Debug x64 재빌드 완료. 확대 검사 50개 중 develop의 ReviewGallery 그림 강조 대상 테스트 1개 NRE 실패.
- Draft MR 해제 전 위 테스트/공용 폰트 임포트/실서버 왕복 확인 필요. 상세는 WOODLAND_UI_INTEGRATION.md.


- 우측 조작 안내는 기본 키(WASD/Shift/Space/T/Tab/ESC)를 위에, 추가 상호작용을 아래에 배치한다.
  두 묶음이 모두 활성화된 경우에만 가로 구분선을 표시한다. 그림 편집에는 좌클릭 드래그,
  전투에는 맨손 공격/아이템 사용 또는 조준 중 발사, 3인칭 원거리 장착 시 우클릭 조준을 안내한다.

## 2026-09-18 — 무기 양식 통일 3/3 완료: 로켓런처 이관, 타입 분기 제거

구현된 무기 6종(야구방망이·권총·로켓런처·스턴건·섬광탄·연막탄)이 **전부 같은 양식**이
되었습니다 — 공용 픽업 `PICKUP_CATALOG_WEAPON` + `CatalogWeapon` + 카탈로그 정의.

- `WeaponDefinition`에 **`PooledProjectileId`** 추가. 로켓은 `ROCKET`(500)을 지목해
  전용 Pool·연기 트레일·폭발 연출을 **그대로 씁니다**. `CatalogWeapon.SpawnProjectile`이
  이 값이 있으면 풀에서 빌려 `RocketProjectile.Launch`로 쏘고, 풀이 없거나 전용 투사체가
  아니면 공용 투사체로 물러납니다.
- 카탈로그 로켓런처는 이관 전 실제 동작 그대로입니다 — `NetworkDefinitionId` 606,
  넉백 9→**4**(`_hostKnockbackSpeed`), `BlastForce` 0→**35**, `BlastUpwardBoost` 0→**2**,
  `SelfRecoil` **0.8**. 뒤의 셋은 전용 스크립트가 `BlastProfile.Rocket` 기본값과 발사
  반동으로 쓰던 값인데, 그대로 두면 `ResolveBlastForce()`가 `넉백 × PlayerMass(3)` = 12로
  계산해 폭발이 35에서 12로 **약해졌을** 것입니다.
- **스폰 바인더에서 무기 종류를 묻는 분기가 완전히 사라졌습니다.** 이제
  `CollectNetworkWeapons`는 `CatalogWeapon` 순회 하나뿐이고, 새 무기는 카탈로그에
  `NetworkDefinitionId`만 넣으면 이 코드를 고치지 않아도 멀티에 올라갑니다.
- 죽은 코드 제거: `CombatSliceBootstrap.SpawnTestPickupIfMissing`,
  `HostAuthorityWeaponSpawnBinder.FindClub`.

`CatalogWeaponProjectile`의 폭발 이펙트가 팩 참조만 쓰는 문제는 **이번에는 걸리지
않습니다** — 로켓이 전용 투사체를 쓰기 때문입니다. 다만 앞으로 공용 투사체를 쓰면서
팩 이펙트를 쓰려는 무기가 생기면 그때 풀 경로를 태워야 합니다.

**외형 — 쓰던 RPG7 모델을 그대로 옮겼습니다.**

**정정:** `PF_PickupBazooka`의 `Visual` 실린더는 **비활성(`m_IsActive: 0`)** 이고, 실제
외형은 루트에 중첩된 프리팹 인스턴스 `RPG7`이었습니다. 앞서 "내장 실린더"라고 적은 것은
비활성 자식만 보고 판단한 오류입니다.

- `Model` ← `ThirdParty/Low Poly Weapons VOL.1/Prefabs/RPG7.prefab`
  (`02baef62b1bfedf40bb369fb7542b9e7`, 루트 `1411512464560164`). 이 팩은 `.gitignore`
  대상이 아니라 커밋됩니다(권총·스턴건도 같은 계열 팩에서 가져왔습니다).
- 인스턴스가 쓰던 값 그대로: `ModelScale` **2**, `ModelLocalEuler` **(0,180,0)**.
  `ModelLocalPosition`은 원거리 루트 오프셋 `(0,0,0.1)`을 상쇄해 **(0,0,-0.1)** 입니다.
- 이 프리팹에는 `LODGroup`이 없어 방망이 때의 `ForceLOD` 처리는 해당하지 않습니다.

> **프리팹을 볼 때 주의.** 이 저장소의 전용 픽업 프리팹은 **임시 실린더 `Visual`을
> 꺼 두고 실제 모델을 중첩 프리팹으로 붙이는** 구조입니다. `m_Mesh`만 grep하면 꺼져 있는
> 실린더가 잡혀 "모델이 없다"고 오해합니다. 또 `PICKUP_CLUB`(604)처럼 **파일 이름과
> 실제 매핑이 다른** 경우가 있으니 `PrefabCatalog.asset`에서 확인하십시오.

### 전기 충격기 — 전용 프리팹 삭제 (2026-09-18)

아직 구현되지 않은 무기입니다. 다른 무기가 전부 공용 픽업으로 통일된 뒤 이것만 전용
프리팹으로 남으면 나중에 구현할 때 어느 쪽이 기준인지 헷갈리므로 지웠습니다.

- 삭제: `Features/Combat/Prefabs/PF_PickupTaser.prefab`(+`.meta`). 참조는
  `PrefabCatalog.asset`의 `_id: 603` 한 곳뿐이었고 그 항목도 지웠습니다.
- 카탈로그의 전기 충격기 `LegacyPickupId`를 **0**으로 비웠고,
  `WeaponCatalog.ResetToDefaultRoster`의 기본값에서도 `legacyPickup`을 뺐습니다.
- `ePrefabId.PICKUP_TASER = 603` 번호는 재사용 방지를 위해 남기고, 구현 시 공용 양식을
  따르라는 주석을 달았습니다. `PickupStunWeapon`의 Taser 분기 코드는 그대로 있습니다.

**결과로 `CombatSliceBootstrap.SpawnLegacyPickup`은 도달 불가능해졌습니다** —
`LegacyPickupId`가 있는 무기 셋(방망이·권총·로켓런처)은 전부 `NetworkDefinitionId`도
있어 전용 프리팹 분기 조건이 성립하지 않습니다. 제거 여부는 판단이 필요합니다.

## 2026-09-18 — 호스트 공격 기절 2배 누적 수정, 돼지 방망이 모션 수정

### 호스트가 때릴 때만 기절이 두 배로 쌓이던 문제

증상: 방망이로 **호스트가 게스트를 때리면** 첫 기절 4대·다음 2대(정상은 7대·4대).
게스트가 호스트를 때릴 때는 정상.

원인: `CatalogWeapon`이 근접·히트스캔에서 **로컬 판정을 그대로 적용**하고 있었습니다.
`HitscanGun`과 `PickupStunWeapon`은 권위 세션이면 `RequiresAuthorityReplica()`로 로컬
판정을 통째로 건너뛰는데, `CatalogWeapon`은 같은 가드(`IsHostJudged`)가 **투사체에만**
걸려 있었습니다. 호스트에서는 로컬 판정의 대상이 곧 권위 액터라, 같은 타격이
`CatalogWeaponDamage.ApplyDirect`(로컬)와 2707/2708 확정(권위) 두 번 적용됐습니다.
게스트에서는 로컬 대상이 예측 사본이라 증상이 보이지 않습니다.

수정: `Melee`·`Hitscan`에서 `IsHostJudged`면 기절·넉백·`Painting.KnockLoose`를 건너뜁니다.
**연출은 그대로 냅니다** — `HostDrawsOwnShotLocally`가 true라 확정 알림이 다시 그리지
않으므로, 연출까지 건너뛰면 때린 사람 화면이 비어 버립니다.

> ⚠️ 이 결함은 **이관 이전부터 `CatalogWeapon`에 있던 것**입니다. 스턴건은 게이지
> 값이 100(한 방)이라 두 배가 되어도 티가 나지 않았고, 섬광탄·연막탄은 `StunSeconds`가
> 0이라 게이지를 올리지 않습니다. 게이지 15짜리 방망이가 옮겨 오면서 처음 드러났습니다.
> 권총(15)도 같은 증상이었을 것입니다.

### 돼지 스킨만 방망이 휘두르는 모션이 없던 문제

원인: `animator_motion_bat.controller`(돼지용)의 `BasicAttack` 상태가
`BatAttack_PigRig_Humanoid.anim`을 가리키는데, **그 클립에는 본 경로 바인딩이 0개**라
아무것도 움직이지 않습니다. 같은 폴더의 `BatAttack_PigRig.anim`은 다른 리그의 정상
클립과 동일한 20개 본 경로(`PigRig/root/...`)를 갖고 있으면서 **참조되지 않고**
있었습니다.

수정: `BasicAttack`의 모션 참조를 `BatAttack_PigRig.anim`
(`0626cec5c54ec454eacdceda8f979547`)으로 바꿨습니다. 바꾼 것은 guid 한 개뿐입니다.

확인한 것(원인 후보에서 제외): 카탈로그에 돼지 항목은 **있습니다**
(`PigPlayer.controller → animator_motion_bat.controller`), `PF_PigPlayer`도 그 컨트롤러를
씁니다. 레이어 이름도 다른 컨트롤러와 같은 `Base Layer`/`UpperBody`이고,
`OnBaseAttack` 파라미터와 전이도 정상입니다.

`BatAttack_PigRig_Humanoid.anim`은 이제 참조하는 곳이 없습니다. 지울지는 판단이 필요합니다.

## 2026-09-18 — 무기 양식 통일 2/3: 야구방망이를 공용 픽업으로 이관

권총 이관이 Play Mode(양쪽 화면 이펙트 포함)로 확인된 뒤 같은 절차를 적용했습니다.

- 카탈로그 야구방망이: `NetworkDefinitionId` 0→**604**, 사거리 3→**2.2**, 넉백 4→**2.2**.
  쿨타임 0.8·기절 2초·게이지 15는 이미 카탈로그가 진실이라 그대로입니다. 바꾼 두 값은
  전용 프리팹(`_attackRange` 2.2 · `_clubPushStrength` 2.2)이 실제로 쓰던 값이고,
  카탈로그 쪽 3·4는 한 번도 적용된 적이 없는 값이었습니다.
- 명중 이펙트를 `PooledImpactEffectId: 306`(`FX_HOVL_HIT`, 1초)으로 지정했습니다 —
  전용 프리팹이 쓰던 것과 같습니다. 카탈로그의 Epic Toon FX `Sharp` 참조는 팩이 없어
  해소되지 않으므로, 권총과 같은 이유로 풀 경로를 씁니다.
- 배치를 `SpawnCatalogPickupIfMissing(…, "야구방망이", …)`으로 교체하고, 스폰 바인더의
  `PickupStunWeapon` 분기와 `SpawnTestPickupIfMissing`의 클럽 중복 검사를 제거했습니다.
  **바인더에 남은 타입 분기는 바주카 하나뿐입니다.**
- `CatalogWeapon.PickUp`의 90도 눕히기를 `UsesPlaceholderShape && IsRanged`로 좁혔습니다.
  눕히기는 총열을 앞으로 겨누게 하려는 보정이라 **근접 무기에는 걸면 안 됩니다** —
  전용 프리팹 시절 클럽도 회전 없이(`_clubHoldEuler` 0) 들었습니다. 현재 임시 형상을 쓰는
  무기는 전부 원거리(샌드박스 데모 변형)라 기존 동작에는 영향이 없습니다.

**외형 — 쓰던 실제 방망이 모델을 카탈로그에 넣었습니다(사용자 요청).**

**중요한 정정:** `ePrefabId.PICKUP_CLUB`(604)이 가리키는 프리팹은 `PF_PickupClub`이 아니라
**`PF_Temp_PickupClub`** 입니다(`PrefabCatalog.asset` 실측). 앞의 것은 내장 실린더지만
실제로 쓰이는 뒤의 것은 **Baseball Bats 팩의 LOD_0 메시**를 씁니다. `PF_PickupClub`은
매핑되지 않은 미사용 프리팹입니다.

- 카탈로그 `Model`을 `Baseball_Bat_03.prefab`
  (`guid 1a3588c093ba8e74fa25f9822468fdb2`)로 지정했습니다. 그 프리팹의 LOD_0은
  기존 Visual과 **메시 fileID·머티리얼(`M_Baseball_Bat_03`)이 완전히 동일**합니다.
- **이 팩은 `.gitignore` 대상이 아닙니다.** 무시 규칙은 팩 이름별인데 `Baseball Bats`는
  목록에 없어 커밋되는 에셋입니다 — Epic Toon FX와 달리 참조해도 안전합니다.
- `ModelLocalPosition`을 `(0,0,0.05)`로 두어 근접 무기 루트 오프셋
  `(0,0,-0.05)`(`LateUpdate`)을 상쇄했습니다. 최종 위치·회전·크기가 이관 전과 같습니다.
- `WeaponModelBuilder.Build`가 모델 안의 `LODGroup`을 **`ForceLOD(0)`으로 고정**합니다.
  LOD는 화면 점유 비율로 단계를 고르는데 손에 든 무기는 그 비율이 작아, 그대로 두면 낮은
  단계로 떨어지거나 마지막 임계 아래에서 **통째로 사라집니다**(이 팩은 LOD_0 임계가 0.8).
  컴포넌트를 지우지 않는 것은 지우면 LOD 자식이 전부 살아나 메시가 겹쳐 그려지기 때문입니다.

## 2026-09-18 — 무기 양식 통일 1/3: 권총을 공용 픽업으로 이관

**배경.** 구현된 무기 6종 중 방망이·권총·로켓런처만 전용 프리팹 + 전용 스크립트를 쓰고,
스턴건·섬광탄·연막탄은 공용 픽업(`PICKUP_CATALOG_WEAPON`) + `CatalogWeapon` + 카탈로그
정의를 씁니다. 두 방식이 섞여 있어 스폰 바인더에 타입 분기가 남아 있었습니다. 후자로
통일하며, 가장 복잡한 권총을 먼저 옮겨 양식을 확정했습니다.

- `WeaponDefinition`에 **7개 필드 추가** — `SpreadDegrees` `SelfRecoil`
  `CameraShakeStrength` `FireAudioVolume` `FireAudioPitch` `TracerSeconds` `TracerWidth`.
  전부 전용 프리팹에만 있던 값입니다. 기본값이 0(탄도만 0.06/0.05 = 기존 하드코딩값)이라
  **값을 넣지 않은 기존 무기의 동작은 바뀌지 않습니다.**
- `CatalogWeapon` 보강 — `ApplySpread`(세 동작 앞에서 한 번만 적용), `ApplyFireFeedback`
  (흔들림·반동·발사음), `SpawnTracer`가 상수 대신 정의값 사용, `Hitscan`이
  **RaycastAll + 자기/무기 제외 필터**와 `Painting.KnockLoose` 수행. 뒤 둘은 전용 권총에는
  있었고 공용 경로에는 없던 동작이라, 없으면 3인칭에서 자기 몸을 맞히고 집에 걸린 그림이
  총격에 반응하지 않습니다.
- 카탈로그 권총 항목을 **이관 전 실제 동작 그대로** 맞췄습니다(사용자 결정: 손맛 보존).
  사거리 60→**120**, 탄창 1→**8**, 재장전 0→**1.5**, `NetworkDefinitionId` 0→**605**.
  쿨타임 0.3·기절 2초·게이지 15·넉백 1.8은 이미 카탈로그가 진실이라 그대로입니다.
- 배치는 `SpawnCatalogPickupIfMissing(…, "권총", …)`으로 교체했고, 스폰 바인더의
  **HitscanGun 타입 분기를 제거**했습니다 — 이제 `CatalogWeapon` 순회가 605로 함께 잡습니다.
- `LegacyPickupId`는 **두 뜻을 겸합니다** — 아이템 번호(`CatalogWeapon.ItemPrefabId` →
  장착 애니메이션 전환)와 "전용 프리팹을 쓰라"는 표시. 권총은 번호로만 남겨야 하므로
  605를 유지하고, `SpawnWeaponPickups`의 전용 프리팹 분기에
  `NetworkDefinitionId == NONE` 조건을 더해 옮긴 무기가 그 경로에서 되살아나지 않게 했습니다.

**이펙트 — 풀 참조로 되돌렸습니다(같은 날 수정).** 처음에는 카탈로그의 Epic Toon FX
`Bullet` 세트를 쓰게 했는데, **그 팩이 `.gitignore` 대상이라 이 저장소에 없어** 프리팹
참조(guid)가 끊겼고 `CatalogWeaponFx.Play`가 조용히 넘어가 **착탄 이펙트가 통째로 사라졌습니다.**
`WeaponDefinition`에 `PooledMuzzleEffectId`/`PooledImpactEffectId`(+ 각 지속 시간)를 추가해
저장소에 커밋된 풀 이펙트를 가리킬 수 있게 하고, 권총을 원래대로 `FX_HOVL_MUZZLE`(305)·
`FX_HOVL_HIT`(306)로 되돌렸습니다. **풀 번호가 채워져 있으면 팩 참조보다 우선합니다** —
팩을 가진 사람과 아닌 사람이 서로 다른 화면을 보는 것을 막기 위해서입니다.
`CatalogWeapon`의 이펙트 재생은 로컬 발사·근접·**2708 확정 연출** 네 자리 모두
`PlayMuzzleEffect`/`PlayImpactEffect`를 지나갑니다.

**장착 자세 — 90도 보정의 조건을 고쳤습니다(같은 날 수정).** `CatalogWeapon.PickUp`이
장착 시 루트를 `Euler(90,0,0)`으로 눕히고 있었는데, 이는 **모델이 없을 때 쓰는 임시
원기둥**(긴 축이 Y)을 앞으로 겨누게 하려는 보정입니다. 정의에 `Model`이 있으면 그 임시
형상은 숨겨지므로(`WeaponModelBuilder.Build`) 보정할 대상이 없고 **모델만 90도 누웠습니다** —
권총을 옮긴 뒤 총이 옆으로 누워 들린 원인입니다. 원격 표시는 이 경로를 타지 않아
**든 사람 화면에서만** 이상했습니다.

조건을 `UsesPlaceholderShape`(`_modelInstance == null`)로 바꿔, 모델이 있으면 루트는
단위 회전이고 **자세의 기준은 정의의 `ModelLocalEuler` 하나**가 됩니다. 함정은 원판을
코드로 만들어 올리므로 자동으로 이쪽에 들어가 기존 `IsTrap` 예외를 대신합니다.

그 결과 기준이 바뀌므로, 옛 기준(+90도)에 맞춰 적혀 있던 나머지 세 무기의 모델 자세를
**현재 외형이 그대로 나오도록 환산**했습니다(`Rx(90)`을 좌표에 적용, `(x,y,z)→(x,-z,y)`).

| 무기 | 위치 | 회전 |
|---|---|---|
| 스턴건 | `(0,0,-0.1)` → `(0,0.1,0)` | `(270,0,0)` → `(0,0,0)` |
| 섬광탄·연막탄 | `(0,0.05,0.1)` → `(0,-0.1,0.05)` | `(0,0,0)` → `(90,0,0)` |
| 권총 | 그대로 `(0,0.1,0.08)` | 그대로 `(0,15,0)` — 이관 전 `HitscanGun`의 값 |

⚠️ 세 무기는 **수치로만 환산했고 눈으로 확인하지 못했습니다.** 스턴건·섬광탄·연막탄을
들어 외형이 이전과 같은지 봐 주십시오.

**손에서 뜨는 문제도 정리했습니다(같은 날).** `LateUpdate`는 원거리 무기 루트에
`(0,0,0.1)`을 주는데, 이관 전 `HitscanGun`은 루트가 `Vector3.zero`였습니다. 그래서 총이
0.1m 앞에 떠 보였습니다. 공용 오프셋은 스턴건·섬광탄·연막탄이 이미 그 값에 맞춰져 있어
그대로 두고, **권총의 `ModelLocalPosition.z`를 `0.08` → `-0.02`로** 내려 최종 위치를
이관 전(`z = 0.08`)과 같게 맞췄습니다.

> **무기를 추가할 때:** 원거리 무기의 루트에는 `(0,0,0.1)`이 이미 들어갑니다.
> 최종 위치는 `ModelLocalPosition`으로 맞추면 되고, 이 오프셋을 따로 의식할 필요는
> 없습니다 — 눈으로 보며 맞춘 값이 곧 정답입니다.

**바뀌는 것.** 조준은 `WeaponAiming`(총구→조준점 수렴) 대신 `CatalogWeapon`의 카메라 전방
레이를 씁니다 — 히트스캔이라 명중 지점은 사실상 같지만, 실사격 확인이 필요합니다.

### Play Mode 확인됨 (사용자, 2026-09-18)

- 착탄·총구 이펙트가 정상 출력됩니다(풀 이펙트 복원 뒤).
- 권총 장착 자세가 정상입니다(90도 보정 조건 수정 뒤).
- **스턴건·섬광탄·연막탄 외형에 이상이 없습니다** — 위 모델 자세 환산이 맞았습니다.
- 손에서 뜨는 문제는 위 `-0.02` 수정으로 대응했고 **재확인 전입니다.**
- 여전히 미확인: C# 컴파일 로그, EditMode, **2인 멀티 왕복**(원격 화면의 픽업·발사 연출은
  "다른 사람 화면에서는 정상"이라는 제보로 일부만 확인됨).

⚠️ **검증되지 않았습니다.** 이 저장소에 `Library/`가 없어(Unity 미기동) C# 컴파일조차
돌리지 못했습니다. 컴파일·EditMode·Play Mode 사격 감각·2인 멀티 왕복이 전부 미실행입니다.
`HitscanGun`·`PF_PickupPistol`은 **지우지 않고 남겨** 두었으므로, 문제가 있으면
`CombatSliceBootstrap`의 배치 한 줄과 바인더 분기를 되돌리면 복구됩니다.

**남은 것:** 방망이(`PickupStunWeapon`)·로켓런처(`BazookaWeapon`) 이관. 로켓은 사용자 결정에
따라 `WeaponDefinition`에 전용 투사체 프리팹 필드를 추가해 `RocketProjectile`의 Pool·트레일·
핵 연출을 보존하는 방식으로 옮깁니다.

## 2026-09-18 — 상호작용 키 안내 목록·그림 대상 강조

- 중앙 하단의 단일 `UI_InteractionPrompt` 문자열을 화면 우측 활성 키 목록으로 변경했다.
  호출 주체별 요청을 보관하므로 준비 발판·스킨 발판·플레이어 상호작용이 각자 해제되어도
  다른 주체의 안내는 유지된다. 같은 키의 요청이 겹치면 높은 우선순위 설명을 표시한다.
- 대기방 시작 발판은 E, 스킨 발판은 Q/E 항목을 각각 요청한다. 인게임은 E/F/Q/R/1/2 중
  실제 가능한 동작만 활성화하고, 주변 대상 안내가 아이템 기본 안내보다 우선한다.
- 대기방과 인게임의 평상시 우측 목록에는 `[W][A][S][D] 이동`, `[SHIFT] 달리기`,
  `[SPACE] 점프`, `[ESC] 메뉴`를 기본 안내로 표시한다. 대기방은 `[T] 채팅`과 `[Tab] 플레이어
  목록 보기`도 포함하며, 채팅·목록·메뉴가 열리면 ESC/Tab 설명을 현재 닫기 동작에 맞춰 바꾼다.
  인게임의 그림 편집·평가 UI·페이즈 전환 중에는 사용할 수 없는 기본 이동 안내를 숨긴다.
- `PaintingEasel`의 `그리기 시작`과 `그리기 종료`도 밤 보강·평가 안내와 같은 우측 F 목록에
  표시한다. 월드 좌표를 따라가던 이젤 옆 마커와 카메라 투영 코드는 제거했다. 선택 중에는
  원본 머티리얼을 보존한 흰색 외곽선 패스를 추가하며 페인트 색상표와 팔레트는 제외한다.
- 외곽선 기본 폭을 0.025에서 0.05로 두 배 늘리고 HDR 흰색 강도를 2.2로 높였다. 강조 대상은
  낮 이젤뿐 아니라 밤의 `PaintingTouchUp` 그림과 아침 `ReviewStand`가 가리키는 실제 그림까지
  포함한다. 평가용 콜라이더 앵커에는 렌더러가 없으므로 `PaintingReview.Painting`을 사용한다.
  낮·밤 모두 실제 캔버스 편집 UI에 진입하면 외곽선을 해제하고, 편집 종료 후 다시 접근 가능한
  상태가 되면 외곽선을 복구한다. 온라인 편집 허가 대기 중에는 아직 UI 진입 전이므로 유지한다.
- Runtime/Editor C# 빌드는 오류 0(기존 경고 2/15개)이다. 신규 Editor 테스트의 컴파일은
  확인했으나 열린 Unity에서 테스트 실행과 Play Mode 외관·셰이더 검증은 미실행이다.

## 2026-09-18 — 단일 그림 평가 UI Unity 적용 / 내부 레이아웃 수정

원격 develop e3e6fa19와 HEAD 15b81b02의 평가 코드를 비교 후 사용자 승인으로 단일 그림 흐름을 유지했다.
UI_MorningReview 프리팹을 GUID 보존하여 목재/종이/화구 스타일로 갱신. 주제/그림/점수/60자/등록 영역 분리,
패널 내부 여백·겹침 검사를 추가했다. 초기 버튼/하단 설명 배치는 사용자 지적을 반영하여 패널 내부로 보정했다.
프로토타입의 이전/다음·제출 자동 이동 제거. 익명/재평가 복원/기존 제출·페이즈 유지.
Unity 15렌더, HTML 49검사, EditMode32/32 통과. 격리 Play Mode 클릭/60자 제한/제출/재오픈/ESC/입력 차단 해제 확인.
공용 HeritageCare SDF 임포트 일관성 오류는 대상 재임포트로도 재발. 기존 폰트 캐시/dirty 변경 보존, 재생성하지 않음.
실서버 왕복·게임 E2E·OS IME·Player 빌드는 미검증. 전달/상세: Docs/UI/WOODLAND_UI_INTEGRATION.md 최신 절.
방 목록/코드 입장/대기실/결과 컷신 미변경. 기존 사용자 변경 보존. 전달 브랜치는 위 MR 준비 절 기준이다.

## 2026-09-18 — 목재 대기실 시안 제거 (develop 대기실 기준)

대기실(참가자 목록·방 코드·음성·채팅)은 develop 구현이 기준이며 다른 작업자가 맡는다.
이 브랜치의 목재 대기실 시각 프리팹 4개(Roster/RoomCode/Voice/Chat)와 meta, 해당 Unity 렌더 PNG 6개를 삭제했다.
FrontendUiArtBuilder는 엔딩 이동·그리기 상태·편집 종료 3종만 생성한다(기본 3종 포함 총 6개). 미리보기는 3상태 × 3해상도 9개.
develop의 대기실 런타임 코드·프리팹·씬은 변경하지 않았다. 방 나가기는 develop의 ESC 공통 메뉴 소유다.
Editor dotnet 빌드 오류 0, Unity 재컴파일 후 Console 에러·경고 0. 미리보기 재렌더·Play Mode는 미실행.

## 2026-09-17 — 범위 정정 및 에셋 전달

방 목록·코드 입장·코드 입장 오류는 완료된 별도 UI이므로 이번 작업에서 제외했다.
추가했던 RoomJoinVisual/생성 코드/미리보기 6개/적용 지침을 제거했고 기존 구현은 변경하지 않았다.
최종 시각 프리팹은 10개, PNG 42개. 제외 후 Unity 렌더 15개와 Sprite/기본 3종 검증 재통과.
사용자 요청으로 에셋·관련 코드·문서만 선별 커밋/푸시한다. 캐릭터/무기/공용 폰트 캐시 등 기존 변경은 제외.
아래 11개/21개 및 미커밋 표시는 범위 정정 전 작업 기록이다.

## 2026-09-17 — develop 병합 / Woodland UI 에셋 v9 검증 완료

- `feat/ingame-ui-assets`에 origin/develop `bfd56c7b`를 pull, 병합 커밋 `890e9335` 생성.
  코드/에셋 충돌 없음. 겹친 개발 문서는 양쪽 기록을 보존해 해결했다. UI 작업 커밋/푸시는 하지 않았다.
- 변경 전 215개 파일을 별도 백업했고 병합 직후 문서 외 파일 해시가 모두 유지됨을 확인했다.
- 사용자 폰트 캐시 갱신 승인 후 아래 9/16 보류 항목을 해결했다. 높이 수정 프리팹 재생성·렌더 완료.
- PNG 42개를 GUID 유지하여 `UI/Shared/Textures/Woodland`로 공유, 기능별 시각 프리팹 총 11개.
  코드 입장/Tab 대기실/음성/채팅/방 코드/종료 이동/고정 시점 HUD를 포함한다.
- 고정 카메라를 Play Mode에서 실측해 주제·상태를 우측으로 이동. 긴 주제는 말줄임 없이 표시.
  Unity 21개 렌더와 HTML 189개 검사 통과. 기존 런타임 UI/OnGUI는 교체하지 않았다.
- 설치/연결 경계: `Assets/Game/UI/InGame/README.md`; 비교: `unity-assets-gallery.html`.
  멀티플레이 투명화/마이크/네트워크 왕복/Player 빌드는 미검증이다.

## 2026-09-16 — Unity HUD 에셋 분리 (검증 일부 보류)

Client/AGENTS 기능 브랜치 규칙으로 `feat/ingame-ui-assets` 생성. 기존 미커밋 변경은 함께 유지, 커밋/푸시 없음.
Assets/Game/UI/InGame/Textures/Woodland에 v8 신규 벡터 기반 PNG 34개 및 Unity Sprite 메타를 추가했다.
PPU 200 / FullRect / 알파 / 비압축 / 9-slice 검증 통과. 공용 게임 UI PNG 재사용 없음.
팔레트/도구 카드/QTE 시각 전용 프리팹 3종과 Editor 재생성 도구 추가, 기존 씬/게임 로직 미교체.
Image 71 / TMP 36 참조 검사 통과. 실제 TMP 렌더 검사에서 도구명·QTE 시간 표시 높이 부족을 발견하여
생성 코드는 수정했으나 재생성 전 안전 검토 차단. 기존 공용 TMP 캐시 3개 변경 관찰로 사용자 승인 요청 중.
임의 폰트 복원/저장/캐시 삭제하지 않음. 현재 프리팹은 최종 렌더 승인본이 아님.
상세: Assets/Game/UI/InGame/README.md. 개발 중인 기존 OnGUI/UIRoot/입력 흐름은 유지한다.

## 2026-09-16 — HUD v8: 새 목재 UI와 첨부 팔레트 (프로토타입)

사용자가 v7의 기존 UI 에셋 재사용/좁은 팔레트/레이아웃 품질을 지적하여 새 방향으로 제작했다.
현재 HTML은 hud-v8.js/css. 기존 MainPage/RoomBrowser PNG 및 구버전 CSS 상속 없이 신규 SVG 목재/종이/팔레트와
투명 2배 PNG를 제공한다. 공용 폰트·붓 아이콘·실제 월드 캡처는 유지했다.
넓은 팔레트+하단 도구 카드는 320폭 단일 좌측 묶음. A1/QTE 높이 등은 가독성을 위한 명세 변경안이며
기존 INGAME_UI.md 치수 그대로가 아니다. 이식 설정/변경표는 Art/UI/Prototypes/InGameHUD/README.md 소유.
Chrome 188검사 통과(13상태·3해상도, 긴 주제/3알림, 내부 요소·텍스트 경계, 입력 회귀, 투명 PNG).
Unity Assets/C#/씬/프리팹 미변경. 이번 턴에는 Unity Play/원격 fetch를 다시 수행하지 않았으며 기준은 d788788.

## 2026-09-16 — HUD v7: d788788 명세와 메인 페이지 테마 반영 (프로토타입)

현재 HTML은 hud-v7.js/css를 사용한다. fetch한 origin/develop d788788이 HEAD 913763d에 포함됨을 확인했다.
INGAME_UI.md의 A/T 공통 스택, 168 팔레트, 420×80 도구, 520×96 QTE 배치를 적용하고,
실제 메인 페이지/RoomBrowser의 나무판·종이 PNG를 직접 참조했다. 기존 붓/팔레트 조작은 유지했다.
아침 평가 자동 오픈은 제거된 현재 코드에 맞춰 E 상호작용으로 변경. 새 Esc 메뉴와 종료 이동 버튼 연결 예시 포함.
연결 Unity에서 메뉴 EscapeHandler/MenuBlocking, Morning 진입 시 카드 미생성 → ReviewStand.Interact 뒤 생성 확인.
아래 v6의 ‘평가 자동 오픈’ 기록은 당시 버전 이력이며 현재 동작이 아니다.
Chrome 149개 검사 통과(13상태·3해상도). Unity C#/씬/프리팹 미변경. StartScene/Play Off/dirty=false 복원.
설정·퇴장·네트워크는 HTML 연결 안내만 존재하며 QTE Esc 단일 소비도 아직 Unity 통합 제안이다.
산출물·측정 조건·검증 한계는 Art/UI/Prototypes/InGameHUD/README.md 참고.

## 2026-09-16 — HUD v6: 최신 develop 및 실제 잠금장치/평가 흐름 반영 (프로토타입)

로컬/원격 develop 4892bbd와 연결 Unity를 확인했다. 평가 목록 UI와 EvaluationGallery 명칭 변경이
현재 로드되어 있다. Play Mode에서 평가 자동 오픈 → 다음 미평가 → 제출한 8점 복원 → 네 점 완료 시
오프라인 Day/Round 2 전환을 관찰했다. 전날의 ‘최신 평가 UI 미로드’ 기록은 현재에는 해당하지 않는다.

HTML QTE는 실제 DoorLock/SecurityRules 기준 10문자, 자물쇠 5초/도어락 3초, 단일 단계,
실패 시 선택 복귀, 선택 중 G 홀드 1초/2초 경보로 수정했다. 금속 다이얼 대신 종이·연필 표현을 사용하며
기존 팔레트/붓 UI는 유지했다. 오프라인 평가 완료와 온라인 서버 대기를 구분했다.
Chrome 119개 검사 통과. Unity 런타임 C#/씬/프리팹 미수정, StartScene/Play Off 복원.
자세한 관찰 조건·산출물·미검증 경계: Art/UI/Prototypes/InGameHUD/README.md.

## 2026-09-15 — 인게임 HUD v5 (프로토타입, 원격 평가 변경 포함)

HTML은 실제 Unity 월드 세로 이젤 캡처에 화구 UI를 배치하며 F를 준비가 아닌 편집 종료로 처리한다.
원격 develop 588d66a의 평가 자동 오픈/최대 4점 좌우 이동/다음 미평가 전환을 시안에 반영했다.
현재 로컬 HEAD f43e3d1에는 해당 원격 변경을 병합하지 않았다. 따라서 최신 평가 UI는 소스와 HTML로
확인한 상태이며 현재 Unity 실행 검증이 아니다. HTML 검사 92개 통과. Unity 런타임 수정 없음.
산출물/근거/한계: Art/UI/Prototypes/InGameHUD/README.md.

## 2026-09-15 — 인게임 HUD 프로토타입 v4 (런타임 미적용)

`Art/UI/Prototypes/InGameHUD/ingame-hud-prototype.html`에서 10개 플레이 상태와
그리기·QTE·익명 평가·탄약/재장전의 로컬 조작 시뮬레이션이 가능하다.
Chrome 3해상도 검사 116개가 통과했다. Unity uGUI 전환·네트워크 연결·실제 밤 검증은
아직 완료되지 않았다. 디자인 제안과 검증 한계는 같은 폴더의 README를 따른다.


## 2026-09-17 — WaitingRoom 플레이어 목록 메모장 UI 적용

- 펼친 플레이어 목록 배경을 `Resources/Art/UI/Extra/player-list.png` 세로형 메모장으로
  교체했다. 원본 658×804 비율에 맞춘 520×635 패널 안에서 필기 영역만 사용하도록 상단·좌우
  여백을 조정하고, 역할·스킨 열과 행 전체 폭을 기존보다 줄였다.
- 접힌 상태는 `player-list-collapsed.png`로 교체했다. 펼치면 접힘 바가 숨고 같은 위치에서
  메모장이 표시되며, Tab 토글 동작은 유지한다.
- 방장만 볼 수 있는 강제퇴장 버튼은 기존 텍스트 버튼 대신 `kick.png` 아이콘을 사용한다.
  플레이어 렌더링, 준비 상태, 스킨 표시와 강제퇴장 요청 이벤트는 변경하지 않았다.
- 방 상세 정보는 중앙 정렬하며 첫 줄에 방 ID·인원, 둘째 줄에 라운드·공개 여부·상태를
  표시한다. 두 줄이 잘리지 않도록 높이를 64로 늘렸다.
- Tab 전환은 현재 Collapsed/List UI가 0.14초 동안 72px 위로 이동하며 사라진 뒤, 대상 UI가
  위에서 원래 위치로 0.14초 동안 내려오는 순차 슬라이드·페이드 효과를 사용한다. 초기 진입은
  애니메이션 없이 접힌 상태를 즉시 적용한다.
- Collapsed 요약 문구는 27pt Bold이며 이미지 중앙 기준으로 10px 아래에 배치한다. 펼친 목록의
  상세 정보·제목·상태 문구와 플레이어 행 텍스트는 각각 기존보다 5pt 키우고 Bold로 표시한다.
  플레이어 상태를 담당하는 `RoleLabel`은 방장·준비 시 녹색, 대기 시 황갈색인 기존 색을
  유지하고 110 너비를 확보한다.
- 정보창 하단에서 강퇴 성공·실패 등의 결과를 표시하는 `StatusLabel`은 `#EE3400`을 사용한다.
  강퇴 버튼 이미지는 `AspectRatioFitter.FitInParent`로 원본 110:90 비율을 유지하며 버튼의
  레이아웃 영역 안에 맞춘다.
- 메모장 배경 이미지만 콘텐츠 영역보다 좌우로 넓게 보이도록 RectTransform의 Inspector 기준
  Left `-26`, Right `-15` 오프셋을 적용한다. 내부 목록 레이아웃 폭은 유지한다.
- Runtime/Editor C# 빌드는 오류 0(기존 경고 2/16개)이다. Unity Play Mode 외관 검증은
  미실행이다.

## 2026-09-17 — WaitingRoom 방 코드 Wood Style 적용

- 우측 상단 방 코드 영역의 남청색 사각 배경을 전용
  `Resources/Art/UI/Extra/room-code.png` 걸이식 목재 명패로 교체했다.
- 22pt `방 코드` 캡션과 45pt 6자리 숫자를 분리하고 갈색 잉크색과 글자 간격을 적용했다.
  캡션은 종이 왼쪽에 10.6도 기울이고 숫자는 종이 중앙에 배치했다. 유효한 코드만 표시하고
  코드가 없으면 패널을 숨기는 기존 동작은 유지한다.
- 원본 2172×724 비율과 상단 걸이대·하단 종이를 모두 보존하며 글자는 종이 중앙에 배치한다.
  Runtime/Editor C# 빌드와 Unity Play Mode 검증 여부는 HANDOFF의 같은 날짜 항목을 따른다.

## 2026-09-17 — WaitingRoom 음성 참가자 오버레이 개편

- 기존 이동식 음성 상태 창을 `FixedRoot`의 화면 왼쪽 중앙 고정 오버레이로 변경했다.
  방 참가자는 목재 명패, 닉네임 첫 글자 아이콘, 이름, 마이크 상태로 표시한다.
- 평상시 행은 반투명이고 Vivox `SpeechDetected`가 켜지면 명패·아이콘·이름이 선명해지며
  연두색 강조선과 마이크 색으로 발화자를 표시한다. 음소거 또는 음성 미연결 상태에는
  마이크 위 금지선을 표시한다.
- 로컬 참가자는 Vivox 참가자 상태뿐 아니라 `VoiceChatSnapshot.IsInputMuted`도 함께 사용하므로
  버튼 또는 V 단축키로 마이크를 끈 직후 자신의 행에 음소거 표시가 반영된다.
- `Resources/Art/UI/Export/DayTheme/button_wood_blank`를 참가자 명패와 음소거 버튼에 재사용한다.
  Runtime C# 빌드는 오류 0(기존 Combat 경고 2개)이며 Unity Play Mode 외관·발화 검증은 미실행이다.

## 2026-09-17 — WaitingRoom ESC 공통 메뉴 적용

- 대기방은 인게임과 같은 `UI_InGameMenuInstaller`를 설치한다. ESC 메뉴의 계속하기,
  설정, 방 나가기와 설정 모달·토스트가 두 씬에서 같은 프리팹과 컨트롤러를 사용한다.
- `RoomLeavePad`와 대기방 무대의 생성·배치 설정을 제거했다. 방 나가기는 ESC 메뉴의
  `RoomService.LeaveAsync` 및 로그인 연결 종료 경로로 처리한다.
- 대기방의 채팅 입력과 플레이어 목록 ESC 우선순위는 유지한다. 메뉴가 열린 동안에는
  대기방 단축키와 커서 잠금 갱신을 멈춰 메뉴 조작을 방해하지 않는다.
- 채팅은 `PlayerInputReader` 컴포넌트를 끄지 않고 `PlayerActionGate.IsChatBlocking`으로
  입력을 차단한다. 메뉴가 열리면 채팅 포커스와 채팅 차단을 먼저 해제하므로 메뉴를 닫은
  뒤 이동 입력기가 비활성 상태로 남지 않는다.
- 채팅 입력 상태는 `UI_RoomChat`의 명시적인 세션 값이 기준이다. T는 채팅 세션을 시작하고,
  Enter는 메시지가 비어 있어도 세션을 끝내며, ESC도 전송 없이 같은 종료 경로를 사용한다.
  채팅이 아닐 때의 ESC만 공통 메뉴를 연다. TMP 포커스 활성화·해제 코루틴은 서로 취소되며
  해제 다음 프레임에 남은 EventSystem 선택을 한 번 더 정리한다.
- Runtime/Editor C# 빌드와 Unity Play Mode 검증 여부는 HANDOFF의 같은 날짜 항목을 따른다.

## 2026-09-17 — 그리기 팔레트 이미지 적용

- DrawingHud의 왼쪽 세로 색상 목록을 v8-art/palette@2x.png 나무 팔레트 배경과 원형 물감 8개로 교체.
- 기존 DrawingConfig 색상·인덱스 및 1~8 단축키를 공유하며 선택 테두리·체크와 숫자 배지를 표시한다.
- 팔레트 영역에서는 CanvasPainter 붓질을 차단하고 붓 커서를 숨긴다. 작은 화면에서는 비율을 유지해 축소한다.
- 기존 IMGUI HUD 구현을 수정했다. Runtime C# 빌드 오류 0(기존 경고 2개), diff 검사 통과. Unity Play Mode 외관·클릭 검증은 미실행.
## 2026-09-17 — 대기실 복귀 후 재경기 상태 초기화

- 실제 로컬 서버 재경기에서 새 씬이 이전 Finished 스냅샷을 재생해 엔딩으로 되돌아가는 문제를 발견했다.
- Room.GameStarted에서 GameLoop 상태를 먼저 비우고, 종료 시 참가자 준비 표시도 서버와 같이 초기화했다.
- 클라이언트 회귀 테스트 14개, 서버 도메인 테스트 9개 그룹 통과. 실제 재생 결과와 범위는 [REMATCH_VERIFICATION.md](REMATCH_VERIFICATION.md)에 기록한다.

## 2026-09-17 — 엔딩 미리보기 Play 검증 완료

- 황금 의자/데스매치 의자 미리보기에서 4명 배치, 승자 식별, 의자 분기, 평점 9.4 표시와 카메라 이동을 확인했다. 최종 실행 콘솔 오류 0.
- Quick Playtest 자동 접속은 미리보기 동안만 끄고 종료 시 기존 설정으로 복원한다. 복원도 확인했다.
- 병행 반영된 캐릭터 카탈로그 연결은 유지했다. 신규 캐릭터 체형 보정과 온라인 전체 경기 검증은 이 시점에 미실행이었다.

## 2026-09-17 — 서버 최종 평가 점수 2302 수신 연결

- 서버 EvaluationPacket.h, EvaluationBroadcaster.cpp 및 Server/docs/MATCH_RANKING_DEATHMATCH_PROTOCOL.md의 TCP 4바이트 헤더/7바이트 prefix/13바이트 entry 계약에 맞춰 DTO·codec·registry 추가.
- GameLoopClientService가 같은 판의 Status=3 결과만 보관하고 InGamePhaseCoordinator가 PhaseController.ApplyServerFinalScores로 전달. 씬 진입 전 수신·2901 선행 수신을 처리하며 Reset/새 판에서 비운다.
- 서버 누적 float 점수와 Rank를 MatchResult 및 Ending까지 반영. 데스매치 확정 순위를 점수로 재계산하거나 다시 로컬 데스매치를 시작하지 않는다.
- Runtime/Editor dotnet 빌드 및 diff 공백 검사 수행. 바이너리 레이아웃·잘못된 길이·서버 Rank·종료 후 수신/Reset 회귀 테스트 추가. NUnit 실행·Unity Play Mode·실서버 왕복은 미실행.
- 이번 범위는 최종 평가 점수 수신. Status=1/2는 최종 결과로 사용하지 않는다. 서버 Deathmatch 페이즈=4 및 호스트 2303 결과 제출은 미연결이므로 최상위 동점 판의 전체 진행은 후속 작업이 필요하다.
- 루트 PACKET_SPEC.md의 평가 절은 구형 계약이며 새 2302는 위 서버 소유 명세를 기준으로 연결. DayNightV5 로컬 문서는 현재 체크아웃에 없다.


## 2026-09-17 — 서버 권위 최종 점수 표시 경로 선구현

- 아직 정해지지 않은 최종 점수 패킷과 게임 로직을 분리하기 위해
  `ServerFinalScoreSnapshot`/`ServerFinalScoreEntry` 모델을 추가했다. 점수는 PlayerId별
  `float` 누적값이며 빈 목록·0 PlayerId·NaN/Infinity·음수·중복 PlayerId를 거부한다.
- 네트워크 매치는 스냅샷을 `PhaseController.ApplyServerFinalScores`로 먼저 보관하고,
  같은 GameLoopId의 정상 `2901 GameLoopEnd`까지 모두 확인한 뒤에만 서버 점수로
  `MatchResult`를 만든다. 2901이 먼저 오면 로컬 점수로 대체하지 않고 스냅샷을 기다린다.
- 기존 `MatchResultBuilder.BuildRanking` 로컬 계산은 오프라인/레거시용으로 유지했다.
  네트워크 최종 순위·최상위 동점·데스매치 참가자는 `BuildRankingFromServer` 결과를 쓴다.
- Ending 점수는 서버의 소수 누적 점수를 최대 소수 둘째 자리까지 표시한다.
- Runtime/Editor C# 빌드 오류 0. 기존 경고 2/14개 유지. Unity Editor가 프로젝트를 열고
  있어 별도 batch EditMode 실행은 하지 못했으며 실제 새 패킷 연동·Play Mode는 미검증이다.

## 2026-09-17 — 평가 중복 전송 방지

- ReviewService는 같은 게임 루프·라운드에서 마지막 전송 성공 목록과 점수·한줄평이
  동일하면 2300을 보내지 않는다. 전송 중 연타도 전송 게이트 안에서 비교해 생략한다.
- 점수나 한줄평 변경 시 기존 누적 목록 전체를 보내며, 실패한 내용은 재시도할 수 있다.
  루프·라운드 변경 및 Reset 시 비교 이력을 비운다.
- PaintingReview는 동일 입력 재제출 시 전송·확정 상태를 유지한다. 이전 전송 완료가
  그동안 변경된 로컬 평가를 전송 완료로 표시하지 않는다.
- 회귀 테스트 6개 추가. Runtime/Editor C# 빌드 오류 0(기존 경고 16개).
  NUnit 실행·Unity Play Mode·실제 서버 왕복 검증은 미실행.

## 2026-09-17 — 공통 로그 처리

- Core/Logging의 LogPrinter가 Assets/Game의 런타임·에디터 로그를 출력한다.
- LogTag는 기존 고정 태그와 태그 없는 로그 분류를 포함한다. TagEnabled 맵은 각 값을
  `{ LogTag.Evaluation, false }` 형태로 직접 등록한다. 모든 일반 로그 초기값은 false다.
  기능별 빈 줄과 설명 주석으로 묶고 시스템 로그 주석에는 `[Infra]`를 표시한다.
  LogPrinter.Log는 true일 때만 출력한다.
- 미등록 태그는 일반 로그를 출력하지 않고 `(Tag Enabled 미등록)` 경고에 태그를 기록한다.
- LogWarning/LogError/LogException은 태그 없이 항상 출력하고 기존 메시지·context를 전달한다.
- 기존 Wire.Enabled 및 ReadyPad 진단 토글은 유지한다. 외부 에셋 로그는 변경하지 않았다.
- 실제 소스로 구성한 독립 검증에서 기본 맵·필터·태그 독립성·심각도 전달·context·예외·콜백 통과.
  Unity Play Mode 확인은 미실행.


## 2026-09-17 — 평가 흐름 Unity 로그

- `[Evaluation]` 필터로 2300 평가 목록 생성 시 그림 번호·점수, 2301 라운드 결과 수신 시
  그림 번호·평균 점수, 최종 순위 생성 시 각 참가자의 라운드별 점수·총점을 확인할 수 있다.
- 그림 번호는 그린 사람의 PlayerId다. 최종 총점은 클라이언트 누적 결과이며,
  현재 서버 종료 패킷에는 사람별 점수 목록이 없다. Play Mode/서버 왕복 확인 미실행.


## 2026-09-17 — 방 입장 오류 토스트

- 잘못된 코드·코드 조회 실패·방 참가 실패는 목록 글자 대신 별도 배경 알림으로 표시한다.
  짙은 갈색 사각 배경과 크림색 글자를 사용하며 총 1.5초(실시간) 동안 표시한다.
  페이드 인 0.15초·유지·페이드 아웃 0.25초로 배경과 글자를 함께 전환한다.
  토스트 글자는 3pt 키운 최대 33pt/최소 21pt 자동 크기를 사용한다.
- 반복 오류는 문구와 타이머를 갱신한다. 새 코드 입장 요청 및 창 닫힘/비활성화 시 숨긴다.
  클릭을 가로채지 않으며, 목록 갱신 후에도 토스트 수명은 유지한다.
- 목록 로딩/새로고침 오류 및 비밀번호 모달 오류 처리는 유지했다. Runtime 포함 Editor
  빌드 오류 0, 기존 경고 16개. Unity Play Mode 외관·자동 숨김 검증은 미실행이다.

## 2026-09-17 — 방 목록과 코드 입장 입력 완전 분리

- `RenderFiltered`를 `RenderRooms`로 변경하고 코드/제목 필터 및 코드 연계 안내를 제거했다.
  새로고침·초기 목록 표시 모두 입력값과 무관하게 서버 응답의 전체 방 목록을 표시한다.
- 사용처 없는 `RoomCodeFilter`를 제거했다. 새로고침 시 코드 입력값은 유지되며,
  입장 버튼/Enter에서만 코드 입력값을 읽어 기존 입장을 요청한다.
- Unity Play Mode에서 새로고침·코드 입장 클릭 재현은 미실행이다.
- Editor 프로젝트 빌드(참조 Runtime 포함) 오류 0, 기존 경고 16개. 변경 파일 diff 검사 통과.

## 2026-09-17 — 방 코드 검색 버튼을 입장 버튼으로 명확화

- 방 목록의 돋보기를 `입장` 텍스트 버튼으로 대체했다. 버튼 폭을 넓히고 코드 입력란을
  줄여 겹침을 방지한다. 기존 프리팹은 초기화 시 표시를 갱신하며 UI Builder도 같은 표시를 사용한다.
- 입장 버튼/Enter는 유효한 6자리 코드로 기존 입장 흐름을 실행한다. 잘못된 입력은
  코드 입력 안내를 표시한다. 새로고침의 목록 재요청·필터 경로와 서버 프로토콜은 변경하지 않았다.
- 내부 요청 이름을 `CodeJoinRequested`로 변경했다. 프리팹 바인딩용 `SearchButton` 이름은
  호환성을 위해 유지했다. Unity Play Mode 외관·클릭 재현 검증은 미실행이다.
- Runtime/Editor C# 빌드 오류 0(기존 경고 2/14).

## 2026-09-16 — WaitingRoom 플레이어 목록·음성 UI 25pt 통일

- 플레이어 행의 `HorizontalLayoutGroup`이 자식 폭을 제어하도록 바꿨다. 이름 칸은 남는 폭을
  유연하게 사용하고 역할·스킨·강퇴 칸은 프리팹의 지정 폭을 유지하므로, 행 전체가
  `PlayersRoot`의 안쪽 너비에 맞는다. 긴 문자열은 행 밖으로 그려지지 않고 말줄임된다.
- 플레이어 목록과 음성 채팅은 각각 `UI_WaitingRoom` 계열과 `UI_RoomVoice` 계열의 별도
  스크립트가 관리한다. 두 UI의 제목·상태·역할·스킨·음성 상태·버튼 글자를 25pt로 통일하고,
  음성 참가자 닉네임만 5pt 큰 30pt로 표시한다. 목록 패널·행·뷰포트·버튼 높이와 칸 너비도
  이 크기에 맞춰 조정했다.
- 우측 상단 방 코드는 채팅 패널 계열의 어두운 남청색을 사용한 82% 불투명 배경 안에 표시한다.
  방 코드도 25pt로 맞췄으며, 유효한 코드가 없을 때는 텍스트뿐 아니라 배경 패널도 함께 숨긴다.
- Runtime/Editor C# 빌드는 오류 0(기존 경고 2/14)으로 통과했다. Unity Play Mode에서 실제
  해상도별 목록·음성 창의 크기와 방 코드 패널 외관은 아직 확인하지 않았다.

## 2026-09-16 — 그림 편집 중 캔버스를 가리는 캐릭터 디더 페이드

- 그림 고정 카메라가 활성화된 동안 모든 `CharacterRig`의 화면 경계와 캔버스 화면 경계를
  비교한다. 로컬·원격 여부와 관계없이 캔버스보다 카메라에 가깝고 화면상으로 유의미하게
  겹치는 캐릭터만 0.14초 동안 22% 화면 도트가 남는 디더 실루엣으로 바뀐다.
- 후보는 편집 중 0.35초마다 다시 찾아 중간 입장·스킨 교체도 반영한다. 경계에서 판정이
  깜빡이지 않도록 마지막 가림 이후 0.12초간 상태를 유지하며, 네트워크 상태나 캐릭터 프리팹
  구성은 바꾸지 않는 현재 클라이언트의 렌더링 처리다.
- 화면 투영으로 잡을 수 없는 카메라 뒤쪽에는 카메라 로컬 축 기준 깊이 0.75m, 좌우 0.6m,
  상하 1.0m의 좁은 안전 구역을 둔다. 캐릭터 Renderer 합산 경계가 이 구역에 닿으면 카메라
  평면을 뚫고 보이기 전에 같은 디더 페이드를 미리 적용한다.
- `CharacterDitherFade` 런타임 핸들이 각 비주얼의 Renderer와 원본 sharedMaterials를 보관한다.
  원본 에셋을 수정하지 않고 `DrawingDitherFade` 임시 머티리얼만 적용하며, 가림 해제 후 0.14초
  복귀가 끝나면 원본 배열을 돌려놓고 임시 머티리얼을 파괴한다. 일반 알파 블렌딩이 아니라
  불투명 픽셀 일부를 규칙적으로 버려 여러 신체 메시의 투명 정렬 오류를 피한다.
- 셰이더는 캐릭터 팔레트의 BaseMap/BaseColor와 Cull 설정을 복사하고 URP 주광·환경광·안개를
  적용한다. Resources 아래에 두어 프리팹에 새 직렬화 참조를 추가하지 않아도 빌드에 포함된다.
- Runtime/Editor C# 빌드는 오류 0(기존 경고 2/14), diff 공백 검사는 통과했다. 열린 Unity가
  새 셰이더를 아직 자동 새로고침하지 않아 실제 셰이더 임포트, Play Mode 페이드 외관과 다섯
  캐릭터 스킨별·다중 플레이어 가림 판정 확인은 미실행이다.

## 2026-09-16 — 낮·밤 그림 편집 UI와 고정 카메라 통합

- F로 낮 이젤 또는 밤 그림 편집에 들어가면 `CanvasPainter.BeginEditing`이라는 같은 세션을
  사용한다. 팔레트, 붓 커서, 하단 도구/굵기/단축키 안내, 자유 커서, 무기 차단이 양쪽에서
  동일하게 켜지고 종료 시 함께 정리된다.
- `PlayerCameraController`는 캔버스 정면과 실제 가로·세로 크기, 현재 FOV/화면 비율로 거리를
  계산해 캔버스 전체가 보이도록 카메라를 고정한다. F로 종료하면 기존 1·3인칭 추적으로
  보간 잔상 없이 복귀한다.
- 밤에 동적으로 만들어진 `CanvasPainter`에도 편집 시작 시 `DrawingHud`를 보장한다. 기존에는
  팔레트 HUD가 `Configure`를 거치는 낮 이젤에만 붙었고 하단 상태 UI도 낮만 표시했다.
- 온라인 편집 임대 응답을 기다리는 동안에도 상호작용 잠금을 유지하여 플레이어가 이동하지
  않으며, 승인 실패 시 다음 프레임에 정상 해제된다.
- Runtime/Editor C# 빌드는 오류 0으로 통과했다. 기존 경고는 각각 2개/14개다. Unity Play
  Mode에서 실제 F 입력, 낮→밤 왕복, 여러 해상도 구도 및 온라인 임대 왕복은 미검증이다.


## 2026-09-16 — WaitingRoom Pad 공통 베이스 리팩터링

`ReadyPad`, `SkinChangePad`, `RoomLeavePad`가 `PadBase`를 상속한다. 세 컴포넌트에 중복돼 있던
Pad Trigger·로컬 플레이어 Collider 캐시, Bounds 사전 검사와 `Physics.ComputePenetration`
겹침 판정, `MaterialPropertyBlock` 상태등 갱신을 베이스로 모았다.

`MaterialPropertyBlock`은 각 Pad 인스턴스가 하나씩 소유하며 lazy init 없이 `PadBase.Awake`에서
생성한다. 자식 클래스에는 setter 없는 protected getter만 제공해 참조 교체를 막고, 상태등
갱신은 베이스 메서드를 사용한다.
기존 입력 키, 안내 문구, 콜백 조건, 준비 요청 직렬화, 색상과 Ready 진단 로그는 변경하지 않았다.
Unity Roslyn 응답 파일 기준 Runtime/Editor 전체 소스 컴파일은 오류 0이며, Unity Test Runner와
Play Mode 회귀 검증은 아직 실행하지 않았다.


## 2026-09-17 — 교체 가능한 캐릭터 슬롯 기반 축제 엔딩

- EndingScene에 PF_EndingCelebration을 연결. 일반 우승은 황금 의자+무릎 꿇은3명, 데스매치 우승은 마지막 탈락자가 의자가 되고 다른2명이 무릎 꿇는다. 축제 장식/꽃가루,18초 카메라 이동,우승자의 대표작과 소수점 평점을 포함한다.
- 사용자 정정에 따라 기존 캐릭터별 포즈 베이킹 코드를 제거했다. 현재 캐릭터 에셋 참조 없이 중립 마네킹으로 구도를 표시한다. Character Models의 시각 전용 Humanoid 프리팹,모델별 키/자세별 위치,공유 EndingPoseProfile 세 자산으로 교체한다. 새 모델의 손발 접촉은 실제 모델 확보 후 보정 필요.
- MatchResult에 참가자 ActorLabel/SkinId,직접 그린 최고 평균 평점 작품,최종 결투 패자를 보존한다. 점수 순위와 결투 우승자가 다르거나 닉네임이 중복돼도 식별자로 선택한다. 우승 작품은 매치 전체 최고작과 분리한다. 스킨 조회에서 GameInstance를 생성하지 않도록 수정했다.
- 검증: EndingCelebrationTests+MatchWinnerTests+DuelArenaBoutTests 20/20 통과. 실제 Prefab의 두 분기 렌더4장/배우4명 확인,작품·평점은 카메라7시점 및16:9·3:2·4:3 화면 범위 통과. 새 모델 및 온라인 다중접속 미검증.
- Tools > Ending > Preview Golden Throne / Preview Deathmatch Chair는 Editor 전용 임시 결과 미리보기. 자세한 설정은 [ENDING_CELEBRATION.md](ENDING_CELEBRATION.md). ProjectConfig.asset은 서버/음성 설정으로 이번 작업에서 변경하지 않았다.


## 2026-09-16 — 권위 호스트 백그라운드 성능 모드

WaitingRoom을 포함해 로컬 클라이언트가 실제 권위 호스트 시뮬레이션을 시작하면
`Application.runInBackground=true`, `QualitySettings.vSyncCount=0`,
`Application.targetFrameRate=max(60, SimulationHz)`를 유지한다. 설정 UI 적용이나 포커스 전환으로
런타임 값이 바뀌어도 호스트 역할 동안 다시 고정하며, 권위 종료·호스트 변경·Bridge 파괴 시에는
진입 전 VSync와 목표 FPS를 복원한다.

프로젝트 설정과 `GameInstance`에는 이미 Run In Background가 켜져 있었다. 이번 변경은 그것을
새로 활성화한 것이 아니라, 60Hz 권위 물리와 네트워크 Pump가 VSync 및 낮은 목표 FPS에 묶이지
않도록 호스트 역할의 수명에 맞춰 실행 조건을 고정하는 방어 장치다. OS/GPU가 강제하는
백그라운드 throttling의 제거를 보장하지는 않는다. Runtime/Editor C# 빌드는 오류 0으로 통과했다.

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


## 2026-09-16 — WaitingRoom 우측 상단 방 코드 표시

서버의 기존 6자리 `RoomCode`를 생성 응답에서는 `LobbyService → CreatedRoomInfo`, 입장에서는
선택한 `RoomSummary → RoomService.JoinAsync` 경로로 전달해 `RoomSnapshot.RoomCode`에 보관한다.
플레이어·준비·호스트·방 상태가 갱신돼 새 스냅샷이 만들어져도 코드를 유지한다.

`UI_WaitingRoom`은 유효한 코드가 있으면 화면 우측 상단에 `방 코드  123456` 형식으로 항상
표시한다. 플레이어 목록의 펼침 상태와는 독립적이며, 유효한 코드가 없는 개발/구형 진입
경로에서는 잘못된 RoomId를 대신 표시하지 않고 라벨을 숨긴다. Runtime/Editor C# 빌드는
오류 0으로 통과했다.

## 2026-09-16 — Enter 채팅 전송 후 포커스 해제

WaitingRoom 채팅 입력 중 Enter를 누르면 기존 메시지 전송을 수행한 직후 ESC와 동일하게
입력창 포커스를 해제한다. `InputFocusReleased` 이벤트로 로컬 캐릭터 입력 차단도 같은 흐름에서
즉시 복원한다. 빈 메시지에서 Enter를 눌러도 전송 없이 포커스는 해제된다. Runtime/Editor
C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — WaitingRoom 커서 잠금 방식을 인게임과 통일

플레이어 목록이 닫힌 평상시 WaitingRoom 커서를 기존 `None + hidden`에서 인게임과 같은
`Locked + hidden`으로 변경했다. 따라서 마우스 델타 기반 시점 조작과 중앙 고정 상태가
인게임과 동일하다. Tab으로 목록을 연 동안에만 `None + visible`로 전환하고, Tab 또는 Esc로
닫으면 다시 잠근다. V의 마이크 토글이 카메라 시점 전환과 겹치지 않도록 시점 토글 차단은
커서 잠금 차단과 별도 상태로 분리했다. Runtime/Editor C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — WaitingRoom 게임 시작 버튼 제거와 Esc 목록 닫기

대기방 UI 하단의 `CommandButton` 오브젝트와 스크립트 직렬화 참조를 제거했다. 호스트의
게임 시작 가능 조건은 `UI_WaitingRoom` 내부 상태로 유지하며, StartPad의 E 입력은 기존
`CommandRequested`와 `StartAsync` 경로를 그대로 사용한다.

플레이어 목록은 기존 Tab 토글에 더해 Esc로도 닫을 수 있다. 채팅 입력 중에는 첫 Esc가
채팅 포커스만 해제하고, 채팅 중이 아닐 때 목록이 열려 있으면 Esc가 목록을 닫은 뒤 커서와
플레이어 조작 상태를 복원한다. Runtime/Editor C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — 플레이어 목록 커서 허용과 스킨 버튼 제거

Tab으로 플레이어 목록을 펼친 동안에만 WaitingRoom 커서를 표시한다. 이때 카메라의 자유
시점 회전을 막아 방장이 강퇴 버튼 등 목록 UI를 클릭할 수 있다. Tab으로 목록을 접으면
커서를 다시 숨기고 월드 조작으로 돌아간다.

`UI_WaitingRoomPlayerRow`의 SkinDown/SkinUp 버튼 필드, listener, 이벤트, 순환 계산을 모두
제거했고 `UI_WaitingRoomPlayerRow.prefab`에서도 두 버튼 오브젝트와 직렬화 참조를 삭제했다.
스킨 이름 표시는 유지한다. SkinChangePad의 단계 계산은 `UI_WaitingRoom`이 보관한 로컬
플레이어 스킨 번호와 `CharacterSkinCatalog`를 사용하므로 기존 `SkinChangeRequested`와
서버 변경 경로는 유지된다. Runtime/Editor C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — WaitingRoom 플레이어 목록 Tab 토글

대기방 상단의 플레이어 목록은 더 이상 헤더 클릭으로 열지 않는다. Tab의 Down 입력이
기존 `UI_WaitingRoom.SetExpanded` 경로를 토글하며, 상단 요약 라벨에 `[Tab]` 안내와 현재
펼침 상태 화살표를 표시한다. 채팅 입력에 포커스된 동안에는 Tab 목록 토글을 처리하지
않는다. Runtime/Editor C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — WaitingRoom 키보드 음성·채팅과 커서 숨김

대기방은 마우스 커서를 표시하지 않고 키보드 중심으로 조작한다. V는 기존 음성 채팅의
마이크 버튼과 같은 `VoiceChatService.SetInputMuted` 경로를 호출하며, 음성 버튼 라벨에도
V 단축키를 표시한다. 대기방에서 V는 카메라 시점 토글로 처리하지 않는다.

T를 누르면 채팅 입력창이 포커스를 받고, Enter로 기존 채팅 전송 흐름을 사용한다. T가
채팅 첫 글자로 입력되지 않도록 입력창 활성화는 다음 프레임에 수행한다. 채팅 포커스 중에는
캐릭터 입력과 Ready/Start/SkinChange/RoomLeave Pad 입력을 막으며, ESC는 작성 내용을
유지한 채 채팅 포커스만 해제한다. Runtime/Editor C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — WaitingRoom RoomLeavePad

기존 방 나가기 UI 버튼을 월드 오브젝트 `WaitingRoomLeavePad`로 대체했다. 로컬 플레이어가
영역 안에 들어가면 기존 `UI_InteractionPrompt`에 `Q로 나가기`를 표시하고, Q의 Down 입력을
숨겨진 기존 나가기 버튼과 동일한 `LeaveRequested` 이벤트로 전달한다. 따라서
`RoomService.LeaveAsync`, 처리 중 입력 차단, `RoomExited` 씬 전환은 기존 로직을 그대로 쓴다.

현재 외형은 `PF_ReadyPad`를 재사용하고 붉은 상태등으로 구분한다. 기본 위치는 숲 로컬
`(-12, 0.6, 6.75)`이며 `WaitingRoomEntryPoint` Inspector에서 자동/수동 배치와 Terrain
스냅을 조정할 수 있다. 입력·영역 회귀 테스트를 추가했고 Runtime/Editor C# 빌드는 오류
0으로 통과했다.

## 2026-09-16 — 호스트 Ready Pad를 Start Pad로 전환

대기방 호스트에게 `PF_ReadyPad`는 `WaitingRoomStartPad`로 생성된다. 호스트가 영역 안에
들어가면 기존 `UI_InteractionPrompt`에 `E 키를 눌러 시작`을 표시하고, E의 Down 입력을
`UI_WaitingRoom`의 기존 게임 시작 버튼 이벤트로 전달한다. 따라서 모든 게스트 준비 여부,
처리 중 차단, `RoomService.StartAsync`와 상태 메시지는 기존 UI 로직을 그대로 사용한다.
게스트에게는 기존 Ready Pad 진입/이탈 준비 동작을 유지한다. Runtime/Editor C# 빌드는
오류 0으로 통과했다.

## 2026-09-16 — WaitingRoom Skin Change Pad

대기방 개울 숲에 `WaitingRoomSkinChangePad`를 추가했다. 로컬 플레이어가 영역에 들어가면
기존 `UI_InteractionPrompt`에 `← / → : 스킨 변경`이 표시되고, 좌우 화살표 입력은 현재
로컬 플레이어 행의 기존 스킨 버튼 동작으로 전달된다. 따라서 카탈로그 순환, 처리 중 입력
차단, `SkinChangeRequested`와 `ChangeSkinAsync` 경로를 그대로 사용하며 별도 캐릭터 외형
변경 로직은 추가하지 않았다. 기본 위치는 숲 로컬 `(3.33, 0.6, 11.32)`이고 Inspector에서
자동/수동 배치를 조정할 수 있다. Runtime/Editor C# 빌드는 오류 0으로 통과했다.

## 2026-09-16 — Ready Pad Update 기반 겹침 판정

Ready Pad의 준비 상태 판정은 더 이상 `OnTriggerEnter/Exit` 이벤트에 의존하지 않는다.
매 `Update`에서 Pad 하위의 활성 Trigger Collider와 로컬 플레이어 하위의 활성 Collider를
검사하고, Bounds 사전 검사 후 `Physics.ComputePenetration`으로 실제 겹침을 확정한다.
겹침 상태가 바뀐 프레임에만 기존 준비 상태 요청 루프를 실행한다. `[ReadyPad]` 로그에는
캐시된 Collider 수, 겹침 전환, 준비 요청의 생략·대기·전송·성공 상태가 기록된다.
Runtime 및 Editor C# 프로젝트 빌드는 오류 0으로 통과했다.

## 2026-09-16 — Ready Pad 수동 배치 설정

`WaitingRoomEntryPoint` Inspector에 Ready Pad 배치 설정을 추가했다. 자동 배치를 끄면
`WillowCreekForest` 루트 기준 Local Position과 Yaw를 사용한다. `Snap To Terrain`을 켜면
X/Z는 유지하고 Y를 지면에 맞추며, Local Position Y는 지면 높이 오프셋으로 적용한다.
지정한 X/Z가 Terrain 밖이라 스냅할 수 없으면 기존 평지 자동 탐색으로 되돌아간다.

## 2026-09-16 — 대기방 Ready Pad 자동 준비 영역

대기방 개울 숲에 `PF_ReadyPad`가 런타임 생성된다. 기존 광산 승강장
`PF_TeleportPad`의 외형을 상속한 프리팹 Variant이지만 순간이동 컴포넌트는 제거했고,
2.5×1.8×2.5m Trigger 영역을 넣었다. `ReadyPad` 동작은 생성 시 붙인다. 숲 중심 반경
13~17m에서 경사 10도
이하이고 다른 Collider가 없는 위치를 결정적으로 찾아 배치한다.

초기 구현은 로컬 게스트의 첫 Trigger Enter와 마지막 Trigger Exit로 준비 상태를
변경했으나, 이후 위의 Update 기반 실제 겹침 판정으로 교체했다. 서버 규칙상 방장은
준비 상태 대상이 아니므로 Ready Pad 요청에서 제외한다.
Runtime/Editor 생성 C# 프로젝트는 새 테스트를 포함해 오류 0으로 컴파일했다. 열린 Unity
Editor가 프로젝트를 점유하고 있어 Test Runner·Play Mode·실제 서버 왕복은 미검증이다.

## 2026-09-16 — 메인 맵 물길과 엄폐물 확장

- 추가 인게임 확인: 실행 중 InGameScene의 MapDressing이 WetlandTerrain을 사용하고 새 엄폐물33개가 생성된 것을 확인. 실제 Cottage 4채의 비트리거 충돌체와 신규 엄폐물 bounds 겹침0. MainMap_water_cover_ingame.png로 전체 통합 배치 렌더 확인. 사용자 Play와 플레이어 카메라는 유지하고 임시 촬영 카메라만 생성/제거했다.

- MainMapWetlandsBuilder / Tools > Main Map > Build Waterways and Dense Cover가 기존 PF_MainVillageNature에서 독립 Wetlands/PF_MainVillageWetlands 및 TerrainData를 생성하고 MapLayoutConfig.EnvironmentPrefab에 연결한다. 기반 프리팹/지형은 보존하며 재실행은 기반 원본에서 결정적으로 다시 만든다.
- 4개 굽이치는 개울(중심선 합계 약 216.5m), 수면 y=0.52m, 얕은 하상과 흙 강둑. 기존 Synty 물 ShaderGraph/청록 재질을 복제하고 유속 표현을 0.12로 조정했다. 실제 유체 시뮬레이션이나 물살에 의한 캐릭터 힘은 없다.
- 단단한 엄폐물 33개(바위/석벽/통나무)와 충돌 없는 물가 식생/작은 돌 420개 추가. 큰 엄폐물은 약 1.9~2.6m, 통나무는 1.35m. 원래 생성 식생 중 물에 잠기거나 횡단 출구를 막는 것만 파생 프리팹에서 제거.
- 기존 집/광장/랜드마크/쉼터 및 연결길을 피한다. 개울별 3개 횡단 구간은 양쪽 7m에 고정 장애물을 비워 둔다.
- 검증: Unity C# 컴파일 오류 검색 0. 단독 Play Mode 실제 CharacterController(높이1.8/반경0.35/경사45도) 스크립트 이동으로 양방향 물길 횡단 24/24, 엄폐물 Collider.Raycast 33/33 차단, 집 연결길 신규 엄폐물 침범0/기존 길 높이 변화0, 누락 스크립트0/로컬 ThirdParty 참조0. 실제 무기 발사/온라인 판정/FPS는 미검증.
- Art/references/MainMap_water_cover.png(전체), MainMap_water_cover_close.png(Play Mode 물가) 렌더 확인. 임시 검증 씬 종료 후 InGameScene 복귀 dirty=false.
- 기반 맵을 MainMapNatureBuilder/MainMapDetailBuilder로 다시 만들거나 고친 뒤에는 Wetlands 메뉴도 다시 실행해야 새 연결과 물길이 유지된다. 물가 수동 편집은 재생성 시 덮인다.

## 2026-09-16 — 평가 디버그 UI 활성화 트리거 제거

평가 페이즈 진입 시 카드 자동 표시와 F3 입력 처리를 제거했다. F3 토글 자동 생성과
화면 안내도 제거했으며, 평가 UI·프리팹·테스트용 API는 보존한다. 전시장 구성·결과 컷신과
그림 앞 E 상호작용으로 카드를 여는 경로는 유지한다. Unity Play Mode 검증은 수행하지 않았다.

## 2026-09-15 — 평가 페이즈 목록 UI와 F3 디버그 토글 (당시 구현, 자동 표시·F3은 위 변경으로 제거)

평가 페이즈에 들어오면 해당 라운드 전시 순서의 그림 목록이 자동으로 평가 UI에 열린다.
UI는 최대 네 점을 보관하고 좌우 버튼으로 이동하며, 제출한 점수와 한줄평은 그림별로
복원된다. 등록 후에는 다음 미평가 그림으로 이동하고, 전부 등록한 뒤에도 서버 페이즈가
끝나기 전까지 다시 돌아가 수정할 수 있다. 전시장 그림 앞에서 E를 누르면 그 그림부터
목록을 다시 연다.

Editor 및 Development Build에서는 F3으로 평가 카드만 토글한다. 이 경로는 이미 만들어진
`MatchDirector.CurrentRoundPaintings`만 읽고, 가짜 그림·평가 목록·전시장을 생성하거나
`LockOwnership`을 다시 실행하지 않는다. 표시할 현재 평가 그림이 없으면 경고만 남긴다.
이동 버튼은 기존 제출 버튼 표현을 런타임에 복제하므로 기존 프리팹을 그대로 사용한다.

목록 4개 제한·끝 버튼 상태와 제출값 복원을 검사하는 EditMode 테스트를 추가했다.
생성 C# 프로젝트의 Runtime/Editor 빌드는 오류 0으로 통과했다. Unity 프로젝트가 다른
Editor 인스턴스에 열려 있어 Test Runner와 Play Mode, 실제 멀티플레이는 실행하지 못했다.

## 2026-09-15 — 게임용·연습용 이젤 분리

`PaintingEasel.ParticipatesInMatch`가 정식 게임 이젤을 식별한다. 개울 숲과 대기 마당의
자유 연습용 이젤은 상호작용 기능만 유지하며, 페이즈 종료·라운드 그림 생성·평가·다음
라운드 캔버스 준비에는 참여하지 않는다. 완성 그림은 현재 참가자 소유자당 한 점만 생성된다.

라운드 귀속은 정식 게임 이젤에서 `Painting`을 생성한 순간에만 부여한다. 출처를 증명할 수
없는 `RoundNumber == 0` 그림은 정상 참가자 작품 생성을 막거나 현재 라운드로 자동 승격하지
않는다. 소유권 잠금에서도 현재 라운드·실제 참가자를 다시 검사하고 창작자당 한 점으로
정규화하여, 중복이나 고아 그림이 평가 기둥 슬롯을 차지하지 못하게 한다.

## 2026-09-15 — 라운드별 그림 오브젝트 보관

Dawn과 EvaluateResult가 모두 끝난 때를 라운드 종료로 보고 점수 정산과 그림 보관을
실행한다. 완료 그림은 파괴하지 않고 `Painting.RoundNumber`와 `IsArchived`를 붙여
비활성화하며, `MatchDirector.PaintingArchive`에 라운드별 `PaintingReview`와 실제
`Painting` 참조를 유지한다. 4인 3라운드라면 3개 기록에 그림 4개씩, 총 12개가 남는다.

보관 시 운반·물리·편집·`NetworkCanvasBinding`은 비활성화된다. 과거 우수작은
`Painting.ShowArchived(displaySlot)`로 읽기 전용 전시하고 `HideArchived()`로 다시
숨길 수 있다. 전시 중인 과거 그림도 현재 라운드 소유권 잠금, 완성 그림 생성 및 네트워크
그림 매칭에서 제외한다. 새 낮의 빈 캔버스를 만들 때 `DrawingService`의 전 라운드 스트로크
사본도 라운드당 한 번 비운다. 테스트 코드는 추가했으나 사용자 요청에 따라 실행과 빌드는
생략했다.

평가 기둥은 하단 동·북·서·남의 네 슬롯만 그림용으로 사용한다. 상단 네 곳은 장식 전용이며,
잘못된 평가 목록이 4개를 넘더라도 상단에 추가 그림을 배치하지 않는다. 소유권 잠금과 낮 종료
처리도 `Painting.RoundNumber`가 현재 라운드인 그림만 대상으로 삼는다.

상·하단 변경 직후에는 8개 목록을 먼저 정렬한 뒤 앞의 4개만 남겨, 이전 그림이 앞에 서면
현재 그림의 `ApplyEvaluationPlacement`가 호출되지 않는 회귀가 있었다. 이제
`PaintingReview.RoundNumber`를 목록 생성 시 고정하고, 기둥에도 현재 라운드를 전달하여
**현재 라운드 필터 → 4개 제한 → 셔플 → 하단 이동** 순서로 처리한다. 게시된 각 참조는
`slot/round/paintingId/canvasId` 진단 로그로 확인할 수 있다.

## 2026-09-15 — 한 그림 오브젝트의 광장→집→평가 기둥 이동

낮에 광장 이젤에 걸려 있던 실제 `CanvasFrame`·`Canvas`가 낮 종료 때 복제되지 않고
`Painting`으로 승격되어 소유자 집의 실내 이젤 슬롯으로 이동한다. 온라인
`NetworkCanvasBinding`도 PaintingSurface와 함께 이동하므로 밤 보강·사보타주가 같은
그림과 서버 Drawing 원장을 계속 사용한다. 광장 스테이션은 고정된 받침대로 남고 다음 낮에
새 빈 캔버스와 바인딩을 준비한다.

밤 종료 뒤에는 같은 `Painting` 인스턴스를 평가 기둥 슬롯으로 옮긴다. 평가 표시 override가
늦은 2409/재동기화의 집·소지 위치 반영보다 우선하며, 평가 중 그림 콜라이더와 운반 표현을
꺼서 기둥에서 다시 집어 갈 수 없게 했다. 2900 GameLoop의 Dawn→EvaluationResult에서도
평가 그림 정리와 라운드 정산이 실행되어 다음 낮의 캔버스와 이전 그림이 겹치지 않는다.

검증용 EditMode 테스트 2개를 추가했다(온라인 바인딩 포함 실제 캔버스 identity 유지,
평가 위치 override). 열려 있던 Unity Editor가 런타임·Editor 테스트 어셈블리를 오류 없이
재컴파일하고 domain reload까지 마쳤다. 프로젝트가 이미 열린 상태라 별도 batch Test Runner는
실행하지 않았으며, Unity Play Mode와 실제 2-client 왕복도 미검증이다.



## 2026-09-15 — 스킨 교체 오판 수정 (최신)

방 명단을 모르는 순간 원격 캐릭터가 기본 캐릭터로 갈아끼워지던 문제를 고쳤다.

`RoomCharacterResolver.ForEntity` 는 **답을 모를 때도 `Fallback` 을 돌려줬다.** 방 명단이
없거나(`Room.Current == null`) 그 엔티티가 명단에 없으면 기본 캐릭터를 준다. 그런데
`HostAuthorityCharacterSpawner.Update` 가 **매 프레임** `ForEntity(...) != 서 있는 것` 으로
교체를 판정해서, 명단이 잠시 비는 순간(씬 전환·퇴장) 고양이로 서 있던 사람이 "바뀌었다"로
잡혀 지웠다 세워졌다. 다시 세울 때도 명단이 없으니 **기본 캐릭터로 섰다.**

스킨 0(돼지)을 고른 사람은 `Fallback` 과 값이 같아 증상이 없다. **다른 스킨을 고른
사람에게만** 난다.

이제 `TryForEntity(out ePrefabId)` 가 **명단으로 답할 수 있을 때만** true 를 주고,
`ShouldReplace(entityId, standing)` 이 **확실히 다를 때만** true 를 준다. 모르면 서 있는
것을 그대로 둔다. 오판하던 `HasChanged` 는 제거했다.

검증: EditMode 533개 중 527 통과·0 실패·6 스킵. 명단이 통째로 없는 경우와 그 사람만
빠진 경우 둘 다 테스트로 덮었다.

## 2026-09-15 — 대기방에 화판·거울 복구 (최신)

대기방 개울 숲에 그림 화판과 스킨 거울이 없던 것을 고쳤다. `DevWaitingRoomStage` 가
숲을 세운 직후 `CreekForestLoungeBootstrap.EnsureBuilt` 를 부른다.

`CreekForestLoungeBootstrap` 은 "개울 숲에 화판과 거울을 놓는다. 대기 마당이 하던 일을
이 숲이 대신 맡는다"는 목적으로 이미 있던 것인데, 호출이 `InGameEntryPoint` 한 곳에만
있었다. 개울 숲을 대기방으로 옮길 때(!164) **지형만 가져오고 그 위에 놓이는 화판·거울은
인게임에 두고 왔다.**

인게임과 **같은 Bootstrap 에 같은 인자**를 넘긴다. `WaitingYardConfig` 를 받는 필드를
뚫었지만 비워 두면 기본값을 쓰고, `InGameScene` 도 비어 있어(`fileID: 0`) 동작이 같다.
배치는 Bootstrap 이 알아서 지형에 맞춘다 — 이상적인 링 좌표 둘레에서 평평하고 물길이
아닌 자리를 찾아 내려놓는다.

## 2026-09-15 — 술래잡기용 시야 차단과 탈출로 보강

MainVillageNature의 쉼터/유적4곳에 엇갈린 불투명 돌담을 추가하고 집4채 측면에도
돌담을 배치했다(ChaseCover40개). 낮은 소품 대신 캐릭터 높이의 시야를 가린다.
은신처 양옆의 기존 생성 바위/나무를 정리하고, 반경8m 평탄화/12m까지 경사를 완화해
두 방향 탈출 동선을 확보했다. 해당 구역 주변 식생은 새 지면에 다시 맞췄다.
Play 독립 환경: CC 양측 탈출8/8, 돌담에 의한 시선 차단4/4, 주동선 침범0,
Console error/warning0. 실제 술래잡기 밸런스/멀티플레이/빌드는 미검증.

## 2026-09-15 — Synty 마을 소품 추가

MainVillageNature/Synty_Village_Details에12종72개 소품을 추가했다.
집 옆 정원4, 길가 이정표4, 통나무 쉼터2, 이끼 유적2로 묶었다.
기존 무작위 식생/바위 일부를 쉼터 주변에서 정리해 겹침을 피하고 실제 지형 높이에 배치.
MainMapDetailBuilder.Apply는 소품 갱신, 전체 MainMapNatureBuilder도 같은 작업을 포함한다.
Play 독립 환경에서 기존 길/네 집 접근로의 새 충돌 방해0, 누락 참조0/비공개 의존성0,
Console error/warning0 확인. 실제 서버 방 입장/빌드/FPS는 미검증.
이미지 Art/references/MainMap_synty_details.png 및 MainMap_synty_rest.png.




## 2026-09-15 — 방 코드 입장이 실제로 동작 (최신)

어제 올린 방 코드 입장(!167)이 실제 서버·빌드에서 동작하지 않았다. 원인이 둘이었고
둘 다 고쳤다. **실 서버·빌드본으로 입장 성공을 확인했다.**

**1) 코드를 넣어도 거르기만 했다.** 6자리 코드는 "목록에 없을 때만" 서버에 조회하도록
만들어 놨는데, 공개방은 목록에 이미 있으므로 조회 경로를 타지 않고 목록 필터링만 됐다.
화면상으로는 아무 일도 일어나지 않은 것처럼 보였다. 이제 **6자리 코드는 거르지 않고 바로
입장**한다. 목록에 같은 코드가 있으면 서버에 다시 묻지 않고 그 요약으로 들어가고, 없을
때만 1024 로 조회한다. 숫자가 아닌 입력은 종전대로 제목 검색이다.

**2) 진행 중인 입장의 취소 토큰을 파괴했다.** `JoinRoom` 은 `async void` 라 첫 `await`
에서 제어가 돌아오는데, 그 시점엔 이미 `JoinRoom` 이 자기 `CancellationTokenSource` 를
`_loginCancellation` 에 넣어 둔 뒤다. 코드 조회 핸들러의 `finally` 가 그걸 한 번 더
`Dispose` 해 입장이 조용히 깨졌다. 목록에서 클릭하는 입장은 이 핸들러를 지나지 않아
멀쩡했고, **코드 입장만 죽어 있었다.** 이제 입장으로 넘긴 뒤에는 토큰을 건드리지 않는다.

조회 실패 분기에서도 토큰을 치우고 나간다 — 안 치우면 `_loginCancellation` 이 남아
다음 조회가 영영 막힌다.

## 2026-09-14 — 방 입장은 6자리 코드만 (최신)

방 참가 화면의 숫자 입력을 **6자리 방 코드 전용**으로 되돌렸다. 직전 작업에서 방
번호(`RoomIdentifier`)로도 들어갈 수 있게 넓혔던 것을 제거한다.

방 번호는 `1, 2, 3…` 으로 연속되므로, 찍어 넣는 것만으로 남의 방에 들어갈 수 있다.
방 코드는 100000~999999 중 무작위로 발급되고 방이 사라지면 회수되므로 같은 위험이
없다. 입장 수단은 코드 하나로 좁히는 편이 맞다.

6자리가 아닌 숫자를 넣으면 "6자리 코드를 넣어 주세요" 안내가 뜬다. 코드 조회(1024)와
그 뒤의 입장·비밀번호 흐름은 그대로다.

## 2026-09-14 — 방 번호로도 바로 입장 (최신)

방 참가 화면의 숫자 입력이 **방 코드와 방 번호를 모두 받는다.** 직전 작업은 6자리
코드(100000~999999)만 인정해서, 로그에 찍히는 `room_id=17` 같은 방 번호를 치면 제목
검색으로 빠지며 **아무 일도 일어나지 않았다.**

이제 목록에서 못 찾은 숫자는 이렇게 처리한다. 6자리면 먼저 1024 로 코드 조회를 하고,
성공하면 그 방으로 들어간다. 코드로 없거나 6자리가 아니면 **그 숫자를 `RoomIdentifier`
로 보고 바로 `JoinAsync`** 한다. 없는 번호면 서버가 `RoomNotFound` 를 돌려준다.

범위로 미리 재단하지 않는 이유는, 방이 많아지면 방 번호도 6자리가 되어 둘을 구분할
방법이 없기 때문이다. 코드를 먼저 시도하고 실패하면 번호로 재시도하는 편이 안전하다.

검증: EditMode 전체 532개 완료·실패 0. 실제 서버 왕복은 미검증.

## 2026-09-14 — 인게임을 대기실 숲 그래픽으로 통일

MapLayoutConfig.EnvironmentPrefab에 `MainVillageNature/PF_MainVillageNature`를 연결했다.
대기실 Terrain 레이어/재질 및 실제 식생 인스턴스(안정화 잎 재질 포함)를 재사용한다.
250m Terrain에 완만한 둔덕/혼합 잔디·꽃·흙길, 나무118/바위30/수풀·꽃540/산18개.
집·광장·길·랜드마크 주변은 평지/여유 공간을 유지한다. 기존 집4채와 랜드마크,
시간에 따른 조명은 유지. 이전 균일 스캐터/풀밭은 환경 프리팹이 없을 때만 사용한다.
Play InGameScene에서 새 환경 생성, 네 집 CC 진입/착지, 바닥3481점 충돌,
산 경계360방향, 새 환경 길 방해0, 누락 참조/비공개 의존성/Console0 확인.
실제 멀티플레이/빌드/FPS 측정은 미실시. 화면 `Art/references/MainMap_waiting_style.png`.




## 2026-09-14 — 방을 나가면 시계 probe 를 멈춘다 (최신)

방을 나간 뒤에도 클라이언트가 1초마다 2505 `HostClockProbeRequest` 를 계속 보내
서버 로그에 `host_clock_binding_rejected` 경고가 무한히 쌓이던 문제를 고쳤다.
`HostAuthoritySession` 이 `Room.Exited` 를 구독해 권위 월드와 시간축을 비운다.

원인은 이 세션이 **방을 나간 것을 알 방법이 없었다는 것**이다. `IsSimulating` 은 2601
`SimulationEndedNotification` 으로만 꺼지는데, 2601 은 방에 브로드캐스트되므로 이미
나간 사람에게는 오지 않는다. 세션은 `GameInstance.Update` 가 매 프레임 `Tick()` 하는
앱 수준 객체라 씬이 내려가도, 재접속을 해도 계속 살아 probe 를 보냈다. 2000(입력)은
씬 오브젝트가 보내서 씬과 함께 죽었지만 2505 만 남았다.

방에 종속된 다른 서비스(`EntityIdRegistry`·`PlayerMovementService`·`VoiceChatService`·
`WorldObjectService`·`GameLoopClientService`)는 모두 `Room.Exited` 를 구독하고 있었고
이 세션만 빠져 있었다. 이제 같은 모양이 됐다.

검증: EditMode 테스트 2개 추가(퇴장 후 probe 중단·상태 비움, 재입장 시 재개).
전체 532개 중 526 통과·0 실패·6 스킵(기존 Ignore). 서버·패킷은 건드리지 않았다.

## 2026-09-14 — 방 코드로 방 찾아 입장 (최신)

StartScene 의 방 목록 화면에서 6자리 코드를 넣으면 그 방으로 들어간다. 기존에는 코드 칸이
**이미 불러온 목록을 로컬에서 거르기만** 해서, 목록에 없는 방은 코드를 정확히 알아도
못 들어갔다. 이제 목록에서 못 찾으면 서버에 1024 `RoomFindByCodeRequest` 를 보내고,
1025 로 받은 `RoomIdentifier` 로 기존 입장 경로를 그대로 탄다.

서버는 이 기능을 이미 갖고 있었고(`RoomManager::FindRoomByCode`, 코드 100000~999999 무작위
발급) 클라이언트 코덱만 없었다. `PACKET_SPEC.md` 에도 1024/1025 가 빠져 있어 함께 적었다.

코드로 찾은 방은 비공개 여부를 미리 알 수 없다. 입장을 시도해 서버가 `PasswordRequired`
를 돌려주면 그때 비밀번호 창을 연다. 목록에 같은 방이 있으면 제목·정원이 들어 있는 그쪽
`RoomSummary` 를 쓰고, 없으면 방 번호와 코드만 채운 최소 정보로 들어간다.

검증: 골든 바이트 테스트 3개(요청 8바이트 / 응답 14바이트 / 없는 코드) 추가, EditMode
전체 530개 중 524 통과·0 실패·6 스킵(기존 Ignore). 실제 서버 왕복은 미검증.

## 2026-09-14 — 방 스킨으로 캐릭터 고르기 (최신)

대기실에서 고른 스킨이 그 사람의 캐릭터가 된다. `CharacterSkinCatalog` 가 스킨 번호를
프리팹으로 옮기고, `RoomCharacterResolver` 가 방 명단에서 playerId·entityId 로 스킨을
찾는다. 캐릭터를 만드는 세 곳(로컬 캐릭터 · `HostAuthorityWorldBridge` 의 권위 actor ·
`HostAuthorityCharacterSpawner` 의 원격 표시용)과 인게임이 모두 같은 표를 본다.

표 순서가 곧 스킨 번호다 — 0 돼지 · 1 강아지 · 2 고양이 · 3 병아리 · 4 토끼.
0번이 돼지라 스킨을 고르지 않은 사람은 종전 인게임과 같은 모습이다. 중간에 항목을
끼워 넣으면 그 번호를 이미 고른 사람의 캐릭터가 바뀌므로 새 캐릭터는 뒤에 붙인다.

서버는 `skinIdentifier` 를 검증하지 않고 그대로 중계하므로(`Player::ChangeSkin`) 표 밖의
번호가 도착할 수 있다. 그런 값은 0번으로 접는다. 표나 명단을 못 읽으면 씬이 들고 있던
기본 캐릭터로 물러나 예전 동작이 된다.

대기실 명단 UI 는 `"스킨 3"` 대신 캐릭터 이름을 보여 주고, 좌우 버튼이 표 안에서
순환한다. 스킨을 바꾸면 서 있던 원격 캐릭터를 갈아끼운다 — 게스트 쪽은 스포너의 매 프레임
대조가, 호스트 쪽은 방 명단 변경 알림이 처리한다. **자기 캐릭터를 대기실에서 즉시
갈아끼우는 것은 아직 없다**(카메라·입력·권위 바인딩을 다시 엮어야 한다). 방을 다시
들어가거나 게임을 시작하면 반영된다.

검증: EditMode 테스트 7개 통과(`CharacterSkinSelectionTests`). 프리팹 5종이 같은
CharacterController 규격(0.30/1.65)에 필요한 부품과 Animator 를 모두 가진 것을 확인했다.
실제 방에서 두 명 이상으로 바꿔 보는 Play 검증은 서버가 필요해 미실시.

## 2026-09-14 — 대기실 외곽 바닥 연속성 보강

PF_CreekWaitingRoom의 Terrain40×40m 바깥을 경계±32m까지 연장했다.
ContinuousFloorSupport는 지형 가장자리 높이를 잇는 메시/충돌이며0.5m 겹친다.
최저 지형 아래 y약-2.475에64×64m 보조 BoxCollider 바닥을 추가했다.
개울/기존 Terrain/나무/산/고정 낮/복귀 유지. RepairFloor 메뉴는 바닥만 갱신한다.
Play 독립 환경에서±29.5m/0.5m 격자14161개 하향 충돌 전부 확인,
외곽8곳 CC 착지 확인. Console error/warning0. 실제 네트워크 방 이동은 미검증.


## 2026-09-14 — 개울 숲 대기방 (최신)

StartGame 으로 방에 들어가면 서던 평평한 큐브 바닥과 메인 맵 장식 대신
`PF_CreekWaitingRoom` 개울 숲이 선다. `WaitingRoomScene` 의 EntryPoint 가
`WillowCreekLayout` 을 물고, `DevWaitingRoomStage` 가 `WillowCreekBootstrap` 으로
세운다. 프리팹에 이미 들어 있던 산 충돌/정상 투명벽/`LocalDaylightZone` 하늘/
`FallRecoveryZone` 낙하 복구가 그대로 따라온다. 개울 숲을 세우면 큐브 바닥과
`MapDressingBootstrap` 은 건너뛴다. 배치표가 없으면 기존 동작으로 되돌아간다.

스폰 자리는 추락 복귀가 쓰는 평지(로컬 -2, 0.3, 4)를 기준으로 링 2~7m 를 12방향씩
정해진 순서로 훑어 고른다. 지형 위여야 하고, 경사 25도 이하, 캐릭터 부피만큼 비어
있어야 하며, 복귀 평지와 높이 차 0.6m 이내여야 한다. 로컬 캐릭터·호스트 권위 actor·
원격 표시 캐릭터가 모두 같은 함수를 쓴다.

에디터 실측 검증: 네 슬롯 모두 지형 위, 경사 4.5~15.2도, 물 표면(y=-1.2)보다
1.00~1.31m 위, 슬롯 간 최소 거리 1.04m. 컴파일 error/warning 0.
실제 방 입장 Play, 네트워크 왕복, 빌드는 미검증.
이미지 `Art/references/CreekWaitingRoom_spawns.png`.

대기실 캐릭터를 인게임과 맞췄다. `WaitingRoomScene` 은 100(UnityChanPlayer)을 쓰고
`InGameScene` 은 107(`PF_PigPlayer`)을 써서 대기실과 게임의 모습이 달랐다. 대기실을
107 로 바꿨다. 두 캐릭터는 CharacterController 규격(반지름 0.30 · 높이 1.65)과 부품
구성이 같아 무대 조립에는 영향이 없다. 방 스킨 id(`RoomPlayer.SkinId`)는 서버와 UI
로만 흐르고 프리팹 선택에는 쓰이지 않는다 — 참가자별 캐릭터는 아직 없다.

## 2026-09-14 — 메인 주택 수동 양개문

중앙 기둥 제거 후 남았던 문짝 사이0.27m 틈을 양쪽 문짝 확장으로 닫았다.
MainHouse의 HouseDoor는 manualInteraction으로 DoorLock의 Open/Closed 상태를 따르고
기존 E 문 열기/닫기 프롬프트를 사용한다. 문짝별 BoxCollider로 닫힌 문 통과를 막는다.
Play 독립 프리팹 네 방향 테스트: 닫힘 차단→Interact로 양문±85도 개방→실내 진입→
다시 Interact로 닫힘 차단 확인. 안팎 상호작용 범위, 잠금 상태, Console0 확인.
실제 키 입력 및 네트워크 왕복은 미검증. 이미지 MainHouse_door_closed.png.

## 2026-09-14 — 계단 없는 지면형 주택

후속 요청으로 MainHouse의 높은 데크/계단/난간/받침 메시를 제거했다.
건물/문/실내 가구/현관을1.2m 내려 지면에서 바로 진입하게 했다.
크림색 외벽, 돌 기단/바닥/평평한 현관 테라스를 추가하고 기존 넓은 실내를 유지.
메인 네 채 공통 적용. 배달 존은 현관 앞 z=-5.8, 깃대 높이6.7로 조정.
Play Mode 실제 CC 설정으로 네 집 외부z-8→실내z4→외부 왕복 및 착지 확인,
Console error/warning0. 멀티플레이/빌드는 미실시.
최신 이미지: `Art/references/MainHouse_ground_in_map.png`.

## 2026-09-14 — 메인 맵 공용 확장 주택

`Drawing/Prefabs/MainHouse/PF_MainHouse`를 COTTAGE_CABIN_BIG(641)에 연결해
메인 맵 동서남북 반경48m 네 곳에 배치한다. 기존 Cabin의 폭1.35/깊이1.25배,
높이 유지(바닥 면적1.6875배). 원본 Cabin과 지하 마을 프리팹은 보존했다.
세이지 지붕, 따뜻한 목재, 현관 차양/기둥/꽃 상자/테라스 좌석을 추가하고
실내 가구는 크기를 유지하며 재배치했다. 풀의 집 회피 반경은8→12m.
지하 장식용 House가 메인 주택 생성을 막던 전역 존재 검사를 메인 집 이름 검사로 변경.
Play Mode 네 집 생성, 실제 UnityChan CC 규격(높이1.65/반경0.3/step0.3)으로
네 방향 입구→실내 끝→외부 왕복 확인. 이젤 전시 슬롯/문2개/누락 스크립트0,
Console error/warning0, 원본 private ThirdParty 의존성0. 멀티플레이/빌드는 미실시.
검증 이미지: `Art/references/MainHouse_in_map.png`, `MainHouse_after.png`.

## 2026-09-14 — 기존 Synty 에셋으로 대기방 산 교체

직접 생성한 산 메시 대신 기존 POLYGON Nature Mountain_01/03 24개와
Boulder_01/Cluster_Large_01 바위 40개로 경계를 구성한다. 기존 숲 절벽과 동일한
Reference_LavenderCliff 재질 및 바위 원본 재질을 사용한다. 내부 배치/고정 낮/추락 복귀 유지.
정상 투명 경계는 산에 묻힌 로컬 반경 30m, y=-10~75m의 64개 겹치는 BoxCollider다.
Play Mode 산기슭 충돌 360방향, 정상벽 360방향, 캐릭터 정상 이탈 차단16방향 확인.
누락 참조/Console error/private ThirdParty 의존성 0. 실제 멀티플레이/빌드는 미검증.

## 2026-09-14 — 대기방 산 사면 개선 및 정상 투명벽

산을 9단 사면과 높이/폭이 다른 능선으로 다듬고 산기슭·이끼·바위 재질로 구분했다.
능선(로컬 반경 약 30m)을 따라 64개 겹치는 BoxCollider를 배치했다. 하단은 산 속에
묻히고 상단은 로컬 y=75m까지 이어져 정상에서 바깥으로 넘어가는 것을 차단한다.
평지에는 새 투명벽이 없다. 추락 복귀/고정 낮/대기방 내부 배치는 유지했다.
`Tools > Waiting Yard > Refine Mountains Only`로 산과 정상 경계만 갱신할 수 있다.
Play Mode 정상 위 높이에서 360방향 raycast, CharacterController 16방향 이동 차단 확인.
화면 검토 및 Console error 0. 실제 키 입력·멀티플레이·빌드는 미검증.

## 2026-09-13 — 대기방 산맥 복원·추락 복귀

사용자의 롤백 요청으로 투명벽과 추가 외곽 풍경 60개를 제거하고 이전 산맥을 복원했다.
생성기/산 메시/기존 식생 재질은 변경 전 Git 내용으로 되돌렸으며 고정 낮 조명은 유지한다.
`FallRecoveryZone`과 `CreekFallRecovery.asset`이 맵 아래 로컬 y=-10~-250m,
x/z ±256m의 추락을 잡아 중앙 근처 마른 평지 (-2,0.3,4)로 복귀시킨다.
정중앙은 개울이므로 이 평지를 선택했다. `CharacterMotor.MoveVertical`에서 복귀하며
낙하/넉백 속도 및 폭발 착지 추적을 초기화하고 소지 상태는 유지한다.
호스트·예측 공용 이동 tick 경로에 적용했다. Play Mode 추락 3곳 복귀/착지,
원본 맵/정상 지형 비대상 확인. 롤백 후 프리팹의 산맥/낮 조명/복귀 컴포넌트와
투명벽/추가 외곽 풍경 부재를 확인했다. 이번 롤백에서 Play Mode 검증은 반복하지 않았다.
Console error 0, private ThirdParty 의존성 0. 실제 멀티플레이와 빌드는 미검증.

Last reviewed: 2026-09-13
Reviewed by: Codex (개울 숲 대기방 산 경계·고정 낮 조명; 기존 Drawing 서버 계약 클라이언트
연동 범위 포함) · Claude (설정 UI 구현 진행 상태 추가)

> **이 문서의 신뢰 등급.** 아래 내용은 **파일 시스템과 소스 트리를 읽어서 확인한 구조적
> 사실**입니다. 2026-09-12 Drawing 변경은 C# 런타임/에디터 프로젝트 컴파일, WireCheck, 호스트 권위
> 단위 테스트, C++ 빌드와 Room 테스트, `DummyClient2`의 준비 알림 2소켓 E2E까지
> 확인했습니다. 아래 2026-09-13 설정 변경에는 이 검증 결과가 적용되지 않습니다.
> Unity Play Mode와 실제 Unity 2~4 클라이언트 E2E는 아직 **미확인**입니다.

## 설정 UI 구현 진행 중 (2026-09-13)

- `feat/settings-ui`에서 `SETTINGS_UI.md` 기반 작업이 시작됐다. 설정 값의 current/saved/defaults,
  `json/gameSettings.json` 저장, 화면 설정 적용·복원, 카메라 감도/FOV 적용, Vivox 장치·음량
  경계 및 저장된 InputAction override 적용 경로는 소스에 추가됐다.
- 감도 50은 기존 카메라 값 `0.06f`에 정확히 대응하도록 `1→0.02`, `50→0.06`,
  `100→0.14`의 구간별 선형 매핑을 사용한다. 명세의 단일 선형 `0.02~0.14`는
  50에서 `0.08`이 되어 기존 조작감을 바꾸므로 이 부분은 의도 설명에 맞췄다.
- 문화재돌봄체 TTF·TMP 에셋과 설정 창/모달/토스트/행 4종 코드, 프리팹 7종 생성기 및
  `MainMenuEntryPoint` 연결 코드를 추가했다. 빌더는 1920×1080 기준 보드, 두 줄 헤더,
  중앙 2택 토글, 고정 기본/보조 키 머리말, 조작 그룹/스크롤, 하단 액션과 1040×650 모달을
  생성한다. 설정 창 뒤는 저해상도 화면 캡처를 확대해 흐리고 판과 모달에는 별도 실선 테두리를
  만들지 않는다.
- Player Input은 16개 액션/44개 바인딩으로 확장했고 설정에는 19행을 노출한다. 키보드 행
  이동·탭 복귀·하단 적용, 재바인딩 취소/비우기/금지/경고/중복 검사와 override 저장 경로가
  코드에 들어갔다. QTE의 `Q W E R A S D F`는 고정 안내만 한다.
- 품질 3단계 URP 에셋·AudioMixer·비속어 목록은 설정 UI 빌더가 만들며, 채팅은 수신 원문을
  바꾸지 않고 표시 직전에만 필터링한다. 런타임/에디터 C# 프로젝트는 오류 0개로 컴파일됐다.
  **Unity Editor가 외부 변경을 아직 가져오지 않아 프리팹 생성·씬 저장·Play Mode 검증은
  미완료**다. 따라서 현재 설정 버튼을 완료 상태로 간주하면 안 된다.

## 2026-09-13 — 개울 숲 대기방 산 경계와 고정 낮 조명

거울·화판이 있는 `WillowCreekForest`(원점 y=-900)는 `WillowCreekLayout.EnvironmentPrefab`의
`PF_CreekWaitingRoom`을 생성한다. 기존 배치표/지형/물 참조는 유지하며, 재생성 메뉴는
`Tools > Waiting Yard > Build Creek Waiting Environment`다. 투명벽 대신 틈 없는 산맥의
MeshCollider가 경계를 막는다. 식생 전용 복제 재질은 바람 변형/AlphaToMask를 끄고
LOD 전환을 늦춰 잎 실루엣을 안정화했다. 공용 원본 재질은 수정하지 않는다.
`LocalDaylightZone`은 영역 내부 카메라 렌더 중에만 밝은 하늘/환경광/방향광을 적용하고
원래 조명·안개를 복원한다. 메인 맵의 게임 시간/페이즈에는 영향을 주지 않는다.
Play Mode 텔레포트 함수 왕복, 경계 360방향 raycast 및 캐릭터 16방향 이동 차단,
자정 화면과 렌더 후 환경 복원 확인. 실제 E 키, 멀티플레이, 빌드는 미검증.
로컬 전용 ThirdParty 의존성 27개도 GUID 유지 반출하여 다른 PC에서 누락되지 않게 했다.
최종 프리팹의 private ThirdParty 참조는 0이다. 구운 레퍼런스 메시(938MB)만 저장소에서 빼
씬의 비활성 `WillowCreek_Legacy_Inactive` 가 Missing Prefab 으로 남아 있다.

## 2026-09-11 — 확장 맵 인게임 진입 연결

InGameScene의 개울 엘리베이터가 이제 PF_WillowVillage(120×120m)로 연결된다.
복귀 목적지 오류와 초기 물리 위치 미동기화로 메인 바닥 생성을 건너뛰던 문제를 수정했다.
기존 작은 맵/좁은 경계는 씬에 비활성으로 보존. Play Mode 상호작용 함수 왕복/접지/검색 검증,
실제 키 입력과 멀티플레이 검증은 미실시. 아래 독립 프리팹 미연결 기록은 제작 당시 상태다.

## 2026-09-11 — WillowVillage 확장 프리팹

`Assets/Game/Features/Environment/Prefabs/WillowVillage/PF_WillowVillage.prefab` 제작 완료.
120×120m 연속 지형, 얕은 개울, 외곽 추락 방지 충돌, 가구 23개씩 포함한 Big Cabin 4채.
집 입구를 넓힌 전용 메시를 사용하며 메인 원본 집은 보존했다. 지면 3,364점/경계16개 검사,
Editor CharacterController 진입 4/4, 누락 참조 0 확인. 실제 Play Mode와 성능은 미검증.
독립 프리팹으로 저장했으며 기존 메인 씬/런타임 배치를 교체하지 않았다. 상세는 HANDOFF 참고.

## 2026-09-11 — WillowCreek 환경 프리팹

`Assets/Game/Features/Environment/Prefabs/WillowCreek/PF_WillowCreek.prefab`에 36×36m 개울 숲을
저장했다. 별도 `PF_WillowCreek_Daylight` 조명 프리팹과 편집 가능한 전용 메쉬/머티리얼이 있다.
기존 인게임 씬에는 배치하지 않았다. 누락 참조 0, 지면 raycast 3/3, Editor 렌더 확인;
Play Mode/성능은 미검증. 세부 사용법과 검증 범위는 HANDOFF의 2026-09-11 항목 참고.

## 저장소 상태 (2026-09-07)

- 기본 브랜치 `master`, 통합 브랜치 `develop`. CI가 `master`로의 병합을 `develop`에서만
  허용합니다 (`.gitlab-ci.yml`).
- 작업 브랜치 예: `feat/ending-scene`, `feat/client-packet-codec`,
  `feat/drawing-vector-and-packet-spec`, `feat/playable-characters-and-weapons`,
  `feat/overall_structure`, `feat/ssketch-drawing-combat-slice`, `prototype`.

## 결정된 방향 (2026-09-07)

- **네트워크: C++ 중계 경유 Unity 호스트 권위.** 기획서 §1.4·§8의 "P2P" 표기는 갱신
  대상입니다. 호스트 이탈 시 세션 종료 규칙 자체는 그대로입니다.
- **호스트 판정 담당은 아직 공식 배정 전**입니다. `feature/client-host`를 올린 팀원이
  `HostWorldRunner`·`HostInputBuffer`·`CharacterMotorState`를 이미 만들었으므로 그쪽이
  이어받을 가능성이 높습니다. 해당 범위는 GME-016/017 · CHS-026/027 · CLI-032 ·
  NET-008~012이며 전부 Unity 코드입니다.
- **아이템 등급 출현 확률은 서버 소유이고 시점은 추후**입니다. 클라이언트는 확률이
  아니라 `ItemOfferChange` 필드 모양만 있으면 드래프트 UI를 만들 수 있습니다.
  자세한 내용은 `Docs/Project/Design/GAMEPLAY_SPEC.md`의 "Rank-inverted offer odds".

## 클라이언트 — 확인된 구조

### 방 생성·목록·비밀번호 모달 (2026-09-10 실측)

- 최종 목표 시안은 `Docs/UI/References/room-create-target.webp`,
  `room-list-target.webp`, `room-password-target.webp`이고 상세 계약은
  `Docs/UI/ROOM_BROWSER_UI.md` §14~§18이 소유한다.
- `UI_StartRoomFlow.prefab`과 `UI_StartRoomRow.prefab`은
  `Tools/SSketch/Room Browser UI 재생성`으로 만든다. 세 화면은 KCC 간판체 전용 TMP
  에셋을 쓰며 기본 상태에서는 서로 겹치지 않도록 모두 비활성이다.
- 방 생성 창은 1920×1080 기준 1056×950.4이며 하단에 `뒤로 가기`와 `방 만들기`가
  나란히 있다. 네 설정 컨트롤은 같은 `x=0.32~0.96` 슬롯을 사용하며 입력칸과 선택기의
  폭과 오른쪽 끝이 일치한다. 네 필드는 제목과 위로 올린 버튼 사이에 균등 배치된다.
  Esc는 모달 우선, 그다음 `UIManager.TopWindow` 하나에 전달되며 생성 화면에서는
  `BackRequested`와 같다.
- 생성·비밀방 입장 비밀번호는 입력 단계에서 ASCII 영문/숫자만 허용해 한글 완성형·자모가
  마스킹 문자열로 남지 않는다.
- 목록은 5열×5행, 여섯 번째부터 세로 스크롤이다. 비밀번호 모달은 1920×1080 기준
  **960×648**, 딤은 `rgba(74,70,64,0.60)`이고 배경 입력을 차단한다. 내부 Content는
  확대 전 실제 크기인 약 **630×388**을 유지해 프레임 여백만 넓어진다. 상단 자물쇠는
  양피지의 찢어진 경계 아래에 들어가며 나무 프레임을 침범하지 않는다.
- 목록의 작은 머리말은 `게임 참가`이며, 빈 목록 안내는 표 본문 중앙의 42px 굵은
  글씨로 표시한다. 정상 목록에서는 상태 라벨을 비운다.
- 목록 표는 상단 검색 영역 가까이 올라가 있으며, 그 결과 생긴 표 아래 공간에
  `뒤로 가기` 버튼이 게시판 왼쪽 안쪽으로 배치된다. 표와 버튼 사이 실측 간격은
  38.2px다. 방 제목 열 머리말과 각 행 제목은 가운데 정렬한다.
- 목록 초기 로딩 성공과 뒤로 가기 처리 모두 `UI_StartBG.ShowMainMenu()`로 메인 busy
  상태를 해제한다. 따라서 목록을 닫은 뒤 로딩 문구와 비활성 버튼이 남지 않는다.
- Unity 6000.3.22f1 컴파일 오류 0, 최신 EditMode 회귀 테스트 3/3, 2560×1440 Game
  View에서 생성·빈 목록·5/6행 목록·비밀번호 모달을 확인했다. 이번 작업은 서버·패킷
  계약을 바꾸지 않았다.
- 17차 상하 정렬 수정도 Unity MCP로 프리팹을 재생성하고 EditMode 3/3
  (`4246947d7ebe4fa78f6d3eface621dbe`)과 생성·빈 목록 Game View를 다시 확인했다.
  재생 종료 후 Unity Console 오류는 0건이다.
- 18차 목록 버튼·제목 정렬과 모달 확대도 EditMode 3/3
  (`c176b7e7770746e08d8887911bd62fee`) 및 2560×1440 목록·모달 Game View를 확인했다.
- 19차 외곽 전용 확대 정정과 자물쇠 경계 보정은 EditMode 3/3
  (`ae8ecb4d578045849074200e33dedd55`) 및 2560×1440 모달 Game View를 확인했다.

### 호스트 권위 통신 ID와 웨이팅룸·인게임 이동

- Host 권위 제어는 `2500~2508`, LifeCycle은 `2600~2605`를 사용한다.
  월드 명령/트랜잭션은 InGame/Common의 `2707~2712`를 사용한다.
- TCP 패킷 헤더는 모두 4바이트다. `2100~2105` Drawing도 4바이트 헤더를 사용하며,
  Host 권위 패킷의 correlation 값은 payload 안의 request/sequence 필드가 담당한다.
- 서버가 이미 송신하던 인게임 생명주기 `2602~2605`을 클라이언트 packet ID, DTO,
  codec, registry에 등록했다. `2603`은 25바이트 payload를 기존 4바이트 TCP 헤더로 받고,
  현재 `WorldContext`의 새 `lifecycleRevision`만 `HostAuthoritySession`에 반영한다. 따라서
  `Unhandled packet id 2603` 경고로 건너뛰지 않는다.
- 이동은 `2000→2001 입력(C2H) → Unity 호스트 물리 → 2002→2003 스냅샷(H2C)`으로
  연결했다. 서버는 2000 actor를 UDP endpoint에 묶인 Session/Room
  EntityId와 대조하고, 2002은 현재 host player와 `WorldContext` 세 값을 검사한다.
- 호스트 시계는 `2505→2506(C2H) → 2507→2508(H2C)`로 연결했다.
  Unity 호스트가 마지막 완료 물리 tick과 같은 단조 시계의 t1/t2/tickEnd를 채우며, 서버는
  요청 actor와 현재 권위 host/epoch를 양쪽 hop에서 검증한다. 게스트 입력은 최근 2003의
  `LastResolvedInputTick`보다 최대 12틱까지만 앞서, 시계 응답 유실이나 호스트 프레임 지연이
  256칸 미래 입력 버퍼 포화로 이어지지 않는다.
- Windows에서 서버 UDP 포트가 잠시 닫히며 발생하는 `WSAECONNRESET(10054)`과
  `ConnectionRefused`는 연결 종료가 아니라 datagram 유실로 처리한다. 따라서 수정된
  클라이언트는 서버가 같은 주소·포트로 재시작하면 기존 UDP 소켓의 송수신을 재개한다.
- `CharacterController.isGrounded`는 최근 Move 결과인 읽기 전용 값이므로 수평 Move 전에
  접지 상태를 보존한다. 상세한 호출 순서와 수정 코드는
  `Docs/Project/Troubleshooting/CHARACTER_CONTROLLER_IS_GROUNDED_AND_BELOW.md`에 있다.
- 서버는 `host_authority` 로그 채널을 등록해 입력·snapshot·시계 패킷의 malformed,
  binding/context/sequence reject, relay/socket failure를 기록한다. 첫 정상 패킷 이후 입력 또는
  snapshot이 3초 이상 멈추면 `host_input_stream_silent` 또는
  `host_snapshot_stream_silent`를 남겨 양쪽 원격 캐릭터 정지 원인을 구분할 수 있다.
- 같은 입력 기반 경로를 `WaitingRoomEntryPoint`가 만드는 캐릭터 무대에도 연결했다. 방 생성
  직후 `2502/2600`로 웨이팅룸 권위 세션을 열며, 참가·퇴장·강퇴로 명단이 바뀌면 새 epoch를
  발급한다. 따라서 같은 방 참가자는 준비 중에도 서로의 확정 위치를 보고 움직일 수 있다.
- GameStart는 웨이팅룸의 대기 중 UDP를 비운 뒤 새 인게임 epoch와 ready barrier로 교체한다.
  시작 검증과 상태 변경은 develop의 `Room::PushJob` 단일 처리 흐름 안에서 실행하며, 같은
  Job에서 전원 capability 확인과 `StartHostAuthority`를 수행해 퇴장·준비 변경과의 경합을
  막는다.
  인게임 씬의 `InGameEntryPoint`는 같은 Room 명단으로 캐릭터를 다시 생성하므로, 별도의 좌표
  이전 패킷이나 더미 캐릭터를 사용하지 않는다.
- `HostAuthorityWorldBridge`가 방 명단의 캐릭터를 호스트 물리 월드에 등록한다. 호스트는
  `Physics.Simulate`를 tick당 한 번만 호출하고, 게스트는 2003 확정 상태로 재조정한다.
- 참가자가 퇴장하면 TCP Entity 명단 변경과 같은 프레임에 해당 캐릭터를
  `HostWorldRunner.UnregisterActor`로 권위 시뮬레이션에서도 제거한다. 따라서 서버 Room
  매핑에서 사라진 Entity가 이후 2002에 남아 snapshot 전체를 막지 않는다.
- 명단 변경으로 `2502/2600`가 같은 프레임에 이어져도 `HostWorldRunner`와 로컬 권위 actor를
  파괴·재추가하지 않고 재설정한다. Unity의 지연 `Destroy`와 `[DisallowMultipleComponent]`가
  충돌해 Runner 추가가 `null`이 되던 경로를 막았다.
- `GameReadyNotification`이 로컬 Room 명단보다 먼저 온 경우 PlayerId별 최신 준비 값을
  보류하고 `RoomJoinNotification`에 병합한다. 방 경계에서는 보류 값을 모두 비운다.
- 호스트 자신의 입력은 `PlayerInputStream`이 권위 Runner의 정확한 다음 tick으로 기록해
  `HostAuthorityWorldBridge`에 즉시 제출한다. 2000 송신은 그대로 유지하며, 서버를 돌아온
  동일 2001는 `HostInputBuffer`가 tick·내용 기준으로 중복 제거한다. 따라서 네트워크 왕복으로
  생기던 호스트 입력 지연을 없애면서 권위 물리를 두 번 실행하지 않는다.
- 게스트가 그리는 원격 캐릭터는 물리 root의 별도 캡슐을 최신 2003 확정 위치에 두고,
  시각 모델만 과거 snapshot 사이에서 보간한다. 로컬 `CharacterController` 예측이 화면상의
  상대를 뚫었다가 확정 위치로 되돌아오는 현상을 막기 위한 구조이며, 실제 2클라이언트
  Play Mode 체감 검증은 아직 필요하다.
- 호스트 권위 캐릭터의 몸 방향은 `PlayerMovementConfig.FaceCameraDirection`을 따른다. 현재
  설정처럼 이 값이 꺼져 있으면 호스트 물리와 게스트 예측 모두 입력 이동 방향으로 회전한다.
  로컬 캐릭터의 Animator는 네트워크 tick·reconcile과 분리해 매 렌더 프레임의 로컬 입력을
  단일 writer로 즉시 반영한다. 물리 호스트 actor도 로컬 Animator를 다시 쓰지 않는다.
  1인칭에서 Renderer를 숨겨도 뼈 갱신이 컬링되지 않도록 로컬 Animator만
  `AlwaysAnimate`를 사용한다.
- 게스트 예측 모터는 권위 모터처럼 수평·외력 Move 뒤 수직 Move를 실행해 경사와 접지
  충돌 순서를 맞춘다. reconcile은 과거 확정 위치와 현재 선행 예측 위치를 직접 비교하지
  않고, 입력 재실행 뒤 같은 시간축의 위치로 실제 보정 거리를 계산한다. 화면 offset은
  보정 직전 `VisualRoot.position`에서 이어 받아 30Hz snapshot마다 끊기지 않는다.
- 점프/발사 edge가 이미 기록된 같은 host tick의 뒤쪽 렌더 프레임에 들어와도 버리지 않고,
  실제로 다음 명령에 기록될 때까지 래치한다. 따라서 이동 명령과 타이밍이 겹친 짧은 점프
  입력이 사라져 다시 눌러야 하거나 늦게 반응하는 경로를 막았다.
- 원격 snapshot 버퍼는 8개를 보존해 30Hz snapshot에서 기본 80ms 보간 지점을 충분히
  감싼다. 최신 snapshot 뒤를 짧게 외삽할 때 접지 상태의 음수 Y 유지 속도는 제거해 모델이
  Terrain 아래로 내려가지 않게 한다. 게스트 표시 스포너가 호스트 물리로 전환되며 꺼질 때는
  이미 만든 표시 캐릭터와 충돌 캡슐을 모두 제거한다.
- 권위 모터와 로컬 예측 모터는 수평 `CharacterController.Move` 전에 읽은 접지 상태를
  수직 계산까지 보존한다. 수평 Move가 Below 플래그를 지워도 중력이 접지 중 누적되지 않아
  3000틱 뒤 `MotorVelocityY`가 서버 범위를 벗어나는 경로를 막는다. 실제 공중 낙하는
  50m/s 종단속도로 제한하며, 2601 이후에는 종료된 context의 2505을 보내지 않는다.
- 서버의 캐릭터 `host_snapshot_malformed` 로그에는 `host_tick`, 실패한 `entity_id`,
  `invalid_field`가 포함돼 수직 속도 발산과 패킷 구조 오류를 구분할 수 있다.
- 구형 `3003` 좌표 업로드와 `3004` snapshot은 기본 MessageRegistry, 인게임 엔트리,
  C++ UDP dispatch에서 제거했다. enum/codec만 과거 캡처 회귀 fixture로 남아 있다.
- `2500` capability는 TCP 연결 직후 자동 협상한다. 서버는 참가자 전원이 같은 v3
  schema를 협상하지 않으면 GameStart를 거절하며 구형 좌표 경로로 fallback하지 않는다.
- 공통 캐릭터 상호작용은 클라이언트/서버 모두 `2700~2702`로 통일했다.
- `InGameEntryPoint`에서 `WhaleBootstrap`과 `CatBootstrap` 생성 호출은 주석 처리된
  INACTIVE 상태다. 구현 파일은 남아 있으며, 권위 위치 동기화가 연결되면 재활성화할 수 있다.
- 현재 2002에는 캐릭터 레코드만 실리고 동적 Rigidbody body 목록은 비어 있다. 권총/방망이
  입력의 호스트 명중 판정과 `2709/2710` 확정 트랜잭션도 아직 이 브리지에 연결되지 않았다.
  따라서 이번 완료 범위는 **참가자 이동/캐릭터 충돌의 권위 경로**이며 무기 E2E 완료가 아니다.
- 로컬 `Dog/Cat/Chick/Bunny/Pig` 콘셉트 캐릭터(ID 103~107)는 공통 PigRig 계열 아이템
  캐릭터 모드를 사용한다. `CharacterModeSelector`가 `HeldItemUtility`의 장착 번호 이벤트를
  받아 `604(PICKUP_CLUB) → Bat`, `605(PICKUP_PISTOL) → Gun`, 그 외/홀스터 → Default
  상태로 전환한다. 모드도 이동과 같은 `CharacterStateMachine<TContext>`의
  `Enter/Tick/Exit` 생명주기를 사용하며, 이동 상태 머신은 그대로 병행한다.
  모델별 기본 Animator Controller 참조를 키로 해당 Generic 본 이름에 맞춘 모드 변형을
  선택한다(`DogRig/CatRig/ChickRig/BunnyRig/PigRig`).
  - Bat: UnityChanRPG의 `battle stance`와 `PlayerCombo1@Player`를 각 Generic 계층으로
    베이크한 IDLE/공격을 `Animation/Modes/Bat/animator_motion_bat*`에서 사용한다. 3인칭 클럽 소켓은
    `CharacterRig.RightHand`에 붙고 좌클릭 공격 시 손을 따라간다.
  - Gun: 각 모델 기본 컨트롤러의 이동·IDLE·상체 상태를 유지한 `animator_motion_gun*`에
    `Gunplay.fbx`의 `mixamo` 테이크로 만든 `GunplayAttack`만 `BasicAttack`으로 추가했다.
    권총 좌클릭 발사와 같은 프레임에 공격 트리거가 발생한다.
  - UnityChan 및 구형 BlackCat/Bunny(ID 100~102)는 Generic 리그가 달라 이 모드의 적용
    대상이 아니다. 장착 모드는 아직 로컬 전용이며 원격 무기/공격 애니메이션 네트워크
    동기화는 위의 미완료 범위에 남아 있다.
- 검증: UDP 시계 relay·입력 상한까지 C# 런타임 컴파일 오류 0, 에디터 컴파일 오류 0
  (기존 미사용 이벤트 경고 2), 호스트 권위·방 상태·이동 프로토콜 회귀 **132 tests 통과**.
  WireCheck 145개 단언, C++ Debug 전체 빌드와 Debug `HostAuthorityRoomTests`도 통과했다.
  Release `DummyClient2`로 게스트의 준비 요청에 요청자 응답과 방장 알림이 모두 도착하는
  2소켓 E2E도 통과했다. Unity batch 실행은 Package Manager IPC 실패로 실제 Unity
  Play Mode/E2E를 확인하지 못했다.
- 이동·점프 동기화 문제의 재현 조건, 원인별 수정과 재발 진단 순서는
  [`../Troubleshooting/HOST_AUTHORITY_MOVEMENT_AND_JUMP.md`](../Troubleshooting/HOST_AUTHORITY_MOVEMENT_AND_JUMP.md)에 정리했다.

### 씬과 진입점

`Core/IDs/eSceneId.cs`에 `Start / Loading / Lobby / WaitingRoom / InGame / Ending` 6개가
정의돼 있고, `App/Scenes/`에 대응하는 `.unity` 파일이 모두 존재합니다. 개발용
`NetworkTest.unity`가 추가로 있습니다.

**씬 ↔ 진입점 연결을 GUID로 검증했습니다.** 각 `.unity` 파일이 참조하는 스크립트 GUID를
`App/Runtime/EntryPoints/*.cs.meta`와 대조한 결과 7개 씬 전부 예상대로 붙어 있습니다:
Start→`MainMenuEntryPoint`, Loading→`LoadingSceneEntryPoint`, Lobby→`LobbyEntryPoint`,
WaitingRoom→`WaitingRoomEntryPoint`, InGame→`InGameEntryPoint`, Ending→`EndingEntryPoint`,
NetworkTest→`NetworkTestEntryPoint`.
*(씬에 컴포넌트가 붙어 있다는 사실이지, 실행된다는 뜻은 아닙니다.)*

`Infrastructure/SceneLoading/SceneCatalog.cs`가 `eSceneId` 6개를 씬 이름으로 매핑하고,
미등록 id에는 예외를 던집니다. `ProjectSettings/EditorBuildSettings.asset`에는 그 6개가
전부 `enabled: 1`로 등록돼 있고 `NetworkTest.unity`는 등록돼 있지 않습니다.
→ **씬 추가 시 `eSceneId` · `SceneCatalog` · `EditorBuildSettings` 세 곳을 함께 고쳐야 합니다.**

- ⚠️ 진입점 파일은 9개인데(`MainMenuController`, `MyWorldEntryPoint` 포함) 씬에서 참조가
  확인된 것은 7개입니다. `MyWorldEntryPoint`는 대응하는 `eSceneId`·씬 파일이 없고,
  `MainMenuController`는 `StartScene`에서 직접 참조되지 않습니다. 미사용인지 작업 중인지
  미확인.

#### 메인 화면(StartScene)의 낮·밤 스킨 — 2026-09-09 신규

메인 화면은 **한 벌**이고 그림만 낮·밤으로 갈아 끼웁니다. **간판이 아닌 화면 아무 곳이나
누르면** 바뀌고, 고른 값은 `PlayerPrefs("SSketch.MainPage.Night")`에 남습니다.

- `UI/StartScene/Runtime/MainPageSkin.cs` — 이미지별 낮·밤 스프라이트 짝(+밤 그림이
  없는 것에 걸 색)을 직렬화해 들고 있다가 한 번에 바꿉니다. 경로 문자열이 아니라 GUID
  참조라 그림을 옮겨도 끊기지 않습니다.
- 누르는 자리는 화면을 덮는 투명 버튼 `SkinToggleArea`입니다. **배경 바로 위(자식 1번)에
  깔려 있어** 간판·닉네임 카드·제작진 판보다 아래입니다 — uGUI 는 맨 위 그래픽이 클릭을
  먼저 먹으므로 그것들을 누르면 스킨은 바뀌지 않습니다.
- 짝을 채우는 것은 `Tools/UI/Build Main Page V2`(`Tools/Editor/MainPageUIBuilder.cs`)
  입니다. **배치의 주인은 여전히 이 도구 하나뿐**입니다.
- 밤 그림은 `UI/StartScene/Textures/MainPage/Night/` 8장. 닉네임 간판과 환영 상자는
  밤 그림이 없어 낮 그림을 어둡게 눌러 씁니다.
- **로고만 낮·밤이 같은 그림입니다**(`Logo_dog_v2`). `night_logo.png` 는 낮 로고를 밤
  스타일로 다시 칠한 것이 아니라 따로 그린 그림이라 글자 크기·자간·부제 크기가 모두
  달라, 토글할 때 글자가 눈에 띄게 흔들렸습니다. 상자(750×250)는 3:1 이고
  `preserveAspect` 는 피벗(좌상단) 기준으로 밀기 때문에 캔버스 비율을 맞춰도 종이만
  맞고 글자는 안 맞습니다. **밤 전용 로고를 다시 그린다면** 캔버스가 3:1 이고 글자가
  낮 로고와 같은 자리·같은 크기여야 하며, 그때 `MainPageUIBuilder.ConfigureSkin` 의
  로고 항목에 `NightLogoPath` 를 넣으면 됩니다. `night_logo.png` 는 지금 **쓰이지
  않습니다**(참조가 없어 빌드에도 안 들어갑니다).

간판은 다섯 장에서 **일곱 장**이 됐습니다(위→아래): 게임 호스트(방 생성) · 게임
참가(**랜덤 참가**) · 온라인 플레이(**방 목록**) · 설정 · 제작진 · 닉네임 · 종료.
이전에 꺼져 있던 `RandomJoinButton`·`MakersButton`이 이제 켜져 있습니다.

- **"게임 참가"가 랜덤 참가, "온라인 플레이"가 방 목록입니다.** 간판 글자와 동작이
  헷갈릴 수 있어 적어 둡니다 — 바꾸려면 `ConfigureMenu`에서 두 줄의 스프라이트를
  맞바꾸면 됩니다.
- "제작진"은 씬 안의 `CreditsPanel`을 덮어 띄웁니다(`UI_StartBG.ShowCredits`).
  이름 목록은 `MainPageUIBuilder.CreditNames` — **커밋 로그에서 뽑은 것이라 팀이
  확인해야 합니다.**
- 연결 상태("서버에 연결 중...", "랜덤 참가 중...")는 이제 **환영 상자**에 뜹니다.
  간판에 그림이 깔린 뒤로 버튼 안 라벨이 전부 꺼져 있어 예전 문구가 어디에도 보이지
  않았습니다.

### Drawing 기능 (`Features/Drawing/Runtime/`)

존재하는 스크립트: `CanvasPainter`, `PaintStroke`, `PaintingSurface`, `StrokeRasterizer`,
`Painting`, `PaintingEasel`, `PaintingTouchUp`, `House`, `HouseDoor`, `GamePhase`,
`PhaseController`, `DayNightController`, `DayNightButton`, `AlarmToast`, `RoundPrompt`,
`DrawingSliceBootstrap`, `eBrushType`.

- `AlarmToast`는 2026-09-07부터 `MonoBehaviour`가 아니라 **정적 헬퍼**입니다.
  실제 큐잉·표시는 `UI/Runtime/Toast/`가 맡습니다.
- `HouseDoor`는 거리 기반 자동 개폐 **연출**이며 게임 규칙에 관여하지 않습니다.
  규칙 쪽 문은 `Features/Security/Runtime/DoorLock`입니다. 둘은 별개입니다.
- `Painting`은 더 이상 소유권·배치의 진실을 들고 있지 않습니다. 위 "그림 원장" 절 참고.
- `House.ReceivePainting`은 배치를 **요청**하고 확정된 경우에만 화면을 옮깁니다.
  이전 `Painting.SetHouse`는 삭제됐습니다.
- 온라인 Drawing은 2100/2102/2104 요청을 보낸다. 기존 서버는 stroke/clear 송신자를
  2101/2103 broadcast에서 제외하므로 해당 로컬 결과는 송신 성공 뒤 직접 원장에 반영하고,
  다른 참가자의 notification과 2105 undo는 서버 중계로 반영한다.
- 서버 2800 phase가 `DrawingService.CanEdit`의 단일 기준이다. 2600 simulation start는
  더 이상 임의로 Drawing phase를 열지 않으며 Morning에서는 진행 중 stroke를 닫고 이후
  송신을 막는다.
- Day 종료 시 online live 캔버스의 실제 `CanvasFrame`·`Canvas`와
  `NetworkCanvasBinding`을 같은 `Painting`으로 승격해 집으로 옮긴다. 다음 낮에는 광장
  스테이션에 새 빈 캔버스와 바인딩을 만든다. 창작자는 이젤 owner label과 Room Entity를
  정확히 매핑하며 무작위 owner fallback은 제거했다.

#### 오두막은 들어갈 수 있고 안에 가구가 있습니다 — 2026-09-09 변경

마을 오두막 2종(`PF_CottageCabin_Small` / `PF_CottageCabin_Big`)은 `HouseDoorSplitter` 의
variant 표에서 `Enterable = true, HasFloor = true` 입니다. 문 구멍이 뚫려 있고, 벽 안쪽
면(backface)이 추가돼 있고, 바닥과 계단은 벤더 메쉬에 이미 있습니다. **두 오두막 모두
기둥 위에 올라앉아 있어 실내 바닥이 지면이 아닙니다** — Small 은 y=1.02, Big 은 y=1.20
이고 문 앞에 0.17m 단차의 계단이 있습니다(플레이어 `stepOffset` 0.30m 로 오를 수 있음).

실내 크기(실측): Small 3.6 x 3.8m·천장 4.67 / Big 7.8 x 8.2m·천장 6.88.
문 구멍 폭은 Small 0.8m, Big 은 2짝 문입니다.

2026-09-09 부터 `Interior/Furniture` 안에 가구가 들어 있습니다 — Small 10점, Big 23점,
polyperfect `Fantasy_M` 목재 계열 + 이젤·물감(화가의 작업실 겸 살림). 배치는
`Assets/Game/Tools/Editor/CottageInteriorBuilder.cs` 가 소유하며
`Tools > Third Party > 7. 오두막 실내 가구 배치` 로 다시 만듭니다. **문 분리
(`6. 오두막 문 분리`)를 다시 돌리면 `Interior` 가 지워지므로 이 메뉴를 이어서 눌러야
합니다.** 보행 가능 면적은 Small 4.7m2, Big 29.6m2 (플레이어 캡슐 기준 측정).
가구를 더 넣을 때는 이 수치가 줄어드는 것을 확인하십시오 — Small 은 가구 두 점만 더
놓아도 문 앞에서 갇힙니다.

**Play Mode 실측 (2026-09-09): Big 은 들어가지고 Small 은 못 들어갑니다.**
`InGameSandbox` 에서 실제 `LocalPlayer_UnityChan`(CharacterController r 0.30 · h 1.65 ·
stepOffset 0.30)을 문 밖에 놓고 걸려 보았습니다.

- **Big(`Cottage_East`)**: 문 밖 z=-4.8 에서 방 끝 z=+4.2 까지 걸어 들어갔습니다.
  좌우로도 막힘 없이 이동합니다. **정상 동작.**
- **Small(`Cottage_North`)**: 계단은 오르는데(y 0 → 1.02) **문턱 z≈-0.6 에서 멈춥니다.**
  원인은 문 구멍이 좁은 것과 문턱이 겹친 것입니다 — 통과 가능한 폭이 캐릭터 지름
  0.60m 에 대해 **약 0.75~0.80m** 뿐이고, 그 자리에 바닥보다 **0.25m 높은 문턱**이 있습니다.
  `stepOffset` 을 0.5 까지 올려도, 문턱에 27도 경사 콜라이더를 대 줘도 통과하지 못했습니다.

  이것은 **이번 인테리어 작업과 무관한 기존 형상 문제**입니다(가구는 전부 문에서 떨어져
  있고, 같은 방식으로 만든 Big 은 통과됩니다). `HouseDoorSplitter` 의 variant 표가
  Small 을 `Enterable = true` 로 적어 두었지만 **실제로는 들어갈 수 없습니다.**

  **대응(2026-09-09 결정·확인): 네 채 모두 Big 으로 바꿨고 Play Mode 로 확인했습니다.**
  마을 4채가 모두 `Building_Cabin_Big_Body`(가구 23점)로 서고, 실제 캐릭터가 문 밖에서
  방 안쪽까지 걸어 들어갑니다.
  `DrawingSliceBootstrap.CottageVariants` 가 이제 `COTTAGE_CABIN_BIG` 넷입니다. 집 안에
  그림을 두고 밤에 남의 집에 들어가는 것이 게임 규칙이라(`DoorLock`), 못 들어가는 집이
  절반이면 규칙이 성립하지 않기 때문입니다. 배치 수치는 그대로 둬도 됩니다 —
  `HouseFootprintRadius`(9.5m)가 이미 Big 기준이고, 집 외곽 54.9m < 산 안쪽 면 58m,
  이웃 집 간 거리 67.9m 로 여유가 있습니다.

  `PF_CottageCabin_Small` 과 그 실내 가구는 그대로 남아 있습니다. Body MeshCollider 를
  끄고 벽·바닥을 BoxCollider 로 다시 짜 문 자리를 비우면 이 표를 되돌릴 수 있습니다.

- `Config/PromptConfig.cs` + `PromptConfig.asset` — 라운드 프롬프트 설정. 이 두 파일은
  2026-09-07 기준 **아직 커밋되지 않은 신규 파일**입니다.
- 낮/밤 페이즈 전환의 골격(`PhaseController`, `DayNightController`, `GamePhase`)은
  존재하나 실제 타이밍·라운드 수가 기획서와 일치하는지는 미확인.

### 대기 마당 (`Features/WaitingYard/`) — 2026-09-10 신규

마을 **지하 y = -300** 에 있는 별도 공간입니다. 마을과 XZ 원점을 공유하되 y만 내려
`MapLayoutConfig` 의 산·나무·길 계산과 서로 간섭하지 않습니다. 내려가는 방법은 승강장뿐입니다.

- 형상은 프리팹 한 장 `PF_WaitingYard`(`ePrefabId.WAITING_YARD`) 입니다 — 바닥, 산 14개,
  화판 4개, 거울 4개, 돌아가는 승강장. 조립은 `Tools > Waiting Yard > 대기 마당 프리팹
  다시 만들기`(`WaitingYardBuilder`)가 `WaitingYardConfig` 를 읽어서 합니다. **설정을 바꾸면
  이 메뉴를 다시 눌러야 프리팹이 따라옵니다.**
- `WaitingYardBootstrap.EnsureBuilt` 가 `InGameEntryPoint` 에서 불려 마당을 놓고, 거울에
  담당 캐릭터를, 승강장에 목적지를 넣습니다. `_buildWaitingYard` 를 끄면 만들지 않습니다.
- 실측: 산 안쪽 면 24m(그 안이 돌아다니는 공간), 바닥 반지름 64m, 화판 링 7m,
  거울 링 11m. 화판·거울 링은 모두 45도 오프셋이라 승강장에서 들어오는 180도 방향이
  비어 있습니다.

**화판**은 마을 이젤과 같은 `PAINTING_STATION` 이지만 `PaintingEasel._freeDraw` 가 켜져
있어 페이즈·소유권 검사를 건너뜁니다. 마당에는 낮/밤도 라운드도 없기 때문입니다.
마을 이젤은 이 값이 꺼져 있어 동작이 바뀌지 않았습니다.

**거울**(`SkinMirror`)은 거울 하나가 캐릭터 한 종을 맡습니다(기본: 고양이·강아지·토끼·병아리).
**서버의 `SkinId` 와는 무관하게 로컬 외형만 바꿉니다** — 스킨 번호와 캐릭터 프리팹을 잇는
규약이 아직 없습니다. 캐릭터를 새로 만들지 않고 `CharacterRig.VisualRoot` 아래 외형 계층만
교체한 뒤 `CharacterRig.Rebind`(2026-09-10 신규)로 외형·Animator·머리·양손 참조를 다시
겁니다. 프리팹을 새로 만들면 `PlayerInteractor`·카메라 추적·호스트 권위 바인딩을 전부 다시
걸어야 하기 때문입니다.

**승강장**(`TeleportPad`)은 **임시 · 테스트용**입니다. 마을 (14, 0, 0) 과 마당 도착 지점에
하나씩 서며, 정식 대기실 씬 흐름이 붙으면 `TeleportPad` ·
`WaitingYardBootstrap.BuildVillagePad` · `InGameEntryPoint._buildWaitingYard` 를 지우면 됩니다.

**Play Mode 실측(2026-09-10)**: 마을 승강장 → 마당 도착 → 20.8m 보행 → 산이 22.5m 에서
막음 → 화판 4개 상호작용 가능 → 거울 4개 외형 교체 → 마을 복귀까지 확인했습니다.
다만 키보드 E 가 아니라 코드에서 `Interact()` 를 호출한 검증입니다.

### 그림 원장 (`Features/Drawing/Runtime/`) — 2026-09-07 신규

`ePaintingState`+`ePaintingCommitResult`, `PaintingRecord`, `PaintingLedger`,
`PaintingActors`, `IPaintingAuthority`+`PaintingCommandResult`,
`LocalPaintingAuthority`, `PaintingAuthorityService`. CHS-028 대응입니다.

- **소유권·배치의 진실이 씬 오브젝트에서 원장으로 옮겨졌습니다.** 이전에는 소유자가
  `Painting._ownerLabel`(string), 집이 `CurrentHouse`(House 컴포넌트 참조)라 네트워크로
  내보낼 수 없었습니다. 지금은 전부 `uint` ID이고, `Painting`의
  `OwnerLabel`/`CurrentHouse`/`LastHouse`/`StolenHoldSeconds`는 **원장에서 파생되는
  읽기 전용 속성**입니다 — 기존 호출부 8곳은 그대로 동작합니다.
- `PaintingLedger`는 UnityEngine에 의존하지 않습니다. 상태 변경이 `Commit` 하나만
  지나가며, 와이어가 붙으면 그 자리가 `PaintingChange` 수신부가 됩니다.
- **점수 귀속은 `LastSecuredHouseId`** 기준입니다. 들고 도망치다 떨어뜨려도 마지막
  유효 집이 남습니다 (CHS-007 · EXC-004). "현재 carrier = 소유자"가 아닙니다.
- **경쟁 요청이 한 명에게만 성공합니다.** 홀드 점유, 운반 중 탈취 차단, 운반자만 놓기가
  원장에서 강제됩니다.
- `PaintingActors`가 참가자 라벨(string) ↔ 행위자 ID(uint)를 잇습니다. ID는 참가자
  순서 + 1이며, `MatchDirector`는 건드리지 않았습니다.
- 운반 감속은 `PaintingLedger.CarryMoveSpeedRateBp = 7000`(30% 감소)입니다.
  기획서 §7.3과 CHS-008의 "10%"는 **문서가 뒤처진 것**으로 확인됐습니다 — 10%로는
  체감되지 않아 30%로 상향한 것이 현재 의도입니다. 다만 확정값은 아니며, 기획서가
  "감소율은 집과 집 사이 거리 기준"이라고 적었으므로 맵 확정 시 재조정됩니다.

### Match 기능 (`Features/Match/Runtime/`)

`MatchDirector`, `MatchParticipant`, `MatchResult`, `MatchResultBuilder`, `PaintingReview`,
`MatchIdentity`, `MatchPhaseMap`, `ReviewService`,
그리고 2026-09-09 신규 `ReviewPillar`, `ReviewStand`, `MorningReviewStage`.

- `MatchResult` / `MatchResultBuilder`는 2026-09-07 기준 **작업 중인 신규 파일**입니다
  (엔딩 씬 결과 화면 관련).

#### 아침 평가는 전체 화면이 아니라 마을의 기둥입니다 — 2026-09-09 변경

아침(평가)이 시작되면 마을 한가운데(원점)에 **평가 기둥**이 서고 그 라운드의 그림이
네 방향으로 걸립니다. 다가가 `E`를 누르면 그 그림 하나의 평가 카드가 열립니다.
예전처럼 네 점을 강제로 넘기는 전체 화면 슬라이드쇼가 아닙니다.

- `ReviewPillar` — 기둥을 세우고 그림을 겁니다. 프리팹은 `ePrefabId.REVIEW_PILLAR`(646,
  polyperfect `Fence_Wall_Pillar_Empire`). 그림 자리는 걸 높이에서 **레이캐스트로 면까지
  재서** 잡습니다(팔각 기둥이라 축마다 반너비가 다릅니다).
- `ReviewStand` — 그림 한 점 앞의 `IInteractable`. 문구는 "그림 n"뿐이고 원작자는
  드러내지 않습니다(완전판 §3). 이미 낸 점수는 문구에 남아 다시 눌러 **수정**할 수
  있습니다 — 서버 계약이 같은 (제출자, 대상, 라운드)를 덮어쓰기로 정의합니다.
- `MorningReviewStage` — 기둥과 카드의 조립·정리. `PhaseController`는 열고 닫기만 부릅니다.
- 자리 순열은 `MatchPhaseMap.PromptSeed(ruleRevision, roundNumber)` 씨앗의 결정적
  셔플입니다(xorshift32). **넷이 같은 순서를 보고, 라운드마다 순서가 바뀝니다** —
  고정이면 방향만 보고 원작자를 맞출 수 있습니다.
- 그림은 화면만 옮깁니다(`Painting.ApplyConfirmedPlacement`). 소유권은 밤이 끝날 때
  `LockOwnership`이 이미 확정했고 원장은 건드리지 않습니다.
- `UI_MorningReview`는 이제 **한 점짜리 카드**입니다. `BeginReview(review, prompt,
  slotNumber, slotCount)`이고, 제출·닫기는 이벤트(`Submitted`/`CloseRequested`)로만
  알립니다. ESC로 점수 없이 닫을 수 있습니다.

### 네트워크 (`Infrastructure/Network/`)

- `TCP/` — `TcpTransport`, `TcpNetworkClient`, `INetworkTransport`,
  `ConnectionStateMachine`, `MainThreadMessageQueue`.
- `UDP/` — `UdpTransport`, `UdpNetworkClient`, `UdpPacketEncoder`, `UdpPacketDecoder`.
- `Protocol/`, `Payloads/`, `Requests/`, `Dispatching/`, `Diagnostics/` 하위 폴더 존재.
- `Fusion/` — 파일 **6개**: `FusionSessionManager`, `FusionRoomSession`,
  `FusionCallbacksAdapter`, `NetworkRunnerFactory`, `NetworkPlayerRegistry`,
  `ReconnectFlow`. **6개 전부 본문이 없는 3줄짜리 빈 클래스입니다** (전문 확인).
- `Infrastructure/SceneLoading/FusionSceneLoader.cs`는 빈 스텁은 아니지만 내부에서
  `UnitySceneLoader`로 그대로 넘기기만 합니다.
- `Assets/Game` 전체에서 `Fusion` 문자열이 나오는 파일은 위 4개뿐이고, **Photon
  네임스페이스를 import 하는 코드는 없습니다.** Photon 패키지도 `manifest.json`에
  없습니다(`Assets/ThirdParty/Photon/`에 임포트본만 존재).
  → **Fusion은 현재 쓰이지 않습니다. "Fusion 기반"이라고 서술하지 마십시오.**

### 음성 채팅 (`Features/VoiceChat/Runtime/`)

`VivoxSdkGateway`, `UnityAuthenticationGateway`, `NetworkVivoxAccessTokenClient`,
`ServerVivoxTokenProvider`, `VivoxAccessTokenContracts`. 패키지는
`com.unity.services.vivox 16.11.0`, `com.unity.services.authentication 2.0.0`.
토큰을 서버에서 받아오는 구조. 실제 통화 성립 여부 미확인.

### 시야 방해 (`Features/Combat/Runtime/`) — 2026-09-07 신규

`VisionEffectState`, `PlayerVisionEffects`, `SmokeCloud`. ITM-014 대응입니다.

- `WeaponDefinition`에 `BlindSeconds` / `SmokeSeconds` / `SmokeRadius` 3개를 추가했습니다.
  **기본값이 0이라 기존 20종의 동작은 그대로입니다.**
- 섬광은 `CatalogWeaponDamage.ApplyDirect`(모든 피격의 단일 통로)에서 걸리고, 폭발
  감쇠도 함께 받습니다. 연막은 `ApplyBlast`에서 `SmokeCloud`를 피웁니다 —
  `BlastRadius`가 0이어도 연막은 생깁니다(연막탄은 사람을 밀지 않습니다).
- 연막은 구름 안에 있는 사람에게 매 프레임 짧은 효과를 갱신하는 방식이라, 밖으로
  나가면 갱신이 끊겨 스스로 회복됩니다. 던진 사람도 자기 연막에 갇힙니다.
- `VisionEffectState`는 UnityEngine 비의존이라 회복 곡선을 테스트로 검증합니다.
- 표시는 `OnGUI` 오버레이이며 **프로토타입**입니다. 포스트프로세싱이 붙으면
  `PlayerVisionEffects`만 교체하면 됩니다.

- **카탈로그에 연막탄(C)·섬광탄(C)을 추가했습니다.** 기획서 §4.2 로스터에 있으나
  에셋에 누락돼 있던 두 항목입니다. `IsSpecItem=1`, `Behavior=Projectile`이며
  기존 12종 중 등급 분포는 A 3 / B 5 / C 4가 됐습니다.
- 지속 시간과 반경은 **초기값**입니다 — 연막 8초·반경 6m, 섬광 2.5초·반경 8m,
  쿨타임 8초. 밸런스 확정값이 아니므로 조작해 보고 조정해야 합니다.
- 이펙트 프리팹은 비워 두었습니다(`{fileID: 0}`). `CatalogWeaponFx`가 null을 안전하게
  건너뛰므로 동작에는 지장이 없고, `WeaponCatalogAutoFill`로 채우면 됩니다.

### 기절 게이지 (`Features/Combat/Runtime/StunGauge.cs`) — 2026-09-07 신규

기획서 §4.1 "일정 횟수 이상 공격에 성공할 경우 대상을 기절시킬 수 있습니다"를 수치로
옮긴 것입니다. 한 방 기절이 아니라 **누적 피격량이 가득 찰 때** 기절합니다.

| 값 | 설정 | 의미 |
|---|---|---|
| 가득 | 100 | 이 값에 도달하면 기절 |
| 기절 해제 후 | **50** | 0이 아님 — 깨어난 사람을 다시 눕히기가 절반 |
| 자연 감소 | 초당 1 | 50초면 완전히 비워짐 |
| 맨손 | 10 | 10대 (깨어난 직후엔 5대) |
| 야구방망이 · 권총 | 15 | 7대 |
| 스턴건 · 전기 충격기 | 100 | 한 방 |

- `WeaponDefinition.StunImpact` 추가. **기본값 100**이라 값을 적지 않은 기존 항목은
  예전처럼 즉시 기절시킵니다 — 동작이 바뀌지 않습니다.
- `StunSeconds`가 0인 아이템은 게이지를 올리지 않습니다. 연막탄·섬광탄처럼 기절과
  무관한 순수 방해 아이템이 여기 해당하며, 기획서 §7.1의 "방해용 아이템을 골랐다면
  기절은 손발로"와 맞습니다.
- 폭발 감쇠(`ScaledByFalloff`)가 누적량에도 적용됩니다. 반경 끝에서 스친 사람이 정면
  피격과 같은 양을 받으면 안 되기 때문입니다.
- `StunnableActor`가 게이지를 들고 있으며, 기절 중에는 감소를 멈추고 깨어난 순간
  50으로 되돌립니다.
- ⚠️ **맨손 값(10)은 아직 쓰이지 않습니다.** `PlayerBasicAttackState`가 애니메이션만
  재생하고 명중 판정이 없습니다(CHS-019 미착수). 판정이 붙을 때 연결하면 됩니다.
### Security 기능 (`Features/Security/Runtime/`) — 2026-09-07 신규

잠금장치와 QTE입니다. `SecurityRules`, `eQtePurpose`, `eQteKey`+`QteKeys`,
`QteChallenge`, `IQteChallengeSource`, `LocalQteChallengeSource`, `QteChallengeService`,
`eQteSessionState`+`eQtePressResult`, `QteSession`, `QteRunner`, `QteHud`,
`eDoorLockState`, `eDoorLockKind`+`DoorLockKinds`, `eDoorLockPhase`, `DoorLock`.

- **확정 수치를 코드에 고정했습니다** — 자물쇠 5초 / 도어락 3초 / 탈옥 3초 x 3회 연속,
  `q w e r a s d f` 8키 중 10자, 실패 시 처음부터 (CHS-016 / CHS-017 / PEN-007).
- `QteSession`과 `ToastQueue`는 **UnityEngine에 의존하지 않습니다.** 시간을 호출자가
  넘기므로 EditMode 테스트에서 프레임 없이 규칙을 그대로 검증합니다.
- **키 시퀀스 생성 주체는 호스트/서버입니다**(팀 합의). 와이어가 없어 지금은
  `LocalQteChallengeSource`가 임시로 만들며, 이것은 조작감 확인용이지 보안 경계가
  아닙니다. `QteChallengeService.SetSource`로 교체할 자리를 열어 두었습니다.
- 문 상태는 `Closed / Open / Locked` 3종뿐입니다. **파괴 상태와 내구도는 없습니다** —
  "해제 방식에 따라 해제될 뿐 직접 파괴하는 것은 없다"가 확정 사항이므로
  와이어의 `DoorChange.durability`와 `state=3 broken`은 쓰지 않습니다.
- 상태 변경은 `DoorLock.ApplyAuthoritativeState` 하나로만 지나갑니다. 와이어가 붙으면
  이 메서드가 `DoorChange` 수신부가 됩니다.
- **기존 `HouseDoor`와는 무관합니다.** 그쪽은 거리 기반 자동 개폐 연출이고 건드리지
  않았습니다.
- `DrawingSliceBootstrap`이 라이벌 집에 자물쇠/도어락을 번갈아 설치합니다.
  `EnsureRivalPaintings`와 같은 **테스트 픽스처**이며, 아이템 드래프트(ITM-001)가
  붙으면 함께 사라집니다.
- **상호작용 흐름은 접근 → 선택 → 결과입니다**(기획 확정). 잠금장치에 상호작용하면
  `eDoorLockPhase.Choosing`으로 들어가 두 선택지를 보여 주고, `E`는 QTE, `G`는 억지로
  열기, `ESC`는 그만두기입니다.
- **QTE 실패는 선택 단계로 되돌아옵니다** — "맨 처음, 잠금장치에 접근했을 때처럼".
  문 앞에서 튕겨 나가지 않으므로 다시 다가가는 조작을 반복하지 않습니다.
- **QTE 성공은 경보를 울리지 않습니다**(조용히 통과). 억지로 열기만 경보가 갑니다.
- 억지로 열기는 **잠금 종류별로 시간이 다릅니다** — 자물쇠 1초, 도어락 2초(CHS-018 확정).
  등급이 높은 잠금장치가 QTE(3초 vs 5초)와 억지로 열기(2초 vs 1초) **두 경로 모두**에서
  더 버티므로, 방어 아이템의 등급 차이가 어느 쪽으로 뚫든 일관되게 드러납니다.
  값은 `SecurityRules`에 있고 `DoorLockKinds.ForceOpenSecondsFor`가 해석합니다.
- E를 억지로 열기에 쓸 수 없는 이유 — 선택 단계에서 E는 "QTE 시도"이고, QTE가 시작되면
  시퀀스 키이며, `PlayerInteractor`가 E 홀드 1초를 그림 절도에 쓰고 있습니다.
- `QteRunner`는 시작한 프레임의 입력을 무시합니다. E로 QTE를 열면 그 E가 첫 시퀀스
  글자로 소비되어 시작하자마자 실패하기 때문입니다.

### UI Toast (`UI/Runtime/Toast/`) — 2026-09-07 신규

`ToastMessage`, `ToastQueue`, `ToastPresenter`. CLI-009 대응입니다.

- 이전 `AlarmToast`는 문자열 하나를 덮어써서 경보가 겹치면 앞엣것이 유실됐습니다.
  이제 큐잉·병합(`(3회)` 표기)·순차 표시를 하며, `AlarmToast`는 문구를 만들어 큐에
  넣는 정적 헬퍼로 바뀌었습니다(`MonoBehaviour` 아님).
- 표시는 여전히 `OnGUI`이며 **프로토타입 UI**입니다. 정식 `UIToast` 프리팹이 생기면
  `ToastPresenter`만 교체하면 되고 큐 규칙은 그대로 씁니다.

### 시야 방해 (`Features/Combat/Runtime/`) — 2026-09-07 신규

`VisionEffectState`, `PlayerVisionEffects`, `SmokeCloud`. ITM-014 대응입니다.

- `WeaponDefinition`에 `BlindSeconds` / `SmokeSeconds` / `SmokeRadius` 3개를 추가했습니다.
  **기본값이 0이라 기존 20종의 동작은 그대로입니다.**
- 섬광은 `CatalogWeaponDamage.ApplyDirect`(모든 피격의 단일 통로)에서 걸리고, 폭발
  감쇠도 함께 받습니다. 연막은 `ApplyBlast`에서 `SmokeCloud`를 피웁니다 —
  `BlastRadius`가 0이어도 연막은 생깁니다(연막탄은 사람을 밀지 않습니다).
- 연막은 구름 안에 있는 사람에게 매 프레임 짧은 효과를 갱신하는 방식이라, 밖으로
  나가면 갱신이 끊겨 스스로 회복됩니다. 던진 사람도 자기 연막에 갇힙니다.
- `VisionEffectState`는 UnityEngine 비의존이라 회복 곡선을 테스트로 검증합니다.
- 표시는 `OnGUI` 오버레이이며 **프로토타입**입니다. 포스트프로세싱이 붙으면
  `PlayerVisionEffects`만 교체하면 됩니다.

⚠️ **카탈로그에 연막탄·섬광탄 항목이 아직 없습니다.** 20종 중 어디에도 값이 들어 있지
않아 실제로는 발동하지 않습니다. Unity에서 `WeaponCatalog.asset`에 항목을 추가하고
위 3개 수치를 채워야 동작합니다.

### 그 외 기능 폴더

`Authentication`, `Combat`, `Environment`, `InGame`(Dialogue/Drawing/Gallery/Placement/
Quest/Shop/UI/World), `Lobby`, `Map`, `Player`, `PlayerMovement`, `Room`.

## 서버 — 확인된 구조

`Server/Server/` 아래:

- `Handler/` — `Connect`, `Room`, `Chat`, `Voice`, `Heartbeat`, `HostAuthority`, `Utils`
- `Packets/` — `Connect`, `Room`, `Chat`, `Voice`, `Heartbeat`, `Movement`, `HostAuthority`
- `Model/` — `Player`, `Room`, `Movement`, `Voice`; Room 안에 권위 context, ready barrier,
  snapshot/revision 멱등 원장이 있다.
- `Network/UDP/`, `Session/`, `Utils/Logging/`

`DummyClient`(테스트 케이스: Connect / Heartbeat / Packet / Room / Voice)와
`DummyClient2`(`run-e2e.ps1`)가 프로토콜 검증 경로입니다. `DummyClient2 --once`는 같은 방의
두 소켓에서 게스트 준비 응답·방장 준비 알림과 채팅 broadcast를 함께 확인합니다.

- 연속 이동과 호스트 시계는 별도 Movement handler가 아니라 `Network/UDP/UdpService`가 직접
  처리한다. 실행 중 dispatch는 2000, 2002, 2505, 2507을 받으며 3003 좌표 업로드 case는
  제거됐다.
- 서버는 2026-09-08 Debug x64 전체 빌드와 `HostAuthorityRoomTests` 실행을 통과했다.

## 알려진 문서 불일치

| 문서 | 문제 |
|---|---|
| `Client/Docs/PROJECT_STRUCTURE.md` | 2026-09-07 갱신됨. 그 이전 판은 "UnityChan Mafia" / `Assets/_Project` 구조를 서술하고 있었고 실제와 달랐습니다. |
| `Client/Docs/Network/TCPNetworks/TCPNetworkStructure.md` §5 | 24바이트 `LIRI` 헤더 / Big Endian 서술은 **폐기**. `PACKET_SPEC.md`가 대체한다. 일반 TCP는 4B, v3 신규 패킷은 8B, UDP는 8B이며 모두 Little Endian이다. |
| `Client/Docs/Project/Archive/Prototype/**` | 전부 프로토타입 기준. 경로·클래스 이름 신뢰 불가. |

## 서드파티 에셋 정책 (확인됨)

`Client/.gitignore`와 `git ls-files` 기준:

- `Assets/ThirdParty/<팩>/` — 임포트 원본. **팩 이름별로** 무시되며 커밋하지 않습니다
  (polyperfect, Synty, Suriyun, Cute Humanoid Animals, Hovl Studio, VFXPACK…, ARTnGAME,
  Epic Toon FX, ithappy, Town Music Pack Volume 2). `Assets/Allsky/`,
  `Assets/StreamingAssets/Textures/`도 같은 이유로 무시됩니다.
- `Assets/ThirdPartyUsed/` — 실제로 쓰는 파일만 골라 **커밋합니다**. 현재 683개 추적 중.
- 예외: `ThirdParty/` 아래 `UnityChan/`(136개), `Photon/`, `ImportedAssets/`는 이미
  커밋돼 있어 그대로 둡니다 — `.gitignore` 주석에 의도적이라고 적혀 있습니다.
- Asset Store가 팩을 프로젝트 최상위로 다시 임포트하므로 `Assets/<팩>/` 형태의 방어용
  무시 규칙도 함께 있습니다. 새 팩을 넣으면 **두 경로 모두** 추가해야 합니다.
- 자세한 내용: `Client/Docs/THIRD_PARTY_ASSETS.md`.

### 2026-09-07 임포트분 — 이동 완료 ✅

Asset Store 기본 경로(`Assets/` 최상위)로 임포트됐던 팩 5개, 합계 약 **622MB**를
`ThirdParty/` 아래로 옮겼습니다.

| 옮긴 곳 | 용량 | 내용 |
|---|---:|---|
| `ThirdParty/Kevin Iglesias/Human Animations` | 241MB | 휴먼 애니메이션 |
| `ThirdParty/YummyGames/Interaction Mocap Animations` | 184MB | 상호작용 모캡 |
| `ThirdParty/key_lock` | 130MB | 열쇠·자물쇠 프롭 |
| `ThirdParty/Raise Creation/Pick Up & Grab Pack` | 63MB | 들기·잡기 애니메이션 |
| `ThirdParty/GameInputControllerIconsFree` | 3.5MB | 키보드·마우스 입력 아이콘 |

- **실행 방법:** `ThirdPartyPackRelocator`에 5건을 등록하고 Unity에서 실제로 돌렸습니다.
  Dry Run 결과 `성공 5 / 건너뜀 6 / 실패 0`, 본 실행 후 Console **에러 0건**.
  `AssetDatabase.MoveAsset`을 썼으므로 GUID는 유지됐습니다.
- `key_lock`은 `Assets/asset_store/`라는 껍데기 폴더 안에 있었습니다. 껍데기를 벗겨
  `ThirdParty/key_lock`으로 옮기고 빈 `asset_store`는 도구가 정리했습니다.
- `.gitignore` 규칙은 원본 경로와 `ThirdParty/` 목적지 **양쪽** 모두 등록돼 있습니다
  (Asset Store 재임포트 방어). 이동 후 `git check-ignore`로 5경로 재확인 완료.
- 이동 시점에 각 팩 GUID 40개씩 표본으로 확인한 결과 `Assets/Game`에서 참조하는 곳은
  **0건**이었습니다 — 깨질 참조가 없는 상태에서 옮겼습니다.
- ⚠️ `key_lock`은 130MB 중 111MB가 노멀맵 PNG 두 장(64MB, 47MB)입니다. 여기서 뭔가를
  `ThirdPartyUsed/`로 승격한다면 `.png`는 LFS 대상이 아니므로(`.gitattributes`는
  `tga/fbx/psd/ai`만) 텍스처를 줄이거나 LFS 규칙을 먼저 추가해야 합니다.
- `ProjectSettings/Packages/com.unity.testtools.codecoverage/Settings.json`이 새로
  생겼고 무시 대상이 아닙니다(Vivox 쪽 Settings.json은 무시 규칙 있음). 커밋할지
  판단이 필요합니다.

## 테스트

`Assets/Game/Tests/` 아래 C# 파일 **23개** (대부분 `Tests/Editor/`). 확인된 파일 예:
`ChatProtocolTests`, `HeartbeatTests`, `MessageDispatcherTests`, `LoginFlowTests`,
`CharacterSnapshotBufferTests`, `EntityIdRangeTests`, `InteractionProtocolTests`,
`NetworkDebugTransportTests`, `ConnectionEventThreadTests`.

**아래는 이번 호스트 권위 연결 전의 2026-09-07 EditMode 기록(189개 중 4개 실패)입니다.**
현재 변경은 별도 MSBuild/회귀 runner로 검증했으며 Unity Test Runner 전체 재실행은 UPM
IPC 실패로 하지 못했습니다.

| 실패한 테스트 | 메시지 | 성격 |
|---|---|---|
| `PacketDecoderTests.size가_헤더보다_작으면_프로토콜_위반이다` | `Expected: <ProtocolViolationException> / But was: null` | **헤더 규격 불일치.** 테스트는 8바이트 헤더를 가정(`size=5`면 위반)하지만 TCP 코드는 4바이트라 `size=5`가 적법 → 예외가 안 남 |
| `PacketGoldenTests.브로드캐스트_sequence는_0이다` | `Expected: 13 / But was: 14` | 같은 원인 계열. `PacketHeader.Size(4) + 9 = 13`을 기대하지만 실제 프레임은 14바이트 |
| `PlayerMovementServiceTests.입장과_퇴장이_원격_목록에_반영된다` | `나간 사람이 남았다` | **로직 결함.** 방 인원이 바뀔 때 나간 엔티티가 `Remotes`에서 제거되지 않음 |
| `UdpMovementIntegrationTests.서버는_Entity별_최신_상태만_들고_있는다` | `WaitForDatagrams(2)` 실패 | 두 번째 datagram이 테스트 서버에 도달하지 않음. 전송 throttle 의심 |

- 앞의 2건은 아래 "헤더 규격 불일치"와 같은 뿌리입니다. 문서·코드·테스트가 3파전입니다.
- 뒤의 2건은 `feat: 플레이어 이동 로직 구현`(`e542d5c`) 계열의 최근 작업 영역입니다.
- 4건 모두 문서 이관·에셋 이동 작업과 무관한 **기존 실패**입니다.

## 헤더 규격 — 현재 구현

- 기존 로비/일반 TCP: `size u16 + packetId u16` = 4B.
- v3 신규 TCP(`2100~2105`, `2500~2504`, `2600~2601`, `2707~2712`):
  위 4B 뒤 `sequence u32` = 8B.
- UDP: 항상 8B.

클라이언트 decoder는 packetId로 TCP header 크기를 선택하고, 서버는 공통 선두 4B로 framing한
뒤 9100번대 고정 구조체의 8B header까지 검사한다. 4100/7010번대 서버 handler는 아직 없다.

## 씬 흐름 — Play Mode 실측 (2026-09-07)

Play Mode에서 `GameInstance.Instance.Services.SceneFlow.Load(eSceneId)`를 직접 호출해
전 구간을 이동했습니다. **전 구간 Console 에러·경고 0건.**

| 단계 | 결과 | 루트 오브젝트 수 |
|---|---|---:|
| StartScene (진입) | 로드 성공 | 5 |
| → LobbyScene | 전이 성공 | 3 |
| → WaitingRoomScene | 전이 성공 | 8 |
| → InGameScene | 전이 성공 | 47 |
| → EndingScene | 전이 성공 | 2 |

- 런타임 서비스 조립 확인: `GameInstance.Instance` / `Services` / `SceneFlow`
  (`SceneFlowManager`) / `UI` / `Login` / `Lobby` / `Room` 전부 non-null.
- `eSceneId` 6개 전부 `Application.CanStreamedLevelBeLoaded == true`.
  `NetworkTest`는 false(빌드 미등록) — 의도된 상태입니다.
- ⚠️ **한계:** 씬 로딩 기계장치와 각 씬 진입점의 초기화가 에러 없이 도는 것까지만
  확인했습니다. **버튼 클릭·서버 응답으로 이어지는 실제 사용자 흐름은 검증하지
  않았습니다** — 전이를 코드로 직접 호출했기 때문입니다.

## 빌드 — 실측 (2026-09-07)

Windows64 개발 빌드가 **성공**합니다.

| 항목 | 값 |
|---|---|
| 대상 / 백엔드 | `StandaloneWindows64` / Mono |
| 소요 시간 | 225초 (셰이더 변이 컴파일이 대부분) |
| 산출물 크기 | 576MB / 355개 파일 |
| 에러 | **0** |
| 경고 | 50 (전부 서드파티 obsolete API 계열) |
| 포함 씬 | 등록된 6개 전부 |

- 산출물은 저장소 밖 임시 폴더에 만들었습니다. 저장소에는 아무것도 남기지 않았습니다.
- `My project_BurstDebugInformation_DoNotShip` 폴더가 함께 생성됩니다. 개발 빌드의
  Burst 부산물이며 배포 대상이 아닙니다.
- ⚠️ 제품명이 `SSketch`가 아니라 **`My project`** 로 남아 있습니다
  (`ProjectSettings > Player > Product Name`). 배포 전에 고쳐야 합니다.

## 검증되지 않은 것 (다음 사람이 채워야 할 부분)

- **UI·서버로 구동되는 실제 사용자 흐름.** 위 표는 코드로 강제 전이한 결과입니다.
- 서버-클라이언트 실제 접속·방 입장·이동 동기화 성공 여부 (서버 미기동).
- Vivox 음성 통화 성립 여부.
- PlayMode 테스트(EditMode만 실행했습니다).
- 성능·프로파일링 자료 없음.
# 인게임 ESC 메뉴 — 2026-09-16

InGameEntryPoint에서 인게임 메뉴 설치 프리팹을 자동 생성한다. ESC로 계속하기·설정·나가기 메뉴를 열며 기존 설정 프리팹을 재사용한다. 메뉴 중 로컬 입력을 차단하고 멀티플레이 시뮬레이션은 계속한다. 방 퇴장 후 연결을 정리하고 Start 씬으로 돌아간다. 그림 작업·다른 UI의 ESC 동작을 우선하며 메뉴 UI는 씬 종료 시 해제한다.

메뉴 편집: `Assets/Game/UI/Prefabs/UI_InGameMenu.prefab`. 연결 편집: `Assets/Game/UI/InGame/Resources/UI_InGameMenuInstaller.prefab`. 런타임/Editor 코드 컴파일 및 직렬화 참조 검사 완료. Unity Test Runner·실제 Play Mode·서버 퇴장 왕복은 아직 확인하지 않았다.
- 2026-09-21: 일반 인게임 `UI_DayStatus`의 오늘의 주제 카드를 화면 우측 상단 기준으로 배치했다. 340px 카드에 우측 26px, 상단 16px 여백을 유지한다.
## 2026-09-22 — 평가 결과 화면 닫기와 재진입

- 결과 화면은 마지막 그림으로 넘기는 순간 닫기 버튼과 ESC로 닫을 수 있다. A/D 키 안내는 `UI_InteractionPrompt`에 표시하며, ESC 안내는 닫기가 가능한 동안만 같은 키 힌트 목록에 표시한다.
- 결과 화면을 닫으면 평가대 상호작용이 유지된다. 그림 앞에서 E를 누르면 해당 그림부터 결과 화면을 다시 연다. 서버의 다음 페이즈가 시작되면 전시와 결과 화면을 정리한다.

## 2026-09-22 — 게임 폰트 Binggrae 통일

- 게임 씬·프리팹의 TMP 폰트 참조를 `Binggrae SDF`로 교체하고, 기존 Bold 에셋 사용처는 `Binggrae-Bold SDF`로 교체했다. 연결된 머티리얼과 아틀라스 참조도 함께 갱신했다.
- 두 TMP Settings의 기본 폰트, 런타임 폰트 로더, IMGUI 및 레거시 UI Text를 Binggrae로 변경했다. 두 Binggrae TMP 에셋은 동적 다중 아틀라스를 사용한다.
- 게임 영역의 직렬화된 이전 폰트 참조와 Unity 기본 Arial 참조가 남지 않은 것을 정적 검색으로 확인했다. Unity Play Mode 및 빌드 렌더링은 아직 확인하지 않았다.
- Binggrae 적용 후 잘리던 대기방 방 코드 Label은 높이 64, 폭 130으로 늘리고 한 줄 표시·자동 크기 조절을 적용했다. 설정창 메인 제목은 높이 80, 설정 항목 제목 줄은 높이 48로 늘렸으며 행 높이와 주변 배치를 맞췄다. 프리팹과 생성 코드에 같은 값을 반영했다.
- 인게임 날짜·시간·주제·목표 HUD 텍스트와 그림 그리기 패널의 주제·선 굵기·붓 종류·되돌리기 텍스트를 `Binggrae-Bold SDF`로 변경했다. 그리기 패널의 `오늘의 주제` 제목은 낮 주제 카드와 같은 5.7도로 기울인다.
- 그리기 패널의 실제 주제 내용도 제목과 같은 5.7도로 기울인다. 밤 우측 상단 주제 카드의 제목만 좌표 `(56.3, -74.1)`, 최대 글자 크기 22로 적용하고 낮에는 원래 값으로 되돌린다. 페이즈 전환 UI의 `낮`·`밤`·`아침`도 Bold 폰트를 사용한다.
- 평가하기 UI 점수 라벨은 초기값과 슬라이더 변경값을 공백 없이 `N점`으로 표시한다.
