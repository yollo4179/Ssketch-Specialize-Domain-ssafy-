# 2. ASSET (모델 )

### 1. 에셋과 Prefab 구분(FBX를 하이러키에 넣고 → 프로젝트 뷰에 넣으면 프리팹이 됨)

```csharp
  UnityChan.fbx                    원본 3D Model
  UnityChanVisual.prefab           외형 조합
  UnityChanPlayer.prefab           실제 게임 오브젝트
```

1. Prefab 클릭하고, addComponent에서 Animator 추가 
2. Project창에서 우클릭하고 Create 생성하고 AnimatorController 클릭하고 프리팹에 추가

```csharp
원본 Model(FBX)
      ↓ Visual로 사용
  완성형 GameObject Prefab
      ↓ PrefabCatalog 등록 (Prefab으로 생성해 놓고  바인딩)
  ePrefabId로 조회 (enum임 enum에 정의해 놓고 catalogEntity로 등록해야함)
      ↓
  PrefabFactory.Create() 또는 PoolScope.Rent()
```

  

실제로 스폰하는 것은 UnityChanPlayer.prefab입니다

```csharp
UnityChanPlayer
  ├─ CharacterController
  ├─ OfflinePlayerController
  ├─ CharacterMotor
  └─ Visual
     └─ UnityChanVisual
        ├─ Animator
        ├─ SkinnedMeshRenderer
        └─ Model
        
        
        // 지양
  Instantiate(unityChanFbx);

  게임에서 필요한 컴포넌트까지 조립된 Prefab을 생성합니다.
# 프리팹 매니저를 만들어 놨으므로 맵에 생성할 수 있음.
  GameObject player =
      services.Prefabs.Create(ePrefabId.LOCAL_PLAYER); 
```

| **대상** | **생성 방법** | **제거 방법** |
| --- | --- | --- |
| **씬에 항상 존재하는 오브젝트** | Scene에 직접 배치 | Scene 종료 시 Unity가 제거 |
| **한 번 또는 드물게 생성** | `PrefabFactory.Create()` | 생성한 소유자가 `Destroy()` |
| **반복 생성되는 오브젝트** | `PoolScope.Rent()` | `PoolScope.Return()` |

> 
> 
> 
> ### 다음처럼 씬 구성 자체인 오브젝트입니다.
> 
> - 지형
> - 건물
> - 조명
> - SpawnPoint
> - Navigation Root
> - 고정 카메라
> 
> InGameScene
> ├─ Environment
> ├─ Lighting
> ├─ Navigation
> └─ SpawnPoints
> 
> 이런 오브젝트는 PrefabFactory로 매번 생성할 필요가 없습니다.
> 

### PrefabFactory 사용

생성 빈도가 낮고 수명이 명확한 오브젝트입니다.

- 로컬 플레이어
- 씬별 보스
- 특정 UI 화면
- 한 번 생성되는 상호작용 오브젝트

```csharp
GameObject player = services.Prefabs.Create(
      ePrefabId.LOCAL_PLAYER,
      playerRoot);//하이러키 뷰에서 관리할 루트(폴더 개념)

  위치까지 지정할 수 있습니다.

  GameObject player = services.Prefabs.Create(
      ePrefabId.LOCAL_PLAYER,
      spawnPoint.position,
      spawnPoint.rotation,
      playerRoot);
      
  
  
  생성한 쪽에서 제거합니다.
public class anything {
		  private GameObject _player;
		
		  private void CreatePlayer(AppServices services)
		  {
		      _player = services.Prefabs.Create(
		          ePrefabId.LOCAL_PLAYER,
		          _playerRoot);
		  }
		
		  private void OnDestroy()
		  {
		      if (_player != null)
		      {
		          Destroy(_player);
		          _player = null;
		      }
		  }
  
  }
```

### PoolScope 사용

다음처럼 반복적으로 생성되고 제거되는 오브젝트는 Pool을 사용합니다.

- 몬스터
- 총알
- 투사체
- 이펙트
- 데미지 텍스트
- 반복 등장하는 아이템

먼저 EntryPointer에서 씬 Scope에 Pool을 등록합니다.

```csharp
 AppServices
  └─ PoolManager                     앱 전체 Pool 시스템 관리
     └─ PoolScope(InGame)            InGame 씬의 Pool 묶음 관리
        ├─ ObjectPool<LOCAL_PLAYER>  Prefab별 인스턴스 관리
        └─ ObjectPool<DAMAGE_TEXT>
```

```csharp
 private PoolScope _poolScope;

  private void CreatePools(AppServices services)
  {
      _poolScope =
          services.Pools.CreateScope(eSceneId.InGame);

      _poolScope.Register(
          ePrefabId.DAMAGE_TEXT,
          initialCount: 10,
          expandCount: 5,
          maxRetainedCount: 30);
  }

  스폰:

  PoolableObject damageText =
      _poolScope.Rent(
          ePrefabId.DAMAGE_TEXT,
          damageTextRoot);

  damageText.transform.position = spawnPosition;

  반환:

  _poolScope.Return(damageText);

  Pool에서 빌린 객체는 직접 파괴하지 않습니다.

  // 금지
  Destroy(damageText.gameObject);

  // 올바른 방식
  _poolScope.Return(damageText);

  씬이 종료되면 Scope를 정리합니다.

  private void OnDestroy()
  {
      _poolScope?.Dispose();
      _poolScope = null;
  }
```

## 3. ePrefabId 규칙

모든 런타임 생성 Prefab은 문자열 경로 대신 ePrefabId를 사용합니다.

현재 위치:

