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
    [SerializeField] private float _holdDistance = 1.35f;
    [SerializeField] private float _holdHeight = 1.05f;
    [SerializeField] private float _holdMoveSpeed = 10f;
    [SerializeField] private float _holdRotateSpeed = 8f;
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
    private OfflinePlayerController _movementController;
    private StunnableActor _selfStunnable;
    private CharacterMotor _motor;
    private Transform _holdPoint;
    private UI_InteractionPrompt _promptUI;

    private IInteractable _lockedInteractable;

    private CarryableObject _heldCarryable;
    private Rigidbody _heldBody;
    private Collider _heldCollider;
    private float _stealHoldTimer;
    private bool _wasDisruptedLastFrame;

    public void Configure(
        PlayerInputReader inputReader,
        OfflinePlayerController movementController,
        UI_InteractionPrompt promptUI = null)
    {
        _inputReader = inputReader
            ? inputReader
            : throw new ArgumentNullException(nameof(inputReader));
        _movementController = movementController
            ? movementController
            : throw new ArgumentNullException(nameof(movementController));
        // UI_InteractionPrompt는 InGameEntryPoint가 UI 시스템에 등록한 뒤 넘겨줍니다.
        // null이면(테스트 등) 프롬프트 표시만 조용히 건너뜁니다.
        _promptUI = promptUI;

        _selfStunnable = GetComponent<StunnableActor>();
        _motor = GetComponent<CharacterMotor>();

        if (_holdPoint == null)
        {
            GameObject anchor = new GameObject("CarryHoldPoint");
            _holdPoint = anchor.transform;
            _holdPoint.SetParent(transform, false);
            _holdPoint.localPosition = new Vector3(0f, _holdHeight, _holdDistance);
            _holdPoint.localRotation = Quaternion.identity;
        }
    }

    private void Update()
    {
        if (_inputReader == null)
        {
            return;
        }

        PlayerInputFrame frame = _inputReader.ReadFrame();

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

        Vector3 origin = transform.position + _searchOriginOffset;
        IInteractable interactable = FindNearestInteractable(origin);
        if (interactable != null)
        {
            _promptUI.ShowPrompt(interactable.InteractPromptText);
            return;
        }

        if (_heldCarryable != null)
        {
            _promptUI.ShowPrompt("F : 놓기");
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

        CarryableObject carryable = FindNearestCarryable();
        if (carryable != null)
        {
            Painting nearestPainting = carryable.GetComponent<Painting>();
            bool isTheft = nearestPainting != null && nearestPainting.OwnerLabel != "Player";
            _promptUI.ShowPrompt(isTheft
                ? "F : 누르고 있기 — " + nearestPainting.OwnerLabel + "의 그림 훔치기"
                : "F : 집기");
            return;
        }

        _promptUI.HidePrompt();
    }

    private void FixedUpdate()
    {
        if (_heldBody == null)
        {
            return;
        }

        float moveBlend = 1f - Mathf.Exp(-_holdMoveSpeed * Time.fixedDeltaTime);
        float rotateBlend = 1f - Mathf.Exp(-_holdRotateSpeed * Time.fixedDeltaTime);

        _heldBody.MovePosition(Vector3.Lerp(_heldBody.position, _holdPoint.position, moveBlend));
        _heldBody.MoveRotation(Quaternion.Slerp(_heldBody.rotation, _holdPoint.rotation, rotateBlend));
    }

    // ---- Interact (E) ----

    private void UpdateInteract(PlayerInputFrame frame)
    {
        bool interactDown = frame.GetState(ePlayerInputAction.Interact) == eKeyState.Down;

        if (_lockedInteractable != null)
        {
            if (interactDown)
            {
                _lockedInteractable.Interact();
            }

            if (!_lockedInteractable.HoldsInteractorInPlace)
            {
                _lockedInteractable = null;
                _movementController.enabled = true;
            }

            return;
        }

        if (!interactDown)
        {
            return;
        }

        Vector3 origin = transform.position + _searchOriginOffset;
        IInteractable interactable = FindNearestInteractable(origin);
        if (interactable == null)
        {
            // 상호작용할 대상이 없고 아이템을 손에 들고 있으면 그 자리에 내려놓습니다.
            // 맨손 상태(1번으로 넣어 둔 상태)에서는 내려놓지 않습니다 — 2번으로 다시
            // 꺼낸 뒤 놓아야 "손에 든 것을 놓는다"는 조작이 일관됩니다.
            if (HeldItemUtility.IsEquipped)
            {
                HeldItemUtility.DropCurrent();
            }

            return;
        }

        interactable.Interact();
        if (interactable.HoldsInteractorInPlace)
        {
            _lockedInteractable = interactable;
            _movementController.enabled = false;
        }
    }

    private IInteractable FindNearestInteractable(Vector3 origin)
    {
        Collider[] hits = Physics.OverlapSphere(origin, _interactSearchRadius);

        IInteractable nearest = null;
        float nearestDistance = float.MaxValue;

        foreach (Collider hit in hits)
        {
            IInteractable candidate = hit.GetComponentInParent<IInteractable>();
            if (candidate == null || !candidate.CanInteract(transform.position))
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

    private void UpdateCarry(PlayerInputFrame frame)
    {
        bool carryDown = frame.GetState(ePlayerInputAction.Carry) == eKeyState.Down;
        bool carryHeld = frame.GetState(ePlayerInputAction.Carry) == eKeyState.Down
            || frame.GetState(ePlayerInputAction.Carry) == eKeyState.Pressing;

        if (_heldCarryable == null)
        {
            HandleNotHolding(carryHeld, carryDown);
        }
        else if (carryDown)
        {
            Drop();
        }

        if (frame.GetState(ePlayerInputAction.Push) == eKeyState.Down && _heldCarryable == null)
        {
            PushNearest();
        }

        if (frame.GetState(ePlayerInputAction.Throw) == eKeyState.Down && _heldCarryable != null)
        {
            Throw();
        }
    }

    private void HandleNotHolding(bool carryHeld, bool carryPressedThisFrame)
    {
        CarryableObject nearest = FindNearestCarryable();
        if (nearest == null)
        {
            _stealHoldTimer = 0f;
            return;
        }

        Painting nearestPainting = nearest.GetComponent<Painting>();
        bool isTheft = nearestPainting != null && nearestPainting.OwnerLabel != "Player";

        if (isTheft)
        {
            if (carryHeld)
            {
                _stealHoldTimer += Time.deltaTime;
                if (_stealHoldTimer >= _stealHoldDuration)
                {
                    TryGrab();
                    AlarmToast.Show(
                        "누군가 " + nearestPainting.OwnerLabel + "의 집에 침입했습니다.");
                    _stealHoldTimer = 0f;
                }
            }
            else
            {
                _stealHoldTimer = 0f;
            }
        }
        else
        {
            _stealHoldTimer = 0f;
            if (carryPressedThisFrame)
            {
                TryGrab();
            }
        }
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
                && painting.OwnerLabel != "Player"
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

    private void TryGrab()
    {
        CarryableObject candidate = FindNearestCarryable();
        if (candidate == null)
        {
            return;
        }

        _heldCarryable = candidate;
        _heldCarryable.IsHeld = true;
        _heldBody = candidate.GetComponent<Rigidbody>();
        _heldCollider = candidate.GetComponent<Collider>();

        candidate.transform.SetParent(null, true);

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

    private void Throw()
    {
        Camera activeCamera = Camera.main;
        Vector3 direction = activeCamera != null ? activeCamera.transform.forward : transform.forward;

        Vector3 launchVelocity = direction.normalized * _throwStrength + Vector3.up * _throwUpwardStrength;
        ReleaseHeldCarryable(launchVelocity);
    }

    private void ReleaseHeldCarryable(Vector3 launchVelocity)
    {
        if (_heldCarryable == null)
        {
            return;
        }

        _heldCarryable.transform.SetParent(null, true);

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
