# LIRI Unity 클라이언트 아키텍처 제안

이 문서는 기존 `Managers` 레퍼런스를 그대로 확장하지 않고, InGame·Photon 마피아·사용자 그림·AI 평가 기능을 수명과 책임에 따라 분리하기 위한 기준이다. 새 프로젝트에 적용할 설계안이며, 현재 UnityChanRPG 코드를 변경하는 문서는 아니다.

## 1. 먼저 결론

`GameInstance`와 `AppServices`를 함께 사용하는 방향은 맞다. 다만 둘 다 프록시(Proxy)는 아니다.

- `GameInstance`: Unity의 `Awake`, `OnDestroy`, `DontDestroyOnLoad`를 담당하는 앱 수명 호스트
- `AppRuntime`: 전역 서비스와 현재 세션 Scope의 실제 소유자
- `AppServices`: 앱 전역 서비스만 모아 놓은 타입이 명확한 컨테이너
- `AppFlow`: 로그인, 월드 입장, 방 입장, 로그아웃 같은 최상위 흐름
- `Scope`: 특정 수명 동안 객체를 소유하고 종료 시 한 번에 정리하는 객체
- `Context`: 씬 안의 Transform과 컴포넌트 참조를 묶는 객체

다음처럼 모든 코드에서 접근하면 기존 `Managers`와 차이가 없다.

```csharp
GameInstance.Instance.Services.UI.Show(...);
GameInstance.Instance.Services.Pools.Get(...);
GameInstance.Instance.Services.Backend.Send(...);
```

`GameInstance`와 `AppServices`를 직접 조회할 수 있는 곳은 Bootstrap, `AppFlow`, Scene EntryPoint 정도로 제한한다. 일반 Gameplay 클래스는 생성자나 `Initialize`를 통해 필요한 객체 하나만 전달받는다.

```csharp
// 나쁜 예: 숨겨진 전역 의존성
GameInstance.Instance.Services.Pools.CreateScope(SceneId.InGame);

// 좋은 예: 이 클래스가 무엇을 사용하는지 선언에 드러난다.
public sealed class LocalPlayerSpawner
{
    private readonly PrefabFactory _prefabs;
    private readonly PlayerAssetCatalog _catalog;

    public LocalPlayerSpawner(PrefabFactory prefabs, PlayerAssetCatalog catalog)
    {
        _prefabs = prefabs;
        _catalog = catalog;
    }
}
```

## 2. 용어와 네이밍 기준

`Coordinator`라는 이름은 반드시 사용할 필요가 없다. 팀에서 바로 이해할 수 있는 `Flow`를 사용하는 편이 낫다.

| 접미사 | 책임 | 예시 |
|---|---|---|
| `Flow` | 여러 단계의 진행 순서와 상태 전환 | `AppFlow`, `MafiaGameFlow`, `SceneFlow` |
| `Service` | 재사용 가능한 기능 또는 외부 기능 연결 | `AssetService`, `AudioService` |
| `Manager` | 실제 객체 집합과 수명 관리 | `PoolManager`, `UIManager` |
| `Scope` | 특정 수명의 객체를 소유하고 일괄 정리 | `UserSessionScope`, `FusionRoomScope` |
| `Context` | 현재 씬/플레이어의 Unity 참조 묶음 | `InGameContext`, `LocalPlayerContext` |
| `System` | 한 기능의 게임 규칙 | `VotingSystem`, `RoleSystem` |
| `Client` | HTTP, WebSocket 같은 외부 통신 | `BackendApiClient`, `ArtworkImageClient` |
| `Repository` | 데이터 저장과 조회 | `InventoryRepository` |
| `Registry` | ID와 런타임 객체의 매핑 | `NetworkPlayerRegistry` |
| `Factory` | 객체 생성 | `PrefabFactory`, `FusionRoomFactory` |
| `Presenter` | UI 표시 상태와 사용자 동작 연결 | `DrawingPresenter` |
| `Controller` | 입력을 받아 한 대상의 동작 제어 | `OfflinePlayerController` |

`I` 접두사는 실제 C# 인터페이스에만 사용한다.

