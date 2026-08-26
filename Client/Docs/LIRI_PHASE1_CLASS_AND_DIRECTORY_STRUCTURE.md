# LIRI 1단계 클래스·디렉토리 구조

> 상태: 최종 아키텍처 승인 후 첫 구현 기준
>
> 범위: `시작 UI → 씬 전환 → UnityChan 생성 → 로컬 이동 → 1인칭 카메라`
>
> 참고 프로젝트: 현재 `UnityChanRPG`의 UnityChan 모델·애니메이션 에셋

이 문서는 전체 아키텍처를 다시 설계하는 문서가 아니다. 승인된 `GameInstance / AppServices / AppFlowManager / WorldContext` 구조에서 첫 번째 수직 기능을 실제로 구현하기 위한 파일 배치와 클래스 책임만 고정한다.

현재 `UnityChanRPG`의 파일은 참고 대상으로만 사용한다. 이 문서 작성 단계에서는 기존 씬, 프리팹, 스크립트를 이동하거나 수정하지 않는다.

---

## 1. 이번 구현의 완료 조건

다음 흐름이 한 번에 동작하면 1단계가 완료된 것이다.

```text
00_Bootstrap 실행
    ↓
@AppRoot와 AppServices 초기화
    ↓
10_MainMenu 로드
    ↓
Start 버튼 클릭
    ↓
Loading UI + 입력 잠금
    ↓
InGameScene 로드
    ↓
InGameEntryPoint가 InGameContext 생성
    ↓
PlayerSpawnPoint에 PF_LocalPlayer 생성
    ↓
UnityChan 표시
    ↓
WASD 이동 + 마우스 시점 + 점프
```

완료 기준은 다음과 같다.

- Build Settings의 첫 씬은 `00_Bootstrap`이다.
- `@AppRoot`는 씬 전환 후 하나만 존재한다.
- 시작 버튼을 여러 번 눌러도 씬 로드가 중복 실행되지 않는다.
- `InGameScene` 진입 시 로컬 플레이어가 정확히 한 번 생성된다.
- 이동 코드는 `Managers.*`, `GameInstance.Instance`, Legacy `UnityEngine.Input`에 의존하지 않는다.
- UnityChan의 이동은 `CharacterController`, 입력은 새 Input System을 사용한다.
- 1인칭 카메라에서 UnityChan의 머리·머리카락이 화면을 가리지 않는다.
- `InGameScene`를 나가면 `InGameContext`와 로컬 플레이어 참조가 정리된다.

이번 단계에서 구현하지 않는 항목은 Photon, AI 평가, Backend, 인벤토리, 장비, Addressables, Pool, UI Atlas, NavMesh다. 최종 구조의 자리는 유지하되 첫 수직 기능이 통과한 다음 붙인다.

---

## 2. 핵심 설계 결정

### 2.1 전역 접근은 App 계층에서만 한다

```text
GameInstance.Instance
        ↓
AppServices / AppFlowManager
        ↓ 필요한 의존성만 전달
EntryPoint
        ↓
WorldContext / Player / UI
```

허용되는 클래스:

- `GameInstance`
- `MainMenuEntryPoint`
- `InGameEntryPoint`
- `MainMenuController`처럼 `Liri.App`에 있는 최상위 흐름 클래스

금지되는 클래스:

- `CharacterMotor`
- `PlayerInputReader`
- `FirstPersonCameraController`
- `MainMenuView`
- `InGameContext` 이하 Feature 클래스

즉 다음 코드는 Player/UI/World 내부에 만들지 않는다.

```csharp
GameInstance.Instance.Services.Input ...
GameInstance.Instance.Services.UI ...
GameInstance.Instance.Services.Prefabs ...
```

### 2.2 UnityChan은 모델이고, PF_LocalPlayer가 플레이어다

UnityChan 원본 프리팹을 플레이어 루트로 바로 사용하지 않는다.

```text
PF_LocalPlayer                         프로젝트가 소유
├─ CharacterController                이동 충돌
├─ LIRI Player 컴포넌트               입력/이동/카메라
└─ ModelRoot
   └─ unitychan_dynamic               UnityChan 시각 모델
```

이렇게 하면 나중에 UnityChan을 다른 캐릭터로 바꾸더라도 입력, 이동, 카메라, Photon 코드를 유지할 수 있다.

### 2.3 1단계 이동은 CharacterController를 사용한다

현재 참고 프로젝트에는 Rigidbody 기반 Locomotion 프리팹과 `CharacterController` 기반 프로젝트 코드가 함께 존재한다. 새 구조에서는 둘을 섞지 않고 `CharacterController` 하나로 통일한다.

- `CharacterMotor`: 이동, 중력, 점프, Ground 판정
- `OfflinePlayerController`: 입력을 Motor/Camera/Animator에 전달
- `PlayerAnimatorDriver`: Animator 파라미터만 변경
- `FirstPersonCameraController`: Yaw/Pitch와 커서 시점

