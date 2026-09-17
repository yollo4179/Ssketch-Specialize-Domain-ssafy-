using UnityEngine;

/// <summary>
/// 하루의 흐름입니다. 해가 뜨고 지고, 그 자리에 달이 뜨고 집니다.
///
/// <b>시각은 페이즈가 정합니다.</b> <see cref="SkyClock"/>이 페이즈와 그 진행률을 24시간
/// 시계 위의 한 점으로 옮기고, 이 컴포넌트는 그 시각으로 (1) 해·달의 방향과 (2) 하늘·빛의
/// 색을 만듭니다. 시각을 네트워크로 주고받지 않는 이유가 여기 있습니다 — 모두가 같은
/// 페이즈와 같은 진행률을 보고 있으면 계산 결과도 같습니다.
///
/// <b>낮/밤 두 값을 섞던 방식을 팔레트로 바꿨습니다.</b> 새벽과 저녁은 "어두운 낮"이
/// 아니라서, 낮 파랑과 밤 남색 사이를 아무리 섞어도 노을색이 나오지 않습니다.
/// <see cref="SkyPalette"/>가 그 사이에 네 시점을 더 박아 둡니다. 낮과 밤 열쇠는 아래
/// 직렬화 값을 그대로 쓰므로 MR 107 에서 맞춘 톤은 그대로 남습니다.
///
/// <b>게임 규칙은 그대로입니다.</b> <see cref="IsNight"/>는 여전히 페이즈가 정하고
/// (PhaseController 가 <see cref="Toggle"/>로 맞춥니다), PaintingEasel 의 밤 예외도
/// 그대로 동작합니다. 밤 페이즈의 앞 30초가 저녁으로 보일 뿐, 그동안에도 IsNight 는
/// 참입니다.
///
/// 스카이박스는 Awake 시점에 할당된 머티리얼을 런타임 복제해서만 수정하므로 원본 에셋을
/// 건드리지 않습니다.
/// </summary>
public sealed class DayNightController : MonoBehaviour
{
    public static DayNightController Instance { get; private set; }

    public bool IsNight { get; private set; }

    [Header("Transition")]
    [Tooltip("페이즈를 건너뛰어 시각이 갑자기 멀어졌을 때, 하늘이 따라잡는 데 걸리는 "
        + "시간(초)입니다. 정상적으로 흘러갈 때는 시각이 이 속도보다 훨씬 느리게 "
        + "움직이므로 아무 영향이 없습니다 — 콘솔로 페이즈를 스킵했을 때만 쓰입니다.")]
    [SerializeField] private float _transitionDuration = 3f;

    [Header("Skybox Crossfade")]
    [Tooltip("하늘 사진이 바뀔 때 두 큐브맵을 섞어 넘기는 시간(초)입니다. 0이면 한 프레임에 "
        + "컷합니다. 낮/저녁/밤 사진 교체와 날씨 전환의 중간 지점 교체가 모두 이 시간을 "
        + "씁니다. 사진이 Skybox/Cubemap 이 아니면(절차적 하늘 등) 예전처럼 복제해 컷합니다.")]
    [SerializeField] private float _skyboxFadeDuration = 2.5f;

    [Tooltip("두 하늘을 섞는 재질입니다. 이 참조가 있어야 셰이더가 빌드에 포함됩니다 — "
        + "런타임에 Shader.Find 로만 찾으면 어떤 에셋도 셰이더를 가리키지 않아 빌드에서 "
        + "통째로 스트립되고, 에디터에서는 되는데 빌드에서만 크로스페이드가 사라집니다. "
        + "비워 두면 Shader.Find 로 떨어지므로 에디터에서는 그래도 동작합니다.")]
    [SerializeField] private Material _skyboxBlendMaterial;

    [Header("Skybox (Skybox/Procedural)")]
    [SerializeField] private Color _daySkyTint = new Color(0.325f, 0.639f, 0.878f);
    [Tooltip("밤 하늘색입니다. 절차적 하늘이면 이 색이 곧 하늘이지만, 지금은 밤 하늘 "
        + "사진에 곱해지는 값이라 사진이 이미 어둡습니다. 예전 (0.04,0.06,0.14)은 "
        + "절차적 하늘 시절 값이라, 사진에 곱하면 별까지 통째로 검게 죽습니다.")]
    [SerializeField] private Color _nightSkyTint = new Color(0.55f, 0.60f, 0.75f);
    [SerializeField] private Color _dayGroundColor = new Color(0.639f, 0.78f, 0.541f);
    [SerializeField] private Color _nightGroundColor = new Color(0.02f, 0.03f, 0.05f);
    [SerializeField] private float _dayExposure = 1.35f;
    [Tooltip("밤 하늘 노출입니다. _nightSkyTint와 같은 이유로 사진 하늘 기준으로 다시 "
        + "잡았습니다. 예전 0.2는 틴트와 함께 곱해져 하늘을 순수한 검정으로 만들었습니다. "
        + "1.4까지 올리면 이번엔 하늘이 땅보다 밝아 초저녁처럼 보입니다.")]
    [SerializeField] private float _nightExposure = 1.0f;
    [SerializeField] private float _dayAtmosphereThickness = 0.62f;
    [SerializeField] private float _nightAtmosphereThickness = 0.9f;

