# Asset Management 구현 정리

> 작성일: 2026-08-24  
> 상태: 기반 코드 구현 및 C# 컴파일 검증 완료

## 1. 구현 목적

`UnityChanRPG`의 `ResourceManager`와 `PoolingManager`를 참고해 다음 기반 기능을 구현했다.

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

참조 프로젝트의 동작 흐름은 유지하되 다음 결합은 가져오지 않았다.

- `Managers.Resource`, `Managers.Pool` 같은 전역 접근
- Resources 문자열 경로를 Feature 코드에서 직접 사용하는 방식
- 프리팹 파일 이름을 Pool key로 사용하는 방식
- ResourceManager가 Load, Instantiate, Pool 분기를 모두 담당하는 구조

현재 프로젝트에서는 각 책임을 Catalog 조회, 생성, 재사용으로 분리한다.

## 2. 현재 구현 범위

### 포함

- 대문자 `PrefabId` enum
- `PrefabId`와 `GameObject`를 묶는 `PrefabCatalogEntry`
- ScriptableObject 기반 `PrefabCatalog`
- Catalog 접근을 담당하는 `AssetManager`
- `Object.Instantiate`를 담당하는 `PrefabFactory`
- 씬 Scope 생성과 추적을 담당하는 `PoolManager`
- 외부 복수 등록, 대여와 반납을 담당하는 `PoolScope`
- Scope 단위로 대여 인스턴스를 회수하는 `PoolScope`
- 인스턴스의 원본 ID, 소유 Pool, 대여 상태를 보관하는 `PoolableObject`
- `AppServices` 조립 및 종료 순서 연결

### 제외

- Addressables
- Resources 경로 기반 AssetLoader
- Asset Handle과 참조 횟수 캐시
- 원격 에셋 다운로드
- 완성된 `PF_LocalPlayer` 등 게임 소유 Prefab 제작

현재 Prefab은 `PrefabCatalog.asset`에서 `GameObject`를 직접 참조한다.

## 3. 디렉터리 구조

```text
Assets/Game/
├─ Core/
│  └─ IDs/
│     └─ PrefabId.cs
│
└─ Infrastructure/
   └─ AssetManagement/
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

기존 `Infrastructure/Assets`와 `Infrastructure/Pooling`의 빈 스텁은 위 디렉터리로 통합했다.

## 4. PrefabId 규칙

`PrefabId`는 생문자열 대신 사용하는 고정 enum key다.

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

규칙은 다음과 같다.

- enum 이름은 대문자 스네이크 케이스를 사용한다.
- `NONE`은 미지정 상태이며 조회나 Pool 생성에 사용할 수 없다.
- Unity 직렬화 안정성을 위해 숫자를 명시적으로 할당한다.
- 기존 enum 값의 숫자를 변경하거나 재사용하지 않는다.
- 프리팹 파일명이나 경로를 ID로 사용하지 않는다.

## 5. PrefabCatalogEntry와 PrefabCatalog

`PrefabCatalogEntry`는 Inspector에서 하나의 매핑을 표현한다.

```text
PrefabId + GameObject
```

예시:

```text
UNITY_CHAN_MODEL → ThirdParty UnityChan unitychan.fbx
LOCAL_PLAYER     → PF_LocalPlayer.prefab (후속 작업)
MAIN_MENU_VIEW → PF_MainMenuView.prefab
LOADING_VIEW   → PF_LoadingView.prefab
DAMAGE_TEXT    → PF_DamageText.prefab
```

`PrefabCatalog`는 직렬화된 Entry 목록을 최초 조회 시 Dictionary로 변환한다.

다음 잘못된 설정은 조회 시 예외로 처리한다.

- null Entry
- `PrefabId.NONE`
- null Prefab
- 중복된 PrefabId
- 등록되지 않은 PrefabId 조회

현재 Catalog 에셋 위치는 다음과 같다.

```text
Assets/Game/Infrastructure/AssetManagement/Catalogs/PrefabCatalog.asset
```

Catalog 에셋은 `StartScene`의 `GameInstance`에 연결되어 있으며 현재 다음 Entry가 등록되어 있다.

```text
UNITY_CHAN_MODEL → Assets/ThirdParty/UnityChan/Resources/UnityChan/Models/unitychan.fbx
```

`AssetManager` 생성 시 Catalog 전체 Entry를 Dictionary에 등록하고 설정 오류를 즉시 검증한다.

## 6. 클래스별 책임

### AssetManager

`AssetManager`는 앱에서 사용하는 에셋 조회 진입점이다.

```csharp
GameObject prefab = assetManager.GetPrefab(PrefabId.LOCAL_PLAYER);
```

현재는 `PrefabCatalog`를 통해 직접 참조된 Prefab을 반환한다. `Dispose` 이후 접근하면 `ObjectDisposedException`을 발생시킨다.

### PrefabFactory

`PrefabFactory`는 Prefab 조회 결과를 이용해 인스턴스를 생성한다.

```csharp
GameObject player = prefabFactory.Create(
    PrefabId.LOCAL_PLAYER,
    spawnPoint);
