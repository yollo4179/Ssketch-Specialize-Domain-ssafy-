# 서드파티 에셋 정책

> 작성일: 2026-08-27

## 규칙

1. **원본(Asset Store 등에서 받은) 팩은 통째로 git에 올리지 않습니다.** 용량이 크고
   (팩 1개당 수백MB~1GB대), 라이선스도 받은 계정에 귀속되는 경우가 많아 그대로 공유하면
   문제가 됩니다.
2. **실제로 프로젝트에서 참조하는 파일만** 골라서 `Assets/ThirdPartyUsed/<팩 이름>/...`
   (원본과 같은 하위 경로 구조 유지)로 옮기고, 이 폴더만 git에 커밋합니다.
3. `Assets/ThirdParty/<팩 이름>/` 자체(원본 전체)는 `.gitignore`에 등록되어 있습니다 —
   로컬에만 존재하고 커밋되지 않습니다. 팩을 실제로 써보려면 각자 Asset Store에서
   받아서 이 경로(`Assets/ThirdParty/<팩 이름>/`)에 그대로 임포트하면 됩니다.
   - 예외: `Assets/ThirdParty/UnityChan`, `Photon`, `ImportedAssets`는 무료/재배포
     허용 라이선스라 원본 그대로 이미 커밋되어 있습니다. 이 세 개는 `.gitignore`
     대상이 아닙니다.

## 새로 에셋을 골라 쓰기 시작할 때 (재추출 절차)

`Assets/ThirdParty/<팩>/`에서 새 프리팹을 골라 `PrefabCatalog`에 등록했다면, 그 프리팹과
의존성 전체를 `Assets/ThirdPartyUsed/`로 옮겨야 git에 실제로 올라갑니다. Unity 에디터에서
(또는 Unity MCP `execute_code`로) 아래 순서로 진행합니다.

```csharp
// 1. 새로 쓰기 시작한 프리팹 경로(들)을 모은다.
string[] newRootPaths = { "Assets/ThirdParty/<팩>/.../NewPrefab.prefab" };

// 2. 재귀적으로 의존성 전체(메쉬/머티리얼/텍스처/애니메이션 등)를 구한다.
string[] deps = UnityEditor.AssetDatabase.GetDependencies(newRootPaths, true);

// 3. Assets/ThirdParty/ 밑에 있는(=아직 안 옮겨진) 의존성만 골라
//    Assets/ThirdPartyUsed/로 AssetDatabase.MoveAsset (경로 그대로 미러링, 폴더는
//    미리 CreateFolder로 만들어야 함). UnityChan은 이미 커밋되어 있으니 제외.
//    raw 파일 복사/이동이 아니라 반드시 AssetDatabase.MoveAsset을 써야 GUID가
//    유지되어 PrefabCatalog 참조가 안 깨진다.
```

이미 이런 식으로 폴리퍼펙트(산/나무/바위/펜스 14종), Suriyun 고래(25종), Suriyun
Pspsps Cat(10종 + 공용 애니메이터 컨트롤러), Hovl Studio Toon Projectiles(머즐 플래시/
히트/발사체 트레일 각 1종 + 공용 셰이더·머티리얼·텍스처 26개 파일)를 옮겨서
`Assets/ThirdPartyUsed/`가 커졌습니다(원본 팩 전체 합은 수 GB대) — 이 절차를 그대로
반복하면 됩니다.

## 원본 프리팹 자체를 고쳐야 하는 경우

가끔 벤더 프리팹이 프로젝트에서 바로 못 쓰는 상태로 올 때가 있다(예: Pspsps Cat
프리팹들은 애니메이터 컨트롤러가 아예 연결 안 되어 있었음). 이럴 땐 원본
`Assets/ThirdParty/<팩>/...` 프리팹 자산에 그 설정만 한 번 채워 넣고(예:
`animator.runtimeAnimatorController = ...; EditorUtility.SetDirty(prefab);
AssetDatabase.SaveAssets();`), 그 다음에 재추출 절차(위)를 돌린다. 룩·동작을 바꾸는 게
아니라 팩이 원래 기대하는 통합 작업을 대신 해주는 것뿐이라 이 정도는 원본을 고쳐도 된다
— 새 동작(배회 등)은 항상 런타임에 별도 컴포넌트를 붙이는 쪽(WhaleBootstrap/
CatBootstrap 참고)을 우선한다.

**중요 — Animator.applyRootMotion 확인.** 벤더 캐릭터 프리팹 중엔 `applyRootMotion`이
기본값 `true`로 되어 있는 경우가 있다(Pspsps Cat이 그랬음) — 이 상태에서 Rigidbody로
아무리 속도를 줘도 매 프레임 애니메이터가 그 자리로 되돌려버려서 "제자리에서 미끄러지듯
멈추는" 것처럼 보이는 버그가 난다(겉보기엔 물리/마찰 문제처럼 보여서 헷갈리기 쉽다).
새로 배회시킬 캐릭터를 붙일 땐 항상 `Awake()`에서 `animator.applyRootMotion = false`를
직접 꺼야 한다 — `OfflinePlayerController`가 플레이어에게 하는 것과 같은 이유.