```text
IAssetService          interface
AssetServiceBase       abstract class
AddressableAssetService concrete class
```

## 3. 소유 관계와 참조 관계

아래 도식에서 의미는 다음과 같다.

```text
A ◆── B   A가 B를 생성/소유하며 A 종료 시 B도 정리한다.
A ──→ B   A가 B를 빌려 사용하지만 B의 수명을 책임지지 않는다.
[Scene]   Unity 씬이 수명을 소유한다.
```

### 앱 전체 구조

```text
@AppRoot [DontDestroyOnLoad]
└─ GameInstance (MonoBehaviour)
   ◆── AppRuntime
       ├─◆── AppServices
       │     ├─◆── IAssetService
       │     ├─◆── PrefabFactory
       │     ├─◆── PoolManager
       │     ├─◆── SpriteAtlasService
       │     ├─◆── UIManager
       │     ├─◆── InputRouter
       │     ├─◆── AudioService
       │     ├─◆── SceneFlow
       │     │     └─◆── ISceneLoader
       │     ├─◆── BackendApiClient
       │     ├─◆── ArtworkEvaluationService
       │     ├─◆── UserSessionFactory
       │     └─◆── FusionRoomFactory
       │
       └─◆── AppFlow
             ├─→ AppServices
             ├─◆── Current UserSessionScope (로그인 후에만 존재)
             └─◆── Current FusionRoomScope (Photon 방 안에서만 존재)
```

`GameInstance`는 실제 기능을 제공하지 않는다. `AppRuntime` 생성과 종료만 담당한다.

```text
GameInstance에 넣지 않는 메서드
├─ AddInventoryItem
├─ SpawnPlayer
├─ StartMafiaRound
├─ EvaluateArtwork
└─ OpenShop
```

### 로그인 사용자 Scope

```text
UserSessionScope
├─◆── PlayerSession
│     ├─ UserId
│     ├─ ProfileState
│     ├─ InventoryState
│     ├─ EquipmentState
│     ├─ ArtworkCollectionState
│     └─ GalleryLayoutState
├─◆── InventoryService
├─◆── EquipmentService
├─◆── ArtworkCollectionService
└─◆── UserDataRepository
      └─→ BackendApiClient
```

로그아웃할 때 `UserSessionScope.Dispose()`를 호출하면 사용자 상태 구독, 저장 대기 작업, 캐시를 함께 정리한다.

### Photon 방 Scope

```text
FusionRoomScope
├─◆── NetworkRunner / Fusion Session
├─◆── RoomConnectionState
├─◆── NetworkPlayerRegistry
├─◆── ReconnectFlow
└─◆── Room CancellationTokenSource
```

`FusionRoomScope`는 연결과 방 수명만 담당한다. `StartMafiaRound()` 같은 게임 규칙은 갖지 않는다.

### InGame 씬

```text
InGameEntryPoint [Scene]
├─◆── InGameContext
│     ├─→ PlayerSpawnPoint
│     ├─→ RuntimeCharacterRoot
│     ├─→ RuntimeEffectRoot
│     ├─→ WorldUIRoot
│     └─→ NavigationSurface
│
├─◆── WorldPoolScope
├─◆── WorldPathfindingContext
├─◆── LocalPlayerContext
├─◆── DrawingSystem
├─◆── GallerySystem
├─◆── PlacementSystem
├─◆── ShopSystem
├─◆── QuestSystem
└─◆── DialogueSystem

InGameEntryPoint ──→ AppServices 중 필요한 일부
InGameEntryPoint ──→ UserSessionScope
```

### 마피아 월드 씬

```text
MafiaWorldEntryPoint [Scene]
├─◆── MafiaWorldContext
│     ├─→ SpawnPoints
│     ├─→ SeatAnchors
│     ├─→ InteractionRoot
│     └─→ WorldUIRoot
│
├─◆── WorldPoolScope
├─◆── WorldPathfindingContext
├─◆── MafiaGameFlow
│     ├─◆── RoleSystem
│     ├─◆── RoundSystem
│     ├─◆── VotingSystem
│     ├─◆── InteractionSystem
│     └─◆── WinConditionSystem
│
└─◆── NetworkPlayerSpawner
      ├─→ FusionRoomScope
      ├─→ NetworkPlayerRegistry
      └─→ MafiaWorldContext.SpawnPoints
```

