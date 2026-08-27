# Pool 시스템 명세

## 1. 목적

Pool 시스템은 반복 생성되는 GameObject 인스턴스를 `PrefabId` 단위로 재사용한다. Pool의 수명은 앱 전체가 아니라 씬에 귀속하며, 씬이 종료되면 해당 씬의 모든 Pool과 인스턴스를 제거한다.

핵심 원칙은 다음과 같다.

- Pool 설정을 Gameplay 코드에 개별 하드코딩하지 않는다.
- Scene EntryPoint의 Inspector에서 복수의 Pool 등록 정보를 설정한다.
- 등록되지 않은 `PrefabId`는 대여할 수 없다.
- 각 `PoolScope`가 PrefabId별 `ObjectPool`을 직접 소유한다.
- 사용 가능 여부와 전체 인스턴스는 각 `ObjectPool`이 관리한다.
- 씬 종료 시 `PoolScope.Dispose()`로 해당 씬의 Pool을 전부 제거한다.

## 2. 소유 구조

```text
GameInstance
└─ PoolManager
   ├─ SceneId.InGame → PoolScope
   │  ├─ UNITY_CHAN_MODEL → ObjectPool
   │  └─ DAMAGE_TEXT → ObjectPool
   └─ SceneId.MafiaWorld → PoolScope
      ├─ NETWORK_PLAYER → ObjectPool
      └─ EFFECT → ObjectPool
```

책임은 다음과 같다.

| 타입 | 책임 |
|---|---|
| `PoolManager` | SceneId별 PoolScope 생성, 중복 방지, 활성 Scope 추적 |
| `PoolScope` | 해당 씬의 PrefabId별 ObjectPool 등록과 소유 |
| `ObjectPool` | 특정 PrefabId의 전체 인스턴스와 사용 가능 Queue 관리 |
| `PoolableObject` | 복제 인스턴스의 PrefabId, Owner Pool, 대여 상태 보관 |
| `PoolRegistrationInfo` | Inspector에서 입력한 Pool별 등록 설정값 전달(DTO) |

## 3. 외부 등록 설정

Scene EntryPoint는 복수 등록 배열을 직렬화한다.

```csharp
[SerializeField] private PoolRegistrationInfo[] _poolRegistrations;
```

각 항목은 다음 값을 가진다.

| 필드 | 의미 | 제약 |
|---|---|---|
| `PrefabId` | Pool의 논리적 원본 식별자 | `NONE` 금지, Scope 내부 중복 금지 |
| `InitialCount` | Scope 시작 시 생성할 인스턴스 수 | 0 이상 |
| `ExpandCount` | 사용 가능 Queue가 고갈될 때 한 번에 추가 생성할 수 | 1 이상, MaxRetainedCount 이하 |
| `MaxRetainedCount` | 반환 후 비활성 상태로 보관할 최대 수 | `0`이면 자동 동기화, 명시값은 InitialCount와 ExpandCount 이상 |

InGameScene의 Inspector 설정 예시는 다음과 같다.

```text
Pool Registrations
├─ [0]
│  ├─ Prefab Id: UNITY_CHAN_MODEL
│  ├─ Initial Count: 1
│  ├─ Expand Count: 1
│  └─ Max Retained Count: 0 (자동)
└─ [1]
   ├─ Prefab Id: DAMAGE_TEXT
   ├─ Initial Count: 10
   ├─ Expand Count: 10
   └─ Max Retained Count: 30
```

EntryPoint는 Scope 생성 직후 배열 전체를 한 번에 등록한다.

```csharp
_poolScope = services.Pools.CreateScope(SceneId.InGame);
_poolScope.Register(_poolRegistrations);
```

코드에서는 초기 생성 수를 직접 지정해서 등록할 수 있다. 최대 보관 수를 생략하면 자동 모드가 된다.

```csharp
_poolScope.Register(
    PrefabId.DAMAGE_TEXT,
    initialCount: 100,
    expandCount: 20);
```

자동 모드의 최대 보관 수는 최초 등록 때만 계산되는 고정값이 아니다. `InitialCount`, `ExpandCount`, `Resize()` 결과와 동적 확장 결과에 맞춰 계속 갱신되므로, 확장해서 만든 복사본도 반환 후 다시 사용할 수 있다. 최대 보관 수를 고정하려면 네 번째 인수로 명시한다.

```csharp
_poolScope.Register(
    PrefabId.DAMAGE_TEXT,
    initialCount: 100,
    expandCount: 20,
    maxRetainedCount: 200);
```

