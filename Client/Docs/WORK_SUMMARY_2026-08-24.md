# 2026-08-24 작업 정리

## 1. 작업 결과 요약

이번 작업에서 다음 기반 기능과 명칭 정리를 완료했다.

```text
PrefabId
    ↓
PrefabCatalog
    ↓
AssetManager
    ↓
PrefabFactory
    ↓
PoolManager / PoolScope
```

UnityChan 모델도 위 파이프라인을 통해 생성하도록 연결했으며, 기존 `LiriWorld` 명칭은 실제 씬 이름에 맞춰 `InGame`로 통일했다.

## 2. AssetManagement 구현

### 디렉터리

```text
Assets/Game/Infrastructure/AssetManagement/
├─ AssetManager.cs
├─ PrefabFactory.cs
├─ Catalogs/
│  ├─ PrefabCatalogEntry.cs
│  ├─ PrefabCatalog.cs
│  └─ PrefabCatalog.asset
└─ Pooling/
   ├─ PoolableObject.cs
   ├─ ObjectPool.cs
   ├─ PoolManager.cs
   └─ PoolScope.cs
```

기존에 분리되어 있던 빈 `Infrastructure/Assets`, `Infrastructure/Pooling` 스텁은 `AssetManagement` 아래로 통합했다.

### 책임 분리

| 클래스 | 책임 |
|---|---|
| `PrefabId` | 프리팹을 식별하는 고정 enum key |
| `PrefabCatalogEntry` | `PrefabId`와 `GameObject` 참조 묶음 |
| `PrefabCatalog` | Entry 목록 검증 및 Dictionary 등록 |
| `AssetManager` | Catalog를 통한 Prefab 조회 |
| `PrefabFactory` | Prefab 인스턴스 생성 |
| `ObjectPool` | ID별 비활성 인스턴스 Queue 관리 |
| `PoolManager` | SceneId별 PoolScope 생성과 추적 |
| `PoolScope` | World/기능 단위 대여 인스턴스 자동 회수 |
| `PoolableObject` | 원본 ID, 소유 Pool, 대여 상태 보관 |

## 3. PrefabId 규칙

생문자열 대신 대문자 enum을 사용한다.

```csharp
public enum PrefabId
{
    NONE = 0,

    LOCAL_PLAYER = 100,
    UNITY_CHAN_MODEL = 101,

    MAIN_MENU_VIEW = 200,
    LOADING_VIEW = 201,

    DAMAGE_TEXT = 300,
}
```

규칙:

- enum 이름은 대문자 스네이크 케이스를 사용한다.
- 각 숫자는 명시적으로 고정한다.
- 기존 ID의 숫자를 변경하거나 다른 용도로 재사용하지 않는다.
- `NONE`은 미지정 상태이며 실제 조회에 사용하지 않는다.
- 파일명이나 Resources 경로를 Pool key로 사용하지 않는다.

## 4. PrefabCatalog 구현

`PrefabCatalogEntry`가 다음 두 값을 하나의 직렬화 항목으로 관리한다.

```text
PrefabId + GameObject
```

Catalog는 앱 시작 시 모든 Entry를 Dictionary에 등록한다.

```text
AppCompositionRoot.Build
    ↓
AssetManager 생성
    ↓
PrefabCatalog.Initialize
    ↓
모든 Entry 등록 및 검증
```

다음 설정 오류는 초기화 시 예외로 검출한다.

- null Entry
- `PrefabId.NONE`
- null Prefab
- 중복 PrefabId
- 등록되지 않은 PrefabId 조회

현재 Catalog에 등록된 항목:

```text
UNITY_CHAN_MODEL
    → Assets/ThirdParty/UnityChan/Resources/UnityChan/Models/unitychan.fbx
```

## 5. UnityChan 모델 파이프라인 적용

### 변경 전

`InGameEntryPoint`의 이전 구현은 문자열 경로를 하드코딩하고 직접 모델을 로드했다.

```text
Resources/UnityChan/Models/unitychan
    ↓
Resources.Load<GameObject>
    ↓
Object.Instantiate
```

### 변경 후

하드코딩된 Resources 경로와 직접 `Resources.Load` 호출을 제거했다.

```text
InGameEntryPoint
    ↓ PrefabId.UNITY_CHAN_MODEL
PrefabFactory
    ↓
AssetManager
    ↓
PrefabCatalog
    ↓
unitychan.fbx 직접 참조
```

호출 형태:

```csharp
GameObject visual = services.Prefabs.Create(
    PrefabId.UNITY_CHAN_MODEL,
    player.transform);
```

현재는 UnityChan 시각 모델만 Catalog 파이프라인을 사용한다.

다음 객체는 아직 `InGameEntryPoint`가 런타임에서 조립한다.

- 플레이어 Root GameObject
- `CharacterController`
- `OfflinePlayerController`
- `LocalFirstPersonVisibility`
- Camera Target
- `PlayerCameraController`

완성형 `PF_LocalPlayer`를 제작한 뒤 위 구성을 Prefab 내부로 옮기는 것이 다음 단계다.

## 6. PoolManager 구현

`PoolManager`는 씬별 `PoolScope`를 생성하고 추적하며, 실제 `ObjectPool`은 각 Scope가 소유한다.

```csharp
using PoolScope scope = services.Pools.CreateScope(SceneId.InGame);
```

### 자동 Pool 생성과 대여

