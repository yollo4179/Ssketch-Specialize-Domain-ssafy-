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

    [Tooltip("밤 태양(달빛) 강도. 너무 낮추면 물체 형태가 안 보입니다. "
        + "예전 0.12는 하늘 사진을 쓰기 전 절차적 하늘 기준이라 지금은 과했습니다.")]
    [SerializeField] private float _nightLightIntensity = 0.55f;

    [Header("Ambient — 하늘과 분리된 씬 조명")]
    [Tooltip("환경광을 스카이박스가 아니라 이 값에서 직접 만듭니다. Skybox 모드로 두면 "
        + "밤 하늘 사진이나 우주 배경처럼 어두운 하늘에서 씬 전체가 같이 죽습니다.")]
    [SerializeField] private bool _overrideAmbient = true;
    [SerializeField] private Color _dayAmbient = new Color(0.62f, 0.64f, 0.66f);

    [Tooltip("밤 환경광. 밝기만 떨어지고 색감은 유지되도록 푸른 기가 도는 회색을 씁니다.")]
    [SerializeField] private Color _nightAmbient = new Color(0.30f, 0.34f, 0.44f);

    private Material _runtimeSkybox;

    // 원본 에셋 → 런타임 복제본. 날씨마다 하늘을 갈아끼우므로 복제본을 캐시해
    // 전환할 때마다 새 Material을 만들지 않는다.
    private readonly System.Collections.Generic.Dictionary<Material, Material> _skyboxClones =
        new System.Collections.Generic.Dictionary<Material, Material>();
    private Material _activeSkyboxSource;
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

        foreach (Material clone in _skyboxClones.Values)
        {
            if (clone != null) Destroy(clone);
        }

        _skyboxClones.Clear();
    }

    /// <summary>
    /// 요청된 하늘로 갈아끼웁니다. 원본 에셋을 직접 <see cref="RenderSettings.skybox"/>에
    /// 넣으면 색 보정이 에셋에 그대로 저장되므로, 복제본을 만들어 씁니다.
    /// </summary>
    private void SwitchSkyboxIfNeeded(Material source)
    {
        if (source == null || source == _activeSkyboxSource)
        {
            return;
        }

        if (!_skyboxClones.TryGetValue(source, out Material clone) || clone == null)
        {
            clone = new Material(source) { name = source.name + " (runtime)" };
            _skyboxClones[source] = clone;
        }

        _activeSkyboxSource = source;
        _runtimeSkybox = clone;
        RenderSettings.skybox = clone;
    }

    public void Toggle()
    {
        IsNight = !IsNight;
        _transitionTarget = IsNight ? 1f : 0f;
    }

    /// <summary>0 = 완전한 낮, 1 = 완전한 밤. 전환 중에는 그 사이 값입니다.</summary>
    public float NightBlend => _transitionT;

    /// <summary>
    /// 낮/밤은 그대로인데 날씨만 바뀌었을 때 <see cref="WeatherController"/>가 호출합니다.
    /// <see cref="Update"/>는 전환이 끝나면 일찍 빠져나가므로, 이 진입점이 없으면 날씨
    /// 변화가 다음 낮/밤 전환 때까지 화면에 반영되지 않습니다.
    /// </summary>
    public void RefreshLighting()
    {
        ApplyLighting(_transitionT);
        DynamicGI.UpdateEnvironment();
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

    /// <summary>
    /// 낮/밤 축이 만든 기준 상태입니다. 날씨는 이 위에 보정을 곱합니다 — 두 축을 하나로
    /// 합치면 (낮·밤) × (맑음·흐림·비·안개) 조합이 상태로 폭발하기 때문입니다.
    /// </summary>
    private EnvironmentLighting BuildBaseLighting(float t) => new EnvironmentLighting
    {
        SkyTint = Color.Lerp(_daySkyTint, _nightSkyTint, t),
        GroundColor = Color.Lerp(_dayGroundColor, _nightGroundColor, t),
        Exposure = Mathf.Lerp(_dayExposure, _nightExposure, t),
        AtmosphereThickness = Mathf.Lerp(_dayAtmosphereThickness, _nightAtmosphereThickness, t),
        SunColor = Color.Lerp(_dayLightColor, _nightLightColor, t),
        SunIntensity = Mathf.Lerp(_dayLightIntensity, _nightLightIntensity, t),
        AmbientColor = Color.Lerp(_dayAmbient, _nightAmbient, t),
        FogEnabled = false,
        FogColor = Color.gray,
        FogDensity = 0f
    };

    private void ApplyLighting(float t)
    {
        EnvironmentLighting lighting = BuildBaseLighting(t);

        // 날씨는 선택 사항이다. 씬에 WeatherController가 없어도 낮/밤은 그대로 동작한다.
        if (WeatherController.Instance != null)
        {
            WeatherController.Instance.ModifyLighting(ref lighting);
        }

        SwitchSkyboxIfNeeded(lighting.SkyboxMaterial);

        if (_runtimeSkybox != null)
        {
            if (_runtimeSkybox.HasProperty("_SkyTint"))
            {
                _runtimeSkybox.SetColor("_SkyTint", lighting.SkyTint);
            }

            // Skybox/Cubemap·Panoramic(AllSky의 Equirect)은 _SkyTint 대신 _Tint를 쓴다.
            // 사진 하늘은 원본 색을 살려야 하므로 흰색 쪽으로 절반만 끌어당긴다 —
            // 절차적 하늘처럼 그대로 곱하면 사진이 물빠진 것처럼 된다.
            if (_runtimeSkybox.HasProperty("_Tint"))
            {
                _runtimeSkybox.SetColor("_Tint", Color.Lerp(Color.gray, lighting.SkyTint, 0.5f));
            }

            if (_runtimeSkybox.HasProperty("_GroundColor"))
            {
                _runtimeSkybox.SetColor("_GroundColor", lighting.GroundColor);
            }

            if (_runtimeSkybox.HasProperty("_Exposure"))
            {
                _runtimeSkybox.SetFloat("_Exposure", lighting.Exposure);
            }

            if (_runtimeSkybox.HasProperty("_AtmosphereThickness"))
            {
                _runtimeSkybox.SetFloat("_AtmosphereThickness", lighting.AtmosphereThickness);
            }
        }

        if (_sunLight != null)
        {
            _sunLight.color = lighting.SunColor;
            _sunLight.intensity = lighting.SunIntensity;
        }

        if (_overrideAmbient)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = lighting.AmbientColor;
        }

        RenderSettings.fog = lighting.FogEnabled;
        if (lighting.FogEnabled)
        {
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = lighting.FogColor;
            RenderSettings.fogDensity = lighting.FogDensity;
        }
    }
}