`Animator.applyRootMotion`은 1단계에서 `false`로 둔다. 실제 위치의 단일 소유자는 `CharacterMotor`다.

### 2.4 Transform은 프리팹과 씬에서 관리한다

이번 단계에서는 Transform을 JSON에 저장하지 않는다.

| 값 | 관리 위치 |
|---|---|
| 월드의 플레이어 시작 위치 | 씬의 `PlayerSpawnPoint` Transform |
| 카메라 눈높이 | `PF_LocalPlayer/CameraRig` Transform |
| UnityChan 모델 위치·회전 보정 | `PF_LocalPlayer/ModelRoot` Transform |
| CharacterController 높이·반경 | `PF_LocalPlayer` 컴포넌트 |
| 이동 속도·점프 높이·감도 | `PlayerMovementConfig.asset` |
| 사용자 가구·그림 배치 | 이후 서버 DTO/JSON 대상으로 구현 |

고정된 제작 데이터는 Scene/Prefab/ScriptableObject가 관리하고, 사용자가 런타임에 바꾸는 배치 데이터만 JSON 또는 서버 데이터로 관리한다.

---

## 3. 1단계 클래스 소유 구조도

표기:

- `◆──`: 직접 소유하고 생성·정리할 책임이 있음
- `→`: 참조해서 사용함
- `[Scene]`: Unity Scene이 GameObject 수명을 소유함
- `[Prefab]`: 생성된 Prefab 인스턴스가 컴포넌트 수명을 소유함

### 3.1 애플리케이션과 씬

```text
@AppRoot [DontDestroyOnLoad]
│
├─ GameInstance : MonoBehaviour
│  ◆── AppServices
│  ◆── AppFlowManager
│  →   UIRoot
│
├─ @UIRoot : UIRoot
│  └─ Canvas
│     ├─ FixedRoot
│     ├─ WindowRoot
│     ├─ PopupRoot
│     ├─ ModalRoot
│     ├─ ToastRoot
│     └─ SystemRoot
│
├─ @EventSystem
│  ├─ EventSystem
│  └─ InputSystemUIInputModule
│
├─ @AudioRoot                         1단계에서는 자리만 확보
└─ @GlobalPoolRoot                    1단계에서는 자리만 확보


GameInstance
◆── AppServices
│   ◆── PrefabFactory
│   │   → PrefabCatalog
│   │
│   ◆── UnitySceneLoader
│   ◆── SceneFlowManager
│   │   → UnitySceneLoader
│   │   → SceneCatalog
│   │
│   ◆── InputManager
│   │   → LiriInputActions
│   │
│   ◆── UIManager
│       → UIRoot
│       → IPrefabFactory
│
└── AppFlowManager
    → SceneFlowManager
    → InputManager
    → UIManager
```

`AppServices`는 전역 서비스의 보관소다. `AppFlowManager`는 서비스가 아니라 앱의 화면 전환 순서를 실행하므로 `GameInstance`가 별도로 소유한다.

### 3.2 MainMenu 클래스 구조

```text
10_MainMenu [Scene]
└─ MainMenuEntryPoint : MonoBehaviour                 Liri.App
   ◆── MainMenuController : plain C#                  Liri.App
   │   → MainMenuView                                 Liri.UI
   │   → AppFlowManager                               Liri.App
   │
   └─ UIManager를 통해 PF_MainMenuView 생성

PF_MainMenuView [runtime instance]
└─ MainMenuView : UIBase
   ├─ StartButton
   └─ QuitButton
```

책임은 다음과 같다.

```text
MainMenuView
  = 버튼과 화면 표시
  = StartClicked 이벤트 발행

MainMenuController
  = View 이벤트 구독
  = AppFlowManager.EnterInGameAsync 호출

MainMenuEntryPoint
  = GameInstance에 접근하는 경계
  = View와 Controller 생성
  = OnDestroy에서 구독 및 UI 정리
```

`MainMenuView`는 `GameInstance`와 `SceneManager`를 알면 안 된다. Button의 `OnClick`에 씬 이름을 직접 연결하지도 않는다.

### 3.3 InGame와 LocalPlayer 클래스 구조

```text
InGameScene [Scene]
│
├─ InGameEntryPoint : MonoBehaviour                Liri.App
│  ◆── InGameContext : IDisposable                 Liri.InGame
│
├─ InGameSceneReferences : MonoBehaviour           Liri.InGame
│  → PlayerSpawnPoint
│  → PlayerRuntimeRoot
│
├─ Environment
├─ PlayerSpawnPoint
└─ PlayerRuntimeRoot


InGameContext
◆── LocalPlayerSpawner : plain C#                     Liri.Player
│   → IPrefabFactory
│   → PlayerMovementConfig
│
◆── LocalPlayerContext instance                       Liri.Player
    [PF_LocalPlayer에서 생성]
```

