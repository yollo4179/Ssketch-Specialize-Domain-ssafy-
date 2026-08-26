# LIRI Unity 클라이언트 최종 아키텍처

> 상태: 최종 승인안 (Revision 4)
>
> 아래의 수명, assembly 의존성, Fusion Authority 규칙을 프로젝트 기준으로 사용한다. 현재 UnityChanRPG의 기존 코드를 변경하는 문서가 아니라 새 LIRI 프로젝트를 위한 최종 설계 기준이다.

## 1. 최종 판단

전체 방향은 맞다.

```text
GameInstance
  = 프로젝트의 유일한 전역 접근점

AppServices
  = 앱 전체 수명의 Manager/Service를 소유하는 컨테이너

WorldContext
  = 특정 씬에서만 사용하는 Runtime System과 Scope의 소유자
```

수명과 정리 순서에 관한 다음 네 가지 보정은 이 개정판에 반영되어 있다.

1. `PlayerSession` 자체를 앱 전체 수명으로 두지 않고 `UserSessionManager.Current`가 로그인 중에만 소유한다.
2. `NetworkPlayerRegistry`는 마피아 씬보다 Photon 방 수명에 가깝기 때문에 `FusionRoomSession`이 소유한다.
3. `PoolManager`, `UIManager`, `EventBus`는 전역 진입 기능을 제공하되 월드에서 만든 객체와 구독은 `WorldPoolScope`, `WorldUIScope`, `WorldEventBus`로 묶어 씬 종료 시 정리한다.
4. `AppServices.Create()`가 생성·초기화·종료까지 모두 담당하지 않는다. 객체 조립은 `AppCompositionRoot`, 보관은 `AppServices`, 앱 흐름은 `AppFlowManager`로 분리한다.

추가 검증에서 발견된 다음 네 가지 assembly/Fusion 보정도 반영했다.

1. `GameInstance`를 조회하는 Scene EntryPoint와 `MainMenuController`는 `Liri.App`에 둔다.
2. 일반 씬은 `UnitySceneLoader`, 네트워크 씬은 `FusionSceneLoader` 하나만 사용한다.
3. 마피아 규칙과 Fusion 복제 상태 사이에 `MafiaNetworkState : NetworkBehaviour`를 둔다.
4. AI 평가만을 위한 별도 Feature assembly는 만들지 않고 계약·구현·사용처를 기존 경계에 배치한다.

Revision 3에서는 구현 직전 검증에서 확인된 다음 규칙까지 고정했다.

1. Core의 `IPlayerSession`은 `Liri.Player` 구현 타입을 노출하지 않는다.
2. `DontDestroyOnLoad`는 `@AppRoot` 한 곳에만 적용한다.
3. WorldContext의 직접 Dispose 소유자는 SceneFlowManager가 아니라 각 Scene EntryPoint다.
4. `NetworkRunner`는 `FusionRoomSession`마다 새로 만들고 절대 재사용하지 않는다.
5. Authority의 Networked State 변경은 Command를 모아 `FixedUpdateNetwork()`에서 처리한다.

Revision 4에서는 실제 asmdef와 Bootstrap 구현을 시작하기 전 다음 마지막 경계를 고정했다.

1. `Liri.Player`를 공용 Gameplay 하위 모듈로 두고 `Liri.InGame → Liri.Player`, `Liri.Mafia → Liri.Player` 단방향 참조를 허용한다.
2. 전역 uGUI `EventSystem`은 `@AppRoot` 아래 하나만 유지하고 개별 Scene에는 만들지 않는다.
3. 새 Runner/Room을 만드는 `ReconnectFlow`는 Room Scope가 아니라 `FusionSessionManager`가 소유한다.
4. `UIRoot`, `AudioRoot` 등 자식 Root의 `Awake()`에서는 `GameInstance.Services`를 조회하지 않는다.

현재 문서는 관리, 유지보수, 객체 수명, 씬 전환 및 네트워크 권한 측면에서 프로젝트 기준안으로 사용해도 된다.

## 2. 프록시가 아니라 소유 컨테이너

`GameInstance`와 `AppServices`는 GoF Proxy 패턴이 아니다.

```text
GameInstance.Instance
        ↓ 유일한 전역 진입점
AppServices
        ↓ 실제 앱 전역 객체 소유
각 Manager / Service
```

외부에서 다음 접근은 가능하다.

```csharp
GameInstance.Instance.Services.UI
GameInstance.Instance.Services.Assets
GameInstance.Instance.Services.Pools
GameInstance.Instance.Flow
```

하지만 허용 범위는 다음으로 제한한다.

```text
직접 접근 허용
├─ Bootstrap
├─ AppFlowManager
├─ MainMenuEntryPoint
├─ InGameEntryPoint
└─ MafiaWorldEntryPoint

직접 접근 금지
├─ PlayerController
├─ CharacterMotor
├─ DrawingManager
├─ VotingSystem
├─ InventoryUI
└─ 일반 Gameplay MonoBehaviour
```

세 EntryPoint는 Scene의 GameObject에 붙지만 스크립트 파일과 assembly는 `Liri.App`에 둔다. `MainMenuController`도 `Liri.App`에 두고 `MainMenuView`와 `AppFlowManager`를 주입받으며, 일반 클래스에는 EntryPoint 또는 상위 Flow가 필요한 객체만 전달한다.

## 3. 네이밍 최종안

`Coordinator`는 사용하지 않는다. 역할이 바로 보이는 이름으로 통일한다.

| 역할 | 최종 이름 |
|---|---|
| 앱 전체 화면/세션 진행 | `AppFlowManager` |
| 씬 전환 진행 | `SceneFlowManager` |
| 마피아 게임 규칙 진행 | `MafiaGameManager` |
| Photon 방/Runner 관리 | `FusionSessionManager` |
| 현재 월드 런타임 소유 | `InGameContext`, `MafiaWorldContext` |

`GameFlowManager`라는 이름은 App Flow와 Mafia Game Flow가 혼동될 수 있으므로 최상위에는 `AppFlowManager`를 권장한다.

접미사는 다음 기준을 사용한다.

| 접미사 | 의미 | 예시 |
|---|---|---|
| `Manager` | 실제 객체 집합이나 수명을 관리 | `PoolManager`, `UIManager` |
| `Service` | 재사용 가능한 기능 또는 외부 연동 | `BackendArtworkEvaluationService` |
| `Flow`/`FlowManager` | 여러 단계의 진행 순서 | `AppFlowManager`, `SceneFlowManager` |
| `Scope` | 특정 수명의 객체를 묶어 정리 | `WorldPoolScope`, `FusionRoomSession` |
| `Context` | 현재 씬/플레이어 Runtime 객체의 소유·참조 묶음 | `InGameContext` |
| `System` | 한 가지 게임 규칙 | `VotingSystem`, `RoleSystem` |
| `Registry` | ID와 Runtime 객체 매핑 | `NetworkPlayerRegistry` |
| `Factory` | 객체 생성 | `PrefabFactory`, `NetworkRunnerFactory` |
| `Loader` | 데이터/에셋 로드와 해제 | `NavMeshDataLoader` |
| `Client` | 외부 통신 | `BackendApiClient` |

## 4. 표기 규칙

```text
A ◆── B   A가 B의 수명을 소유한다. A가 끝나면 B를 정리한다.
A ──→ B   A가 B를 참조해 사용하지만 B의 수명은 소유하지 않는다.
[Scene]   Unity Scene이 GameObject/Component 수명을 소유한다.
```

`has-a`라고 모두 같은 것은 아니다. 소유 참조와 대여 참조를 구분해야 중복 Dispose와 해제 누락을 막을 수 있다.

## 5. 애플리케이션 전체 소유 구조

```text
@AppRoot                         ← DontDestroyOnLoad는 이 Root에 한 번만 적용
├─ GameInstance : MonoBehaviour
│  ├─◆── AppServices
│  └─◆── AppFlowManager
├─ @UIRoot
│  └─ Canvas
├─ @EventSystem [GameObject]
│  └─ Components: EventSystem + InputSystemUIInputModule
├─ @AudioRoot
└─ @GlobalPoolRoot
```

`GameInstance`는 `@AppRoot`에 붙는다. Unity가 root GameObject의 전체 Transform 자식을 함께 보존하므로 `@UIRoot`, `@EventSystem`, `@AudioRoot`, `@GlobalPoolRoot`에서 `DontDestroyOnLoad`를 다시 호출하지 않는다.

