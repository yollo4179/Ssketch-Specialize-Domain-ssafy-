using UnityEngine;

/// <summary>
/// 날씨 상태입니다. <see cref="DayNightController"/>의 형제로, 낮/밤이 만든 기준
/// 조명값 위에 보정을 곱합니다. 두 축을 하나로 합치지 않는 이유는 (낮·밤) ×
/// (맑음·흐림·비·안개) 조합이 상태로 폭발하기 때문입니다 — "밤에 비"는 두 축의 곱이지
/// 다섯 번째 상태가 아닙니다.
///
/// 실제로 스카이박스·태양·안개에 값을 쓰는 것은 <see cref="DayNightController"/> 한 곳
/// 뿐입니다. 여기서 직접 쓰면 낮/밤 전환이 다음 프레임에 덮어써서 날씨가 사라집니다.
///
/// SkyMaster 팩은 Built-in 파이프라인 전용이라 이 프로젝트(URP)에서 셰이더가 전부
/// 실패합니다. 그래서 하늘은 URP에서 그대로 도는 Skybox/Procedural + RenderSettings
/// 안개로 처리합니다. 나중에 SkyMaster URP 빌드를 받으면 이 클래스 내부만 그쪽 API
/// 호출로 갈아끼우면 되고, 버튼과 상태 전환은 그대로 씁니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class WeatherController : MonoBehaviour
{
    public static WeatherController Instance { get; private set; }

    [SerializeField] private WeatherConfig _config;

    /// <summary>현재 날씨의 목록 인덱스입니다. 종류가 데이터로 정의되므로 enum이 아닙니다.</summary>
    public int CurrentIndex { get; private set; }

    public string CurrentLabel => Config.LabelOf(CurrentIndex);
    public string NextLabel => Config.LabelOf(CurrentIndex + 1);

    /// <summary>등록된 날씨 개수입니다. 버튼이 패널 색을 계산할 때 씁니다.</summary>
    public int WeatherCount => Config.Count;

    private int _previousIndex;
    private float _transitionT = 1f;
    private WeatherConfig _fallbackConfig;
    private ParticleSystem _precipitation;
    private ParticleSystemRenderer _precipitationRenderer;
    private Transform _precipitationTransform;
    private WeatherConfig.ePrecipitation _activePrecipitation = WeatherConfig.ePrecipitation.None;
    private Camera _followCamera;
    private SkyClock.eSkyPhase _lastSkyPhase = SkyClock.eSkyPhase.Day;

    private WeatherConfig Config
    {
        get
        {
            if (_config != null) return _config;

            // 에셋이 연결되지 않아도 씬이 뜨게 한다. 기본값을 이 파일에 다시 적으면
            // 두 곳이 어긋나므로 WeatherConfig의 필드 초기값을 그대로 쓴다.
            if (_fallbackConfig == null)
            {
                _fallbackConfig = ScriptableObject.CreateInstance<WeatherConfig>();
                _fallbackConfig.name = "WeatherConfig (기본값)";
            }

            return _fallbackConfig;
        }
    }

    private void Awake()
    {
        Instance = this;
    }

    /// <summary>런타임에 조립될 때 설정 에셋을 주입합니다. null이면 기본값으로 돕니다.</summary>
    public void SetConfig(WeatherConfig config)
    {
        if (config != null)
        {
            _config = config;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (_fallbackConfig != null)
        {
            Destroy(_fallbackConfig);
            _fallbackConfig = null;
        }
    }

    private void Start()
    {
        _followCamera = Camera.main;
        EnsurePrecipitationSystem();
        ApplyPrecipitation(CurrentEntry());
        DayNightController.Instance?.RefreshLighting();
    }

    /// <summary>다음 날씨로 순환합니다. 버튼이 호출합니다.</summary>
    public void CycleWeather() => SetWeather(CurrentIndex + 1);

    public void SetWeather(int index)
    {
        int wrapped = Config.Wrap(index);
        if (wrapped == CurrentIndex) return;

        // 전환 중에 또 바뀌면 지금 화면에 보이는 중간값에서 이어간다.
        _previousIndex = CurrentIndex;
        CurrentIndex = wrapped;
        _transitionT = 0f;
    }

    private void Update()
    {
        FollowCamera();
        RefreshOnNightBoundary();

        if (_transitionT < 1f)
        {
            _transitionT = Mathf.MoveTowards(
                _transitionT, 1f, Time.deltaTime / Mathf.Max(0.01f, Config.TransitionDuration));

            ApplyPrecipitation(CurrentEntry());

            // 낮/밤 전환이 끝난 뒤에는 DayNightController.Update가 일찍 빠져나가므로,
            // 날씨만 바뀌는 동안에는 이쪽에서 갱신을 요청해야 화면에 반영된다.
            DayNightController.Instance?.RefreshLighting();
        }
    }

    /// <summary>
    /// 낮/밤 전환이 50%를 지나는 순간 하늘을 갈아끼워야 합니다. DayNightController는
    /// 전환 중 매 프레임 ApplyLighting을 부르지만, 경계를 넘은 프레임에만 스카이박스가
    /// 바뀌면 되므로 여기서 한 번만 갱신을 요청합니다.
    /// </summary>
    private void RefreshOnNightBoundary()
    {
        if (DayNightController.Instance == null) return;

        SkyClock.eSkyPhase phase = DayNightController.Instance.SkyPhase;
        if (phase == _lastSkyPhase) return;

        _lastSkyPhase = phase;
        DayNightController.Instance.RefreshLighting();
    }

    /// <summary>낮/밤이 만든 기준값 위에 현재 날씨 보정을 얹습니다.</summary>
    public void ModifyLighting(ref EnvironmentLighting lighting)
    {
        WeatherConfig.WeatherEntry s = CurrentEntry();

        // 하늘 사진은 섞을 수 없어 전환 중간(50%)에 한 번 갈아끼운다. 그 앞뒤로 색과
        // 노출이 보간되므로, 가장 어두워진 지점에서 바뀌어 이음매가 거의 안 보인다.
        int skyIndex = _transitionT >= 0.5f ? CurrentIndex : _previousIndex;
        SkyClock.eSkyPhase phase = DayNightController.Instance != null
            ? DayNightController.Instance.SkyPhase
            : SkyClock.eSkyPhase.Day;
        lighting.SkyboxMaterial = Config.SkyOf(skyIndex, phase);

        lighting.SkyTint = Desaturate(lighting.SkyTint, s.Saturation);
        lighting.GroundColor = Desaturate(lighting.GroundColor, s.Saturation);
        lighting.Exposure *= s.ExposureScale;
        lighting.AtmosphereThickness =
            Mathf.Max(0f, lighting.AtmosphereThickness + s.AtmosphereThicknessOffset);
        // 태양은 그림자의 방향과 세기를 만든다. 날씨 배율을 그대로 받는다.
        lighting.SunColor = Desaturate(lighting.SunColor, SunSaturationOf(s.Saturation));
        lighting.SunIntensity *= s.SunIntensityScale;

        // 환경광은 씬이 보이느냐를 결정하므로 날씨 배율을 절반만 받는다. 그대로 받으면
        // 우주(0.25배)나 폭풍(0.15배)에서 물체가 형태조차 안 보인다.
        lighting.AmbientColor = Desaturate(lighting.AmbientColor, SunSaturationOf(s.Saturation))
                                * Mathf.Lerp(1f, s.SunIntensityScale, AmbientWeatherInfluence);
        lighting.AmbientColor.a = 1f;

        if (s.FogDensity > 0f)
        {
            lighting.FogEnabled = true;

            // 날씨 안개는 밀도로 두껍게 덮는 쪽이라 지수 감쇠를 쓴다. 기본 대기감은
            // Linear 라, 여기서 모드를 같이 바꿔 주지 않으면 밀도가 무시된다.
            lighting.FogMode = FogMode.ExponentialSquared;
            lighting.FogDensity = s.FogDensity;

            // 안개 색은 하늘 밝기를 따라가야 밤 안개가 낮처럼 하얗게 뜨지 않는다.
            lighting.FogColor = s.FogColor * Mathf.Clamp01(lighting.Exposure);
            lighting.FogColor.a = 1f;
        }
    }

    private WeatherConfig.WeatherEntry CurrentEntry()
    {
        WeatherConfig config = Config;
        if (_transitionT >= 1f) return config.Get(CurrentIndex);

        return WeatherConfig.Blend(
            config.Get(_previousIndex), config.Get(CurrentIndex), _transitionT);
    }

    /// <summary>날씨의 채도 보정이 환경광·태양색에 반영되는 비율입니다. 하늘은 날씨를
    /// 그대로 받아 잿빛이 되어야 하지만, 씬 조명까지 같이 빠지면 전체 색감이 무너집니다.</summary>
    private const float LightSaturationInfluence = 0.4f;

    /// <summary>날씨의 밝기 보정이 환경광에 반영되는 비율입니다.</summary>
    private const float AmbientWeatherInfluence = 0.45f;

    /// <summary>하늘용 채도를 조명용으로 완화합니다 — 1에 가깝게 끌어올립니다.</summary>
    private static float SunSaturationOf(float skySaturation) =>
        Mathf.Lerp(1f, skySaturation, LightSaturationInfluence);

    /// <summary>채도만 낮춥니다. 명도를 건드리면 밤이 과도하게 밝아집니다.</summary>
    private static Color Desaturate(Color color, float saturation)
    {
        Color.RGBToHSV(color, out float h, out float s, out float v);
        return Color.HSVToRGB(h, s * Mathf.Clamp01(saturation), v);
    }

    // ---------------------------------------------------------------- 비 파티클

    /// <summary>
    /// 강수는 카메라를 따라다니는 파티클 하나로 처리합니다. 비와 눈이 같은 시스템을
    /// 공유하고 속도·크기·렌더 방식만 바꾸는데, 둘을 따로 두면 전환할 때 한쪽이 남아
    /// 비와 눈이 동시에 내리는 상태가 생기기 때문입니다.
    ///
    /// 프리팹 대신 런타임 조립인 이유는 URP 파티클 셰이더를 코드에서 붙이는 편이
    /// 파이프라인 전환에 덜 취약하기 때문입니다. 룩을 다듬을 단계가 되면 프리팹으로
    /// 승격하는 것이 맞습니다.
    /// </summary>
    private void EnsurePrecipitationSystem()
    {
        if (_precipitation != null) return;

        GameObject particleObject = new GameObject("WeatherPrecipitation");
        particleObject.transform.SetParent(transform, false);
        _precipitationTransform = particleObject.transform;
        _precipitation = particleObject.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = _precipitation.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 6000;

        ParticleSystem.ShapeModule shape = _precipitation.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Config.PrecipitationRadius;
        shape.rotation = new Vector3(90f, 0f, 0f); // 아래로 뿌린다

        ParticleSystem.EmissionModule emission = _precipitation.emission;
        emission.rateOverTime = 0f;

        _precipitationRenderer = particleObject.GetComponent<ParticleSystemRenderer>();
        _precipitationRenderer.material = BuildPrecipitationMaterial();
        _precipitationRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _precipitationRenderer.receiveShadows = false;

        _precipitation.Play();
    }

    private static Material BuildPrecipitationMaterial()
    {
        // URP 파티클 셰이더를 먼저 찾고, 없으면 내장 파티클 셰이더로 물러난다.
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Sprites/Default");

        Material material = new Material(shader) { name = "RuntimePrecipitation" };
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f); // Transparent
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);     // Alpha
        material.renderQueue = 3000;
        return material;
    }

    /// <summary>
    /// 강수량과 종류를 반영합니다. 비는 길게 늘어난 선으로 빠르게, 눈은 둥근 알갱이로
    /// 천천히 흩날립니다.
    /// </summary>
    private void ApplyPrecipitation(WeatherConfig.WeatherEntry entry)
    {
        if (_precipitation == null) return;

        ParticleSystem.EmissionModule emission = _precipitation.emission;
        emission.rateOverTime =
            entry.Precipitation == WeatherConfig.ePrecipitation.None ? 0f : entry.PrecipitationRate;

        if (entry.Precipitation == _activePrecipitation) return;
        _activePrecipitation = entry.Precipitation;

        bool isSnow = entry.Precipitation == WeatherConfig.ePrecipitation.Snow;
        float speed = isSnow
            ? Config.RainFallSpeed * Config.SnowSpeedScale
            : Config.RainFallSpeed;

        ParticleSystem.MainModule main = _precipitation.main;
        main.startSpeed = speed;
        main.startSize = isSnow ? 0.14f : 0.06f;
        main.startLifetime = Config.PrecipitationHeight / Mathf.Max(1f, speed) * 1.4f;
        main.gravityModifier = isSnow ? 0.02f : 0.2f;
        main.startColor = isSnow
            ? new Color(1f, 1f, 1f, 0.85f)
            : new Color(0.72f, 0.78f, 0.88f, 0.55f);

        // 눈은 옆으로 흩날려야 자연스럽다. 비는 곧게 떨어진다.
        ParticleSystem.NoiseModule noise = _precipitation.noise;
        noise.enabled = isSnow;
        if (isSnow)
        {
            noise.strength = 0.6f;
            noise.frequency = 0.25f;
        }

        if (_precipitationRenderer != null)
        {
            _precipitationRenderer.renderMode = isSnow
                ? ParticleSystemRenderMode.Billboard
                : ParticleSystemRenderMode.Stretch;
            _precipitationRenderer.velocityScale = isSnow ? 0f : 0.12f;
            _precipitationRenderer.lengthScale = 1f;
        }
    }

    /// <summary>강수가 플레이어를 따라오게 합니다. 안 따라오면 스폰 지점에만 비가 옵니다.</summary>
    private void FollowCamera()
    {
        if (_precipitationTransform == null) return;

        if (_followCamera == null)
        {
            _followCamera = Camera.main;
            if (_followCamera == null) return;
        }

        Vector3 position = _followCamera.transform.position;
        position.y += Config.PrecipitationHeight;
        _precipitationTransform.position = position;
    }
}
