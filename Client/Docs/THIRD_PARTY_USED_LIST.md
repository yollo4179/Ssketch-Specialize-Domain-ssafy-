# 실제로 쓰는 서드파티 에셋 목록


## 2026-09-23 섬광탄·연막탄 효과음 반출 (커밋 전)

`Epic Toon FX` 팩(사운드 78개)에서 **5개만** `Assets/ThirdPartyUsed/Epic Toon FX/Sound/` 로
반출했습니다(`MoveAsset`, GUID 유지). 팩 원본은 `.gitignore` 대상이라 저장소에 없습니다.

| 제목 | 카테고리 | 팩 | ThirdPartyUsed 아래 경로 | 카탈로그 ID |
|---|---|---|---|---|
| 섬광탄 투척음 | SFX | Epic Toon FX | `Sound/etfx_shoot_flash.wav` | `WEAPON_FLASHBANG_THROW` (401) |
| 섬광탄 폭발음 | SFX | Epic Toon FX | `Sound/etfx_explosion_flash.wav` | `WEAPON_FLASHBANG_BURST` (402) |
| 연막탄 투척음 | SFX | Epic Toon FX | `Sound/etfx_shoot_gas.wav` | `WEAPON_SMOKE_THROW` (404) |
| 연막 확산음 2종 | SFX | Epic Toon FX | `Sound/etfx_explosion_gas.wav`, `etfx_explosion_poof.wav` | `WEAPON_SMOKE_BURST` (405) |
| 근접 타격음 2종 | SFX | Epic Toon FX | `Sound/etfx_target_hit.wav`, `etfx_impact_metal01.wav` | `WEAPON_MELEE_HIT` (408) |

**두 개는 팩에 없어 합성했습니다.** 서드파티가 아니므로 이 표에는 넣지 않습니다.

- `Game/Shared/Audio/SFX/Combat/Tinnitus_Ring.wav` (`TinnitusClipBuilder`) — 4kHz 사인 두
  개로 맥놀이. 이명은 바깥에서 나는 소리가 아니라 귀가 만드는 것이라 효과음 팩에 들어
  있지 않습니다.
- `Game/Shared/Audio/SFX/Combat/Smoke_Hiss_Loop.wav` (`SmokeHissClipBuilder`) — 연막이 피어
  있는 동안 깔리는 지속음. 팩의 가스 소리는 0.58초 단발이라 이어 붙이면 뜁니다. 3초
  루프로 만들고 **끝의 0.4초를 앞과 겹쳐** 이음매를 없앴습니다(이음매 차이 0.045).

## 2026-09-23 지형별 발소리 음원 반출 (커밋 전)

`Footsteps - Essentials` 팩(wav 1007개, 약 39MB)을 Asset Store 기본 경로에서
`Assets/ThirdParty/Footsteps - Essentials/` 로 내리고(`AssetDatabase.MoveAsset`, GUID 유지),
**실제로 쓰는 36개만** `Assets/ThirdPartyUsed/` 로 반출했습니다(약 3.0MB).

| 제목 | 카테고리 | 팩 | ThirdPartyUsed 아래 경로 | 카탈로그 ID |
|---|---|---|---|---|
| 풀밭 발소리 걷기 5 · 뛰기 4 | SFX | Footsteps - Essentials | `Footsteps_Grass/Footsteps_Grass_{Walk,Run}/` | `PLAYER_FOOTSTEP_{WALK,RUN}_GRASS` (202·203) |
| 흙·맨땅 발소리 걷기 5 · 뛰기 4 | SFX | Footsteps - Essentials | `Footsteps_DirtyGround/...` | `..._DIRT` (204·205) |
| 바위·자갈 발소리 걷기 5 · 뛰기 4 | SFX | Footsteps - Essentials | `Footsteps_Rock/...` | `..._ROCK` (206·207) |
| 얕은 물 발소리 걷기 5 · 뛰기 4 | SFX | Footsteps - Essentials | `Footsteps_Water/...` | `..._WATER` (208·209) |
| 풀숲 스침 9 | SFX | Footsteps - Essentials | `Footsteps_Grass/Foley_Grass/` | `PLAYER_FOLEY_GRASS_RUSTLE` (220) |

**표면당 전부 반출하지 않은 이유**: `.wav` 는 LFS 대상이 아니라 그대로 커밋됩니다
(`.gitattributes` 는 tga/fbx/psd/ai + `Client/.gitattributes` 의 텍스처뿐). 클립 하나가
약 80KB 이고 팩은 표면마다 10~50개를 주므로, 전부 담으면 저장소가 수십 MB 늘어납니다.
걷기 5·뛰기 4 면 같은 소리가 연속으로 반복되는 것을 피할 수 있습니다
(`AudioCatalog.Entry.PickClip` 이 매 걸음 무작위로 고릅니다).

**남은 8개 표면**(Gravel·Leaves·Mud·Sand·Snow·Tile·Wood·Metal)은 팩에 그대로 있습니다.
낙엽·자갈을 흙·바위에서 떼어 내려면 `eSfxId` 210 부터 번호를 잇고
`FootstepSurface.FromLayerName` 에 이름 조각을 한 줄 추가하면 됩니다 — 메인맵 지형 레이어가
이미 `Ground_LeafLitter`·`Ground_ScatteredGravel` 로 나뉘어 있습니다.

## 2026-09-17 배경음악 6곡 (Ultimate Game Music Collection)

화면·페이즈마다 한 곡씩 골라 반출했다. 어느 곡이 언제 흐르는지는 `BgmPlan`이 정하고
(`Assets/Game/App/Runtime/Audio/`), 번호와 클립은 `AudioCatalog.asset`이 잇는다.

