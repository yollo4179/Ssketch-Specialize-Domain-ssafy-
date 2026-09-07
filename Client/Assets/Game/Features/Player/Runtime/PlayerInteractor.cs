using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 로컬 플레이어의 상호작용 진입점입니다. E는 IInteractable(그림 이젤 등) 시작/종료를,
/// F/Q/R은 CarryableObject 잡기·훔치기·밀기·던지기를 담당합니다 — 원본 DummyInteraction의
/// 두 키 체계(E=이젤, F=잡기)를 그대로 유지합니다. 그림을 훔치는 것(소유자가 아닌
/// Painting을 F로 잡는 것)은 <see cref="stealHoldDuration"/>초 동안 홀드해야 하며, 성공
/// 시 AlarmToast로 침입 경보가 뜹니다. 기절/블라스트 넘어짐 중엔 들고 있던 그림을 항상
/// 놓치고, 충분히 오래 들고 있던 도둑질이었다면 검거 경보가 뜹니다.
/// </summary>
public sealed class PlayerInteractor : MonoBehaviour
{
    [Header("Interact (E)")]
    [SerializeField] private float _interactSearchRadius = 2.5f;
    [SerializeField] private Vector3 _searchOriginOffset = new Vector3(0f, 1f, 0f);

    [Header("Carry (F/Q/R)")]
    [SerializeField] private float _carryRange = 3f;
    [SerializeField] private float _pushStrength = 4.5f;
    [SerializeField] private float _throwStrength = 7f;
    [SerializeField] private float _throwUpwardStrength = 1.5f;

    [Header("Theft")]
    [Tooltip("소유자가 아닌 Painting을 훔치기 전 F를 홀드해야 하는 시간(초).")]
    [SerializeField] private float _stealHoldDuration = 1f;
    [Tooltip("도둑질 판정 최소 누적 시간(초) — Painting.StolenHoldSeconds와 비교.")]
    [SerializeField] private float _theftDetectionSeconds = 2f;

    /// <summary>현재 들고 있는 게 Painting인 동안 true — 이동속도 페널티/아이템 잠금 등
    /// Combat의 아이템 잠금과 CharacterMotor의 이동속도 감속이 이 값을 사용합니다.</summary>
    public static bool IsCarryingPainting { get; private set; }

    private PlayerInputReader _inputReader;
    private Action<bool> _setMovementEnabled;
    private StunnableActor _selfStunnable;
    private CharacterMotor _motor;
    private Transform _holdPoint;
    private UI_InteractionPrompt _promptUI;

    private IInteractable _lockedInteractable;

    private CarryableObject _heldCarryable;
    private Rigidbody _heldBody;

    /// <summary>소켓에 매달면 부모 스케일이 곱해지므로 원래 크기를 기억해 둡니다.</summary>
    private Vector3 _heldOriginalScale = Vector3.one;
    private Collider _heldCollider;
    private float _stealHoldTimer;

    /// <summary>지금 훔치려고 홀드 중인 그림의 원장 ID입니다. 0이면 홀드 중이 아닙니다.</summary>
    private uint _theftPaintingId;

    private bool _wasDisruptedLastFrame;

    public void Configure(
        PlayerInputReader inputReader,
        OfflinePlayerController movementController,
        UI_InteractionPrompt promptUI = null)
    {
        if (movementController == null)
            throw new ArgumentNullException(nameof(movementController));

        Configure(inputReader, enabled => movementController.enabled = enabled, promptUI);
    }