`GameInstance`는 다음만 담당한다.

- 중복 인스턴스 제거
- `DontDestroyOnLoad`
- `AppCompositionRoot`를 통한 객체 조립
- App 초기화 시작
- App 종료 순서 실행
- `Services`, `Flow` 최상위 접근 제공

다음 게임 로직은 넣지 않는다.

```text
GameInstance
├─ AddItem                X
├─ SpawnPlayer            X
├─ EvaluateArtwork        X
├─ StartMafiaRound        X
└─ OpenPopup              X
```

### AppServices

```text
AppServices
│
├─◆── AssetManager
│     ├─◆── IAssetLoader
│     └─◆── AssetHandleCache
│
├─◆── PrefabFactory
│     └─→ AssetManager
│
├─◆── PoolManager
│     ├─→ PrefabFactory
│     └─◆── GlobalPoolScope
│
├─◆── UIAtlasManager
│     ├─→ IAssetProvider
│     ├─◆── AtlasHandleCache
│     └─→ IUIAtlasCatalog
│
├─◆── UIManager
│     ├─→ UIRoot
│     ├─→ IPrefabFactory
│     ├─→ IWorldPoolFactory
│     ├─→ IUIAtlasProvider
│     └─→ IInputModeController
│
├─◆── UnitySceneLoader
├─◆── FusionSceneLoader
│     └─→ FusionSessionManager
│
├─◆── SceneFlowManager
│     ├─→ UnitySceneLoader
│     ├─→ FusionSceneLoader
│     ├─→ ILoadingPresenter
│     └─→ IInputGate
│
├─◆── InputManager
├─◆── AudioManager
├─◆── AppEventBus
│
├─◆── NavMeshDataLoader
│     └─→ AssetManager
│
├─◆── BackendApiClient
├─◆── IArtworkEvaluationService
│     런타임 구현: BackendArtworkEvaluationService
│     └─→ BackendApiClient
│
├─◆── UserSessionManager
│     └─◆── Current PlayerSession?     로그인 중에만 존재
│
└─◆── FusionSessionManager
      ├─◆── ReconnectFlow?             선택 구현, 앱 수명
      └─◆── Current FusionRoomSession? Photon 방 안에서만 존재
```

`AppServices.Instance`는 만들지 않는다. Singleton은 `GameInstance` 하나뿐이다.

위의 `I...` 타입은 `Liri.Core`에 있는 assembly 경계 계약이다. `AppCompositionRoot`가 실제 구현을 생성해 주입하며, `UI`나 `Features` assembly가 `Liri.Infrastructure`의 구체 타입을 참조하지 않게 한다.

### AppFlowManager

`AppFlowManager`는 `AppServices`에 포함하지 않고 `GameInstance`가 별도로 소유한다. Flow가 Services 전체를 조율하므로 컨테이너 안에 다시 넣지 않는 편이 의존 방향이 명확하다.

```text
AppFlowManager
├─→ SceneFlowManager
├─→ UserSessionManager
├─→ FusionSessionManager
├─→ UIManager
└─→ InputManager
```

주요 메서드는 앱 흐름만 표현한다.

```text
OpenMainMenu
Login
Logout
EnterInGame
CreateMafiaRoom
JoinMafiaRoom
LeaveMafiaRoom
ReturnToMainMenu
```

## 6. 로그인 사용자 소유 구조

`PlayerSession`은 현재 로그인한 한 사용자에게 종속된다. 앱 실행 직후에는 존재하지 않을 수 있으므로 `UserSessionManager`가 현재 세션을 소유한다.

```text
UserSessionManager [App]
└─◆── Current PlayerSession? [Login]
      ├─◆── PlayerProfileState
      ├─◆── InventoryState
      ├─◆── EquipmentState
      ├─◆── ArtworkCollectionState
      ├─◆── GalleryLayoutState
      ├─◆── InventoryService
      ├─◆── EquipmentService
      └─→ IPlayerRepository
```

권장 접근은 다음과 같다.

```csharp
IPlayerSession player = services.UserSession.RequireCurrent();

IInventoryService inventory = player.Inventory;
IEquipmentService equipment = player.Equipment;
PlayerProfileSnapshot profile = player.Profile;
```

Core 계약은 `Liri.Player`의 구현 타입을 반환하면 안 된다. 계약 signature는 다음처럼 Core 타입으로 닫는다.

```csharp
// Liri.Core
public interface IPlayerSession
{
    PlayerId PlayerId { get; }
    IInventoryService Inventory { get; }
    IEquipmentService Equipment { get; }
    PlayerProfileSnapshot Profile { get; }
}

public interface IInventoryService
{
    bool Has(ItemId itemId);
    int GetCount(ItemId itemId);
}

public interface IEquipmentService
{
    EquipmentSnapshot Current { get; }
}
```

```text
Liri.Core
├─ IPlayerSession
├─ IInventoryService
├─ IEquipmentService
├─ PlayerProfileSnapshot
└─ EquipmentSnapshot
          ▲ implements/returns
Liri.Player
├─ PlayerSession
├─ InventoryService
├─ EquipmentService
├─ PlayerProfileState       내부 mutable state
└─ EquipmentState           내부 mutable state
```

Core의 Snapshot과 ID는 구현 assembly를 참조하지 않는 immutable 값 타입으로 둔다. 구매·장착처럼 변경 메서드를 계약에 추가할 때도 `Liri.Player`의 State/Service 타입 대신 Core의 ID, Command, Result, Snapshot만 사용한다.

`PlayerSession`을 앱 수명 객체로 유지하려면 로그아웃 시 모든 상태와 구독을 완전히 초기화해야 한다. `Current` 세션을 생성·폐기하는 방식이 실수를 줄인다.

데이터와 동작도 가능한 한 구분한다.

```text
InventoryState
  보유 데이터

InventoryService
  추가/삭제/거래/저장 규칙

InventoryRepository
  Backend 저장과 조회
```

## 7. Photon 방 소유 구조

```text
FusionSessionManager [App]
├─◆── ReconnectFlow [App, 선택 구현]
└─◆── Current FusionRoomSession? [Room]
      ├─◆── NetworkRunner
      ├─◆── FusionCallbacksAdapter
      ├─◆── RoomConnectionState
      ├─◆── NetworkPlayerRegistry
      └─◆── Room CancellationTokenSource
```

`FusionSessionManager`는 앱 전체에 존재할 수 있지만 실제 Runner와 방 상태는 `FusionRoomSession` 안에서 방 입장 시 생성하고 퇴장 시 제거한다.

`FusionRoomSession`과 `NetworkPlayerRegistry`는 각각 Core의 `INetworkRoomSession`, `INetworkPlayerRegistry`를 구현한다. 이 계약은 `NetworkRunner`, `PlayerRef`, `NetworkObject` 같은 Fusion 타입을 노출하지 않고 프로젝트 공용 ID/DTO와 필요한 요청 메서드만 제공한다. Fusion 타입이 꼭 필요한 `MafiaNetworkState`는 `Liri.Mafia`가 Photon Fusion assembly를 직접 참조한다.

### Reconnect 소유권

재접속은 폐기되는 기존 Room Session을 되살리는 작업이 아니다. `ReconnectFlow`는 `FusionSessionManager`가 소유하고 재시도 정책, 대상 Room 정보, Connection/HostMigration Token처럼 다음 접속에 필요한 최소 상태만 보관한다.

```text
FusionSessionManager.OnDisconnected
        ↓
ReconnectFlow가 재시도 가능 여부와 ReconnectPlan 생성
        ↓
Old FusionRoomSession 종료/폐기
        ↓
FusionSessionManager가 새 NetworkRunner 생성
        ↓
New FusionRoomSession 생성
```

`ReconnectFlow`는 이전 `NetworkRunner`, Scene Object, `NetworkPlayerRegistry` 참조를 보관하지 않는다. 현재 SSAFY 구현 범위에서 재접속이 필요하지 않으면 클래스와 UI 구현을 미루고, 연결 종료 시 MainMenu로 복귀하는 정책부터 완성한다.

### NetworkRunner 1회 사용 규칙

`NetworkRunner`는 연결이 종료되거나 연결 시도가 실패한 뒤 다시 `StartGame()`에 사용하지 않는다. 방 입장 시도마다 `NetworkRunnerFactory`가 새 인스턴스를 만들고 해당 `FusionRoomSession`만 소유한다.