## 작업 후 항상 검증

1. `PrefabCatalog.asset`을 열어(또는 SerializedObject로) 참조가 null이 된 항목이 없는지
   확인.
2. Unity MCP로 컴파일 에러 확인 (`refresh_unity` → `read_console`).
3. Play Mode에 진입해 실제로 화면이 깨지지 않았는지(마젠타/누락 오브젝트) 스크린샷으로
   확인.
4. 움직이는 캐릭터라면 **실시간으로(수동 Physics.Simulate 아님)** 몇 초 이상 재생해
   실제로 이동/애니메이션 전환이 되는지 확인 — 에디터 포커스가 없으면 `Time.time`이
   멈춰서 수동 시뮬레이션 결과가 오해를 부를 수 있다.

## 아직 안 쓰는 팩

- `Assets/ThirdParty/Synty/` (POLYGON Meadow Forest 등) — 현재 카탈로그에 등록된 게
  하나도 없음. 실제로 쓰기 시작하면 위 재추출 절차를 그대로 적용할 것.
- `Assets/ThirdParty/Cute Humanoid Animals/` — 마찬가지로 아직 미사용.
- `Assets/ThirdParty/ARTnGAME/` (Sky Master ULTIMATE + Common Tools + GI PROXY, 3.0GB)
  — 하늘/날씨/구름 팩. 임포트만 해둔 상태로 씬·프리팹·스크립트 어디에서도 참조 0건
  (GUID 2,970개 전수 대조 확인, 2026-08-28). 원래 `Assets/ARTnGAME/`에 바로 풀려
  있던 것을 규칙대로 `Assets/ThirdParty/` 밑으로 옮기고 `.gitignore`에 등록했습니다.

  **⚠ 현재 받아둔 건 Built-in(Standard) 파이프라인 버전이라 이 프로젝트(URP 17.3.0 /
  Unity 6000.3.22f1)에서는 그대로 못 씁니다.** 팩 안 셰이더 145개 중 URP를 선언한
  (`UniversalPipeline`) 셰이더는 0개, Built-in `CGPROGRAM` 방식이 140개 — 데모 씬을
  열면 하늘·구름·물이 전부 마젠타로 나옵니다. 팩 루트의
  `READ ME FIRST - SETUP GUIDES.txt` 첫 줄에도 Standard Pipeline 버전이라고 명시되어
  있고, URP/HDRP 버전은 아직 베타라 스토어에 포함되지 않습니다 — 퍼블리셔
  (ARTnGAME, artengames@gmail.com 또는 Discord)에게 **구매 인보이스 PDF를 첨부해
  PM으로 요청하면 Google Drive 링크로** 따로 받는 구조입니다.

  따라서 실제로 쓰기로 하면 순서는 (1) URP 빌드를 퍼블리셔에게서 받고, (2) 지금의
  Built-in 버전은 통째로 지운 뒤 URP 버전을 같은 경로에 임포트하고, (3) 그 다음에야
  위의 재추출 절차(`GetDependencies` → `MoveAsset`)로 `ThirdPartyUsed/`에 옮기는
  것입니다. 지금 버전을 상대로 재추출을 돌리면 안 됩니다.

  팩 구조 읽는 법(버전 폴더가 여러 개지만 별개 팩이 아니라 한 에셋의 버전 누적임):
  진입점은 `SkyMaster/PREFABS/`의 완성 프리팹 12개 중 최신 하나뿐이고
  (`SKY MASTER v6.0 Prefab - Fly Through Clouds - Smooth Sun - Water - Manual Setup -
  Weather Map`, 기존 카메라를 유지해야 하면 `v4.9 ... Automatic Setup`),
  `Assets/Version *`·`Scripts/V*`는 버전별 리소스 누적이라 직접 열 일이 없습니다.
  `DEMOS/`(씬 262개)와 `EXTRA SM DEMOS AND ASSETS/`는 README NOTE 9에 따라 통째로
  삭제 가능합니다 — 용량을 줄이려면 URP 버전 임포트 후 이 두 폴더부터 지우면 됩니다.

  팩 안에 `Simple360Render.Runtime.asmdef`가 하나 들어 있으니, 나중에 실제로 쓸 때
  어셈블리 참조가 필요한지 같이 확인할 것.

  **팩이 자기 폴더 밖에 남기는 것 2가지** (2026-08-28 이동 후 확인):
  - `Assets/StreamingAssets/Textures/*.raw` — 대기 산란 룩업 테이블 3개.
    `.gitignore`에 함께 등록했습니다.
  - `ProjectSettings.asset`의 `scriptingDefineSymbols`에 `CROSS_PLATFORM_INPUT`,
    `MOBILE_INPUT`이 추가됩니다(팩에 딸린 구형 Standard Assets CrossPlatformInput 때문).
    팩이 로컬 전용이므로 **이 변경은 커밋하지 않습니다.** 팩을 지우면 되돌리면 됩니다.