`Register()`는 배열 전체를 먼저 검증한다. null 항목, `PrefabId.NONE`, 중복 ID, 잘못된 개수가 하나라도 있으면 Pool을 생성하지 않고 예외를 발생시킨다.

`ObjectPool` 생성 시 사용 가능 Queue와 전체 인스턴스 Set의 초기 용량도 `InitialCount`로 예약한다. 이후 같은 수만큼 인스턴스를 생성하므로 등록 과정에서 컬렉션 내부 배열이 반복 확장되지 않는다.

등록 후 외부 초기화 코드에서 실제 Pool 인스턴스 수를 명시적으로 조절할 수 있다.

```csharp
_poolScope.Resize(
    PrefabId.DAMAGE_TEXT,
    targetCount: 100);
```

`Resize()`는 `targetCount`까지 부족한 인스턴스를 즉시 생성해 사용 가능 Queue에 넣는다. 현재보다 작은 값이면 사용 가능한 인스턴스를 제거한다. 대여 중인 수보다 작게 줄일 수 없다. 자동 모드에서는 최대 보관 수도 변경된 크기에 맞춰 동기화되고, 명시 모드에서는 지정한 `MaxRetainedCount`를 초과해 확장할 수 없다. 런타임 Rent 전에 예상 동시 사용량으로 Resize하면 Rent 도중 반복적인 Instantiate를 피할 수 있다.

## 4. 대여

```csharp
PoolableObject instance = _poolScope.Rent(
    PrefabId.DAMAGE_TEXT,
    parent);
```

동작 순서는 다음과 같다.

```text
PoolScope에서 PrefabId 조회
→ 등록된 ObjectPool 확인
→ 사용 가능 Queue 확인
→ 있으면 기존 인스턴스 재사용
→ 없으면 ExpandCount만큼 PrefabFactory로 묶음 생성
→ 그중 하나를 대여하고 나머지는 Queue에 보관
→ Parent와 Local Transform 초기화
→ 활성화
→ IsRented = true
```

등록되지 않은 `PrefabId`를 요청하면 `KeyNotFoundException`이 발생한다. `Rent()`가 암묵적으로 Pool을 생성하지 않으므로 Inspector 등록 누락을 즉시 발견할 수 있다.

## 5. 반환

```csharp
bool returned = _poolScope.Return(instance);
```

반환 시 다음 조건을 검증한다.

- 인스턴스가 null이 아니다.
- `PrefabId`가 지정되어 있다.
- 해당 Scope에 같은 `PrefabId`의 ObjectPool이 있다.
- `PoolableObject.Owner`가 실제 해당 ObjectPool이다.
- 현재 대여 중이다.

검증에 성공하면 다음 순서로 처리한다.

```text
OnReturn 호출
→ IsRented = false
→ Scope의 Pool Root 하위로 이동
→ 비활성화
→ 사용 가능 Queue에 저장
```

`MaxRetainedCount`를 초과하면 반환된 인스턴스는 보관하지 않고 제거한다.

## 6. 인스턴스 원본 식별

각 복제 인스턴스의 `PoolableObject`는 다음 런타임 정보를 가진다.

```text
PoolableObject
├─ PrefabId    논리적 원본 ID
├─ Owner       자신을 생성한 정확한 ObjectPool 참조
└─ IsRented    현재 대여 상태
```

원본 Prefab 에셋은 `PrefabCatalog`가 `PrefabId`로 관리한다. 복제 인스턴스는 원본 에셋을 직접 참조하지 않고 `PrefabId`와 `Owner`로 출처를 증명한다. GameObject 이름은 Pool 식별에 사용하지 않는다.

## 7. 씬 수명

```text
Scene EntryPoint.Start
→ PoolManager.CreateScope(SceneId)
→ PoolScope.Register(복수 설정)
→ Rent / Return 반복
→ Scene EntryPoint.OnDestroy
→ PoolScope.Dispose
```

`PoolScope.Dispose()`는 다음을 제거한다.

- 대여 중인 인스턴스
- 반환되어 비활성 상태인 인스턴스
- PrefabId별 ObjectPool
- Scene PoolScope Root
- PoolManager의 SceneId 등록

따라서 InGame Pool은 InGameScene 진입부터 퇴장까지만 존재한다. 다른 씬에서 같은 `PrefabId`를 사용하더라도 서로 다른 Scope와 ObjectPool을 사용한다.

