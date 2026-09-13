using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>이 영역의 카메라를 렌더할 때만 낮 조명을 적용하고 원래 환경을 복원한다.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class LocalDaylightZone : MonoBehaviour
{
    [SerializeField] private Material _skybox;
    // Includes the surrounding peaks and third-person camera boom.
    private static readonly Bounds LocalBounds = new Bounds(new Vector3(0, 20, 0), new Vector3(90, 110, 90));
    private readonly List<LightState> _lights = new List<LightState>();
    private Camera _camera;
    private Material _previousSkybox;
    private AmbientMode _ambientMode;
    private Color _ambient;
    private bool _fog;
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
            main.intensity = 1.5f;
            main.color = new Color(1f, 0.95f, 0.86f);
            main.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            // The main village is above this underground room and must not shadow it.
            main.shadows = LightShadows.None;
            RenderSettings.sun = main;
        }
        RenderSettings.skybox = _skybox;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.65f, 0.70f, 0.78f);
        RenderSettings.fog = false;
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
        _camera = null;
        _lights.Clear();
    }
}
