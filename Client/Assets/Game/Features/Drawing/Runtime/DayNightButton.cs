using UnityEngine;

/// <summary>
/// 걸어가서 E로 쓰는 <b>낮 전용</b> 콘솔입니다. 완전판 §2.1의 준비 완료 신고로,
/// "일정 시간 경과 후 종료됩니다. 모든 플레이어가 준비된 상태이면 종료 가능합니다"의
/// 뒤쪽 조건입니다. 다시 누르면 준비를 해제합니다.
/// </summary>
/// <remarks>
/// <b>밤·아침의 페이즈 스킵은 뺐습니다.</b> 테스트·페이싱용으로 같은 콘솔에 겹쳐 두었던
/// 것인데, 정상 플레이에서는 타이머가 알아서 넘기므로 플레이어에게는 <b>페이즈를 건너뛰는
/// 수단</b>일 뿐이었습니다. 낮이 아닐 때는 상호작용 대상에서 아예 빠지므로 프롬프트도
/// 뜨지 않습니다.
/// </remarks>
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

            // 낮이 아니면 CanInteract 가 false 라 여기까지 오지 않습니다. 그래도 다른
            // 표시 경로가 값을 물어볼 수 있어 빈 문자열로 답합니다.
            if (phase == null || phase.CurrentPhase != GamePhase.Day || phase.IsMatchOver)
            {
                return string.Empty;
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

    /// <summary>낮에만 쓸 수 있습니다. 밤·아침에는 프롬프트도 뜨지 않습니다.</summary>
    public bool CanInteract(Vector3 interactorPosition)
    {
        PhaseController phase = PhaseController.Instance;
        return phase != null && phase.CurrentPhase == GamePhase.Day && !phase.IsMatchOver;
    }

    public void Interact()
    {
        PhaseController phase = PhaseController.Instance;

        // 준비 신고뿐입니다. 전원이 준비되면 ToggleLocalReady가 알아서 낮을 끝냅니다.
        // 낮이 아니면 CanInteract 가 막지만, 판정과 실행 사이에 페이즈가 넘어갈 수
        // 있으므로 여기서도 한 번 봅니다.
        if (phase == null || phase.CurrentPhase != GamePhase.Day || phase.IsMatchOver) return;

        phase.ToggleLocalReady();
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
