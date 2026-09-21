#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 저장된 씬을 변경하지 않고 작품 세 점의 평가 결과 UI를 실제 Play Mode에서 시험합니다.
/// </summary>
[InitializeOnLoad]
public static class EvaluationResultInteractivePreview
{
    private const string PendingKey = "SSketch.EvaluationResultPreview.Pending";
    private const string RestoreKey = "SSketch.EvaluationResultPreview.Restore";
    private const string SceneSetupKey = "SSketch.EvaluationResultPreview.SceneSetup";

    [Serializable]
    private sealed class SceneSetupSnapshot
    {
        public SceneSetupEntry[] scenes;
    }

    [Serializable]
    private sealed class SceneSetupEntry
    {
        public string path;
        public bool isLoaded;
        public bool isActive;
    }

    static EvaluationResultInteractivePreview()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem("Tools/SSketch/Evaluation/Play Result Preview (3 Paintings)")]
    public static void Play()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException(
                "Play Mode를 종료한 뒤 평가 결과 UI 체험을 시작해 주세요.");
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        SceneSetup[] currentSetup = EditorSceneManager.GetSceneManagerSetup();
        for (int i = 0; i < currentSetup.Length; i++)
        {
            if (!string.IsNullOrEmpty(currentSetup[i].path)) continue;

            EditorUtility.DisplayDialog(
                "평가 결과 UI 체험",
                "저장되지 않은 씬은 자동 복원할 수 없습니다. 씬을 저장한 뒤 다시 실행해 주세요.",
                "확인");
            return;
        }

        var snapshot = new SceneSetupSnapshot
        {
            scenes = new SceneSetupEntry[currentSetup.Length]
        };
        for (int i = 0; i < currentSetup.Length; i++)
        {
            snapshot.scenes[i] = new SceneSetupEntry
            {
                path = currentSetup[i].path,
                isLoaded = currentSetup[i].isLoaded,
                isActive = currentSetup[i].isActive
            };
        }

        SessionState.SetString(SceneSetupKey, JsonUtility.ToJson(snapshot));
        SessionState.SetBool(RestoreKey, true);
        SessionState.SetBool(PendingKey, true);

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreatePreviewInPlayMode()
    {
        if (!SessionState.GetBool(PendingKey, false)) return;
        SessionState.SetBool(PendingKey, false);

        try
        {
            var owner = new GameObject("@EvaluationResultPreview");
            CreateEventSystem(owner.transform);
            CreateCamera(owner.transform);
            CreateLighting(owner.transform);
            CreateGround(owner.transform);

            List<ReviewStand> stands = CreateThreeResults(owner.transform);
            EvaluationCutscene cutscene = EvaluationCutscene.Play(stands, stands.Count);
            if (cutscene == null)
                throw new InvalidOperationException("평가 결과 컷신을 시작하지 못했습니다.");

            EvaluationResultPreviewHarness harness =
                owner.AddComponent<EvaluationResultPreviewHarness>();
            harness.Initialize(stands, cutscene);

            Debug.Log(
                "평가 결과 UI 체험을 시작했습니다. A/D·방향키·이전/다음 버튼으로 작품을 " +
                "이동하고, F8로 서버의 다음 phase 신호를 모의할 수 있습니다.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.isPlaying = false;
        }
    }

    private static List<ReviewStand> CreateThreeResults(Transform parent)
    {
        float[] scores = { 4.3f, 3.15f, 4.9f };
        string[][] comments =
        {
            new[] { "색감이 따뜻해서 좋아요.", "주제가 잘 드러나요.", "배경이 인상적이에요." },
            Array.Empty<string>(),
            new[]
            {
                "구도가 아주 안정적이에요.", "계속 보고 싶은 그림이에요.",
                "빛 표현이 멋져요.", "아이디어가 독특해요.", "오늘의 최고 작품!"
            }
        };
        Color[] colors =
        {
            new Color(0.92f, 0.43f, 0.34f),
            new Color(0.27f, 0.62f, 0.86f),
            new Color(0.43f, 0.78f, 0.48f)
        };

        var stands = new List<ReviewStand>(3);
        for (int i = 0; i < 3; i++)
        {
            Vector3 position = new Vector3((i - 1) * 3.2f, 1.6f, 0f);
            CreateArtwork(parent, position, colors[i], i + 1);

            var review = new PaintingReview(null, "Preview Player " + (i + 1), 0);
            review.ApplyConfirmedResult(scores[i], comments[i]);
            stands.Add(ReviewStand.Attach(
                parent, position, Quaternion.identity, review, i + 1));
        }

        return stands;
    }

    private static void CreateArtwork(
        Transform parent, Vector3 position, Color color, int index)
    {
        GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frame.name = "Preview Artwork " + index;
        frame.transform.SetParent(parent, false);
        frame.transform.localPosition = position;
        frame.transform.localScale = new Vector3(2.2f, 2.6f, 0.12f);

        Renderer renderer = frame.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ??
                        Shader.Find("Standard");
        var material = new Material(shader) { name = "Preview Artwork " + index };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        else material.color = color;
        renderer.sharedMaterial = material;

        GameObject inset = GameObject.CreatePrimitive(PrimitiveType.Cube);
        inset.name = "Preview Artwork Inset " + index;
        inset.transform.SetParent(frame.transform, false);
        inset.transform.localPosition = new Vector3(0f, 0f, 0.56f);
        inset.transform.localScale = new Vector3(0.82f, 0.82f, 0.15f);
        Renderer insetRenderer = inset.GetComponent<Renderer>();
        var insetMaterial = new Material(shader) { name = "Preview Inset " + index };
        Color insetColor = Color.Lerp(color, Color.white, 0.55f);
        if (insetMaterial.HasProperty("_BaseColor"))
            insetMaterial.SetColor("_BaseColor", insetColor);
        else
            insetMaterial.color = insetColor;
        insetRenderer.sharedMaterial = insetMaterial;
    }

    private static void CreateEventSystem(Transform parent)
    {
        var eventSystemObject = new GameObject("@EventSystem", typeof(EventSystem));
        eventSystemObject.transform.SetParent(parent, false);
        InputSystemUIInputModule input =
            eventSystemObject.AddComponent<InputSystemUIInputModule>();
        input.AssignDefaultActions();
    }

    private static void CreateCamera(Transform parent)
    {
        var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(parent, false);
        cameraObject.transform.position = new Vector3(0f, 2.2f, 8f);
        cameraObject.transform.rotation = Quaternion.LookRotation(
            new Vector3(0f, 1.6f, 0f) - cameraObject.transform.position);

        Camera camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.12f, 0.16f, 0.19f);
        camera.nearClipPlane = 0.05f;
    }

    private static void CreateLighting(Transform parent)
    {
        var lightObject = new GameObject("Preview Directional Light", typeof(Light));
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.rotation = Quaternion.Euler(40f, -25f, 0f);
        Light light = lightObject.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
    }

    private static void CreateGround(Transform parent)
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Preview Ground";
        ground.transform.SetParent(parent, false);
        ground.transform.localScale = new Vector3(2f, 1f, 1.2f);
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode ||
            !SessionState.GetBool(RestoreKey, false))
            return;

        SessionState.SetBool(RestoreKey, false);
        SessionState.SetBool(PendingKey, false);
        EditorApplication.delayCall += RestorePreviousScenes;
    }

    private static void RestorePreviousScenes()
    {
        string json = SessionState.GetString(SceneSetupKey, string.Empty);
        SessionState.EraseString(SceneSetupKey);
        if (string.IsNullOrEmpty(json)) return;

        try
        {
            SceneSetupSnapshot snapshot = JsonUtility.FromJson<SceneSetupSnapshot>(json);
            if (snapshot?.scenes == null || snapshot.scenes.Length == 0) return;

            var setup = new SceneSetup[snapshot.scenes.Length];
            for (int i = 0; i < snapshot.scenes.Length; i++)
            {
                SceneSetupEntry entry = snapshot.scenes[i];
                setup[i] = new SceneSetup
                {
                    path = entry.path,
                    isLoaded = entry.isLoaded,
                    isActive = entry.isActive
                };
            }

            EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }
}