```text
CreateRoom / JoinRoom
        ↓
NetworkRunnerFactory.Create
        ↓ 매번 새 Runner
FusionRoomSession 생성
        ↓
Runner.StartGame

LeaveRoom / Connect Failure / Shutdown
        ↓
Room CancellationToken 취소
        ↓
Runner.Shutdown 완료 대기
        ↓
Runner GameObject Destroy
        ↓
FusionRoomSession 정리 및 Current = null

다음 CreateRoom / JoinRoom
        ↓
NetworkRunnerFactory.Create        기존 Runner 재사용 금지
```

Runner는 Pool 대상이 아니며, 실패한 연결 시도에서도 반드시 같은 정리 경로를 탄다. 동시 입장 요청은 Session Generation/RequestId로 구분하고 이미 활성화된 `Current`가 있으면 새 요청을 거부하거나 먼저 정상 종료한다.

```text
FusionSessionManager 책임
├─ 방 생성/입장/퇴장
├─ Room마다 새 Runner 생성/종료/파괴
├─ 연결 종료/재접속
└─ 현재 FusionRoomSession/Runner 제공

FusionSceneLoader 책임
└─ Scene Authority 확인 후 NetworkRunner.LoadScene 요청

포함하지 않는 책임
├─ 역할 배정
├─ 투표 시작
├─ 라운드 종료
└─ 승패 판정
```

`NetworkPlayerRegistry`는 방 접속자 목록이므로 Room Scope가 소유한다. `NetworkPlayerSpawner`는 현재 씬의 SpawnPoint를 사용하므로 Mafia World Scope가 소유한다.

## 8. InGame 소유 구조

```text
InGameScene [Scene]
├─◆── InGameEntryPoint : MonoBehaviour [Liri.App assembly]
├─◆── InGameSceneReferences : MonoBehaviour
└─◆── Navigation/Lighting/SpawnPoint GameObjects
```

Scene이 EntryPoint 컴포넌트의 Unity 수명을 소유하지만 스크립트 파일은 `App/Runtime/EntryPoints`에 둔다. App assembly의 EntryPoint가 Runtime Context를 생성하고 소유한다.

```text
InGameEntryPoint [Scene]
└─◆── InGameContext [Runtime]
      ├─→ InGameSceneReferences
      ├─◆── IWorldPool      런타임 구현: WorldPoolScope
      ├─◆── IWorldUI        런타임 구현: WorldUIScope
      ├─◆── WorldEventBus
      ├─◆── LocalPlayerSpawner
      ├─◆── DrawingManager
      ├─◆── GalleryManager
      ├─◆── PlacementManager
      ├─◆── ShopManager
      ├─◆── DialogueSystem
      ├─◆── QuestSystem
      ├─◆── InGameNavigationManager
      └─◆── ArtworkEvaluationController
```

World Context가 빌려 쓰는 앱/사용자 객체는 소유하지 않는다.

```text
InGameContext
├─→ IPlayerSession
├─→ IArtworkEvaluationService
├─→ IWorldUI
├─→ IWorldPool
└─→ INavigationDataProvider
```

위 대여 참조는 모두 `Liri.Core`의 계약 타입이다. 다만 월드가 직접 사용하는 `LocalPlayerSpawner`, `LocalPlayerContext`, `CharacterMotor` 같은 공용 Gameplay 구현은 `Liri.Player`에 있으므로 `Liri.InGame.asmdef → Liri.Player` 참조를 허용한다. `InGame`는 여전히 `Liri.App`, `Liri.UI`, `Liri.Infrastructure`의 구체 타입을 참조하지 않는다.

월드가 종료되면 다음 순서로 정리한다.

```text
1. API/Coroutine 취소
2. WorldEventBus 구독 제거
3. WorldUIScope가 생성한 UI 닫기
4. Local Player 제거
5. WorldPoolScope 정리
6. Navigation 정리
7. InGameContext Dispose
```

## 9. 마피아 월드 소유 구조

```text
30_MafiaWorld [Scene]
├─◆── MafiaWorldEntryPoint : MonoBehaviour [Liri.App assembly]
├─◆── MafiaWorldSceneReferences : MonoBehaviour
└─◆── SpawnPoint/SeatAnchor/Navigation GameObjects
```

```text
MafiaWorldEntryPoint [Scene]
└─◆── MafiaWorldContext [Runtime]
      ├─→ MafiaWorldSceneReferences
      ├─→ INetworkRoomSession
      ├─→ INetworkPlayerRegistry
      ├─→ MafiaNetworkState
      ├─◆── IWorldPool      런타임 구현: WorldPoolScope
      ├─◆── IWorldUI        런타임 구현: WorldUIScope
      ├─◆── WorldEventBus
      ├─◆── MafiaGameManager
      ├─◆── RoundSystem
      ├─◆── RoleSystem
      ├─◆── VotingSystem
      ├─◆── InteractionSystem
      ├─◆── WinConditionSystem
      ├─◆── NetworkPlayerSpawner
      └─◆── MafiaNavigationManager
```

`MafiaNetworkState`는 Scene의 NetworkObject에 붙고 Fusion/Scene이 수명을 관리한다. `MafiaWorldContext`는 Scene Reference를 통해 이를 빌려서 초기화한다. 다른 네트워크 객체처럼 임의로 `new`하거나 일반 `Instantiate`하지 않는다.

`MafiaWorldContext`가 각 System을 소유하고, `MafiaGameManager`는 이를 참조해 진행 순서만 관리한다.

```text
MafiaGameManager
├─→ RoundSystem
├─→ RoleSystem
├─→ VotingSystem
├─→ InteractionSystem
└─→ WinConditionSystem
```

### 마피아 Network Authority

현재 기준 토폴로지는 Fusion Host/Server Mode로 고정한다. 클라이언트는 의도를 Input/RPC로 전달하고, State Authority만 게임 규칙을 확정하고 `[Networked]` 상태를 쓴다.

```text
Client Input / RPC
        ↓
MafiaNetworkState [State Authority]
        ↓ 요청 전달
MafiaGameManager
        ↓ 규칙 검증
RoundSystem / RoleSystem / VotingSystem / WinConditionSystem
        ↓ 승인된 공개 상태 반영
MafiaNetworkState : NetworkBehaviour
├─ [Networked] MatchPhase
├─ [Networked] Round
├─ [Networked] RemainingTime
├─ [Networked] PublicVoteResult
└─ [Networked] MatchResult
        ↓ Fusion replication
All Peers
```

규칙 계산은 가능한 한 일반 C#로 유지한다. `[Networked]`에는 모든 Peer가 공유해야 하는 최소 상태만 둔다. 개인 역할, 비공개 투표 상세처럼 숨겨야 하는 정보는 전체 공개 Networked Property에 넣지 않고 플레이어별 전달/가시성 정책을 별도로 설계한다.

```csharp
public sealed class MafiaNetworkState : NetworkBehaviour
{
    [Networked] public MatchPhase Phase { get; private set; }
    [Networked] public int Round { get; private set; }
    [Networked] public TickTimer RoundTimer { get; private set; }

    private readonly Queue<MafiaCommand> _commands = new();
    private MafiaGameManager _game;

    public void Bind(MafiaGameManager game)
    {
        _game = game;
    }

    // RPC/Input 수신부가 Authority에서 호출한다.
    public bool TryQueueOnAuthority(MafiaCommand command)
    {
        if (!Object.HasStateAuthority)
            return false;

        _commands.Enqueue(command);
        return true;
    }

    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority || _game == null)
            return;

        while (_commands.Count > 0)
        {
            MafiaCommand command = _commands.Dequeue();

            if (!_game.TryHandle(command, Runner.Tick, out MafiaPublicState state))
                continue;

            ApplyNetworkedState(state);
        }
    }

    private void ApplyNetworkedState(MafiaPublicState state)
    {
        Phase = state.Phase;
        Round = state.Round;
        RoundTimer = state.RoundTimer;
    }
}
```

위 코드는 실행 위치를 보여주는 개념 예시다. 실제 구현에서는 `Queue` 크기 제한, 한 Tick당 처리량, 중복 Command ID, `MafiaGameManager` 바인딩 완료 여부를 검증한다. 클라이언트 UI가 이 객체를 직접 수정해서는 안 되며, 요청 수신부에서도 발신자, 현재 Phase, 생존 여부, 중복 투표 여부를 Authority 측에서 다시 검증한다.

