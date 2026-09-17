using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 이 영역의 카메라를 렌더할 때만 낮 조명을 적용하고 원래 환경을 복원한다.
///
/// <b>대기방의 시각은 여기서 정해집니다.</b> 대기방에는 <c>PhaseController</c>도
/// <c>DayNightController</c>도 없어서 시간이 흐르지 않습니다 - 인게임의 하루는
/// <c>DrawingSliceBootstrap</c>이 세우는 <c>DayNightController</c>가 굴리는데,
/// <c>WaitingRoomEntryPoint</c>는 그 부트스트랩을 부르지 않기 때문입니다. 그래서
/// 대기방은 <see cref="_hourOfDay"/> 한 시점에 머뭅니다.
///
/// 그래도 해의 <b>방향</b>만은 인게임과 같은 <see cref="SkyClock"/> 계산에서 뽑습니다.
/// 각도를 직접 박아 두면 인게임 궤도를 손볼 때 대기방만 옛 각도로 남아, 같은 시각인데
/// 두 화면의 해가 서로 다른 곳에 뜹니다.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class LocalDaylightZone : MonoBehaviour
{
    [SerializeField] private Material _skybox;

    [Header("고정 시각")]
    [Tooltip("대기방이 머무는 시각(0~24)입니다. 대기방에는 페이즈가 없어 시간이 흐르지 "
        + "않으므로 이 한 값이 곧 대기방의 하루 전체입니다. "
        + "기본값 12시(정오)는 예전에 이 스크립트에 박혀 있던 고정 태양(고도 50도 · 방위 "
        + "330도)을 그대로 재현합니다 - DayNightController 의 기본 방위 150도 · 기울기 "
        + "38도가 정오에 고도 52도를 만들도록 맞춰져 있기 때문입니다. "
        + "하늘은 _skybox 에 물린 낮 사진 한 장으로 고정입니다. 해가 지평선 아래로 내려가는 "
        + "시각을 넣으면 땅만 캄캄해지고 하늘은 한낮으로 남습니다.")]
    [Range(0f, 24f)]
    [SerializeField] private float _hourOfDay = 12f;

    [Tooltip("해가 지나가는 궤도의 방위와 기울기입니다. DayNightController 의 같은 이름 "
        + "기본값과 맞춰 두었습니다 - 두 값이 갈라지면 같은 시각에도 대기방과 인게임의 "
        + "해가 서로 다른 곳에 뜹니다.")]
    [SerializeField] private float _sunAzimuthDeg = 150f;
    [SerializeField] private float _sunArcTiltDeg = 38f;

    [Header("고정 조명 톤")]
    [Tooltip("이 영역 안에서 쓸 태양과 환경광입니다. 기본값은 예전에 박혀 있던 값 그대로라 "
        + "화면이 달라지지 않습니다. "
        + "DayNightController 의 팔레트를 여기로 복사해 오지 않았습니다. 낮 열쇠가 두 벌로 "
        + "갈라지면 인게임 톤을 고쳐도 대기방이 따라오지 않기 때문입니다.")]
    [SerializeField] private Color _sunColor = new Color(1f, 0.95f, 0.86f);
    [SerializeField] private float _sunIntensity = 1.5f;
    [SerializeField] private Color _ambientColor = new Color(0.65f, 0.70f, 0.78f);
    [Header("Local haze")]
    [SerializeField] private bool _fogEnabled;
    [SerializeField] private Color _fogColor = new Color(.12f, .08f, .12f);
    [SerializeField, Range(0f, .1f)] private float _fogDensity = .012f;

    // Includes the surrounding peaks and third-person camera boom.
    private static readonly Bounds LocalBounds = new Bounds(new Vector3(0, 20, 0), new Vector3(90, 110, 90));
    private readonly List<LightState> _lights = new List<LightState>();
    private Camera _camera;
    private Material _previousSkybox;
    private AmbientMode _ambientMode;
    private Color _ambient;
    private bool _fog;
    private Color _previousFogColor;
    private FogMode _previousFogMode;
    private float _previousFogDensity;
    private Light _sun;

    private struct LightState
    {
        public Light Light;
        public float Intensity;
        public Color Color;
        public Quaternion Rotation;
        public LightShadows Shadows;
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeginCamera;
        RenderPipelineManager.endCameraRendering += EndCamera;
        WarnIfSunIsBelowHorizon();
    }

    /// <summary>하늘이 낮 사진 한 장으로 고정이라, 해가 진 시각을 넣으면 땅만 어두워지고
    /// 하늘은 한낮으로 남습니다. 화면으로는 "조명이 고장 난" 것처럼만 보여 원인을 찾기
    /// 어려우므로 여기서 먼저 알려 줍니다.</summary>
    private void WarnIfSunIsBelowHorizon()
    {
        float height = SkyClock.HeightOf(
            SkyClock.SunDirection(_hourOfDay, _sunAzimuthDeg, _sunArcTiltDeg));
        if (height > 0f) return;

        float elevation = Mathf.Asin(Mathf.Clamp(height, -1f, 1f)) * Mathf.Rad2Deg;
        LogPrinter.LogWarning(
            $"[LocalDaylightZone] 고정 시각 {_hourOfDay:0.0}시에는 해가 지평선 아래입니다"
            + $"(고도 {elevation:0}도). 하늘은 낮 사진으로 고정이라 땅만 어두워집니다.", this);
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCamera;
        RenderPipelineManager.endCameraRendering -= EndCamera;
        Restore();
    }

    private void BeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (_camera != null || !LocalBounds.Contains(transform.InverseTransformPoint(camera.transform.position))) return;
        _camera = camera;
        _previousSkybox = RenderSettings.skybox;
        _ambientMode = RenderSettings.ambientMode;
        _ambient = RenderSettings.ambientLight;
        _fog = RenderSettings.fog;
        _previousFogColor = RenderSettings.fogColor;
        _previousFogMode = RenderSettings.fogMode;
        _previousFogDensity = RenderSettings.fogDensity;
        _sun = RenderSettings.sun;
        Light main = _sun;
        _lights.Clear();
        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (light.type != LightType.Directional || !light.enabled) continue;
            _lights.Add(new LightState { Light = light, Intensity = light.intensity,
                Color = light.color, Rotation = light.transform.rotation, Shadows = light.shadows });
            if (main == null) main = light;
            light.intensity = 0f;
        }
        if (main != null)
        {
            main.intensity = _sunIntensity;
            main.color = _sunColor;
            main.transform.rotation = SkyClock.LightRotationFor(
                SkyClock.SunDirection(_hourOfDay, _sunAzimuthDeg, _sunArcTiltDeg));
            // The main village is above this underground room and must not shadow it.
            main.shadows = LightShadows.None;
            RenderSettings.sun = main;
        }
        RenderSettings.skybox = _skybox;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = _ambientColor;
        RenderSettings.fog = _fogEnabled;
        if (_fogEnabled)
        {
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = _fogDensity;
        }
    }

    private void EndCamera(ScriptableRenderContext context, Camera camera)
    {
        if (_camera == camera) Restore();
    }

    private void Restore()
    {
        if (_camera == null) return;
        foreach (LightState state in _lights)
        {
            if (state.Light == null) continue;
            state.Light.intensity = state.Intensity;
            state.Light.color = state.Color;
            state.Light.transform.rotation = state.Rotation;
            state.Light.shadows = state.Shadows;
        }
        RenderSettings.sun = _sun;
        RenderSettings.skybox = _previousSkybox;
        RenderSettings.ambientMode = _ambientMode;
        RenderSettings.ambientLight = _ambient;
        RenderSettings.fog = _fog;
        RenderSettings.fogColor = _previousFogColor;
        RenderSettings.fogMode = _previousFogMode;
        RenderSettings.fogDensity = _previousFogDensity;
        _camera = null;
        _lights.Clear();
    }
}
