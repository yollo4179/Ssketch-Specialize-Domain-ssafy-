public enum ePrefabId
{
    NONE = 0,

    LOCAL_PLAYER = 100,

    // 직접 만든 BlackCat을 조종 가능한 캐릭터로 쓴 것입니다. UnityChanPlayer와 같은
    // 부품 구성이고 비주얼만 다릅니다 — InGameEntryPoint의 "조종할 캐릭터"에서 고릅니다.
    LOCAL_PLAYER_BLACKCAT = 101,

    // 두 번째 치비 캐릭터. 원본 모델(Downloads/Bunny+final.blend)을 정리·리깅한 것입니다
    // — Tools/Blender/bunny_prepare.py → bunny_build.py.
    LOCAL_PLAYER_BUNNY = 102,

    // image (10)~(14) 콘셉트 시트로 신규 제작한 공통 Generic 리그 캐릭터 5종.
    LOCAL_PLAYER_DOG = 103,
    LOCAL_PLAYER_CAT = 104,
    LOCAL_PLAYER_CHICK = 105,
    LOCAL_PLAYER_BUNNY_CONCEPT = 106,
    LOCAL_PLAYER_PIG = 107,

    MAIN_MENU_VIEW = 200,
    LOADING_VIEW = 201,
    INTERACTION_PROMPT = 202,
    MORNING_REVIEW = 203,
    WEAPON_COOLDOWN = 204,

    DAMAGE_TEXT = 300,
    // 301(FX_SPARK)/303(FX_CUBE)/304(FX_RING) — 절차적 ExplosionEffect 전용이었으나 그
    // 클래스와 함께 삭제됐다. 번호는 재사용하지 않고 비워둔다.
    FX_TRACER = 302,
    // Hovl Studio Toon Projectiles(Assets/ThirdParty/Hovl Studio) 실제 에셋 이펙트.
    FX_HOVL_MUZZLE = 305,
    FX_HOVL_HIT = 306,
    FX_HOVL_PROJECTILE_TRAIL = 307,
    // VFX Impact 무료판(Assets/ThirdParty/VFXPACK_IMPACT_WALLCOEUR_FreeVersion) 실제
    // 에셋 이펙트 — 로켓/핵 폭발의 핵심 시각(코믹풍 BOOM 섬광 + 스파이크 링).
    FX_VFXIMPACT_EXPLOSION_CORE = 308,
    FX_VFXIMPACT_EXPLOSION_RING = 309,

    // 기절한 동안 머리 위에 도는 별(Epic Toon FX). 더미는 프리팹에 StunReaction이 박혀
    // 있지만, 고양이/고래는 서드파티 원본을 건드리지 않고 런타임에 컴포넌트를 붙이므로
    // 이펙트 원본을 카탈로그에서 꺼내 넘겨줘야 한다.
    FX_STUN_STARS = 310,

    // 밖에 떨어진 그림 위에 서는 빛기둥 메시(Synty PolygonParticleFX의 FX_LightRayRound_01).
    // 프리팹째 세우되 팩의 머티리얼은 쓰지 않는다 — 빌트인 레거시 셰이더라 URP에서
    // 분홍으로 보인다. 재질은 StolenArtworkBeacon이 URP/Lit로 직접 만들어 갈아 끼운다.
    FX_STOLEN_ARTWORK_BEAM = 311,

    DUMMY_TARGET = 400,

    // Suriyun Whale 팩(Assets/ThirdParty/Suriyun/Whale) 색상 변형 25종 — 전부 맵에 풀어놓는
    // 자유 배회형 NPC. 몬스터는 아니지만 "배회하는 생물" 대역이라 400번대에 이어 붙인다.
    WHALE_01 = 401,
    WHALE_02 = 402,
    WHALE_03 = 403,
    WHALE_04 = 404,
    WHALE_05 = 405,
    WHALE_06 = 406,
    WHALE_07 = 407,
    WHALE_08 = 408,
    WHALE_09 = 409,
    WHALE_10 = 410,
    WHALE_11 = 411,
    WHALE_12 = 412,
    WHALE_13 = 413,
    WHALE_14 = 414,
    WHALE_15 = 415,
    WHALE_16 = 416,
    WHALE_17 = 417,
    WHALE_18 = 418,
    WHALE_19 = 419,
    WHALE_20 = 420,
    WHALE_21 = 421,
    WHALE_22 = 422,
    WHALE_23 = 423,
    WHALE_24 = 424,
    WHALE_25 = 425,

    // Suriyun Pspsps Cat 팩(Assets/ThirdParty/Suriyun/Pspsps) 색상 변형 10종 — 고래와
    // 같은 이유로 배회형 NPC 대역에 이어 붙인다.
    CAT_00 = 426,
    CAT_01 = 427,
    CAT_02 = 428,
    CAT_03 = 429,
    CAT_04 = 430,
    CAT_05 = 431,
    CAT_06 = 432,
    CAT_07 = 433,
    CAT_08 = 434,
    CAT_09 = 435,

    // 직접 만든 고양이(ProjectDocs/Design/BLACKCAT_MODELING.md). CAT_00~09(서드파티
    // Pspsps 팩)를 대체합니다 — 예전 ID는 되돌릴 수 있게 남겨 둡니다.
    CAT_BLACK = 436,

    ROCKET = 500,

    // 600~699: 환경/상호작용 오브젝트 — Pool.md/ASSET 분류기준문서에 정의되지 않은
    // 카테고리라 기존 대역(캐릭터/UI/이펙트/몬스터/투사체)과 겹치지 않게 새로 지정.
    COTTAGE = 600,
    PAINTING_STATION = 601,
    DAY_NIGHT_CONSOLE = 602,
    // 603~606 은 비어 있습니다. 전기 충격기·야구방망이·권총·로켓런처가 쓰던 번호인데,
    // 무기 번호를 등급별 구간(660~700)으로 모으면서 그쪽으로 옮겼습니다. 여기는 환경·
    // 상호작용 오브젝트 대역이라 무기가 섞여 있을 자리가 아니었습니다.
    DECOR_TREE = 607,
    DECOR_ROCK = 608,
    DECOR_BUSH = 609,
    NUKE_BUTTON = 610,

    // 맵 장식(자연물). 절차적 프리미티브(DECOR_TREE/ROCK/BUSH) → polyperfect Nature_M →
    // Synty PolygonNature 순으로 갈아 왔다. 자연물을 Synty 에서 고르는 이유는
    // Docs/ASSET_SELECTION.md 0절. 이름은 polyperfect 시절 것이라 실제 프리팹과 종이
    // 살짝 다르다(OAK = SM_Tree_TallRound_01). 카탈로그가 진실이다.
    DECOR_TREE_OAK = 611,
    DECOR_TREE_ROUND = 612,
    DECOR_TREE_CONIFER = 613,
    DECOR_TREE_BIRCH = 614,
    DECOR_BUSH_BIG = 615,
    DECOR_SHRUB_ROUND = 616,
    DECOR_STONE_BIG = 617,
    DECOR_ROCKS_SMALL = 618,
    DECOR_SHRUB_FLOWERS = 619,
    DECOR_MUSHROOM = 620,

    // 맵 가장자리를 실제로 막는 경계 — 장식(DECOR_*)과 달리 콜라이더가 플레이어를
    // 막는 것이 목적이라 그대로 유지한다(콜라이더 제거하지 않음). 처음엔 펜스 벽으로
    // 만들었다가 "자연스러운 산과 나무로" 요청에 따라 산으로 교체 — BOUNDARY_WALL_*는
    // 더 이상 스폰되지 않지만 카탈로그 ID 자체는 남겨둔다(재사용 가능).
    BOUNDARY_WALL_SEGMENT = 621,
    BOUNDARY_WALL_PILLAR = 622,
    BOUNDARY_MOUNTAIN_A = 623,
    BOUNDARY_MOUNTAIN_B = 624,

    // 무기 20종이 공유하는 픽업 프리팹입니다. 종류별 차이(사거리·쿨타임·이펙트)는 전부
    // WeaponCatalog의 데이터라, 프리팹을 20개로 늘릴 이유가 없습니다 — 늘리면 밸런스를
    // 고칠 때마다 프리팹 20개를 열어야 합니다.
    PICKUP_CATALOG_WEAPON = 625,

    // 바닥에 까는 잔디·자갈·둔덕. 위의 DECOR_* 가 "서 있는 것"이라면 이쪽은 "깔리는
    // 것"이라 밴드가 따로다(MapLayoutConfig.GroundDetailRing). 바닥 텍스처만으로는
    // 눈높이에서 평평한 판으로 보여서, 지면에 붙는 덩어리를 흩뿌려 결을 만든다.
    DECOR_GRASS_TUFT = 626,
    DECOR_PEBBLES = 627,
    DECOR_GROUND_MOUND = 628,

    /// 풀밭을 구울 때 쓰는 풀 한 포기. 다른 DECOR_* 와 달리 이 프리팹은 씬에 그대로
    /// 서지 않습니다 — GrassFieldBootstrap 이 메쉬만 꺼내 수천 개를 한 덩어리로 굽습니다.
    DECOR_GRASS_FIELD = 629,
    DECOR_GRASS_FIELD_MID = 634,
    DECOR_GRASS_FIELD_TALL = 635,

    // 색이 다른 나무. Synty 팩은 같은 나무에 잎 재질만 바꿔 가을·벚나무를 만듭니다
    // (Leaves_01_Yellow/Brown, Leaves_Willow_01_Pink). 데모 씬이 그렇게 씁니다 —
    // 초록만 심으면 같은 팩이라도 밋밋해 보입니다. 프리팹은 우리가 만든 파생본입니다.
    DECOR_TREE_BIRCH_YELLOW = 636,
    DECOR_TREE_BIRCH_BROWN = 637,
    DECOR_TREE_WILLOW = 638,
    DECOR_TREE_WILLOW_PINK = 639,

    // 마을 랜드마크. 랜덤 스캐터로 뿌리는 장식(DECOR_*)과 달리 자리를 사람이
    // 정합니다 — 모닥불은 광장 한가운데, 급수탑은 개울 쪽처럼 의미가 있는 위치라
    // 매번 다른 곳에 나오면 마을로 안 읽힙니다. 좌표는 MapLayoutConfig.PlacedProps.
    LANDMARK_CAMPFIRE = 630,
    LANDMARK_WATER_TOWER = 631,
    LANDMARK_WINDMILL = 632,
    LANDMARK_WAGON = 633,

    // 연못. 물판·바닥·갈대·수련에 바위 테두리를 두른 파생 프리팹입니다. 테두리 바위의
    // 콜라이더가 살아 있어 플레이어가 물 위를 걸어 들어가지 못합니다 — 수영이 없는
    // 프로젝트라 통과되는 물은 없는 것만 못합니다.
    LANDMARK_POND = 645,

    // 마을 집. 기존 COTTAGE(600)는 프리미티브 조합이라 통나무 오두막 에셋으로 교체합니다.
    // 크기가 달라 두 종을 번갈아 씁니다(마을 네 채 = 큰 집 둘, 작은 집 둘).
    COTTAGE_CABIN_SMALL = 640,
    COTTAGE_CABIN_BIG = 641,

    // 지형 굴곡을 만드는 큰 것들. 나무·덤불(DECOR_TREE_*)과 밴드를 나눈 이유는 크기입니다 —
    // 바위 무리가 6m, 둔덕이 13m 라 스캐터 발자국 1.2m 로 뿌리면 길과 집을 덮습니다.
    DECOR_ROCK_CLUSTER = 642,
    DECOR_ROCK_PILE = 643,
    DECOR_GROUND_MOUND_LARGE = 644,

    // 아침 평가 기둥 — 그 라운드의 그림을 네 방향으로 걸어 두는 마을 한가운데 돌기둥
    // (ReviewPillar). 경계 담장 기둥(BOUNDARY_WALL_PILLAR)과 같은 polyperfect 프리팹을
    // 가리키지만 쓰임이 전혀 달라 ID를 따로 둡니다 — 담장 기둥을 다른 것으로 바꿀 때
    // 평가 기둥까지 같이 바뀌면 안 됩니다.
    REVIEW_PILLAR = 646,

    // 대기 마당 — 마을 아래(y -300)에 있는 별도 공간. 마당 전체가 프리팹 한 장이고
    // (바닥·산 링·화판 4개·거울 4개·돌아가는 승강장), WaitingYardBootstrap 이 그것을
    // 놓은 뒤 거울과 승강장에 값만 넣습니다.
    WAITING_YARD = 650,

    // 승강장. 마을과 마당 양쪽에 하나씩 서며 목적지는 코드가 넣습니다.
    // **임시 · 테스트용** — 정식 대기실 씬 흐름이 붙으면 함께 사라집니다.
    TELEPORT_PAD = 651,

    // 스킨 거울. 마당에 4개가 서고 거울마다 캐릭터 한 종을 맡습니다.
    SKIN_MIRROR = 652,

    // 대기방 준비 구역. 로컬 게스트가 영역 안에 있는 동안 서버 준비 상태를 유지합니다.
    READY_PAD = 653,


    // 평가 갤러리 — 라운드 결과를 컷신처럼 보여 주는 야외 전시장입니다. 넷이 소파에
    // 앉아 앞의 액자에 걸린 그림과 점수를 함께 봅니다. 지하 라운지를 접고 마을
    // 한가운데(0,0,0)로 올라왔습니다 — 자리는 EvaluationGalleryConfig 의 Origin 입니다.
    EVALUATION_GALLERY = 654,

    // 평가 결과 컷신의 점수·한줄평 패널입니다. EvaluationCutscene이 결과 페이즈 동안
    // 한 번 만들고 서버의 다음 페이즈 신호에서 함께 정리합니다.
    EVALUATION_RESULT_PANEL = 655,

    // ── 무기 번호 660~700 ────────────────────────────────────────────────
    //
    // 프리팹은 PICKUP_CATALOG_WEAPON(625) 하나를 전부 공유하고, 번호만 무기별로
    // 가집니다 — 스폰 알림과 2708 이 무기를 이 번호로 가리키기 때문입니다.
    // 625 하나로는 여러 종을 구분할 수 없습니다.
    //
    // <b>등급과 사용 여부로 구간을 나눕니다.</b> 예전에는 만들어진 순서대로 번호를
    // 붙여서, 번호만 봐서는 그 무기가 무엇인지 알 수 없었습니다.
    //
    //   660       맨손
    //   661~670   C 등급
    //   671~680   B 등급
    //   681~690   A 등급
    //   691~700   구현했지만 쓰지 않는 아이템
    //
    // 새 무기는 자기 등급 구간의 다음 빈 번호를 씁니다. 등급이 바뀌면 번호도 옮기고,
    // 옮긴 자리는 비워 둡니다(재사용 금지).

    // 맨손입니다. 줍는 물건이 아니라 PICKUP_ 접두사를 붙이지 않습니다.
    //
    // <b>번호가 0이면 안 됩니다.</b> 서버가 2707을 파싱할 때
    // HostAuthorityHandler.cpp 의 IsValidAttack 이 무기 엔티티와 무기 정의를
    // <b>둘 다</b> 0이면 패킷째로 버립니다. 그래서 맨손도 실재하는 번호가 필요합니다.
    // 무기 엔티티 자리에는 공격자 본인의 엔티티를 넣습니다
    // (HostAuthorityCombatPresenter.ResolveBareHandAttack).
    BARE_HAND = 660,

    // C 등급 (661~670)
    PICKUP_CLUB = 661,            // 야구방망이
    PICKUP_SMOKE_GRENADE = 662,   // 연막탄 — 터진 자리 주변을 연기로 채웁니다
    PICKUP_FLASHBANG = 663,       // 섬광탄 — 터진 자리를 보던 사람의 화면이 하얘집니다
    PICKUP_PADLOCK = 664,         // 자물쇠 — 미구현

    // B 등급 (671~680)
    PICKUP_PISTOL = 671,          // 권총
    PICKUP_TASER = 672,           // 전기 충격기 — 미구현, 구현 예정
    PICKUP_DOORLOCK = 673,        // 도어락 — 미구현
    PICKUP_MEDICINE = 674,        // 약 — 미구현

    // A 등급 (681~690)
    PICKUP_STUNGUN = 681,         // 스턴건
    PICKUP_BAZOOKA = 682,         // 로켓런처
    PICKUP_MOUNT = 683,           // 이동수단 — 미구현

    // 구현했지만 쓰지 않는 아이템 (691~700)
    //
    // 함정 3종은 동작이 전부 있으나 팀 결정으로 배포하지 않습니다. 등급(B)이 아니라
    // <b>쓰지 않는다</b>는 사실로 번호를 가릅니다 — 지급 대상을 고를 때 등급보다
    // 이쪽이 먼저 걸러져야 하기 때문입니다. 다시 쓰기로 하면 등급 구간으로 옮깁니다.
    PICKUP_TRAP_VISION = 691,
    PICKUP_TRAP_BIND = 692,
    PICKUP_TRAP_EXPLOSIVE = 693,
}
