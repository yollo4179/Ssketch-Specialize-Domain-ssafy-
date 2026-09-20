#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>실제 평가 프리팹을 UIManager로 열어 해상도/긴 입력/빈 상태를 렌더 검증합니다.</summary>
public static class MorningReviewPreviewRenderer
{
    private const string Art = "Art/UI/Prototypes/InGameHUD/";
    [Serializable] private class Report { public string baseline = "e3e6fa19"; public List<Frame> frames = new List<Frame>(); }
    [Serializable] private class Frame { public string state; public int width, height, labels; }

    [MenuItem("Tools/SSketch/Evaluation/Render and Verify Review")]
    public static void RenderAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play Mode를 종료해 주세요.");
        var report = new Report();
        foreach (var size in new[] { new Vector2Int(1280,720), new Vector2Int(1920,1080), new Vector2Int(2560,1440), new Vector2Int(1280,960), new Vector2Int(2560,1080) })
            foreach (var state in new[] { "normal", "long", "empty" })
                report.frames.Add(Render(size.x,size.y,state));
        File.WriteAllText(Art + "review-unity-verification.json", JsonUtility.ToJson(report,true));
        Debug.Log("평가 UI 실제 프리팹 " + report.frames.Count + "개 렌더: 글자 넘침/화면 이탈/누락 스크립트 검사 통과.");
    }

    internal static string RenderForPreview(int width, int height, string state)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("평가 UI 에디터 미리보기는 Play Mode를 종료한 뒤 사용할 수 있습니다.");
        if (state != "normal" && state != "long" && state != "empty")
            throw new ArgumentOutOfRangeException(nameof(state), state, "알 수 없는 평가 UI 미리보기 상태입니다.");

        // 미리보기 창은 현재 모습을 확인하는 도구이므로 경미한 레이아웃 검증 실패가 있어도
        // 캡처를 먼저 보여 준다. 엄격한 검증은 RenderAll 메뉴에서 계속 수행한다.
        Render(width, height, state, false);
        return Path.GetFullPath(Art + "review-unity-" + state + "-" + width + "x" + height + ".png");
    }

    private static Frame Render(int width, int height, string state, bool validate = true)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var previousRt = RenderTexture.active;
        RenderTexture rt = null; Texture2D capture = null, sample = null, background = null;
        TMP_FontAsset font = null;
        UIManager manager = null; UI_MorningReview card = null;
        try
        {
            var cameraObject = new GameObject("Review QA Camera",typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject,scene);
            var camera = cameraObject.GetComponent<Camera>(); camera.scene = scene; camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = InGameHudArtBuilder.Hex("354132");
            camera.nearClipPlane = .01f; camera.farClipPlane = 100; camera.allowHDR = camera.allowMSAA = false;
            var light = new GameObject("Review QA Light",typeof(Light));
            light.GetComponent<Light>().type = LightType.Directional; SceneManager.MoveGameObjectToScene(light,scene);
            var owner = new GameObject("Review QA"); SceneManager.MoveGameObjectToScene(owner,scene);
            var root = UIRoot.CreateRuntime(owner.transform);
            var canvas = root.GetComponentInChildren<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            // UIRoot의 ScaleWithScreenSize/Match .5와 같은 비율.
            scaler.scaleFactor = Mathf.Sqrt(width / 1920f * height / 1080f);
            var bg = InGameHudArtBuilder.Rect("CapturedWorld",root.FixedRoot,0,0,1920,1080).gameObject.AddComponent<RawImage>();
            bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one;
            bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero; bg.raycastTarget = false;
            background = new Texture2D(2,2);
            ImageConversion.LoadImage(background,File.ReadAllBytes(Art+"prototype-background-clean.png")); bg.texture = background;
            var instance = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MorningReviewArtBuilder.PrefabPath),root.WindowRoot);
            card = instance.GetComponent<UI_MorningReview>(); manager = new UIManager(root);
            manager.RegisterAll(new List<UIBase>{card}); manager.Open<UI_MorningReview>();
            var paintingObject = new GameObject("Review QA Painting",typeof(BoxCollider));
            SceneManager.MoveGameObjectToScene(paintingObject,scene);
            var painting = paintingObject.AddComponent<Painting>();
            var review = new PaintingReview(painting,"비공개",0,1);
            if (state=="long") review.SubmitLocalReview(UI_MorningReview.MaximumScore,new string('림',60));
            card.BeginReview(state=="empty" ? null : review, state=="long" ? "비 오는 날 우산을 잃어버린 고양이와 그 친구들이 함께 그리는 따뜻한 마을 풍경" : "잠든 찻잔", "테스트 평가자");
            if (state!="empty")
            {
                sample = new Texture2D(2,2);
                ImageConversion.LoadImage(sample,File.ReadAllBytes(Art+"review-sample-painting.png"));
                var picture = MorningReviewArtBuilder.Find<RawImage>(instance,"PaintingImage");
                picture.texture = sample; picture.color = Color.white;
                picture.GetComponent<AspectRatioFitter>().aspectRatio = sample.width / (float)sample.height;
            }
            // 같은 원본 폰트를 독립 atlas로 렌더링해 공용 캐시의 불필요한 저장을 피한다.
            font = TMP_FontAsset.CreateFontAsset(MorningReviewArtBuilder.Find<TextMeshProUGUI>(instance,"TitleLabel").font.sourceFontFile);
            foreach(var label in instance.GetComponentsInChildren<TMP_Text>(true)) label.font = font;
            rt = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32); rt.Create(); camera.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            var result = new Frame {state=state,width=width,height=height};
            foreach(var label in instance.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate(); result.labels++;
                if (validate && (label.isTextOverflowing || label.isTextTruncated))
                    throw new InvalidOperationException("평가 UI 글자 넘침: "+label.name+" / "+state+" / "+width+"x"+height);
            }
            if (validate)
            {
                foreach(var t in instance.GetComponentsInChildren<Transform>(true))
                    if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)!=0)
                        throw new InvalidOperationException("평가 UI 스크립트 누락: "+t.name);
                VerifyLayout(instance);
                var corners = new Vector3[4];
                (instance.transform.Find("Panel") as RectTransform).GetWorldCorners(corners);
                foreach(var corner in corners)
                {
                    var point = camera.WorldToViewportPoint(corner);
                    if(point.x<0 || point.x>1 || point.y<0 || point.y>1)
                        throw new InvalidOperationException("평가 UI가 화면을 벗어났습니다.");
                }
            }
            Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = rt;
            capture = new Texture2D(width,height,TextureFormat.RGBA32,false);
            capture.ReadPixels(new Rect(0,0,width,height),0,0); capture.Apply();
            File.WriteAllBytes(Art+"review-unity-"+state+"-"+width+"x"+height+".png",capture.EncodeToPNG());
            return result;
        }
        finally
        {
            if (manager!=null && card) { manager.Close<UI_MorningReview>(); manager.Unregister(card); }
            RenderTexture.active = previousRt;
            EditorSceneManager.ClosePreviewScene(scene);
            if(rt){rt.Release(); UnityEngine.Object.DestroyImmediate(rt);}
            foreach(var texture in new Texture2D[]{capture,sample,background}) if(texture) UnityEngine.Object.DestroyImmediate(texture);
            if(font){foreach(var atlas in font.atlasTextures) if(atlas) UnityEngine.Object.DestroyImmediate(atlas); if(font.material) UnityEngine.Object.DestroyImmediate(font.material); UnityEngine.Object.DestroyImmediate(font);}
        }
    }

    internal static void VerifyLayout(GameObject instance)
    {
        var form = MorningReviewArtBuilder.Find<RectTransform>(instance,"FormPaper");
        var artwork = MorningReviewArtBuilder.Find<RectTransform>(instance,"ArtworkMat");
        var names = new[] { "ScoreCaption", "ScoreStar", "ScoreLabel", "ScoreMaximum", "ScoreSlider", "ScoreMin", "ScoreMax", "CommentCaption", "CommentInput", "CommentCountLabel", "SubmitButton" };
        var rects = new List<Rect>();
        foreach(var name in names)
        {
            var rect = RelativeRect(MorningReviewArtBuilder.Find<RectTransform>(instance,name),form);
            var safe = new Rect(form.rect.xMin+18,form.rect.yMin+8,form.rect.width-36,form.rect.height-16);
            if(!Contains(safe,rect)) throw new InvalidOperationException("평가 입력이 종이 안쪽 여백을 침범했습니다: "+name);
            for(int i=0;i<rects.Count;i++)
                if(rect.Overlaps(rects[i])) throw new InvalidOperationException("평가 입력 영역 겹침: "+name+" / "+names[i]);
            rects.Add(rect);
        }
        foreach(var name in new[]{"PreviewBounds","ProgressLabel","CloseHint"})
        {
            var rect=RelativeRect(MorningReviewArtBuilder.Find<RectTransform>(instance,name),artwork);
            var safe=new Rect(artwork.rect.xMin+16,artwork.rect.yMin+10,artwork.rect.width-32,artwork.rect.height-20);
            if(!Contains(safe,rect)) throw new InvalidOperationException("그림 영역이 매트 안쪽 여백을 침범했습니다: "+name);
        }
        var preview = MorningReviewArtBuilder.Find<RectTransform>(instance,"PreviewBounds");
        var background = MorningReviewArtBuilder.Find<RectTransform>(instance,"EvaluateBackground");
        if (preview.GetSiblingIndex() >= background.parent.GetSiblingIndex())
            throw new InvalidOperationException("평가 그림이 배경 구멍보다 앞에 그려지고 있습니다.");
    }
    private static Rect RelativeRect(RectTransform rect,RectTransform parent)
    {
        var corners=new Vector3[4];rect.GetWorldCorners(corners);
        var min=parent.InverseTransformPoint(corners[0]);var max=parent.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
    }
    private static bool Contains(Rect parent,Rect child) => child.xMin>=parent.xMin-.1f && child.yMin>=parent.yMin-.1f && child.xMax<=parent.xMax+.1f && child.yMax<=parent.yMax+.1f;
}

