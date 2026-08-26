using UnityEngine;

/// <summary>
/// 낮/밤 조명·스카이박스 상태입니다. PhaseController가 현재 페이즈에 맞춰 Toggle()을
/// 호출해 동기화합니다. PaintingEasel은 IsNight를 읽어 소유하지 않은 스테이션에 대한
/// 밤 시간 예외(낮: 내 스테이션만, 밤: 아무거나)를 판단합니다.
///
/// 스카이박스는 Awake 시점에 할당된 머티리얼을 런타임 복제해서만 수정하므로 원본 에셋을
/// 건드리지 않습니다.
/// </summary>
public sealed class DayNightController : MonoBehaviour
{
    public static DayNightController Instance { get; private set; }

    public bool IsNight { get; private set; }

    [Header("Transition")]
    [SerializeField] private float _transitionDuration = 3f;

    [Header("Skybox (Skybox/Procedural)")]
    [SerializeField] private Color _daySkyTint = new Color(0.325f, 0.639f, 0.878f);
    [SerializeField] private Color _nightSkyTint = new Color(0.04f, 0.06f, 0.14f);
    [SerializeField] private Color _dayGroundColor = new Color(0.639f, 0.78f, 0.541f);
    [SerializeField] private Color _nightGroundColor = new Color(0.02f, 0.03f, 0.05f);
    [SerializeField] private float _dayExposure = 1.35f;
    [SerializeField] private float _nightExposure = 0.2f;
    [SerializeField] private float _dayAtmosphereThickness = 0.62f;
    [SerializeField] private float _nightAtmosphereThickness = 0.9f;

    [Header("Sun Light")]
    [SerializeField] private Color _dayLightColor = Color.white;
    [SerializeField] private Color _nightLightColor = new Color(0.35f, 0.42f, 0.65f);
    [SerializeField] private float _dayLightIntensity = 2f;
    [SerializeField] private float _nightLightIntensity = 0.12f;

    private Material _runtimeSkybox;
    private Light _sunLight;
    private float _transitionT;
    private float _transitionTarget;
    private float _ambientRefreshCooldown;

    private void Awake()
    {
        Instance = this;

        if (RenderSettings.skybox != null)
        {
            _runtimeSkybox = new Material(RenderSettings.skybox);
            RenderSettings.skybox = _runtimeSkybox;
        }

        _sunLight = RenderSettings.sun;
        if (_sunLight == null)
        {
            foreach (Light candidate in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (candidate.type == LightType.Directional)
                {
                    _sunLight = candidate;
                    break;
                }
            }
        }

        ApplyLighting(0f);
        DynamicGI.UpdateEnvironment();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void Toggle()
    {
        IsNight = !IsNight;
        _transitionTarget = IsNight ? 1f : 0f;
    }

    private void Update()
    {
        if (Mathf.Approximately(_transitionT, _transitionTarget))
        {
            return;
        }

        float maxDelta = Time.deltaTime / Mathf.Max(0.01f, _transitionDuration);
        _transitionT = Mathf.MoveTowards(_transitionT, _transitionTarget, maxDelta);
        ApplyLighting(_transitionT);

        _ambientRefreshCooldown -= Time.deltaTime;
        bool justFinished = Mathf.Approximately(_transitionT, _transitionTarget);
        if (_ambientRefreshCooldown <= 0f || justFinished)
        {
            DynamicGI.UpdateEnvironment();
            _ambientRefreshCooldown = 0.1f;
        }
    }

    private void ApplyLighting(float t)
    {
        if (_runtimeSkybox != null)
        {
            if (_runtimeSkybox.HasProperty("_SkyTint"))
            {
                _runtimeSkybox.SetColor("_SkyTint", Color.Lerp(_daySkyTint, _nightSkyTint, t));
            }

            if (_runtimeSkybox.HasProperty("_GroundColor"))
            {
                _runtimeSkybox.SetColor("_GroundColor", Color.Lerp(_dayGroundColor, _nightGroundColor, t));
            }

            if (_runtimeSkybox.HasProperty("_Exposure"))
            {
                _runtimeSkybox.SetFloat("_Exposure", Mathf.Lerp(_dayExposure, _nightExposure, t));
            }

            if (_runtimeSkybox.HasProperty("_AtmosphereThickness"))
            {
                _runtimeSkybox.SetFloat(
                    "_AtmosphereThickness",
                    Mathf.Lerp(_dayAtmosphereThickness, _nightAtmosphereThickness, t));
            }
        }

        if (_sunLight != null)
        {
            _sunLight.color = Color.Lerp(_dayLightColor, _nightLightColor, t);
            _sunLight.intensity = Mathf.Lerp(_dayLightIntensity, _nightLightIntensity, t);
        }
    }
}
