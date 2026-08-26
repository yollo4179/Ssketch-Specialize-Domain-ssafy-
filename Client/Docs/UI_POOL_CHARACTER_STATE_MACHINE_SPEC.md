# UI · PoolManager · 캐릭터 상태 머신 구조 및 적용 명세

> 문서 목적: UI, 오브젝트 풀, 캐릭터 상태 머신을 어떤 의도로 분리했는지 설명하고, 새 기능을 어느 클래스에 구현해야 하는지 결정하는 기준을 제공한다.  
> 적용 범위: `Assets/Game`  
> 작성 기준일: 2026-08-26  
> 표기 규칙: 프로젝트의 enum 타입 이름은 `e` 접두사를 사용한다.

---

## 1. 문서 상태 표기

| 표기 | 의미 |
|---|---|
| **현재 구현** | 지금 프로젝트에서 실제로 사용할 수 있는 기능 |
| **골격만 구현** | 클래스 또는 설정값은 있지만 실제 처리 로직이 아직 없는 기능 |
| **권장 추가** | 기능이 필요해질 때 이 문서의 책임 기준에 맞춰 추가할 기능 |

이 문서의 코드 예시는 현재 공개 API를 기준으로 작성한다. 예시에 등장하는 새 UI ID나 새 상태는 해당 기능을 추가할 때 함께 정의해야 한다.

---

## 1.1 세 시스템 빠른 적용 순서

### UI를 연동할 때

UI Prefab 제작
→ UIBase 파생 클래스 부착
→ ePrefabId와 PrefabCatalog에 등록
→ EntryPoint 또는 UI Installer에서 Prefab 생성
→ UIManager.RegisterAll()
→ UI 이벤트 구독
→ UIManager.Open<T>() / Close<T>()
→ Scene 종료 시 이벤트 해제 및 Unregister

UI 클래스는 클릭을 **요청 이벤트**로 내보내고, EntryPoint 또는 Presenter가 실제 게임 기능을 호출하는 구조를 추천한다.

UI_InventoryWindow.CloseRequested
    ↓
InventoryPresenter 또는 Scene EntryPoint
    ↓
UIManager.Close<UI_InventoryWindow>()

### PoolManager를 사용할 때

완성형 게임 Prefab 제작
→ ePrefabId와 PrefabCatalog에 등록
→ PoolRegistrationInfo로 Scene 사용량 설정
→ PoolManager.CreateScope(eSceneId)
→ PoolScope.Register()
→ Spawner가 Rent / Return
→ Scene 종료 시 PoolScope.Dispose()

게임 코드가 `ObjectPool`을 직접 만지지 않고, Scene 또는 World가 소유한 `PoolScope`만 사용하게 하는 구조를 추천한다.

### 상태 패턴을 적용할 때

상태가 사용할 Context 정의
→ ICharacterState<TContext> 구현 상태 작성
→ Controller에서 상태 인스턴스 생성
→ 허용할 전환 참조 연결
→ CharacterStateMachine.Start(초기 상태)
→ 매 프레임 입력 Snapshot 갱신
→ CharacterStateMachine.Tick(deltaTime)

처음에는 현재 구조처럼 단일 상태 머신을 사용하고, 이동·공격·피격 상태가 서로 겹치기 시작할 때만 계층 또는 레이어 상태 머신으로 확장하는 것을 추천한다.

---

## 2. 전체 설계 원칙

### 2.1 핵심 의도

세 시스템은 모두 **설정**, **실행 정책**, **개별 기능**을 분리한다.

설정 데이터
    ↓
시스템 관리자 또는 실행 진입점
    ↓
실제 기능 객체

| 영역 | 설정 데이터 | 시스템 관리자 | 개별 기능 객체 |
|---|---|---|---|
| UI | UI Prefab, 자식 바인딩 enum | `UIManager`, `UIRoot` | `UIBase` 파생 화면 |
| Pool | `PrefabCatalog`, `PoolRegistrationInfo` | `PoolManager`, `PoolScope` | `ObjectPool`, `PoolableObject` |
| 캐릭터 | Input/Movement/Animation Config | `OfflinePlayerController`, `CharacterStateMachine<TContext>` | Grounded/Airborne/Attack 상태 |

### 2.2 책임 배치 판단 기준

새 코드를 넣기 전에 다음 순서로 판단한다.

1. 특정 화면, 특정 프리팹, 특정 상태만 아는 기능이면 해당 기능 클래스에 넣는다.
2. 같은 종류의 모든 객체가 지켜야 하는 생명주기면 기반 클래스 또는 공통 인터페이스에 넣는다.
3. 여러 객체의 순서, 소유권, 생성과 제거를 결정하는 기능이면 Manager 또는 Scope에 넣는다.
4. 숫자, 이름, 에셋 참조처럼 디자이너가 바꾸는 값이면 DTO 또는 ScriptableObject에 넣는다.
5. 씬 진입 시 의존성을 연결하는 코드는 EntryPoint에 넣는다.
6. Scene 검색, 문자열 경로, 물리 키 판정은 개별 상태나 화면에 넣지 않는다.

---

## 3. 디렉터리 구조

### 3.1 현재 핵심 디렉터리

Assets/Game/
├─ App/
│  └─ Runtime/
│     ├─ Bootstrap/
│     │  ├─ GameInstance.cs
│     │  ├─ AppCompositionRoot.cs
│     │  └─ AppServices.cs
│     └─ EntryPoints/
│        └─ InGameEntryPoint.cs
│
├─ Core/
│  └─ StateMachines/
│     ├─ ICharacterState.cs
│     └─ CharacterStateMachine.cs
│
├─ Infrastructure/
│  ├─ AssetManagement/
│  │  ├─ AssetManager.cs
│  │  ├─ PrefabFactory.cs
│  │  ├─ Catalogs/
│  │  │  ├─ PrefabCatalog.cs
│  │  │  ├─ PrefabCatalogEntry.cs
│  │  │  └─ PrefabCatalog.asset
│  │  └─ Pooling/
│  │     ├─ PoolManager.cs
│  │     ├─ PoolScope.cs
│  │     ├─ ObjectPool.cs
│  │     ├─ PoolableObject.cs
│  │     ├─ PoolRegistrationInfo.cs
│  │     └─ PoolInfo.cs
│  └─ Input/
│     ├─ InputManager.cs
│     └─ eKeyState.cs
│
├─ UI/
│  ├─ Runtime/
│  │  ├─ Core/
│  │  │  ├─ Base/
│  │  │  │  ├─ UIBase.cs
│  │  │  │  └─ eUILayer.cs
│  │  │  ├─ Layers/
│  │  │  │  ├─ UIFixed.cs
│  │  │  │  ├─ UIWindow.cs
│  │  │  │  ├─ UIPopup.cs
│  │  │  │  ├─ UIModal.cs
│  │  │  │  ├─ UIToast.cs
│  │  │  │  └─ UISystem.cs
│  │  │  └─ Management/
│  │  │     ├─ UIManager.cs
│  │  │     └─ UIRoot.cs
│  │  ├─ Navigation/
│  │  │  ├─ WindowOrderManager.cs
│  │  │  ├─ PopupStackManager.cs
│  │  │  └─ ModalStackManager.cs
│  │  └─ Registry/
│  │     ├─ UIRegistry.cs
│  │     └─ WorldUIScope.cs
│  ├─ Derived/
│  │  ├─ UI_StartBG.cs
│  │  └─ UI_Loading.cs
│  ├─ Views/
│  ├─ Prefabs/
│  └─ Atlases/
│
└─ Features/
   └─ Player/
      ├─ Config/
      │  ├─ PlayerInputConfig.cs
      │  ├─ PlayerInputConfig.asset
      │  ├─ PlayerMovementConfig.cs
      │  ├─ PlayerMovementConfig.asset
      │  ├─ PlayerAnimationConfig.cs
      │  └─ PlayerAnimationConfig.asset
      ├─ Input/
      │  └─ PlayerControls.inputactions
      ├─ Prefabs/
      │  ├─ UnityChanPlayer.prefab
      │  └─ UnityChanVisual.prefab
      ├─ Animation/
      │  └─ ImportedUnityChanRPG/
      │     └─ Animations/
      │        ├─ PlayerAnimationController.controller
      │        └─ *.anim
      └─ Runtime/
         ├─ OfflinePlayerController.cs
         ├─ PlayerInputReader.cs
         ├─ PlayerInputFrame.cs
         ├─ CharacterMotor.cs
         ├─ CharacterRig.cs
         ├─ PlayerAnimatorDriver.cs
         ├─ ePlayerInputAction.cs
         └─ States/
            ├─ PlayerStateContext.cs
            ├─ PlayerGroundedState.cs
            ├─ PlayerAirborneState.cs
            └─ PlayerBasicAttackState.cs

