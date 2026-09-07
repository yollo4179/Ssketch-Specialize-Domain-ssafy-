using UnityEngine;

/// <summary>
/// 걸어가서 E로 쓰는 콘솔입니다. 페이즈에 따라 하는 일이 다릅니다.
///
/// <b>낮</b>에는 완전판 §2.1의 준비 완료 신고입니다 — "일정 시간 경과 후 종료됩니다.
/// 모든 플레이어가 준비된 상태이면 종료 가능합니다"의 뒤쪽 조건이고, 다시 누르면
/// 준비를 해제합니다.
///
/// <b>밤/아침</b>에는 예전부터 있던 페이즈 스킵입니다(테스트/페이싱용 —
/// 정상적으로는 타이머로 자동 진행됩니다). 이 두 페이즈에는 준비라는 개념이 없어
/// 같은 콘솔에 겹쳐 두어도 뜻이 헷갈리지 않습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class DayNightButton : MonoBehaviour, IInteractable
{
    [SerializeField] private float _interactionRange = 3f;
    [SerializeField] private Renderer _panelRenderer;
    [SerializeField] private Material _dayMaterial;
    [SerializeField] private Material _nightMaterial;

    public float InteractionRange => _interactionRange;

    public string InteractPromptText
    {
        get
        {
            PhaseController phase = PhaseController.Instance;
            if (phase.CurrentPhase != GamePhase.Day || phase.IsMatchOver)
            {
                return "E : 다음 페이즈로 (" + phase.PeekNextPhaseLabel() + ")";
            }

            MatchParticipant local = phase.Match.FindByLabel(MatchDirector.LocalPlayerLabel);
            bool ready = local != null && local.IsReady;
            return ready
                ? "E : 준비 해제 (" + phase.Match.ReadyCount + "/" +
                    phase.Match.Participants.Count + ")"
                : "E : 준비 완료 (" + phase.Match.ReadyCount + "/" +
                    phase.Match.Participants.Count + ")";
        }
    }

    public bool HoldsInteractorInPlace => false;

    public void Configure(Renderer panelRenderer, Material dayMaterial, Material nightMaterial)
    {
        _panelRenderer = panelRenderer;
        _dayMaterial = dayMaterial;
        _nightMaterial = nightMaterial;
        UpdatePanel();
    }

    private void Start()
    {
        UpdatePanel();
    }

    public bool CanInteract(Vector3 interactorPosition) => true;

    public void Interact()
    {
        PhaseController phase = PhaseController.Instance;

        // 낮에는 준비 신고입니다. 전원이 준비되면 ToggleLocalReady가 알아서 낮을 끝냅니다.
        if (phase.CurrentPhase == GamePhase.Day && !phase.IsMatchOver)
        {
            phase.ToggleLocalReady();
        }
        else
        {
            phase.AdvancePhase();
        }

        UpdatePanel();
    }

    private void UpdatePanel()
    {
        if (_panelRenderer == null)
        {
            return;
        }

        bool isNight = DayNightController.Instance != null && DayNightController.Instance.IsNight;
        Material target = isNight ? _nightMaterial : _dayMaterial;
        if (target != null)
        {
            _panelRenderer.sharedMaterial = target;
        }
    }
}
