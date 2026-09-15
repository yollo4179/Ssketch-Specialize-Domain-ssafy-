using UnityEngine;

/// <summary>
/// 밤 페이즈의 그림 보강입니다(기획서 2.2 "플레이어의 그림 보강"). 집에 걸려 있는 자기
/// 그림 앞에서 F를 누르면 덧그리기 모드로 들어가고, 낮의 이젤과 완전히 같은 붓질
/// (<see cref="CanvasPainter"/>)을 그대로 재사용합니다.
///
/// 사보타주(남의 그림 훼손)도 같은 경로입니다 — 소유자 조건이 반대이고 도구가 브러시
/// 하나로 제한된다는 점만 다르므로, 그 규칙이 확정되면 여기에 분기를 추가하면 됩니다.
/// </summary>
[RequireComponent(typeof(Painting), typeof(CanvasPainter))]
[DisallowMultipleComponent]
public sealed class PaintingTouchUp : MonoBehaviour, IDrawInteractable
{
    [SerializeField] private float _interactionRange = 2.5f;

    private Painting _painting;
    private CanvasPainter _canvasPainter;
    private bool _opening;
    private int _editGeneration;

    public bool IsTouchingUp { get; private set; }

    public float InteractionRange => _interactionRange;

    public string InteractPromptText => IsTouchingUp ? "F : 편집 종료" :
        MatchIdentity.IsLocal(_painting != null ? _painting.OwnerLabel : null)
            ? "F : 그림 보강"
            : "F : 그림 훼손";

    public bool HoldsInteractorInPlace => IsTouchingUp;

    private void Awake()
    {
        _painting = GetComponent<Painting>();
        _canvasPainter = GetComponent<CanvasPainter>();
    }

    public bool CanInteract(Vector3 interactorPosition)
    {
        // 보강 중이면 거리와 무관하게 계속 잡고 있어야 종료(F)를 받을 수 있습니다.
        if (IsTouchingUp)
        {
            return true;
        }

        // 보강은 밤에만 합니다 — 낮에는 이젤에서 그립니다.
        if (PhaseController.Instance.CurrentPhase != GamePhase.Night)
        {
            return false;
        }

        if (_painting == null || _canvasPainter == null)
        {
            return false;
        }

        // 온라인 밤에는 서버 규칙대로 모든 그림을 편집할 수 있습니다. 자기 그림은 보강,
        // 남의 그림은 사보타주입니다. 오프라인 프로토타입은 기존 자기 그림 보강만 유지합니다.
        bool online = _canvasPainter.NetworkBinding != null;
        if (!online && !MatchIdentity.IsLocal(_painting.OwnerLabel))
        {
            return false;
        }

        // 들려 있거나 바닥에 떨어진 그림은 대상이 아닙니다 — 집에 걸려 있어야 합니다.
        if (_painting.CurrentHouse == null)
        {
            return false;
        }

        return Vector3.Distance(transform.position, interactorPosition) <= _interactionRange;
    }

    public void Interact()
    {
        if (IsTouchingUp)
        {
            StopTouchUp();
        }
        else
        {
            BeginTouchUp();
        }
    }

    private async void BeginTouchUp()
    {
        if (_opening || _canvasPainter == null)
        {
            return;
        }

        NetworkCanvasBinding binding = _canvasPainter.NetworkBinding;
        if (binding != null)
        {
            _opening = true;
            int generation = ++_editGeneration;
            CanvasEditMode mode = MatchIdentity.IsLocal(_painting.OwnerLabel)
                ? CanvasEditMode.Reinforce
                : CanvasEditMode.Sabotage;
            bool opened = await binding.OpenAsync(mode);
            _opening = false;
            if (this == null || !isActiveAndEnabled || generation != _editGeneration || !opened)
            {
                if (opened) binding.Close();
                return;
            }
        }

        IsTouchingUp = true;
        _canvasPainter.ExternalPaintingActive = true;

        // 붓질 중에는 무기를 쏠 수 없어야 합니다 — 이젤과 같은 플래그를 씁니다.
        PaintingEasel.SetAnyPaintingActive(true);
    }

    private void StopTouchUp()
    {
        ++_editGeneration;
        IsTouchingUp = false;

        if (_canvasPainter != null)
        {
            _canvasPainter.ExternalPaintingActive = false;
            if (_canvasPainter.NetworkBinding != null) _canvasPainter.NetworkBinding.Close();
        }

        PaintingEasel.SetAnyPaintingActive(false);
    }

    /// <summary>밤 종료나 평가 배치에서 진행 중인 편집을 멱등하게 끝냅니다.</summary>
    public void ForceFinishIfTouchingUp()
    {
        ++_editGeneration;
        _opening = false;
        if (IsTouchingUp) StopTouchUp();
    }

    /// <summary>밤이 끝나 그림이 회수되거나 오브젝트가 꺼질 때 붓질 상태가 남지 않게 합니다.</summary>
    private void OnDisable()
    {
        ++_editGeneration;
        _opening = false;
        if (IsTouchingUp)
        {
            StopTouchUp();
        }
    }
}