```

지원하는 생성 방식:

- Parent와 `worldPositionStays` 지정
- Position, Rotation, Parent 지정

생성된 인스턴스 이름에서는 `(Clone)`을 제거하고 원본 Prefab 이름을 사용한다.

### PoolableObject

Pool에 등록된 인스턴스가 다음 상태를 보관한다.

- 원본 `PrefabId`
- 소유 `ObjectPool`
- 현재 대여 여부

상속 클래스는 다음 콜백을 재정의할 수 있다.

```csharp
protected override void OnRent()
{
    // 대여될 때 상태 초기화
}

protected override void OnReturn()
{
    // 반납될 때 이벤트와 임시 상태 정리
}
```

Prefab에 `PoolableObject`가 없으면 Pool 최초 생성 시 자동으로 추가한다.

### ObjectPool

각 `PrefabId`마다 하나의 내부 Pool을 관리한다.

```text
Pool_DAMAGE_TEXT
├─ 비활성 인스턴스
├─ 비활성 인스턴스
└─ ...
```

주요 동작:

- 비활성 Queue에서 인스턴스 재사용
- Queue가 비어 있으면 `PrefabFactory`로 추가 생성
- 대여 시 Parent 설정 및 Local Transform 초기화
- 반납 시 비활성화하고 Pool Root로 이동
- 최대 보관 수 초과 시 인스턴스 제거
- 중복 반납과 다른 Pool로의 잘못된 반납 거부

`ObjectPool`은 `PoolScope` 내부 구현이므로 외부에 공개하지 않는다.

### PoolManager

씬별 `PoolScope`의 생성과 수명을 추적하는 앱 전역 진입점이다. 실제 `ObjectPool`은 `PoolManager`가 아니라 각 `PoolScope`가 소유한다.

#### 씬 Scope 생성

```csharp
PoolScope inGamePool = services.Pools.CreateScope(SceneId.InGame);
```

동일한 `SceneId`의 Scope는 동시에 하나만 생성할 수 있다. 씬 EntryPoint가 Scope를 소유하고 `OnDestroy`에서 Dispose한다.

### PoolScope

씬 수명 동안 사용할 `ObjectPool` 컨테이너들을 소유한다.

```csharp
PoolableObject damageText = inGamePool.Rent(
    PrefabId.DAMAGE_TEXT,
    parent);
```

등록되지 않은 ID를 처음 대여하면 Scope 내부에 초기 크기 0, 기본 최대 보관 수 32인 `ObjectPool`을 자동 생성한다.

#### 반납

```csharp
bool returned = inGamePool.Return(damageText);
```

`GameObject`와 `PoolableObject`를 모두 반납할 수 있다. 다음 경우에는 `false`를 반환한다.

- null 인스턴스
- `PoolableObject`가 없는 인스턴스
- 해당 Scope의 ObjectPool이 소유하지 않은 인스턴스
- 이미 반납된 인스턴스

#### 외부 복수 등록

```csharp
inGamePool.Register(poolRegistrations);
```

`poolRegistrations`는 Scene EntryPoint의 Inspector에서 설정한다. 배열 전체를 검증하며 중복 ID나 잘못된 개수가 있으면 등록 전에 예외가 발생한다.

`PoolScope.Dispose()`가 호출되면 Scope가 소유한 모든 `ObjectPool`과 대여/보관 중인 인스턴스를 제거한다.

World Context에서 사용할 때는 Scope를 필드로 소유하고 World 종료 시 Dispose한다.

```csharp
public sealed class ExampleWorldContext : IDisposable
{
    private readonly PoolScope _poolScope;

    public ExampleWorldContext(PoolManager poolManager)
    {
        _poolScope = poolManager.CreateScope(SceneId.InGame);
    }

    public void Dispose()
    {
        _poolScope.Dispose();
    }
}
```

## 7. AppServices 연결

`GameInstance`가 다음 직렬화 참조를 가진다.

```text
UIRoot
PrefabCatalog
```

`AppCompositionRoot`의 생성 순서는 다음과 같다.

```text
PrefabCatalog
    ↓
AssetManager
    ↓
PrefabFactory
    ↓
PoolManager
```

생성된 서비스는 다음 API로 접근한다.

```csharp
GameInstance.Instance.Services.Assets
GameInstance.Instance.Services.Prefabs
GameInstance.Instance.Services.Pools
```

앱 종료 시 정리 순서는 다음과 같다.

```text
PoolManager.Dispose
    ↓ 모든 Instance 제거

