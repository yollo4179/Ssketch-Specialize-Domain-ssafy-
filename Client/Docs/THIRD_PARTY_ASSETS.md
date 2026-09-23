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

```csharp
// 4. 반출한 것을 Docs/THIRD_PARTY_USED_LIST.md 표에 한 줄 추가한다.
//    그 문서가 "저장소에 실제로 들어 있는 서드파티 파일" 목록이다 — 여기 없으면
//    다른 사람 PC에서는 그 에셋이 아예 없는 것과 같으므로, 반출과 문서화를 같이 한다.
```

**폴더는 `StartAssetEditing()` 배치 바깥에서 먼저 만든다.** 파일이 많을 때
`AssetDatabase.StartAssetEditing()`으로 묶는 것이 빠르지만, **그 안에서 `CreateFolder`를
부르면 에셋 DB에 등록되지 않아** 바로 뒤의 `IsValidFolder`가 계속 `false`를 돌려준다.
그러면 "없으니 또 만들자"가 반복되어 `Materials 1`·`Materials 2`처럼 **빈 중복 폴더가
쌓인다**(2026-09-23 기절 별 반출에서 실제로 여섯 개가 생겼다). 순서는 이렇다:

1. 목적지 폴더를 전부 `CreateFolder`로 만든다 (배치 밖)
2. `StartAssetEditing()` → `MoveAsset` 반복 → `StopAssetEditing()`
3. `Refresh()`

이미 중복 폴더를 만들었다면 **비어 있는지 확인하고 `.meta`까지 함께** 지운다.

```bash
# 5. 폴더 .meta까지 담겼는지 확인한다. MoveAsset이 만든 새 폴더마다 Unity가 .meta를
#    찍는데, 이것이 커밋에서 빠지면 다른 PC에서 Unity가 폴더 GUID를 새로 만들어
#    사람마다 다른 .meta가 생기고 그때마다 잔 diff가 난다.
git status --porcelain Client/Assets/ThirdPartyUsed/ | grep '\.meta$'
```

파일의 `.meta`는 눈에 띄지만 **폴더의 `.meta`는 빠뜨리기 쉽습니다.** 2026-09-23
PolygonParticleFX 반출에서 실제로 넷(`PolygonParticleFX.meta`·`Prefabs.meta`·
`Models.meta`·`Materials.meta`)이 빠져 MR !346으로 따로 보완했습니다. 기존 반출 팩
(`PolygonAncientEmpire`·`PolygonNature` 등)은 모두 폴더 `.meta`를 담고 있으므로,
새 팩만 빠지면 그 팩에서만 증상이 납니다.

**반출한 목록은 [THIRD_PARTY_USED_LIST.md](THIRD_PARTY_USED_LIST.md)에 제목·카테고리·
카탈로그 ID와 함께 정리되어 있습니다.** 새로 고를 때마다 그 표를 갱신하세요.

이미 이런 식으로 폴리퍼펙트(산/나무/바위/펜스 14종 + 이젤 3종), Suriyun 고래(25종), Suriyun
Pspsps Cat(10종 + 공용 애니메이터 컨트롤러), Hovl Studio Toon Projectiles(머즐 플래시/
히트/발사체 트레일 각 1종 + 공용 셰이더·머티리얼·텍스처 26개 파일)를 옮겨서
`Assets/ThirdPartyUsed/`가 커졌습니다(원본 팩 전체 합은 수 GB대) — 이 절차를 그대로
반복하면 됩니다.

## Asset Store 기본 경로로 임포트된 팩을 ThirdParty/로 옮기기

Asset Store에서 임포트하면 팩은 대부분 `Assets/<팩 이름>/`(최상위)에 풀립니다. 규칙 3에
맞추려면 `Assets/ThirdParty/<팩 이름>/`로 내려야 하는데, **탐색기에서 폴더를 끌어 옮기면
안 됩니다** — `.meta`와 GUID 관계가 깨져서 그 팩을 참조하던 프리팹·씬이 전부 끊깁니다.

이 이동을 대신 해주는 에디터 도구가 있습니다:
`Assets/Game/Tools/Editor/ThirdPartyPackRelocator.cs`

- `Tools > Third Party > 1. 이동 계획 검사 (Dry Run)` — `ValidateMoveAsset`으로 계획만
  검사하고 콘솔에 결과를 찍습니다. 실패 0건인지 먼저 확인합니다.
- `Tools > Third Party > 2. ThirdParty 아래로 이동 실행` — `AssetDatabase.MoveAsset`으로
  실제 이동. GUID가 유지되므로 참조가 안 깨집니다. 이동 후 비어서 남는 상위 폴더는
  비었을 때만 지웁니다.