| 제목 | 카테고리 | 팩 안 경로 | `eBgmId` | 길이 |
|---|---|---|---|---|
| Casual Menu PIANO LOOP | 잔잔 / 메인 화면 낮 스킨 + 로비 | `Titles/Casual/` | `START_MENU_DAY` (100) | 42.7s |
| Moonlit Forest - Main Loop | 잔잔 / 메인 화면 밤 스킨 | `Locations/` | `START_MENU_NIGHT` (102) | 126.0s |
| Playtime LOOP | 신남 / 대기방 | `Titles/Casual/` | `WAITING_ROOM` (101) | 44.3s |
| Calm Bright LOOP | 평화 / 낮 그리기 | `Puzzles/` | `DAY_DRAWING` (200) | 78.9s |
| Lurking LOOP | 긴장 / 밤 | `Sneaking/` | `NIGHT_SABOTAGE` (201) | 48.0s |
| Pizz Menu BASIC LOOP | 간단 / 아침 평가 | `Puzzles/` | `MORNING_REVIEW` (202) | 48.0s |
| Calm Ambient MINIMAL LOOP | 매우 잔잔 / 엔딩 컷씬 | `Fantasy Orchestral/` | `ENDING_CUTSCENE` (300) | 36.0s |

경로는 팩 구조를 그대로 미러링해 `Assets/ThirdPartyUsed/Ultimate Game Music Collection/`
아래에 둔다.

메인 화면은 아무 곳이나 누르면 낮↔밤 그림이 바뀌므로(`MainPageSkin`) 곡도 짝으로 둔다.
밤 곡만 126초로 긴 것은 메뉴에 오래 머무는 화면이라 짧은 루프가 금방 티가 나기
때문이다. 번호가 101 을 건너뛴 102 인 것은 101 이 이미 대기방이어서다 — 번호를 다시
매기면 카탈로그가 물고 있는 곡이 조용히 뒤바뀐다.

**이 일곱 개만 `MoveAsset`이 아니라 `.ogg`로 변환해 넣었다.** 원본은 44.1kHz 스테레오
16bit wav 로 일곱 곡 합계 71.3MB 인데 **`.wav`는 LFS 대상이 아니라서**(`.gitattributes`는
tga/fbx/psd/ai + 텍스처뿐) 그대로 커밋하면 저장소에 50MB 가 그대로 쌓인다. libvorbis
`-q:a 5` 로 변환해 **합계 7.7MB** 가 됐다. Unity 가 어차피 빌드할 때 Vorbis 로 다시 굽고
(`Shared/Audio/README.md` 규칙: BGM 은 Streaming + Vorbis), 아직 이 클립을 참조하는
프리팹·씬이 없어서 GUID 유지가 필요하지 않았기 때문에 변환을 골랐다. 새로 곡을 고를
때도 같은 방식을 쓰면 된다 — 시스템에 ffmpeg 가 없으면 `pip install imageio-ffmpeg` 가
들고 오는 바이너리를 쓸 수 있다.

임포트 설정은 일곱 개 모두 `Streaming` / `Vorbis` / `quality 0.7` / `Preload Audio Data`
끔 / `Force To Mono` 끔이다. 벤더 기본값(`Decompress On Load` + preload + 3D)을 그대로
두면 곡당 수십 MB 가 메모리에 올라온다.

카탈로그의 `Volume` 은 눈대중이 아니라 ffmpeg `ebur128` 로 통합 라우드니스를 재서
**-24 LUFS 로 맞춘 값**이다(0.45~0.91). `Lurking LOOP` 만 원본이 -26.1 LUFS 로 더 조용해서
1.0 으로도 목표에 못 미치는데, 밤에 깔리는 소리라 그대로 뒀다.

## 2026-09-15 인게임 Synty 소품

PolygonNature 12종을 MainVillageNature의 정원/쉼터/유적/이정표에 사용한다.
Prefabs/Props의 Fence_01/02, RoadSign_01, CampFire_01, Chest_Wood_01,
Pillar_Arch_Moss_01, Pillar_Broken_Moss_01, Pillar_Moss_01, StoneWall_03 및
Prefabs/Trees의 Tree_Log_01/02, Tree_Stump_01 (모두 SM_ 접두사).
새 프리팹 및 재귀 의존 모델을 AssetDatabase.MoveAsset으로 ThirdPartyUsed/Synty 아래에
GUID 유지 이동했다. 최종 환경의 로컬 전용 ThirdParty 의존성0. 개별 카탈로그 ID 없이 환경에 포함.

## 2026-09-13 개울 숲 대기방 누락 의존성 반출 (미커밋)

`PF_CreekWaitingRoom`이 로컬 전용 ThirdParty 폴더를 참조하던 에셋 27개를
AssetDatabase.MoveAsset으로 GUID 유지 이동했다. 최종 프리팹 의존성 186개 중 ThirdParty 참조 0.

| 제목 | 카테고리 | 팩 | ThirdPartyUsed/Synty 아래 경로 | 카탈로그 ID |
|---|---|---|---|---|
| 풀둑·바위·고사리·돌담·표지판 모델 | 환경/자연 | PolygonNature | Models/SM_Terrain_GrassEdge_01,02,04 및 Roots_02; SM_Rock_Cluster_Large_02; SM_Plant_Fern_01; SM_Prop_StoneWall_02,03; SM_Prop_RoadSign_01 (.fbx) | — |
| 물결·낙엽·나비·햇살 FX 메시/재질/텍스처 | FX | PolygonNature | Models/FX/ 및 Materials/FX/ (14개) | — |
| 풀 파티클 메시·재질·텍스처 | FX | PolygonAncientEmpire | Models/FX_Plane_01.fbx; Materials/FX/FX_Grass_01.mat; Textures/FX/FX_GrassParticle_01.png | — |
| 공용 파티클 셰이더 | FX | PolygonGeneric | Shaders/Generic_ParticlesLit.shadergraph | — |

## 2026-09-23 기절 별 이펙트 반출 (커밋 전)

`Epic Toon FX` 팩에서 기절 표시용 프리팹 하나와 **그 의존성 전체 9개**를
`Assets/ThirdPartyUsed/Epic Toon FX/` 로 반출했습니다(`MoveAsset`, GUID 유지).

