using UnityEngine;

/// <summary>
/// 낮 페이즈 드로잉 루프의 진입점입니다. PlayerInteractor가 IInteractable로 인식해
/// E 입력 시 Interact()를 호출합니다. 그리기 상태에 들어가는 동안
/// <see cref="HoldsInteractorInPlace"/>가 true가 되어 PlayerInteractor가 이동을 잠급니다.
/// 실제 붓질(색 선택, 클릭 페인팅)은 형제 컴포넌트 CanvasPainter가
/// <see cref="IsPainting"/>을 보고 처리합니다.
/// </summary>
[RequireComponent(typeof(CanvasPainter))]
[DisallowMultipleComponent]
public sealed class PaintingEasel : MonoBehaviour, IDrawInteractable
{
    [SerializeField] private float _interactionRange = 2.5f;
    [SerializeField] private string _ownerLabel = "Player";

    /// <summary>낮: 자기 소유 스테이션만 상호작용 가능. 밤: 아무 스테이션이나 가능(다른
    /// 사람 캔버스 훼손용). 그리기 자체는 낮 페이즈에서만 시작 가능.</summary>
    [SerializeField] private bool _isOwnedByPlayer;

    /// <summary>페이즈와 소유권을 따지지 않고 누구나 언제나 그릴 수 있는 화판입니다.
    /// 대기 마당(<see cref="WaitingYardBootstrap"/>)의 화판이 이 모드입니다 — 거기는
    /// 낮/밤도 라운드도 없는 연습 공간이라, 마을 규칙을 그대로 적용하면 아무것도 못
    /// 그립니다. 마을 이젤은 이 값을 켜지 않습니다(기본 false).</summary>
    [SerializeField] private bool _freeDraw;

    public bool IsOwnedByPlayer => _isOwnedByPlayer;

    /// <summary>
    /// 라운드 그림 생성·페이즈 전환에 참여하는 정식 게임 이젤인지 여부입니다.
    /// 개울 숲과 대기 마당의 자유 연습용 이젤은 false입니다.
    /// </summary>
    public bool ParticipatesInMatch => !_freeDraw;

    /// <summary>이 캔버스의 주인입니다. 붓질하는 사람과 다르면 그 붓질은 사보타주로
    /// 기록되어 Undo 대상에서 빠집니다(완전판 §2.1).</summary>
    public string OwnerLabel => _ownerLabel;

    /// <summary>DrawingSliceBootstrap이 스테이션을 절차적으로 배치한 직후 호출합니다.</summary>
    public void Configure(string ownerLabel, bool isOwnedByPlayer)
    {
        _ownerLabel = ownerLabel;
        _isOwnedByPlayer = isOwnedByPlayer;
    }

    /// <summary>
    /// 연습용 화판으로 바꿉니다. 대기 마당은 화판을 프리팹에 미리 켜 둔 채로 들고
    /// 있었지만, 런타임에 세우는 연습 공간(<see cref="CreekForestLoungeBootstrap"/>)은
    /// 마을과 같은 <c>PAINTING_STATION</c> 프리팹을 쓰므로 세운 뒤 켜 줘야 합니다.
    /// 마을 이젤은 이 값을 건드리지 않습니다.
    /// </summary>
    public void SetFreeDraw(bool value)
    {
        _freeDraw = value;
    }

    /// <summary>다른 시스템(무기 등)이 "지금 누군가 그림을 그리는 중인지" 물을 때 씁니다.
    /// 이 프로젝트에는 아직 그런 시스템이 없지만, 원본 프로토타입과 같은 이름으로 남겨
    /// 나중에 붙일 자리를 표시합니다.</summary>
    public static bool AnyPaintingActive { get; private set; }

    /// <summary>밤 보강(PaintingTouchUp)처럼 이젤이 아닌 경로로 붓질이 시작될 때도
    /// 무기 발사 차단이 동작하도록 열어 둔 설정 지점입니다.</summary>
    public static void SetAnyPaintingActive(bool value)
    {
        AnyPaintingActive = value;
    }

    public bool IsPainting { get; private set; }

    public bool IsEditing => IsPainting;

    public float InteractionRange => _interactionRange;

    public string InteractPromptText =>
        IsPainting ? "F : 그리기 종료" : _opening ? "편집 허가 요청 중" :
        _canvasPainter != null && _canvasPainter.NetworkBinding != null
            ? "F : 그리기 시작 · " + _canvasPainter.NetworkBinding.Status : "F : 그리기 시작";

    public bool HoldsInteractorInPlace => IsPainting || _opening;

    private CanvasPainter _canvasPainter;
    private bool _opening;
    private int _editGeneration;

    private void Awake()
    {
        _canvasPainter = GetComponent<CanvasPainter>();
    }

    private void Update()
    {
        if (IsPainting && _canvasPainter.NetworkBinding != null && !_canvasPainter.NetworkBinding.CanDraw) StopPainting();
    }