    /// <summary>
    /// 호스트 권위 모드에서는 OfflinePlayerController를 켜고 끌 수 없으므로 이동 잠금
    /// 동작만 주입받습니다. false여도 host 입력 소스는 neutral tick을 계속 제출합니다.
    /// </summary>
    public void Configure(
        PlayerInputReader inputReader,
        Action<bool> setMovementEnabled,
        UI_InteractionPrompt promptUI = null)
    {
        _inputReader = inputReader
            ? inputReader
            : throw new ArgumentNullException(nameof(inputReader));
        _setMovementEnabled = setMovementEnabled
            ?? throw new ArgumentNullException(nameof(setMovementEnabled));
        // UI_InteractionPrompt는 InGameEntryPoint가 UI 시스템에 등록한 뒤 넘겨줍니다.
        // null이면(테스트 등) 프롬프트 표시만 조용히 건너뜁니다.
        _promptUI = promptUI;

        _selfStunnable = GetComponent<StunnableActor>();
        _motor = GetComponent<CharacterMotor>();

        // 들고 있는 것은 무기와 같은 소켓 방식으로 붙입니다 — 부모로 매달아 두면
        // Transform 계층이 알아서 따라오므로 추종 코드가 아예 필요 없습니다.
        // 예전에는 FixedUpdate(50Hz)에서 Lerp로 쫓아갔는데, 앵커는 Update에서 움직이고
        // 렌더는 그보다 훨씬 빨라서 매 프레임 뒤처진 위치가 보였습니다(떨림). 게다가
        // 감속 계수 때문에 한 스텝에 간격의 18%만 좁혀 이동 중엔 계속 끌려다녔습니다.
        if (_holdPoint == null)
        {
            GameObject anchor = new GameObject("CarryHoldPoint");
            _holdPoint = anchor.transform;
        }

        HeldItemUtility.SyncCarrySocketToCameraMode(transform, _holdPoint);
    }

    private void Update()
    {
        if (_inputReader == null)
        {
            return;
        }

        // 전체 화면 UI(아침 평가)가 떠 있는 동안에는 상호작용을 받지 않습니다.
        // 버튼을 누르다 E가 눌려 아이템을 줍는 일이 없어야 합니다.
        if (!PlayerActionGate.CanInteract)
        {
            // 원장에도 알려야 그림이 "훔치는 중"으로 묶인 채 남지 않습니다.
            CancelTheftHold();

            if (_promptUI != null)
            {
                _promptUI.HidePrompt();
            }

            return;
        }

        PlayerInputFrame frame = _inputReader.ReadFrame();

        UpdateDrawing(frame);
        UpdateInteract(frame);
        UpdateHeldItemHotkeys();
        UpdateCarry(frame);
        CheckCarryDisruption();
        UpdateInteractionPrompt();
    }

    // ---- Interaction prompt HUD ----

    /// <summary>매 프레임 "지금 뭘 누르면 뭐가 되는지" 안내 문구를 갱신합니다. 우선순위:
    /// 그리는 중이면 종료 안내 > 범위 내 IInteractable > 범위 내 CarryableObject(F) >
    /// 들고 있는 중이면 놓기 안내 > 없으면 숨김.</summary>
    /// <summary>지금 어떤 키로 무엇이 되는지 안내합니다.
    ///
    /// E(집기/상호작용)와 F(그리기/보강)는 동시에 가능할 수 있으므로 각각의 문구를 모아
    /// 한 줄로 합칩니다 — 밤에 자기 그림 앞이면 "E 들기"와 "F 보강"이 둘 다 됩니다.
    /// 아이템 안내는 주변에 아무 대상도 없을 때만 띄우는 최후순위입니다. 밤에는 거의 항상
    /// 아이템을 들고 있어서, 이걸 위로 두면 그림 안내를 완전히 가려버립니다.</summary>
    private void UpdateInteractionPrompt()
    {
        if (_promptUI == null)
        {
            return;
        }

        if (_lockedInteractable != null)
        {
            _promptUI.ShowPrompt(_lockedInteractable.InteractPromptText);
            return;
        }

        // 무언가를 들고 있는 동안에는 그 안내가 최우선입니다. 그림만 들 수 있던 때는
        // 문구가 "그림"으로 고정이었지만, 이제 고양이·고래도 들 수 있어 대상 이름을 씁니다.
        if (_heldCarryable != null)
        {
            _promptUI.ShowPrompt(
                "E : " + HeldCarryableName() + " 놓기 · R : 던지기");
            return;
        }

        Vector3 origin = transform.position + _searchOriginOffset;

        string drawHint = null;
        IInteractable surface = FindNearestInteractable(origin, drawSurfacesOnly: true);
        if (surface != null)
        {
            drawHint = surface.InteractPromptText;
        }

        string interactHint = ResolveInteractHint(origin);

        if (interactHint != null || drawHint != null)
        {
            _promptUI.ShowPrompt(
                interactHint != null && drawHint != null
                    ? interactHint + " · " + drawHint
                    : interactHint ?? drawHint);
            return;
        }

        if (HeldItemUtility.IsEquipped)
        {
            _promptUI.ShowPrompt("E : 아이템 내려놓기 · 1 : 맨손 · 2 : 아이템");
            return;
        }

        if (HeldItemUtility.IsHolstered)
        {
            _promptUI.ShowPrompt("2 : 아이템 다시 들기");
            return;
        }

        _promptUI.HidePrompt();
    }