| 제목 | 카테고리 | 팩 | ThirdPartyUsed 아래 경로 | 카탈로그 ID |
|---|---|---|---|---|
| 기절 별(머리 위 회전 고리) | VFX | Epic Toon FX | `Prefabs/Combat/Brawling/Stun/StunnedCirclingStars.prefab` | `FX_STUN_STARS` (310) |
| └ 의존 머티리얼 4 | VFX | Epic Toon FX | `Materials/Basics/{glow1_ADD,lightray3_ADD}.mat`, `Materials/Misc/Stars/star_AB.mat`, `Models/Materials/Material #30.mat` | (간접) |
| └ 의존 텍스처 3 | VFX | Epic Toon FX | `Textures/{glow1,star,lightray3}.png` | (간접) |
| └ 의존 메시 1 | VFX | Epic Toon FX | `Models/ETFX_AuraVerticalCentered.FBX` | (간접) |
| └ 의존 스크립트 1 | VFX | Epic Toon FX | `Scripts/ETFXRotation.cs` | (간접) |

**반출 전에는 310 이 카탈로그에 아예 없었습니다.** 그래서 런타임에 이펙트를 꺼내 쓰는
고양이·고래(`CatBootstrap`·`WhaleBootstrap`)는 기절해도 표시가 나오지 않았습니다.
`PF_DummyTarget` 만 프리팹에 직접 참조를 박아 두어 보였는데, **그 참조도 팩이
`.gitignore` 대상이라 다른 사람 PC 에서는 깨진 상태였습니다.** 반출로 둘 다 함께
풀립니다 — GUID 를 유지했으므로 더미 프리팹은 고칠 것이 없습니다.

## 2026-09-23 훔친 그림 빛기둥용 라이트레이 반출 (커밋 전)

`FX_LightRayRound_01` 과 의존성 3개를 `Assets/ThirdPartyUsed/Synty/PolygonParticleFX/` 로
GUID 유지 이동했다(경로 미러링). 반출 뒤 프리팹의 ThirdParty 참조 0.

| 제목 | 카테고리 | 팩 | ThirdPartyUsed/Synty 아래 경로 | 카탈로그 ID |
|---|---|---|---|---|
| FX_LightRayRound_01 (원형 라이트레이) | FX | PolygonParticleFX | Prefabs/FX_LightRayRound_01.prefab; Models/SM_LightRayRound 1.fbx; Materials/FX_LightRay_Cube_01.mat | `FX_STOLEN_ARTWORK_BEAM` (311) |

**머티리얼은 쓰지 않는다.** 딸려 온 `FX_LightRay_Cube_01.mat` 이 빌트인 레거시
셰이더(`Legacy Shaders/Particles/Additive`)라 URP 에서 분홍으로 보인다. 의존성이라 함께
반출했을 뿐이고, 실제 재질은 `StolenArtworkBeacon` 이 URP/Lit 가산 합성으로 런타임에
입힌다. **메시만 쓰는 반출이다.**

메시 실측값(런타임 스케일 계산용):

- `SM_LightRay_Round` — `SkinnedMeshRenderer` 다(`MeshFilter` 가 **없다**), 161 버텍스
- 로컬 bounds: center `(0, -0.91, 0)`, size `(2.00, 1.83, 2.00)`
- **피벗이 꼭대기다** — y 범위가 `-1.8294 ~ 0.0000` 이라 원점에 놓으면 빛기둥이
  **아래로** 뻗는다. 밑면도 중심도 아니다.

## 2026-09-11 WillowVillage 추가 반출 (커밋 전)

`PF_WillowVillage`의 POLYGON Nature 의존성 115개를 `Assets/ThirdPartyUsed/Synty/PolygonNature/`로
Unity MoveAsset을 통해 GUID 유지 이동했다: 프리팹31, FBX40, PNG23, Material12, TerrainLayer9.
나무·바위·식생·외곽 산 및 Terrain 표면용이며 별도 카탈로그 ID는 등록하지 않았다.
기존 아래 집계에 이 미커밋 추가분은 포함되지 않는다. 새 맵의 `Assets/ThirdParty/` 의존성은 0이다.

> 최종 갱신: 2026-09-09
> 정책·반출 절차는 [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md),
> 구매/보유한 팩 전체 목록은 [THIRD_PARTY_ASSET_LIST.md](THIRD_PARTY_ASSET_LIST.md) 참고.

이 문서는 **`Assets/ThirdPartyUsed/`에 반출해서 git에 올라가 있는 파일**의 목록이다.
팩 원본(`Assets/ThirdParty/`)은 `.gitignore` 대상이라 저장소에 없고, 여기 적힌 것만
팀원 모두가 받는다. 즉 **이 표에 없는 에셋은 다른 사람 PC에서 안 보인다.**

## 갱신 규칙 (새로 에셋을 고를 때마다)

1. `Assets/ThirdParty/<팩>/`에서 쓸 프리팹을 고른다.
   (팩 안을 훑어보려면 `Tools > Third Party > 4. 팩 하나만 전체 보기...`)
2. [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md)의 **재추출 절차**로
   `GetDependencies` → `MoveAsset` 해서 `Assets/ThirdPartyUsed/`로 옮긴다.
   탐색기로 복사/이동하면 GUID가 깨지므로 반드시 `AssetDatabase.MoveAsset`을 쓴다.
3. **이 문서의 표에 한 줄 추가한다.** 제목·카테고리·팩·경로는 필수,
   카탈로그 ID는 등록했으면 함께 적고 아직이면 `—`로 둔다.
4. 코드에서 쓰기 시작할 때 `ePrefabId`에 항목을 추가하고 `PrefabCatalog.asset`에
   등록한다. 등록 후 이 문서의 카탈로그 ID 칸을 채운다.

카테고리는 아래 6가지로 통일한다 — 새 카테고리가 필요하면 여기 먼저 추가한다.

`환경/자연` · `환경/지형` · `구조물` · `소품·가구` · `캐릭터` · `FX`

---

## 요약