    public bool CanInteract(Vector3 interactorPosition)
    {
        // 연습용 화판은 페이즈·소유권 검사를 건너뛰고 거리만 봅니다.
        if (_freeDraw)
        {
            return Vector3.Distance(transform.position, interactorPosition) <= _interactionRange;
        }

        bool online = _canvasPainter != null && _canvasPainter.NetworkBinding != null;
        if (PhaseController.Instance.CurrentPhase != GamePhase.Day && !(online && PhaseController.Instance.CurrentPhase == GamePhase.Night))
        {
            return false;
        }

        bool isNight = online ? PhaseController.Instance.CurrentPhase == GamePhase.Night :
            DayNightController.Instance != null && DayNightController.Instance.IsNight;
        if (!_isOwnedByPlayer && !isNight)
        {
            return false;
        }

        float distance = Vector3.Distance(transform.position, interactorPosition);
        return distance <= _interactionRange;
    }

    /// <summary>PhaseController가 낮 페이즈를 끝낼 때 호출 — 그리는 중이었다면 E를 눌러
    /// 끝낸 것과 동일하게 마무리해, 밤이 시작될 때 반쯤 그려진 채로 남지 않게 합니다.</summary>
    public void ForceFinishIfPainting()
    {
        ++_editGeneration;
        _opening = false;
        if (IsPainting)
        {
            StopPainting();
        }
    }

    /// <summary>그리는 중이 아니어도 지금 캔버스를 그대로 떼어내 Painting으로 만듭니다.
    /// 완전판 §6("'제출' 개념 자체가 없음. 해당 라운드에 그린 그림 전부가 평가 대상이며,
    /// 백지 캔버스도 평가 리스트에 포함")를 위해 PhaseController가 낮 종료 시 호출합니다 —
    /// 한 번도 이젤을 건드리지 않은 플레이어도 백지로 평가받아야 하기 때문입니다.</summary>
    public Painting ProducePainting()
    {
        return _canvasPainter != null ? _canvasPainter.FinishPainting(_ownerLabel) : null;
    }

    /// <summary>새 낮을 위해 빈 캔버스를 세웁니다. 이미 있으면 아무것도 하지 않습니다.
    /// <see cref="ProducePainting"/>이 이젤을 비워 두므로 낮마다 한 번 필요합니다.</summary>
    public void PrepareBlankCanvas(int roundNumber = 0)
    {
        if (_canvasPainter != null) _canvasPainter.PrepareBlankCanvas(roundNumber);
    }

    public void Interact()
    {
        if (IsPainting)
        {
            StopPainting();
        }
        else
        {
            StartPainting();
        }
    }

    /// <summary>완전판 §2.1 "이젤 상호작용 → 전용 모드 전환. 커서 락 상태머신 필수".
    /// 그리기 모드에서는 커서를 풀어 캔버스 위를 자유롭게 찍을 수 있어야 하고, 그동안
    /// 좌클릭은 붓이므로 기본 공격도 막아야 합니다. 두 억제 플래그는 아침 평가 화면이
    /// 쓰는 것과 같은 것을 재사용합니다.</summary>
    private async void StartPainting()
    {
        if (_opening) return;
        if (_canvasPainter.NetworkBinding != null)
        {
            _opening = true;
            int generation = ++_editGeneration;
            bool opened = await _canvasPainter.NetworkBinding.OpenAsync(
                _isOwnedByPlayer ? (PhaseController.Instance.CurrentPhase == GamePhase.Night ? CanvasEditMode.Reinforce : CanvasEditMode.Original) : CanvasEditMode.Sabotage);
            _opening = false;
            if (this == null || !isActiveAndEnabled || generation != _editGeneration || !opened)
            {
                if (opened && _canvasPainter != null) _canvasPainter.NetworkBinding.Close();
                return;
            }
        }
        if (!_canvasPainter.BeginEditing())
        {
            if (_canvasPainter.NetworkBinding != null) _canvasPainter.NetworkBinding.Close();
            return;
        }

        IsPainting = true;
    }

    /// <summary>그리기를 멈추기만 합니다. 예전에는 여기서 캔버스를 떼어내 Painting으로
    /// 만들었지만, 그러면 잠깐 손을 뗀 것만으로 그림이 바닥에 떨어지고 다시 손댈 수 없게
    /// 됩니다. 캔버스는 이젤에 그대로 남아 있어야 이어서 그릴 수 있습니다.
    ///
    /// 실제로 캔버스를 그림으로 떼어내는 시점은 낮이 끝날 때 하나뿐이며,
    /// PhaseController가 <see cref="ProducePainting"/>으로 처리합니다.</summary>
    private void StopPainting()
    {
        ++_editGeneration;
        IsPainting = false;
        if (_canvasPainter != null) _canvasPainter.EndEditing();
        if (_canvasPainter != null && _canvasPainter.NetworkBinding != null) _canvasPainter.NetworkBinding.Close();
    }

    private void OnDisable()
    {
        ++_editGeneration;
        if (IsPainting)
        {
            StopPainting();
        }
    }
}