직접 정리 책임은 다음과 같다.

```text
InGameEntryPoint.OnDestroy
        ↓
InGameContext.Dispose
        ↓
LocalPlayerContext 종료 및 Player GameObject 제거
```

`SceneFlowManager`는 `InGameContext` 타입을 모르며 직접 Dispose하지 않는다. 씬 Unload로 `EntryPoint.OnDestroy`가 실행되도록 전환 순서만 관리한다.

### 3.4 PF_LocalPlayer 내부 구조

```text
PF_LocalPlayer [Root]
│
├─ CharacterController
├─ LocalPlayerContext
├─ PlayerInputReader
├─ OfflinePlayerController
├─ CharacterMotor
├─ PlayerAnimatorDriver
├─ FirstPersonCameraController
├─ LocalFirstPersonVisibility
│
├─ CameraRig
│  └─ PitchPivot
│     └─ MainCamera
│
├─ ModelRoot
│  └─ Model_UnityChan
│     ├─ Animator
│     ├─ UnityChan Skeleton / Renderer
│     ├─ AutoBlink                     선택 유지
│     └─ SpringManager 계열            dynamic 모델 사용 시 유지
│
└─ GroundCheck                        필요할 때만 사용
```

카메라는 애니메이션되는 UnityChan 머리 Bone의 자식으로 두지 않는다. 걷기 애니메이션의 머리 흔들림이 그대로 카메라에 전달되기 때문이다. `CameraRig`는 플레이어 루트 아래의 독립 Transform으로 두고 눈높이만 맞춘다.

```text
LocalPlayerContext
  → 같은 Prefab의 컴포넌트 참조를 검증하고 연결
  → 활성화/비활성화와 Dispose 경계 제공

OfflinePlayerController
  → PlayerInputReader.ReadFrame()
  → FirstPersonCameraController.ApplyLook()
  → CharacterMotor.Move()
  → PlayerAnimatorDriver.UpdateState()

CharacterMotor
  → CharacterController
  → PlayerMovementConfig
  X Input System
  X Animator
  X UI

PlayerAnimatorDriver
  → Animator
  X 실제 Transform 이동

FirstPersonCameraController
  → CameraRig / PitchPivot
  X CharacterController 이동
```

이 분리 덕분에 Photon을 붙일 때 다음 교체가 가능하다.

```text
현재
PlayerInputReader → OfflinePlayerController → CharacterMotor

이후 Fusion
Fusion Network Input → NetworkPlayerController → CharacterMotor
```

---

## 4. 추천 디렉토리 구조

새 LIRI 프로젝트에서 프로젝트 소유 파일은 `_Liri` 아래에 둔다. UnityChan 원본은 외부 에셋 영역에 보존한다.