| 팩 | 프리팹 | 카탈로그 등록 |
|---|---:|---:|
| PolygonNature (Synty) | 26 | 21 |
| Low Poly Ultimate Pack (polyperfect) | 34 | 6 |
| Suriyun — Whale | 25 | 25 |
| Suriyun — Pspsps Cat | 10 | 10 |
| Hovl Studio — Toon Projectiles | 3 | 3 |
| VFX Impact 무료판 (Wallcoeur) | 2 | 2 |
| AllSky (rpgwhitelock) — 스카이박스 머티리얼 | 24 | — |
| **합계** | **100** | **72** |

polyperfect 쪽 13개 중 카탈로그에 없는 7개는 오두막 원본(`House_Medieval_Small`)과
이젤·펜스처럼 씬/프리팹이 직접 참조하는 것들이다.

---

## PolygonNature (Synty)

경로 접두사: `Assets/ThirdPartyUsed/Synty/PolygonNature/Prefabs/`

맵의 **자연 환경**은 여기서 고른다([ASSET_SELECTION.md](ASSET_SELECTION.md) 0절).
2026-09-08에 polyperfect `Nature_M`/`Terrains_M`을 통째로 이쪽으로 교체했다.

| 제목 | 카테고리 | 카탈로그 ID | 하위 경로 |
|---|---|---|---|
| SM_Tree_TallRound_01 | 환경/자연 | `DECOR_TREE_OAK` | `Trees/` |
| SM_Tree_Round_01 | 환경/자연 | `DECOR_TREE_ROUND` | `Trees/` |
| SM_Tree_Pine_01 | 환경/자연 | `DECOR_TREE_CONIFER` | `Trees/` |
| SM_Tree_Birch_01 | 환경/자연 | `DECOR_TREE_BIRCH` | `Trees/` |
| SM_Plant_Bush_01 | 환경/자연 | `DECOR_BUSH_BIG` | `Plants/` |
| SM_Plant_Bush_02 | 환경/자연 | `DECOR_SHRUB_ROUND` | `Plants/` |
| SM_Plant_Flowers_01 | 환경/자연 | `DECOR_SHRUB_FLOWERS` | `Plants/` |
| SM_Plant_Mushrooms_01 | 환경/자연 | `DECOR_MUSHROOM` | `Plants/` |
| SM_Rock_Boulder_01 | 환경/자연 | `DECOR_STONE_BIG` | `Rocks/` |
| SM_Rock_Small_01 | 환경/자연 | `DECOR_ROCKS_SMALL` | `Rocks/` |
| SM_Terrain_Mountain_01 | 환경/지형 | `BOUNDARY_MOUNTAIN_A` | `Terrain/` |
| SM_Terrain_Mountain_03 | 환경/지형 | `BOUNDARY_MOUNTAIN_B` | `Terrain/` |
| SM_Plant_Grass_03 | 환경/자연 | `DECOR_GRASS_TUFT` | `Plants/` |
| SM_Terrain_Rubble_Pebbles_01 | 환경/지형 | `DECOR_PEBBLES` | `Terrain/` |
| SM_Terrain_Ground_Mound_Small_01 | 환경/지형 | `DECOR_GROUND_MOUND` | `Terrain/` |
| SM_Plant_Grass_01 | 환경/자연 | `DECOR_GRASS_FIELD` | `Plants/` |
| SM_Plant_Grass_02 | 환경/자연 | `DECOR_GRASS_FIELD_MID` | `Plants/` |
| SM_Plant_Grass_05 | 환경/자연 | `DECOR_GRASS_FIELD_TALL` | `Plants/` |
| SM_Tree_Birch_02 | 환경/자연 | (파생 `PF_Tree_Birch_Brown`) | `Trees/` |
| SM_Tree_Willow_Medium_01 | 환경/자연 | (파생 `PF_Tree_Willow*`) | `Trees/` |
| SM_Rock_Cluster_Large_01 | 환경/지형 | `DECOR_ROCK_CLUSTER` | `Rocks/` |
| SM_Rock_Pile_02 | 환경/지형 | `DECOR_ROCK_PILE` | `Rocks/` |
| SM_Terrain_Ground_Mound_Large_01 | 환경/지형 | `DECOR_GROUND_MOUND_LARGE` | `Terrain/` |
| SM_River_Plane_01 | 환경/지형 | (파생 `PF_Pond` 의 물 재질) | `Terrain/` |
| SM_Plant_Reeds_01 | 환경/자연 | (파생 `PF_Pond`) | `Plants/` |
| SM_Plant_Lillypad_Large_01 | 환경/자연 | (파생 `PF_Pond`) | `Plants/` |

카탈로그 ID 이름은 polyperfect 시절 것을 그대로 쓴다. 종이 살짝 다르다
(`DECOR_TREE_OAK` → 실제로는 `SM_Tree_TallRound_01`). 이름이 아니라 카탈로그가 진실이다.

### 잎 색은 팩 원본 그대로 쓴다 (틴트를 넣었다가 되돌린 기록)

한 번 **잎 재질에 초록 틴트를 넣었다.** Synty 잎이 polyperfect 오두막 옆에서 채도가
낮아 겉돈다고 봤기 때문이다. `_Color_Tint` 를 polyperfect 잎 색비에 맞춰
`PolygonNature_Tree_01` 0.458/1.000/0.609 처럼 넣었다.

**그리고 되돌렸다.** 사용자가 팩 스토어 샷(`Art/references/basic.png`)을 놓고 "결과물이
전혀 다르다"고 했고, 그 팩의 데모 씬을 열어 보니 차이는 모델이 아니라 조명이었다.
게다가 틴트는 이 팩이 가진 색 다양성을 통째로 죽이고 있었다 — 데모는 같은 나무에
잎 재질만 바꿔 노랑·갈색·분홍을 섞어 쓴다.

지금은 여섯 재질 모두 틴트가 흰색(= 원본 색)이고, 색은 조명이 만든다
(`DayNightController` 의 따뜻한 태양 + 푸른 보조광 + Linear 안개, `InGame_Volume` 그레이딩).