    /// <summary>들고 있는 것의 이름입니다. 그림은 Painting이 있으면 바로 알 수 있고,
    /// 나머지는 CarryableObject가 들고 있는 이름을 씁니다.</summary>
    private string HeldCarryableName()
    {
        if (_heldCarryable == null) return "물건";
        return _heldCarryable.GetComponent<Painting>() != null
            ? "그림"
            : _heldCarryable.DisplayName;
    }

    /// <summary>E 키로 지금 무엇이 되는지 한 줄로 돌려줍니다. 없으면 null입니다.
    /// 일반 상호작용 대상이 그림 집기보다 우선인데, 이는 UpdateInteract의 실제 처리
    /// 순서와 같아야 안내와 동작이 어긋나지 않습니다.</summary>
    private string ResolveInteractHint(Vector3 origin)
    {
        IInteractable interactable = FindNearestInteractable(origin, drawSurfacesOnly: false);
        if (interactable != null)
        {
            return interactable.InteractPromptText;
        }

        CarryableObject carryable = FindNearestCarryable();
        if (carryable == null)
        {
            return null;
        }

        Painting painting = carryable.GetComponent<Painting>();
        if (painting == null)
        {
            return "E : " + carryable.DisplayName + " 집기";
        }

        bool isTheft = !MatchIdentity.IsLocal(painting.OwnerLabel);
        return isTheft
            ? "E : 길게 누르기 - " + painting.OwnerLabel + "의 그림 훔치기"
            : "E : 내 그림 들기";
    }

    /// <summary>
    /// 들고 있는 것의 위치는 부모 계층이 처리하므로 여기서는 <b>소켓만</b> 현재 시점에
    /// 맞춥니다(3인칭이면 몸통 아래, 1인칭이면 카메라 아래).
    ///
    /// LateUpdate인 이유: 캐릭터 이동·회전이 모두 끝난 뒤에 맞춰야 한 프레임 늦게 따라오는
    /// 현상이 없습니다. 무기 소켓도 같은 시점에 갱신합니다.
    /// </summary>
    private void LateUpdate()
    {
        HeldItemUtility.SyncCarrySocketToCameraMode(transform, _holdPoint);

        if (_heldCarryable == null || _holdPoint == null)
        {
            return;
        }

        // 물리나 다른 스크립트가 건드렸을 경우를 대비해 매 프레임 제자리에 고정합니다.
        Transform held = _heldCarryable.transform;
        if (held.parent != _holdPoint)
        {
            held.SetParent(_holdPoint, false);
        }

        held.localPosition = Vector3.zero;
        held.localRotation = Quaternion.identity;
    }

    // ---- Interact (E) ----