- `Assets/ThirdParty/VFXPACK_IMPACT_WALLCOEUR_FreeVersion/`는 Classic_03/04 2종만 골라
  쓰고 있습니다(아래 "사용 중" 절 참고) — 나머지 15개 프리팹(Arcade/Blood/Poison/
  Critical/Impact_1.1.0 계열)은 아직 미사용. 82개 머티리얼 전체는 이미
  `Mobile/Particles/Additive`/`Alpha Blended`(Built-in RP)에서
  `Universal Render Pipeline/Particles/Unlit`로 변환·검증까지 끝난 상태라, 나머지도
  바로 재추출 절차만 적용하면 됩니다.

## 사용 중 — VFX Impact 무료판 (Wallcoeur)

`Assets/ThirdParty/VFXPACK_IMPACT_WALLCOEUR_FreeVersion/` 중 `VFX_Classic_03`(코믹풍
BOOM 섬광)와 `VFX_Classic_04`(스파이크 링) 2종만 골라 씁니다.

- `FX_VFXIMPACT_EXPLOSION_CORE` → `VFX_Classic_03.prefab`
- `FX_VFXIMPACT_EXPLOSION_RING` → `VFX_Classic_04.prefab`

`RocketProjectile.Explode()`/`NukeStrike.Detonate()`의 유일한 폭발 비주얼입니다 —
원래 있던 절차적 `ExplosionEffect`(프리미티브로 조립한 화염구/파편/충격파/그을음, 실제로는
회색에 가까운 불투명 구체로 보여서 "에셋 이펙트가 안 보인다"는 피드백을 받았음)를
완전히 삭제하고 이걸로 대체했습니다. 카메라 흔들림/폭발음은 `ExplosionEffect`가
내부에서 해주던 것을 `RocketProjectile`이 `CameraShake`/`ExplosionAudio` 직접 호출로
재현합니다(`NukeStrike`는 원래 자체적으로도 호출하고 있어 그대로 둠).
`PooledParticleEffect.Spawn(..., scale)`에 폭발 반경 비례 스케일(`coreScale =
radius/1.6`, `ringScale = radius/1.1`)을 넘겨 로켓(반경 4.5m)과 핵(반경 40m)에 크기만
다르게 재사용합니다 — 처음엔 반경/3, /2.2로 작게 넣었다가 기존 화염구에 완전히 가려져
안 보였던 시행착오 끝에 이 배율로 정착했습니다.

`ExplosionEffect.cs`와 그 전용 프리팹(`PF_FxSpark`/`PF_FxCube`/`PF_FxRing`), 관련
`ePrefabId`(`FX_SPARK`/`FX_CUBE`/`FX_RING`)와 풀 등록은 더 이상 참조하는 곳이 없어
함께 삭제했습니다. `FX_TRACER`(302)는 `HitscanGun`이 여전히 쓰므로 유지.

## 사용 중 — Hovl Studio Toon Projectiles

`Assets/ThirdParty/Hovl Studio/` (머즐 플래시 15종, 히트 이펙트 15종, 발사체 15종 +
로직 포함 버전, 56MB) 중 순수 비주얼(로직 없는) 버전 3종만 골라 씁니다. 나머지
12+12+12개(로직 포함 발사체 포함)는 미사용 — 필요해지면 위 재추출 절차로 추가.

- `FX_HOVL_MUZZLE` → `Flash 1.prefab` — `HitscanGun.SpawnMuzzleFlash`(총구 화염, 발사
  방향으로 회전).
- `FX_HOVL_HIT` → `Hit 1.prefab` — `HitscanGun.SpawnImpact`(피격 지점, 노멀 방향),
  `PickupStunWeapon.CreateHitFlash`(테이저/클럽 근접 타격), `RocketProjectile.Explode`/
  `NukeStrike.Detonate`(폭발 지점의 추가 임팩트 — 각각의 절차적 `ExplosionEffect`에
  얹는 보조 효과).
- `FX_HOVL_PROJECTILE_TRAIL` → `Projectile 7 fire.prefab` — `PF_Rocket.prefab`에
  `HovlTrail` 자식으로 미리 박아 둔 순수 비주얼 트레일(로켓 자체의 이동/충돌 로직은
  기존 `RocketProjectile`이 그대로 담당, 이 프리팹의 `HS_ProjectileMover` 등 로직
  컴포넌트는 쓰지 않음).

셋 다 `PooledParticleEffect.Spawn(poolScope, id, position, rotation, lifetime)` 한 줄로
대여 → 재생 → 수명 종료 시 자동 반환됩니다. 풀 등록은 `CombatSliceBootstrap.RegisterPools`
(각 6~20개 규모, 로켓과 비슷한 저빈도인 트레일은 2~6개로 작게).