**교훈: 팩이 겉돌아 보이면 재질을 만지기 전에 그 팩의 데모 씬을 먼저 열어 볼 것.**
팩은 대개 자기 조명 세팅을 전제로 색을 잡아 둔다.

| 여전히 유지하는 것 | 이유 |
|---|---|
| `Alts/PolygonNature_01_Mountain` 틴트 0.650/1.000/0.588 | 산만 초록으로 당긴다. 원본 `PolygonNature_01` 은 버섯과 공유라 복제본을 만들어 갈아 끼웠다 |
| 바위(`PolygonNature_Moss_01`) 손 안 댐 | `SyntyStudios_Moss` 셰이더에 색 프로퍼티가 아예 없다(텍스처 슬롯뿐) |

### 색이 다른 나무는 파생 프리팹으로 만든다

같은 나무에 잎 재질만 바꿔 `Assets/Game/Features/Environment/Prefabs/` 에 저장했다.

| 프리팹 | 원본 | 바꾼 잎 재질 |
|---|---|---|
| `PF_Tree_Birch_Yellow` | `SM_Tree_Birch_01` | `Leaves_01_Yellow` (+LOD) |
| `PF_Tree_Birch_Brown` | `SM_Tree_Birch_02` | `Leaves_01_Brown` (+LOD) |
| `PF_Tree_Willow` | `SM_Tree_Willow_Medium_01` | (원본 그대로) |
| `PF_Tree_Willow_Pink` | `SM_Tree_Willow_Medium_01` | `Leaves_Willow_01_Pink` (+LOD) |

LOD 재질을 같이 안 바꾸면 멀어질 때 잎만 초록으로 되돌아온다.

**풀밭용 세 종(Grass_01/02/05)은 FBX 임포터의 Read/Write Enabled 를 켜 두었다.**
GrassFieldBootstrap 이 CPU 에서 정점을 읽어 청크 메쉬로 굽기 때문이다. 꺼져 있으면
Unity 는 경고만 남기고 빈 메쉬를 내주므로, 텅 빈 청크만 생기고 원인이 안 보인다.

**PNB_Core 의 SM_Env_Grass_01 은 쓰지 않는다.** 26삼각형에 1.9m 라 밀집 배치에 가장
좋아 보였지만, 그 재질의 Synty/Foliage 셰이더가 씬의 WeatherControl 이 매 프레임 넣어
주는 전역값에 기대고 있어 그게 없으면 아무것도 안 그려진다(경고도 없다).

**흙길 텍스처도 여기서 가져왔다.** `Textures/Ground/Mud_01`(+노멀)을
`Env_Path.mat` 에 물렸고 `MapLayoutConfig.PathMaterial` 이 들고 있다. 길은
GroundPathBootstrap 이 바닥 위 0.03m 에 띠 메쉬로 깐다 — 지면을 실제로 파려면 지형
메쉬로 갈아엎어야 하고 그러면 스폰·충돌·배치 계약이 전부 딸려 온다.

**바닥 텍스처도 여기서 가져왔다.** `Textures/Ground/Grass_01.png`(2048, Repeat)와 노멀맵을
`Assets/Game/Features/Environment/Materials/Env_Ground.mat`(URP Lit)에 물렸고, 이 머티리얼을
`MapLayoutConfig.GroundMaterial`이 들고 있다. 바닥은 Cube 하나라 윗면 UV가 0~1이므로 타일
수가 바닥 크기에 비례해야 한다 — `InGameEntryPoint`가 런타임에 `GroundSize / 4m`로 다시
잡는다(머티리얼에 숫자를 박아 두면 바닥 크기를 바꾼 순간 잔디 결이 늘어난다).

---

## Low Poly Ultimate Pack (polyperfect)

경로 접두사: `Assets/ThirdPartyUsed/polyperfect/Low Poly Ultimate Pack/_M/Prefabs_M/`

`_M`(머티리얼 버전)과 `_T`(텍스처 버전) 두 갈래가 있는 팩이다. **이 프로젝트는 `_M`으로
통일한다** — 공용 컬러 머티리얼(`Materials/Colors/M_*_LPUP.mat`)을 여러 프리팹이 나눠 쓰는
구조라 반출 시 중복이 적다.

| 제목 | 카테고리 | 카탈로그 ID | 하위 경로 |
|---|---|---|---|
| Fence_Wall_Empire | 구조물 | `BOUNDARY_WALL_SEGMENT` | `Empire_M/Parts_Empire_M/` |
| Fence_Wall_Pillar_Empire | 구조물 | `BOUNDARY_WALL_PILLAR` | `Empire_M/Parts_Empire_M/` |
| Stand_Easel_Canvas_Horizontal_Blank | 소품·가구 | — | `Furniture_M/` |
| Stand_Easel_Canvas_Vertical_Blank | 소품·가구 | — | `Furniture_M/` |
| Stand_Easel_Canvas_Vertical_Nature | 소품·가구 | — | `Furniture_M/` |
| Stand_Easel_Standing | 소품·가구 | (`PAINTING_STATION`에 내장) | `Furniture_M/` |
| House_Medieval_Small | 구조물 | (`COTTAGE`에 내장) | `Medieval_M/` |
| Bed_Wood | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Bed_Big_Wood | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Chair_Wood | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Table_Wood | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Library_Books | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Carpet | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Candlestick | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Chandelier | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Chest | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Crate_Box | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Books_Pile | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Kettle | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Jar_Big | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Picture_Frame | 소품·가구 | (오두막 실내에 내장) | `Fantasy_M/` |
| Picture_Nature_Mountains | 소품·가구 | (오두막 실내에 내장) | `Furniture_M/` |
| Sofa | 소품·가구 | (오두막 실내에 내장) | `Furniture_M/` |
| Can_Paint | 소품·가구 | (오두막 실내에 내장) | `Construction_M/` |
| Bucket_Paint_Medium | 소품·가구 | (오두막 실내에 내장) | `Construction_M/` |
| Mirror_Tall | 소품·가구 | (`SKIN_MIRROR` 에 내장) | `Furniture_M/` |
| Dungeon_Floor_Stone | 구조물 | (`TELEPORT_PAD` 에 내장) | `Fantasy_M/` |
| Enter_Light | FX | (`TELEPORT_PAD` 에 내장) | `Fantasy_M/` |