```text
Assets/
│
├─ _Liri/
│  │
│  ├─ App/
│  │  ├─ Runtime/
│  │  │  ├─ Bootstrap/
│  │  │  │  ├─ GameInstance.cs
│  │  │  │  ├─ AppServices.cs
│  │  │  │  ├─ AppComposition.cs
│  │  │  │  └─ AppCompositionRoot.cs
│  │  │  │
│  │  │  ├─ Flow/
│  │  │  │  └─ AppFlowManager.cs
│  │  │  │
│  │  │  └─ EntryPoints/
│  │  │     ├─ MainMenuEntryPoint.cs
│  │  │     ├─ MainMenuController.cs
│  │  │     └─ InGameEntryPoint.cs
│  │  │
│  │  ├─ Config/
│  │  │  ├─ ProjectConfig.cs
│  │  │  └─ ProjectConfig.asset
│  │  │
│  │  ├─ Prefabs/
│  │  │  └─ PF_AppRoot.prefab
│  │  │
│  │  ├─ Scenes/
│  │  │  ├─ 00_Bootstrap.unity
│  │  │  ├─ 10_MainMenu.unity
│  │  │  ├─ InGameScene.unity
│  │  │  └─ 90_PlayerSandbox.unity
│  │  │
│  │  └─ Liri.App.asmdef
│  │
│  ├─ Core/
│  │  ├─ Runtime/
│  │  │  ├─ Assets/
│  │  │  │  └─ IPrefabFactory.cs
│  │  │  ├─ IDs/
│  │  │  │  ├─ PrefabId.cs
│  │  │  │  └─ SceneId.cs
│  │  │  └─ Lifecycle/
│  │  │     └─ IAsyncInitializable.cs
│  │  └─ Liri.Core.asmdef
│  │
│  ├─ Infrastructure/
│  │  ├─ AssetManagement/
│  │  │  ├─ AssetManager.cs
│  │  │  ├─ PrefabFactory.cs
│  │  │  ├─ Catalogs/
│  │  │  │  ├─ PrefabCatalogEntry.cs
│  │  │  │  ├─ PrefabCatalog.cs
│  │  │  │  └─ PrefabCatalog.asset
│  │  │  └─ Pooling/
│  │  │     ├─ PoolManager.cs
│  │  │     ├─ PoolScope.cs
│  │  │     ├─ ObjectPool.cs
│  │  │     └─ PoolableObject.cs
│  │  │
│  │  ├─ SceneLoading/
│  │  │  ├─ ISceneLoader.cs
│  │  │  ├─ UnitySceneLoader.cs
│  │  │  ├─ SceneFlowManager.cs
│  │  │  ├─ SceneCatalog.cs
│  │  │  └─ SceneCatalog.asset
│  │  │
│  │  ├─ Input/
│  │  │  ├─ InputManager.cs
│  │  │  ├─ InputMode.cs
│  │  │  └─ LiriInputActions.inputactions
│  │  │
│  │  └─ Liri.Infrastructure.asmdef
│  │
│  ├─ UI/
│  │  ├─ Runtime/
│  │  │  ├─ UIManager.cs
│  │  │  ├─ UIRoot.cs
│  │  │  └─ UIBase.cs
│  │  ├─ MainMenu/
│  │  │  └─ MainMenuView.cs
│  │  ├─ System/
│  │  │  └─ LoadingView.cs
│  │  ├─ Prefabs/
│  │  │  ├─ PF_MainMenuView.prefab
│  │  │  └─ PF_LoadingView.prefab
│  │  └─ Liri.UI.asmdef
│  │
│  ├─ Features/
│  │  ├─ Player/
│  │  │  ├─ Runtime/
│  │  │  │  ├─ LocalPlayerContext.cs
│  │  │  │  ├─ LocalPlayerSpawner.cs
│  │  │  │  ├─ PlayerInputFrame.cs
│  │  │  │  ├─ PlayerInputReader.cs
│  │  │  │  ├─ OfflinePlayerController.cs
│  │  │  │  ├─ CharacterMotor.cs
│  │  │  │  ├─ PlayerAnimatorDriver.cs
│  │  │  │  ├─ FirstPersonCameraController.cs
│  │  │  │  └─ LocalFirstPersonVisibility.cs
│  │  │  ├─ Config/
│  │  │  │  ├─ PlayerMovementConfig.cs
│  │  │  │  └─ PlayerMovementConfig.asset
│  │  │  ├─ Animations/
│  │  │  │  └─ AC_LocalPlayer.controller
│  │  │  ├─ Prefabs/
│  │  │  │  └─ PF_LocalPlayer.prefab
│  │  │  └─ Liri.Player.asmdef
│  │  │
│  │  └─ InGame/
│  │     ├─ World/
│  │     │  ├─ InGameContext.cs
│  │     │  └─ InGameSceneReferences.cs
│  │     ├─ Prefabs/
│  │     ├─ Data/
│  │     └─ Liri.InGame.asmdef
│  │
│  ├─ Shared/
│  │  ├─ Materials/
│  │  ├─ Shaders/
│  │  └─ Audio/
│  │
│  └─ Tests/
│     ├─ EditMode/
│     └─ PlayMode/
│
└─ ThirdParty/
   └─ UnityChan/
      ├─ Models/
      ├─ Animations/
      ├─ Prefabs/
      ├─ Scripts/
      └─ License/
```

Unity Package나 UnityChan처럼 내부 참조가 많은 외부 에셋은 임의로 파일만 골라 이동하지 않는다. 새 프로젝트에 정상 임포트한 뒤 원본 구조와 `.meta`를 유지하고, `_Liri/Features/Player/Prefabs/PF_LocalPlayer.prefab`에서 참조한다.

---

## 5. asmdef 의존 방향

```text
Liri.Core
    ▲
    ├──────── Liri.Infrastructure
    ├──────── Liri.UI
    └──────── Liri.Player
                  ▲
                  │
            Liri.InGame
                  ▲
                  │
               Liri.App
```

실제 참조는 다음과 같이 둔다.

| Assembly | 프로젝트 내부 참조 |
|---|---|
| `Liri.Core` | 없음 |
| `Liri.Infrastructure` | `Liri.Core` |
| `Liri.UI` | `Liri.Core` |
| `Liri.Player` | `Liri.Core` |
| `Liri.InGame` | `Liri.Core`, `Liri.Player` |
| `Liri.App` | `Liri.Core`, `Liri.Infrastructure`, `Liri.UI`, `Liri.Player`, `Liri.InGame` |

추가 Package 참조:

- `Liri.Infrastructure`: Unity Input System
- `Liri.Player`: Unity Input System
- `Liri.UI`: uGUI, TextMeshPro, Unity Input System이 필요할 수 있음