`MafiaGameFlow`는 “게임 시작 → 역할 배정 → 그림/토론 → 투표 → 결과” 순서를 담당한다. `Coordinator` 대신 이 이름을 사용하면 된다.

## 4. AppServices가 가져야 할 것과 가지면 안 되는 것

### AppServices에 포함

앱이 켜진 동안 유지되는 기반 기능 또는 Scope를 생성하는 Factory만 포함한다.

```text
AppServices
├─ Assets
├─ Prefabs
├─ Pools
├─ Atlases
├─ UI
├─ Input
├─ Audio
├─ SceneFlow
├─ Backend
├─ ArtworkEvaluation
├─ UserSessionFactory
└─ FusionRoomFactory
```

### AppServices에서 제외

```text
AppServices
├─ PlayerSession             X 로그인 전에는 존재하지 않음
├─ InventoryService          X 사용자 Scope
├─ FusionRoomScope           X 방에 들어갔을 때만 존재
├─ InGameContext          X 씬 Scope
├─ MafiaGameFlow             X 마피아 씬 Scope
├─ QuestSystem               X InGame Scope
└─ NetworkPlayerSpawner      X 마피아 씬 Scope
```

`AppServices`의 필드 수가 늘어나는 것은 그 자체로 문제가 아니다. 전역 수명이 맞는지, 일반 기능 코드가 이를 Service Locator처럼 직접 조회하는지가 핵심이다.

## 5. 초기화와 종료 순서

서비스 생성자는 참조만 보관하고 다른 서비스의 작업을 시작하지 않는다. 실제 비동기 초기화는 `AppRuntime.StartAsync()`에서 명시적으로 수행한다.

```text
GameInstance.Awake
  1. 중복 AppRoot 검사
  2. DontDestroyOnLoad 적용
  3. AppCompositionRoot.Build

GameInstance.Start
  4. AppRuntime.StartAsync
     ├─ ProjectConfig 검증
     ├─ AssetService 초기화
     ├─ SpriteAtlasService 초기화
     ├─ InputRouter 초기화
     ├─ AudioService 초기화
     ├─ UIManager 초기화
     └─ AppFlow.OpenMainMenuAsync

GameInstance.OnDestroy
  5. FusionRoomScope 종료
  6. UserSessionScope 저장 및 종료
  7. Scene/World Scope 종료
  8. UI/Pool/Atlas 정리
  9. Asset Handle 해제
 10. AppRuntime.Dispose
```

`OnApplicationQuit`은 마지막 안전망일 뿐 저장의 유일한 진입점으로 사용하지 않는다.

```text
명시적 저장 시점
├─ 인벤토리/장비 트랜잭션 확정
├─ 그림 업로드 완료
├─ 그림 배치 저장 완료
├─ 마피아 결과 확정
├─ 월드 퇴장
└─ 로그아웃
```

## 6. 필수 기반 시스템

### AssetService, PrefabFactory, PoolManager

세 책임은 합치지 않는다.

```text
AssetService
  에셋 로드/캐시/해제
       ↓
PrefabFactory
  프리팹 인스턴스 생성 및 기본 초기화
       ↓
PoolManager
  이미 생성된 인스턴스 재사용
```

Pool은 전역 Dictionary 하나로 모든 월드 오브젝트를 보관하지 않는다.

```text
PoolManager
├─ GlobalPoolScope   공통 UI, 앱 전역 이펙트
├─ InGamePoolScope
└─ MafiaWorldPoolScope
```

월드 퇴장 시 해당 `WorldPoolScope`를 Dispose한다. Pool key는 Prefab 이름 문자열보다 `PrefabId`, Catalog Entry 또는 타입이 안전하다.

### SpriteAtlasService

기존 `AtlasManager`의 역할은 유지할 가치가 있다. 다만 앱 전역 정적 접근 대신 `SpriteAtlasService`가 `IAssetService`를 사용하게 한다.