/// <summary>
/// 한 프레임의 최종 환경 조명 값입니다. 낮/밤이 기준값을 만들고 날씨가 그 위에 보정을
/// 얹은 뒤, <see cref="DayNightController"/>가 한 곳에서 실제로 적용합니다.
/// 두 축이 각자 스카이박스에 절대값을 쓰면 서로 덮어써서 나중에 쓴 쪽만 남습니다.
/// </summary>
public struct EnvironmentLighting
{
    public Color SkyTint;
    public Color GroundColor;
    public float Exposure;
    public float AtmosphereThickness;
    public Color SunColor;
    public float SunIntensity;

    /// <summary>씬 전체를 채우는 환경광입니다. 하늘과 분리해 두는 이유는, 스카이박스에서
    /// 뽑으면 어두운 밤 하늘·우주 배경에서 씬이 통째로 검게 죽기 때문입니다.</summary>
    public Color AmbientColor;

    /// <summary>이 프레임에 써야 할 스카이박스 원본입니다. null이면 지금 하늘을 유지하고
    /// 색만 보정합니다. <see cref="DayNightController"/>가 원본을 복제해서 쓰므로
    /// 에셋 자체는 바뀌지 않습니다.</summary>
    public Material SkyboxMaterial;

    /// <summary>URP는 Built-in과 달리 이미지 이펙트 안개를 안 쓰고
    /// <see cref="RenderSettings"/>의 내장 안개를 그대로 씁니다.</summary>
    public bool FogEnabled;
    public Color FogColor;
    public float FogDensity;
}