### 3.2 앞으로 기능을 추가할 때의 권장 구조

UI는 `Derived`와 `Views`에 화면이 분산되지 않게 **기능 단위 폴더**로 통일한다.

Assets/Game/UI/
├─ Runtime/                  공통 UI 프레임워크만 배치
├─ Shared/                   둘 이상의 UI 기능에서 재사용하는 에셋
├─ Inventory/
│  ├─ UI_InventoryWindow.cs
│  ├─ Prefabs/
│  ├─ Textures/
│  └─ Animations/
├─ Shop/
│  ├─ UI_ShopWindow.cs
│  └─ Prefabs/
└─ HUD/
   ├─ UI_PlayerHUD.cs
   └─ Prefabs/

다음 규칙을 적용한다.

- 공통 기반 코드는 `UI/Runtime`에서 정의하세요.
- 특정 화면 코드와 전용 에셋은 `UI/<FeatureName>`에서 함께 관리하세요.
- 두 기능 이상에서 실제로 재사용할 때만 `UI/Shared`로 이동하세요.
- 범용 상태 머신 계약은 `Core/StateMachines`에서 정의하세요.
- 플레이어 상태는 `Features/Player/Runtime/States`에서 정의하세요.
- 몬스터 상태는 `Features/Enemy/<EnemyType>/Runtime/States`에서 별도로 정의하세요.
- Pool 구현은 `Infrastructure/AssetManagement/Pooling`에 두고, 게임 규칙은 넣지 마세요.

---

# 4. UI 시스템 명세

## 4.1 만들어진 의도

UI 시스템은 화면마다 Canvas, 정렬 방식, 열기/닫기 코드를 다시 만들지 않게 하기 위해 구성되었다.

핵심 의도는 다음과 같다.

- 화면은 자신의 표시 내용과 사용자 이벤트만 책임진다.
- `UIManager`는 화면 등록, 열기, 닫기, 정렬을 책임진다.
- `UIRoot`는 레이어별 실제 부모 Transform을 제공한다.
- 버튼이 씬 전환이나 게임 종료를 직접 실행하지 않고 요청 이벤트를 발생시킨다.
- 화면 자식은 enum 이름으로 찾아 캐싱하여 Inspector 연결 누락과 문자열 분산을 줄인다.

## 4.2 런타임 구조

GameInstance
└─ AppServices
   └─ UIManager
      └─ UIRoot
         └─ Canvas
            ├─ FixedRoot
            ├─ WindowRoot
            ├─ PopupRoot
            ├─ ModalRoot
            ├─ ToastRoot
            └─ SystemRoot

아래에 있는 레이어부터 먼저 그려지고 `SystemRoot`가 최상단에 위치한다.

## 4.3 레이어 기능 명세

| 레이어 클래스 | 용도 | 현재 동작 |
|---|---|---|
| `UIFixed` | HUD, 조준점, 체력바 | 등록, Open, Close |
| `UIWindow` | 인벤토리, 설정, 상점 | 클릭한 창을 같은 레이어의 맨 앞으로 이동 |
| `UIPopup` | 보상, 퀘스트 완료 알림 | Stack 정렬, 닫기 정책값 보관 |
| `UIModal` | 삭제·구매 확인처럼 응답이 필요한 창 | Stack 정렬만 구현됨 |
| `UIToast` | 경험치·재화 획득 같은 짧은 알림 | 단일 Open, Close만 구현됨 |
| `UISystem` | 로딩, 페이드, 연결 끊김 안내 | 항상 최상위 Root에서 표시 |

> `UIPopup`의 자동 닫기 타이머, `UIModal`의 실제 하위 입력 차단, `UIToast`의 Queue와 메시지 병합은 현재 구현되지 않았다.

## 4.4 클래스별 책임과 구현 위치

### `UIRoot`

**존재 이유**

모든 UI가 같은 Canvas와 정해진 레이어 순서를 사용하게 한다.

**이 클래스에서 정의하세요**

- 레이어별 `RectTransform` 참조를 정의하세요.
- Canvas 전체에 공통인 해상도 정책을 정의하세요.
- 테스트 씬 직접 실행용 런타임 UI 계층 생성 로직을 정의하세요.
- 필수 Root 연결 검증을 정의하세요.

**이 클래스에 넣지 마세요**

- 인벤토리 버튼 처리
- 특정 팝업의 텍스트
- 화면별 데이터 요청
- Pool 또는 캐릭터 상태 제어

현재 `CreateRuntime(Transform parent)`는 시작 씬을 거치지 않고 게임 씬을 직접 실행할 때 임시 `@UIRoot`와 Canvas를 만든다. 실제 게임에서는 StartScene에 구성한 `UIRoot`를 사용한다.

### `UIManager`

**존재 이유**

UI의 소유권과 표시 순서를 한 곳에서 통제한다. 외부 코드가 개별 UI를 직접 활성화하거나 부모를 바꾸지 않게 한다.

**이 클래스에서 정의하세요**

- UI 타입별 등록과 중복 검증을 정의하세요.
- `Open<T>()`, `Close<T>()`, `Get<T>()` 진입점을 정의하세요.
- UI 레이어에 맞는 부모 배치를 정의하세요.
- Window, Popup, Modal의 열림 순서와 Z-Order를 정의하세요.
- 전체 UI 정리와 등록 해제를 정의하세요.

**이 클래스에 넣지 마세요**

- 특정 화면의 버튼 클릭 결과
- 특정 화면의 텍스트 포맷
- 특정 게임 기능의 데이터 로딩
- UI Prefab 내부 자식 검색 규칙의 개별 예외

현재 같은 구체 타입의 UI는 하나만 등록할 수 있다. 여러 개가 동시에 필요한 알림은 동일 화면을 여러 개 등록하는 방식 대신 Toast Queue 또는 데이터 Queue를 추가하는 편이 적합하다.

### `UIBase`

**존재 이유**

모든 UI 화면에 동일한 초기화 및 열기/닫기 생명주기를 제공한다.

**이 클래스에서 정의하세요**

- 최초 1회 `Initialize()` 규칙을 정의하세요.
- `OnInitialize`, `OnOpened`, `OnClosed` 생명주기를 정의하세요.
- enum 이름과 자식 이름을 연결하는 공통 `Bind<T>()`를 정의하세요.
- Manager만 활성 상태를 변경할 수 있는 내부 API를 정의하세요.

**이 클래스에 넣지 마세요**

- 특정 화면 전용 enum
- 특정 버튼의 이벤트
- 레이어별 Stack 정책
- 씬 전환

### 구체 UI 클래스

예: `UI_InventoryWindow`, `UI_PlayerHUD`, `UI_RewardPopup`

**이 클래스에서 정의하세요**

- 자식 바인딩용 중첩 enum을 `eButtons`, `eTexts`, `eImages`처럼 정의하세요.
- `OnInitialize()`에서 Bind, 캐싱, 검증, 리스너 등록을 수행하세요.
- `OnOpened()`에서 최신 표시 데이터를 반영하세요.
- `OnClosed()`에서 화면 단위 임시 상태를 정리하세요.
- 사용자 조작은 C# 이벤트로 외부에 요청하세요.

**이 클래스에 넣지 마세요**

- `SceneManager.LoadScene()` 직접 호출
- 게임 저장 직접 처리
- 다른 UI의 `SetActive()` 직접 호출
- 다른 Window의 sibling 순서 직접 변경

### `WindowOrderManager`, `PopupStackManager`, `ModalStackManager`

현재 세 클래스는 **빈 골격**이며 실제 순서 처리는 `UIManager` 내부 List가 담당한다.

UIManager가 커지면 다음 책임만 옮기세요.

- `WindowOrderManager`에서 Window 포커스 및 정렬을 정의하세요.
- `PopupStackManager`에서 Popup push, pop, top 조회, 자동 닫기를 정의하세요.
- `ModalStackManager`에서 Modal push, pop, 최상위 Modal 입력 독점을 정의하세요.
- 화면 생성, 데이터 표시, 게임 규칙은 Navigation Manager에 넣지 마세요.

### `UIRegistry`, `WorldUIScope`

현재 두 클래스는 **빈 골격**이다.

UI 수가 많아질 때 다음 책임으로 확장하세요.

- `UIRegistry`에서 `ePrefabId` 또는 UI 타입과 Prefab의 등록 정보를 정의하세요.
- `WorldUIScope`에서 특정 Scene이 생성한 UI 목록과 일괄 해제를 정의하세요.
- 앱 전체 UI와 Scene 전용 UI의 수명을 구분하세요.

## 4.5 기능 요구사항