새 팩을 옮길 땐 파일 맨 위 `Moves` 배열에 `(From, To)`를 추가하면 됩니다. **목적지 폴더가
이미 존재하면 `MoveAsset`이 실패**하므로, `ThirdParty/Synty/`처럼 같은 이름 폴더가 이미
있는 경우엔 서브팩 단위로 쪼개서 넣습니다(기존 항목들이 그 예시입니다).

이동한 뒤에는 `.gitignore`의 `/Assets/ThirdParty/<팩 이름>/`과 `.meta` 두 줄을 꼭 추가하고
(안 하면 수십만 파일이 untracked로 올라옵니다), 최상위 경로 항목은 재임포트 방어용으로
남겨둡니다 — Asset Store에서 다시 받으면 또 최상위로 풀리기 때문입니다.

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

## 어느 팩에서 고를지

고르는 방법과 **자연 환경은 Synty에서 고른다**는 결정은
[ASSET_SELECTION.md](ASSET_SELECTION.md) 0절에 있습니다. 여기(정책 문서)는 고른 뒤의
반입 절차만 다룹니다.

## 아직 안 쓰는 팩

- `Assets/ThirdParty/Synty/` — POLYGON 팩 모음. 카탈로그에 등록된 게 하나도 없음.
  2026-09-02에 Asset Store 기본 경로(`Assets/Synty/`)에 풀려 있던 서브팩 4종
  (`PolygonAncientEmpire` 230MB, `PolygonNature` 80MB, `PolygonParticleFX` 53MB,
  `PolygonNatureBiomes/PNB_Tropical_Jungle` 333MB)을 위 이동 도구로 내렸습니다.
  기존에 있던 `PNB_Core`/`PolygonGeneric`/`PNB_Meadow_Forest`/`SyntyPackageHelper`와
  같은 트리로 합쳐졌습니다. 실제로 쓰기 시작하면 위 재추출 절차를 그대로 적용할 것.

  **팩이 자기 폴더 밖에 남기는 것** — Synty 데모 씬들이 구형 Post Processing Stack v2를
  참조해서, 임포트 과정에 `com.unity.postprocessing` 3.5.4가 `Packages/manifest.json`에
  들어오고 `ProjectSettings.asset`의 `scriptingDefineSymbols`에 모든 플랫폼으로
  `UNITY_POST_PROCESSING_STACK_V2`가 박혔습니다. 이 프로젝트는 URP(Volume 시스템)이고
  `Assets/Game`·`ThirdPartyUsed` 어디에서도 PPv2를 안 씁니다 — 즉 **로컬 전용 팩의
  부작용일 뿐이므로 ARTnGAME 때와 같이 이 두 변경은 커밋하지 않습니다.**
- `Assets/ThirdParty/ithappy/` (44MB) — 미사용. 같은 날 같은 방식으로 이동.
- `Assets/ThirdParty/Town Music Pack Volume 2/` (218MB) — 배경음 팩, 미사용. 같은 날
  같은 방식으로 이동.
- `Assets/ThirdParty/Cute Humanoid Animals/` — 마찬가지로 아직 미사용.
- `Assets/ThirdParty/Ultimate Game Music Collection/` (wav 505개, 5.1GB) — 배경음 팩.
  2026-09-17 에 Asset Store 기본 경로(`Assets/Ultimate Game Music Collection/`)에 풀려
  있던 것을 위 이동 도구로 내렸고, **같은 날 7곡을 반출해 쓰기 시작했습니다**(아래
  "사용 중 — Ultimate Game Music Collection" 절). 나머지 498곡은 미사용입니다.
  오디오 클립만 들어 있어 `Packages/manifest.json` · `ProjectSettings.asset` 에 남기는
  부작용이 없습니다. 갈래별 구성과 파일명 규칙은
  [THIRD_PARTY_ASSET_LIST.md](THIRD_PARTY_ASSET_LIST.md) 의 같은 항목에 있습니다.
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

## 사용 중 — Ultimate Game Music Collection (배경음악)

**음악은 예외적으로 `MoveAsset`이 아니라 `.ogg` 변환으로 반출합니다.** `.wav` 는 LFS
대상이 아니라서(루트 `.gitattributes` 는 tga/fbx/psd/ai, `Client/.gitattributes` 는 텍스처)
원본을 그대로 커밋하면 곡당 7~21MB 가 저장소에 쌓입니다. 7곡 71.3MB → 7.7MB 가 됐습니다.

- 변환: `ffmpeg -i <곡>.wav -c:a libvorbis -q:a 5 <곡>.ogg`. 시스템에 ffmpeg 가 없으면
  `pip install imageio-ffmpeg` 가 들고 오는 바이너리를 쓰십시오.
- 임포트 설정은 반드시 고칩니다 — 벤더 기본값은 `Decompress On Load` + `Preload Audio
  Data` + `3D` 라서 BGM 으로 쓰면 곡당 수십 MB 가 메모리에 올라옵니다. BGM 은
  `Streaming` + `Vorbis`(`Assets/Game/Shared/Audio/README.md`).
