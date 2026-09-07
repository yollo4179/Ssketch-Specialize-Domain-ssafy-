using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 집 문에 설치되는 잠금장치입니다. 밤에 남의 집에 들어가려는 사람이 상대해야 하는
/// 대상이며, <see cref="IInteractable"/>이므로 PlayerInteractor가 E로 잡습니다.
///
/// 해제 방식은 확정된 3종뿐이고 <b>파괴는 없습니다</b>:
/// <list type="number">
///   <item>자물쇠 — QTE 5초 (CHS-016)</item>
///   <item>도어락 — QTE 3초 (CHS-017)</item>
///   <item>억지로 열기 — QTE 없이 열되 집주인에게 경보 (CHS-018)</item>
/// </list>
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
    [Tooltip("판정 방식이 기획 미확정이라 '해제를 시도하는 동안 G를 이만큼 길게 누르면 "
        + "열린다'로 가정했습니다. 확정되면 이 값과 조건을 함께 고쳐야 합니다 (CHS-018).")]
    [SerializeField] private float _forceOpenHoldSeconds = 2f;

    /// <summary>
    /// 억지로 열기에 쓰는 키입니다.
    ///
    /// 상호작용 키(E)를 길게 누르는 방식은 쓸 수 없습니다 — <c>PlayerInteractor</c>가
    /// 이미 <b>E 홀드 1초</b>를 남의 그림 절도에 쓰고 있어서(CHS-006), 라이벌 집 앞에서
    /// E를 누르고 있으면 그림 절도와 문 강제 개방이 동시에 진행됩니다. E는 QTE 시퀀스
    /// 키이기도 합니다. 그래서 겹치지 않는 G를 씁니다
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

    public bool IsLocked => _state == eDoorLockState.Locked;

    /// <summary>로컬 플레이어가 이 문의 주인인지입니다.</summary>
    public bool IsOwnedByLocalPlayer =>
        !string.IsNullOrEmpty(_ownerLabel) && _ownerLabel == MatchDirector.LocalPlayerLabel;

    public float InteractionRange => _interactionRange;

    /// <summary>QTE가 도는 동안 플레이어를 붙잡아 둡니다. 이 값이 true인 동안
    /// PlayerInteractor가 이동과 다른 상호작용을 잠급니다.</summary>
    public bool HoldsInteractorInPlace => _qte != null && _qte.IsRunning;

    public string InteractPromptText
    {
        get
        {
            if (HoldsInteractorInPlace)
            {
                return "표시된 키를 순서대로  ·  G 길게 : 억지로 열기(경보)  ·  ESC : 그만두기";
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

            return "E : " + DoorLockKinds.DisplayNameOf(_kind) + " 해제 시도";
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
    }

    private void OnDestroy()
    {
        if (_qte != null)
        {
            _qte.Succeeded -= OnQteSucceeded;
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
        // QTE가 도는 동안 들어오는 E는 시퀀스 입력이므로 여기서 소비하지 않습니다.
        // 같은 프레임에 QteRunner가 읽어 갑니다.
        if (HoldsInteractorInPlace)
        {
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

        // 자기 집 잠금은 QTE 없이 그냥 풉니다. 주인이 자기 자물쇠를 풀지 못할 이유가
        // 없고, 매번 QTE를 시키면 밤마다 자기 집에 들어가는 데만 시간이 듭니다.
        if (IsOwnedByLocalPlayer)
        {
            ApplyAuthoritativeState(eDoorLockState.Open);
            return;
        }

        BeginBreakIn();
    }

    /// <summary>QTE를 시작합니다. 시퀀스는 호스트/서버가 발급합니다.</summary>
    private void BeginBreakIn()
    {
        QteChallenge challenge =
            QteChallengeService.Source.Issue(DoorLockKinds.ToQtePurpose(_kind));

        _qte.Begin(challenge);
        _forceHoldTimer = 0f;
    }

    private void OnQteSucceeded()
    {
        _qte.Cancel();
        ApplyAuthoritativeState(eDoorLockState.Open);

        // CHS-016: QTE로 푼 해제는 "조용히 통과"입니다. 경보를 울리지 않습니다.
    }

    /// <summary>
    /// CHS-018 억지로 열기 — QTE 없이 열되 집주인에게 경보가 갑니다.
    /// </summary>
    private void ForceOpen()
    {
        _qte.Cancel();
        _forceHoldTimer = 0f;
        ApplyAuthoritativeState(eDoorLockState.Open);

        if (!string.IsNullOrEmpty(_ownerLabel))
        {
            AlarmToast.Show(
                "lock-forced:" + _ownerLabel,
                "누군가 " + _ownerLabel + "의 집 문을 억지로 열었습니다.");
        }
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
    /// 해제를 시도하는 동안에만 억지로 열기 홀드와 취소를 봅니다.
    ///
    /// QTE가 도는 동안에는 <see cref="HoldsInteractorInPlace"/> 때문에 PlayerInteractor가
    /// 이동과 다른 상호작용을 잠그므로, 여기서 키를 직접 읽어도 절도 홀드 같은 다른
    /// 경로와 겹치지 않습니다.
    /// </summary>
    private void Update()
    {
        if (!HoldsInteractorInPlace)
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
            _qte.Cancel();
            _forceHoldTimer = 0f;
            return;
        }

        if (!keyboard[ForceOpenKey].isPressed)
        {
            _forceHoldTimer = 0f;
            return;
        }

        _forceHoldTimer += Time.deltaTime;

        if (_forceHoldTimer >= _forceOpenHoldSeconds)
        {
            ForceOpen();
        }
    }
}