| ID | 기능 | 완료 조건 | 상태 |
|---|---|---|---|
| UI-FR-001 | 타입 기반 조회 | 등록된 구체 타입을 `Get<T>()`로 조회한다. | 현재 구현 |
| UI-FR-002 | 중복 등록 방지 | 같은 구체 타입을 두 번 등록하면 예외가 발생한다. | 현재 구현 |
| UI-FR-003 | 레이어 자동 배치 | 등록 시 `eUILayer`에 맞는 Root 자식이 된다. | 현재 구현 |
| UI-FR-004 | 생명주기 보장 | Initialize 1회, Open/Close 전환 때 콜백이 호출된다. | 현재 구현 |
| UI-FR-005 | Window 포커스 | 열린 Window를 클릭하면 같은 레이어의 최상단으로 이동한다. | 현재 구현 |
| UI-FR-006 | Popup 일괄 닫기 | `CloseAllPopups()`가 열린 Popup을 모두 닫는다. | 현재 구현 |
| UI-FR-007 | Popup 자동 닫기 | 설정 시간 후 Stack에서 제거하고 닫는다. | 권장 추가 |
| UI-FR-008 | Modal 입력 차단 | 최상위 Modal 이외의 UI 및 게임 입력을 차단한다. | 권장 추가 |
| UI-FR-009 | Toast Queue | 메시지를 순서대로 표시하고 같은 종류를 병합한다. | 권장 추가 |
| UI-FR-010 | Scene UI 일괄 정리 | Scene 종료 시 해당 Scene UI만 해제한다. | 권장 추가 |

## 4.6 코드 적용법: 새 Window 만들기

### 1단계: 화면 클래스를 정의하세요

using System;
using UnityEngine.UI;

public sealed class UI_InventoryWindow : UIWindow
{
    private enum eButtons
    {
        CloseButton
    }

    private enum eTexts
    {
        TitleText,
        ItemCountText
    }

    private Button _closeButton;
    private Text _titleText;
    private Text _itemCountText;

    public event Action CloseRequested;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        Bind<Button>(typeof(eButtons));
        Bind<Text>(typeof(eTexts));

        _closeButton = GetButton((int)eButtons.CloseButton);
        _titleText = GetText((int)eTexts.TitleText);
        _itemCountText = GetText((int)eTexts.ItemCountText);

        if (_closeButton == null || _titleText == null
            || _itemCountText == null)
        {
            throw new InvalidOperationException(
                "인벤토리 UI의 필수 자식 바인딩에 실패했습니다.");
        }

        _closeButton.onClick.AddListener(OnCloseClicked);
    }

    public void SetItemCount(int itemCount)
    {
        _itemCountText.text = itemCount.ToString();
    }

    private void OnCloseClicked()
    {
        CloseRequested?.Invoke();
    }

    private void OnDestroy()
    {
        if (_closeButton != null)
        {
            _closeButton.onClick.RemoveListener(OnCloseClicked);
        }
    }
}

### 2단계: Prefab 계층 이름을 enum과 맞추세요

UI_InventoryWindow
├─ TitleText
├─ ItemCountText
└─ CloseButton

enum 멤버 이름과 GameObject 이름은 대소문자까지 같아야 한다.

### 3단계: Prefab과 Catalog를 등록하세요

1. `UI/Inventory/Prefabs/UI_InventoryWindow.prefab`을 만드세요.
2. `ePrefabId`에 `INVENTORY_WINDOW` ID를 고정 숫자로 추가하세요.
3. `PrefabCatalog.asset`에 ID와 Prefab을 직접 연결하세요.

### 4단계: EntryPoint에서 생성하고 UIManager에 등록하세요

GameObject instance = services.Prefabs.Create(
    ePrefabId.INVENTORY_WINDOW);
UI_InventoryWindow view =
    instance.GetComponent<UI_InventoryWindow>();

services.UI.RegisterAll(new List<UIBase> { view });

view.CloseRequested += () =>
    services.UI.Close<UI_InventoryWindow>();

### 5단계: 외부 기능에서 열고 데이터를 전달하세요

UI_InventoryWindow view =
    services.UI.Open<UI_InventoryWindow>();
view.SetItemCount(inventory.ItemCount);

### UI 적용 금지 사항

- `view.gameObject.SetActive(true)`를 외부에서 호출하지 마세요.
- Window에서 `transform.SetAsLastSibling()`을 직접 호출하지 마세요.
- Button의 Inspector `On Click()`과 코드 리스너를 중복 등록하지 마세요.
- 화면 코드에서 Scene 객체를 `FindFirstObjectByType`으로 찾지 마세요.
- 화면에서 Scene 전환, 저장, 결제를 직접 실행하지 마세요.

---

# 5. PoolManager 시스템 명세

## 5.1 만들어진 의도

Pool 시스템은 몬스터, 투사체, 이펙트, 데미지 텍스트처럼 반복 생성·제거되는 GameObject를 재사용해 런타임의 `Instantiate`와 `Destroy` 집중을 줄이기 위해 만들어졌다.

Pool을 Scene별 Scope로 나눈 이유는 다음과 같다.

- 씬이 끝날 때 해당 씬에서 만든 모든 Pool과 대여 객체를 한 번에 정리한다.
- 서로 다른 씬이 같은 `ePrefabId`를 사용해도 인스턴스 소유권이 섞이지 않는다.
- 앱 전역 Manager가 모든 게임 객체의 세부 개수와 게임 규칙을 알지 않게 한다.

`PoolRegistrationInfo`는 계산 객체가 아니라 **Inspector 설정값을 전달하는 DTO**다. 실제 검증, 확장, 보관 수 계산은 `PoolScope`와 `ObjectPool`이 수행한다.

## 5.2 소유 구조

GameInstance
└─ AppServices
   └─ PoolManager
      └─ @GlobalPoolRoot
         ├─ PoolScope_InGame
         │  ├─ Pool_ENEMY
         │  ├─ Pool_PROJECTILE
         │  └─ Pool_DAMAGE_TEXT
         └─ PoolScope_OtherScene

PrefabCatalog
    ↓ ePrefabId로 원본 Prefab 조회
AssetManager
    ↓
PrefabFactory
    ↓ Instantiate 담당
ObjectPool
    ↓ 재사용 상태 담당
PoolableObject

## 5.3 클래스별 책임과 구현 위치

### `PoolManager`

**존재 이유**

앱 전체에서 Scene별 PoolScope의 생성과 중복을 통제한다.

**이 클래스에서 정의하세요**

- `eSceneId`별 Scope 생성과 중복 방지를 정의하세요.
- 활성 Scope 추적과 해제를 정의하세요.
- 모든 Scope가 매달릴 전역 Pool Root 수명을 정의하세요.
- 앱 종료 시 전체 Pool 정리를 정의하세요.

**이 클래스에 넣지 마세요**

- 개별 Prefab의 초기 개수
- 특정 몬스터의 리스폰 규칙
- Queue에서 인스턴스를 꺼내는 세부 로직
- 캐릭터 체력이나 공격 데이터

### `PoolScope`

**존재 이유**

한 Scene 또는 World가 사용하는 여러 ObjectPool을 묶고 그 수명을 Scene과 일치시킨다.

**이 클래스에서 정의하세요**

- 등록 정보 목록 검증을 정의하세요.
- `ePrefabId`별 ObjectPool 생성과 중복 방지를 정의하세요.
- 외부용 `Rent`, `Return`, `Resize`, 상태 조회 API를 정의하세요.
- Scope 종료 시 소유 Pool 전체 정리를 정의하세요.

**이 클래스에 넣지 마세요**

- MaxRetainedCount 산정에 필요한 개별 Queue 조작
- 몬스터 AI 초기화
- 특정 프리팹의 이펙트 재생
- 다른 Scene Scope의 객체 관리

`Register(IReadOnlyList<PoolRegistrationInfo>)`가 목록을 받는 이유는 Scene EntryPoint의 Inspector에서 여러 Pool 설정을 배열로 직렬화하고, 전체 항목을 먼저 검증한 뒤 한 번에 등록하기 위해서다. API가 `IReadOnlyList`이므로 배열뿐 아니라 `List<T>`도 전달할 수 있다.

### `ObjectPool`

**존재 이유**

하나의 `ePrefabId`에 대한 실제 인스턴스 재사용 규칙을 캡슐화한다.

**이 클래스에서 정의하세요**

- 사용 가능한 객체 Queue를 정의하세요.
- 전체 소유 객체 Set을 정의하세요.
- Queue 고갈 시 묶음 확장을 정의하세요.
- Rent/Return 시 Parent, Transform, 활성 상태 변경을 정의하세요.
- 최대 보관 수 초과 객체 제거를 정의하세요.
- Dispose 시 대여 중인 객체를 포함한 전체 제거를 정의하세요.

**이 클래스에 넣지 마세요**

- Scene 전환
- Prefab ID 목록
- 게임별 Spawn 위치 선택
- 몬스터 사망 판정

컬렉션의 의미는 다음과 같다.