## 8. 상태 조회

조회 API는 Pool 상태를 변경하지 않고 현재 값을 스냅샷으로 반환한다.

```csharp
if (_poolScope.TryGetPoolInfo(
        PrefabId.DAMAGE_TEXT,
        out PoolInfo poolInfo))
{
    Debug.Log(poolInfo.TotalCount);
    Debug.Log(poolInfo.RentedCount);
    Debug.Log(poolInfo.AvailableCount);
    Debug.Log(poolInfo.MaxRetainedCount);
}
```

Scope에 등록된 모든 Pool은 한 번에 조회할 수 있다.

```csharp
IReadOnlyList<PoolInfo> poolInfoList =
    _poolScope.GetAllPoolInfo();
```

| 값 | 의미 |
|---|---|
| `PoolCount` | Scope에 등록된 ObjectPool 개수 |
| `TotalCount` | ObjectPool이 현재 소유한 전체 인스턴스 수 |
| `RentedCount` | 현재 대여 중인 인스턴스 수 |
| `AvailableCount` | 비활성 상태로 반환되어 재사용 가능한 수 |
| `MaxRetainedCount` | 반환 후 Pool에 보관할 최대 수 |

## 9. 금지 사항

- Gameplay 코드에서 개별 개수로 `Register()`를 반복 호출하지 않는다.
- 반복 Rent 직전에 매번 `Resize()`하지 않는다. 씬 또는 기능 초기화 단계에서 한 번 호출한다.
- 등록 없이 `Rent()`가 자동으로 Pool을 생성하게 만들지 않는다.
- 전역 `PoolManager`에 PrefabId별 ObjectPool을 직접 저장하지 않는다.
- 여러 Scene의 PoolableObject를 하나의 대여 HashSet에 섞지 않는다.
- GameObject 이름이나 파일 경로 문자열을 Pool key로 사용하지 않는다.
- 다른 Scope가 생성한 인스턴스를 반환하지 않는다.
- Scene EntryPoint에서 `PoolScope.Dispose()`를 누락하지 않는다.

## 10. InGameScene Root 구성 원칙

InGame에서는 Pool에 반환된 비활성 인스턴스를 보관하는 Root와 현재 대여 중인 활성 인스턴스를 배치하는 Root를 분리한다. 두 구조 중 하나를 선택하는 것이 아니라 서로 다른 수명과 책임을 가진 구조를 동시에 사용한다.

### 10.1 전체 구조

```text
DontDestroyOnLoad Scene
└─ @AppRoot
   └─ @GlobalPoolRoot
      └─ PoolScope_InGame
         ├─ Pool_ENEMY
         ├─ Pool_PROJECTILE
         ├─ Pool_HIT_EFFECT
         └─ Pool_DAMAGE_TEXT

InGameScene
├─ @Scene
│  ├─ InGameEntryPoint
│  └─ InGameSceneReferences
├─ Environment
├─ Navigation
├─ Lighting
├─ SpawnPoints
│  ├─ PlayerSpawnPoint
│  └─ EnemySpawnPoints
└─ @Runtime
   ├─ Players
   ├─ Enemies
   ├─ Projectiles
   ├─ Effects
   ├─ Interactables
   └─ WorldUI
```

`@GlobalPoolRoot` 아래의 `PoolScope_InGame`과 `Pool_<PrefabId>`는 `PoolManager`, `PoolScope`, `ObjectPool`이 런타임에 자동 생성한다. InGameScene Hierarchy에 같은 Pool Root를 수동으로 만들지 않는다.

InGameScene의 `@Runtime` 아래 Root들은 활성 오브젝트를 역할별로 정리하기 위한 Scene 오브젝트다. Scene 또는 Scene Prefab에서 한 번 만들고 `InGameSceneReferences`가 직렬화된 참조로 제공한다.

### 10.2 Root별 책임과 수명

| 구분 | `@GlobalPoolRoot` 하위 | `InGameScene/@Runtime` 하위 |
|---|---|---|
| 주된 대상 | 반환된 비활성 인스턴스 | 대여 중인 활성 인스턴스 |
| Root 생성 | Pool 시스템이 자동 생성 | Scene에서 명시적으로 구성 |
| 분류 기준 | Scene Scope와 PrefabId | 게임 내 역할 |
| 대표 이름 | `PoolScope_InGame/Pool_ENEMY` | `Enemies`, `Projectiles`, `Effects` |
| 수명 | Root는 앱 수명, Scope는 InGame 수명 | InGameScene 수명 |