    /// <summary>E 키 - 아이템 줍기/내려놓기, 그림 들기/놓기, 일반 상호작용을 담당합니다.
    /// 예전에는 그림 들기가 F로 따로 있었지만 아이템 줍기(E)와 어긋나서 E로 통일했습니다.
    /// 그리기와 보강은 F(UpdateDrawing)로 분리되어 있습니다.
    /// 우선순위: 일반 상호작용 대상 > 그림 집기 > 손에 든 아이템 내려놓기.</summary>
    private void UpdateInteract(PlayerInputFrame frame)
    {
        // 그리기/보강(F)으로 잠긴 동안에는 E를 받지 않습니다. 그 외 대상이 이동을
        // 잠갔다면 시작한 키인 E로 풀어 줍니다.
        if (_lockedInteractable != null)
        {
            if (_lockedInteractable is IDrawInteractable)
            {
                return;
            }

            if (frame.GetState(ePlayerInputAction.Interact) == eKeyState.Down)
            {
                _lockedInteractable.Interact();
            }

            if (!_lockedInteractable.HoldsInteractorInPlace)
            {
                _lockedInteractable = null;
                _setMovementEnabled(true);
            }

            return;
        }

        eKeyState interactState = frame.GetState(ePlayerInputAction.Interact);
        bool interactDown = interactState == eKeyState.Down;
        bool interactHeld = interactDown || interactState == eKeyState.Pressing;

        // 그림을 들고 있으면 E로 내려놓습니다.
        if (_heldCarryable != null)
        {
            // 기절·비활성으로 놓치는 경로는 그대로 로컬 처리입니다. 사람이 누른
            // 것만 서버 확정을 거칩니다.
            if (interactDown && !CarryArbiter.HandleRelease(_heldCarryable))
            {
                Drop();
            }

            return;
        }

        Vector3 origin = transform.position + _searchOriginOffset;
        IInteractable interactable = FindNearestInteractable(origin, drawSurfacesOnly: false);
        if (interactable != null)
        {
            if (interactDown)
            {
                interactable.Interact();
                if (interactable.HoldsInteractorInPlace)
                {
                    _lockedInteractable = interactable;
                    _setMovementEnabled(false);
                }
            }

            return;
        }

        // 남의 그림은 홀드 판정이 있으므로 눌린 상태도 함께 넘깁니다.
        CarryableObject nearestCarryable = FindNearestCarryable();
        if (nearestCarryable != null)
        {
            HandleNotHolding(nearestCarryable, interactHeld, interactDown);
            return;
        }

        CancelTheftHold();

        // 마지막으로, 손에 아이템이 있으면 그 자리에 내려놓습니다. 맨손 상태(1번으로
        // 넣어 둔 상태)에서는 내려놓지 않습니다 - 2번으로 꺼낸 뒤 놓아야 일관됩니다.
        if (interactDown && HeldItemUtility.IsEquipped)
        {
            HeldItemUtility.DropCurrent();
        }
    }

    /// <summary>F 키 - 낮의 이젤 그리기와 밤의 그림 보강을 담당합니다.
    /// 그림 들기가 E로 옮겨가면서 비게 된 Carry(F) 바인딩을 재사용합니다 -
    /// InputActionAsset은 그대로 두고 의미만 바꿨습니다.</summary>
    private void UpdateDrawing(PlayerInputFrame frame)
    {
        bool drawDown = frame.GetState(ePlayerInputAction.Carry) == eKeyState.Down;

        if (_lockedInteractable != null)
        {
            // 그리는 면이 아닌 대상이 잠갔다면 E(UpdateInteract)가 처리합니다.
            if (!(_lockedInteractable is IDrawInteractable))
            {
                return;
            }

            if (drawDown)
            {
                _lockedInteractable.Interact();
            }

            if (!_lockedInteractable.HoldsInteractorInPlace)
            {
                _lockedInteractable = null;
                _setMovementEnabled(true);
            }

            return;
        }

        // 그림을 든 채로는 그릴 수 없습니다.
        if (!drawDown || _heldCarryable != null)
        {
            return;
        }

        Vector3 origin = transform.position + _searchOriginOffset;
        IInteractable surface = FindNearestInteractable(origin, drawSurfacesOnly: true);
        if (surface == null)
        {
            return;
        }

        surface.Interact();
        if (surface.HoldsInteractorInPlace)
        {
            _lockedInteractable = surface;
            _setMovementEnabled(false);
        }
    }