| 필드 | 보관 대상 |
|---|---|
| `_available` | 현재 반납되어 즉시 Rent 가능한 비활성 객체 |
| `_instances` | 대여 중인 객체와 반납된 객체를 모두 포함한 Pool 소유 전체 객체 |

따라서 정상 상태에서는 다음 식이 성립한다.

RentedCount = _instances.Count - _available.Count

Rent하면 `_available`에서만 빠지고 `_instances`에는 계속 남는다. Return하면 `_available`에 다시 들어간다. 보관 한도 초과로 Destroy할 때만 `_instances`에서도 제거된다.

### `PoolableObject`

**존재 이유**

복제 인스턴스가 어느 ObjectPool의 소유인지와 현재 대여 중인지 증명하고, 재사용 생명주기 콜백을 제공한다.

**이 클래스에서 정의하세요**

- Owner, `ePrefabId`, `IsRented` 런타임 상태를 정의하세요.
- 대여 시 초기화하는 `OnRent()` 확장 지점을 정의하세요.
- 반납 시 정리하는 `OnReturn()` 확장 지점을 정의하세요.

**파생 클래스에서 정의하세요**

- Rigidbody 속도 초기화
- ParticleSystem 재시작 또는 정지
- 이전 대상 참조 해제
- 구독한 이벤트 해제
- 체력, 타이머, 임시 표시 상태 초기화

**이 클래스에 넣지 마세요**

- 자신을 생성한 Scope 검색
- Pool 크기 계산
- 다른 Pool 객체 반환

### `PoolRegistrationInfo`

**존재 이유**

Inspector 또는 코드에서 입력한 Pool 설정을 `PoolScope.Register()`로 전달한다.

**이 클래스에서 정의하세요**

- `ePrefabId`
- `InitialCount`
- `ExpandCount`
- `MaxRetainedCount`
- 직렬화와 읽기 전용 프로퍼티

**이 클래스에 넣지 마세요**

- Queue
- 현재 대여 수 계산
- Instantiate/Destroy
- Rent/Return
- Scene 수명 관리

### `PoolInfo`

**존재 이유**

디버그 UI나 로그가 Pool 내부 컬렉션을 직접 수정하지 않고 현재 통계를 읽게 한다.

이 구조체에서 전체 수, 대여 수, 사용 가능 수, 최대 보관 수 스냅샷만 정의하세요.

## 5.4 개수 설정 의미

| 설정 | 의미 |
|---|---|
| `InitialCount` | Scope 등록 즉시 미리 생성할 수 |
| `ExpandCount` | 사용 가능 Queue가 비었을 때 한 번에 추가 생성할 수 |
| `MaxRetainedCount` | Return된 비활성 객체를 Queue에 보관할 최대 수 |

### `MaxRetainedCount`는 Capacity가 아니다

`MaxRetainedCount`는 **전체 생성 가능 수의 상한이 아니라, 반납 후 보관할 유휴 객체 수의 상한**이다.

예를 들어 다음과 같다.

MaxRetainedCount = 20
현재 대여 중 = 50
현재 반납되어 보관 중 = 20
TotalCount = 70 가능

21번째 유휴 객체가 Return되면 그 객체는 Queue에 보관하지 않고 Destroy한다. 메모리를 무제한으로 붙잡지 않으면서 평상시 재사용량은 유지하기 위한 제한이다.

`MaxRetainedCount = 0`이면 자동 모드다. 초기 크기, 확장 크기, `Resize()` 결과, 런타임 확장 결과에 맞춰 ObjectPool이 보관 수를 늘린다. 메모리 상한이 필요한 모바일이나 대규모 이펙트에는 명시값을 사용하세요.

## 5.5 기능 요구사항

| ID | 기능 | 완료 조건 | 상태 |
|---|---|---|---|
| POOL-FR-001 | Scope 생성 | 같은 `eSceneId` Scope 중복 생성을 거부한다. | 현재 구현 |
| POOL-FR-002 | 일괄 등록 | 목록 전체 검증 후 Prefab별 Pool을 생성한다. | 현재 구현 |
| POOL-FR-003 | 자동 확장 | 사용 가능 객체가 없으면 `ExpandCount`만큼 생성한다. | 현재 구현 |
| POOL-FR-004 | 재사용 | Return된 객체를 다음 Rent에서 다시 사용한다. | 현재 구현 |
| POOL-FR-005 | 잘못된 반환 거부 | 다른 Pool 소유, 중복 반환, null을 거부한다. | 현재 구현 |
| POOL-FR-006 | 유휴 보관 제한 | 한도 초과 반환 객체를 제거한다. | 현재 구현 |
| POOL-FR-007 | Scope 일괄 정리 | Dispose 시 대여·보관 객체와 Pool Root를 제거한다. | 현재 구현 |
| POOL-FR-008 | 상태 조회 | 내부 컬렉션 수정 없이 통계를 반환한다. | 현재 구현 |
| POOL-FR-009 | 외부 Destroy 감지 | 대여 객체가 외부 Destroy되면 진단 로그를 남긴다. | 권장 추가 |
| POOL-FR-010 | 자동 수요 통계 | Peak rented와 확장 횟수를 기록한다. | 권장 추가 |

## 5.6 코드 적용법: Prefab 등록

### 1단계: 반복 생성 대상만 Pool 후보로 선택하세요

적합한 대상:

- 몬스터
- 총알과 투사체
- 피격 이펙트
- 데미지 텍스트
- 짧게 생성되는 사운드 재생 객체

일반적으로 Pool 우선순위가 낮은 대상:

- World당 하나뿐이고 재생성되지 않는 로컬 플레이어
- Scene 수명과 완전히 같은 유일한 시스템 객체
- 거의 생성·제거되지 않는 정적 배경

현재 로컬 플레이어는 재생성에도 같은 수명 규칙을 적용할 수 있도록 `PoolScope.Rent(ePrefabId.LOCAL_PLAYER)`로 생성한다. `InitialCount`, `ExpandCount`, `MaxRetainedCount`는 모두 1로 등록되어 있다. Scene에서 한 번만 생성한다면 성능상 이득은 작지만, 같은 Scope 안에서 사망 후 재생성할 때 기존 인스턴스를 재사용할 수 있다.

### 2단계: `ePrefabId`와 `PrefabCatalog.asset`을 등록하세요

public enum ePrefabId
{
    NONE = 0,
    LOCAL_PLAYER = 100,
    ENEMY_SLIME = 300,
    DAMAGE_TEXT = 400
}

`PrefabCatalog.asset`에서 다음처럼 실제 Prefab을 직접 연결하세요.

ENEMY_SLIME → Assets/Game/Features/Enemy/Slime/Prefabs/Slime.prefab
DAMAGE_TEXT → Assets/Game/UI/DamageText/Prefabs/DamageText.prefab

Catalog에는 FBX 원본보다 게임에 필요한 컴포넌트가 조립된 Prefab을 연결하세요.

### 3단계: Poolable 파생 컴포넌트를 정의하세요

using UnityEngine;

public sealed class PooledProjectile : PoolableObject
{
    [SerializeField] private Rigidbody _rigidbody;

    protected override void OnRent()
    {
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
    }

    protected override void OnReturn()
    {
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
    }
}

`PoolableObject`가 Prefab에 없어도 런타임에 자동 추가되지만, 초기화가 필요한 객체는 파생 컴포넌트를 Prefab에 직접 붙이세요.

### 4단계: Scene EntryPoint에서 등록 정보를 정의하세요

[SerializeField] private PoolRegistrationInfo[] _poolRegistrations =
    Array.Empty<PoolRegistrationInfo>();

Inspector 예시:

Pool Registrations
├─ [0]
│  ├─ Prefab Id: ENEMY_SLIME
│  ├─ Initial Count: 20
│  ├─ Expand Count: 5
│  └─ Max Retained Count: 30
└─ [1]
   ├─ Prefab Id: DAMAGE_TEXT
   ├─ Initial Count: 30
   ├─ Expand Count: 10
   └─ Max Retained Count: 50

빈 배열을 전달하면 아무 Pool도 등록되지 않는다. `PrefabCatalog`에 Prefab이 있어도 자동 등록되지 않는다. Catalog 등록은 **원본을 찾을 수 있게 하는 것**이고 Pool 등록은 **해당 Scene에서 재사용할 대상과 개수를 정하는 것**이다.

### 5단계: Scope를 생성하고 일괄 등록하세요

private PoolScope _poolScope;

private void Start()
{
    AppServices services = GameInstance.Instance.Services;
    _poolScope = services.Pools.CreateScope(eSceneId.InGame);
    _poolScope.Register(_poolRegistrations);
}

### 6단계: Rent 후 WorldRoot 아래에 배치하세요

PoolableObject enemy = _poolScope.Rent(
    ePrefabId.ENEMY_SLIME,
    worldRoot);

