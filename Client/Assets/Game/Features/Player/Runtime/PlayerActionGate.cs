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
    /// <summary>Offline item test scenes may use equipped items during the day.</summary>
    public static bool AllowOfflineItemPlaytest { get; set; }
    /// <summary>전체 화면 UI(아침 평가 등)가 마우스를 쓰는 동안 true입니다.
    ///
    /// 이것만 상태로 들고 있습니다 - UI는 "지금 열려 있는가"를 밖에서 물어볼 방법이
    /// 마땅치 않기 때문입니다. 대신 켜는 곳과 끄는 곳이 UIBase의 OnOpened/OnClosed
    /// 한 쌍뿐이라 어긋날 여지가 없습니다.</summary>
    private static bool _isUIBlocking;
    /// <summary>ESC 메뉴가 열려 있는 동안 게임플레이 입력을 차단합니다.</summary>
    public static bool IsMenuBlocking { get; set; }
    /// <summary>채팅 입력란이 키보드를 소유하는 동안 게임플레이 입력을 차단합니다.</summary>
    public static bool IsChatBlocking { get; set; }

    /// <summary>
    /// 페이즈 전환 컷신이 도는 중입니다(<see cref="PhaseTransitionCutscene"/>).
    /// </summary>
    /// <remarks>
    /// <b>메뉴와 따로 두는 이유.</b> 컷신 동안 <see cref="IsMenuBlocking"/>을 켜서 쓰면,
    /// 그 사이에 플레이어가 ESC 로 메뉴를 열었다 닫는 순간 메뉴 쪽이 그것을 끕니다 —
    /// 컷신은 아직 도는데 조작이 풀립니다. 소유자가 다르면 깃발도 달라야 합니다.
    /// </remarks>
    private static bool _phaseCutscenePlaying;
    public static bool IsCutscenePlaying
    {
        // 낙사 암전이 도는 동안은 조작을 받지 않습니다 — 화면이 닫히는 사이에
        // 걷게 두면 복귀 지점이 아니라 엉뚱한 자리에서 깨어납니다.
        // 아침 결과 컷신은 결과 패널이 열린 동안 켭니다 — 패널 버튼이나 A/D가
        // 캐릭터 조작으로 함께 처리되면 컷신이 끝났을 때 엉뚱한 자리에 서 있습니다.
        // 대기방에서 들어올 때 도는 입장 연출도 같습니다 — 카메라가 내려오는
        // 4초 동안 걷거나 공격하면, 연출이 끝났을 때 엉뚱한 자리에 서 있습니다.
        // 각자 자기 클라이언트의 연출 동안만 잠기므로 참가자 전원에게 적용됩니다.
        get => _phaseCutscenePlaying || MatchArrivalCamera.IsPlaying ||
               FallTransitionPresenter.IsPlaying || EvaluationCutscene.IsBrowsing;
        set => _phaseCutscenePlaying = value;
    }

    /// <summary>
    /// 지금 화면이 플레이어의 것이 아닙니다 — 메뉴·채팅이 떠 있거나 컷신이 도는
    /// 중입니다.
    /// </summary>
    /// <remarks>
    /// 시선과 이동을 막는 쪽은 이것을 봅니다. 셋을 따로 확인하면 하나를 빠뜨려
    /// "컷신 중에 화면은 하늘인데 캐릭터는 걸어가는" 상태가 생깁니다.
    /// </remarks>
    public static bool IsInputSuspended =>
        IsMenuBlocking || IsChatBlocking || IsCutscenePlaying;

    public static bool IsUIBlocking
    {
        get => _isUIBlocking || IsInputSuspended;
        set => _isUIBlocking = value;
    }

    /// <summary>
    /// 현재 마우스 포인터가 Unity UI 위에 있는지 반환합니다. 버튼을 누르는 좌클릭이
    /// 캐릭터의 기본 공격이나 장착 아이템 사용으로 동시에 처리되지 않게 하는 공통 조건입니다.
    /// EventSystem이 없는 씬에서는 게임 입력을 막지 않습니다.
    /// </summary>
    public static bool IsPointerOverUI =>
        Cursor.lockState != CursorLockMode.Locked &&
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    private static StunnableActor _localStunnable;

    /// <summary>맨손 공격을 다시 낼 수 있게 되는 시각입니다.</summary>
    private static float _bareHandReadyAt;

    /// <summary>속박이 풀리는 시각입니다.</summary>
    private static float _movementBoundUntil;

    /// <summary>
    /// 속박 함정에 걸려 <b>이동만</b> 막힌 상태입니다.
    /// </summary>
    /// <remarks>
    /// 기절과 다릅니다. 기절은 조작 전체를 빼앗고 넘어지는 연출이 따르지만, 속박은
    /// 제자리에 묶어 둘 뿐입니다 — <b>시선을 돌리고 아이템을 쓰는 것은 그대로</b>
    /// 됩니다. 그래서 StunnableActor 를 쓰지 않고 따로 둡니다.
    /// </remarks>
    public static bool IsMovementBound => Time.time < _movementBoundUntil;

    /// <summary>속박이 풀리기까지 남은 시간(초)입니다. 표시용입니다.</summary>
    public static float MovementBoundRemaining =>
        Mathf.Max(0f, _movementBoundUntil - Time.time);

    /// <summary>
    /// 속박을 겁니다. 이미 걸려 있으면 <b>더 긴 쪽</b>이 남습니다.
    /// </summary>
    /// <remarks>
    /// 짧은 속박이 나중에 들어와 긴 속박을 덮으면, 함정을 연달아 밟은 사람이 오히려
    /// 빨리 풀려납니다.
    /// </remarks>
    public static void ApplyMovementBind(float seconds)
    {
        if (seconds <= 0f) return;

        float until = Time.time + seconds;
        if (until > _movementBoundUntil) _movementBoundUntil = until;
    }

    /// <summary>페이즈 전환처럼 즉시 풀어야 할 때 씁니다.</summary>
    public static void ClearMovementBind() => _movementBoundUntil = 0f;

    /// <summary>
    /// 지금이 싸울 수 있는 페이즈인지입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 그리기(낮)와 평가(아침)에는 아이템도 맨손도 쓰지 않습니다. 예전에는 이 조건이
    /// 아무 데도 없어서, 그 페이즈에 좌클릭하면 맨손 공격 입력이 그대로 호스트까지
    /// 갔습니다 — 아무 일도 일어나지 않으니 눈에 띄지 않았을 뿐, 패킷은 오갔습니다.
    /// </para>
    /// <para>
    /// 페이즈 개념이 없는 씬(무기 샌드박스·쇼케이스)에서는 <b>true</b>입니다. 없다는
    /// 이유로 막으면 그런 씬에서 무기가 영영 나가지 않습니다.
    /// </para>
    /// <para>
    /// <b>결투(데스매치)도 싸우는 페이즈입니다.</b> 결투는 페이즈 값으로 드러나지 않아
    /// 따로 봐야 합니다 — 서버 결투 페이즈는 <c>NetworkPhase</c>를 갱신하지 않은 채
    /// 결투장만 열고, 오프라인 결투는 아침(평가) 정산에서 시작합니다. 그래서 둘 다
    /// 아래 두 조건 중 어느 것도 만족하지 못해, 결투장에 내려가 놓고 맨손 공격조차
    /// 나가지 않았습니다.
    /// </para>
    /// </remarks>
    public static bool IsCombatPhase
    {
        get
        {
            PhaseController phase = PhaseController.Current;
            if (phase == null) return true;

            // 결투장이 서 있으면 페이즈와 무관하게 싸웁니다. 페이즈보다 먼저 봅니다.
            if (phase.IsDeathmatchRunning) return true;

            // 접속 중이면 서버가 정한 페이즈가 진실입니다. 로컬 낮밤 시계는 연출용이라
            // 서버와 한두 프레임 어긋날 수 있습니다.
            if (phase.HasNetworkPhase)
            {
                return phase.NetworkPhase == DrawingSessionPhase.Chaos;
            }

            return phase.CurrentPhase == GamePhase.Night;
        }
    }

    /// <summary>무기가 이번에 실제로 발사했고, 아직 입력으로 실려 나가지 않았습니다.</summary>
    private static bool _heldItemFiredPending;

    /// <summary>
    /// 무기가 <b>실제로 발사했음</b>을 알립니다. 각 무기의 발사 지점에서 부릅니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 예전에는 입력을 만들 때 무기에게 "지금 쿨타임 중이냐"고 물었습니다. 그런데 무기는
    /// <b>같은 프레임에 이미 자기 쿨타임을 걸어 둔</b> 상태라, 물으면 언제나 "쿨타임 중"이
    /// 돌아왔습니다. 그래서 발사 입력이 <b>한 번도 나가지 못했고</b>, 쏜 사람 화면에만
    /// 무기가 동작하고 남에게는 아무 일도 일어나지 않았습니다.
    /// </para>
    /// <para>
    /// 그래서 묻지 않고 <b>무기가 알려 주는</b> 방식으로 바꿉니다. 어느 쪽이 먼저 도는지와
    /// 무관해지고, 무기가 받아들인 클릭에 대해서만 입력이 나가므로 연타 도구도 무기의
    /// 쿨타임 이상으로는 패킷을 만들 수 없습니다.
    /// </para>
    /// </remarks>
    public static void NotifyHeldItemFired() => _heldItemFiredPending = true;

    /// <summary>발사 사실을 한 번만 꺼내 씁니다. 입력을 만드는 쪽이 부릅니다.</summary>
    public static bool ConsumeHeldItemFired()
    {
        bool fired = _heldItemFiredPending;
        _heldItemFiredPending = false;
        return fired;
    }

    /// <summary>맨손 공격이 아직 쿨타임 중입니다.</summary>
    public static bool IsBareHandOnCooldown => Time.time < _bareHandReadyAt;

    /// <summary>맨손 공격을 다시 사용할 수 있을 때까지 남은 시간(초)입니다.</summary>
    public static float BareHandCooldownRemaining =>
        Mathf.Max(0f, _bareHandReadyAt - Time.time);

    /// <summary>
    /// 맨손 공격이 실제로 나갔음을 알립니다. 호스트도 같은 간격으로 거절하므로, 여기서
    /// 재어 두면 거절당할 입력을 애초에 보내지 않습니다.
    /// </summary>
    /// <remarks>
    /// 무기와 달리 맨손에는 시간을 재 줄 컴포넌트가 없습니다. 그래서 <b>입력을 만들어
    /// 보내는 쪽</b>이 이 메서드로 알려 주고, 판단은 여기 한 곳에 둡니다.
    /// </remarks>
    public static void NotifyBareHandAttack()
    {
        _bareHandReadyAt = Time.time + BareHandAttack.CooldownSeconds;
    }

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
            // 싸우는 페이즈가 아니면 아무것도 나가지 않습니다. 쿨타임은 무기가 스스로
            // 재므로 여기서 보지 않습니다 — 보면 무기가 방금 걸어 둔 쿨타임에 걸려
            // 발사가 영영 나가지 못합니다.
            if (!IsCombatPhase && !AllowOfflineItemPlaytest)
            {
                return false;
            }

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
        CanUseHeldItem
        && !HeldItemUtility.IsEquipped
        && IsCombatPhase
        && !IsBareHandOnCooldown;

    /// <summary>줍기/놓기/그리기 같은 상호작용을 받을 수 있는지입니다.
    /// 평가 화면에서는 버튼을 누르다 E가 눌려도 반응하지 않아야 합니다.</summary>
    public static bool CanInteract => !IsUIBlocking && !IsIncapacitated;

    /// <summary>씬을 벗어날 때 UI 차단이 남지 않게 초기화합니다.</summary>
    public static void Reset()
    {
        IsUIBlocking = false;
        _bareHandReadyAt = 0f;
        _movementBoundUntil = 0f;
        _heldItemFiredPending = false;
    }
}