    /// <param name="drawSurfacesOnly">true면 그리는 면(IDrawInteractable)만, false면
    /// 그 외 대상만 찾습니다 - E와 F가 서로의 대상을 잡지 않게 하기 위함입니다.</param>
    private IInteractable FindNearestInteractable(Vector3 origin, bool drawSurfacesOnly)
    {
        Collider[] hits = Physics.OverlapSphere(origin, _interactSearchRadius);

        IInteractable nearest = null;
        float nearestDistance = float.MaxValue;

        foreach (Collider hit in hits)
        {
            IInteractable candidate = hit.GetComponentInParent<IInteractable>();
            if (candidate == null)
            {
                continue;
            }

            if (candidate is IDrawInteractable != drawSurfacesOnly)
            {
                continue;
            }

            if (!candidate.CanInteract(transform.position))
            {
                continue;
            }

            float distance = Vector3.Distance(transform.position, hit.transform.position);
            if (distance > candidate.InteractionRange || distance >= nearestDistance)
            {
                continue;
            }

            nearest = candidate;
            nearestDistance = distance;
        }

        return nearest;
    }

    // ---- Carry / Steal / Push / Throw (F/Q/R) ----

    /// <summary>집기와 놓기는 E(UpdateInteract)로 옮겼습니다. 여기에는 밀기(Q)와
    /// 던지기(R)만 남습니다.</summary>
    private void UpdateCarry(PlayerInputFrame frame)
    {
        // 무언가가 플레이어를 제자리에 묶어 둔 동안(그리기, 잠금장치 해제 QTE)에는
        // 밀기·던지기를 받지 않습니다. 특히 QTE는 R을 시퀀스 키로 쓰기 때문에,
        // 막지 않으면 해제를 시도하다 들고 있던 그림을 집어던지게 됩니다.
        if (_lockedInteractable != null)
        {
            return;
        }

        if (frame.GetState(ePlayerInputAction.Push) == eKeyState.Down && _heldCarryable == null)
        {
            PushNearest();
        }

        // R은 상황에 따라 나눠 씁니다. 그림을 든 상태와 아이템을 든 상태는 동시에
        // 성립할 수 없으므로(그림을 집으면 HeldItemUtility.Holster로 아이템이 내려감)
        // 새 키를 만들지 않고 하나로 처리합니다.
        //   그림 소지 중   → 던지기
        //   아이템 소지 중 → 재장전
        if (frame.GetState(ePlayerInputAction.Throw) == eKeyState.Down)
        {
            if (_heldCarryable != null)
            {
                Throw();
            }
            else if (PlayerActionGate.CanUseHeldItem)
            {
                IWeaponAmmo ammo = HeldItemUtility.EquippedAmmo;
                if (ammo != null)
                {
                    ammo.TryBeginReload();
                }
            }
        }
    }

    private void HandleNotHolding(
        CarryableObject nearest, bool carryHeld, bool carryPressedThisFrame)
    {
        Painting nearestPainting = nearest.GetComponent<Painting>();
        // 안내(ResolveInteractHint)와 같은 기준을 써야 "훔치기"라고 떠 놓고 그냥 집히는
        // 식의 어긋남이 생기지 않습니다.
        bool isTheft = nearestPainting != null
            && !MatchIdentity.IsLocal(nearestPainting.OwnerLabel);

        if (isTheft)
        {
            if (carryHeld)
            {
                // 홀드가 시작되는 순간 원장에 알립니다. 두 사람이 같은 그림을 동시에
                // 노리면 먼저 시작한 쪽만 진행되고, 늦은 쪽은 홀드가 아예 시작되지
                // 않습니다 — 예전에는 둘 다 각자 타이머를 돌리다 먼저 채운 쪽이 가져가
                // 화면상 진행률이 무의미했습니다.
                if (_theftPaintingId == 0)
                {
                    nearestPainting.EnsureRegistered();
                    uint candidateId = nearestPainting.PaintingId;

                    PaintingAuthorityService.Authority.RequestBeginTheft(
                        candidateId,
                        PaintingActors.LocalId,
                        result =>
                        {
                            if (result.IsSuccess)
                            {
                                _theftPaintingId = candidateId;
                            }
                        });
                }

                if (_theftPaintingId == 0)
                {
                    return;
                }

                _stealHoldTimer += Time.deltaTime;
                if (_stealHoldTimer >= _stealHoldDuration)
                {
                    TryGrab();
                    // 같은 집에 대한 침입은 한 줄로 합칩니다 — 밤에 절도가 연달아
                    // 일어나면 예전에는 뒤엣것이 앞엣것을 덮어써 경보가 유실됐습니다(CLI-009).
                    AlarmToast.Show(
                        "intrusion:" + nearestPainting.OwnerLabel,
                        "누군가 " + nearestPainting.OwnerLabel + "의 집에 침입했습니다.");
                    _stealHoldTimer = 0f;
                    _theftPaintingId = 0;
                }
            }
            else
            {
                CancelTheftHold();
            }
        }
        else
        {
            CancelTheftHold();
            if (carryPressedThisFrame)
            {
                TryGrab();
            }
        }
    }