enemy.transform.SetPositionAndRotation(
    spawnPosition,
    spawnRotation);

`Rent`의 `parent`는 Scene이 아니라 **대여된 GameObject의 부모 Transform**이다.

- 일반 몬스터는 `WorldRoot/Enemies` 아래에 배치하세요.
- 투사체는 `WorldRoot/Projectiles` 아래에 배치하세요.
- 손에 붙는 무기는 `CharacterRig.RightHand` 같은 뼈 Transform 아래에 배치하세요.
- 부모가 필요 없으면 `null`을 전달할 수 있지만 Hierarchy 정리를 위해 명시적 Root를 권장한다.

WorldRoot
├─ Players
├─ Enemies
├─ Projectiles
└─ Effects

이 Root들은 Scene Prefab 또는 Scene Bootstrap에서 한 번 생성하고 `InGameReferences` 같은 Scene 참조 객체에서 노출하세요. 테스트 전용 Root는 테스트 Bootstrap에서만 만들고 실제 게임 Prefab에는 포함하지 마세요.

### 7단계: 사용 완료 후 반드시 같은 Scope로 반환하세요

bool returned = _poolScope.Return(enemy);
if (!returned)
{
    Debug.LogError("Enemy 반환에 실패했습니다.");
}

### 8단계: Scene 종료 시 Scope를 정리하세요

private void OnDestroy()
{
    _poolScope?.Dispose();
    _poolScope = null;
}

### 외부 Destroy 규칙

현재 구조는 외부 코드의 `Destroy(poolable.gameObject)`를 언어 수준으로 막지 못한다. Unity의 Destroy는 공개 API이기 때문이다.

따라서 다음 규칙을 적용하세요.

- Pool에서 Rent한 객체는 직접 Destroy하지 말고 반드시 `PoolScope.Return()` 하세요.
- 객체는 Owner Pool을 외부에 노출하지 않으므로 자기 자신이 임의의 Pool을 찾지 않게 하세요.
- 수명 종료를 결정하는 Spawner 또는 World Controller가 Scope를 보유하고 Return하세요.
- 외부 Destroy 방지 검증이 필요하면 `PoolableObject.OnDestroy()` 진단과 PlayMode 테스트를 추가하세요.

외부 Destroy가 발생해도 `_available`은 Rent 중 null을 건너뛰고, `_instances`의 Unity null 항목은 Dispose 때 무시된다. 그러나 통계가 부정확해질 수 있으므로 정상 사용 방식으로 간주하지 않는다.

---

# 6. 캐릭터 상태 머신 명세

## 6.1 만들어진 의도

캐릭터 상태 머신은 이동, 점프, 공격 조건을 하나의 거대한 `Update()`와 다수의 bool 조합으로 관리하지 않기 위해 만들어졌다.

핵심 의도는 다음과 같다.

- 한 프레임에는 현재 상태 하나만 실행한다.
- 상태 진입과 이탈 시점을 `Enter/Tick/Exit`로 명확히 구분한다.
- 물리 키, Animator 문자열, Scene 검색을 상태에서 분리한다.
- 범용 상태 머신은 플레이어, NPC, 몬스터에서 재사용한다.
- 플레이어 전용 전환 조건은 플레이어 상태 클래스가 결정한다.

## 6.2 현재 상태 흐름

                   Jump Down
        ┌─────────────────────────┐
        │                         ▼
PlayerGroundedState ───────▶ PlayerAirborneState
        ▲                         │
        │        IsGrounded       │
        └─────────────────────────┘
        │
        │ BasicAttack Down
        ▼
PlayerBasicAttackState
        │
        ├─ 공격 종료 ─────────────▶ PlayerGroundedState
        └─ 발이 지면에서 이탈 ───▶ PlayerAirborneState

현재 입력 범위는 이동, 달리기, 점프, 좌클릭 기본 공격이다.

## 6.3 실행 흐름

PlayerControls.inputactions
    ↓
PlayerInputConfig
    ↓ Action 이름 연결
PlayerInputReader.ReadFrame()
    ↓
PlayerInputFrame
    ↓
OfflinePlayerController.Update()
    ↓ SetInput + Tick
CharacterStateMachine<PlayerStateContext>
    ↓
현재 Player State
    ├─ CharacterMotor
    └─ PlayerAnimatorDriver

`PlayerInputFrame`은 한 프레임의 입력 스냅샷이다. bool 하나가 아니라 `ePlayerInputAction` 플래그와 `eKeyState`를 사용해 Down, Pressing, Up을 구분한다.

현재 Player는 128개 물리 키 배열을 직접 소비하지 않는다. `PlayerInputReader`가 `InputActionAsset`을 읽고 `InputManager.GetActionState()`로 Action 상태를 변환한다. 따라서 물리 키가 바뀌어도 상태 코드는 `BasicAttack`, `Jump` 같은 명령만 본다.

## 6.4 클래스별 책임과 구현 위치

### `ICharacterState<TContext>`

**존재 이유**

캐릭터 종류와 무관한 상태 생명주기 계약을 정의한다.

**이 인터페이스에서 정의하세요**

- 상태 진입 시 한 번 호출할 `Enter(TContext)`
- 현재 상태인 동안 매 틱 호출할 `Tick(TContext, float)`
- 다른 상태로 바뀌기 직전 호출할 `Exit(TContext)`

플레이어 입력이나 Animator 타입은 이 인터페이스에 추가하지 마세요. 필요한 의존성은 `TContext`가 제공한다.

### `CharacterStateMachine<TContext>`

**존재 이유**

현재 상태 하나를 소유하고 `Exit → 교체 → Enter` 순서를 보장한다.

**이 클래스에서 정의하세요**

- 초기 상태 시작을 정의하세요.
- 현재 상태 저장을 정의하세요.
- 같은 상태로의 중복 전환 방지를 정의하세요.
- 전환 생명주기 호출 순서를 정의하세요.
- 현재 상태 Tick 위임을 정의하세요.

**이 클래스에 넣지 마세요**

- 점프 가능한지 판단
- 공격 콤보 규칙
- 플레이어와 몬스터별 전환표
- Animator 파라미터

전환 조건을 범용 머신에 넣으면 새 캐릭터마다 머신을 수정해야 하므로, 전환 판단은 각 구체 상태에서 수행한다.

### `PlayerStateContext`

**존재 이유**

모든 플레이어 상태가 공유하는 의존성과 현재 프레임 입력을 한 객체로 전달한다.

**이 클래스에서 정의하세요**

- `CharacterMotor`
- `PlayerAnimatorDriver`
- `PlayerAnimationConfig`
- 현재 `PlayerInputFrame`
- 여러 상태가 공통으로 읽고 쓰는 플레이어 런타임 값

**이 클래스에 넣지 마세요**

- 현재 상태 전환 코드
- `Update()`
- `FindFirstObjectByType`
- 물리 키 바인딩

새 상태 두 개 이상이 같은 Cooldown, Target, Combat 서비스에 접근해야 할 때 Context에 추가하세요. 한 상태에서만 쓰는 타이머는 그 상태 클래스의 필드로 두세요.

### `OfflinePlayerController`

**존재 이유**

플레이어 컴포넌트와 상태 인스턴스를 조립하고 Unity의 `Update()`를 상태 머신의 Tick으로 연결한다.

**이 클래스에서 정의하세요**

- Context와 상태 머신 생성을 정의하세요.
- 플레이어 상태 인스턴스 생성을 정의하세요.
- 상태 간 전환 참조 연결을 정의하세요.
- 최초 상태 선택을 정의하세요.
- 매 프레임 입력 스냅샷 전달과 Tick을 정의하세요.

**이 클래스에 넣지 마세요**

- 구체적인 이동 벡터 계산
- Animator 문자열
- 점프나 공격의 세부 전환 조건
- Prefab 생성

현재 이름의 `Offline`은 로컬에서 직접 입력을 읽어 조작하는 플레이어 실행기라는 의미다. 네트워크 플레이어가 추가되면 입력 원천 또는 명령 공급자를 분리하고 별도 Controller를 조립할 수 있다.

### `PlayerInputReader`

**존재 이유**

Unity Input System의 장치별 입력을 상태 머신이 소비할 명령 단위 프레임 데이터로 변환한다.

**이 클래스에서 정의하세요**

- `InputActionAsset` 인스턴스 복제를 정의하세요.
- ActionMap과 Action 이름 연결을 정의하세요.
- 이동 Vector2와 Down/Pressing/Up 변환을 정의하세요.
- 파괴 시 ActionMap Disable과 복제 Asset 제거를 정의하세요.

**이 클래스에 넣지 마세요**

- 지상에서만 공격 가능하다는 규칙
- 이동 속도
- Animator 파라미터

### `PlayerInputFrame`

**존재 이유**