### 이젤 4종 (2026-09-02 반출)

이젤 소품이다. 넷 다 높이 2.22m·깊이 0.78m로 같고 폭만 다르다 — 같은 자리에 서로
바꿔 놓아도 높이가 어긋나지 않는다.

| 제목 | 크기 (W×H×D) | 머티리얼 | 비고 |
|---|---|---|---|
| Stand_Easel_Canvas_Horizontal_Blank | 1.30 × 2.22 × 0.78 m | 2 | 가로 캔버스, 빈 화면 |
| Stand_Easel_Canvas_Vertical_Blank | 0.90 × 2.22 × 0.78 m | 2 | 세로 캔버스, 빈 화면 |
| Stand_Easel_Canvas_Vertical_Nature | 0.90 × 2.22 × 0.78 m | 5 | 세로 캔버스, 풍경화가 그려진 버전 |
| Stand_Easel_Standing | 0.67 × 2.22 × 0.78 m | 1 | 캔버스 없는 빈 이젤(다리만) |

같이 딸려 온 의존성(FBX 4개 + 공용 컬러 머티리얼 4개 `M_12_Brown` / `M_34_Green_Dark` /
`M_44_Blue` / `M_58_White`)도 함께 반출했다.

**`Stand_Easel_Standing`은 그림 스테이션의 몸체로 쓰고 있다** (2026-09-02 교체).
`PF_PaintingStation.prefab` 안에 `EaselMesh`라는 중첩 프리팹 인스턴스로 들어가 있어서,
카탈로그에는 이 이젤이 아니라 스테이션 프리팹(`PAINTING_STATION`)이 등록된 상태 그대로다
— 코드는 지금까지처럼 `prefabs.Create(ePrefabId.PAINTING_STATION, ...)`을 쓴다.
자세한 내용은 [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md)의 polyperfect 절 참고.

**캔버스가 달린 3종은 아직 미사용이다.** 그리기용으로는 쓸 수 없다 — 그리는 캔버스는
정적 메쉬가 아니라 `CanvasPainter`가 매번 새로 만드는 큐브이기 때문이다(그림을 완성하면
`Painting.CreateFromCanvas`가 캔버스를 떼어가고 `RebuildBlankCanvas`가 새로 세운다).
벤더 캔버스판을 붙여두면 그리는 면과 겹치고, 그림을 떼어간 뒤에도 빈 판이 남는다.
장식용(완성작 전시, 마을 소품)으로는 그대로 쓸 수 있고, 그때는 `ePrefabId` 추가 →
카탈로그 등록 → 위 표의 ID 칸 채우기를 하면 된다.

### 오두막 실내 가구 18종 (2026-09-09 반출)

`PF_CottageCabin_Small`·`PF_CottageCabin_Big` 의 `Interior/Furniture` 안에 중첩 프리팹으로
들어가 있다. 배치는 `Assets/Game/Tools/Editor/CottageInteriorBuilder.cs` 가 소유하며
`Tools > Third Party > 7. 오두막 실내 가구 배치` 로 다시 만들 수 있다.

**`Fantasy_M` 계열을 쓴 이유.** 처음에는 `Furniture_M`(현대 가구)에서 골랐는데 —
`Closet_Wardrobe_Closed`, `Library_Modern_Books`, `Chair_Dining_Old`, `Rug_Checker` —
렌더해 보니 **흰색 모던 가구가 통나무집 안에서 튀었다.** `Fantasy_M` 쪽은 같은 팩인데도
따뜻한 목재 톤이라 오두막 벽·바닥과 그대로 맞는다. 소파만 `Furniture_M` 것을 남겼다
(Fantasy 계열에 소파가 없고, 크림색이라 튀지 않는다).

**벽난로는 넣지 않았다.** 이 팩의 `Fireplace`(Survival_M)·`Fireplace_Empire`(Empire_M)·
`Fireplace_Nofire` 셋 다 **야외 모닥불(돌무더기 + 장작)** 이라 나무집 마루 한가운데
놓으면 어색하다. 대신 `Candlestick`(촛대)과 `Chandelier`(샹들리에)로 불빛을 냈다.

| 제목 | 크기 (W×H×D) | 쓰는 곳 |
|---|---|---|
| Bed_Wood | 1.08 × 1.10 × 2.00 m | Small |
| Bed_Big_Wood | 1.90 × 1.10 × 2.00 m | Big |
| Chair_Wood | 0.66 × 1.11 × 0.63 m | Small 1, Big 2 |
| Table_Wood | 2.04 × 0.90 × 1.01 m | Big |
| Library_Books | 2.00 × 2.50 × 0.50 m | Big 2 |
| Carpet | 2.00 × 0.05 × 2.00 m | 둘 다 |
| Candlestick | 0.64 × 2.16 × 0.40 m | Small 1, Big 2 |
| Chandelier | 1.43 × 1.55 × 1.64 m | Big (천장) |
| Chest / Crate_Box | 0.96 × 1.01 × 0.86 / 1.00³ m | Big |
| Books_Pile | 0.48 × 0.81 × 0.49 m | 둘 다 |
| Kettle | 0.98 × 0.90 × 0.98 m | Big |
| Jar_Big | 0.69 × 1.14 × 0.69 m | Big |
| Picture_Frame | 1.59 × 1.14 × 0.07 m | Big (벽) |
| Picture_Nature_Mountains | 0.90 × 1.30 × 0.05 m | 둘 다 (벽) |
| Sofa | 2.25 × 1.05 × 1.14 m | Big |
| Can_Paint / Bucket_Paint_Medium | 0.18³ / 0.47 × 0.25 × 0.33 m | 둘 다 |

**피벗을 확인하고 놓을 것.** `Kettle`은 피벗이 바닥보다 0.09m 아래에 있어서 y를 그냥
바닥 높이로 두면 마루에 묻힌다. `Picture_*`·`Pinboard`·`Clock_Home`은 피벗이 중심이라
벽에 걸 때 y가 그림 중심 높이가 된다.