```text
RPC/Input 수신
      ↓ Authority Command Queue
FixedUpdateNetwork
      ↓
MafiaGameManager 검증
      ↓
[Networked] State 변경
      ↓ Tick snapshot/replication
```

턴 기반 게임이어도 Networked State 쓰기는 이 Simulation 경로로 통일한다. UI 표시와 애니메이션은 `Render()` 또는 복제 상태 변경 관찰부에서 처리하고 게임 규칙을 `Update()`에서 확정하지 않는다.

`MafiaWorldContext`와 View는 모든 Peer에 존재할 수 있지만 실행 역할은 다르다.

```text
State Authority Peer
└─ MafiaGameManager의 Command/Tick 실행
   └─ 검증 후 MafiaNetworkState 기록

Non-Authority Peer
└─ MafiaNetworkState 복제값 관찰
   └─ HUD/Animation 갱신 및 입력 요청 전송
```

Non-Authority의 로컬 `MafiaGameManager`가 라운드, 역할, 투표 결과를 확정하지 못하게 한다. 순수 규칙 클래스를 모든 Peer에 생성하더라도 상태 변경 진입점은 Authority 전용 Facade로 제한한다.

현재 SSAFY 데모와 친구방에는 Host Mode가 현실적인 선택이다. 다만 Host 사용자의 PC가 Server/State Authority도 겸하므로 악의적인 Host의 메모리·코드 조작까지 방어하는 구조는 아니다. 추후 경쟁 서비스 수준의 치팅 방지가 필요하면 동일한 규칙 계층을 Dedicated Server에서 실행하는 배포 구조를 검토한다.

```text
MafiaGameManager.StartGame
    ↓
RoleSystem.AssignRoles
    ↓
RoundSystem.StartRound
    ↓
VotingSystem.StartVote
    ↓
WinConditionSystem.Evaluate
```

Photon 콜백이 System을 서로 직접 호출하지 않는다. 네트워크 입력은 `MafiaGameManager`가 검증한 뒤 현재 상태에 반영한다.

## 10. Asset, Prefab, Pool, Atlas

### 책임 분리

```text
AssetManager
  에셋 Load/Release와 Handle 수명
       ↓
PrefabFactory
  Prefab 조회와 Instantiate
       ↓
PoolManager
  생성된 Instance 재사용
```

`PrefabLoader`라는 이름도 사용할 수 있지만 Instantiate까지 담당한다면 `PrefabFactory`가 역할을 더 정확히 설명한다.

### Pool Scope

```text
PoolManager [App]
├─◆── GlobalPoolScope
├─ CreateWorldScope(InGame)  → IWorldPool로 반환, InGameContext가 소유
└─ CreateWorldScope(MafiaWorld) → IWorldPool로 반환, MafiaWorldContext가 소유
```

Pool key에는 Prefab 파일 이름 문자열을 사용하지 않는다.

```text
권장
├─ PrefabId
├─ Catalog Entry
└─ 타입이 명확한 Pool Key

비권장
└─ "ItemIcon_Prefab"
```

Asset Handle은 Pool Instance보다 먼저 Release하면 안 된다.

```text
Pool Scope 종료
  1. 대여된 Instance 회수/제거
  2. Pool Instance 제거
  3. Prefab Handle Release
```

### UI Atlas와 사용자 그림

```text
빌드에 포함된 UI Sprite
└─ UIAtlasManager
   └─ IAssetProvider

사용자가 업로드한 그림
└─ ArtworkImageLoader
   └─ ArtworkTextureCache
```

사용자 그림은 Addressables나 UI Atlas 대상이 아니다.

## 11. Scene Loader와 Navigation

### Scene

Scene 전환 정책은 `SceneFlowManager` 하나로 통일하되, 실제 로더는 일반 Unity 씬과 Fusion 네트워크 씬으로 분리한다.

```text
AppFlowManager
  이동 목적 결정
       ↓
SceneFlowManager
  입력 잠금, Loading UI, Loader 선택, Scene Load/Unload 완료까지 전환 순서 관리
       │
       ├─→ UnitySceneLoader
       │     └─ Unity SceneManager
       │        MainMenu / InGame / PlayerSandbox
       │
       └─→ FusionSceneLoader
             └─ FusionRoomSession
                   └─ NetworkRunner.LoadScene
                      MafiaWorld
```

```csharp
public enum SceneLoadChannel
{
    Unity,
    Fusion
}
```

`SceneCatalog`의 각 Route는 `SceneLoadChannel`을 하나만 가진다. 한 번의 전환에서 두 Loader를 동시에 호출해서는 안 되며, 특히 `MafiaWorld`를 `UnitySceneLoader`와 `NetworkRunner.LoadScene()`으로 중복 로드하면 안 된다.

`FusionSceneLoader`는 활성 `FusionRoomSession`이 없으면 실패하고, `Runner.IsSceneAuthority`를 검사한 뒤에만 로드를 요청한다. 실제 클라이언트 동기화와 Scene Object 연결은 Runner에 등록된 `INetworkSceneManager` 구현이 담당한다.

```text
MainMenu → InGame
└─ UnitySceneLoader만 사용

Mafia Room → MafiaWorld
└─ FusionSceneLoader만 사용
   └─ Scene Authority → NetworkRunner.LoadScene
```

`SceneManagerEx`, `SceneFlowManager`, 각 Loader가 서로 다른 전환 정책을 중복해서 가지면 안 된다. Flow는 정책과 공통 연출, Loader는 실제 API 호출만 담당한다.

`SceneFlowManager`는 `InGameContext`나 `MafiaWorldContext`를 참조하거나 직접 Dispose하지 않는다. 직접 소유자는 각 Scene의 EntryPoint다.

```text
SceneFlowManager
└─ Scene Unload 요청/완료 대기
        ↓
Scene이 EntryPoint GameObject 파괴
        ↓
InGameEntryPoint.OnDestroy
        ↓ 직접 소유한 Context Dispose
InGameContext.Dispose
├─ WorldEventBus
├─ IWorldUI
├─ LocalPlayer
├─ IWorldPool
└─ Navigation
```

따라서 `Liri.Infrastructure.SceneFlowManager → InGameContext` 의존은 생기지 않는다. 나중에 Scene Unload 전에 비동기 저장 확인이 반드시 필요해질 때만 Core의 `IWorldLifetime` 같은 계약을 App EntryPoint가 등록하는 방식을 추가한다.

### MafiaWorld 초기화 시점

일반 Unity `Start()` 호출 순서만으로 Mafia Runtime을 열지 않는다. Scene NetworkObject는 Runner에 attach되고 `NetworkBehaviour.Spawned()`가 호출된 뒤에야 Networked Property와 RPC를 사용할 수 있다.

```text
FusionSceneLoader Load 완료
        ┐
        ├─→ MafiaWorldEntryPoint.TryInitialize
        │
MafiaNetworkState.Spawned 완료
        ┘
                 ↓ 두 조건 모두 충족, 정확히 한 번
          MafiaWorldContext.Create
                 ↓
          Authority/Replica 역할 분기
```

EntryPoint에는 `isInitialized`, `SceneTransitionId`, Scope CancellationToken을 둔다. 중복 callback은 무시하고, 초기화 전에 방을 나가거나 씬이 폐기되면 생성 작업을 취소하고 이미 만든 Scope를 역순 정리한다.

### Navigation

```text
AppServices
└─◆── NavMeshDataLoader
      └─ NavMeshData 에셋 Load/Release

InGameContext
└─◆── InGameNavigationManager
      ├─→ 현재 Scene NavMeshSurface
      └─→ INavigationDataProvider

MafiaWorldContext
└─◆── MafiaNavigationManager
      ├─→ 현재 Scene NavMeshSurface
      └─→ INavigationDataProvider
```

정적 NavMeshData가 Scene에 포함돼 있다면 Loader가 할 일은 적다. 동적 로드나 월드 변형이 필요한 경우에만 `NavMeshDataLoader`를 확장한다.

## 12. UI 최종 구조

### Hierarchy

처음에는 Screen Space - Overlay Canvas 하나로 시작한다. 각 Root는 별도 Canvas가 아니라 자식 RectTransform이다.

```text
@UIRoot [@AppRoot Child, 별도 DontDestroyOnLoad 호출 없음]
└─ Canvas
   ├─ CanvasScaler
   ├─ GraphicRaycaster
   ├─ FixedRoot
   ├─ WindowRoot
   ├─ PopupRoot
   ├─ ModalRoot
   ├─ ToastRoot
   └─ SystemRoot
```

