# Client 프로젝트 구조

*최종 갱신: 2026-09-07 — 실제 `Assets/Game/` 트리 기준으로 재작성.*

> 이 문서의 이전 판은 `Assets/_Project` 아래 "UnityChan 마피아" 구조를 서술하고
> 있었습니다. 그 구조는 채택되지 않았고 이 저장소에 존재하지 않습니다.
> 관련 설계 문서는 `LIRI_ARCHITECTURE.md`와 `LIRI_FINAL_ARCHITECTURE.md`입니다.

## 기본 원칙

- 우리가 직접 만드는 코드와 에셋은 전부 `Assets/Game/` 아래에 둔다.
- 서드파티는 **두 폴더로 나눈다** (자세한 내용 `THIRD_PARTY_ASSETS.md`):
  - `Assets/ThirdParty/<팩 이름>/` — 임포트 원본. **커밋하지 않는다.** `.gitignore`가
    팩 이름별이므로 새 팩을 넣으면 무시 규칙을 추가한다. Asset Store가 프로젝트
    최상위로 다시 임포트하므로 `Assets/<팩 이름>/` 방어 규칙도 함께 넣는다.
  - `Assets/ThirdPartyUsed/` — 실제로 쓰는 파일만 골라 **커밋한다**.
  - 예외: `ThirdParty/` 아래 `UnityChan/`, `Photon/`, `ImportedAssets/`는 이미 커밋된
    상태로 유지한다.
- 이미 씬·프리팹이 참조하는 파일을 탐색기로 옮기면 GUID 참조가 깨진다.
  **에셋 이동은 반드시 `AssetDatabase.MoveAsset`**(에디터 도구)으로 한다.
- 새 기능은 전역 매니저에 얹지 않고 `Features/<FeatureName>/` 단위로 묶는다.
- 전역 수명이 필요한 서비스만 `App/Runtime/Bootstrap`에서 만든다. 씬의 플레이어,
  카메라, UI는 각 씬이 소유한다.
- 외부 AI API 키와 비밀값은 Unity 빌드에 넣지 않는다. Unity는 우리 서버만 호출하고,
  서버가 외부 API를 호출한다.

## 디렉터리 역할

```text
Assets/Game
├─ App                        앱 조립과 씬 진입점
│  ├─ Runtime/Bootstrap       AppCompositionRoot, AppServices, GameInstance,
│  │                          SceneAppBootstrap — 전역 서비스 조립
│  ├─ Runtime/EntryPoints     씬별 진입점 (씬 하나당 하나)
│  ├─ Runtime/Flow            AppFlowManager — ⚠️ 현재 빈 클래스(스텁)
│  ├─ Runtime/Profile         UserProfileManager, LocalProfileStore
│  ├─ Runtime/Session         UserSessionManager
│  ├─ Config/CatalogAssets    프리팹·아틀라스 카탈로그 에셋
│  ├─ Prefabs, Editor
│  └─ Scenes                  제품 씬 (아래 표)
├─ Core                       엔진·기능에 의존하지 않는 계약과 기본 타입
│  ├─ Contracts               Artwork, Assets, Input, Navigation, Network,
│  │                          Player, Pooling, UI 인터페이스
│  ├─ Events                  기능 사이 메시지
│  ├─ IDs                     eSceneId, ePrefabId, UIId, AtlasId, ItemId, PlayerId
│  ├─ Lifecycle
│  └─ StateMachines
├─ Features                   기능 단위. 각 폴더 안에 Runtime/Config/Prefabs/…
│  ├─ Authentication          로그인
│  ├─ Combat                  전투
│  ├─ Drawing                 그림판, 캔버스, 페이즈, 집/이젤
│  ├─ Environment             맵 오브젝트와 연출
│  ├─ InGame                  Dialogue, Gallery, Placement, Quest, Shop, UI, World
│  ├─ Lobby, Room             방 목록·생성·입장·대기
│  ├─ Map                     맵 설정
│  ├─ Match                   라운드 진행과 결과 집계
│  ├─ Player, PlayerMovement  캐릭터 상태·입력·이동
│  └─ VoiceChat               Vivox 음성
├─ Infrastructure             바깥 세계와 붙는 구현
│  ├─ Network                 TCP, UDP, Protocol, Payloads, Requests,
│  │                          Dispatching, Diagnostics, Fusion(스텁)
│  ├─ Backend                 DTO, Repositories, Serialization
│  ├─ AssetManagement         Catalogs, Pooling
│  ├─ SceneLoading            SceneCatalog
│  ├─ Audio, Input, Navigation, AI, Artwork, Assets, Pooling
├─ Shared                     여러 기능이 함께 쓰는 리소스
│  └─ Fonts, Materials, Shaders, Prefabs, Audio, Animations
├─ UI
│  ├─ Runtime                 Core, Registry, Navigation, Atlas, Toast — UI 기반 코드
│  ├─ Derived                 실제 화면 (UI_* 클래스)
│  ├─ Views/Common, Prefabs, Atlases
│  ├─ StartScene, WaitingRoom 화면별 리소스
│  └─ NetworkDebug            개발용 디버그 UI
├─ Tools                      Editor 도구, Runtime 도구, 샌드박스 씬
└─ Tests                      EditMode, PlayMode, Editor
```

폴더가 깊어지는 것을 피하기 위해 파일이 한두 개일 때는 기능 폴더 바로 아래에 둔다.
한 종류가 세 개 이상 생기면 `Runtime`, `Config`, `Prefabs` 같은 하위 폴더를 만든다.