### 대기 마당 3종 (2026-09-10 반출)

마을 아래 대기 마당(`PF_WaitingYard`)이 쓰는 것들이다. 마당의 산·화판은 이미 반출된
Synty 산과 이젤을 그대로 쓰므로 새로 반출한 것은 셋뿐이다.

| 제목 | 크기 (W×H×D) | 쓰는 곳 |
|---|---|---|
| Mirror_Tall | 0.45 × 1.66 × 0.35 m | `PF_SkinMirror` (마당에서 1.25배로 세운다) |
| Dungeon_Floor_Stone | 4.00 × 0.04 × 4.00 m | `PF_TeleportPad` 바닥 |
| Enter_Light | 4.00 × 8.00 × 4.00 m | `PF_TeleportPad` 빛기둥 (0.5배). 콜라이더가 없어 통과해 설 수 있고, 주황 발광이라 멀리서 승강장을 찾을 수 있다 |

거울 후보로 `Mirror`(벽걸이)·`Mirror_Circle_Big`(원형)도 함께 보았고, 승강장 후보로
`Altar` 도 보았지만 쓰지 않아 되돌렸다 — 반출 목록은 **실제로 쓰는 것만** 남긴다.

### 마을 오두막 (2026-09-02 반출·교체)

`House_Medieval_Small`(5.45 × 5.11 × 7.07m)을 `PF_Cottage`의 몸체로 씁니다 —
프리미티브 9개(Walls/RoofL/RoofR/Door/WindowL/WindowR/Chimney/GableFront/GableBack)를
지우고 `HouseMesh`라는 중첩 프리팹 인스턴스로 바꿨습니다. 마을 4채가 모두 이걸 씁니다.

**두 가지를 맞춰야 합니다.**

- **문은 로컬 -Z를 봐야 합니다.** `DrawingSliceBootstrap.BuildVillage`가 문이 마을 중심을
  보도록 배치합니다. 이 에셋은 문이 +Z라서 `HouseMesh`를 Y축 180° 돌려 넣었습니다.
- **앞벽이 z = -2.2보다 뒤에 있어야 합니다.** `House.EnsureInitialized`가 그림 전시 슬롯과
  배달 트리거를 z = -3.1에 고정 생성하므로, 집이 그보다 앞으로 나오면 그림이 벽 속에
  박힙니다. 이 에셋은 깊이가 7.07m라 그대로 두면 앞벽이 -3.25가 되어서, `HouseMesh`를
  +Z로 1.05m 밀어 앞벽을 정확히 -2.2에 맞췄습니다(기존 오두막과 같은 위치).

루트 `BoxCollider`도 새 몸집에 맞춰 center (0.02, 2.55, 1.34) / size (5.45, 5.11, 7.07)로
키웠습니다. 깃발(`House.BuildFlag`가 로컬 (0.18, 6.05, 2.2)에 런타임 생성)은 지붕 최고점
5.10m보다 위라 그대로 보입니다 — 기둥 아래쪽 0.6m만 지붕에 묻혀 지붕에 꽂힌 모양이 됩니다.

---

## Suriyun — Whale (캐릭터)

경로: `Assets/ThirdPartyUsed/Suriyun/Whale/Prefab/`

| 제목 | 카테고리 | 카탈로그 ID |
|---|---|---|
| Whale01 ~ Whale09 | 캐릭터 | `WHALE_01` ~ `WHALE_09` |
| Whale010 ~ Whale025 | 캐릭터 | `WHALE_10` ~ `WHALE_25` |

프리팹 이름의 숫자 자릿수가 일정하지 않다(`Whale09` 다음이 `Whale010`). 카탈로그 ID는
`WHALE_01`~`WHALE_25`로 두 자리로 맞춰져 있으니, 파일 이름으로 찾을 때 헷갈리지 말 것.
배회 동작은 런타임에 `WhaleBootstrap`이 붙인다.

## Suriyun — Pspsps Cat (캐릭터)

경로: `Assets/ThirdPartyUsed/Suriyun/Pspsps/Prefab/Characters/`

| 제목 | 카테고리 | 카탈로그 ID |
|---|---|---|
| Chibi_Cat_00 ~ Chibi_Cat_09 | 캐릭터 | `CAT_00` ~ `CAT_09` |

벤더 프리팹에 애니메이터 컨트롤러가 연결 안 되어 있어서 원본에 한 번 채워 넣은 뒤 반출한
것들이다. 배회 동작은 `CatBootstrap`이 런타임에 붙이고, `applyRootMotion`은 반드시 꺼야
한다(자세한 경위는 [THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md) 참고).

## Hovl Studio — Toon Projectiles (FX)

경로: `Assets/ThirdPartyUsed/Hovl Studio/Toon projectiles/Prefabs/`

| 제목 | 카테고리 | 카탈로그 ID | 쓰는 곳 |
|---|---|---|---|
| Flash 1 | FX | `FX_HOVL_MUZZLE` | `HitscanGun.SpawnMuzzleFlash` (총구 화염) |
| Hit 1 | FX | `FX_HOVL_HIT` | `HitscanGun.SpawnImpact`, `PickupStunWeapon.CreateHitFlash`, 폭발 지점 보조 임팩트 |
| Projectile 7 fire | FX | `FX_HOVL_PROJECTILE_TRAIL` | `PF_Rocket.prefab`의 `HovlTrail` 자식 (순수 비주얼 트레일) |

로직 컴포넌트(`HS_ProjectileMover` 등)는 쓰지 않고 비주얼만 쓴다.

## VFX Impact 무료판 (Wallcoeur) (FX)

경로: `Assets/ThirdPartyUsed/VFXPACK_IMPACT_WALLCOEUR_FreeVersion/00_Prefab/0_Classic/`