/C:/Users/SSAFY/My project/Assets/Game/Core/IDs/ePrefabId.cs:1

```
public enum ePrefabId
{
		NONE = 0,
	  LOCAL_PLAYER = 100,
	
	  MAIN_MENU_VIEW = 200,
	  LOADING_VIEW = 201,
	
	  DAMAGE_TEXT = 300,
  }
```

ID 범위는 종류별로 구분합니다.

```csharp
0          예약값
100~199    캐릭터
200~299    UI (사실 이거는 풀링할 얘들만 정해두죠( 아이템 슬롯 같은 거 )
300~399    이펙트 및 표시 객체
400~499    몬스터
500~599    투사체
```

한 번 배포하거나 저장 데이터에 사용된 숫자는 변경하지 않습니다.

LOCAL_PLAYER = 100

순서가 바뀌더라도 숫자를 유지합니다.

## 4. PrefabCatalog 등록

(지금 씬의  엔트리 포인트에서 카탈로그를 생성하고 serialize를 통해서 영동해주고 있는데, 
Profile을 SO로 저장하고 씬마다 분리할 까 생각 중입니다. ) - 지금은 그냥 짬통임( 배틀 페이즈 하나밖에 없을 거라고 생각해서 )

새 Prefab을 추가하면 PrefabCatalog.asset에 다음 정보를 연결합니다.

Id:     LOCAL_PLAYER
Prefab: UnityChanPlayer.prefab

```csharp
흐름:
ePrefabId.LOCAL_PLAYER
↓
PrefabCatalog
↓
UnityChanPlayer.prefab
↓
AssetManager.GetPrefab()
↓
PrefabFactory.Create()
↓
런타임 인스턴스
```

Feature 코드에서 다음처럼 직접 경로를 사용하지 않습니다.

// 지양
Resources.Load<GameObject>(
"Prefabs/UnityChanPlayer");

대신 ID를 사용합니다.

services.Prefabs.Create(
ePrefabId.LOCAL_PLAYER);

현재 관련 파일:

- /C:/Users/SSAFY/My project/Assets/Game/Infrastructure/AssetManagement/Catalogs/PrefabCatalog.cs:8
- /C:/Users/SSAFY/My project/Assets/Game/Infrastructure/AssetManagement/AssetManager.cs:4
- /C:/Users/SSAFY/My project/Assets/Game/Infrastructure/AssetManagement/PrefabFactory.cs:5

### 4단계: EntryPoint에서 PoolScope 생성

```csharp
씬에 진입하면 EntryPoint.Start()에서 해당 씬의 Scope를 생성합니다.

private PoolScope _poolScope;

private void Start()
{
		AppServices services =
		GameInstance.Instance.Services;
		
		_poolScope = services.Pools.CreateScope(eSceneId.InGame); 
		//스코프는 씬 단위로 관리함,pools는 풀 매니저임
		
		실행 상태:
	  PoolManager
	  └─ PoolScope(InGame)
  
  
		 _poolScope.Register(
		      ePrefabId.DAMAGE_TEXT,
		      initialCount: 10,
		      expandCount: 5,
		      maxRetainedCount: 30); 
		      //최대 저장 개수 (쟁여둘 수 있는 개수는 30개만 허용,
		      //  가변적으로 생성 가능하지만 이 개수를 초과하면 나중에 할당 해제. 
					// 할당 관련작업 자체가 오버헤드( 유저모드 <-> 커널모드 context switch 빈번, 
					// gc가 한번씩 싹 정리해서 가끔씩 느려짐)
					
					
					
					 PoolManager
					  └─ PoolScope(InGame)
					     └─ ObjectPool<DAMAGE_TEXT>
					        └─ 사용 가능 인스턴스 10개
}

  
   PoolManager
  └─ PoolScope(InGame)
     └─ ObjectPool<DAMAGE_TEXT>
        └─ 사용 가능 인스턴스 10개
```

```csharp
[SerializeField]
private PoolRegistrationInfo[] _poolRegistrations;
_poolScope.Register(_poolRegistrations);// 구조체로 묶어서 전달하는 것도 오버로딩 해놨음..
```

### 6단계: Spawner 생성(이건 구현 안했음)

```csharp
Scope와 생성될 부모 Root를 Spawner에 전달합니다.

private DamageTextSpawner _damageTextSpawner;

private void CreateSpawner()
{
_damageTextSpawner = new DamageTextSpawner(
_poolScope,
_damageTextRoot);
}
```

## 전체 실행 순서

```csharp
 ## 전체 실행 순서

  [에디터 설정]

  ePrefabId.DAMAGE_TEXT 정의
  → DamageText.prefab 제작
  → PrefabCatalog 등록
  → InGameEntryPoint Pool 설정

  [씬 시작]

  InGameEntryPoint.Start()
  → AppServices.Pools 조회
  → CreateScope(InGame)
  → Register(DAMAGE_TEXT)
  → 초기 인스턴스 생성
  → DamageTextSpawner 생성

  [게임 실행]

  데미지 발생
  → DamageTextSpawner.Spawn()
  → PoolScope.Rent(DAMAGE_TEXT)
  → ObjectPool에서 인스턴스 대여
  → OnRent()
  → 위치 및 데미지 설정
  → 화면 표시

  [사용 종료]

  표시 애니메이션 완료
  → DamageTextSpawner.Despawn()
  → PoolScope.Return()
  → OnReturn()
  → 비활성화
  → Pool Queue 복귀

  [씬 종료]

  InGameEntryPoint.OnDestroy()
  → PoolScope.Dispose()
  → 모든 Pool과 인스턴스 정리
  → PoolManager 등록 해제
```