모든 상태가 같은 프레임 입력 결과를 읽게 하는 불변 값 객체다.

**이 구조체에서 정의하세요**

- 이동 벡터
- Down 명령 플래그
- Pressing 명령 플래그
- Up 명령 플래그
- 명령별 `eKeyState` 조회

### `CharacterMotor`

**존재 이유**

상태가 CharacterController와 카메라 기준 이동 수식을 직접 다루지 않게 한다.

**이 클래스에서 정의하세요**

- 카메라 기준 수평 이동을 정의하세요.
- 걷기와 달리기 속도 적용을 정의하세요.
- 외형 회전을 정의하세요.
- 점프 초기 속도와 중력을 정의하세요.
- Grounded 판정을 노출하세요.

공격 가능 여부나 입력 판정은 넣지 마세요.

### `PlayerAnimatorDriver`

**존재 이유**

게임 상태를 Animator 파라미터로 번역하는 Adapter다. 상태가 Animator Controller의 문자열과 구조에 직접 결합되지 않게 한다.

**이 클래스에서 정의하세요**

- 설정값의 Animator Hash 변환을 정의하세요.
- 이동 파라미터 적용을 정의하세요.
- Jump, Grounded, BasicAttack Trigger를 정의하세요.
- 공격 Animation State 진입 여부와 진행률 조회를 정의하세요.

Animator 전환 조건이나 Clip 연결은 Animator Controller에서 정의하세요. 공격 종료 기준 숫자와 파라미터 이름은 `PlayerAnimationConfig.asset`에서 정의하세요.

### `CharacterRig`

**존재 이유**

Prefab의 외형, Animator, 주요 뼈를 Inspector에서 명시적으로 연결하고 계층 이름 문자열 검색을 제거한다.

**이 클래스에서 정의하세요**

- VisualRoot와 Animator 참조를 정의하세요.
- Head, LeftHand, RightHand 등 자주 쓰는 뼈 참조를 정의하세요.
- 추가 Humanoid 뼈를 `HumanBodyBones` enum으로 조회하는 API를 정의하세요.
- Prefab 참조 완성 여부 검증을 정의하세요.

### 구체 상태 클래스

**상태 클래스에서 정의하세요**

- 해당 상태에 진입할 때 한 번 초기화할 값을 `Enter`에서 정의하세요.
- 해당 상태 동안의 이동, 애니메이션 요청, 전환 조건을 `Tick`에서 정의하세요.
- 이벤트 해제와 임시 효과 정리를 `Exit`에서 정의하세요.
- 해당 상태만 쓰는 타이머와 플래그를 상태 인스턴스 필드로 정의하세요.

**상태 클래스에 넣지 마세요**

- `Keyboard.current` 또는 `Mouse.current` 직접 조회
- Animator 파라미터 문자열
- Scene 객체 검색
- Prefab 생성 경로
- UI 직접 열기

## 6.5 기능 요구사항

| ID | 기능 | 완료 조건 | 상태 |
|---|---|---|---|
| STATE-FR-001 | 단일 상태 실행 | 한 Tick에 현재 상태 하나만 실행한다. | 현재 구현 |
| STATE-FR-002 | 생명주기 순서 | 전환 시 이전 Exit 후 다음 Enter를 호출한다. | 현재 구현 |
| STATE-FR-003 | 입력 스냅샷 | 모든 상태가 같은 프레임 입력값을 사용한다. | 현재 구현 |
| STATE-FR-004 | 지상 이동 | 걷기, 달리기, 회전, 중력을 적용한다. | 현재 구현 |
| STATE-FR-005 | 공중 상태 | 점프와 낙하 후 접지 시 Grounded로 돌아온다. | 현재 구현 |
| STATE-FR-006 | 기본 공격 | Down 입력으로 1회 공격 후 Grounded로 돌아온다. | 현재 구현 |
| STATE-FR-007 | Animator 분리 | 상태는 문자열 대신 Driver API를 호출한다. | 현재 구현 |
| STATE-FR-008 | 상태별 취소 규칙 | 피격, 회피, 공격 간 취소 가능 구간을 정의한다. | 권장 추가 |
| STATE-FR-009 | 전환 디버그 기록 | 이전/다음 상태와 전환 원인을 기록한다. | 권장 추가 |
| STATE-FR-010 | 상태 테스트 | 가짜 Context로 전환 조건을 EditMode에서 검증한다. | 권장 추가 |

## 6.6 코드 적용법: 새 상태 추가

다음은 회피 상태를 추가할 때의 책임 배치 예시다.

### 1단계: 입력 명령을 정의하세요

[Flags]
public enum ePlayerInputAction
{
    None = 0,
    Run = 1 << 0,
    Jump = 1 << 1,
    BasicAttack = 1 << 2,
    Dodge = 1 << 3
}

### 2단계: InputActionAsset과 Config를 연결하세요

1. `PlayerControls.inputactions`의 Player ActionMap에 `Dodge` Action을 추가하세요.
2. 키보드, 게임패드 Binding을 Action Asset에서 정의하세요.
3. `PlayerInputConfig`에 Dodge Action 이름 필드를 추가하세요.
4. `PlayerInputReader`에서 Action을 찾아 `PlayerInputFrame`의 명령 플래그에 넣으세요.

물리 키 이름은 상태 클래스에 넣지 마세요.

### 3단계: 상태 클래스를 정의하세요

using System;

public sealed class PlayerDodgeState
    : ICharacterState<PlayerStateContext>
{
    private readonly CharacterStateMachine<PlayerStateContext> _machine;
    private ICharacterState<PlayerStateContext> _groundedState;
    private float _elapsedTime;

    public PlayerDodgeState(
        CharacterStateMachine<PlayerStateContext> machine)
    {
        _machine = machine
            ?? throw new ArgumentNullException(nameof(machine));
    }

    public void BindTransitions(
        ICharacterState<PlayerStateContext> groundedState)
    {
        _groundedState = groundedState
            ?? throw new ArgumentNullException(nameof(groundedState));
    }

    public void Enter(PlayerStateContext context)
    {
        _elapsedTime = 0f;
        // Animator Driver에 정의한 회피 Trigger를 호출하세요.
    }

    public void Tick(PlayerStateContext context, float deltaTime)
    {
        _elapsedTime += deltaTime;
        context.Motor.MoveVertical(deltaTime);

        // 실제 값은 PlayerMovementConfig 또는 전용 Combat Config에서 읽으세요.
        if (_elapsedTime >= 0.5f)
        {
            _machine.ChangeState(_groundedState);
        }
    }

    public void Exit(PlayerStateContext context)
    {
        // 무적 판정처럼 상태가 켠 임시 효과를 이곳에서 해제하세요.
    }
}

예시의 `0.5f`는 구조 설명용이다. 실제 코드에서는 `PlayerMovementConfig` 또는 `PlayerCombatConfig`의 직렬화 값으로 이동하세요.

### 4단계: Controller에서 상태를 조립하세요

var groundedState = new PlayerGroundedState(_stateMachine);
var airborneState = new PlayerAirborneState(_stateMachine);
var attackState = new PlayerBasicAttackState(_stateMachine);
var dodgeState = new PlayerDodgeState(_stateMachine);

groundedState.BindTransitions(
    airborneState,
    attackState,
    dodgeState);
dodgeState.BindTransitions(groundedState);

상태를 만든 뒤 전환 참조를 모두 연결하고 마지막에 `Start(initialState)`를 호출하세요.

## 6.7 현재 Player Prefab 적용 구조

UnityChanPlayer.prefab
├─ CharacterController
├─ CharacterRig
├─ PlayerInputReader
├─ CharacterMotor
├─ PlayerAnimatorDriver
├─ OfflinePlayerController
├─ LocalFirstPersonVisibility
├─ CameraTarget
└─ UnityChanVisual.prefab
   ├─ Animator
   ├─ 모델 Mesh와 Material
   └─ Humanoid Bone 계층

`UnityChanVisual.prefab`은 외형과 Animator를 담당하고, `UnityChanPlayer.prefab`은 조작 가능한 게임 플레이 루트를 담당한다.

`InGameEntryPoint`에서 다음 순서로 연결하세요.

1. `PoolScope.Rent(ePrefabId.LOCAL_PLAYER)`로 `UnityChanPlayer.prefab`을 대여하세요.
2. `CharacterRig.ValidateConfiguration()`으로 외형과 뼈 참조를 검증하세요.
3. `PlayerAnimatorDriver`에 Animator와 Animation Config를 연결하세요.
4. `PlayerInputReader`에 InputManager와 Input Config를 연결하세요.
5. `CharacterMotor`에 CharacterController, VisualRoot, Camera, Movement Config를 연결하세요.
6. `OfflinePlayerController`에 Reader, Motor, Animator Driver, Animation Config를 연결하세요.
7. Camera Controller에 CameraTarget과 1인칭 외형 표시 정책을 연결하세요.