    /// <summary>홀드를 도중에 놓았습니다. 원장에도 알려야 그림이 계속 "훔치는 중"으로
    /// 묶여 남이 손대지 못하는 상태가 되지 않습니다.</summary>
    private void CancelTheftHold()
    {
        _stealHoldTimer = 0f;

        if (_theftPaintingId == 0)
        {
            return;
        }

        PaintingAuthorityService.Authority.RequestCancelTheft(
            _theftPaintingId, PaintingActors.LocalId, null);
        _theftPaintingId = 0;
    }

    /// <summary>기절/블라스트 넘어짐이 시작되는 순간(엣지 트리거) 들고 있던 그림을
    /// 무조건 놓치고, 충분히 오래 훔친 상태였다면 검거 경보를 띄웁니다.</summary>
    private void CheckCarryDisruption()
    {
        IsCarryingPainting = _heldCarryable != null && _heldCarryable.GetComponent<Painting>() != null;

        // 그림을 든 동안의 이동속도 감속(기획서 2.2.1). 아래 조기 반환보다 먼저 밀어넣어야
        // 그림을 놓은 프레임에도 배율이 1로 복구됩니다.
        if (_motor != null)
        {
            _motor.SetCarrying(IsCarryingPainting);
        }

        if (!IsCarryingPainting)
        {
            _wasDisruptedLastFrame = false;
            return;
        }

        bool disrupted = _selfStunnable != null
            && (_selfStunnable.IsStunned || _selfStunnable.IsPhysicsTumbling);

        if (disrupted && !_wasDisruptedLastFrame)
        {
            Painting painting = _heldCarryable.GetComponent<Painting>();
            bool caught = painting != null
                && !MatchIdentity.IsLocal(painting.OwnerLabel)
                && painting.StolenHoldSeconds >= _theftDetectionSeconds;

            if (caught)
            {
                AlarmToast.Show("도둑이 " + painting.gameObject.name + "을(를) 든 채로 검거되었습니다.");
            }

            Drop();
        }

        _wasDisruptedLastFrame = disrupted;
    }

