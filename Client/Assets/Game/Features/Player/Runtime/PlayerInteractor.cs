using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 로컬 플레이어의 상호작용 진입점입니다. E는 IInteractable 시작/종료와 집기를,
/// F는 그림 편집(낮 그리기·밤 보강)을, Q/R은 CarryableObject 밀기·던지기를 담당합니다.
/// 그림은 소유자와 관계없이 E 한 번으로 집기 요청을 보내며, 네트워크 방에서는 호스트
/// 확정 뒤에만 실제로 손에 붙습니다. 기절/블라스트 넘어짐 중엔 들고 있던 그림을 항상
/// 놓칩니다.
///
/// 그리기와 상호작용을 한 키(E)로 쓰던 때는 이젤 옆에 무기가 떨어져 있거나, 밤에 집에
/// 걸린 그림(보강 대상이자 들 수 있는 물건) 앞에 서면 E가 무엇을 할지 알 수 없었습니다.
/// 그리는 면이 늘 먼저 잡혀 무기도 그림도 집을 수 없었습니다. 그래서 키를 나눴습니다.
/// </summary>
public sealed class PlayerInteractor : MonoBehaviour
{
    [Header("Interact (E)")]
    [SerializeField] private float _interactSearchRadius = 2.5f;
    [SerializeField] private Vector3 _searchOriginOffset = new Vector3(0f, 1f, 0f);

    [Header("Carry (E/Q/R)")]
    [SerializeField] private float _carryRange = 3f;
    [SerializeField] private float _pushStrength = 4.5f;
    [SerializeField] private float _throwStrength = 7f;
    [SerializeField] private float _throwUpwardStrength = 1.5f;

    [Header("Theft Detection")]
    [Tooltip("도둑질 판정 최소 누적 시간(초) — Painting.StolenHoldSeconds와 비교.")]
    [SerializeField] private float _theftDetectionSeconds = 2f;

    /// <summary>현재 들고 있는 게 Painting인 동안 true — 이동속도 페널티/아이템 잠금 등
    /// Combat의 아이템 잠금과 CharacterMotor의 이동속도 감속이 이 값을 사용합니다.</summary>
    public static bool IsCarryingPainting { get; private set; }

    /// <summary>PlayerControls의 액션 이름입니다. <c>Carry</c>는 이름과 달리 그리기·보강
    /// 키입니다 — 저장된 키 설정이 이 이름으로 묶여 있어 바꾸지 않았습니다.</summary>
    private const string InteractActionName = "Interact";
    private const string DrawActionName = "Carry";

    private PlayerInputReader _inputReader;
    private int _keyLabelVersion = -1;
    private string _interactKeyLabel;
    private string _drawKeyLabel;
    private Action<bool> _setMovementEnabled;
    private StunnableActor _selfStunnable;
    private CharacterMotor _motor;
    private Transform _holdPoint;
    private UI_InteractionPrompt _promptUI;
    private readonly List<InteractionPromptHint> _promptHints =
        new List<InteractionPromptHint>(4);
    private readonly InteractionOutlineHighlight _interactionHighlight =
        new InteractionOutlineHighlight();

    private IInteractable _lockedInteractable;

    /// <summary>
    /// 그림을 들면서 <b>내가</b> 넣어 둔 아이템이 있는지입니다.
    /// </summary>
    /// <remarks>
    /// 이것이 없어서 그림을 내려놓아도 아이템이 넣어진 채로 남았습니다. 주석에는 "2번
    /// 키로 다시 꺼낼 수 있다"고 적혀 있었지만, 쓰는 사람에게는 <b>아이템이 사라진
    /// 것</b>으로 보입니다 — 들기 전에는 손에 있었으니까요.
    /// </remarks>
    private bool _holsteredForCarry;

    private CarryableObject _heldCarryable;
    private Rigidbody _heldBody;

    /// <summary>소켓에 매달면 부모 스케일이 곱해지므로 원래 크기를 기억해 둡니다.</summary>
    private Vector3 _heldOriginalScale = Vector3.one;
    private Collider _heldCollider;
    private bool _wasDisruptedLastFrame;
    private Vector3 _pendingNetworkReleaseVelocity;
    private bool _hasPendingNetworkReleaseVelocity;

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
        _keyLabelVersion = -1;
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