`PlayerInputReader`는 `InputActionReference`를 직렬화해서 사용한다. 따라서 `Liri.Player`가 `InputManager` 구체 타입을 참조할 필요가 없다. 앱 전역 `InputManager`는 같은 `LiriInputActions.inputactions`의 Action Map 활성 상태만 관리한다.

금지 방향:

```text
Liri.Player     ─X→ Liri.InGame
Liri.Player     ─X→ Liri.App
Liri.InGame  ─X→ Liri.App
Liri.UI         ─X→ Liri.App
Infrastructure ─X→ Liri.App
```

---

## 6. 클래스별 책임

### 6.1 App 및 Infrastructure

| 클래스 | 수명 | 책임 | 직접 알 수 있는 대상 |
|---|---|---|---|
| `GameInstance` | 앱 | Singleton, DDOL, Composition 시작/종료 | `AppCompositionRoot`, `AppServices`, `AppFlowManager` |
| `AppCompositionRoot` | 조립 시점 | 객체 생성과 생성자 의존성 연결 | 모든 1단계 전역 구현체 |
| `AppServices` | 앱 | 전역 서비스 참조 보관, 시작/종료 순서 | Prefab, Scene, Input, UI 서비스 |
| `AppFlowManager` | 앱 | MainMenu/InGame 전환 순서, 중복 전환 방지 | Scene, Input, UI |
| `PrefabFactory` | 앱 | `PrefabId` 조회와 Instantiate | `PrefabCatalog` |
| `SceneFlowManager` | 앱 | 전환 중복 방지, Scene loader 선택/호출 | `ISceneLoader`, `SceneCatalog` |
| `UnitySceneLoader` | 앱 | 일반 Unity 씬 Load/Unload | Unity `SceneManager` API |
| `InputManager` | 앱 | `UI`, `Gameplay`, `Blocked` 모드 전환 | `InputActionAsset`, Cursor |
| `UIManager` | 앱 | UIRoot 계층에 View 생성/조회/닫기 | `UIRoot`, `IPrefabFactory` |

`SceneFlowManager`에 UI와 Player 로직을 넣지 않는다. Loading UI와 입력 잠금의 순서는 `AppFlowManager`가 조합한다.

### 6.2 Scene EntryPoint

| 클래스 | 수명 | 책임 | 종료 처리 |
|---|---|---|---|
| `MainMenuEntryPoint` | MainMenu 씬 | 전역 서비스를 꺼내 View/Controller 생성 | Controller Dispose, View Close |
| `MainMenuController` | MainMenu 씬 | Start 이벤트와 AppFlow 연결 | 이벤트 구독 해제 |
| `InGameEntryPoint` | InGame 씬 | `InGameContext` 생성/시작 | Context Dispose |
| `InGameSceneReferences` | InGame 씬 | SpawnPoint 등 씬 참조 직렬화 | 별도 처리 없음 |
| `InGameContext` | InGame 씬 | 월드 객체 생성/정리 | Player 제거 및 월드 scope 종료 |

### 6.3 Player

| 클래스 | 책임 | 가지면 안 되는 책임 |
|---|---|---|
| `LocalPlayerSpawner` | `PrefabId.LOCAL_PLAYER` 생성, Spawn pose 적용 | 입력 처리, 씬 로드 |
| `LocalPlayerContext` | Prefab 내부 참조 연결과 생명주기 | 전역 서비스 탐색 |
| `PlayerInputReader` | Move/Look/Jump 값을 `PlayerInputFrame`으로 제공 | 이동 물리, UI 열기 |
| `OfflinePlayerController` | 입력을 Motor/Camera/Animator로 전달 | 실제 충돌 계산 |
| `CharacterMotor` | CharacterController 이동·중력·점프 | 키보드/마우스 읽기 |
| `PlayerAnimatorDriver` | Speed/Direction/Jump 등의 Animator 값 갱신 | Transform 이동 |
| `FirstPersonCameraController` | Yaw/Pitch, Pitch 제한, 감도 적용 | 플레이어 생성 |
| `LocalFirstPersonVisibility` | 로컬 카메라에서 머리 Renderer 숨김 | 전체 모델 삭제/전역 레이어 변경 |

---

## 7. 씬 Hierarchy

### 7.1 00_Bootstrap

```text
00_Bootstrap
└─ @AppRoot                         GameInstance, DontDestroyOnLoad
   ├─ @UIRoot                       UIRoot
   │  └─ Canvas                     Screen Space - Overlay
   │     ├─ FixedRoot
   │     ├─ WindowRoot
   │     ├─ PopupRoot
   │     ├─ ModalRoot
   │     ├─ ToastRoot
   │     └─ SystemRoot
   ├─ @EventSystem
   │  ├─ EventSystem
   │  └─ InputSystemUIInputModule
   ├─ @AudioRoot
   └─ @GlobalPoolRoot
```

