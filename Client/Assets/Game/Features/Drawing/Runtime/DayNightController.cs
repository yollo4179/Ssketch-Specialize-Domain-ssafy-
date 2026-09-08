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
    [Tooltip("낮 태양색입니다. 순백 2.0 이던 것을 Synty PolygonNature 데모 쪽으로 옮긴 "
        + "따뜻한 색(255,224,184)·1.7 입니다. 데모 값(255,194,128)을 그대로 쓰면 우리 "
        + "올리브색 바닥과 겹쳐 화면이 겨자색이 됩니다. 순백 강광은 로우폴리 면을 전부 "
        + "같은 밝기로 씻어내서 형태가 납작해 보입니다.")]
    [SerializeField] private Color _dayLightColor = new Color(1f, 0.88f, 0.72f);
    [SerializeField] private Color _nightLightColor = new Color(0.35f, 0.42f, 0.65f);
    [SerializeField] private float _dayLightIntensity = 1.7f;

    [Tooltip("밤 태양(달빛) 강도. 너무 낮추면 물체 형태가 안 보입니다. "
        + "예전 0.12는 하늘 사진을 쓰기 전 절차적 하늘 기준이라 지금은 과했습니다.")]
    [SerializeField] private float _nightLightIntensity = 0.55f;

    [Header("Fill Light — 태양 반대편에서 넣는 푸른 보조광")]
    [Tooltip("끄면 태양 하나만 씁니다. 켜면 태양 반대편에 약한 푸른 빛을 하나 더 세워 "
        + "그림자 쪽 면이 새까맣게 죽지 않게 합니다. Synty 데모가 쓰는 방식이고, "
        + "따뜻한 태양과 짝을 이뤄야 로우폴리 면이 서로 구분됩니다.")]
    [SerializeField] private bool _useFillLight = true;

    [SerializeField] private Color _dayFillColor = new Color(0.599f, 0.689f, 0.904f);
    [SerializeField] private Color _nightFillColor = new Color(0.25f, 0.32f, 0.55f);
    [SerializeField] private float _dayFillIntensity = 0.55f;
    [SerializeField] private float _nightFillIntensity = 0.15f;

    [Tooltip("보조광의 방향입니다. 태양(50, 330)의 대략 반대편에서 비춥니다.")]
    [SerializeField] private Vector3 _fillLightEulerAngles = new Vector3(49f, 149f, 0f);

    [Header("Fog — 기본 대기감")]
    [Tooltip("끄면 예전처럼 날씨가 켤 때만 안개가 낍니다. 켜면 맑은 날에도 옅게 깔려 "
        + "먼 산과 가까운 나무가 거리로 구분됩니다. 데모의 대기감 대부분이 여기서 옵니다.")]
    [SerializeField] private bool _useBaseFog = true;

    [SerializeField] private Color _dayFogColor = new Color(0.925f, 0.876f, 0.782f);
    [SerializeField] private Color _nightFogColor = new Color(0.10f, 0.13f, 0.22f);

    [Tooltip("기본 안개가 시작·포화하는 거리(m)입니다. Linear 를 쓰는 이유는 맵 크기에 "
        + "맞춰 눈금을 직접 잡을 수 있어서입니다 — ExponentialSquared 는 밀도 하나로 "
        + "가까운 곳과 먼 곳이 함께 움직여서, 눈앞이 멀쩡할 만큼 낮추면 산이 안 잠기고 "
        + "산을 잠기게 하면 위에서 본 맵이 통째로 뿌예집니다.")]
    [SerializeField] private float _dayFogStart = 40f;
    [SerializeField] private float _dayFogEnd = 400f;
    [SerializeField] private float _nightFogStart = 25f;
    [SerializeField] private float _nightFogEnd = 260f;

    [Header("Ambient — 하늘과 분리된 씬 조명")]
    [Tooltip("환경광을 스카이박스가 아니라 이 값에서 직접 만듭니다. Skybox 모드로 두면 "
        + "밤 하늘 사진이나 우주 배경처럼 어두운 하늘에서 씬 전체가 같이 죽습니다.")]
    [SerializeField] private bool _overrideAmbient = true;
    [SerializeField] private Color _dayAmbient = new Color(0.46f, 0.52f, 0.62f);

    [Tooltip("밤 환경광. 밝기만 떨어지고 색감은 유지되도록 푸른 기가 도는 회색을 씁니다.")]
    [SerializeField] private Color _nightAmbient = new Color(0.30f, 0.34f, 0.44f);

    private Material _runtimeSkybox;

    // 원본 에셋 → 런타임 복제본. 날씨마다 하늘을 갈아끼우므로 복제본을 캐시해
    // 전환할 때마다 새 Material을 만들지 않는다.
    private readonly System.Collections.Generic.Dictionary<Material, Material> _skyboxClones =
        new System.Collections.Generic.Dictionary<Material, Material>();
    private Material _activeSkyboxSource;
    private Light _sunLight;
    private Light _fillLight;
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

        EnsureFillLight();

        ApplyLighting(0f);
        DynamicGI.UpdateEnvironment();
    }

    /// <summary>
    /// 보조광을 직접 세웁니다. 씬에 미리 두지 않는 이유는 위 <see cref="_sunLight"/> 탐색이
    /// "첫 번째 Directional"을 집기 때문입니다 — 씬에 방향광이 둘이면 어느 쪽이 태양으로
    /// 잡힐지 순서에 달리고, 그러면 밤에 보조광만 밝은 상태가 나올 수 있습니다.
    /// 태양을 먼저 확정한 뒤 여기서 만들면 그 모호함이 아예 생기지 않습니다.
    /// </summary>
    private void EnsureFillLight()
    {
        if (!_useFillLight)
        {
            return;
        }

        var holder = new GameObject("FillLight");
        holder.transform.SetParent(transform, false);
        holder.transform.rotation = Quaternion.Euler(_fillLightEulerAngles);

        _fillLight = holder.AddComponent<Light>();
        _fillLight.type = LightType.Directional;

        // 그림자는 태양 하나로 충분합니다. 보조광까지 그림자를 드리우면 섀도우 패스가
        // 두 배가 되는데, 얻는 것은 반대편에서 온 흐린 겹그림자뿐입니다.
        _fillLight.shadows = LightShadows.None;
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
        FillColor = Color.Lerp(_dayFillColor, _nightFillColor, t),
        FillIntensity = Mathf.Lerp(_dayFillIntensity, _nightFillIntensity, t),
        FogEnabled = _useBaseFog,
        FogMode = FogMode.Linear,
        FogColor = Color.Lerp(_dayFogColor, _nightFogColor, t),
        FogStart = Mathf.Lerp(_dayFogStart, _nightFogStart, t),
        FogEnd = Mathf.Lerp(_dayFogEnd, _nightFogEnd, t),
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

        if (_fillLight != null)
        {
            _fillLight.color = lighting.FillColor;
            _fillLight.intensity = lighting.FillIntensity;
        }

        if (_overrideAmbient)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = lighting.AmbientColor;
        }

        RenderSettings.fog = lighting.FogEnabled;
        if (lighting.FogEnabled)
        {
            RenderSettings.fogMode = lighting.FogMode;
            RenderSettings.fogColor = lighting.FogColor;

            if (lighting.FogMode == FogMode.Linear)
            {
                RenderSettings.fogStartDistance = lighting.FogStart;
                RenderSettings.fogEndDistance = lighting.FogEnd;
            }
            else
            {
                RenderSettings.fogDensity = lighting.FogDensity;
            }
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

    /// <summary>태양 반대편에서 넣는 보조광입니다. 그림자 쪽 면이 검게 죽는 것을 막습니다.
    /// 날씨가 태양만 줄이면 그늘이 통째로 사라지므로 두 값을 같이 다룹니다.</summary>
    public Color FillColor;
    public float FillIntensity;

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

    /// <summary>맑은 날 기본 대기감은 거리 눈금을 직접 잡을 수 있는 Linear 로 깝니다.
    /// 비·안개 날씨는 ExponentialSquared 로 바꿔 밀도 하나로 두껍게 덮습니다.</summary>
    public FogMode FogMode;

    /// <summary>Linear 안개가 시작·포화하는 거리(m). ExponentialSquared 에서는 안 씁니다.</summary>
    public float FogStart;
    public float FogEnd;
    public Color FogColor;
    public float FogDensity;
}