        // <b>상호작용 차단보다 위입니다.</b> 아래 게이트가 막는 조건에
        // 기절(<see cref="PlayerActionGate.IsIncapacitated"/>)이 들어 있는데,
        // 기절이야말로 그림을 놓쳐야 하는 순간입니다. 게이트 아래에 두면
        // "기절하면 그림을 놓친다"는 규칙이 <b>정확히 기절 중에만 실행되지 않아</b>
        // 들고 있는 채로 일어납니다.
        //
        // 여기서 입력을 읽지 않으므로 게이트 위에 있어도 조작이 새지 않습니다.
        // 그림 운반 감속(<c>_motor.SetCarrying</c>)도 UI가 떠 있는 동안 멈추면
        // 안 되는 값이라 함께 올라옵니다.
        CheckCarryDisruption();

        // 전체 화면 UI(아침 평가)가 떠 있는 동안에는 상호작용을 받지 않습니다.
        // 버튼을 누르다 E가 눌려 아이템을 줍는 일이 없어야 합니다.
        if (!PlayerActionGate.CanInteract)
        {
            if (_promptUI != null)
            {
                _promptUI.ClearHints(this);
            }

            _interactionHighlight.SetTarget(null);

            return;
        }

        PlayerInputFrame frame = _inputReader.ReadFrame();

