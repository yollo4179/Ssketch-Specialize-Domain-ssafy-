# UnityChan Mafia 프로젝트 구조

## 기본 원칙

- 프로젝트에서 직접 만드는 새 에셋과 코드는 `Assets/_Project` 아래에 둔다.
- 에셋스토어 및 외부 패키지는 현재 위치에 유지한다. 이미 씬과 프리팹이 참조하는 파일을 한꺼번에 옮기면 GUID 참조가 깨질 수 있다.
- 새 기능은 `Managers`에 계속 추가하지 않고 `Scripts/Features/<FeatureName>` 단위로 묶는다.
- 전역 수명이 필요한 서비스만 `Core/Bootstrap`에서 생성한다. 씬의 플레이어, 카메라, UI는 각 씬이 소유한다.
- 외부 AI API의 키와 비밀값은 Unity 빌드에 저장하지 않는다. Unity는 우리 백엔드만 호출하고, 백엔드가 외부 AI API를 호출한다.

## 디렉터리 역할

```text
Assets/_Project
├─ Animations/Characters       캐릭터 애니메이션과 Animator Controller
├─ Art
│  ├─ Characters              직접 만든 캐릭터 이미지/텍스처
│  ├─ Drawing                 그림판 브러시, 캔버스 관련 이미지
│  ├─ Environment             맵과 배경 아트
│  └─ UI                      아이콘, 패널, 버튼 스프라이트
├─ Audio/{BGM,SFX,Voice}
├─ Data
│  ├─ Json                    개발용 정적 JSON
│  └─ ScriptableObjects       클라이언트 설정과 밸런스 데이터
├─ Prefabs/{Characters,Gameplay,UI}
├─ Scenes
│  ├─ 00_Bootstrap            영속 서비스만 시작하는 씬
│  ├─ 10_Title                시작 화면
│  ├─ 20_Lobby                방 생성/입장/대기
│  ├─ 30_Game                 실제 마피아 게임
│  └─ 90_Dev                  플레이어, 카메라, 그림판 단독 시험
├─ Scripts
│  ├─ Core
│  │  ├─ Bootstrap            앱 진입점과 전역 서비스 조립
│  │  ├─ Events               기능 사이 메시지
│  │  ├─ GameFlow             라운드 및 게임 상태 전이
│  │  └─ SceneFlow            씬 전환
│  ├─ Features
│  │  ├─ Title                시작/종료 화면
│  │  ├─ Lobby, Room          매칭과 방 상태
│  │  ├─ Player, Camera       UnityChan 이동과 시점
│  │  ├─ Drawing              그림판과 이미지 제출
│  │  ├─ Mafia, Voting        역할/라운드/투표 규칙
│  │  ├─ EmotionAnalysis      감정 평가의 게임 규칙과 표시
│  │  └─ Results              결과 화면
│  ├─ Infrastructure
│  │  ├─ Networking
│  │  │  ├─ Clients           백엔드 HTTP/WebSocket 구현
│  │  │  └─ Contracts         요청/응답 DTO
│  │  ├─ Persistence          로컬 저장 구현
│  │  └─ Serialization        JSON 변환
│  ├─ Presentation/UI         여러 기능에서 공유하는 UI 기반 코드
│  ├─ Shared                  작고 안정적인 공용 코드
│  ├─ Editor                  Unity Editor 전용 코드
│  └─ Tests/{EditMode,PlayMode}
├─ Settings                   Input Actions 등 프로젝트 설정 에셋
└─ VFX
```

폴더가 너무 깊어지는 것을 피하기 위해 파일이 한두 개뿐일 때는 기능 폴더 바로 아래에 둔다. 한 종류의 파일이 세 개 이상 생길 때 `Runtime`, `UI`, `Data` 같은 하위 폴더를 추가한다.

## 런타임 구조

`Bootstrap`은 앱 전체에서 정말 하나여야 하는 객체만 만든다.

- `SceneFlowService`: Title → Lobby → Game 전환
- `BackendClient`: 우리 백엔드와 통신
- `GameSession`: 현재 사용자, 방, 역할, 라운드 식별자 보관
- 필요해질 때 `AudioService`, `SaveService` 추가

플레이어, 카메라, 그림판, 투표 UI는 전역 싱글턴에 넣지 않는다. 해당 씬 또는 기능 프리팹이 만들고 파괴하도록 한다. 기능 사이의 연결은 직렬화 필드, 작은 인터페이스, 이벤트 중 하나를 사용한다.

AI 감정 평가 흐름은 다음 경계를 지킨다.

```text
Drawing feature → BackendClient → SSAFY 팀 백엔드 → 외부 AI API
                                      ↓
EmotionAnalysis feature ← 평가 DTO ← 결과 저장/검증
```

## 기존 Managers 처리

현재 `Managers`는 기존 RPG를 실행하기 위한 레거시 진입점으로 유지한다. 새 마피아 기능을 여기에 추가하지 않는다. 점진적으로 옮길 때는 다음 순서를 따른다.

1. 새 Title/Dev 씬은 새 Bootstrap만 사용한다.
2. 씬 전환을 하나의 `SceneFlowService`로 통일한다.
3. UI, Player처럼 씬 오브젝트를 캐시하는 매니저부터 씬 소유 컴포넌트로 옮긴다.
4. 마지막에 데이터/저장 서비스를 인터페이스 뒤로 옮긴다.

## 오늘의 최소 동작 목표

기존 에셋을 최대한 활용해 아래 순서로 한 줄을 먼저 완성한다.

1. `LoginScene`의 기존 `GameStart_Btn`으로 `GameplayScene`에 진입한다.
2. `90_Dev` 또는 `GameplayScene`에 UnityChan 프리팹 하나를 배치한다.
3. `Features/Player`에 이동 컴포넌트를 두고 WASD 이동과 중력을 확인한다.
4. `Features/Camera`에 1인칭 카메라 컴포넌트를 두고 UnityChan의 머리 또는 별도 `CameraAnchor`를 추적한다.
5. 플레이 중 커서를 잠그고, Escape로 해제한다.

완료 기준은 시작 버튼 한 번으로 게임 씬에 들어가고, WASD 이동과 마우스 시점 회전이 되며, 플레이어 몸체와 카메라가 서로 떨리지 않는 것이다. 그림판, 방 통신, AI 평가는 이 수직 슬라이스가 안정된 뒤 기능별로 붙인다.

## 네이밍 규칙

- 씬: `00_Bootstrap`, `10_Title`, `20_Lobby`, `30_Game`, `90_PlayerCamera_Dev`
- 프리팹: `Player_UnityChan`, `UI_Title`, `UI_DrawingCanvas`
- 컴포넌트: `PlayerMotor`, `FirstPersonCamera`, `TitleView`
- 서비스/클라이언트: `SceneFlowService`, `BackendClient`, `EmotionApiClient`
- DTO: `SubmitDrawingRequest`, `EmotionAssessmentResponse`

처음부터 모든 폴더에 Assembly Definition을 넣지는 않는다. 기존 `Assembly-CSharp` 코드와의 참조 방향을 정리한 뒤 `Core`, `Features`, `Infrastructure` 경계가 안정되면 추가한다.