`DontDestroyOnLoad`는 `@AppRoot`에만 적용한다. `@UIRoot`, EventSystem, AudioRoot, PoolRoot는 자식이므로 함께 유지된다.

`UIRoot.Awake`, `AudioRoot.Awake` 등의 자식 Root는 자기 SerializeField/Component만 캐시한다. 서로 다른 GameObject의 `Awake` 순서에 기대어 `GameInstance.Instance.Services`를 조회하지 않는다.

### 7.2 10_MainMenu

```text
10_MainMenu
├─ @Scene
│  └─ MainMenuEntryPoint
├─ Environment
├─ MainCamera                         메뉴 전용 카메라
└─ Lighting
```

전역 Canvas와 EventSystem은 Bootstrap에서 유지되므로 MainMenu 씬에 다시 만들지 않는다. `PF_MainMenuView`는 `MainMenuEntryPoint`가 `UIManager`를 통해 전역 Canvas의 `WindowRoot`에 생성한다.

### 7.3 InGameScene

```text
InGameScene
├─ @Scene
│  ├─ InGameEntryPoint
│  └─ InGameSceneReferences
├─ Environment
├─ PlayerSpawnPoint
├─ PlayerRuntimeRoot
└─ Lighting
```

InGame에는 고정 MainCamera를 두지 않는다. `PF_LocalPlayer` 안의 카메라가 로컬 게임 카메라가 된다.

### 7.4 90_PlayerSandbox

```text
90_PlayerSandbox
├─ @Scene
│  ├─ InGameEntryPoint 또는 PlayerSandboxEntryPoint
│  └─ InGameSceneReferences
├─ Ground
├─ Obstacles
├─ PlayerSpawnPoint
└─ PlayerRuntimeRoot
```

Sandbox도 전역 AppRoot를 복제하지 않는다. 기본 실행은 항상 `00_Bootstrap`이며, 빠른 테스트가 필요하면 Editor 전용 Boot Redirect 도구를 나중에 추가한다.

---

## 8. UI에서 InGame까지의 호출 흐름

```text
MainMenuView.StartButton.onClick
        ↓ View 이벤트
MainMenuController.OnStartClicked
        ↓
AppFlowManager.EnterInGameAsync
        ↓
전환 중 플래그 확인
        ↓
InputManager.SetMode(Blocked)
        ↓
UIManager.ShowLoading()
        ↓
SceneFlowManager.LoadAsync(SceneId.InGame)
        ↓
UnitySceneLoader.LoadAsync("InGameScene")
        ↓
MainMenuEntryPoint.OnDestroy
        ├─ Controller.Dispose
        └─ MainMenuView Close
        ↓
InGameEntryPoint.Start
        ↓
InGameContext 생성 및 Start
        ↓
LocalPlayerSpawner.Spawn(PlayerSpawnPoint)
        ↓
PF_LocalPlayer 생성/Initialize
        ↓
InputManager.SetMode(Gameplay)
        ↓
UIManager.HideLoading()
```

예외가 발생한 경우에도 `finally`에서 Loading UI와 전환 중 상태를 복구한다. 실패했는데 Gameplay 입력만 켜지는 상태가 생기지 않도록 입력 모드는 현재 성공한 화면에 맞춰 복원한다.

---

## 9. Input Actions

`LiriInputActions.inputactions`는 다음 두 Action Map으로 시작한다.

### Gameplay

| Action | Type | 기본 Binding | 사용 클래스 |
|---|---|---|---|
| `Move` | Value / Vector2 | WASD, Gamepad Left Stick | `PlayerInputReader` |
| `Look` | Value / Vector2 | Mouse Delta, Gamepad Right Stick | `PlayerInputReader` |
| `Jump` | Button | Space, Gamepad South | `PlayerInputReader` |
| `Interact` | Button | E, Gamepad West | 이후 상호작용 |
| `Pause` | Button | Escape, Gamepad Start | 이후 Pause UI |

### UI

| Action | Type | 용도 |
|---|---|---|
| `Navigate` | Pass Through / Vector2 | 키보드·패드 UI 이동 |
| `Submit` | Button | 선택 |
| `Cancel` | Button | 닫기 |
| `Point` | Pass Through / Vector2 | 마우스 포인터 |
| `Click` | Pass Through / Button | UI 클릭 |

입력 모드는 다음과 같이 고정한다.

```text
InputMode.UI
  Gameplay Map OFF
  UI Map ON
  Cursor unlocked + visible

InputMode.Gameplay
  Gameplay Map ON
  UI Map OFF
  Cursor locked + hidden

InputMode.Blocked
  Gameplay Map OFF
  UI Map OFF
  중복 전환 입력 차단
```

팝업이 추가되면 `Gameplay → UI` 전환을 InputManager 한 곳에서 수행한다.

---

