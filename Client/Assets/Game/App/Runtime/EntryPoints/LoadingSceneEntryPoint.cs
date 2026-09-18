using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class LoadingSceneEntryPoint : MonoBehaviour
{
    private const string FillLightName = "Loading Day Fill Light";
    private const string EditorPreviewSessionKey = "SSketch.LoadingScenePreview";
    private const float EditorPreviewDuration = 5f;

    [SerializeField] private UI_Loading _loadingView;

    private UIManager _uiManager;
    private SceneFlowManager _sceneFlow;
    private bool _isRegistered;

    private void Start()
    {
        if (_loadingView == null)
        {
            throw new InvalidOperationException(
                "LoadingSceneEntryPoint에 로딩 화면이 연결되지 않았습니다.");
        }

        RemoveSceneBackground();
        ApplyDayLighting();

        AppServices services = GameInstance.Instance.Services;
        _uiManager = services.UI;
        _sceneFlow = services.SceneFlow;

        _uiManager.RegisterAll(new List<UIBase> { _loadingView });
        _isRegistered = true;
        _uiManager.Open<UI_Loading>();

#if UNITY_EDITOR
        if (UnityEditor.SessionState.GetBool(EditorPreviewSessionKey, false))
        {
            UnityEditor.SessionState.EraseBool(EditorPreviewSessionKey);
            StartCoroutine(PreviewLoadingProgress());
            return;
        }
#endif

        StartCoroutine(LoadTargetScene());
    }

#if UNITY_EDITOR
    private IEnumerator PreviewLoadingProgress()
    {
        float elapsed = 0f;
        while (elapsed < EditorPreviewDuration)
        {
            _loadingView.SetProgress(elapsed / EditorPreviewDuration);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        _loadingView.SetProgress(1f);
        LogPrinter.Log(
            LogTag.SceneBuilder,
            "로딩 화면 미리보기가 100%에 도달했습니다. Play Mode를 종료하면 미리보기가 끝납니다.");
    }
#endif

    private void RemoveSceneBackground()
    {
        foreach (Camera sceneCamera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (sceneCamera.gameObject.scene != gameObject.scene)
            {
                continue;
            }

            sceneCamera.clearFlags = CameraClearFlags.SolidColor;
            sceneCamera.backgroundColor = Color.clear;
        }
    }

    private void ApplyDayLighting()
    {
        Light sun = null;
        Light fill = null;
        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (light.gameObject.scene != gameObject.scene
                || light.type != LightType.Directional)
            {
                continue;
            }

            if (light.name == FillLightName)
            {
                fill = light;
            }
            else if (sun == null)
            {
                sun = light;
            }
        }

        if (sun == null)
        {
            sun = CreateDirectionalLight("Loading Day Sun");
        }

        sun.color = new Color(1f, 0.88f, 0.72f);
        sun.intensity = 1.7f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = SkyClock.LightRotationFor(
            SkyClock.SunDirection(SkyClock.DayStartHour, 150f, 38f));
        RenderSettings.sun = sun;

        if (fill == null)
        {
            fill = CreateDirectionalLight(FillLightName);
        }

        fill.color = new Color(0.599f, 0.689f, 0.904f);
        fill.intensity = 0.55f;
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(49f, 149f, 0f);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.46f, 0.52f, 0.62f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.925f, 0.876f, 0.782f);
        RenderSettings.fogStartDistance = 40f;
        RenderSettings.fogEndDistance = 400f;
    }

    private Light CreateDirectionalLight(string objectName)
    {
        GameObject lightObject = new GameObject(objectName, typeof(Light));
        lightObject.transform.SetParent(transform, false);
        Light light = lightObject.GetComponent<Light>();
        light.type = LightType.Directional;
        return light;
    }

    private IEnumerator LoadTargetScene()
    {
        yield return _sceneFlow.LoadPendingSceneAsync(
            _loadingView.SetProgress);
    }

    private void OnDestroy()
    {
        if (_loadingView == null)
        {
            return;
        }

        if (_isRegistered && _uiManager != null)
        {
            _uiManager.Unregister(_loadingView);
            _isRegistered = false;
        }

        Destroy(_loadingView.gameObject);
    }
}