`@AppRoot`만 root GameObject이며 `@UIRoot`는 그 Transform 자식이다. `GameInstance.Awake()`에서 `DontDestroyOnLoad(gameObject)`를 한 번 호출하면 UI 전체도 함께 유지된다.

uGUI 입력용 EventSystem도 `@AppRoot`의 자식으로 하나만 유지한다. 새 Input System을 사용할 때 `@EventSystem` GameObject에는 `EventSystem`과 `InputSystemUIInputModule` 컴포넌트를 둔다.

```text
00_Bootstrap
└─ @AppRoot/@EventSystem 있음

10_MainMenu       EventSystem 없음
InGameScene      EventSystem 없음
30_MafiaWorld     EventSystem 없음
90_PlayerSandbox  독립 실행이 필요할 때만 Sandbox 전용 Bootstrap 사용
```

Scene를 단독 실행하는 개발 편의 때문에 EventSystem을 각 Scene에 복제하지 않는다. Sandbox는 전용 Bootstrap을 함께 로드하거나 테스트 전용 Setup으로 명시해 런타임 중 EventSystem이 둘이 되지 않게 한다.

Root를 나누는 목적은 정렬 범위를 제한하는 것이다.

```text
InventoryWindow.SetAsLastSibling()
  → WindowRoot 안에서만 앞으로 이동
  → Modal/System UI 위로 올라가지 않음
```

World Space Canvas는 이 전역 Canvas와 별개다. NPC Nameplate나 월드 상호작용 표시는 개별 World UI Prefab 또는 WorldContext가 소유하는 별도 Canvas를 사용한다.

### 클래스 상속

```text
UIBase
├─ UIFixed
├─ UIWindow
│  └─ UIDraggable
├─ UIPopup
└─ UIModal
```

```text
UIRoot
  UI Layer의 Parent RectTransform 보관

UIBase
  개별 UI의 Initialize/Open/Close 공통 동작

UIManager
  UI 생성, 등록, Layer 정책, Scope 생성
```

`UIBase`가 `GameInstance`나 `UIManager`를 직접 조회하지 않도록 한다. 공통 View 수명 동작만 둔다.

### UIManager 내부

```text
UIManager
├─◆── UIRegistry
│     └─ Dictionary<UIId, UIHandle>
├─◆── FixedUIRegistry
├─◆── PopupStackManager
│     └─ Stack<UIPopup>
├─◆── WindowOrderManager
│     └─ LinkedList<UIWindow>
├─◆── ModalStackManager
│     └─ Stack<UIModal>
├─◆── ToastQueue
│     └─ Queue<ToastRequest>
└─◆── UIViewFactory
      ├─→ IPrefabFactory
      └─→ IWorldPoolFactory
```

Popup과 Modal은 최상단부터 닫는 정책일 때 Stack을 사용한다. 중간 항목의 임의 제거가 필수라면 Stack을 억지로 뒤집지 말고 LinkedList/List 또는 별도 Handle Registry를 사용한다.

### WorldUIScope

전역 UIManager가 씬 UI를 생성하더라도 소유권은 World Scope에 남긴다.

```text
WorldUIScope
├─ 이 World가 연 UIHandle 목록
├─ HUD/Popup 구독 목록
└─ Dispose 시 모두 Close/Unsubscribe
```

이를 통해 씬 이동 후 UIManager Dictionary에 파괴된 씬 UI가 남는 문제를 방지한다.

## 13. 이벤트와 비동기 경합

전역 EventBus에는 앱 전체 사건만 둔다.

```text
AppEventBus
├─ LoggedIn
├─ LoggedOut
├─ ConnectionLost
└─ SceneTransitioned
```

월드 기능 이벤트는 `WorldEventBus`를 사용한다.

```text
InGame WorldEventBus
├─ ArtworkPlaced
├─ DrawingCompleted
└─ QuestUpdated

Mafia WorldEventBus
├─ RoundStarted
├─ VoteSubmitted
└─ RoleRevealed
```

World가 종료될 때 EventBus 자체를 Dispose하면 구독 누수를 줄일 수 있다.

한 상태는 한 객체만 변경한다.

```text
Client UI/Input ─→ MafiaNetworkState Command/RPC
                           ↓ State Authority에서 검증
                    Authority Command Queue
Authority Timer ────────────┤
                            ↓ FixedUpdateNetwork
                    MafiaGameManager → Pure Rule Systems
                           ↓
                    MafiaNetworkState 기록
                           ↓ replication
                    Replica UI Presenter
```

비동기 요청에는 다음을 적용한다.

- `UserId`, `RoomId`, `RoundId`, `RequestId` 검증
- `SceneTransitionId`와 `MafiaNetworkState.Spawned` 준비 상태 검증
- Scope별 CancellationToken
- 늦게 도착한 이전 Round 응답 폐기
- 중복 제출 멱등 처리
- Unity Object 변경은 Main Thread에서 실행

## 14. 최종 디렉터리 구조