        bool drawingInputConsumed = UpdateDrawing(frame);
        if (!drawingInputConsumed) UpdateInteract(frame);
        UpdateHeldItemHotkeys();
        UpdateCarry(frame);
        UpdateInteractionPrompt();
    }

    // ---- Interaction prompt HUD ----

    /// <summary>지금 어떤 키로 무엇이 되는지 우측 목록에 제출합니다.
    /// 그리는 면(이젤·보강)은 F, 그림 집기를 포함한 그 밖의 상호작용은 E로 표시하고,
    /// 낮 이젤·밤 그림·아침 평가 그림은 선택 중 외곽선을 표시합니다.
    /// 아이템 안내는 주변 대상보다 낮은 우선순위입니다.</summary>
    private void UpdateInteractionPrompt()
    {
        if (_promptUI == null)
        {
            _interactionHighlight.SetTarget(null);
            return;
        }

        _promptHints.Clear();
        Transform highlightTarget = null;

        if (_lockedInteractable != null)
        {
            highlightTarget = ResolveHighlightTarget(_lockedInteractable);
            // 그리는 면은 시작한 키(F)로 끝냅니다. 그 밖의 대상은 E입니다.
            eInteractionPromptKey key = _lockedInteractable is IDrawInteractable
                ? eInteractionPromptKey.F
                : eInteractionPromptKey.E;
            _promptHints.Add(new InteractionPromptHint(
                key,
                WithoutKeyPrefix(_lockedInteractable.InteractPromptText, KeyText(key)),
                priority: 100));

            if (_lockedInteractable is IDrawInteractable drawing && drawing.IsEditing)
                _promptHints.Add(new InteractionPromptHint(
                    eInteractionPromptKey.MouseLeft, "드래그하여 그리기", 100));

            ApplyPromptState(highlightTarget);
            return;
        }

        // 무언가를 들고 있는 동안에는 그 안내가 최우선입니다. 그림만 들 수 있던 때는
        // 문구가 "그림"으로 고정이었지만, 이제 고양이·고래도 들 수 있어 대상 이름을 씁니다.
        if (_heldCarryable != null)
        {
            // 안내와 실제 동작이 어긋나면 "버튼이 안 보인다"가 됩니다 — UpdateInteract 와
            // <b>같은 판정</b>을 써서 E 가 걸기인지 놓기인지 정합니다.
            IPaintingPlacementTarget placement = FindPlacementTarget();
            _promptHints.Add(placement != null
                ? new InteractionPromptHint(
                    eInteractionPromptKey.E,
                    WithoutKeyPrefix(placement.PlacementPromptText, "E"), 80)
                : new InteractionPromptHint(
                    eInteractionPromptKey.E, HeldCarryableName() + " 놓기", 80));
            _promptHints.Add(new InteractionPromptHint(
                eInteractionPromptKey.R, "던지기", 80));
            ApplyPromptState(placement != null ? placement.PlacementAnchor : null);
            return;
        }

        Vector3 origin = transform.position + _searchOriginOffset;

        // 그리는 면(F)과 그 밖의 대상(E)은 키가 다르므로 둘 다 안내합니다. 이젤 옆에 무기가
        // 있으면 "[F] 그리기 시작"과 "[E] 무기 줍기"가 함께 뜹니다.
        IInteractable surface = FindNearestInteractable(origin, drawSurfacesOnly: true);
        if (surface != null)
        {
            highlightTarget = ResolveHighlightTarget(surface);
            _promptHints.Add(new InteractionPromptHint(
                eInteractionPromptKey.F,
                WithoutKeyPrefix(surface.InteractPromptText, "F"),
                priority: 60));
        }

        string interactHint = ResolveInteractHint(origin, out IInteractable interactable);
        if (interactHint != null)
        {
            _promptHints.Add(new InteractionPromptHint(
                eInteractionPromptKey.E,
                WithoutKeyPrefix(interactHint, "E"),
                priority: 70));

            Transform interactHighlight = ResolveHighlightTarget(interactable);
            if (interactHighlight != null) highlightTarget = interactHighlight;
        }

        if (HeldItemUtility.IsEquipped)
        {
            // "아이템 내려놓기" 안내는 뺐습니다 — 기능 자체가 없어졌는데 안내가 남아
            // 있으면 E 를 눌러도 아무 일이 없는 것으로 보입니다.

            // 2번은 <b>넣어 둔 것을 다시 꺼내는</b> 키입니다. 이미 손에 들고 있으면
            // 눌러도 아무 일도 일어나지 않으므로(Unholster가 !_isHolstered에서 그대로
            // 반환합니다) 안내하지 않습니다. 아래 else if 가 넣어 둔 동안에만 띄웁니다.
            _promptHints.Add(new InteractionPromptHint(
                eInteractionPromptKey.One, "맨손", 20));
        }
        else if (HeldItemUtility.IsHolstered)
        {
            _promptHints.Add(new InteractionPromptHint(
                eInteractionPromptKey.Two, "아이템 다시 들기", 20));
        }

        if (PlayerActionGate.IsCombatPhase && PlayerActionGate.CanUseHeldItem)
        {
            if (HeldItemUtility.IsRangedEquipped)
            {
                if (PlayerCameraController.Local != null &&
                    PlayerCameraController.Local.CurrentMode != eCameraViewMode.FirstPerson)
                    _promptHints.Add(new InteractionPromptHint(
                        eInteractionPromptKey.MouseRight, "누르고 조준", 20));
                if (PlayerActionGate.IsAiming)
                    _promptHints.Add(new InteractionPromptHint(
                        eInteractionPromptKey.MouseLeft, "발사", 20));
            }
            else
                _promptHints.Add(new InteractionPromptHint(
                    eInteractionPromptKey.MouseLeft, HeldItemUtility.IsEquipped ? "아이템 사용" : "맨손 공격", 20));
        }

        ApplyPromptState(highlightTarget);
    }

    private void ApplyPromptState(Transform highlightTarget)
    {
        // E·F는 설정에서 바꿀 수 있으므로 키캡에는 실제로 눌러야 하는 키를 찍습니다.
        RefreshKeyLabels();
        for (int i = 0; i < _promptHints.Count; i++)
        {
            InteractionPromptHint hint = _promptHints[i];
            string label = hint.Key == eInteractionPromptKey.E ? _interactKeyLabel
                : hint.Key == eInteractionPromptKey.F ? _drawKeyLabel
                : null;
            if (!string.IsNullOrEmpty(label) && string.IsNullOrEmpty(hint.KeyLabel))
                _promptHints[i] = new InteractionPromptHint(
                    hint.Key, hint.Description, hint.Priority, label);
        }

        _promptUI.SetHints(this, _promptHints);
        _interactionHighlight.SetTarget(highlightTarget);
    }

    /// <summary>
    /// 안내 키캡에 찍을 이름을 읽기기의 현재 바인딩에서 다시 읽습니다. 바인딩 문자열은
    /// 만들 때마다 할당이 생기므로 매 프레임 읽지 않고, 설정이 다시 적용됐을 때만
    /// (<see cref="PlayerInputReader.BindingsVersion"/>이 바뀌었을 때만) 읽습니다.
    /// </summary>
    private void RefreshKeyLabels()
    {
        if (_inputReader == null || _inputReader.BindingsVersion == _keyLabelVersion) return;
        _keyLabelVersion = _inputReader.BindingsVersion;
        _interactKeyLabel = _inputReader.GetBindingDisplayString(InteractActionName);
        _drawKeyLabel = _inputReader.GetBindingDisplayString(DrawActionName);
    }

    private static Transform ResolveHighlightTarget(IInteractable interactable)
    {
        // 접근 가능한 대상을 알리는 효과이므로, 캔버스 편집 UI에 들어간 뒤에는 제거합니다.
        // 온라인 편집 허가를 기다리는 동안에는 IsEditing이 아직 false라 강조가 유지됩니다.
        if (interactable is IDrawInteractable drawInteractable && drawInteractable.IsEditing)
            return null;

        if (interactable is PaintingEasel easel) return easel.transform;
        if (interactable is PaintingTouchUp touchUp) return touchUp.transform;
        if (interactable is ReviewStand reviewStand) return reviewStand.InteractionHighlightTarget;
        return null;
    }

    private static string WithoutKeyPrefix(string message, string key)
    {
        if (string.IsNullOrWhiteSpace(message)) return string.Empty;

        string trimmed = message.Trim();
        string colonPrefix = key + " :";
        if (trimmed.StartsWith(colonPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return trimmed.Substring(colonPrefix.Length).TrimStart();
        }

        string plainPrefix = key + " ";
        return trimmed.StartsWith(plainPrefix, StringComparison.OrdinalIgnoreCase)
            ? trimmed.Substring(plainPrefix.Length).TrimStart()
            : trimmed;
    }

    private static string KeyText(eInteractionPromptKey key)
    {
        switch (key)
        {
            case eInteractionPromptKey.One: return "1";
            case eInteractionPromptKey.Two: return "2";
            default: return key.ToString();
        }
    }

    private void OnDestroy()
    {
        _interactionHighlight.Dispose();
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
    private string ResolveInteractHint(Vector3 origin, out IInteractable interactable)
    {
        interactable = FindNearestInteractable(origin, drawSurfacesOnly: false);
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

        return "E : 그림 들기";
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
    /// 그리기와 보강은 F(UpdateDrawing)이므로 여기서는 그리는 면을 보지 않습니다.
    /// 우선순위: 일반 상호작용 대상 > 그림 집기 > 손에 든 아이템 내려놓기.</summary>
    private void UpdateInteract(PlayerInputFrame frame)
    {
        // 그리기/보강으로 잠긴 동안에는 UpdateDrawing이 F/ESC를 받습니다. 그 외 대상이 이동을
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

        // 그림을 들고 있으면 E로 내려놓습니다. 단 <b>화판 앞이면 E는 걸기</b>입니다 —
        // 걸 수 있는 자리가 눈앞에 있는데 바닥에 놓는 것이 기본값이면, 걸려면 결국
        // 다른 키를 하나 더 외워야 합니다. 바닥에 놓고 싶으면 화판에서 한 걸음 물러나면
        // 되고, 그 자리에서 치우려면 R(던지기)이 그대로 있습니다.
        if (_heldCarryable != null)
        {
            IPaintingPlacementTarget target = FindPlacementTarget();
            if (target != null)
            {
                if (interactDown)
                {
                    LogInteract("화판에 걸기", _heldCarryable.name);
                    RequestPlaceOn(target);
                }

                return;
            }

            if (interactDown) { LogInteract("들고 있던 것을 놓음", _heldCarryable.name); Drop(); }

            return;
        }

        Vector3 origin = transform.position + _searchOriginOffset;
        IInteractable interactable = FindNearestInteractable(origin, drawSurfacesOnly: false);
        if (interactable != null)
        {
            if (interactDown)
            {
                // 상호작용 대상이 그림 집기보다 우선입니다. 그림 앞에 서 있어도 다른
                // 대상이 잡히면 E는 그쪽으로 갑니다 — 그림이 안 들리는 흔한 원인입니다.
                LogInteract("상호작용 대상", interactable.GetType().Name);
                interactable.Interact();
                if (interactable.HoldsInteractorInPlace)
                {
                    _lockedInteractable = interactable;
                    _setMovementEnabled(false);
                }
            }

            return;
        }

        CarryableObject nearestCarryable = FindNearestCarryable();
        if (nearestCarryable != null)
        {
            if (interactDown)
            {
                LogInteract("집기 시도", nearestCarryable.name);
                TryGrab();
            }
            return;
        }

        // <b>아이템 내려놓기는 없앴습니다.</b> 놓은 아이템은 놓은 사람 화면에만 보이고
        // 남의 화면에는 안 나왔습니다 — 호스트 권위 오브젝트로 되돌리는 경로가 없어서
        // 로컬 표현만 바닥에 남았기 때문입니다. 보이지 않는 물건이 월드에 쌓이느니
        // 놓지 못하게 하는 편이 낫습니다(2026-09-22 결정). 손에서 치우려면 1번으로
        // 넣어 둡니다.
        if (interactDown)
        {
            // 여기까지 왔다면 E를 눌렀는데 <b>범위 안에 아무 대상도 없습니다.</b>
            // 그림이 안 들릴 때 이 줄이 뜨면 콜라이더·거리(_carryRange) 문제이고,
            // 아무 줄도 안 뜨면 E 입력 자체가 안 들어온 것입니다(UI/메뉴/채팅 차단).
            LogInteract("대상 없음", $"carryRange={_carryRange}");
        }
    }

    /// <summary>
    /// E가 어느 갈래로 갔는지 한 줄 남깁니다.
    /// </summary>
    /// <remarks>
    /// <b>임시 진단입니다.</b> "그림이 E로 안 들린다"의 원인을 좁히려고 넣었습니다.
    /// 원인을 찾으면 지우거나 태그 로그로 내립니다.
    ///
    /// 갈래가 여섯이라 화면만 보고는 갈리지 않습니다 — 잠김·놓기·상호작용·집기·
    /// 장비내려놓기·대상없음. 그리고 <b>한 줄도 안 뜨는 것</b> 역시 답입니다: 입력이
    /// <see cref="PlayerActionGate"/>에 막혀 여기까지 오지 못했다는 뜻입니다.
    ///
    /// <c>LogPrinter.Log(tag, ...)</c> 가 아니라 경고인 이유는, 이 저장소의 태그 로그가
    /// <c>Evaluation</c> 하나 빼고 전부 꺼져 있어 아무것도 안 보이기 때문입니다.
    /// </remarks>
    private static void LogInteract(string branch, string target) =>
        LogPrinter.LogWarning($"[Interact] E → {branch} ({target})");

    /// <summary>F(설정의 "그리기·보강", 액션 이름은 <c>Carry</c>)로 낮의 이젤 그리기와
    /// 밤의 그림 보강을 시작·종료합니다. 편집 중에는 ESC도 종료로 동작합니다. 입력을
    /// 처리했으면 true를 반환해 같은 프레임의 E가 아이템 줍기로 이어지지 않게 합니다.</summary>
    private bool UpdateDrawing(PlayerInputFrame frame)
    {
        bool drawDown = frame.GetState(ePlayerInputAction.Carry) == eKeyState.Down;
        bool escapeDown = Keyboard.current?.escapeKey.wasPressedThisFrame == true;

        if (_lockedInteractable != null)
        {
            // 그리는 면이 아닌 대상이 잠갔다면 E(UpdateInteract)가 처리합니다.
            if (!(_lockedInteractable is IDrawInteractable))
            {
                return false;
            }

            if (drawDown || escapeDown)
            {
                _lockedInteractable.Interact();
            }

            if (!_lockedInteractable.HoldsInteractorInPlace)
            {
                _lockedInteractable = null;
                _setMovementEnabled(true);
            }

            return true;
        }

        // 그림을 든 채로는 그릴 수 없습니다.
        if (!drawDown || _heldCarryable != null)
        {
            return false;
        }

        Vector3 origin = transform.position + _searchOriginOffset;
        IInteractable surface = FindNearestInteractable(origin, drawSurfacesOnly: true);
        if (surface == null)
        {
            return false;
        }

        surface.Interact();
        if (surface.HoldsInteractorInPlace)
        {
            _lockedInteractable = surface;
            _setMovementEnabled(false);
        }

        return true;
    }

    /// <param name="drawSurfacesOnly">true면 그리는 면(IDrawInteractable, F)만, false면
    /// 그 외 대상(E)만 찾습니다.</param>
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

    // ---- Carry / Steal / Push / Throw (E/Q/R) ----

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

        // <b>기절이 아니라 "조작 불가"를 봅니다.</b> 폭발 넉백(<c>ApplyMotorBlast</c>)은
        // 기절 시작을 <b>착지 시점으로 미루므로</b> 날아가는 동안 IsStunned 는 false 이고,
        // 모터로 움직이는 플레이어는 IsPhysicsTumbling 도 켜지지 않습니다. 그래서 이
        // 조건을 IsStunned 로 두면 <b>그림을 든 채 날아가다 착지해서야</b> 놓습니다.
        //
        // 게스트는 우연히 제때 놓고 있었습니다 — 호스트가 내려보낸 스냅샷의 기절
        // 상태가 <c>SynchronizeAuthoritativeStun</c> 으로 들어와 IsStunned 를 켜 주기
        // 때문입니다. 호스트는 자기 자신을 그 경로로 되돌리지 않아 혼자 늦었습니다.
        // IsIncapacitated(기절 + 착지 대기)를 보면 양쪽이 같은 순간에 놓습니다.
        bool disrupted = _selfStunnable != null
            && (_selfStunnable.IsIncapacitated || _selfStunnable.IsPhysicsTumbling);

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
    /// 키는 PlayerControls의 Holster/EquipItem 액션을 통해 읽습니다.</summary>
    private void UpdateHeldItemHotkeys()
    {
        if (!HeldItemUtility.HasItem)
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

        if (PlayerInputReader.Local?.WasPressedThisFrame("Holster") == true)
        {
            HeldItemUtility.Holster();
            return;
        }

        if (PlayerInputReader.Local?.WasPressedThisFrame("EquipItem") == true)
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

    /// <summary>
    /// 서버가 운반자를 확정한 뒤 그림을 손에 붙입니다. 로컬 그림 권한에 같은 요청을
    /// 다시 보내지 않으므로 2409 적용과 로컬 장착이 서로 거절되는 일을 막습니다.
    /// </summary>
    public void AttachFromArbiter(CarryableObject candidate)
    {
        if (candidate == null || _heldCarryable == candidate) return;
        AttachCarryable(candidate);
    }

    private void AttachCarryable(CarryableObject candidate)
    {
        // 그림은 두 손으로 들어야 하므로 아이템은 자동으로 넣어 둡니다. 바닥에 버리지
        // 않고 보관만 합니다.
        //
        // <b>넣었다는 사실을 기억해 둡니다.</b> 그림을 놓을 때 자동으로 다시 꺼내야
        // 하는데, 그 판단을 "지금 넣어져 있는가"로 하면 <b>원래부터 넣어 두고 있던
        // 아이템까지 꺼내집니다</b>. 여기서 내가 넣은 것만 되돌립니다.
        _holsteredForCarry = HeldItemUtility.Holster();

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

    /// <summary>
    /// 지금 들고 있는 것을 걸 수 있는 자리입니다. 없으면 null — 그때 E 는 놓기입니다.
    /// </summary>
    private IPaintingPlacementTarget FindPlacementTarget()
    {
        if (_heldCarryable == null) return null;
        return PaintingPlacementTargets.FindFor(
            _heldCarryable, transform.position + _searchOriginOffset);
    }

    /// <summary>
    /// 화판 앞에서 놓습니다. <b>놓기와 같은 경로</b>를 씁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 배치 전용 확정(<c>Mode=Placed</c>)을 보내지 않는 이유: 서버가 그 모드를 파싱
    /// 단계에서 버립니다(<c>ParseObjectCommit</c>에 <c>Placed</c> 갈래가 없고, 실패가
    /// 로그도 남기지 않습니다). 그리고 <b>보낼 필요가 없습니다</b> — 창작자의 집에 있는
    /// 그림은 이미 흐르는 2415 소유권 방송으로 원장이 <c>InHome</c>이 되고,
    /// <c>HousePaintingDisplay.RefreshLayout</c>이 화판에 올립니다.
    /// </para>
    /// <para>
    /// 그래서 이 메서드가 하는 일은 <b>놓기</b>뿐이고, 화판 앞이라는 사실은 프롬프트
    /// 문구를 바꾸는 데만 씁니다. 중재자가 없는 씬(샌드박스·싱글)은 2415가 오지 않으므로
    /// 그때만 여기서 직접 겁니다.
    /// </para>
    /// </remarks>
    private void RequestPlaceOn(IPaintingPlacementTarget target)
    {
        if (_heldCarryable == null || target == null) return;

        if (CarryArbiter.HandleRelease(_heldCarryable)) return;

        // 중재자가 없는 씬입니다. 분리부터 하는 이유는 PlaceLocally 가 그림을 화판에
        // 고정하는데, 그 뒤에 분리하면 방금 고정한 것을 되돌리기 때문입니다.
        CarryableObject held = _heldCarryable;
        DetachCarryable(Vector3.zero);
        target.PlaceLocally(held);
    }

    private void Drop()
    {
        RequestRelease(Vector3.zero);
    }

    /// <summary>서버가 확정한 놓기를 반영합니다. 중재자가 부릅니다.</summary>
    public void ReleaseFromArbiter()
    {
        // <b>확정을 누가 먼저 받는지는 정해져 있지 않습니다.</b> 걸기 확정은
        // PaintingNetworkBridge 와 NetworkedCarryArbiter 가 같은 이벤트를 각자 듣는데,
        // 브리지가 먼저 받아 그림을 화판에 걸어 버린 뒤 여기로 오면 아래
        // DetachCarryable 이 <b>방금 걸린 그림을 부모에서 떼어 내고 물리를 되살려</b>
        // 바닥에 떨어뜨립니다. 표현을 이미 남이 가져갔으면 기록만 지웁니다.
        if (_heldCarryable != null && _holdPoint != null &&
            _heldCarryable.transform.parent != _holdPoint)
        {
            _heldCarryable.IsHeld = false;
            ClearCarryState();
            return;
        }

        // 서버가 이미 놓기를 확정했고 PaintingNetworkBridge가 원장도 맞췄습니다.
        // 여기서 다시 RequestDrop을 보내면 Dropped 상태에 대한 중복 요청이 거절되어
        // _heldCarryable만 손에 남습니다. 표현만 분리합니다.
        Vector3 releaseVelocity = _hasPendingNetworkReleaseVelocity
            ? _pendingNetworkReleaseVelocity
            : Vector3.zero;
        _pendingNetworkReleaseVelocity = Vector3.zero;
        _hasPendingNetworkReleaseVelocity = false;
        DetachCarryable(releaseVelocity);
    }

    /// <summary>지금 들고 있는 것입니다. 중재자가 대상을 확인할 때 씁니다.</summary>
    public CarryableObject Held => _heldCarryable;

    /// <summary>
    /// 평가 연출이 현재 들고 있는 그림의 화면 위치를 인계받습니다. 밤 종료 소유권은 이미
    /// 확정됐으므로 새 Drop 요청을 보내지 않고 로컬 장착 표현만 해제합니다.
    /// </summary>
    public bool ReleasePaintingForPresentation(Painting painting)
    {
        if (painting == null || _heldCarryable == null ||
            _heldCarryable.GetComponent<Painting>() != painting)
            return false;

        DetachCarryable(Vector3.zero);
        return true;
    }

    private void Throw()
    {
        Camera activeCamera = Camera.main;
        Vector3 direction = activeCamera != null ? activeCamera.transform.forward : transform.forward;

        Vector3 launchVelocity = direction.normalized * _throwStrength + Vector3.up * _throwUpwardStrength;
        RequestRelease(launchVelocity);
    }

    /// <summary>
    /// 네트워크 방에서는 서버 드롭 확정을 요청하고, 샌드박스에서는 로컬 원장을 사용합니다.
    /// 던지기 속도는 확정이 돌아올 때까지 보관했다가 실제 분리 프레임에 적용합니다.
    /// </summary>
    private void RequestRelease(Vector3 launchVelocity)
    {
        if (_heldCarryable == null) return;

        _pendingNetworkReleaseVelocity = launchVelocity;
        _hasPendingNetworkReleaseVelocity = true;
        if (CarryArbiter.HandleRelease(_heldCarryable)) return;

        _pendingNetworkReleaseVelocity = Vector3.zero;
        _hasPendingNetworkReleaseVelocity = false;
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
        ClearCarryState();
    }

    /// <summary>
    /// 손에 들고 있었다는 기록만 지웁니다. 트랜스폼·물리는 건드리지 않습니다.
    /// </summary>
    private void ClearCarryState()
    {
        _heldCarryable = null;
        _heldBody = null;
        _heldCollider = null;
        _pendingNetworkReleaseVelocity = Vector3.zero;
        _hasPendingNetworkReleaseVelocity = false;

        // 들면서 넣어 둔 아이템을 되돌립니다. 아이템이 이미 사라졌으면(밤 종료 회수 등)
        // Unholster 가 조용히 false 를 돌려주므로 따로 검사하지 않습니다.
        if (_holsteredForCarry)
        {
            _holsteredForCarry = false;
            HeldItemUtility.Unholster();
        }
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
        if (_promptUI != null)
        {
            _promptUI.ClearHints(this);
        }

        _interactionHighlight.SetTarget(null);
        if (_heldCarryable != null)
        {
            Drop();
        }
    }
}
