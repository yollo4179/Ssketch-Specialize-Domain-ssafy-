public enum ePrefabId
{
    NONE = 0,

    LOCAL_PLAYER = 100,

    MAIN_MENU_VIEW = 200,
    LOADING_VIEW = 201,
    INTERACTION_PROMPT = 202,

    DAMAGE_TEXT = 300,
    FX_SPARK = 301,
    FX_TRACER = 302,
    FX_CUBE = 303,
    FX_RING = 304,

    DUMMY_TARGET = 400,

    ROCKET = 500,

    // 600~699: 환경/상호작용 오브젝트 — Pool.md/ASSET 분류기준문서에 정의되지 않은
    // 카테고리라 기존 대역(캐릭터/UI/이펙트/몬스터/투사체)과 겹치지 않게 새로 지정.
    COTTAGE = 600,
    PAINTING_STATION = 601,
    DAY_NIGHT_CONSOLE = 602,
    PICKUP_TASER = 603,
    PICKUP_CLUB = 604,
    PICKUP_PISTOL = 605,
    PICKUP_BAZOOKA = 606,
    DECOR_TREE = 607,
    DECOR_ROCK = 608,
    DECOR_BUSH = 609,
    NUKE_BUTTON = 610,
}