```text
Assets/
├─ _Liri/
│  ├─ App/
│  │  ├─ Runtime/
│  │  │  ├─ Bootstrap/
│  │  │  │  ├─ GameInstance.cs
│  │  │  │  ├─ AppServices.cs
│  │  │  │  ├─ AppComposition.cs
│  │  │  │  └─ AppCompositionRoot.cs
│  │  │  ├─ Flow/
│  │  │  │  └─ AppFlowManager.cs
│  │  │  ├─ EntryPoints/
│  │  │  │  ├─ MainMenuEntryPoint.cs
│  │  │  │  ├─ MainMenuController.cs
│  │  │  │  ├─ InGameEntryPoint.cs
│  │  │  │  └─ MafiaWorldEntryPoint.cs
│  │  │  └─ Session/
│  │  │     └─ UserSessionManager.cs
│  │  ├─ Config/
│  │  │  ├─ ProjectConfig.cs
│  │  │  └─ CatalogAssets/
│  │  ├─ Prefabs/
│  │  │  └─ PF_AppRoot.prefab
│  │  └─ Scenes/
│  │     ├─ 00_Bootstrap.unity
│  │     ├─ 10_MainMenu.unity
│  │     ├─ InGameScene.unity
│  │     ├─ 30_MafiaWorld.unity
│  │     └─ 90_PlayerSandbox.unity
│  │
│  ├─ Core/
│  │  ├─ Events/
│  │  │  ├─ AppEventBus.cs
│  │  │  ├─ WorldEventBus.cs
│  │  │  └─ EventSubscription.cs
│  │  ├─ Lifecycle/
│  │  ├─ IDs/
│  │  │  ├─ AtlasId.cs
│  │  │  ├─ PlayerId.cs
│  │  │  ├─ ItemId.cs
│  │  │  ├─ PrefabId.cs
│  │  │  ├─ SceneId.cs
│  │  │  └─ UIId.cs
│  │  ├─ Contracts/
│  │  │  ├─ Assets/
│  │  │  │  ├─ IAssetProvider.cs
│  │  │  │  └─ IPrefabFactory.cs
│  │  │  ├─ Pooling/
│  │  │  │  ├─ IWorldPoolFactory.cs
│  │  │  │  └─ IWorldPool.cs
│  │  │  ├─ UI/
│  │  │  │  ├─ IWorldUI.cs
│  │  │  │  ├─ IUIAtlasProvider.cs
│  │  │  │  ├─ IUIAtlasCatalog.cs
│  │  │  │  └─ ILoadingPresenter.cs
│  │  │  ├─ Input/
│  │  │  │  ├─ IInputGate.cs
│  │  │  │  └─ IInputModeController.cs
│  │  │  ├─ Navigation/
│  │  │  │  └─ INavigationDataProvider.cs
│  │  │  ├─ Player/
│  │  │  │  ├─ IPlayerSession.cs
│  │  │  │  ├─ IInventoryService.cs
│  │  │  │  ├─ IEquipmentService.cs
│  │  │  │  ├─ IPlayerRepository.cs
│  │  │  │  ├─ PlayerProfileSnapshot.cs
│  │  │  │  └─ EquipmentSnapshot.cs
│  │  │  ├─ Network/
│  │  │  │  ├─ INetworkRoomSession.cs
│  │  │  │  └─ INetworkPlayerRegistry.cs
│  │  │  └─ Artwork/
│  │  │     ├─ IArtworkEvaluationService.cs
│  │  │     ├─ ArtworkEvaluationRequest.cs
│  │  │     └─ ArtworkEvaluationResult.cs
│  │  └─ Utilities/
│  │
│  ├─ Infrastructure/
│  │  ├─ AssetManagement/
│  │  │  ├─ AssetManager.cs
│  │  │  ├─ PrefabFactory.cs
│  │  │  ├─ Catalogs/
│  │  │  │  ├─ PrefabCatalogEntry.cs
│  │  │  │  ├─ PrefabCatalog.cs
│  │  │  │  └─ UIAtlasCatalog.cs
│  │  │  ├─ Loading/                    후순위 Addressables 도입 시 추가
│  │  │  │  ├─ IAssetLoader.cs
│  │  │  │  └─ AddressableAssetLoader.cs
│  │  │  └─ Pooling/
│  │  │     ├─ PoolManager.cs
│  │  │     ├─ PoolScope.cs
│  │  │     ├─ ObjectPool.cs
│  │  │     └─ PoolableObject.cs
│  │  ├─ SceneLoading/
│  │  │  ├─ SceneFlowManager.cs
│  │  │  ├─ ISceneLoader.cs
│  │  │  ├─ UnitySceneLoader.cs
│  │  │  ├─ FusionSceneLoader.cs
│  │  │  └─ SceneCatalog.cs
│  │  ├─ Input/
│  │  │  ├─ InputManager.cs
│  │  │  └─ LiriInputActions.inputactions
│  │  ├─ Audio/
│  │  │  ├─ AudioManager.cs
│  │  │  ├─ AudioRoot.cs
│  │  │  └─ AudioCatalog.cs
│  │  ├─ Navigation/
│  │  │  ├─ NavMeshDataLoader.cs
│  │  │  ├─ PathRequest.cs
│  │  │  └─ PathResult.cs
│  │  ├─ Backend/
│  │  │  ├─ BackendApiClient.cs
│  │  │  ├─ DTO/
│  │  │  ├─ Serialization/
│  │  │  └─ Repositories/
│  │  ├─ Artwork/
│  │  │  ├─ ArtworkImageLoader.cs
│  │  │  └─ ArtworkTextureCache.cs
│  │  ├─ AI/
│  │  │  └─ BackendArtworkEvaluationService.cs
│  │  └─ Network/
│  │     └─ Fusion/
│  │        ├─ FusionSessionManager.cs
│  │        ├─ FusionRoomSession.cs
│  │        ├─ FusionCallbacksAdapter.cs
│  │        ├─ NetworkRunnerFactory.cs
│  │        ├─ NetworkPlayerRegistry.cs
│  │        └─ ReconnectFlow.cs            선택 구현/후순위
│  │
│  ├─ UI/
│  │  ├─ Runtime/
│  │  │  ├─ Core/
│  │  │  │  ├─ UIManager.cs
│  │  │  │  ├─ UIRoot.cs
│  │  │  │  ├─ UIBase.cs
│  │  │  │  ├─ UIFixed.cs
│  │  │  │  ├─ UIWindow.cs
│  │  │  │  ├─ UIDraggable.cs
│  │  │  │  ├─ UIPopup.cs
│  │  │  │  └─ UIModal.cs
│  │  │  ├─ Navigation/
│  │  │  │  ├─ PopupStackManager.cs
│  │  │  │  ├─ WindowOrderManager.cs
│  │  │  │  └─ ModalStackManager.cs
│  │  │  ├─ Registry/
│  │  │  │  ├─ UIRegistry.cs
│  │  │  │  └─ WorldUIScope.cs
│  │  │  ├─ Toast/
│  │  │  └─ Atlas/
│  │  │     ├─ UIAtlasManager.cs
│  │  │     └─ AtlasHandleCache.cs
│  │  ├─ Views/
│  │  │  └─ MainMenuView.cs
│  │  ├─ Prefabs/
│  │  └─ Atlases/
│  │
│  ├─ Features/
│  │  ├─ Player/
│  │  │  ├─ Runtime/
│  │  │  │  ├─ LocalPlayerContext.cs
│  │  │  │  ├─ LocalPlayerSpawner.cs
│  │  │  │  ├─ PlayerInputReader.cs
│  │  │  │  ├─ OfflinePlayerController.cs
│  │  │  │  ├─ CharacterMotor.cs
│  │  │  │  ├─ PlayerAnimatorController.cs
│  │  │  │  ├─ FirstPersonCameraController.cs
│  │  │  │  └─ PlayerInteractor.cs
│  │  │  ├─ Session/
│  │  │  │  ├─ PlayerSession.cs
│  │  │  │  ├─ Profile/
│  │  │  │  ├─ Inventory/
│  │  │  │  ├─ Equipment/
│  │  │  │  ├─ ArtworkCollection/
│  │  │  │  └─ GalleryLayout/
│  │  │  ├─ Prefabs/
│  │  │  ├─ Animations/
│  │  │  └─ Data/
│  │  │
│  │  ├─ InGame/
│  │  │  ├─ World/
│  │  │  │  ├─ InGameContext.cs
│  │  │  │  ├─ InGameSceneReferences.cs
│  │  │  │  └─ InGameNavigationManager.cs
│  │  │  ├─ Drawing/
│  │  │  │  └─ ArtworkEvaluationController.cs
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
│  │  │  │  ├─ MafiaWorldContext.cs
│  │  │  │  ├─ MafiaWorldSceneReferences.cs
│  │  │  │  └─ MafiaNavigationManager.cs
│  │  │  ├─ Match/
│  │  │  │  ├─ MafiaGameManager.cs
│  │  │  │  └─ MafiaMatchState.cs
│  │  │  ├─ Round/
│  │  │  ├─ Role/
│  │  │  ├─ Voting/
│  │  │  ├─ Interaction/
│  │  │  ├─ Networking/
│  │  │  │  ├─ NetworkPlayerSpawner.cs
│  │  │  │  └─ MafiaNetworkState.cs
│  │  │  ├─ UI/
│  │  │  ├─ Prefabs/
│  │  │  └─ Data/
│  │
│  ├─ Shared/
│  │  ├─ Runtime/
│  │  ├─ Prefabs/
│  │  ├─ Materials/
│  │  ├─ Shaders/
│  │  └─ Audio/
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

## 15. Assembly Definition과 namespace

새 프로젝트에서는 처음부터 모든 작은 폴더에 asmdef를 만들지 않는다. 다음 상위 경계 정도로 시작한다.

```text
Liri.Core
Liri.Infrastructure
Liri.UI
Liri.Player
Liri.InGame
Liri.Mafia
Liri.App              최상위 조립, 다른 Runtime assembly 참조 가능
Liri.Tests
```

권장 의존 방향은 다음과 같다.

```text
                         Liri.App
       ┌────────────────────┼────────────────────┐
       ↓                    ↓                    ↓
Liri.Infrastructure       Liri.UI        InGame / Mafia
       │                    │                 │
       └──────────────┬─────┘                 ↓
                      ↓                  Liri.Player
                   Liri.Core  ←───────────────┘

Liri.App → Liri.Core
Liri.App → Liri.Infrastructure
Liri.App → Liri.UI
Liri.App → Liri.Player
Liri.App → Liri.InGame
Liri.App → Liri.Mafia

Liri.Infrastructure → Liri.Core
Liri.UI             → Liri.Core
Liri.Player         → Liri.Core
Liri.InGame      → Liri.Core + Liri.Player
Liri.Mafia          → Liri.Core + Liri.Player   필요할 때만