/// <summary>
/// 실제 런타임과 같은 UIRoot/UIManager 경로로 평가 프리팹을 연 결과를 에디터 안에서 보여 줍니다.
/// 게임 상태는 건드리지 않고 격리된 PreviewScene에 테스트용 PaintingReview만 주입합니다.
/// </summary>
public sealed class MorningReviewPreviewWindow : EditorWindow
{
    private static readonly Vector2Int[] Resolutions =
    {
        new Vector2Int(1280, 720),
        new Vector2Int(1920, 1080),
        new Vector2Int(2560, 1440),
        new Vector2Int(1280, 960),
        new Vector2Int(2560, 1080)
    };

    private static readonly string[] ResolutionLabels =
    {
        "1280 × 720",
        "1920 × 1080",
        "2560 × 1440",
        "1280 × 960",
        "2560 × 1080"
    };

    private static readonly string[] StateLabels = { "일반", "긴 주제 · 60자", "그림 없음" };
    private static readonly string[] StateValues = { "normal", "long", "empty" };

    private Texture2D _preview;
    private int _resolutionIndex = 1;
    private int _stateIndex;
    private string _error;

    [MenuItem("Tools/SSketch/Evaluation/Open Review UI Preview")]
    public static void Open()
    {
        var window = GetWindow<MorningReviewPreviewWindow>();
        window.titleContent = new GUIContent("평가 UI 미리보기");
        window.minSize = new Vector2(720, 520);
        window.Show();
    }

