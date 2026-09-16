using UnityEngine;

/// <summary>
/// 함정의 종류입니다. 하나의 함정 아이템이 우클릭으로 이 셋을 돌려 씁니다.
/// </summary>
/// <remarks>
/// 종류마다 <b>효과·개수·색</b>이 다르지만 설치·활성화·회수 절차는 같습니다. 그래서
/// 클래스를 셋으로 나누지 않고 이 값으로만 갈립니다 — 무기 20종을
/// <see cref="eWeaponBehavior"/> 셋으로 처리하는 것과 같은 방식입니다.
/// </remarks>
public enum eTrapKind
{
    /// <summary>함정이 아닙니다. 함정이 아닌 무기 정의의 기본값입니다.</summary>
    None = 0,

    /// <summary>밟은 사람의 화면을 어둡게 만듭니다. 4개까지 설치합니다.</summary>
    Vision = 1,

    /// <summary>밟은 사람을 제자리에 묶습니다. 2개까지 설치합니다.</summary>
    Bind = 2,

    /// <summary>밟은 사람과 주변을 폭발에 휘말리게 합니다. 1개만 설치합니다.</summary>
    Explosive = 3,
}

/// <summary>
/// 함정 종류에 딸린 표시 정보입니다.
/// </summary>
/// <remarks>
/// 색과 이름을 한곳에 두는 이유가 있습니다. 설치된 원판, 손에 든 아이템, HUD 세 곳이
/// 같은 색과 같은 이름을 써야 플레이어가 지금 무엇을 들고 있는지 헷갈리지 않습니다.
/// 세 곳에 따로 적어 두면 한 곳만 고쳐져 색이 어긋납니다.
/// </remarks>
public static class TrapKindInfo
{
    /// <summary>HUD와 줍기 안내에 그대로 나오는 이름입니다.</summary>
    public static string DisplayName(eTrapKind kind) => kind switch
    {
        eTrapKind.Vision => "시야 방해 함정",
        eTrapKind.Bind => "속박 함정",
        eTrapKind.Explosive => "폭발 함정",
        _ => "함정",
    };

    /// <summary>설치된 원판의 색입니다. 회색 원판을 기본으로 종류만 물들입니다.</summary>
    public static Color Color(eTrapKind kind) => kind switch
    {
        eTrapKind.Vision => new Color(0.18f, 0.18f, 0.22f),      // 어두운 남회색
        eTrapKind.Bind => new Color(0.30f, 0.48f, 0.78f),        // 파랑
        eTrapKind.Explosive => new Color(0.74f, 0.26f, 0.22f),   // 붉은색
        _ => new Color(0.55f, 0.55f, 0.55f),
    };

    /// <summary>한 번에 설치할 수 있는 개수입니다.</summary>
    public static int Capacity(eTrapKind kind) => kind switch
    {
        eTrapKind.Vision => 4,
        eTrapKind.Bind => 2,
        eTrapKind.Explosive => 1,
        _ => 0,
    };

    /// <summary>우클릭으로 다음 종류로 넘깁니다. 마지막에서 처음으로 돌아옵니다.</summary>
    public static eTrapKind Next(eTrapKind kind) => kind switch
    {
        eTrapKind.Vision => eTrapKind.Bind,
        eTrapKind.Bind => eTrapKind.Explosive,
        _ => eTrapKind.Vision,
    };
}
