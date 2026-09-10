using UnityEngine;
using UnityEngine.EventSystems;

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

    /// <summary>
    /// 현재 마우스 포인터가 Unity UI 위에 있는지 반환합니다. 버튼을 누르는 좌클릭이
    /// 캐릭터의 기본 공격이나 장착 아이템 사용으로 동시에 처리되지 않게 하는 공통 조건입니다.
    /// EventSystem이 없는 씬에서는 게임 입력을 막지 않습니다.
    /// </summary>
    public static bool IsPointerOverUI =>
        Cursor.lockState != CursorLockMode.Locked &&
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    private static StunnableActor _localStunnable;

    /// <summary>로컬 플레이어의 기절 판정기를 연결합니다. InGameEntryPoint가 조립 중에
    /// 한 번 호출합니다. 연결되지 않았으면 기절 조건은 항상 false로 봅니다.</summary>
    public static void BindLocalPlayer(StunnableActor stunnable)
    {
        _localStunnable = stunnable;
    }

    /// <summary>로컬 플레이어가 기절 중입니다(폭발/테이저 등).</summary>
    public static bool IsStunned =>
        _localStunnable != null && _localStunnable.IsStunned;

    /// <summary>기절했거나 폭발로 날아가는 중이라 조작을 받을 수 없는 상태입니다.
    /// 기절 타이머는 착지 후에야 시작되므로, 날아가는 동안도 함께 막아야 합니다.</summary>
    public static bool IsIncapacitated =>
        _localStunnable != null && _localStunnable.IsIncapacitated;

    /// <summary>이젤에서 그리는 중이거나 밤에 그림을 보강하는 중입니다.</summary>
    public static bool IsPainting => PaintingEasel.AnyPaintingActive;

    /// <summary>그림을 두 손으로 들고 있는 중입니다.</summary>
    public static bool IsCarryingPainting => PlayerInteractor.IsCarryingPainting;

    /// <summary>손에 든 아이템(총/바주카/클럽/테이저)을 쓸 수 있는지입니다.</summary>
    public static bool CanUseHeldItem =>
        !IsUIBlocking && !IsPointerOverUI && !IsPainting && !IsCarryingPainting && !IsIncapacitated;

    /// <summary>
    /// 지금 조준 중입니다 — 1인칭이거나, 3인칭에서 우클릭 견착에 들어가 있습니다.
    ///
    /// 로컬 카메라가 없는 씬(무기 샌드박스, 쇼케이스 등)에서는 <b>true</b>로 봅니다.
    /// 그런 씬에는 조준이라는 개념 자체가 없으므로, 여기서 false를 돌려주면 카메라를
    /// 붙이지 않았다는 이유만으로 무기가 영영 발사되지 않고 조준선도 뜨지 않습니다.
    /// </summary>
    public static bool IsAiming =>
        PlayerCameraController.Local == null || PlayerCameraController.Local.IsAiming;

    /// <summary>조준선을 화면에 띄울 수 있는지입니다. 아이템을 들고 있어도 3인칭에서
    /// 그냥 들고만 있으면 뜨지 않습니다 — 조준선은 조준 중이라는 표시이지 아이템을
    /// 들었다는 표시가 아닙니다.</summary>
    public static bool CanShowCrosshair =>
        HeldItemUtility.IsEquipped && CanUseHeldItem && IsAiming;

    /// <summary>원거리 무기를 지금 쏠 수 있는지입니다. 3인칭에서 조준하지 않고 들고만
    /// 있으면 좌클릭해도 나가지 않습니다. 근접무기는 이 조건을 보지 않고 바로 휘두릅니다.</summary>
    public static bool CanFireRangedWeapon => CanUseHeldItem && IsAiming;

    /// <summary>
    /// 지금 든 것으로 공격을 낼 수 있는지입니다. 좌클릭 한 번의 최종 판단입니다.
    ///
    /// 오프라인 무기는 자기 Update에서 이미 같은 조건을 보지만, 네트워크 발사는
    /// 무기를 거치지 않고 입력 패킷의 Fire edge로 곱바로 호스트에 갑니다. 그래서 두 경로가
    /// <b>같은 조건</b>을 보도록 여기에 모아 둡니다 — 나눠 두면 한쪽만 고쳐져
    /// "혼자할 땐 안 나가는데 접속하면 나가는" 증상이 납니다.
    /// </summary>
    public static bool CanAttackWithHeldItem
    {
        get
        {
            // 재장전 중에는 나가지 않습니다 — 단, <b>막 시작된</b> 재장전은 예외입니다.
            //
            // 마지막 탄을 쓰는 그 프레임에 무기가 자동 재장전을 걸기 때문입니다. 무기 Update와
            // 입력 샘플 생성 중 어느 쪽이 먼저 도는지는 Unity가 정하므로, 그냥 막으면
            // 절반의 확률로 탄창마다 마지막 한 발이 사라집니다.
            IWeaponAmmo ammo = HeldItemUtility.EquippedAmmo;
            if (ammo != null && ammo.IsReloading)
            {
                float justStartedWindow = Mathf.Max(0.02f, Time.deltaTime * 2f);
                bool justStarted = ammo.ReloadRemaining > ammo.ReloadDuration - justStartedWindow;
                if (!justStarted)
                {
                    return false;
                }
            }

            // 근접은 조준 없이 바로 휘두릅니다.
            return HeldItemUtility.IsRangedEquipped
                ? CanFireRangedWeapon
                : CanUseHeldItem;
        }
    }

    /// <summary>맨손 기본 공격이 가능한지입니다. 손에 아이템이 들려 있으면 그 아이템의
    /// 공격이 나가야 하므로 맨손 공격은 막습니다 - 이 조건을 별도 bool로 들고 있다가
    /// 겹쳐 쓰던 것이 원래 버그의 원인이었습니다.</summary>
    public static bool CanBasicAttack =>
        CanUseHeldItem && !HeldItemUtility.IsEquipped;

    /// <summary>줍기/놓기/그리기 같은 상호작용을 받을 수 있는지입니다.
    /// 평가 화면에서는 버튼을 누르다 E가 눌려도 반응하지 않아야 합니다.</summary>
    public static bool CanInteract => !IsUIBlocking && !IsIncapacitated;

    /// <summary>씬을 벗어날 때 UI 차단이 남지 않게 초기화합니다.</summary>
    public static void Reset()
    {
        IsUIBlocking = false;
    }
}