Liri.Player         ─X→ Liri.App
Liri.Player         ─X→ Liri.InGame / Liri.Mafia
Liri.InGame      ─X→ Liri.App
Liri.Mafia          ─X→ Liri.App
Liri.UI             ─X→ Liri.App
Liri.Infrastructure ─X→ Liri.App
```

Runtime assembly는 가능한 한 `Liri.Core`의 계약에 의존한다. 다만 상위 Feature가 명확한 하위 Gameplay Module을 사용하는 단방향 참조는 허용한다. `LocalPlayerSpawner`, `CharacterMotor`, `LocalPlayerContext`를 사용하는 `Liri.InGame → Liri.Player`가 그 예다. 마피아에서 같은 플레이어 이동 기반을 재사용할 때만 `Liri.Mafia → Liri.Player`도 추가한다.

반대 방향인 `Liri.Player → InGame/Mafia`는 금지한다. Player는 어느 월드에서 사용하는지 모르며, 월드별 규칙도 포함하지 않는다. 이 관계에는 Core 인터페이스를 억지로 추가하지 않아도 되고 순환 참조도 생기지 않는다.

필요한 Unity Package/ThirdParty assembly는 직접 참조할 수 있다. 예를 들어 `Liri.Mafia`는 Photon Fusion assembly를, `Liri.Infrastructure`는 Addressables·Input System·Fusion assembly를 참조할 수 있다.

| asmdef | 프로젝트 내부 참조 |
|---|---|
| `Liri.Core` | 없음 |
| `Liri.Infrastructure` | `Liri.Core` |
| `Liri.UI` | `Liri.Core` |
| `Liri.Player` | `Liri.Core` |
| `Liri.InGame` | `Liri.Core`, `Liri.Player` |
| `Liri.Mafia` | `Liri.Core`, 필요 시 `Liri.Player` |
| `Liri.App` | 위 Runtime assembly 전체 |

```text
Core Contracts
├─ IArtworkEvaluationService
├─ IPlayerSession / IInventoryService / IEquipmentService
├─ IPlayerRepository / PlayerProfileSnapshot / EquipmentSnapshot
├─ IWorldUI / IWorldPool
├─ INavigationDataProvider
├─ INetworkRoomSession / INetworkPlayerRegistry
└─ ILoadingPresenter / IInputGate

AppCompositionRoot
├─ 구체 구현 생성
├─ Core 계약 타입으로 연결
└─ EntryPoint에 Feature Context 생성 재료 전달
```

Core 계약은 assembly 경계를 통과해야 하는 안정된 최소 기능만 노출한다. 모든 구체 클래스마다 인터페이스를 만들지 않으며, 계약 DTO도 Unity GameObject나 다른 assembly의 구현 타입을 포함하지 않는다.

`InGameEntryPoint`와 `MafiaWorldEntryPoint`가 Feature 폴더에 있으면 `Features → App` 역참조가 필요해진다. 따라서 두 클래스와 `MainMenuEntryPoint`는 반드시 `Liri.App/Runtime/EntryPoints`에 둔다. Unity는 assembly 간 순환 참조를 허용하지 않으므로 이 위치 규칙은 선택 사항이 아니다.

namespace도 같은 경계를 따른다.

```csharp
namespace Liri.App;
namespace Liri.Infrastructure.Assets;
namespace Liri.UI;
namespace Liri.Features.Player;
namespace Liri.Features.InGame;
namespace Liri.Features.Mafia;
```

AI 평가는 별도 `Liri.ArtworkEvaluation` assembly를 만들지 않는다.

```text
Liri.Core/Contracts/Artwork
└─ IArtworkEvaluationService + Request/Result

Liri.Infrastructure/AI
└─ BackendArtworkEvaluationService : IArtworkEvaluationService

Liri.InGame/Drawing
└─ ArtworkEvaluationController → IArtworkEvaluationService

Liri.App/AppCompositionRoot
└─ 구현 생성 및 주입
```

## 16. 객체 조립 코드 원칙

`AppServices`는 객체를 보관하는 역할만 담당한다. 생성 코드는 `AppCompositionRoot`로 분리한다.

### Bootstrap Awake 규칙

서로 다른 GameObject의 `Awake()` 순서는 보장되지 않는다. Script Execution Order에 의존하지 않고 초기화를 단계로 나눈다.

```text
Scene Deserialize
└─ SerializeField와 Component 참조 사용 가능

Awake / OnEnable                    GameObject 간 순서 가정 금지
├─ GameInstance
│  ├─ Singleton/DDOL 확정
│  └─ SerializeField만 이용해 Composition Build
├─ UIRoot
│  └─ 자기 RectTransform/Component 캐싱만
├─ AudioRoot
│  └─ 자기 AudioSource/Component 캐싱만
└─ 기타 Root
   └─ 자기 참조 캐싱만

Start 또는 AppBootstrapper.StartAsync
├─ Services.InitializeAsync
├─ 서비스 간 구독/연결
└─ 완료 후 AppFlowManager.StartAsync
```

금지 예시는 다음과 같다.

```csharp
// UIRoot.Awake / AudioRoot.Awake / 자식 Root.OnEnable에서 금지
GameInstance.Instance.Services.UI.Open(...);
GameInstance.Instance.Services.Audio.Play(...);
```

`AppCompositionRoot.Build`가 읽는 UIRoot Layer, AudioSource, PoolRoot는 Unity 직렬화로 이미 유효한 필드여야 한다. 자식 Root의 `Awake()`가 값을 채워줘야만 Build가 성공하는 구조를 만들지 않는다. 런타임 탐색이 꼭 필요하면 `GameInstance`가 명시적으로 `CollectReferences()`를 먼저 호출하고 그 반환값으로 Build한다.

```text
GameInstance.Awake
    ↓
AppCompositionRoot.Build(config, Unity roots)
    ↓
AppComposition
├─ Services
└─ Flow
```

개념적인 코드 형태는 다음과 같다.

```csharp
public sealed class GameInstance : MonoBehaviour
{
    public static GameInstance Instance { get; private set; }

    public AppServices Services { get; private set; }
    public AppFlowManager Flow { get; private set; }

    [SerializeField] private ProjectConfig _config;
    [SerializeField] private UIRoot _uiRoot;
    [SerializeField] private AudioRoot _audioRoot;
    [SerializeField] private Transform _globalPoolRoot;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        AppComposition composition = AppCompositionRoot.Build(
            _config,
            _uiRoot,
            _audioRoot,
            _globalPoolRoot);

        Services = composition.Services;
        Flow = composition.Flow;
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        Flow?.Shutdown();
        Services?.Shutdown();

        Flow = null;
        Services = null;
        Instance = null;
    }
}
```

실제 비동기 초기화는 프로젝트의 Unity 버전과 Task/Awaitable 정책을 결정한 후 `StartAsync` 계층에서 명시적으로 수행한다. 생성자나 다른 Manager의 `Init()` 내부에서 전역 객체를 다시 찾지 않는다.

## 17. EntryPoint 주입 원칙

아래 컴포넌트는 InGame Scene에 붙지만 파일과 namespace는 `Liri.App/Runtime/EntryPoints`, `Liri.App`이다. Feature assembly 내부에는 두지 않는다.

```csharp
public sealed class InGameEntryPoint : MonoBehaviour
{
    [SerializeField] private InGameSceneReferences _sceneReferences;

    private InGameContext _context;

    private void Start()
    {
        AppServices services = GameInstance.Instance.Services;
        IPlayerSession player = services.UserSession.RequireCurrent();

        IWorldPool worldPool = services.Pools.CreateWorldScope(SceneId.InGame);
        IWorldUI worldUI = services.UI.CreateWorldScope(SceneId.InGame);
        INavigationDataProvider navigation =
            services.NavMeshLoader.CreateWorldProvider(_sceneReferences.NavMesh);

        _context = InGameContext.Create(
            _sceneReferences,
            player,
            worldUI,
            worldPool,
            navigation,
            services.ArtworkEvaluation);
    }

    private void OnDestroy()
    {
        _context?.Dispose();
        _context = null;
    }
}
```

`InGameContext.Create`가 성공하면 위 World Scope의 소유권은 Context로 이전된다. 초기화 도중 예외가 발생하면 EntryPoint가 아직 이전되지 않은 Scope를 즉시 정리해야 한다. 실제 구현에서는 별도의 `InGameFactory` 또는 실패 시 역순 Dispose 코드로 이 규칙을 보장한다.

MainMenu도 View가 App에 접근하지 않도록 같은 방향으로 조립한다.

```text
MainMenuEntryPoint [Liri.App]
├─→ GameInstance.Flow
├─→ MainMenuView [Liri.UI]
└─◆── MainMenuController [Liri.App]
      ├─→ MainMenuView
      └─→ AppFlowManager
```

`MainMenuView`는 버튼 이벤트와 표시만 제공하고 `GameInstance.Instance`를 조회하지 않는다.

하위 시스템은 `GameInstance`를 모른다.

```csharp
public sealed class DrawingManager
{
    private readonly IArtworkEvaluationService _evaluation;
    private readonly WorldEventBus _events;

    public DrawingManager(
        IArtworkEvaluationService evaluation,
        WorldEventBus events)
    {
        _evaluation = evaluation;
        _events = events;
    }
}
```

## 18. Transform과 Scene 관리

```text
사람이 눈으로 배치해야 하는 공간 요소
→ Scene Hierarchy

캐릭터 내부 Socket/Camera Anchor
→ Prefab Hierarchy