Prefab은 구조와 컴포넌트 참조를 보관하고, EntryPoint는 Scene 서비스와 Camera 같은 런타임 의존성을 주입한다.

---

# 7. 세 시스템 통합 규칙

## 7.1 앱 시작

GameInstance
    ↓
AppCompositionRoot.Build(UIRoot, PrefabCatalog)
    ↓
AppServices
    ├─ UIManager
    ├─ InputManager
    ├─ AssetManager
    ├─ PrefabFactory
    └─ PoolManager

`AppCompositionRoot`에서 서비스 생성 순서와 의존성 연결을 정의하세요. `GameInstance`에서는 앱 전체 수명과 종료 시 `AppServices.Dispose()` 호출을 정의하세요.

## 7.2 Scene 진입

InGameEntryPoint.Start
├─ GameInstance.Services 조회
├─ PoolScope 생성 및 Pool 일괄 등록
├─ Scene Root와 Camera 참조 검증
├─ Player Prefab 생성
└─ Player 런타임 의존성 조립

EntryPoint는 조립만 담당한다. 전투 규칙, 이동 수식, UI 표시 세부 구현을 넣지 마세요.

## 7.3 Scene 종료

InGameEntryPoint.OnDestroy
├─ Scene 전용 이벤트 구독 해제
├─ Scene 전용 UI 해제
├─ PoolScope.Dispose
└─ 일반 생성 Player Destroy

생성한 쪽이 정리한다는 원칙을 지키세요.

## 7.4 시스템 간 통신

권장 흐름:

Player State 또는 Gameplay Model
    ↓ 결과 이벤트
Scene Presenter / EntryPoint
    ↓
UI 갱신

Enemy 사망
    ↓
EnemySpawner
    ↓
PoolScope.Return(enemy)

상태 클래스가 `UIManager`를 직접 호출하거나 Pool 객체가 특정 UI를 직접 열지 않게 하세요.

---

# 8. 기능 증가 시 추천 확장 구조

## 8.1 UI 화면이 많아질 때

### 소규모: 현재 구조 유지

화면 수가 적고 Scene도 적으면 EntryPoint에서 생성, 등록, 이벤트 구독을 수행한다.

MainMenuEntryPoint
├─ UI_StartBG 생성
├─ UI_Loading 생성
├─ UIManager.RegisterAll
└─ 화면 이벤트 구독

### 중규모: Feature별 Installer와 Presenter 추가

UI가 늘어나면 하나의 EntryPoint에 모든 화면 연결을 넣지 말고 기능별 Installer와 Presenter를 추가하세요.

Assets/Game/UI/Inventory/
├─ UI_InventoryWindow.cs       화면 표시와 사용자 요청
├─ InventoryUIPresenter.cs     Inventory 데이터와 화면 연결
├─ InventoryUIInstaller.cs     Prefab 생성, 등록, 구독, 해제
└─ Prefabs/
   └─ UI_InventoryWindow.prefab

| 클래스 | 추가할 기능 |
|---|---|
| `UI_InventoryWindow` | Text/Image 갱신, 버튼 요청 이벤트 |
| `InventoryUIPresenter` | Inventory 변경 구독, ViewModel 변환, UI 갱신 |
| `InventoryUIInstaller` | UI 생성, `UIManager` 등록, Presenter 조립, 종료 정리 |
| `UIManager` | 화면 공통 Open/Close/정렬만 유지 |

Presenter에는 Unity 계층 검색을 넣지 말고, UI에는 Inventory 저장소 직접 접근을 넣지 마세요.

### 대규모: Registry와 UI Scope 구현

여러 Scene과 수십 개 화면을 다루게 되면 다음 구조를 추가하세요.

UIRegistry
├─ UI 논리 ID
├─ ePrefabId
├─ 수명: App 또는 Scene
└─ 기본 레이어

WorldUIScope
├─ 이 Scene에서 만든 UI 목록
├─ 이벤트 구독 해제 목록
└─ Dispose 시 Scene UI 일괄 해제

- `UIRegistry`에서 UI ID와 Prefab ID의 매핑을 정의하세요.
- `WorldUIScope`에서 Scene 전용 UI의 소유권을 정의하세요.
- `UIManager`에는 Catalog 로딩이나 Scene 판정을 추가하지 마세요.
- UI Prefab이 매우 많아질 때 Addressables 기반 로더를 `Infrastructure`에 추가하되 화면 코드에서는 로딩 방식을 알지 않게 하세요.

## 8.2 Pool 등록 대상이 많아질 때

### 소규모: EntryPoint 배열 유지

Scene당 Pool 종류가 적으면 현재의 `PoolRegistrationInfo[]`가 가장 단순하다.

[SerializeField] private PoolRegistrationInfo[] _poolRegistrations;

### 중·대규모: Scene별 PoolProfile ScriptableObject 추가

Inspector 배열이 너무 길어지거나 여러 Scene에서 같은 설정 묶음을 재사용하게 되면 `PoolProfile`을 추가하는 구조를 추천한다.

Assets/Game/Infrastructure/AssetManagement/Pooling/
├─ PoolRegistrationInfo.cs
├─ PoolProfile.cs
└─ Profiles/
   ├─ InGamePoolProfile.asset
   ├─ BossRaidPoolProfile.asset
   └─ MafiaWorldPoolProfile.asset

using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "PoolProfile",
    menuName = "Game/Pooling/Pool Profile")]
public sealed class PoolProfile : ScriptableObject
{
    [SerializeField] private PoolRegistrationInfo[] _registrations =
        Array.Empty<PoolRegistrationInfo>();

    public IReadOnlyList<PoolRegistrationInfo> Registrations =>
        _registrations;
}

EntryPoint에서는 Profile만 선택한다.

[SerializeField] private PoolProfile _poolProfile;

private void CreatePools(AppServices services)
{
    _poolScope = services.Pools.CreateScope(eSceneId.InGame);
    _poolScope.Register(_poolProfile.Registrations);
}

책임은 다음처럼 유지하세요.

| 대상 | 책임 |
|---|---|
| `PrefabCatalog` | `ePrefabId → 원본 Prefab` 매핑 |
| `PoolProfile` | 특정 Scene에서 사용할 ID와 개수 묶음 |
| `PoolRegistrationInfo` | Pool 하나의 설정 DTO |
| `PoolScope` | 등록 검증, Pool 생성, Rent/Return |
| `ObjectPool` | 실제 Queue, Set, 확장과 축소 계산 |

`PoolProfile`에서 인스턴스를 생성하거나 현재 대여 수를 계산하지 마세요. Profile은 값만 전달한다.

### Feature별 Spawn 시스템 추가

몬스터 수가 많아지면 EntryPoint가 개별 Rent를 하지 않고 Feature Spawner에 Scope와 Root를 주입하세요.

InGameEntryPoint
    ↓ PoolScope, EnemiesRoot 주입
EnemySpawner
    ├─ Spawn(ePrefabId, position)
    └─ Despawn(PoolableObject)

public sealed class EnemySpawner
{
    private readonly PoolScope _poolScope;
    private readonly Transform _enemiesRoot;

    public EnemySpawner(
        PoolScope poolScope,
        Transform enemiesRoot)
    {
        _poolScope = poolScope;
        _enemiesRoot = enemiesRoot;
    }

    public PoolableObject Spawn(
        ePrefabId id,
        Vector3 position,
        Quaternion rotation)
    {
        PoolableObject enemy = _poolScope.Rent(id, _enemiesRoot);
        enemy.transform.SetPositionAndRotation(position, rotation);
        return enemy;
    }

    public bool Despawn(PoolableObject enemy)
    {
        return _poolScope.Return(enemy);
    }
}

Spawner에서는 출현 위치와 반환 시점을 정의하세요. Pool 크기 계산과 Queue 조작은 `ObjectPool`에 남겨 두세요.

## 8.3 플레이어 상태가 많아질 때

### 3~8개 상태: 현재 Flat FSM 유지

현재처럼 상태가 적고 동시에 하나만 실행되면 하나의 `CharacterStateMachine<PlayerStateContext>`가 가장 이해하기 쉽다.

Grounded
Airborne
BasicAttack
Dodge
Hit
Dead

각 상태가 자신에게서 나갈 수 있는 전환만 알고, Controller가 상태 인스턴스와 참조를 조립하세요.

### 전환 연결이 복잡해질 때: Transition 정책 분리

모든 상태가 서로를 참조해 `BindTransitions` 인자가 계속 늘어나면 다음 구조를 추가하세요.

PlayerStateFactory
├─ 상태 인스턴스 생성
└─ 공통 의존성 전달

PlayerStateTransitionPolicy
├─ 현재 상태에서 다음 상태 허용 여부
├─ 상태 우선순위
└─ 취소 가능 구간 판정

