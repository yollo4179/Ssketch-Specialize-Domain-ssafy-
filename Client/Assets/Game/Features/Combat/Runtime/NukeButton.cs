using UnityEngine;

/// <summary>
/// 마을 한켠의 커다란 빨간 버튼입니다(원본 specialized_project의 NukeButton 이식). 다가가
/// E를 누르면 <see cref="NukeStrike"/>를 발사합니다. 원본은 자체 OnGUI 프롬프트/거리 판정을
/// 직접 구현했지만, 이 프로젝트는 IInteractable + PlayerInteractor + UI_InteractionPrompt로
/// 이미 그 자리를 대체하고 있어 여기 맞춰 이식합니다. 버튼 뚜껑(Cap)은 쿨다운 동안 눌린
/// 채로 있다가 서서히 튀어 올라, 상태를 UI 없이도 눈으로 알 수 있습니다.
/// </summary>
[RequireComponent(typeof(NukeStrike))]
[DisallowMultipleComponent]
public sealed class NukeButton : MonoBehaviour, IInteractable
{
    [SerializeField] private Transform _cap;
    [SerializeField] private float _pressDistance = 3.5f;
    [SerializeField] private float _cooldown = 20f;
    [Tooltip("누른 시점부터 폭탄이 나타나기까지의 지연.")]
    [SerializeField] private float _launchDelay = 0.6f;

    [Header("Cap travel")]
    [SerializeField] private float _capPressDepth = 0.22f;
    [SerializeField] private float _capReturnSeconds = 1.2f;

    private NukeStrike _strike;
    private float _nextPressTime;
    private float _pressedAt = -999f;
    private Vector3 _capRestPosition;
    private bool _launchPending;
    private float _launchAt;

    public float InteractionRange => _pressDistance;

    public string InteractPromptText => Ready
        ? "E : 핵 버튼 발사"
        : "재충전 중 (" + Mathf.CeilToInt(_nextPressTime - Time.time) + "s)";

    public bool HoldsInteractorInPlace => false;

    private bool Ready => Time.time >= _nextPressTime;

    /// <summary>CombatSliceBootstrap이 전달 — 폭발의 코어 이펙트(ExplosionEffect)만 FX
    /// 풀을 쓰도록 NukeStrike에 그대로 넘깁니다.</summary>
    public void Configure(PoolScope poolScope)
    {
        _strike = _strike != null ? _strike : GetComponent<NukeStrike>();
        _strike.Configure(poolScope);
    }

    private void Awake()
    {
        _strike = GetComponent<NukeStrike>();

        if (_cap == null)
        {
            _cap = transform.Find("Cap");
        }

        if (_cap != null)
        {
            _capRestPosition = _cap.localPosition;
        }
    }

    public bool CanInteract(Vector3 interactorPosition) => true;

    public void Interact() => Press();

    private void Update()
    {
        if (_launchPending && Time.time >= _launchAt)
        {
            _launchPending = false;
            _strike.Launch();
        }

        if (_cap == null)
        {
            return;
        }

        float since = Time.time - _pressedAt;
        float t = Mathf.Clamp01(since / Mathf.Max(0.01f, _capReturnSeconds));
        _cap.localPosition = _capRestPosition - Vector3.up * (_capPressDepth * (1f - t));
    }

    public void Press()
    {
        if (!Ready)
        {
            return;
        }

        _nextPressTime = Time.time + _cooldown;
        _pressedAt = Time.time;
        _launchPending = true;
        _launchAt = Time.time + _launchDelay;
    }
}