- 볼륨은 `AudioCatalog` 의 `Volume` 에서 맞춥니다. 곡마다 마스터링 레벨이 달라
  ffmpeg `ebur128` 로 통합 라우드니스를 재서 -24 LUFS 로 맞췄습니다.
- **GUID 유지가 필요한 경우엔 변환하면 안 됩니다.** 변환은 새 에셋을 만드는 것이라
  이미 그 클립을 물고 있는 프리팹·씬이 있으면 참조가 끊깁니다. 지금은 참조가 0인
  상태에서 골랐기 때문에 안전했습니다.

반출한 6곡과 어느 화면에 붙었는지는
[THIRD_PARTY_USED_LIST.md](THIRD_PARTY_USED_LIST.md) 맨 위 절에 있습니다.

## 사용 중 — Low Poly Ultimate Pack (polyperfect)

`_M`(머티리얼 버전)과 `_T`(텍스처 버전)가 같은 모델을 두 벌로 담고 있는 팩입니다
(프리팹 6,225개 중 절반이 이 중복). **이 프로젝트는 `_M`으로 통일합니다** — 공용 컬러
머티리얼 `Materials/Colors/M_*_LPUP.mat`을 여러 프리팹이 나눠 쓰는 구조라 반출할 때
중복이 적습니다. 새로 고를 때도 `_M` 쪽에서 고르세요.

지금까지 반출한 것은 자연/지형/펜스 14종(카탈로그 등록 완료)과 이젤 4종입니다. 목록은
[THIRD_PARTY_USED_LIST.md](THIRD_PARTY_USED_LIST.md) 참고.

2026-09-02에 `_M/Prefabs_M/Furniture_M/`의 이젤 4종(가로 빈 캔버스 / 세로 빈 캔버스 /
세로 풍경화 / 캔버스 없는 빈 이젤 `Stand_Easel_Standing`)을 위 재추출 절차로 반출했습니다.
딸려 온 의존성은 FBX 4개와 공용 컬러
머티리얼 4개(`M_12_Brown`/`M_34_Green_Dark`/`M_44_Blue`/`M_58_White`)입니다.
### 그림 스테이션 몸체 교체 (2026-09-02)

`PF_PaintingStation.prefab`의 프리미티브 다리 4개(`LegFrontL`/`LegFrontR`/`LegBack`/
`Ledge`)를 지우고, 그 자리에 `Stand_Easel_Standing`을 `EaselMesh`라는 **중첩 프리팹
인스턴스**로 넣었습니다(`PF_Rocket`의 `HovlTrail`과 같은 방식). 팔레트와 물감 방울은
그대로 뒀습니다.

**캔버스는 벤더 것을 쓰지 않습니다.** 그리는 캔버스는 정적 메쉬가 아니라 코드가 만드는
큐브입니다 — 그림을 완성하면 `Painting.CreateFromCanvas`가 `CanvasFrame`/`Canvas`를 떼어
그림 오브젝트로 만들고, `CanvasPainter.RebuildBlankFrame`/`RebuildBlankCanvas`가 새 캔버스를
다시 세웁니다. 그래서 캔버스 달린 이젤을 쓰면 면이 겹치고 그림을 떼어간 뒤 빈 판이 남습니다.
**다리만 있는 `Stand_Easel_Standing`이 맞는 조각입니다.**

정렬은 벤더 메쉬를 실측해서 맞췄습니다 — 벤더 캔버스판은 `(0, 1.422, 0.120)` 중심에
`10.37°` 뒤로 기울어 있고 판 아랫변이 `y=0.780`입니다. 여기에 맞춰 `CanvasPivot`을
`(0, 0.900, 0.340)` → `(0, 0.750, 0.243)`, 회전 `(-10.37, 0, 0)`으로 옮겼습니다.
`CanvasPivot`/`CanvasFrame`/`Canvas`라는 **이름은 절대 바꾸면 안 됩니다** —
`CanvasPainter`가 `transform.Find`로 찾습니다(`CanvasPainter.cs:58-61`).

교체 후 검증: 그리기 면 법선이 벤더 판 법선과 일치(`(0, 0.180, 0.984)`), 정면 조준 →
`uv (0.500, 0.500)`, 붓질이 텍스처에 실제로 찍힘(커버리지 8.30%), `FinishPainting` 후
새 캔버스·새 그리기 면이 같은 위치·같은 기울기로 재생성됨, 콘솔 에러 0건.
벤더 이젤에는 콜라이더가 없어서 루트 `BoxCollider`(상호작용 판정)는 그대로 둡니다.

**나머지 3종(캔버스 달린 것)은 아직 `PrefabCatalog`에 등록하지 않았습니다** — 장식으로
쓰기 시작할 때 `ePrefabId` 추가와 카탈로그 등록을 같이 하면 됩니다.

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