```text
UIAtlasCatalog
├─ Common
├─ MainMenu
├─ InGame
└─ Mafia

SpriteAtlasService
├─ LoadAsync(AtlasId)
├─ GetSprite(AtlasId, SpriteId)
└─ Release(AtlasId)
```

사용자 그림은 Atlas에 넣지 않는다.

```text
빌드 에셋 UI Sprite    → SpriteAtlasService
사용자가 업로드한 그림 → ArtworkImageClient + ArtworkTextureCache
```

### SceneFlow와 SceneLoader

기존 `SceneManagerEx`와 별도 `SceneLoader`처럼 로더가 둘이 되면 안 된다.

```text
AppFlow
  어디로 이동할지 결정
       ↓
SceneFlow
  로딩 UI, 입력 잠금, Scope 종료/생성 순서 관리
       ↓
ISceneLoader
  Unity SceneManager/Fusion을 이용해 실제 씬 로드
```

일반 Unity 씬과 Fusion 동기화 씬의 로딩 구현은 다를 수 있지만 상위 흐름은 `SceneFlow` 하나로 통일한다.

### Pathfinding

Pathfinding API나 공통 Query 코드는 재사용할 수 있지만 NavMesh와 SpawnPoint는 씬 데이터이므로 앱 전역 Manager가 소유하지 않는다.

```text
WorldPathfindingContext [Scene]
├─ NavMeshSurface 참조
├─ Navigation Volume 참조
├─ Spawn/Waypoint 참조
├─ PathfindingQueryService
└─ 동적 장애물 갱신
```

InGame와 마피아 월드가 각각 자신의 `WorldPathfindingContext`를 가진다. 전역에는 이 Context를 생성하는 Factory나 순수 계산 Utility만 둘 수 있다.

### UIManager

```text
@UIRoot [App]
├─ FixedRoot
├─ WindowRoot
├─ PopupRoot
├─ ModalRoot
├─ ToastRoot
└─ SystemRoot

UIManager
├─ UIViewFactory
├─ PopupNavigator       Stack: 마지막 팝업부터 닫기
├─ WindowFocusController List/LinkedList: 클릭한 창을 앞으로
├─ ModalController
├─ ToastQueue
└─ UIRegistry           UIId → UIHandle
```

월드 HUD의 Presenter와 상태는 해당 씬이 소유하고, 전역 `UIManager`는 UI 생성과 레이어/탐색 정책만 담당한다.

## 7. 상호 호출과 경합 방지 규칙

### 순환 의존 금지

```text
InventoryService → EquipmentService → InventoryService   X

InventoryService ──→ PlayerInventoryState ←── EquipmentService
                         ↑
                EquipmentFlow가 변경 순서 담당           O
```

두 서비스가 서로 호출해야 한다면 다음 중 하나가 빠진 것이다.

1. 두 서비스를 사용하는 상위 `Flow`
2. 공통 상태 객체
3. 완료 사실을 전달하는 이벤트

### 한 상태에는 한 명의 Writer

```text
UI 입력 ─────────┐
Photon 이벤트 ───┼─→ MafiaGameFlow → MafiaMatchState
타이머 완료 ─────┘                        ↓
                                       UI Presenter
```

`RoleSystem`, `VotingSystem`, UI가 모두 `MafiaMatchState`를 직접 수정하지 않는다. 상태 변경 권한을 `MafiaGameFlow`에 모은다.

### 이벤트 사용 기준

- 명령과 결과가 1:1이면 인터페이스 직접 호출
- 여러 화면이 알아야 하는 완료 사실이면 이벤트
- 이벤트 이름은 과거형: `ArtworkEvaluated`, `VoteCompleted`
- 전역 EventBus 하나에 모든 이벤트를 넣지 않음
- World/Room Scope가 종료될 때 구독도 함께 해제

### 비동기 응답 보호

- API 요청에 `UserId`, `RoomId`, `RoundId`, `RequestId` 포함
- 현재 Scope 또는 Round와 다른 늦은 응답은 폐기
- World/Room Scope별 `CancellationTokenSource` 사용
- 버튼 중복 처리뿐 아니라 요청 자체를 멱등하게 설계
- Unity 오브젝트는 메인 스레드에서만 변경

## 8. 권장 디렉터리와 클래스 배치