    [Header("Sun Light")]
    [Tooltip("낮 태양색입니다. 순백 2.0 이던 것을 Synty PolygonNature 데모 쪽으로 옮긴 "
        + "따뜻한 색(255,224,184)·1.7 입니다. 데모 값(255,194,128)을 그대로 쓰면 우리 "
        + "올리브색 바닥과 겹쳐 화면이 겨자색이 됩니다. 순백 강광은 로우폴리 면을 전부 "
        + "같은 밝기로 씻어내서 형태가 납작해 보입니다. 이 값은 팔레트의 정오 열쇠입니다.")]
    [SerializeField] private Color _dayLightColor = new Color(1f, 0.88f, 0.72f);
    [SerializeField] private Color _nightLightColor = new Color(0.35f, 0.42f, 0.65f);
    [SerializeField] private float _dayLightIntensity = 1.7f;

    [Tooltip("한밤중 달빛의 세기입니다. 너무 낮추면 물체 형태가 안 보입니다. "
        + "예전 0.12는 하늘 사진을 쓰기 전 절차적 하늘 기준이라 지금은 과했습니다.")]
    [SerializeField] private float _nightLightIntensity = 0.55f;

    [Header("Celestial — 해와 달의 궤도")]
    [Tooltip("해가 지나가는 궤도의 방위입니다. 기본값 150도는 정오의 해를 예전 고정 "
        + "태양(50, 330)과 같은 수평 방향에 두어, 그때 맞춘 그림자 방향을 정오에 "
        + "그대로 재현합니다.")]
    [SerializeField] private float _sunAzimuthDeg = 150f;

    [Tooltip("궤도를 눕히는 각도입니다. 0이면 해가 천정을 정확히 통과해, 정오에 빛이 "
        + "수직으로 내리꽂히고 그림자가 사라집니다. 기본값 38도는 정오 고도를 52도로 "
        + "만들어 예전 고정 태양(고도 50도)과 맞춥니다.")]
    [SerializeField] private float _sunArcTiltDeg = 38f;

    [Tooltip("해와 달이 조명을 주고받는 지평선 부근의 폭입니다. 0이면 해가 지평선을 "
        + "넘는 순간 그림자가 180도 뒤집혀 눈에 띕니다. 값을 주면 그 사이에 양쪽이 "
        + "함께 약해져 뒤집히는 것이 묻힙니다.")]
    [SerializeField] private float _horizonSoftness = 0.14f;

    [Tooltip("PhaseController 가 없는 테스트 씬에서 시간이 흐르는 속도(시간/초)입니다. "
        + "본 게임에서는 페이즈가 시각을 정하므로 쓰이지 않습니다.")]
    [SerializeField] private float _freeRunHoursPerSecond = 0.4f;

    [Header("Sky Bodies — 눈에 보이는 해·달 원반")]
    [Tooltip("하늘이 절차적 하늘이 아니라 날씨별 사진이라, 방향광을 돌려도 해가 따라 "
        + "움직이지 않습니다. 그래서 원반을 따로 그립니다. 비워 두면 조명만 움직이고 "
        + "원반은 안 그립니다 — 게임은 그대로 돌아갑니다.")]
    [SerializeField] private Material _sunDiscMaterial;
    [SerializeField] private Material _moonDiscMaterial;

    [Tooltip("원반이 화면에서 차지하는 각도(도)입니다. 실제 해는 0.5도지만 그대로 두면 "
        + "점으로 보입니다. 이 각도는 빛무리까지 포함한 크기이고, 또렷한 알맹이는 "
        + "재질의 Disc Size 배(기본 0.72배)입니다 — 11도면 원반은 약 8도입니다.")]
    [SerializeField] private float _sunDiscAngularSizeDeg = 11f;
    [SerializeField] private float _moonDiscAngularSizeDeg = 9f;

    [Tooltip("원반 색에 곱하는 밝기입니다. 1을 넘겨야 알맹이가 흰색을 지나 HDR 로 올라가 "
        + "블룸이 물고, 그제서야 '빛나는 것'으로 보입니다. 1이면 하늘 위에 얹힌 창백한 "
        + "동그라미가 됩니다.")]
    [SerializeField] private float _sunDiscBrightness = 4f;
    [SerializeField] private float _moonDiscBrightness = 1.8f;

    [Tooltip("해가 낮아져 팔레트의 태양 세기가 떨어질 때 해 원반을 얼마나 함께 어둡게 "
        + "할지입니다. 정오의 해는 하얗게 타서 무늬가 안 보이는 게 맞지만, 노을 때는 "
        + "눈으로 볼 수 있을 만큼 어두워져 주황색 표면이 드러나야 합니다. 세기 비율에 "
        + "이 지수를 씌우므로 2면 세기가 절반일 때 원반은 1/4 밝기가 됩니다.")]
    [SerializeField] private float _sunDiscDimPower = 2f;

    [Tooltip("해가 지평선에 닿았을 때 원반 밝기에 곱하는 바닥값입니다. 실제로도 지평선 "
        + "근처의 해는 대기를 길게 통과해 훨씬 어둡고 붉어져 맨눈으로 볼 수 있습니다. "
        + "고도 0에서 이 값, 고도 약 27도(높이 0.45)부터 1입니다. 팔레트 세기만으로는 "
        + "해가 지는 순간까지 하얗게 타서 표면 무늬가 한 번도 안 보입니다. 0.12까지 "
        + "내리면 이번엔 지평선의 뿌연 하늘에 묻혀 해가 사라집니다.")]
    [SerializeField] private float _sunDiscHorizonDim = 0.5f;