    private void OnEnable()
    {
        EditorApplication.delayCall += RenderPreview;
    }

    private void OnDisable()
    {
        EditorApplication.delayCall -= RenderPreview;
        DestroyPreview();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            int nextResolution = EditorGUILayout.Popup(_resolutionIndex, ResolutionLabels, EditorStyles.toolbarPopup,
                GUILayout.Width(130));
            int nextState = EditorGUILayout.Popup(_stateIndex, StateLabels, EditorStyles.toolbarPopup,
                GUILayout.Width(130));
            GUILayout.FlexibleSpace();

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("다시 렌더", EditorStyles.toolbarButton, GUILayout.Width(80)))
                    RenderPreview();
            }

            if (nextResolution != _resolutionIndex || nextState != _stateIndex)
            {
                _resolutionIndex = nextResolution;
                _stateIndex = nextState;
                EditorApplication.delayCall -= RenderPreview;
                EditorApplication.delayCall += RenderPreview;
            }
        }

        EditorGUILayout.HelpBox(
            "실제 UI_MorningReview 프리팹을 UIRoot와 UIManager로 열어 렌더한 화면입니다. " +
            "테스트용 그림과 평가 데이터만 사용하며 현재 씬과 인게임 상태는 변경하지 않습니다.",
            MessageType.Info);

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            EditorGUILayout.HelpBox("Play Mode를 종료하면 미리보기를 다시 렌더할 수 있습니다.", MessageType.Warning);

        if (!string.IsNullOrEmpty(_error))
            EditorGUILayout.HelpBox(_error, MessageType.Error);

        if (_preview == null) return;

        Rect available = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        float aspect = _preview.width / (float)_preview.height;
        Rect draw = Fit(available, aspect);
        EditorGUI.DrawPreviewTexture(draw, _preview, null, ScaleMode.ScaleToFit);
    }

    private void RenderPreview()
    {
        EditorApplication.delayCall -= RenderPreview;
        if (this == null || EditorApplication.isPlayingOrWillChangePlaymode) return;

        try
        {
            Vector2Int resolution = Resolutions[_resolutionIndex];
            string path = MorningReviewPreviewRenderer.RenderForPreview(
                resolution.x, resolution.y, StateValues[_stateIndex]);
            byte[] png = File.ReadAllBytes(path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = "Morning Review Editor Preview",
                hideFlags = HideFlags.HideAndDontSave
            };
            if (!ImageConversion.LoadImage(texture, png, false))
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw new InvalidOperationException("평가 UI 미리보기 이미지를 읽지 못했습니다.");
            }

            DestroyPreview();
            _preview = texture;
            _error = null;
        }
        catch (Exception exception)
        {
            _error = exception.Message;
            Debug.LogException(exception);
        }

        Repaint();
    }

    private void DestroyPreview()
    {
        if (_preview == null) return;
        UnityEngine.Object.DestroyImmediate(_preview);
        _preview = null;
    }

    private static Rect Fit(Rect bounds, float aspect)
    {
        float width = bounds.width;
        float height = width / aspect;
        if (height > bounds.height)
        {
            height = bounds.height;
            width = height * aspect;
        }

        return new Rect(
            bounds.x + (bounds.width - width) * .5f,
            bounds.y + (bounds.height - height) * .5f,
            width,
            height);
    }
}