- 상태 내부에서는 그 상태의 완료 조건을 정의하세요.
- `PlayerStateTransitionPolicy`에서 Dead, Hit, Dodge, Attack 등의 우선순위를 정의하세요.
- 범용 `CharacterStateMachine<TContext>`에는 플레이어 전용 우선순위를 넣지 마세요.

권장 우선순위 예시:

Dead > Hit > Dodge > Attack > Locomotion

### 이동과 행동이 동시에 필요할 때: 레이어 상태 머신

공격 중 걸을 수 있거나 조준과 이동이 동시에 진행되는 게임이라면 단일 상태를 조합 폭발시키지 말고 역할별 상태 머신을 분리하세요.

PlayerCharacterController
├─ VitalStateMachine
│  ├─ Alive
│  └─ Dead
├─ LocomotionStateMachine
│  ├─ Grounded
│  └─ Airborne
└─ ActionStateMachine
   ├─ None
   ├─ BasicAttack
   ├─ Dodge
   └─ Hit

단, 여러 머신이 동시에 `CharacterMotor`와 Animator를 직접 덮어쓰면 충돌한다. 다음 규칙을 함께 적용하세요.

- `VitalStateMachine`이 Dead이면 다른 두 머신의 실행을 막으세요.
- `ActionStateMachine`은 이동 잠금 여부와 이동 배율 같은 **명령**을 Context에 기록하세요.
- `LocomotionStateMachine`은 그 명령을 읽어 최종 이동을 계산하세요.
- Animator 적용은 한 프레임의 최종 결과를 `PlayerAnimatorDriver`에 한 번 전달하세요.

처음부터 레이어 FSM을 만들지 마세요. 실제로 동시에 실행해야 하는 상태가 생겼을 때 확장하세요.

### 몬스터 상태 머신 추가

플레이어 상태를 상속해 몬스터에 재사용하지 말고, 범용 인터페이스와 머신만 재사용하세요.

Assets/Game/Features/Enemy/Common/Runtime/
├─ EnemyStateContext.cs
├─ EnemyController.cs
└─ States/
   ├─ EnemyIdleState.cs
   ├─ EnemyChaseState.cs
   ├─ EnemyAttackState.cs
   ├─ EnemyHitState.cs
   └─ EnemyDeadState.cs

CharacterStateMachine<EnemyStateContext> enemyStateMachine;

| 위치 | 정의할 기능 |
|---|---|
| `EnemyStateContext` | Target, NavMesh Agent Adapter, Combat, Animator Driver |
| `EnemyController` | 상태 생성, 연결, Tick |
| `EnemyIdleState` | 탐색 시작 조건 |
| `EnemyChaseState` | 추적과 공격 거리 진입 조건 |
| `EnemyAttackState` | 공격 시작과 종료 조건 |
| `EnemyDeadState` | 사망 연출 완료 후 Pool Return 요청 |

`EnemyDeadState`가 전역 PoolManager를 직접 찾지 않게 하세요. 사망 완료 이벤트를 발생시키고 `EnemySpawner`가 `PoolScope.Return()`을 호출하는 구조를 추천한다.

---

# 9. 클래스 배치 빠른 판단표

| 추가하려는 기능 | 구현할 클래스 또는 위치 |
|---|---|
| UI의 자식 Button/Text 찾기 | 해당 `UIBase` 파생 클래스 |
| UI 열기·닫기·레이어 배치 | `UIManager` |
| Canvas와 레이어 Root 생성 | `UIRoot` |
| Window 클릭 포커스 | `WindowOrderManager`로 분리 예정, 현재 `UIManager` |
| Popup 자동 닫기 | `PopupStackManager` 권장 |
| Modal 뒤쪽 입력 차단 | `ModalStackManager` + 입력 차단 서비스 권장 |
| Toast 표시 순서 | 별도 `ToastQueue` 권장 |
| Scene 전용 UI 정리 | `WorldUIScope` 권장 |
| Prefab ID와 원본 Prefab 연결 | `PrefabCatalog.asset` |
| Scene별 Pool 개수 설정 | EntryPoint의 `PoolRegistrationInfo[]` |
| Scope 생성·해제 | Scene EntryPoint + `PoolManager` |
| Prefab별 Queue와 전체 Set | `ObjectPool` |
| 대여·반납 초기화 | `PoolableObject` 파생 클래스 |
| Spawn 위치와 리스폰 규칙 | Feature의 Spawner/Controller |
| 범용 상태 생명주기 | `ICharacterState<TContext>` |
| 현재 상태 저장·전환 순서 | `CharacterStateMachine<TContext>` |
| 플레이어 상태 공통 의존성 | `PlayerStateContext` |
| 점프 전환 조건 | `PlayerGroundedState` |
| 착지 전환 조건 | `PlayerAirborneState` |
| 공격 종료 조건 | `PlayerBasicAttackState` + Animation Config |
| CharacterController 이동 수식 | `CharacterMotor` |
| Animator 파라미터 변환 | `PlayerAnimatorDriver` |
| 물리 입력을 명령으로 변환 | `PlayerInputReader` |
| 상태 인스턴스 생성과 연결 | `OfflinePlayerController` |
| Prefab, Config, Camera의 최종 조립 | `InGameEntryPoint` |

---

# 10. 적용 체크리스트

## 10.1 새 UI

- [ ] 용도에 맞는 `UIFixed`, `UIWindow`, `UIPopup`, `UIModal`, `UIToast`, `UISystem`을 선택했다.
- [ ] 화면 전용 폴더와 Prefab을 만들었다.
- [ ] 중첩 enum 이름에 `e` 접두사를 붙였다.
- [ ] enum 멤버와 Prefab 자식 이름을 정확히 일치시켰다.
- [ ] `OnInitialize()`에서 Bind, 캐싱, 검증, 리스너 등록을 수행했다.
- [ ] 화면은 상위 동작을 직접 실행하지 않고 요청 이벤트를 발생시킨다.
- [ ] UIManager를 통해 등록, Open, Close한다.
- [ ] 등록한 리스너와 이벤트를 해제한다.

## 10.2 새 Pool 대상

- [ ] 반복 생성되는 객체인지 확인했다.
- [ ] `ePrefabId`에 고정 숫자 ID를 추가했다.
- [ ] 완성된 게임 Prefab을 `PrefabCatalog.asset`에 연결했다.
- [ ] 필요한 경우 `PoolableObject` 파생 클래스를 Prefab에 붙였다.
- [ ] Scene EntryPoint의 `_poolRegistrations`에 등록했다.
- [ ] `InitialCount`, `ExpandCount`, `MaxRetainedCount`를 동시 사용량에 맞게 설정했다.
- [ ] Rent 후 명시적 World 하위 Root를 부모로 전달했다.
- [ ] 사용 완료 시 같은 Scope에 Return한다.
- [ ] 외부에서 Destroy하지 않는다.
- [ ] Scene 종료 시 Scope를 Dispose한다.

## 10.3 새 캐릭터 상태

- [ ] 입력이 필요하면 물리 키가 아니라 `ePlayerInputAction` 명령을 추가했다.
- [ ] InputActionAsset과 `PlayerInputConfig`를 연결했다.
- [ ] 상태 전용 클래스가 `ICharacterState<PlayerStateContext>`를 구현한다.
- [ ] 상태 전용 값은 상태 필드에, 공통 의존성은 Context에 배치했다.
- [ ] `Enter`, `Tick`, `Exit`의 책임을 분리했다.
- [ ] Animator 문자열은 Driver와 Config에 배치했다.
- [ ] 이동 수식은 Motor에 배치했다.
- [ ] Controller에서 상태를 생성하고 전환 참조를 모두 연결했다.
- [ ] 같은 상태 중복 전환과 종료 조건을 검증했다.

---

# 11. 현재 구현에서 다음으로 보완할 항목

우선순위는 다음을 권장한다.

1. `UIManager` 내부의 Window/Popup/Modal 순서 로직을 각각의 Navigation Manager로 분리하세요.
2. Modal의 실제 게임 입력 차단과 전체 화면 Raycast 차단을 구현하세요.
3. Popup 자동 닫기와 Toast Queue를 구현하세요.
4. Scene 전용 UI 수명을 관리할 `WorldUIScope`를 구현하세요.
5. Pool 외부 Destroy 진단과 Peak 사용량 통계를 추가하세요.
6. 상태 전환 로그와 상태별 EditMode 테스트를 추가하세요.
7. 피격, 사망, 회피가 필요해질 때 상태 우선순위와 취소 규칙을 별도 Combat 명세로 정의하세요.

이 항목들은 현재 기본 이동, 기본 공격, UI 등록·정렬, Pool 대여·반납을 사용하기 위한 필수 조건은 아니다. 실제 요구가 생기는 순서에 맞춰 확장하세요.