/// <summary>프리뷰에서 서버 전환 신호와 재오픈을 키보드로 모의합니다.</summary>
internal sealed class EvaluationResultPreviewHarness : MonoBehaviour
{
    private List<ReviewStand> _stands;
    private EvaluationCutscene _cutscene;

    public void Initialize(List<ReviewStand> stands, EvaluationCutscene cutscene)
    {
        _stands = stands;
        _cutscene = cutscene;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.f8Key.wasPressedThisFrame && _cutscene != null)
        {
            _cutscene.Stop();
            _cutscene = null;
            Debug.Log("[Result Preview] 서버의 다음 phase 신호를 모의해 결과 UI를 닫았습니다.");
        }
        else if (keyboard.f7Key.wasPressedThisFrame && _cutscene == null && _stands != null)
        {
            _cutscene = EvaluationCutscene.Play(_stands, _stands.Count);
            Debug.Log("[Result Preview] 결과 UI를 다시 열었습니다.");
        }
    }

    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(16f, 16f, 470f, 122f), GUI.skin.box);
        GUILayout.Label("평가 결과 UI 테스트 — 작품 3개");
        GUILayout.Label("A/D 또는 ←/→, 패널 버튼: 작품 이동");
        GUILayout.Label("F8: 서버 다음 phase 신호(닫기) / F7: 다시 열기");
        GUILayout.Label(_cutscene != null
            ? "상태: 결과 phase 유지 중 (자동 종료 없음)"
            : "상태: 다음 phase 진입으로 결과 UI 종료됨");
        GUILayout.EndArea();
    }
}
#endif