    [Tooltip("원반이 지평선을 넘을 때 사라지는 폭입니다. 빛의 교대(_horizonSoftness)보다 "
        + "훨씬 좁게 둡니다 — 빛은 부드럽게 넘겨야 그림자가 안 튀지만, 원반은 지평선 "
        + "아래에 떠 있으면 안 되기 때문입니다.")]
    [SerializeField] private float _discHorizonSoftness = 0.03f;

    [Tooltip("달 원반의 색입니다. 달빛(_nightLightColor)과 달리 원반 자체는 거의 흰색이라 "
        + "따로 둡니다.")]
    [SerializeField] private Color _moonDiscColor = new Color(0.92f, 0.94f, 1f);

    [Header("Fill Light — 하늘이 되비추는 푸른 보조광")]
    [Tooltip("끄면 태양 하나만 씁니다. 켜면 약한 푸른 빛을 하나 더 세워 그림자 쪽 면이 "
        + "새까맣게 죽지 않게 합니다. Synty 데모가 쓰는 방식이고, 따뜻한 태양과 짝을 "
        + "이뤄야 로우폴리 면이 서로 구분됩니다. 해·달과 달리 이 빛은 방향이 고정입니다 "
        + "— 특정 광원이 아니라 하늘 전체가 되비추는 몫이라 하루 종일 위에서 옵니다.")]
    [SerializeField] private bool _useFillLight = true;

    [SerializeField] private Color _dayFillColor = new Color(0.599f, 0.689f, 0.904f);
    [SerializeField] private Color _nightFillColor = new Color(0.25f, 0.32f, 0.55f);
    [SerializeField] private float _dayFillIntensity = 0.55f;
    [SerializeField] private float _nightFillIntensity = 0.15f;

    [Tooltip("보조광의 방향입니다.")]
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

    /// <summary>보조광이 두 천체보다 항상 어두워야 하는 비율입니다. URP 는
    /// RenderSettings.sun 이 비어 있으면 "가장 밝은 방향광"을 메인 라이트로 잡고
    /// 그림자는 메인 라이트만 드리웁니다. 해질녘처럼 해·달이 둘 다 약해지는 구간에서
    /// 보조광이 그 자리를 뺏으면 그림자가 엉뚱한 방향으로 한 번 튑니다.</summary>
    private const float FillHeadroom = 0.8f;

    /// <summary>가장 긴 페이즈 구간(밤 12시간)입니다. 스킵 따라잡기 속도의 기준입니다.</summary>
    private const float LongestSpanHours = 12f;

    private Material _runtimeSkybox;

    /// <summary>두 큐브맵을 섞는 런타임 스카이박스입니다. 사진 하늘(Skybox/Cubemap)끼리의
    /// 교체는 전부 이 재질 하나로 처리하고, A→B 로 몇 초에 걸쳐 넘어갑니다.</summary>
    private Material _blendSkybox;
    private float _skyboxBlend = 1f;
    private const string BlendShaderName = "Game/Environment/SkyboxBlend";

    // 원본 에셋 → 런타임 복제본. 날씨마다 하늘을 갈아끼우므로 복제본을 캐시해
    // 전환할 때마다 새 Material을 만들지 않는다.
    private readonly System.Collections.Generic.Dictionary<Material, Material> _skyboxClones =
        new System.Collections.Generic.Dictionary<Material, Material>();
    private Material _activeSkyboxSource;
    private Light _sunLight;
    private Light _moonLight;
    private Light _fillLight;
    private SkyBodies _skyBodies;
    private SkyPalette _palette;

    private float _hourOfDay = SkyClock.DayStartHour;
    private float _nightBlend;
    private Color _lastAmbientPushed = Color.black;
    private bool _ambientEverPushed;

    // 시각이 만든 이번 프레임의 천체 상태입니다. ApplyCelestial 이 채우고
    // ApplyLighting 이 씁니다 - 방향은 시각만으로 정해지는데 세기는 날씨까지 봐야 해서
    // 두 단계로 나뉩니다.
    private Vector3 _sunDirection = Vector3.up;
    private Vector3 _moonDirection = Vector3.down;
    private float _sunWeight = 1f;
    private float _moonWeight;
    private Color _moonLightColor = Color.white;

    // 페이즈 진행률을 알 수 없을 때(네트워크 진행, 페이즈 없음) 스스로 굴리는 시각입니다.
    private float _freeHour = SkyClock.DayStartHour;
    private GamePhase _lastPhase = GamePhase.Day;
    private bool _hasLastPhase;

    // 페이즈 사이를 몰아서 지나가는 전환 스윕입니다. PhaseTransitionCutscene 이 켭니다.
    private bool _sweeping;
    private float _sweepFromHour;
    private float _sweepForwardHours;
    private float _sweepSeconds;
    private float _sweepElapsed;

    /// <summary>이 페이즈가 되면 스윕을 놓습니다 — 전환이 끝났다는 신호입니다.</summary>
    private GamePhase _sweepReleasePhase;