| 제목 | 카테고리 | 카탈로그 ID | 쓰는 곳 |
|---|---|---|---|
| VFX_Classic_03 | FX | `FX_VFXIMPACT_EXPLOSION_CORE` | `RocketProjectile.Explode`, `NukeStrike.Detonate` (코믹풍 BOOM 섬광) |
| VFX_Classic_04 | FX | `FX_VFXIMPACT_EXPLOSION_RING` | 위와 동일 (스파이크 링) |

머티리얼 82개는 Built-in RP → `Universal Render Pipeline/Particles/Unlit`로 변환 완료된
상태다.

---

## AllSky (rpgwhitelock) — 스카이박스 (2026-09-09 반출)

낮/저녁/밤 × 날씨 10종이 쓰는 Equirect(`Skybox/Cubemap`) 머티리얼과 그 텍스처만 골라 옮겼다.
선정 기준과 시간대 규칙은 `Assets/Game/Features/Environment/Config/WeatherConfig.asset` 과
`SkyClock.SkyPhaseOf` 가 원본이고, 이 표는 무엇이 저장소에 있는지의 기록이다.
`.png` 는 `Client/.gitattributes` 의 `assets/thirdpartyused/**/*.png` 규칙으로 LFS 를 탄다.

| 머티리얼 (하위 경로) | 용도 |
|---|---|
| `Day Sun Mid/Day Sun Mid Clear/Day Sun Mid Clear Equirect.mat` | 맑음 낮 |
| `Day Sun Mid/Day Sun Mid FogHigh/Day Sun Mid FogHigh Equirect.mat` | 안개 낮 |
| `Day Sun Mid/Day Sun Mid Overcast1/Day Sun Mid Overcast1 Equirect.mat` | 흐림 낮 |
| `Day Sun Mid/Day Sun Mid SimpleCloudLayer/Day Sun Mid SimpleCloudLayer Equirect.mat` | 구름 낮 |
| `Day Sun Mid/Day Sun Mid StormyCumulus/Day Sun Mid StormyCumulus Equirect.mat` | 폭풍 낮 |
| `Day Sun Sunset/Day Sun Sunset Clear/Day Sun Sunset Clear Equirect.mat` | 맑음 저녁 · 노을(날씨) 낮 |
| `Day Sun Sunset/Day Sun Sunset EpicHigh 3/Day Sun Sunset EpicHigh Equirect.mat` | 흐림·비 저녁 |
| `Day Sun Sunset/Day Sun Sunset SimpleCloudLayer 2/Day Sun Sunset SimpleCloudLayer Equirect.mat` | 구름 저녁 |
| `Day Sun Sunset/Day Sun Sunset Summersky/Day Sun Sunset Summersky Equirect.mat` | 안개 저녁 |
| `Day Twilight/Day Sun Twilight Clear/Day Sun Twilight Clear Equirect.mat` | 눈 저녁 · 황혼(날씨) 낮 |
| `Epic/Epic Sunset B/Epic Sunset B Equirect.mat` | 노을(날씨) 밤 |
| `Epic/Epic_SunsetDark/Epic_SunsetDark Equirect.mat` | 폭풍 저녁 |
| `Haze/Haze_ColdIncomingSnow/Haze_ColdIncomingSnow Equirect.mat` | 눈 낮 |
| `Mammatus/Mammatus Day Dark/Mammatus Day Dark Equirect.mat` | 비 낮 |
| `Night Moon Mid/Night Moon Mid BrewingStorm/Night Moon Mid BrewingStorm Equirect.mat` | 비 밤 |
| `Night Moon Mid/Night Moon Mid FogHigh/Night Moon Mid FogHigh Equirect.mat` | 안개 밤 |
| `Night Moon Mid/Night Moon Mid Heavy/Night Moon Mid Heavy Equirect.mat` | 눈 밤 |
| `Night Moon Mid/Night Moon Mid Overcast 1/Night Moon Mid Overcast 1 Equirect.mat` | 흐림 밤 |
| `Night Skyglow/Night Skyglow crepuscularstyle/Night Skyglow crepuscularstyle Equirect.mat` | 황혼(날씨) 밤 |
| `Space/Space Planet A/Space Planet A Equirect.mat` | 우주(날씨) 밤 |
| `Space/Space Starfield/Starfield Equirect.mat` | 우주(날씨) 낮 |
| `Space/Space_InTheVortex/AllSky_Space_InTheVortex Equirect.mat` | 폭풍 밤 |
| `Space/Space_Nebula_BlueRed/Space_Nebula_BlueRed Equirect.mat` | 맑음 밤 |
| `Space/Space_Nebula_NuminousGlow/Space_Nebula_NuminousGlow Equirect.mat` | 구름 밤 |

합계 머티리얼 24개 · 텍스처 약 144장 · 약 424MB (LFS).

## NASA 공공저작물 — 해·달 원반 텍스처 (2026-09-09)

`Assets/Game/Features/Environment/Textures/` 에 둔다. NASA 이미지는 저작권이 없는 공공저작물이다
(출처 표기만 권장). `Game/Environment/SkyBody` 셰이더가 읽는다.

| 파일 | 출처 | 쓰임 |
|---|---|---|
| `Env_Moon_LROC_Color_1k.jpg` | NASA SVS *CGI Moon Kit*, LRO/LROC 색 지도 1k (svs.gsfc.nasa.gov/4720) | 달 원반. 등장방형 지도를 구면으로 투영 |
| `Env_Sun_SDO_AIA304.jpg` | NASA SDO/AIA 304Å 최신 이미지 (sdo.gsfc.nasa.gov) | 해 원반 표면 무늬. 파장별 가짜색이라 채도를 낮춰 씀 |

---

## 아직 아무것도 안 쓰는 팩

Synty POLYGON 계열 중 PolygonNature 외(고대 제국·제네릭·바이옴·파티클), ithappy Arctic,
Cute Humanoid Animals, Town Music Pack Volume 2,
ARTnGAME Sky Master는 반출한 파일이 하나도 없다(= 저장소에 없다). 각 팩의 상태와 주의사항은
[THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md)의 "아직 안 쓰는 팩" 절에 정리되어 있다.