코드가 생성 시점과 개수를 결정
→ PrefabFactory / Pool

기본 설정과 Asset 참조
→ ScriptableObject Catalog

서버/사용자 소유 데이터
→ JSON DTO
```

Player SpawnPoint, SeatAnchor, NavMeshSurface, Lighting, Volume은 Scene에 둔다. UnityChan, HUD, Runtime Effect는 코드로 생성해도 된다. 일반적인 Scene Transform을 JSON으로 중복 관리하지 않는다.

## 19. 오늘 구현할 범위

오늘 목표가 `시작 버튼 → InGame → UnityChan Spawn → 이동 → 1인칭 카메라`라면 다음만 구현한다.

```text
App
├─ GameInstance
├─ AppServices
├─ AppCompositionRoot
├─ AppComposition
├─ AppFlowManager
├─ MainMenuEntryPoint
├─ MainMenuController
└─ InGameEntryPoint

Infrastructure
├─ SceneFlowManager
├─ UnitySceneLoader
├─ InputManager
└─ PrefabFactory

UI
├─ UIRoot
├─ UIBase
├─ UIManager
└─ MainMenuView

Player
├─ LocalPlayerContext
├─ LocalPlayerSpawner
├─ PlayerInputReader
├─ OfflinePlayerController
├─ CharacterMotor
└─ FirstPersonCameraController

InGame
├─ InGameContext
└─ InGameSceneReferences
```

```text
MainMenu StartButton
        ↓
MainMenuView event
        ↓
MainMenuController [Liri.App]
        ↓
AppFlowManager.EnterInGame
        ↓
SceneFlowManager.Load
        ↓
UnitySceneLoader
        ↓
InGameEntryPoint [Liri.App]
        ↓
InGameContext 생성
        ↓
LocalPlayerSpawner.Spawn
        ↓
PlayerInputReader → OfflinePlayerController → CharacterMotor
                                           → FirstPersonCameraController
```

Pool, Atlas, Navigation, Photon, Backend, AI는 폴더 경계를 예약할 수 있지만 실제 구현은 필요한 시점에 추가한다.

## 20. 최종 승인 규칙

다음 규칙을 코드 리뷰 기준으로 사용한다.

- Singleton은 `GameInstance` 하나만 허용한다.
- `AppServices.Instance`를 만들지 않는다.
- `GameInstance.Instance` 직접 접근은 Bootstrap/Flow/EntryPoint에만 허용한다.
- Scene EntryPoint와 `MainMenuController`는 `Liri.App`에 두며 다른 Runtime assembly는 `Liri.App`을 참조하지 않는다.
- Infrastructure/UI/Session 경계를 넘는 주입은 `Liri.Core` 계약 타입을 사용한다. 명시적으로 허용한 `InGame/Mafia → Player` Gameplay 참조만 예외다.
- `Liri.InGame → Liri.Player`를 허용하고, 필요할 때만 `Liri.Mafia → Liri.Player`를 추가한다. 반대 참조는 금지한다.
- Core의 `IPlayerSession`과 하위 계약은 `Liri.Player` 구현 타입을 노출하지 않고 Core ID/계약/Snapshot만 사용한다.
- `DontDestroyOnLoad`는 root인 `@AppRoot`에만 한 번 적용한다.
- 전역 uGUI EventSystem은 `@AppRoot` 아래 하나만 두고 MainMenu/World Scene에는 추가하지 않는다.
- 자식 Root의 `Awake`/`OnEnable`에서는 `GameInstance.Instance.Services`를 조회하지 않는다.
- `AppServices`에는 앱 전체 수명 서비스와 Session Manager만 둔다.
- 로그인 데이터는 `PlayerSession`, Photon 방 데이터는 `FusionRoomSession`이 소유한다.
- 월드 기능은 각 `WorldContext`가 소유한다.
- 각 WorldContext의 직접 Dispose 소유자는 Scene EntryPoint이며 `SceneFlowManager`는 Feature Context를 참조하지 않는다.
- Flow/Manager/System 사이 순환 참조를 만들지 않는다.
- Scene UI, Pool, Event 구독은 World Scope로 정리한다.
- UIBase는 전역 서비스를 직접 조회하지 않는다.
- Asset, Prefab 생성, Pool 재사용 책임을 합치지 않는다.
- Pathfinding Runtime은 월드가 소유하고 NavMesh 에셋 로더만 전역에 둔다.
- Photon 연결 코드에 마피아 규칙을 넣지 않는다.
- 전체 재접속을 조율하는 `ReconnectFlow`는 `FusionSessionManager`가 소유하며 폐기된 Room/Runner 참조를 보관하지 않는다.
- `NetworkRunner`는 Room Session마다 새로 만들며 연결 종료·실패 후 재사용하거나 Pool에 넣지 않는다.
- 일반 씬은 `UnitySceneLoader`, 네트워크 씬은 `FusionSceneLoader` 하나만 사용한다.
- MafiaWorld 초기화는 Unity `Start()` 순서가 아니라 Scene Load 완료와 `MafiaNetworkState.Spawned()` 준비를 모두 확인한다.
- MafiaWorld의 공개 상태는 State Authority만 `MafiaNetworkState`에 기록한다.
- Authority Command는 Queue를 거쳐 `FixedUpdateNetwork()`에서 검증하고 Networked State에 반영한다.
- 비공개 역할과 투표 상세를 모든 Peer에 공개되는 Networked Property에 넣지 않는다.
- 외부 AI API는 Spring Backend를 통해 호출한다.
- AI 평가만을 위한 별도 Feature assembly는 만들지 않는다.
- 일반 Transform은 Scene/Prefab으로 관리하고 JSON은 서버/저장 데이터에 사용한다.
- 저장은 `OnApplicationQuit`에만 의존하지 않는다.

이 규칙을 반영한 현재 Revision 4를 LIRI Unity 클라이언트의 최종 기준으로 승인한다.

## 21. 공식 문서 교차 확인

- [Unity Manual - Assembly definitions](https://docs.unity3d.com/Manual/assembly-definitions.html): assembly 참조와 순환 참조 제한
- [Unity Scripting API - DontDestroyOnLoad](https://docs.unity3d.com/ScriptReference/Object.DontDestroyOnLoad.html): root 대상과 전체 Transform 자식의 Scene 전환 생존 근거
- [Unity Scripting API - EventSystem](https://docs.unity3d.com/ScriptReference/EventSystems.EventSystem.html): UI 입력·레이캐스트·이벤트 전달과 단일 EventSystem 원칙
- [Unity Scripting API - MonoBehaviour.Awake](https://docs.unity3d.com/ScriptReference/MonoBehaviour.Awake.html): GameObject 간 비결정적 Awake 호출 순서
- [Unity Manual - Event function execution order](https://docs.unity3d.com/Manual/execution-order.html): 모든 Scene Awake 이후 Start 단계 사용 근거
- [Photon Fusion 2 - Scene Loading](https://doc.photonengine.com/fusion/current/manual/scene-loading): `INetworkSceneManager`, `NetworkRunner.LoadScene`, Scene Authority
- [Photon Fusion 2 - Network Object](https://doc.photonengine.com/fusion/current/manual/network-object): State Authority와 Networked State 복제
- [Photon Fusion 2 - Network Runner](https://doc.photonengine.com/fusion/current/manual/network-runner): Runner 인스턴스 1회 사용과 재생성 규칙
- [Photon Fusion 2 - Disconnect/Reconnect Sample](https://doc.photonengine.com/fusion/current/technical-samples/fusion-disconnect-reconnect): 이전 Runner 종료 후 새 Runner로 재접속/Host Migration하는 흐름
- [Photon Fusion 2 - Networked Properties](https://doc.photonengine.com/fusion/current/manual/data-transfer/networked-properties): Networked State를 `FixedUpdateNetwork()`에서 변경하는 지침
- [Photon Fusion 2 - Networked Controller Code](https://doc.photonengine.com/fusion/current/concepts-and-patterns/networked-controller-code): Fusion Simulation과 tick 실행 위치
- [Photon Fusion 2 - Choosing a Topology](https://doc.photonengine.com/fusion/current/fusion-choose): Host/Dedicated/Shared Mode의 신뢰와 운영 차이

공식 API의 세부 signature는 실제 프로젝트에 설치한 Unity/Fusion 버전을 기준으로 구현 시 다시 확인한다. 이 문서는 책임과 의존 방향을 고정하는 아키텍처 기준이다.