AssetManager.Dispose
    ↓ Catalog 참조 해제

UIManager.Clear
```

Pool Instance보다 원본 Asset 참조를 먼저 해제하지 않는 규칙을 적용했다.

## 8. UnityChanRPG에서 참고한 부분

참조 파일:

```text
C:/Users/SSAFY/Desktop/UnityChanRPG/
Assets/04.Scripts/Managers/ResourceManager/ResourceManager.cs

C:/Users/SSAFY/Desktop/UnityChanRPG/
Assets/04.Scripts/Managers/PoolingManager/PoolingManager.cs

C:/Users/SSAFY/Desktop/UnityChanRPG/
Assets/04.Scripts/Managers/PoolingManager/Poolable.cs
```

가져온 개념:

- 최초 요청 시 Pool 자동 생성
- 비활성 Queue를 통한 인스턴스 재사용
- Pool별 Root 구성
- 대여 시 활성화, 반납 시 비활성화
- 대여 시 상태 초기화 콜백
- 초기 Pool 크기 지정

변경한 부분:

| UnityChanRPG | 현재 구현 |
|---|---|
| 문자열 Resources 경로 | `PrefabId` enum |
| Prefab 이름을 Pool key로 사용 | `PrefabId`를 Pool key로 사용 |
| `Managers.Resource` 전역 접근 | 생성자 주입과 `AppServices` |
| ResourceManager에서 Instantiate와 Pool 분기 | `AssetManager`, `PrefabFactory`, `PoolManager` 분리 |
| `_nowUsing` 공개 필드 | `IsRented` 읽기 전용 상태 |
| 등록되지 않은 반납 객체 파괴 | 잘못된 반납은 `false` 반환 |
| 전체 Pool 일괄 Clear | `PoolScope` 단위 회수 + 전체 Dispose |

## 9. 검증 결과

C# 프로젝트 빌드 결과:

```text
경고 0개
오류 0개
```

Unity Assembly Reload 로그에서도 다음 상태를 확인했다.

```text
LogAssemblyErrors (0ms)
Mono: successfully reloaded assembly
```

Unity 배치 검증 프로세스는 코드 오류가 아니라 로컬 Licensing Client 및 Package Manager IPC 문제로 정상 종료되지 않았다. 현재 프로젝트 진입 문제를 해결하기 전까지 추가 BatchMode 검증은 실행하지 않는다.

## 10. 다음 작업

### 필수

1. UnityChan 모델을 포함한 완성형 `PF_LocalPlayer` 제작
2. `LOCAL_PLAYER → PF_LocalPlayer` Entry 등록
3. 플레이어 생성 대상을 `UNITY_CHAN_MODEL`에서 `LOCAL_PLAYER`로 교체
4. `PoolScope.Register/Rent/Return` 반복 검증
5. `PoolScope.Dispose` 자동 회수 검증

### 권장 테스트 대상

```text
DAMAGE_TEXT
```

여러 개가 반복 생성되고 수명이 짧아 Pool 재사용 검증에 적합하다.

`LOCAL_PLAYER`는 World당 하나이므로 현재 단계에서는 Pool보다 `PrefabFactory.Create` 후 World 종료 시 `Destroy`하는 편이 수명이 명확하다.

### 후순위

- Addressables 도입 시 `Loading/IAssetLoader` 추가
- Asset Handle 참조 횟수와 Release 정책 추가
- UI Atlas와 Audio Catalog 확장
- Pool별 통계와 디버그 Inspector
- EditMode 및 PlayMode 자동화 테스트

## 11. UnityChan 모델 파이프라인 적용 상태

기존 `InGameEntryPoint`의 하드코딩된 Resources 경로와 `Resources.Load<GameObject>` 호출을 제거했다.

현재 모델 생성 흐름은 다음과 같다.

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

현재는 플레이어 루트, `CharacterController`, 카메라 Target과 Controller를 런타임에서 조립하고 UnityChan 시각 모델만 새 파이프라인으로 생성한다. 완성형 `PF_LocalPlayer`를 제작하면 런타임 조립도 Prefab 내부로 이전한다.

## 12. 사용 규칙 요약

- Feature 코드에서 Resources 경로 문자열을 사용하지 않는다.
- Prefab은 `PrefabId`와 `PrefabCatalog`로 조회한다.
- 일반 생성은 `PrefabFactory`를 사용한다.
- 반복 생성 객체만 `PoolManager`를 사용한다.
- World에서 대여한 객체는 `PoolScope`로 수명을 묶는다.
- Pool key로 GameObject 이름을 사용하지 않는다.
- `PrefabId.NONE`을 실제 ID로 사용하지 않는다.
- Pool을 제거하기 전에 모든 대여 Instance를 회수한다.
- Asset 참조는 Pool Instance보다 나중에 해제한다.