`@GlobalPoolRoot`는 앱 전체 수명이지만 `PoolScope_InGame`은 InGame 월드 수명이다. InGame 종료 시 `PoolScope.Dispose()`를 호출하여 대여 중인 인스턴스, 반환된 인스턴스, Prefab별 Pool Root와 Scope Root를 모두 제거한다.

### 10.3 Rent와 Return 시 이동

같은 인스턴스가 대여 상태에 따라 두 Root 사이를 이동한다.

```text
Rent
@GlobalPoolRoot/PoolScope_InGame/Pool_ENEMY
→ InGameScene/@Runtime/Enemies

Return
InGameScene/@Runtime/Enemies
→ @GlobalPoolRoot/PoolScope_InGame/Pool_ENEMY
```

대여 시 활성 상태에서 사용할 부모를 반드시 전달한다.

```csharp
PoolableObject enemy = _poolScope.Rent(
    ePrefabId.ENEMY_SLIME,
    _sceneReferences.EnemiesRoot);

PoolableObject projectile = _poolScope.Rent(
    ePrefabId.PROJECTILE,
    _sceneReferences.ProjectilesRoot);

PoolableObject effect = _poolScope.Rent(
    ePrefabId.HIT_EFFECT,
    _sceneReferences.EffectsRoot);
```

사용이 끝나면 생성한 Scope로 반환한다. 반환된 인스턴스는 `ObjectPool`이 자신의 `Pool_<PrefabId>` Root 아래로 옮기고 비활성화한다.

```csharp
_poolScope.Return(enemy);
```

부모가 정말 필요 없는 특수한 경우가 아니라면 `Rent(id)`처럼 `parent`를 생략하지 않는다. 활성 오브젝트가 Scene Hierarchy 최상위에 흩어지고 Scene 수명 경계가 불명확해질 수 있다.

### 10.4 InGameSceneReferences

활성 Root는 Gameplay 코드가 이름으로 검색하지 않고 명시적인 Scene 참조로 전달받는다.

```csharp
public sealed class InGameSceneReferences : MonoBehaviour
{
    [SerializeField] private Transform _playersRoot;
    [SerializeField] private Transform _enemiesRoot;
    [SerializeField] private Transform _projectilesRoot;
    [SerializeField] private Transform _effectsRoot;
    [SerializeField] private Transform _interactablesRoot;
    [SerializeField] private Transform _worldUIRoot;

    public Transform PlayersRoot => _playersRoot;
    public Transform EnemiesRoot => _enemiesRoot;
    public Transform ProjectilesRoot => _projectilesRoot;
    public Transform EffectsRoot => _effectsRoot;
    public Transform InteractablesRoot => _interactablesRoot;
    public Transform WorldUIRoot => _worldUIRoot;
}
```

### 10.5 Pool 대상 판단

반복해서 생성·반환되는 적, 투사체, 이펙트, 데미지 텍스트는 Pool 대상으로 삼는다. `LOCAL_PLAYER`처럼 월드당 하나이며 월드 전체 동안 유지되는 객체는 `PrefabFactory.Create(..., PlayersRoot)`로 생성하고 월드 종료 시 제거하는 편이 수명이 명확하다.

## 11. 현재 구현 상태

현재 Pool 내부 Root 구성은 구현되어 있다.

```text
@GlobalPoolRoot
└─ PoolScope_InGame
   └─ Pool_LOCAL_PLAYER
```

다만 목표 구조와 비교하면 다음 항목은 아직 InGameScene에 적용되지 않았다.

- `@Scene`, `@Runtime`, `Players`, `Enemies`, `Projectiles`, `Effects` 등의 Scene Root가 없다.
- `InGameSceneReferences` 타입은 존재하지만 Scene에 연결되어 있지 않고 `InGameEntryPoint`도 사용하지 않는다.
- 현재 `LOCAL_PLAYER`는 활성 부모를 전달하지 않고 `Rent(ePrefabId.LOCAL_PLAYER)`로 대여한다.
- `@GlobalPoolRoot`는 직렬화된 `@AppRoot` 자식 참조가 아니라 `PoolManager`가 별도의 `DontDestroyOnLoad` Root로 생성한다.

따라서 현재 상태는 Pool Scope와 PrefabId별 비활성 보관 Root까지만 적용되어 있으며, InGameScene의 활성 오브젝트 Root 분류와 명시적 부모 전달은 후속 적용이 필요하다.