```csharp
PoolableObject instance = scope.Rent(
    PrefabId.DAMAGE_TEXT,
    parent);
```

해당 ID의 Pool이 Scope에 없으면 최초 대여 시 자동으로 생성한다.

### 외부 복수 등록과 반납

```csharp
scope.Register(poolRegistrations);

bool returned = scope.Return(instance);
```

다른 Scope의 Pool이 소유한 인스턴스나 이미 반납된 인스턴스는 반납을 거부한다.
`PoolScope.Dispose()` 호출 시 Scope가 소유한 Pool과 모든 인스턴스를 제거한다.

## 7. AppServices 연결

`GameInstance`가 다음 항목을 SerializeField로 받는다.

```text
UIRoot
PrefabCatalog
```

`PrefabCatalog`는 프리팹 한 개가 아니라 여러 Entry를 보관하는 하나의 Catalog 에셋이다.

서비스 접근 API:

```csharp
GameInstance.Instance.Services.Assets
GameInstance.Instance.Services.Prefabs
GameInstance.Instance.Services.Pools
```

앱 종료 시 정리 순서:

```text
PoolManager.Dispose
    ↓ Pool Instance 제거

AssetManager.Dispose
    ↓ Catalog 참조 해제

UIManager.Clear
```

Pool Instance보다 원본 Asset 참조를 먼저 해제하지 않도록 구성했다.

## 8. InGame 명칭 통일

기존 아키텍처에 남아 있던 `LiriWorld` 명칭을 실제 씬 이름에 맞춰 `InGame`로 변경했다.

### 클래스

```text
LiriWorldEntryPoint       → InGameEntryPoint
LiriWorldContext          → InGameContext
LiriWorldSceneReferences  → InGameSceneReferences
LiriNavigationManager     → InGameNavigationManager
```

### 디렉터리

```text
Assets/Game/Features/LiriWorld
    ↓
Assets/Game/Features/InGame
```

### 씬 오브젝트

```text
LiriWorldEntryPoint
    ↓
InGameEntryPoint
```

스크립트 `.meta` GUID는 유지했으므로 `InGameScene`의 MonoBehaviour 연결은 그대로 보존된다.

관련 문서의 다음 표기도 함께 변경했다.

- `LiriWorld` → `InGame`
- `LIRI 월드` → `InGame`
- `20_LiriWorld` → `InGameScene`
- `Liri.LiriWorld` → `Liri.InGame`

프로젝트/assembly 공통 접두어인 `Liri.App`, `Liri.Core`, `Liri.Player` 등은 변경하지 않았다.

## 9. 현재 씬 흐름

설계 목표:

```text
StartScene
    ↓
LoadingScene
    ↓
InGameScene
```

현재 실제 흐름:

```text
StartScene
    ↓
InGameScene
```

현재 Build Settings에는 다음 씬만 등록되어 있다.

```text
StartScene
InGameScene
```

`LoadingScene`이 없기 때문에 `SceneFlowManager`가 경고를 출력하고 `InGameScene`을 직접 로드한다.

## 10. Unity 실행 문제 처리

Asset 검증을 위해 실행했던 headless Unity 배치 프로세스가 종료되지 않고 프로젝트 Lock을 점유한 문제가 있었다.

처리 내용:

- 남아 있던 headless Unity 프로세스 종료
- 충돌한 Licensing Client 종료
- Hub Licensing Client 재시작 확인
- `Temp/UnityLockfile` 제거

이 문제 이후 추가 BatchMode 검증은 실행하지 않았다.

## 11. 검증 결과

C# 빌드:

```text
경고 0개
오류 0개
```

추가 확인:

- `LiriWorld` 잔여 코드·경로 없음
- `InGameEntryPoint` 스크립트 GUID 유지
- `InGameScene`의 EntryPoint 연결 유지
- UnityChan 직접 `Resources.Load<GameObject>` 호출 제거
- Catalog에 UnityChan 모델 참조 등록

## 12. 남은 작업

### 우선순위 1: LocalPlayer Prefab

1. `PF_LocalPlayer` 제작
2. UnityChan 시각 모델을 Prefab 자식으로 배치
3. CharacterController와 Player 컴포넌트 연결
4. `LOCAL_PLAYER → PF_LocalPlayer` Catalog 등록
5. `InGameEntryPoint`의 런타임 조립 제거
6. `PrefabFactory.Create(PrefabId.LOCAL_PLAYER)`로 플레이어 생성

플레이어는 World당 하나이므로 Pool을 사용하지 않고 World 종료 시 파괴한다.

### 우선순위 2: LoadingScene

1. `LoadingScene.unity` 생성
2. `LoadingSceneEntryPoint`와 `UI_Loading` 연결
3. Build Settings에서 Start와 InGame 사이에 등록
4. `Start → Loading → InGame` 전환 검증

### 우선순위 3: Pool 동작 검증

1. `PF_DamageText` 제작
2. `DAMAGE_TEXT` Catalog 등록
3. 복수 Register 검증
4. 반복 Rent/Return 검증
5. PoolScope Dispose 자동 회수 검증

## 13. 관련 문서

- `Docs/ASSET_MANAGEMENT_IMPLEMENTATION.md`
- `Docs/PLAYER_CAMERA_RULES.md`
- `Docs/LIRI_PHASE1_CLASS_AND_DIRECTORY_STRUCTURE.md`
- `Docs/LIRI_FINAL_ARCHITECTURE.md`