```text
Assets/
├─ _Liri/
│  ├─ App/
│  │  ├─ Runtime/
│  │  │  ├─ Bootstrap/
│  │  │  │  ├─ GameInstance.cs
│  │  │  │  ├─ AppRuntime.cs
│  │  │  │  ├─ AppServices.cs
│  │  │  │  └─ AppCompositionRoot.cs
│  │  │  ├─ Flow/
│  │  │  │  └─ AppFlow.cs
│  │  │  ├─ Scopes/
│  │  │  │  └─ UserSessionScope.cs
│  │  │  └─ Config/
│  │  │     └─ ProjectConfig.cs
│  │  ├─ Prefabs/
│  │  │  └─ PF_AppRoot.prefab
│  │  └─ Data/
│  │     └─ ProjectConfig.asset
│  │
│  ├─ Infrastructure/
│  │  ├─ Assets/
│  │  │  ├─ IAssetService.cs
│  │  │  ├─ AddressableAssetService.cs
│  │  │  ├─ PrefabFactory.cs
│  │  │  ├─ SpriteAtlasService.cs
│  │  │  └─ Catalogs/
│  │  ├─ Pooling/
│  │  │  ├─ PoolManager.cs
│  │  │  ├─ PoolScope.cs
│  │  │  └─ ComponentPool.cs
│  │  ├─ SceneLoading/
│  │  │  ├─ SceneFlow.cs
│  │  │  ├─ ISceneLoader.cs
│  │  │  ├─ UnitySceneLoader.cs
│  │  │  └─ SceneCatalog.cs
│  │  ├─ Backend/
│  │  │  ├─ BackendApiClient.cs
│  │  │  ├─ Contracts/
│  │  │  └─ Serialization/
│  │  ├─ Fusion/
│  │  │  ├─ FusionRoomFactory.cs
│  │  │  ├─ FusionRoomScope.cs
│  │  │  ├─ NetworkPlayerRegistry.cs
│  │  │  └─ ReconnectFlow.cs
│  │  └─ Persistence/
│  │
│  ├─ UI/
│  │  ├─ Runtime/
│  │  │  ├─ UIRoot.cs
│  │  │  ├─ UIManager.cs
│  │  │  ├─ UIViewFactory.cs
│  │  │  ├─ PopupNavigator.cs
│  │  │  ├─ WindowFocusController.cs
│  │  │  ├─ ModalController.cs
│  │  │  └─ ToastQueue.cs
│  │  ├─ Prefabs/
│  │  └─ Atlases/
│  │
│  ├─ Features/
│  │  ├─ Player/
│  │  │  ├─ Runtime/
│  │  │  │  ├─ LocalPlayerContext.cs
│  │  │  │  ├─ PlayerInputReader.cs
│  │  │  │  ├─ OfflinePlayerController.cs
│  │  │  │  ├─ CharacterMotor.cs
│  │  │  │  ├─ FirstPersonCameraController.cs
│  │  │  │  └─ PlayerInteractor.cs
│  │  │  ├─ Prefabs/
│  │  │  ├─ Animations/
│  │  │  └─ Data/
│  │  │
│  │  ├─ InGame/
│  │  │  ├─ World/
│  │  │  │  ├─ InGameEntryPoint.cs
│  │  │  │  ├─ InGameContext.cs
│  │  │  │  └─ WorldPathfindingContext.cs
│  │  │  ├─ Drawing/
│  │  │  ├─ Gallery/
│  │  │  ├─ Placement/
│  │  │  ├─ Shop/
│  │  │  ├─ Quest/
│  │  │  ├─ Dialogue/
│  │  │  ├─ UI/
│  │  │  ├─ Prefabs/
│  │  │  └─ Data/
│  │  │
│  │  ├─ Mafia/
│  │  │  ├─ World/
│  │  │  │  ├─ MafiaWorldEntryPoint.cs
│  │  │  │  ├─ MafiaWorldContext.cs
│  │  │  │  └─ WorldPathfindingContext.cs
│  │  │  ├─ Match/
│  │  │  │  ├─ MafiaGameFlow.cs
│  │  │  │  └─ MafiaMatchState.cs
│  │  │  ├─ Round/
│  │  │  ├─ Role/
│  │  │  ├─ Voting/
│  │  │  ├─ Interaction/
│  │  │  ├─ Networking/
│  │  │  ├─ UI/
│  │  │  ├─ Prefabs/
│  │  │  └─ Data/
│  │  │
│  │  └─ ArtworkEvaluation/
│  │     ├─ Application/
│  │     │  ├─ IArtworkEvaluationService.cs
│  │     │  └─ EvaluateArtworkUseCase.cs
│  │     ├─ Infrastructure/
│  │     │  └─ BackendArtworkEvaluationService.cs
│  │     ├─ Contracts/
│  │     └─ UI/
│  │
│  ├─ Shared/
│  │  ├─ Runtime/
│  │  ├─ Prefabs/
│  │  ├─ Materials/
│  │  ├─ Shaders/
│  │  └─ Audio/
│  ├─ Scenes/
│  │  ├─ 00_Bootstrap.unity
│  │  ├─ 10_MainMenu.unity
│  │  ├─ InGameScene.unity
│  │  ├─ 30_MafiaWorld.unity
│  │  └─ 90_PlayerSandbox.unity
│  ├─ Tools/Editor/
│  └─ Tests/
│     ├─ EditMode/
│     └─ PlayMode/
│
└─ ThirdParty/
   ├─ Photon/
   ├─ UnityChan/
   └─ ImportedAssets/
```