    /// <summary>획득한 아이템을 버리지 않고 맨손(1번)과 아이템(2번) 사이에서 전환합니다.
    /// 키 자체는 Input System의 Keyboard를 직접 읽습니다 — PlayerInputConfig의 Action으로
    /// 빼려면 InputActionAsset에 바인딩을 추가해야 하므로, 그 전까지의 임시 배선입니다.</summary>
    private void UpdateHeldItemHotkeys()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !HeldItemUtility.HasItem)
        {
            return;
        }

        // 그림을 든 동안에는 두 손이 차 있으므로 아이템 전환을 막습니다.
        // 붓질 중에도 막습니다 - 숫자키가 CanvasPainter의 팔레트 색 선택과 겹칩니다.
        // 제자리에 묶여 있는 동안(잠금장치 해제 QTE 등)도 같습니다.
        if (_heldCarryable != null
            || PaintingEasel.AnyPaintingActive
            || _lockedInteractable != null)
        {
            return;
        }

        if (keyboard.digit1Key.wasPressedThisFrame)
        {
            HeldItemUtility.Holster();
            return;
        }

        if (keyboard.digit2Key.wasPressedThisFrame)
        {
            HeldItemUtility.Unholster();
        }
    }

    private CarryableObject FindNearestCarryable()
    {
        Collider[] hits = Physics.OverlapSphere(
            transform.position, _carryRange, ~0, QueryTriggerInteraction.Ignore);

        CarryableObject nearest = null;
        float nearestDistance = float.MaxValue;

        foreach (Collider hit in hits)
        {
            CarryableObject candidate = hit.GetComponentInParent<CarryableObject>();
            if (candidate == null || candidate == _heldCarryable)
            {
                continue;
            }

            float distance = Vector3.Distance(transform.position, candidate.transform.position);
            if (distance >= nearestDistance)
            {
                continue;
            }

            nearest = candidate;
            nearestDistance = distance;
        }

        return nearest;
    }

    /// <summary>
    /// 집기를 <b>요청</b>합니다.
    ///
    /// 그림은 공유 상태라 이 자리에서 확정하지 않습니다 — 원장에 요청하고, 확정된
    /// 경우에만 손에 붙입니다 (ITM-019). 두 사람이 같은 그림을 동시에 집으면 먼저
    /// 커밋된 쪽만 성공하고, 진 쪽은 손이 비어 있는 채로 남습니다.
    ///
    /// 고양이·고래처럼 원장에 없는 물건은 예전처럼 바로 집습니다.
    /// </summary>
    private void TryGrab()
    {
        CarryableObject candidate = FindNearestCarryable();
        if (candidate == null)
        {
            return;
        }

        // 여러 명이 같은 물건을 노릴 수 있으면 여기서 바로 집지 않고 서버에 맡깁니다.
        // 중재자가 없으면(싱글·샌드박스) 예전처럼 즉시 집습니다.
        if (CarryArbiter.HandleGrab(candidate))
        {
            return;
        }

        Attach(candidate);
    }

    /// <summary>
    /// 실제로 손에 붙입니다. 서버 확정을 기다린 뒤 중재자가 부르는 진입점이기도 합니다.
    /// </summary>
    public void Attach(CarryableObject candidate)
    {
        if (candidate == null || _heldCarryable == candidate)
        {
            return;
        }

        Painting painting = candidate.GetComponent<Painting>();
        if (painting == null)
        {
            AttachCarryable(candidate);
            return;
        }

        painting.EnsureRegistered();
        PaintingAuthorityService.Authority.RequestCarry(
            painting.PaintingId,
            PaintingActors.LocalId,
            result =>
            {
                if (result.IsSuccess)
                {
                    AttachCarryable(candidate);
                }
            });
    }

    /// <summary>확정된 집기를 화면에 반영합니다. 상태는 이미 원장이 정했습니다.</summary>
    private void AttachCarryable(CarryableObject candidate)
    {
        // 그림은 두 손으로 들어야 하므로 아이템은 자동으로 넣어 둡니다. 바닥에 버리지
        // 않고 보관만 하며, 그림을 놓은 뒤 2번 키로 다시 꺼낼 수 있습니다.
        HeldItemUtility.Holster();

        _heldCarryable = candidate;
        _heldCarryable.IsHeld = true;
        _heldBody = candidate.GetComponent<Rigidbody>();
        _heldCollider = candidate.GetComponent<Collider>();

        _heldOriginalScale = candidate.transform.localScale;
        candidate.transform.SetParent(_holdPoint, false);
        candidate.transform.localPosition = Vector3.zero;
        candidate.transform.localRotation = Quaternion.identity;
        candidate.transform.localScale = _heldOriginalScale;

        if (!_heldBody.isKinematic)
        {
            _heldBody.linearVelocity = Vector3.zero;
            _heldBody.angularVelocity = Vector3.zero;
        }

        _heldBody.isKinematic = true;
        _heldBody.detectCollisions = false;

        StunnableActor stunnable = _heldBody.GetComponent<StunnableActor>();
        if (stunnable != null)
        {
            stunnable.CancelBlastTracking();
        }

        if (_heldCollider != null)
        {
            _heldCollider.enabled = false;
        }
    }

    private void Drop()
    {
        ReleaseHeldCarryable(Vector3.zero);
    }

    /// <summary>서버가 확정한 놓기를 반영합니다. 중재자가 부릅니다.</summary>
    public void ReleaseFromArbiter()
    {
        // 서버가 이미 놓기를 확정했고 PaintingNetworkBridge가 원장도 맞췄습니다.
        // 여기서 다시 RequestDrop을 보내면 Dropped 상태에 대한 중복 요청이 거절되어
        // _heldCarryable만 손에 남습니다. 표현만 분리합니다.
        DetachCarryable(Vector3.zero);
    }

    /// <summary>지금 들고 있는 것입니다. 중재자가 대상을 확인할 때 씁니다.</summary>
    public CarryableObject Held => _heldCarryable;

    private void Throw()
    {
        Camera activeCamera = Camera.main;
        Vector3 direction = activeCamera != null ? activeCamera.transform.forward : transform.forward;

        Vector3 launchVelocity = direction.normalized * _throwStrength + Vector3.up * _throwUpwardStrength;
        ReleaseHeldCarryable(launchVelocity);
    }

    /// <summary>
    /// 놓기를 <b>요청</b>합니다. 그림이면 원장 확정 뒤에야 손에서 떨어집니다.
    /// 기절 강제 드롭도 이 경로를 지납니다.
    /// </summary>
    private void ReleaseHeldCarryable(Vector3 launchVelocity)
    {
        if (_heldCarryable == null)
        {
            return;
        }

        Painting painting = _heldCarryable.GetComponent<Painting>();
        if (painting == null)
        {
            DetachCarryable(launchVelocity);
            return;
        }

        PaintingAuthorityService.Authority.RequestDrop(
            painting.PaintingId,
            PaintingActors.LocalId,
            result =>
            {
                // 실패하면 손에 그대로 둡니다. 화면과 원장이 어긋나지 않게 하려는 것이며,
                // 이 경우 다음 프레임에 다시 시도됩니다.
                if (result.IsSuccess)
                {
                    DetachCarryable(launchVelocity);
                }
            });
    }

    /// <summary>확정된 놓기를 화면에 반영합니다.</summary>
    private void DetachCarryable(Vector3 launchVelocity)
    {
        if (_heldCarryable == null)
        {
            return;
        }

        _heldCarryable.transform.SetParent(null, true);
        _heldCarryable.transform.localScale = _heldOriginalScale;

        if (_heldCollider != null)
        {
            _heldCollider.enabled = true;
        }

        _heldBody.isKinematic = false;
        _heldBody.detectCollisions = true;

        Rigidbody selfBody = GetComponent<Rigidbody>();
        _heldBody.linearVelocity = selfBody != null ? selfBody.linearVelocity : Vector3.zero;

        if (launchVelocity.sqrMagnitude > 0.01f)
        {
            _heldBody.AddForce(launchVelocity, ForceMode.VelocityChange);
        }

        _heldCarryable.IsHeld = false;
        _heldCarryable = null;
        _heldBody = null;
        _heldCollider = null;
    }

    private void PushNearest()
    {
        CarryableObject candidate = FindNearestCarryable();
        if (candidate == null)
        {
            return;
        }

        Rigidbody body = candidate.GetComponent<Rigidbody>();
        Vector3 direction = candidate.transform.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.01f)
        {
            direction = transform.forward;
        }

        direction = direction.normalized + Vector3.up * 0.18f;
        body.AddForce(direction * _pushStrength, ForceMode.VelocityChange);
    }

    private void OnDisable()
    {
        if (_heldCarryable != null)
        {
            Drop();
        }
    }
}