/// <summary>
/// 저장된 게임 씬이나 런타임 진입점을 건드리지 않고 평가 카드만 Play Mode에서 시험합니다.
/// 실행 전의 씬 구성을 SessionState에 보관하고 Play Mode 종료 후 그대로 복원합니다.
/// </summary>
[InitializeOnLoad]
public static class MorningReviewInteractivePreview
{
    private const string PendingKey = "SSketch.MorningReviewInteractivePreview.Pending";
    private const string RestoreKey = "SSketch.MorningReviewInteractivePreview.Restore";
    private const string SceneSetupKey = "SSketch.MorningReviewInteractivePreview.SceneSetup";
    private const string SampleArt = "Art/UI/Prototypes/InGameHUD/";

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

    private static UIManager _manager;
    private static UI_MorningReview _card;
    private static PaintingReview _review;
    private static Texture2D _samplePainting;
    private static Texture2D _background;

    static MorningReviewInteractivePreview()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem("Tools/SSketch/Evaluation/Play Interactive Review Preview")]
    public static void Play()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Play Mode를 종료한 뒤 평가 UI 체험을 시작해 주세요.");
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        SceneSetup[] currentSetup = EditorSceneManager.GetSceneManagerSetup();
        for (int i = 0; i < currentSetup.Length; i++)
        {
            if (!string.IsNullOrEmpty(currentSetup[i].path)) continue;

            EditorUtility.DisplayDialog(
                "평가 UI 체험",
                "현재 열려 있는 저장되지 않은 씬은 자동 복원할 수 없습니다. 씬을 저장한 뒤 다시 실행해 주세요.",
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
            var owner = new GameObject("@MorningReviewInteractivePreview");
            CreateEventSystem(owner.transform);
            CreateCamera(owner.transform);

            UIRoot root = UIRoot.CreateRuntime(owner.transform);
            AddWorldBackground(root.FixedRoot);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MorningReviewArtBuilder.PrefabPath);
            if (prefab == null)
            {
                throw new FileNotFoundException("평가 UI 프리팹을 찾지 못했습니다.", MorningReviewArtBuilder.PrefabPath);
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab, root.WindowRoot);
            _card = instance.GetComponent<UI_MorningReview>();
            if (_card == null)
            {
                throw new InvalidOperationException("평가 UI 프리팹에 UI_MorningReview가 없습니다.");
            }

            _manager = new UIManager(root);
            _manager.RegisterAll(new List<UIBase> { _card });
            _card.Submitted += OnSubmitted;
            _card.CloseRequested += OnCloseRequested;
            _manager.Open<UI_MorningReview>();

            var paintingObject = new GameObject("Preview Painting", typeof(BoxCollider));
            paintingObject.transform.SetParent(owner.transform, false);
            Painting painting = paintingObject.AddComponent<Painting>();
            _review = new PaintingReview(painting, "비공개", 0, 1);
            _card.BeginReview(_review, "잠든 찻잔", "테스트 평가자");
            AssignSamplePainting(instance);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Debug.Log("평가 UI 체험을 시작했습니다. 슬라이더·한줄평·평가 등록·ESC 닫기를 실제 입력으로 확인할 수 있습니다.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.isPlaying = false;
        }
    }

    private static void CreateEventSystem(Transform parent)
    {
        if (EventSystem.current != null) return;

        var eventSystemObject = new GameObject("@EventSystem", typeof(EventSystem));
        eventSystemObject.transform.SetParent(parent, false);
        InputSystemUIInputModule input = eventSystemObject.AddComponent<InputSystemUIInputModule>();
        input.AssignDefaultActions();
    }

    private static void CreateCamera(Transform parent)
    {
        var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(parent, false);
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = InGameHudArtBuilder.Hex("354132");
    }

    private static void AddWorldBackground(RectTransform parent)
    {
        string path = PreviewArtPath("prototype-background-clean.png");
        if (!File.Exists(path)) return;

        _background = LoadTexture(path, "Review Preview Background");
        RawImage image = new GameObject("Preview World Background", typeof(RectTransform), typeof(RawImage))
            .GetComponent<RawImage>();
        image.transform.SetParent(parent, false);
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = Vector2.zero;
        image.rectTransform.offsetMax = Vector2.zero;
        image.texture = _background;
        image.raycastTarget = false;
    }

    private static void AssignSamplePainting(GameObject instance)
    {
        string path = PreviewArtPath("review-sample-painting.png");
        if (!File.Exists(path)) return;

        _samplePainting = LoadTexture(path, "Review Preview Painting");
        RawImage picture = MorningReviewArtBuilder.Find<RawImage>(instance, "PaintingImage");
        picture.texture = _samplePainting;
        picture.color = Color.white;
        AspectRatioFitter fitter = picture.GetComponent<AspectRatioFitter>();
        if (fitter != null)
        {
            fitter.aspectRatio = _samplePainting.width / (float)_samplePainting.height;
        }
    }

    private static Texture2D LoadTexture(string path, string name)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name };
        if (ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false)) return texture;

        UnityEngine.Object.Destroy(texture);
        throw new InvalidOperationException("프리뷰 이미지를 읽지 못했습니다: " + path);
    }

    private static string PreviewArtPath(string fileName)
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", SampleArt, fileName));
    }

    private static void OnSubmitted(PaintingReview review)
    {
        Debug.Log($"평가 UI 체험 제출: {review.LocalScore}점, 한줄평=\"{review.LocalComment}\"");
        CloseCard();
    }

    private static void OnCloseRequested()
    {
        Debug.Log("평가 UI 체험: ESC로 카드를 닫았습니다.");
        CloseCard();
    }

    private static void CloseCard()
    {
        if (_manager != null && _card != null && _card.IsOpen)
        {
            _manager.Close<UI_MorningReview>();
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(RestoreKey, false)) return;

        SessionState.SetBool(RestoreKey, false);
        SessionState.SetBool(PendingKey, false);
        _manager = null;
        _card = null;
        _review = null;
        _samplePainting = null;
        _background = null;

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
#endif