기능 폴더가 작을 때는 `Application`, `Infrastructure`, `UI` 하위 폴더를 미리 모두 만들지 않는다. 파일이 세 개 이상으로 늘고 책임이 나뉘기 시작할 때 분리한다.

## 9. 주요 클래스와 디렉터리 매핑

| 클래스 | 위치 | 수명 | 소유 대상 |
|---|---|---|---|
| `GameInstance` | `App/Runtime/Bootstrap` | 앱 | `AppRuntime` |
| `AppRuntime` | `App/Runtime/Bootstrap` | 앱 | `AppServices`, `AppFlow` |
| `AppServices` | `App/Runtime/Bootstrap` | 앱 | 앱 전역 서비스 |
| `AppFlow` | `App/Runtime/Flow` | 앱 | 현재 User/Fusion Scope |
| `AssetManager` | `Infrastructure/AssetManagement` | 앱 | Catalog와 Asset 참조 |
| `PrefabFactory` | `Infrastructure/AssetManagement` | 앱 | 소유 안 함, 생성만 수행 |
| `PoolManager` | `Infrastructure/AssetManagement/Pooling` | 앱 | Pool Scope 목록 |
| `PoolScope` | `Infrastructure/AssetManagement/Pooling` | 앱/월드 | 해당 Scope의 Pool과 인스턴스 |
| `SpriteAtlasService` | `Infrastructure/AssetManagement` | 앱 | Atlas Handle/Cache |
| `UIManager` | `UI/Runtime` | 앱 | UI Navigator/Registry |
| `SceneFlow` | `Infrastructure/SceneLoading` | 앱 | 로딩 전환 작업 |
| `UnitySceneLoader` | `Infrastructure/SceneLoading` | 앱 | 소유 안 함, Unity 로드 API 래핑 |
| `UserSessionScope` | `App/Runtime/Scopes` | 로그인 | 사용자 상태와 서비스 |
| `FusionRoomScope` | `Infrastructure/Fusion` | Photon 방 | Runner, 연결, Registry |
| `InGameEntryPoint` | `Features/InGame/World` | 씬 | InGame 시스템 |
| `MafiaWorldEntryPoint` | `Features/Mafia/World` | 씬 | 마피아 월드 시스템 |
| `WorldPathfindingContext` | 각 World 폴더 | 씬 | NavMesh/Waypoint 참조 |
| `LocalPlayerContext` | `Features/Player/Runtime` | 플레이어 | Motor/Input/Camera 참조 |
| `MafiaGameFlow` | `Features/Mafia/Match` | 마피아 씬 | 게임 단계와 규칙 시스템 |

## 10. 씬과 런타임 에셋 관리

씬을 완전히 비우고 모든 Transform을 JSON으로 생성하지 않는다.

