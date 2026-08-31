/// <summary>
/// 좌클릭으로 지금 무엇을 할 수 있는지를 한곳에서 판단합니다.
///
/// 예전에는 <c>OfflinePlayerController.SuppressBasicAttack</c>이라는 정적 bool 하나를
/// 무기 3종, 이젤, 아침 평가 UI가 각자 켜고 껐습니다. 소유자가 여럿이라 나중에 쓴 쪽이
/// 앞의 값을 덮어썼고, 그래서 이런 버그가 났습니다.
///
///   무기 들기(true) → 그리기 시작(true) → 그리기 종료(false)
///   → 무기를 든 상태인데 맨손 공격 차단이 풀려, 좌클릭에 무기 발사와 기본 공격이 겹침
///
/// 아침 평가도 같은 경로였습니다(평가 시작 true → 평가 종료 false).
///
/// 그래서 상태를 들고 있지 않고 <b>매번 실제 소유자에게 물어보는</b> 방식으로 바꿉니다.
/// 조건이 겹쳐도 서로를 덮어쓸 수 없습니다.
/// </summary>
public static class PlayerActionGate
{
    /// <summary>전체 화면 UI(아침 평가 등)가 마우스를 쓰는 동안 true입니다.
    ///
    /// 이것만 상태로 들고 있습니다 - UI는 "지금 열려 있는가"를 밖에서 물어볼 방법이
    /// 마땅치 않기 때문입니다. 대신 켜는 곳과 끄는 곳이 UIBase의 OnOpened/OnClosed
    /// 한 쌍뿐이라 어긋날 여지가 없습니다.</summary>
    public static bool IsUIBlocking { get; set; }

    /// <summary>이젤에서 그리는 중이거나 밤에 그림을 보강하는 중입니다.</summary>
    public static bool IsPainting => PaintingEasel.AnyPaintingActive;

    /// <summary>그림을 두 손으로 들고 있는 중입니다.</summary>
    public static bool IsCarryingPainting => PlayerInteractor.IsCarryingPainting;

    /// <summary>손에 든 아이템(총/바주카/클럽/테이저)을 쓸 수 있는지입니다.</summary>
    public static bool CanUseHeldItem =>
        !IsUIBlocking && !IsPainting && !IsCarryingPainting;

    /// <summary>맨손 기본 공격이 가능한지입니다. 손에 아이템이 들려 있으면 그 아이템의
    /// 공격이 나가야 하므로 맨손 공격은 막습니다 - 이 조건을 별도 bool로 들고 있다가
    /// 겹쳐 쓰던 것이 원래 버그의 원인이었습니다.</summary>
    public static bool CanBasicAttack =>
        CanUseHeldItem && !HeldItemUtility.IsEquipped;

    /// <summary>줍기/놓기/그리기 같은 상호작용을 받을 수 있는지입니다.
    /// 평가 화면에서는 버튼을 누르다 E가 눌려도 반응하지 않아야 합니다.</summary>
    public static bool CanInteract => !IsUIBlocking;

    /// <summary>씬을 벗어날 때 UI 차단이 남지 않게 초기화합니다.</summary>
    public static void Reset()
    {
        IsUIBlocking = false;
    }
}