    /// <summary>스윕이 끝난 뒤 페이즈가 안 바뀌어도 이만큼 지나면 손을 뗍니다(초).</summary>
    private const float SweepHoldLimitSeconds = 6f;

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
            foreach (Light candidate in
                UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (candidate.type == LightType.Directional)
                {
                    _sunLight = candidate;
                    break;
                }
            }
        }

        EnsureMoonLight();
        EnsureFillLight();
        EnsureSkyBodies();

        _palette = BuildPalette();
        // 첫 프레임은 목표 시각에 그대로 앉힙니다. 여기서도 속도 제한을 걸면 게임이
        // 늘 자정(초기값)에서 시작해 제 시각까지 하늘이 한 번 훑고 지나갑니다.
        _hourOfDay = ComputeTargetHour(0f);

        ApplyCelestial();
        ApplyLighting();
        DynamicGI.UpdateEnvironment();
    }

    /// <summary>
    /// 팔레트를 만듭니다. 낮·밤 열쇠는 위 직렬화 값을 그대로 옮겨 담습니다 — 여기서 색을
    /// 다시 정하면 프리팹에 저장된 값과 두 벌이 되어, 인스펙터에서 고쳐도 화면이 안 바뀌는
    /// 상태가 됩니다. 새로 정하는 것은 그 사이 네 시점뿐이고 그건 SkyPalette 가 압니다.
    /// </summary>
    private SkyPalette BuildPalette()
    {
        var day = new SkyPaletteKey
        {
            SkyTint = _daySkyTint,
            GroundColor = _dayGroundColor,
            Exposure = _dayExposure,
            AtmosphereThickness = _dayAtmosphereThickness,
            SunColor = _dayLightColor,
            SunIntensity = _dayLightIntensity,
            FillColor = _dayFillColor,
            FillIntensity = _dayFillIntensity,
            AmbientColor = _dayAmbient,
            FogColor = _dayFogColor,
            FogStart = _dayFogStart,
            FogEnd = _dayFogEnd,
        };

        var night = new SkyPaletteKey
        {
            SkyTint = _nightSkyTint,
            GroundColor = _nightGroundColor,
            Exposure = _nightExposure,
            AtmosphereThickness = _nightAtmosphereThickness,
            SunColor = _nightLightColor,
            SunIntensity = _nightLightIntensity,
            FillColor = _nightFillColor,
            FillIntensity = _nightFillIntensity,
            AmbientColor = _nightAmbient,
            FogColor = _nightFogColor,
            FogStart = _nightFogStart,
            FogEnd = _nightFogEnd,
        };

        return SkyPalette.BuildDefault(day, night);
    }

    /// <summary>
    /// 달빛입니다. 태양을 확정한 뒤에 만드는 이유는 위 <see cref="_sunLight"/> 탐색이
    /// "첫 번째 Directional"을 집기 때문입니다 — 씬에 방향광이 여럿이면 어느 쪽이 태양으로
    /// 잡힐지 순서에 달립니다. 태양을 먼저 정한 뒤 여기서 만들면 그 모호함이 없습니다.
    ///
    /// 그림자를 켜 두는 이유는 이 빛이 밤의 주광이기 때문입니다. URP 는 가장 밝은
    /// 방향광 하나만 그림자를 드리우므로, 낮에는 태양이 밤에는 달이 자연히 그 자리를
    /// 넘겨받습니다. 둘을 켜 두어도 섀도우 패스는 한 번뿐입니다.
    /// </summary>
    private void EnsureMoonLight()
    {
        var holder = new GameObject("MoonLight");
        holder.transform.SetParent(transform, false);

        _moonLight = holder.AddComponent<Light>();
        _moonLight.type = LightType.Directional;
        _moonLight.shadows = LightShadows.Soft;
        _moonLight.intensity = 0f;
    }

    /// <summary>
    /// 보조광을 직접 세웁니다. 씬에 미리 두지 않는 이유는 태양 탐색이 "첫 번째
    /// Directional"을 집기 때문입니다.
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

        // 그림자는 주광 하나로 충분합니다. 보조광까지 드리우면 얻는 것은 반대편에서 온
        // 흐린 겹그림자뿐입니다.
        _fillLight.shadows = LightShadows.None;
    }

    /// <summary>눈에 보이는 해·달 원반입니다. 재질이 없으면 만들지 않습니다 —
    /// 조명만 움직이고 게임은 그대로 돌아갑니다.</summary>
    private void EnsureSkyBodies()
    {
        if (_sunDiscMaterial == null && _moonDiscMaterial == null)
        {
            return;
        }

        _skyBodies = gameObject.AddComponent<SkyBodies>();
        _skyBodies.Configure(_sunDiscMaterial, _moonDiscMaterial,
            _sunDiscAngularSizeDeg, _moonDiscAngularSizeDeg);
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

        if (_blendSkybox != null)
        {
            Destroy(_blendSkybox);
            _blendSkybox = null;
        }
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

        if (TryStartSkyboxBlend(source))
        {
            _activeSkyboxSource = source;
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

    /// <summary>
    /// 사진 하늘(Skybox/Cubemap)이면 블렌드 재질에 걸어 서서히 넘깁니다. 지금 보이는 쪽을
    /// A 로 굳히고 새 하늘을 B 로 두는데, 전환 도중에 또 바뀌면 섞인 결과를 그대로 굳힐 수
    /// 없어 더 많이 보이던 쪽을 A 로 삼습니다 — 짧은 튐이 생길 수 있지만 그건 사진이
    /// 2.5초 안에 두 번 바뀐 경우뿐입니다.
    /// </summary>
    private bool TryStartSkyboxBlend(Material source)
    {
        Texture cube = source.HasProperty("_Tex") ? source.GetTexture("_Tex") : null;
        if (cube == null)
        {
            return false;
        }

        if (_blendSkybox == null)
        {
            if (_skyboxBlendMaterial != null)
            {
                _blendSkybox = new Material(_skyboxBlendMaterial);
            }
            else
            {
                Shader shader = Shader.Find(BlendShaderName);
                if (shader == null)
                {
                    return false;
                }

                _blendSkybox = new Material(shader);
            }

            _blendSkybox.name = "Skybox Blend (runtime)";
        }

        float rotation = source.HasProperty("_Rotation") ? source.GetFloat("_Rotation") : 0f;

        bool showingB = _skyboxBlend >= 0.5f;
        Texture current = _blendSkybox.GetTexture(showingB ? "_TexB" : "_TexA");
        float currentRotation = _blendSkybox.GetFloat(showingB ? "_RotationB" : "_RotationA");

        // 처음 거는 하늘은 섞을 상대가 없으니 곧바로 보여 줍니다.
        bool instant = current == null || _skyboxFadeDuration <= 0f;
        if (current == null)
        {
            current = cube;
            currentRotation = rotation;
        }

        _blendSkybox.SetTexture("_TexA", current);
        _blendSkybox.SetFloat("_RotationA", currentRotation);
        _blendSkybox.SetTexture("_TexB", cube);
        _blendSkybox.SetFloat("_RotationB", rotation);

        _skyboxBlend = instant ? 1f : 0f;
        _blendSkybox.SetFloat("_Blend", _skyboxBlend);

        _runtimeSkybox = _blendSkybox;
        RenderSettings.skybox = _blendSkybox;
        return true;
    }

    /// <summary>블렌드를 B 쪽으로 밀어 갑니다. 다 넘어가면 아무것도 안 합니다.</summary>
    private void AdvanceSkyboxBlend(float deltaTime)
    {
        if (_blendSkybox == null || _skyboxBlend >= 1f)
        {
            return;
        }

        _skyboxBlend = Mathf.MoveTowards(_skyboxBlend, 1f,
            deltaTime / Mathf.Max(0.01f, _skyboxFadeDuration));
        _blendSkybox.SetFloat("_Blend", _skyboxBlend);
    }

    /// <summary>페이즈가 낮/밤을 오갈 때 <see cref="PhaseController"/>가 호출합니다.
    /// 게임 규칙용 깃발만 뒤집습니다 — 하늘은 시계가 따로 따라오므로 여기서 손대지
    /// 않습니다. 시계도 같은 페이즈를 보고 있어 둘이 어긋나지 않습니다.</summary>
    public void Toggle()
    {
        IsNight = !IsNight;
    }

    /// <summary>0 = 해가 완전히 떠 있음, 1 = 완전히 져 있음. 시계가 아니라 해의 높이가
    /// 정합니다 — 날씨가 밤 하늘 사진으로 갈아끼우는 시점을 실제 일몰과 맞추기
    /// 위해서입니다.</summary>
    public float NightBlend => _nightBlend;

    /// <summary>지금 게임 속 시각(0~24)입니다.</summary>
    public float HourOfDay => _hourOfDay;

    /// <summary>지금 써야 할 하늘 <b>사진</b>의 시간대입니다.
    /// <see cref="WeatherController"/>가 읽습니다. <see cref="NightBlend"/>(해의 높이)와
    /// 따로 두는 이유는 시점이 다르기 때문입니다 — 빛은 해가 지평선을 넘는 순간
    /// 넘어가야 하지만, 하늘 사진은 노을이 걷힌 뒤에 바뀌어야 합니다.</summary>
    public SkyClock.eSkyPhase SkyPhase => SkyClock.SkyPhaseOf(_hourOfDay);

    /// <summary>
    /// 낮/밤은 그대로인데 날씨만 바뀌었을 때 <see cref="WeatherController"/>가 호출합니다.
    /// </summary>
    public void RefreshLighting()
    {
        ApplyLighting();
        DynamicGI.UpdateEnvironment();
    }

    private void Update()
    {
        AdvanceClock(Time.deltaTime);
        ApplyCelestial();
        ApplyLighting();
        AdvanceSkyboxBlend(Time.deltaTime);
    }

    /// <summary>
    /// 페이즈 사이의 시간대를 <paramref name="seconds"/>초에 몰아서 지나갑니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>전환 컷씬이 부릅니다.</b> 페이즈 전환은 서버가 전원의 준비를 기다리는 구간이라,
    /// 그동안 <see cref="PhaseController.CurrentPhase"/>는 아직 <b>이전 페이즈</b>입니다.
    /// 그대로 두면 하늘은 "낮의 끝(16시)"에 붙박여 있다가 다음 페이즈가 시작하는 순간
    /// 21시로 튑니다 — 노을이 통째로 사라집니다. 그래서 그 구간만 컷씬이 직접 몹니다.
    /// </para>
    /// <para>
    /// <b>목표에 닿아도 페이즈가 <paramref name="releaseOnPhase"/>가 될 때까지 붙잡고
    /// 있습니다.</b> 스윕이 끝나자마자 손을 떼면, 아직 이전 페이즈인 계산이 시각을 낮의
    /// 끝(16시)으로 되돌려 하늘이 한 번 되감깁니다 — 온라인에서는 컷신이 끝나고 서버의
    /// 2904 가 도착하기까지 그 틈이 실제로 생깁니다. 오프라인은 부르는 시점에 이미
    /// 페이즈가 바뀌어 있으므로 그 자리에서 놓습니다.
    /// </para>
    /// <para>
    /// <see cref="SweepHoldLimitSeconds"/>가 지나면 페이즈와 무관하게 놓습니다 — 서버
    /// 전환이 유실돼도 하늘이 영원히 멈춰 있지는 않게 하려는 것입니다.
    /// </para>
    /// </remarks>
    public void SweepTo(float targetHour, float seconds, GamePhase releaseOnPhase)
    {
        _sweeping = true;
        _sweepFromHour = _hourOfDay;
        _sweepForwardHours = SkyClock.ForwardHours(_hourOfDay, targetHour);
        _sweepSeconds = Mathf.Max(0.05f, seconds);
        _sweepElapsed = 0f;
        _sweepReleasePhase = releaseOnPhase;
    }

    /// <summary>스윕을 즉시 놓습니다. 컷씬이 중간에 끊길 때 씁니다.</summary>
    public void ReleaseSweep() => _sweeping = false;

    /// <summary>지금 해가 있는 방향입니다. 전환 컷신이 노을 쪽을 바라보는 데 씁니다.</summary>
    public Vector3 SunDirection => _sunDirection;

    /// <summary>지금 전환 스윕이 하늘을 몰고 있습니까.</summary>
    public bool IsSweeping => _sweeping;

    /// <summary>
    /// 시각을 이번 프레임 위치로 옮깁니다.
    ///
    /// 목표 시각으로 곧장 뛰지 않고 속도를 제한하는 이유는 페이즈 스킵 때문입니다.
    /// 콘솔로 낮을 중간에 끝내면 목표가 10시에서 17시로 한 번에 건너뛰는데, 그대로
    /// 따라가면 하늘이 한 프레임에 바뀝니다. 속도를 걸어 두면 대신 오후가 빠르게
    /// 흘러가는 것처럼 보입니다. 정상 진행 속도는 이 상한보다 한참 아래라 영향이 없습니다.
    /// </summary>
    private void AdvanceClock(float deltaTime)
    {
        // 스윕 중에는 속도 제한을 걸지 않습니다. 제한은 "페이즈를 건너뛰어 목표가 멀어진"
        // 사고를 완만하게 만드는 장치인데, 스윕은 그 먼 거리를 일부러 가는 중입니다.
        if (_sweeping)
        {
            _hourOfDay = AdvanceSweep(deltaTime);
            return;
        }

        float target = ComputeTargetHour(deltaTime);
        float maxStep = LongestSpanHours / Mathf.Max(0.01f, _transitionDuration) * deltaTime;
        _hourOfDay = SkyClock.MoveTowards(_hourOfDay, target, maxStep);
    }

    /// <summary>전환 스윕의 이번 프레임 시각입니다.</summary>
    private float AdvanceSweep(float deltaTime)
    {
        _sweepElapsed += deltaTime;

        float progress = Mathf.Clamp01(_sweepElapsed / _sweepSeconds);

        // 양 끝을 부드럽게 합니다. 직선으로 몰면 컷씬이 시작하고 끝나는 순간 하늘이
        // 덜컥 움직이는 것이 보입니다.
        float eased = Mathf.SmoothStep(0f, 1f, progress);
        float hour = SkyClock.Normalize(_sweepFromHour + _sweepForwardHours * eased);

        if (progress < 1f) return hour;

        PhaseController phase = PhaseController.Current;
        bool transitionDone = phase == null || phase.CurrentPhase == _sweepReleasePhase;
        bool heldTooLong = _sweepElapsed >= _sweepSeconds + SweepHoldLimitSeconds;

        if (transitionDone || heldTooLong)
        {
            _sweeping = false;

            // 다음 페이즈 계산이 이 자리에서 이어지도록 맞춰 둡니다 — 서버 진행이라
            // 진행률을 모를 때 _freeHour 가 구간의 시작이 됩니다.
            _freeHour = hour;
            _hasLastPhase = false;
        }

        return hour;
    }

    /// <summary>지금 페이즈와 그 진행률이 가리키는 시각입니다.</summary>
    private float ComputeTargetHour(float deltaTime)
    {
        // Instance 가 아니라 Current 를 씁니다 — Instance 는 없으면 새로 만들고, 그
        // Awake 가 MatchResult.Clear 를 불러 방금 만든 성적표를 지웁니다. 하늘은 "있으면
        // 참고하고 없으면 그냥 도는" 쪽이므로 만들면 안 됩니다.
        PhaseController phase = PhaseController.Current;
        if (phase == null)
        {
            _freeHour = SkyClock.Normalize(_freeHour + deltaTime * _freeRunHoursPerSecond);
            return _freeHour;
        }

        SkyClock.SpanFor(phase.CurrentPhase, out float start, out float end);

        if (!_hasLastPhase || _lastPhase != phase.CurrentPhase)
        {
            _lastPhase = phase.CurrentPhase;
            _hasLastPhase = true;
            _freeHour = start;
        }

        float duration = phase.CurrentPhaseDuration;
        if (!phase.NetworkControlled && duration > 0.01f)
        {
            float progress = 1f - Mathf.Clamp01(phase.TimeRemaining / duration);
            return Mathf.Lerp(start, end, progress);
        }

        // 서버가 페이즈만 알려 주고 남은 시간은 안 알려 주는 경우입니다. 구간을 스스로
        // 걸어가되 끝을 넘지 않습니다 — 넘으면 다음 페이즈의 색이 미리 나옵니다.
        float hoursPerSecond = duration > 0.01f
            ? (end - start) / duration
            : _freeRunHoursPerSecond;
        _freeHour = Mathf.Min(end, _freeHour + deltaTime * hoursPerSecond);
        return _freeHour;
    }

    /// <summary>해와 달을 지금 시각의 자리에 놓습니다. 세기와 색은 팔레트와 날씨가
    /// 정하므로 <see cref="ApplyLighting"/>에서 넣습니다.</summary>
    private void ApplyCelestial()
    {
        _sunDirection = SkyClock.SunDirection(_hourOfDay, _sunAzimuthDeg, _sunArcTiltDeg);
        _moonDirection = -_sunDirection;

        // 두 값을 더하면 항상 1입니다 — 달이 해의 정반대라 한쪽이 지는 만큼 다른 쪽이 뜹니다.
        _sunWeight = SkyClock.LitWeight(_sunDirection.y, _horizonSoftness);
        _moonWeight = SkyClock.LitWeight(_moonDirection.y, _horizonSoftness);

        _nightBlend = 1f - _sunWeight;

        if (_sunLight != null)
        {
            _sunLight.transform.rotation = SkyClock.LightRotationFor(_sunDirection);
        }

        if (_moonLight != null)
        {
            _moonLight.transform.rotation = SkyClock.LightRotationFor(_moonDirection);
        }
    }

    /// <summary>
    /// 시각이 만든 기준 상태입니다. 날씨는 이 위에 보정을 곱합니다 — 두 축을 하나로
    /// 합치면 (시각) x (맑음·흐림·비·안개) 조합이 상태로 폭발하기 때문입니다.
    /// </summary>
    private EnvironmentLighting BuildBaseLighting(SkyPaletteKey key) => new EnvironmentLighting
    {
        SkyTint = key.SkyTint,
        GroundColor = key.GroundColor,
        Exposure = key.Exposure,
        AtmosphereThickness = key.AtmosphereThickness,
        SunColor = key.SunColor,
        SunIntensity = key.SunIntensity,
        AmbientColor = key.AmbientColor,
        FillColor = key.FillColor,
        FillIntensity = key.FillIntensity,
        FogEnabled = _useBaseFog,
        FogMode = FogMode.Linear,
        FogColor = key.FogColor,
        FogStart = key.FogStart,
        FogEnd = key.FogEnd,
        FogDensity = 0f
    };

    private void ApplyLighting()
    {
        SkyPaletteKey key = _palette != null
            ? _palette.Evaluate(_hourOfDay)
            : default(SkyPaletteKey);

        EnvironmentLighting lighting = BuildBaseLighting(key);

        // 날씨는 선택 사항이다. 씬에 WeatherController가 없어도 하루는 그대로 흘러간다.
        if (WeatherController.Instance != null)
        {
            WeatherController.Instance.ModifyLighting(ref lighting);
        }

        // 달빛은 노을색을 띠면 안 됩니다. 해가 넘어간 뒤 땅에 남는 따뜻한 기운은
        // 방향광이 아니라 환경광과 안개가 만들어야 합니다 — 달이 주황색으로 비추면
        // 한밤중인데 땅만 저녁인 화면이 나옵니다. 팔레트 색과 최종 색의 비가 곧 날씨가
        // 색에 준 영향이므로, 그 비를 밤 색에 옮겨 날씨 보정을 잃지 않습니다.
        _moonLightColor = RetintLike(_nightLightColor, key.SunColor, lighting.SunColor);

        SwitchSkyboxIfNeeded(lighting.SkyboxMaterial);
        ApplySkybox(lighting);
        ApplyLights(lighting);
        ApplySkyBodies(key, lighting);

        if (_overrideAmbient)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = lighting.AmbientColor;
        }

        ApplyFog(lighting);
        RefreshAmbientProbeIfChanged(lighting.AmbientColor);
    }

    private void ApplySkybox(EnvironmentLighting lighting)
    {
        if (_runtimeSkybox == null)
        {
            return;
        }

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

    /// <summary>
    /// 팔레트가 정한 "지평선 위 천체 하나"의 세기를 해와 달이 나눠 갖습니다. 해가 지는
    /// 만큼 달이 뜨므로 둘의 합은 늘 그 값 그대로입니다 — 저녁에 화면이 통째로 어두워지는
    /// 것은 두 빛이 갈라져서가 아니라 팔레트의 저녁 값 자체가 어둡기 때문입니다.
    /// </summary>
    private void ApplyLights(EnvironmentLighting lighting)
    {
        float sunIntensity = lighting.SunIntensity * _sunWeight;
        float moonIntensity = lighting.SunIntensity * _moonWeight;

        if (_sunLight != null)
        {
            _sunLight.color = lighting.SunColor;
            _sunLight.intensity = sunIntensity;
        }

        if (_moonLight != null)
        {
            _moonLight.color = _moonLightColor;
            _moonLight.intensity = moonIntensity;
        }

        if (_fillLight != null)
        {
            _fillLight.color = lighting.FillColor;

            // 보조광이 두 천체보다 밝아지면 URP 가 이쪽을 메인 라이트로 잡아 그림자가
            // 엉뚱한 방향으로 튑니다. 해질녘처럼 양쪽이 함께 약해지는 구간을 위해
            // 항상 아래로 눌러 둡니다.
            float ceiling = Mathf.Max(sunIntensity, moonIntensity) * FillHeadroom;
            _fillLight.intensity = Mathf.Min(lighting.FillIntensity, ceiling);
        }
    }

    /// <summary>눈에 보이는 원반입니다. 날씨가 해를 얼마나 가렸는지는 팔레트 값과 최종
    /// 값의 비로 알아냅니다 — 흐린 날에는 원반도 같이 흐려져야 합니다.</summary>
    private void ApplySkyBodies(SkyPaletteKey key, EnvironmentLighting lighting)
    {
        if (_skyBodies == null)
        {
            return;
        }

        float weatherVisibility = key.SunIntensity > 0.01f
            ? Mathf.Clamp01(lighting.SunIntensity / key.SunIntensity)
            : 1f;

        // 원반은 빛보다 좁게 사라집니다. 넓게 두면 산 능선 아래에 해가 떠 있는 그림이
        // 나옵니다 - 빛은 그래도 되지만 눈에 보이는 것은 안 됩니다.
        float sunVisible = SkyClock.LitWeight(_sunDirection.y, _discHorizonSoftness);
        float moonVisible = SkyClock.LitWeight(_moonDirection.y, _discHorizonSoftness);

        // 해 원반은 팔레트의 태양 세기를 따라 어두워집니다. 정오(세기 1)에는 그대로,
        // 노을(세기 0.5 안팎)에는 지수만큼 급하게 — 그래야 낮에는 하얗게 타고 저녁에는
        // 주황 표면이 보입니다. 날씨가 세기를 깎은 것은 weatherVisibility 가 따로 맡습니다.
        float dayRatio = _dayLightIntensity > 0.01f
            ? Mathf.Clamp01(key.SunIntensity / _dayLightIntensity)
            : 1f;
        float sunDim = Mathf.Pow(dayRatio, _sunDiscDimPower);

        // 지평선 근처 감광입니다. 높이 0.45(약 27도)까지 바닥값에서 1로 올라옵니다.
        float horizonT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.45f, _sunDirection.y));
        sunDim *= Mathf.Lerp(_sunDiscHorizonDim, 1f, horizonT);

        _skyBodies.SetBodies(
            _sunDirection, lighting.SunColor * (_sunDiscBrightness * sunDim),
            sunVisible * weatherVisibility,
            _moonDirection, _moonDiscColor * _moonDiscBrightness,
            moonVisible * weatherVisibility);
    }

    /// <summary><paramref name="before"/>가 <paramref name="after"/>로 바뀔 때 받은 보정을
    /// <paramref name="color"/>에 그대로 옮깁니다. 성분이 0에 가까우면 나눗셈이 폭주하므로
    /// 그 성분은 건드리지 않습니다.</summary>
    private static Color RetintLike(Color color, Color before, Color after)
    {
        return new Color(
            color.r * (before.r > 0.001f ? after.r / before.r : 1f),
            color.g * (before.g > 0.001f ? after.g / before.g : 1f),
            color.b * (before.b > 0.001f ? after.b / before.b : 1f),
            1f);
    }

    private void ApplyFog(EnvironmentLighting lighting)
    {
        RenderSettings.fog = lighting.FogEnabled;
        if (!lighting.FogEnabled)
        {
            return;
        }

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

    /// <summary>
    /// 환경광 프로브를 갱신합니다. 매 프레임 부르지 않는 이유는 이 호출이 싸지 않기
    /// 때문입니다 — 예전에는 낮/밤 전환 중에만 돌면 됐지만 이제 시계가 늘 흐르므로,
    /// 색이 눈에 띄게 움직였을 때만 부릅니다.
    /// </summary>
    private void RefreshAmbientProbeIfChanged(Color ambient)
    {
        const float Epsilon = 0.004f;

        if (_ambientEverPushed
            && Mathf.Abs(ambient.r - _lastAmbientPushed.r) < Epsilon
            && Mathf.Abs(ambient.g - _lastAmbientPushed.g) < Epsilon
            && Mathf.Abs(ambient.b - _lastAmbientPushed.b) < Epsilon)
        {
            return;
        }

        _lastAmbientPushed = ambient;
        _ambientEverPushed = true;
        DynamicGI.UpdateEnvironment();
    }
}

/// <summary>
/// 한 프레임의 최종 환경 조명 값입니다. 시각이 기준값을 만들고 날씨가 그 위에 보정을
/// 얹은 뒤, <see cref="DayNightController"/>가 한 곳에서 실제로 적용합니다.
/// 두 축이 각자 스카이박스에 절대값을 쓰면 서로 덮어써서 나중에 쓴 쪽만 남습니다.
/// </summary>
public struct EnvironmentLighting
{
    public Color SkyTint;
    public Color GroundColor;
    public float Exposure;
    public float AtmosphereThickness;

    /// <summary>지평선 위에 있는 천체의 색과 세기입니다. 해와 달이 이 값을 나눠 갖습니다
    /// — 하나가 지는 만큼 다른 하나가 뜨므로 합은 늘 이 값입니다.</summary>
    public Color SunColor;
    public float SunIntensity;

    /// <summary>하늘이 되비추는 보조광입니다. 그림자 쪽 면이 검게 죽는 것을 막습니다.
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
