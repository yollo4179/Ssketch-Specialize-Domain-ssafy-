using UnityEngine;

/// <summary>
/// PhaseController.AdvancePhase()를 수동으로 트리거하는 걸어서 상호작용하는 콘솔입니다.
/// PlayerInteractor가 IInteractable로 인식해 E로 실행합니다 (테스트/페이싱용 스킵 —
/// 정상적으로는 타이머로 자동 진행됩니다).
/// </summary>
[DisallowMultipleComponent]
public sealed class DayNightButton : MonoBehaviour, IInteractable
{
    [SerializeField] private float _interactionRange = 3f;
    [SerializeField] private Renderer _panelRenderer;
    [SerializeField] private Material _dayMaterial;
    [SerializeField] private Material _nightMaterial;

    public float InteractionRange => _interactionRange;

    public string InteractPromptText =>
        "E : 다음 페이즈로 (" + PhaseController.Instance.PeekNextPhaseLabel() + ")";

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
        PhaseController.Instance.AdvancePhase();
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