```text
사람이 눈으로 배치해야 함      → Scene/Prefab
코드가 생성 시점과 개수를 결정 → Factory/Pool
에셋 참조와 기본 설정          → ScriptableObject Catalog
서버/사용자 소유 데이터        → JSON DTO
```

### Bootstrap 씬

```text
00_Bootstrap
└─ @AppRoot
   ├─ GameInstance
   ├─ @UIRoot
   │  ├─ FixedRoot
   │  ├─ WindowRoot
   │  ├─ PopupRoot
   │  ├─ ModalRoot
   │  ├─ ToastRoot
   │  └─ SystemRoot
   ├─ @AudioRoot
   └─ EventSystem
```

### InGame 씬

```text
InGameScene
├─ @World
│  ├─ InGameEntryPoint
│  └─ InGameContext
├─ Environment
├─ Lighting
├─ Navigation
│  └─ NavMeshSurface
├─ SpawnPoints
│  └─ PlayerSpawnPoint
└─ RuntimeRoots
   ├─ Characters
   ├─ Effects
   └─ WorldUI
```

UnityChan, HUD, 상호작용 UI는 코드로 생성할 수 있다. `PlayerSpawnPoint`, 조명, 환경, NavMesh처럼 공간 편집이 필요한 것은 Hierarchy에 둔다.

## 11. 오늘 필요한 최소 구현

전체 구조를 한 번에 구현하지 않는다. 시작 버튼 → InGame → UnityChan → 이동 → 1인칭 카메라에는 다음만 필요하다.

```text
App
├─ GameInstance
├─ AppRuntime
├─ AppServices
├─ AppCompositionRoot
└─ AppFlow

Infrastructure
├─ SceneFlow
├─ UnitySceneLoader
├─ PrefabFactory
└─ InputRouter

Player
├─ LocalPlayerContext
├─ PlayerInputReader
├─ OfflinePlayerController
├─ CharacterMotor
└─ FirstPersonCameraController

InGame
├─ InGameEntryPoint
├─ InGameContext
└─ LocalPlayerSpawner
```

Pool, Atlas, Backend, Fusion의 인터페이스와 폴더 경계는 미리 잡을 수 있지만 실제 구현은 기능이 필요해지는 순서에 맞춰 추가한다.

## 12. 기존 Managers에서 가져갈 것

기존 구현을 전부 버릴 필요는 없다.

### 개념을 유지할 것

- Resource/Prefab/Pool 책임 분리 아이디어
- UI Layer와 Popup Stack
- Scene별 EntryPoint 역할의 `SceneGamePlay`
- ScriptableObject Catalog
- Skill Effect Transform을 ScriptableObject에 저장하는 방식
- 상태 패턴

### 새 프로젝트에서 바꿀 것

- `Managers.X` 정적 전역 접근 제거
- `GameObject.Find("@Managers")` 자동 생성 제거
- 모든 서비스 일괄 `Init()` 제거
- 문자열 `Resources.Load` 경로 제거
- Prefab 이름 기반 Pool key 제거
- App Scope와 Scene Scope Pool 분리
- UI가 Player/Inventory 상태를 직접 변경하는 구조 제거
- `SceneManagerEx`와 `SceneLoader`를 `SceneFlow` 하나로 통일
- 일반 C# 클래스와 MonoBehaviour 수명 분리

## 최종 판단

정확한 형태는 다음이다.

```text
GameInstance
  ◆ AppRuntime
      ◆ AppServices      앱 전역 서비스만 소유
      ◆ AppFlow          현재 User/Fusion Scope 소유

Scene EntryPoint
  → 필요한 App Service만 참조
  → 필요한 Session Scope만 참조
  ◆ 해당 Scene의 Context/System 소유

일반 Gameplay 클래스
  → 생성자/Initialize로 받은 좁은 의존성만 사용
```

따라서 `GameInstance → AppServices → 모든 곳에서 접근`이 아니라, `GameInstance → AppRuntime을 소유`, `AppRuntime → AppServices와 Scope를 소유`, `EntryPoint → 필요한 의존성을 각 기능에 전달`하는 구조가 적합하다.
