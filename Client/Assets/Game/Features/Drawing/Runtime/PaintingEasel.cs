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
public sealed class PaintingEasel : MonoBehaviour, IInteractable
{
    [SerializeField] private float _interactionRange = 2.5f;
    [SerializeField] private string _ownerLabel = "Player";

    /// <summary>낮: 자기 소유 스테이션만 상호작용 가능. 밤: 아무 스테이션이나 가능(다른
    /// 사람 캔버스 훼손용). 그리기 자체는 낮 페이즈에서만 시작 가능.</summary>
    [SerializeField] private bool _isOwnedByPlayer;

    public bool IsOwnedByPlayer => _isOwnedByPlayer;

    /// <summary>이 캔버스의 주인입니다. 붓질하는 사람과 다르면 그 붓질은 사보타주로
    /// 기록되어 Undo 대상에서 빠집니다(완전판 §2.1).</summary>
    public string OwnerLabel => _ownerLabel;

    /// <summary>DrawingSliceBootstrap이 스테이션을 절차적으로 배치한 직후 호출합니다.</summary>
    public void Configure(string ownerLabel, bool isOwnedByPlayer)
    {
        _ownerLabel = ownerLabel;
        _isOwnedByPlayer = isOwnedByPlayer;
    }

    /// <summary>다른 시스템(무기 등)이 "지금 누군가 그림을 그리는 중인지" 물을 때 씁니다.
    /// 이 프로젝트에는 아직 그런 시스템이 없지만, 원본 프로토타입과 같은 이름으로 남겨
    /// 나중에 붙일 자리를 표시합니다.</summary>
    public static bool AnyPaintingActive { get; private set; }

    public bool IsPainting { get; private set; }

    public float InteractionRange => _interactionRange;

    public string InteractPromptText =>
        IsPainting ? "E : 그리기 종료" : "E : 그리기 시작";

    public bool HoldsInteractorInPlace => IsPainting;

    private CanvasPainter _canvasPainter;

    private void Awake()
    {
        _canvasPainter = GetComponent<CanvasPainter>();
    }

    public bool CanInteract(Vector3 interactorPosition)
    {
        if (PhaseController.Instance.CurrentPhase != GamePhase.Day)
        {
            return false;
        }

        bool isNight = DayNightController.Instance != null && DayNightController.Instance.IsNight;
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
        if (IsPainting)
        {
            StopPainting(producePainting: true);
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

    public void Interact()
    {
        if (IsPainting)
        {
            StopPainting(producePainting: true);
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
    private void StartPainting()
    {
        IsPainting = true;
        AnyPaintingActive = true;

        PlayerCameraController.SuppressCursorLock = true;
        OfflinePlayerController.SuppressBasicAttack = true;
    }

    /// <summary><paramref name="producePainting"/>이 false면 그리기 상태만 정리하고 그림은
    /// 만들지 않습니다. 씬이 닫히거나 오브젝트가 비활성화되는 순간에도 그림을 떼어내면
    /// <b>teardown 중에 새 GameObject가 생겨</b> Unity가 "Some objects were not cleaned up
    /// when closing the scene"으로 거절합니다(실제로 재현됨 — 그리는 도중 플레이 모드를
    /// 끄면 Painting 오브젝트가 씬에 남았습니다). 플레이어가 E로 끝냈을 때와 페이즈가
    /// 끝났을 때만 그림이 나와야 합니다.</summary>
    private void StopPainting(bool producePainting)
    {
        IsPainting = false;
        AnyPaintingActive = false;

        PlayerCameraController.SuppressCursorLock = false;
        OfflinePlayerController.SuppressBasicAttack = false;

        if (producePainting && _canvasPainter != null)
        {
            _canvasPainter.FinishPainting(_ownerLabel);
        }
    }

    private void OnDisable()
    {
        if (IsPainting)
        {
            StopPainting(producePainting: false);
        }
    }
}
