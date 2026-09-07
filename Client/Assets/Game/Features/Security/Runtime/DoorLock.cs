using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 집 문에 설치되는 잠금장치입니다. 밤에 남의 집에 들어가려는 사람이 상대해야 하는
/// 대상이며, <see cref="IInteractable"/>이므로 PlayerInteractor가 E로 잡습니다.
///
/// <b>확정된 흐름 — 접근 → 선택 → 결과</b>
/// <list type="number">
///   <item>잠금장치에 다가가 상호작용하면 <b>두 선택지</b>가 주어집니다.</item>
///   <item><b>QTE로 뚫기</b> — 성공하면 경보가 울리지 않고 조용히 들어갑니다
///         (자물쇠 5초 / 도어락 3초). 실패하면 <b>선택 단계로 되돌아옵니다</b>
///         — "맨 처음, 잠금장치에 접근했을 때처럼".</item>
///   <item><b>억지로 열기</b> — 즉시 열리지만 집주인에게 경보가 울립니다.
///         경보 자체가 리스크이므로 추가 대기 시간을 두지 않는 것이 기본값입니다.</item>
/// </list>
///
/// <b>파괴 상태는 없습니다.</b> 억지로 열어도 문이 부서진 채로 남지 않으므로
/// 와이어의 <c>DoorChange.durability</c>와 <c>state=3 broken</c>은 쓰지 않습니다.
///
/// <b>기존 <c>HouseDoor</c>와는 다른 것입니다.</b> 그쪽은 다가가면 열리는 순수 연출이고
/// 게임 규칙에 관여하지 않습니다. 이 컴포넌트는 규칙 쪽이며 서로 건드리지 않습니다.
///
/// <b>지금은 로컬에서 결과를 확정합니다.</b> 와이어가 붙으면 해제 시도가 "요청을 보내고
/// 확정을 기다리는" 형태가 되고 <see cref="ApplyAuthoritativeState"/>가 확정 수신부가
/// 됩니다 — 그래서 상태를 바꾸는 길을 그 메서드 하나로 모아 두었습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class DoorLock : MonoBehaviour, IInteractable
{
    [Header("소유")]
    [Tooltip("이 문이 지키는 집의 주인입니다. 비어 있으면 주인 없는 문입니다.")]
    [SerializeField] private string _ownerLabel = "";

    [Header("설치")]
    [SerializeField] private eDoorLockKind _kind = eDoorLockKind.None;
    [SerializeField] private eDoorLockState _state = eDoorLockState.Closed;

    [Header("상호작용")]
    [SerializeField] private float _interactionRange = 2.5f;

    [Header("억지로 열기")]
    [Tooltip("억지로 열기까지 키를 눌러야 하는 시간(초)입니다. "
        + "0이면 누르는 즉시 열립니다 — 경보가 울리는 것 자체가 리스크이므로 추가 대기를 "
        + "두지 않는 것이 기본안입니다. 협의로 대기 시간을 두기로 하면 이 값만 올리면 "
        + "됩니다 (CHS-018).")]
    [Min(0f)]
    [SerializeField] private float _forceOpenHoldSeconds;

    /// <summary>
    /// 억지로 열기에 쓰는 키입니다.
    ///
    /// 상호작용 키(E)는 쓸 수 없습니다 — 선택 단계에서 E는 "QTE 시도"이고, QTE가
    /// 시작되면 시퀀스 키(<c>q w e r a s d f</c>)이며, 게다가 <c>PlayerInteractor</c>가
    /// E 홀드 1초를 그림 절도에 쓰고 있습니다. 겹치지 않는 G를 씁니다
    /// (<c>PickupStunWeapon</c>이 내려놓기에 G를 쓰는 것과 같은 결).
    /// </summary>
    private const Key ForceOpenKey = Key.G;

    private QteRunner _qte;
    private float _forceHoldTimer;

    /// <summary>와이어의 <c>DoorChange.revision</c>에 대응합니다. 상태가 바뀔 때마다 오릅니다.</summary>
    public uint Revision { get; private set; }

    public eDoorLockState State => _state;

    public eDoorLockKind Kind => _kind;

    public string OwnerLabel => _ownerLabel;

    /// <summary>지금 이 잠금장치를 상대하는 단계입니다.</summary>
    public eDoorLockPhase Phase { get; private set; } = eDoorLockPhase.Idle;

    /// <summary>QTE에 실패해 선택 단계로 되돌아온 횟수입니다. 안내 문구에 씁니다.</summary>
    public int FailedAttempts { get; private set; }

    public bool IsLocked => _state == eDoorLockState.Locked;

    /// <summary>로컬 플레이어가 이 문의 주인인지입니다.</summary>
    public bool IsOwnedByLocalPlayer =>
        !string.IsNullOrEmpty(_ownerLabel) && _ownerLabel == MatchDirector.LocalPlayerLabel;

    public float InteractionRange => _interactionRange;

    /// <summary>선택 중이거나 QTE를 푸는 동안 플레이어를 붙잡아 둡니다. 이 값이 true인
    /// 동안 PlayerInteractor가 이동과 다른 상호작용을 잠급니다.</summary>
    public bool HoldsInteractorInPlace => Phase != eDoorLockPhase.Idle;

    public string InteractPromptText
    {
        get
        {
            switch (Phase)
            {
                case eDoorLockPhase.Qte:
                    return "표시된 키를 순서대로  ·  ESC : 그만두기";

                case eDoorLockPhase.Choosing:
                    string retry = FailedAttempts > 0
                        ? "해제 실패 " + FailedAttempts + "회  ·  "
                        : string.Empty;
                    return retry
                        + "E : " + DoorLockKinds.DisplayNameOf(_kind) + " 풀기(조용히)"
                        + "  ·  G : 억지로 열기(경보)"
                        + "  ·  ESC : 그만두기";
            }

            if (_state == eDoorLockState.Open)
            {
                return "E : 문 닫기";
            }

            if (!IsLocked)
            {
                return "E : 문 열기";
            }

            if (IsOwnedByLocalPlayer)
            {
                return "E : 내 " + DoorLockKinds.DisplayNameOf(_kind) + " 풀기";
            }

            return "E : " + DoorLockKinds.DisplayNameOf(_kind) + " 상대하기";
        }
    }

    private void Awake()
    {
        _qte = GetComponent<QteRunner>();
        if (_qte == null)
        {
            _qte = gameObject.AddComponent<QteRunner>();
        }

        if (GetComponent<QteHud>() == null)
        {
            gameObject.AddComponent<QteHud>();
        }

        _qte.Succeeded += OnQteSucceeded;
        _qte.Restarted += OnQteFailed;
    }

    private void OnDestroy()
    {
        if (_qte != null)
        {
            _qte.Succeeded -= OnQteSucceeded;
            _qte.Restarted -= OnQteFailed;
        }
    }

    /// <summary>부트스트랩이 집을 세운 뒤 잠금장치를 설치할 때 씁니다.</summary>
    public void Configure(string ownerLabel, eDoorLockKind kind)
    {
        _ownerLabel = ownerLabel;
        Install(kind);
    }

    /// <summary>
    /// ITM-009 방어 아이템으로 잠금장치를 설치합니다.
    /// <b>아이템 소모는 아직 처리하지 않습니다</b> — 인벤토리(드래프트) 경로가 없기
    /// 때문이며, 그쪽이 붙으면 호출부에서 아이템을 소비한 뒤 이 메서드를 부릅니다.
    /// </summary>
    public void Install(eDoorLockKind kind)
    {
        _kind = kind;
        ApplyAuthoritativeState(
            kind == eDoorLockKind.None ? eDoorLockState.Closed : eDoorLockState.Locked);
    }

    public bool CanInteract(Vector3 interactorPosition)
    {
        return Vector3.Distance(transform.position, interactorPosition) <= _interactionRange;
    }

    public void Interact()
    {
        switch (Phase)
        {
            // QTE 중 들어오는 E는 시퀀스 입력이므로 여기서 소비하지 않습니다.
            case eDoorLockPhase.Qte:
                return;

            // 선택 단계에서 E는 "QTE로 조용히 뚫기"입니다.
            case eDoorLockPhase.Choosing:
                BeginQte();
                return;
        }

        if (_state == eDoorLockState.Open)
        {
            ApplyAuthoritativeState(eDoorLockState.Closed);
            return;
        }

        if (!IsLocked)
        {
            ApplyAuthoritativeState(eDoorLockState.Open);
            return;
        }

        // 자기 집 잠금은 선택지 없이 그냥 풉니다. 주인이 자기 자물쇠를 풀지 못할 이유가
        // 없고, 매번 QTE를 시키면 밤마다 자기 집에 들어가는 데만 시간이 듭니다.
        if (IsOwnedByLocalPlayer)
        {
            ApplyAuthoritativeState(eDoorLockState.Open);
            return;
        }

        EnterChoosing();
    }

    /// <summary>잠금장치에 접근한 상태 — 두 선택지를 보여 줍니다.</summary>
    private void EnterChoosing()
    {
        Phase = eDoorLockPhase.Choosing;
        _forceHoldTimer = 0f;
    }

    /// <summary>QTE를 시작합니다. 시퀀스는 호스트/서버가 발급합니다.</summary>
    private void BeginQte()
    {
        QteChallenge challenge =
            QteChallengeService.Source.Issue(DoorLockKinds.ToQtePurpose(_kind));

        _qte.Begin(challenge);
        Phase = eDoorLockPhase.Qte;
        _forceHoldTimer = 0f;
    }

    /// <summary>QTE 성공 — 경보 없이 조용히 통과합니다 (CHS-016).</summary>
    private void OnQteSucceeded()
    {
        _qte.Cancel();
        Phase = eDoorLockPhase.Idle;
        FailedAttempts = 0;
        ApplyAuthoritativeState(eDoorLockState.Open);
    }

    /// <summary>
    /// QTE 실패 — 결과가 아니라 <b>선택 단계로 되돌아옵니다.</b>
    /// 실패했다고 문 앞에서 튕겨 나가면 다시 다가가는 조작만 반복하게 됩니다.
    /// </summary>
    private void OnQteFailed()
    {
        _qte.Cancel();
        Phase = eDoorLockPhase.Choosing;
        FailedAttempts++;
        _forceHoldTimer = 0f;
    }

    /// <summary>
    /// CHS-018 억지로 열기 — 즉시 열리지만 집주인에게 경보가 갑니다.
    /// </summary>
    private void ForceOpen()
    {
        _qte.Cancel();
        Phase = eDoorLockPhase.Idle;
        FailedAttempts = 0;
        _forceHoldTimer = 0f;
        ApplyAuthoritativeState(eDoorLockState.Open);

        if (!string.IsNullOrEmpty(_ownerLabel))
        {
            AlarmToast.Show(
                "lock-forced:" + _ownerLabel,
                "누군가 " + _ownerLabel + "의 집 문을 억지로 열었습니다.");
        }
    }

    /// <summary>상대하기를 그만둡니다.</summary>
    private void Cancel()
    {
        _qte.Cancel();
        Phase = eDoorLockPhase.Idle;
        FailedAttempts = 0;
        _forceHoldTimer = 0f;
    }

    /// <summary>
    /// 상태 변경의 <b>유일한 통로</b>입니다. 지금은 로컬에서 부르지만, 와이어가 붙으면
    /// <c>DoorChange</c> 수신부가 이 메서드를 부르게 됩니다. 상태를 바꾸는 곳이 하나여야
    /// 확정 수신으로 갈아탈 때 빠지는 경로가 생기지 않습니다.
    /// </summary>
    public void ApplyAuthoritativeState(eDoorLockState state)
    {
        if (_state == state)
        {
            return;
        }

        _state = state;
        Revision++;
    }

    /// <summary>
    /// 상대하는 동안의 키 입력을 봅니다 — 억지로 열기(G)와 그만두기(ESC)입니다.
    ///
    /// <see cref="HoldsInteractorInPlace"/> 때문에 PlayerInteractor가 이동과 다른
    /// 상호작용을 잠그고 있으므로, 여기서 키를 직접 읽어도 절도 홀드 같은 다른 경로와
    /// 겹치지 않습니다.
    /// </summary>
    private void Update()
    {
        if (Phase == eDoorLockPhase.Idle)
        {
            _forceHoldTimer = 0f;
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            Cancel();
            return;
        }

        // 억지로 열기는 선택 단계에서만 받습니다. QTE 도중에 눌러 빠져나갈 수 있으면
        // "조용히 뚫기"를 시도할 이유가 줄어듭니다.
        if (Phase != eDoorLockPhase.Choosing)
        {
            _forceHoldTimer = 0f;
            return;
        }

        if (!keyboard[ForceOpenKey].isPressed)
        {
            _forceHoldTimer = 0f;
            return;
        }

        // 대기 시간이 0이면 누르는 즉시 열립니다(기본값).
        _forceHoldTimer += Time.deltaTime;
        if (_forceHoldTimer >= _forceOpenHoldSeconds)
        {
            ForceOpen();
        }
    }
}