## 씬

| `eSceneId` | 씬 파일 | 진입점 |
|---|---|---|
| `Start` | `App/Scenes/StartScene.unity` | `MainMenuEntryPoint` |
| `Loading` | `App/Scenes/LoadingScene.unity` | `LoadingSceneEntryPoint` |
| `Lobby` | `App/Scenes/LobbyScene.unity` | `LobbyEntryPoint` |
| `WaitingRoom` | `App/Scenes/WaitingRoomScene.unity` | `WaitingRoomEntryPoint` |
| `InGame` | `App/Scenes/InGameScene.unity` | `InGameEntryPoint` |
| `Ending` | `App/Scenes/EndingScene.unity` | `EndingEntryPoint` |
| — | `App/Scenes/NetworkTest.unity` | `NetworkTestEntryPoint` (개발용) |

기능 단독 시험은 제품 씬이 아니라 `Tools/Scenes/`의 `DrawingSandbox.unity`,
`InGameSandbox.unity`에서 한다.

씬을 추가할 때는 `eSceneId`, `Infrastructure/SceneLoading/SceneCatalog`,
`ProjectSettings/EditorBuildSettings.asset` 세 곳을 함께 갱신한다.

## 런타임 구조

`App/Runtime/Bootstrap`은 앱 전체에서 정말 하나여야 하는 것만 만든다.

- `AppCompositionRoot` / `AppComposition` / `AppServices` — 서비스 조립
- `GameInstance` — 앱 수명 동안 유지되는 인스턴스. `GameInstance.Instance.Services`로
  `SceneFlow` / `UI` / `Login` / `Lobby` / `Room` / `UserProfile` 등에 접근한다.
- `UserSessionManager`, `UserProfileManager` — 현재 사용자·세션

씬 전이는 `Infrastructure/SceneLoading/SceneFlowManager`가 담당한다
(`services.SceneFlow.Load(eSceneId)`). `App/Runtime/Flow/AppFlowManager`는 **이름만
있고 본문이 없는 빈 클래스**이므로 여기에 전이 로직이 있다고 오해하지 말 것.

플레이어, 카메라, 그림판, UI는 전역 싱글턴에 넣지 않는다. 해당 씬의 진입점이나 기능
프리팹이 만들고 파괴한다. 기능 사이 연결은 직렬화 필드, `Core/Contracts`의 작은
인터페이스, `Core/Events` 중 하나를 쓴다.

프리팹 생성은 직접 `Instantiate` 하지 않고 카탈로그를 거친다:

```text
원본 Model(FBX) → Visual 프리팹 → 완성형 GameObject 프리팹
   → PrefabCatalog에 등록 → ePrefabId로 조회
   → PrefabFactory.Create() 또는 PoolScope.Rent()
```

자세한 규칙은 `ASSET_MANAGEMENT_IMPLEMENTATION.md`, `PREFAB_AUTHORING_RULES.md`,
`Pool.md`, `Project/Technical/ASSET_분류기준문서.md`.

## 네트워크 경계

```text
Features/*  →  Core/Contracts/Network  →  Infrastructure/Network/{TCP,UDP}
                                              ↓
                                        C++ 서버 (Server/)
```

- 와이어 규격의 원본은 저장소 루트 `PACKET_SPEC.md`다. 코드와 다르면 **문서를 먼저
  고쳐 합의한 뒤** Unity 코덱과 C++ 코덱을 함께 바꾼다.
- `Network/TCPNetworks/TCPNetworkStructure.md` §5의 24바이트 `LIRI` 헤더 / Big Endian
  서술은 폐기됐다. 현재는 8바이트 헤더 / Little Endian이다.
- `Infrastructure/Network/Fusion/`의 6개 클래스는 전부 **본문 없는 3줄짜리 빈 클래스**이고,
  `SceneLoading/FusionSceneLoader`는 `UnitySceneLoader`로 넘기기만 한다. Photon
  네임스페이스를 import 하는 코드는 없고 패키지도 `manifest.json`에 없다.
  **Fusion을 쓰고 있다고 서술하지 말 것.**

AI 평가 흐름의 경계는 다음을 지킨다.

```text
Drawing 기능 → Backend 클라이언트 → 우리 서버 → 외부 AI API
                                        ↓
Match/Review 기능 ← 평가 DTO ← 결과 저장·검증
```

## 네이밍 규칙

실제로 쓰이고 있는 규칙이다.

- 열거형 ID: `eSceneId`, `ePrefabId`, `eBrushType` — 소문자 `e` 접두사
- 값 타입 ID: `PlayerId`, `ItemId`, `UIId`, `AtlasId`
- 씬: `StartScene`, `LobbyScene`, `WaitingRoomScene`, `InGameScene`, `EndingScene`
- 씬 진입점: `<Scene>EntryPoint`
- UI 화면 클래스: `UI_WaitingRoom`, `UI_MorningReview`, `UI_RoomChat` — `UI_` 접두사
- 서비스/매니저: `AppFlowManager`, `UserSessionManager`, `SceneCatalog`
- 네트워크: `TcpTransport`, `UdpNetworkClient`, `UdpPacketEncoder`, `I*` 인터페이스는
  `Core/Contracts`에

Assembly Definition은 아직 쓰지 않는다. `Core`, `Features`, `Infrastructure` 사이의
참조 방향이 안정된 뒤에 추가한다.