## 10. UnityChan 참고 에셋 적용 기준

현재 `UnityChanRPG`에서 확인한 참고 대상은 다음과 같다.

| 현재 경로 | 사용 판단 | 적용 방법 |
|---|---|---|
| `Assets/00.Models/UnityChan/Prefabs/unitychan_dynamic.prefab` | 권장 | `PF_LocalPlayer/ModelRoot` 아래 시각 모델로 중첩 |
| `Assets/00.Models/UnityChan/Prefabs/unitychan.prefab` | 대안 | Spring 표현이 필요 없을 때 시각 모델로 사용 |
| `Assets/00.Models/UnityChan/Prefabs/for Locomotion/unitychan_dynamic_locomotion.prefab` | 참고만 | Rigidbody, CapsuleCollider, Legacy 제어가 포함되므로 새 Player Root로 사용하지 않음 |
| `Assets/00.Models/UnityChan/Animators/UnityChanLocomotions.controller` | 복제 후 수정 | `_Liri/.../AC_LocalPlayer.controller`로 복제해 프로젝트 파라미터에 맞춤 |
| `Assets/00.Models/UnityChan/Scripts/UnityChanControlScriptWithRgidBody.cs` | 참고만 | Legacy Input/Rigidbody 이동 코드는 재사용하지 않음 |
| `Assets/04.Scripts/PlayerScrips/` | 참고만 | 전투·장비·`Managers.*` 결합이 있으므로 새 이동 코드에서 참조하지 않음 |
| `Assets/04.Scripts/Camera/CameraController/CameraController.cs` | 사용하지 않음 | 새 `FirstPersonCameraController` 구현 |
| `Assets/00.Models/UnityChan/License/` | 반드시 보존 | 새 프로젝트에도 라이선스 및 표시 조건 유지 |

`unitychan_dynamic.prefab`에는 이동 Rigidbody/Collider가 없고 Spring 계열 표현을 포함하므로 시각 모델로 쓰기 좋다. 다만 원본 루트의 스크립트는 다음처럼 처리한다.

| UnityChan 스크립트 | 1단계 처리 | 이유 |
|---|---|---|
| `IdleChanger` | 비활성화/제거 | Legacy Input과 OnGUI 데모 UI를 사용함 |
| `FaceUpdate` | 비활성화/제거 | 마우스 입력과 OnGUI 데모 UI를 사용함 |
| `AutoBlink` | 선택 유지 | 이동/입력 구조와 독립적임 |
| `SpringManager` 계열 | 선택 유지 | 머리카락/의상 표현용이며 이동 책임이 아님 |

원본 Animator Controller에서 확인되는 주요 파라미터는 다음과 같다.

```text
Speed        float
Direction    float
Jump         bool
Rest         bool
JumpHeight   float
GravityControl float
```

1단계의 `PlayerAnimatorDriver`는 우선 `Speed`, `Direction`, `Jump`만 사용한다. 원본 Controller를 직접 수정하지 말고 프로젝트 소유 복제본을 사용한다.

### 1인칭 가시성

카메라를 눈높이에 두면 머리 메시 안쪽이 보일 수 있다.

추천 방식:

```text
LocalFirstPersonVisibility
└─ 숨길 Renderer 목록
   ├─ 얼굴/머리 Renderer
   └─ 앞머리/머리카락 Renderer
```

로컬 플레이어의 1인칭 카메라에서만 이 Renderer들을 숨긴다. 몸 전체를 끄면 아래를 볼 때 몸이 사라지고, 나중에 그림자나 다른 카메라에도 영향을 줄 수 있으므로 머리 관련 Renderer만 분리한다.

---

## 11. Prefab과 Catalog 등록

### PrefabId

```text
PrefabId.MAIN_MENU_VIEW
PrefabId.LOADING_VIEW
PrefabId.LOCAL_PLAYER
```

### PrefabCatalog.asset

```text
MAIN_MENU_VIEW → PF_MainMenuView.prefab
LOADING_VIEW  → PF_LoadingView.prefab
LOCAL_PLAYER  → PF_LocalPlayer.prefab
```

### SceneId / SceneCatalog.asset

```text
SceneId.MainMenu  → 10_MainMenu
SceneId.InGame → InGameScene
SceneId.Sandbox   → 90_PlayerSandbox
```

1단계에서는 ScriptableObject Catalog의 직접 Prefab 참조와 `Object.Instantiate`로 충분하다. Addressables를 먼저 도입하지 않는다. 이후 `PrefabFactory` 내부 구현만 Addressables 기반으로 교체하면 Feature 코드는 `IPrefabFactory` 때문에 그대로 유지된다.

Pool도 지금 플레이어 생성에는 사용하지 않는다. LocalPlayer는 World당 하나이며, 월드 종료 시 파괴하는 편이 수명이 더 명확하다.

---

## 12. 초기화 시점 규칙

```text
Awake
  = 자기 컴포넌트/SerializeField 검증과 캐싱

GameInstance.Awake
  = AppCompositionRoot.Build

Initialize / StartAsync
  = 서비스 간 연결과 명시적 초기화

EntryPoint.Start
  = 해당 Scene Context 생성

Update
  = 입력 읽기와 CharacterMotor 이동

OnDestroy / Dispose
  = 이벤트 구독과 Scene Context 정리
```

금지:

```text
UIRoot.Awake → GameInstance.Services 조회
Player.Awake → GameInstance.Services 조회
CharacterMotor.Update → Input System 직접 조회
MainMenuView.OnClick → SceneManager 직접 호출
```

`LocalPlayerContext.Awake`는 같은 Prefab 내부 컴포넌트 참조만 확인한다. 외부 의존성은 `Initialize`로 전달받는다.

---

## 13. 구현 순서

### 1. 프로젝트 뼈대

- `_Liri` 디렉토리와 6개 asmdef 생성
- `00_Bootstrap`, `10_MainMenu`, `InGameScene`, `90_PlayerSandbox` 생성
- Build Settings에 순서대로 등록

### 2. Bootstrap

- `PF_AppRoot`와 전역 Canvas/EventSystem 구성
- `GameInstance`, `AppCompositionRoot`, `AppServices` 구현
- 자식 Root의 Awake에서 Services를 조회하지 않는지 확인

### 3. Catalog와 흐름

- `PrefabId`, `SceneId`, Catalog 구현
- `PrefabFactory`, `UnitySceneLoader`, `SceneFlowManager` 구현
- `InputManager`의 `UI/Gameplay/Blocked` 모드 구현

### 4. MainMenu UI

- `UIRoot`, `UIBase`, 최소 `UIManager` 구현
- `PF_MainMenuView`와 Start Button 제작
- `MainMenuEntryPoint → MainMenuController → AppFlowManager` 연결
- 중복 클릭 방지 검증

### 5. LocalPlayer

- UnityChan visual을 중첩한 `PF_LocalPlayer` 제작
- `PlayerInputReader`, `CharacterMotor`, `OfflinePlayerController` 구현
- `PlayerAnimatorDriver`, `FirstPersonCameraController` 구현
- Legacy UnityChan demo 입력 스크립트 비활성화

### 6. InGame

- `InGameSceneReferences`, `InGameContext` 구현
- `LocalPlayerSpawner`로 SpawnPoint 생성 연결
- Scene 이탈 시 Player 및 Context 정리 확인

### 7. 검증

- MainMenu에서 10회 연속 진입 테스트
- 씬 왕복 시 AppRoot/EventSystem/Player 중복 여부 확인
- Unity Profiler/Hierarchy에서 파괴된 Scene 객체 참조가 AppServices에 남지 않는지 확인
- WASD, Look, Jump와 1인칭 머리 가림 확인

---

## 14. 1단계 이후 확장 위치

첫 수직 기능이 통과한 다음 최종 아키텍처의 다음 모듈을 순서대로 추가한다.

```text
Infrastructure/AssetManagement
├─ Loading/IAssetLoader
├─ Loading/AddressableAssetLoader
└─ AssetHandleCache

UI/Atlas
└─ UIAtlasManager

Infrastructure/Navigation
└─ NavMeshDataLoader

Infrastructure/Network/Fusion
└─ FusionSessionManager / FusionRoomSession

Infrastructure/Backend
└─ BackendApiClient

InGame/Drawing
└─ ArtworkEvaluationController
```

`CharacterMotor`와 UnityChan visual wrapper를 분리했기 때문에 Photon 단계에서도 이동 핵심을 다시 만들 필요가 없다. `OfflinePlayerController` 바깥에 Network 입력과 Authority 계층을 추가하면 된다.

---

## 15. 최종 요약도

```text
@AppRoot
└─ GameInstance
   ├─ AppServices
   │  ├─ PrefabFactory
   │  ├─ SceneFlowManager
   │  ├─ InputManager
   │  └─ UIManager
   └─ AppFlowManager


MainMenuEntryPoint
└─ MainMenuController
   ├─ MainMenuView
   └─ AppFlowManager
          ↓ scene load


InGameEntryPoint
└─ InGameContext
   └─ LocalPlayerSpawner
      └─ PF_LocalPlayer
         ├─ PlayerInputReader
         ├─ OfflinePlayerController
         ├─ CharacterMotor
         ├─ PlayerAnimatorDriver
         ├─ FirstPersonCameraController
         └─ Model_UnityChan
```

이 구조에서 App만 전역 객체와 화면 흐름을 알고, InGame는 Player 모듈을 사용하며, Player는 어느 월드에서 실행되는지 모른다. 이것이 1단계 구현에서도 유지해야 할 가장 중요한 경계다.
