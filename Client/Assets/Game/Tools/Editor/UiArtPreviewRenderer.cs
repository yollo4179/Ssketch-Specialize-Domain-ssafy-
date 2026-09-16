#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>UI 에셋을 독립 씬에서 렌더링하며 폰트 넘침, 누락 참조, 중앙 캔버스 가림을 검사합니다.</summary>
public static class UiArtPreviewRenderer
{
    private const string Fonts = "Assets/Game/Shared/Fonts/Resources/Fonts/";
    private const string InGame = "Assets/Game/UI/InGame/Prefabs/Visuals/";
    [Serializable] private class Report { public string develop = "bfd56c7b"; public List<Frame> frames = new List<Frame>(); }
    [Serializable] private class Frame { public string scene; public int width, height, labels, images; public int missingScripts, textOverflow; }

    [MenuItem("Tools/SSketch/InGame HUD Art/Render All Develop UI Previews")]
    public static void RenderAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play Mode를 종료한 뒤 실행해 주세요.");
        var report = new Report();
        foreach (string scene in new[] { "draw", "draw-long-topic", "waiting", "waiting-collapsed", "ending" })
            foreach (int width in new[] { 1280, 1920, 2560 })
                report.frames.Add(Render(scene, width, width * 9 / 16));
        File.WriteAllText(FrontendUiArtBuilder.ArtFolder + "unity-v9-verification.json", JsonUtility.ToJson(report, true));
        Debug.Log("Unity UI " + report.frames.Count + "개 렌더 검사 통과. 참조/스크립트/텍스트 넘침/화판 가림 검사 완료.");
    }
    private static GameObject Instance(string path, Transform parent, float x, float y)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab) throw new InvalidOperationException("시각 프리팹이 없습니다: " + path);
        var instance = UnityEngine.Object.Instantiate(prefab, parent, false);
        instance.name = prefab.name;
        instance.GetComponent<RectTransform>().anchoredPosition = new Vector2(x, -y);
        return instance;
    }
    private static Frame Render(string mode, int width, int height)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var previousRt = RenderTexture.active;
        RenderTexture rt = null;
        Texture2D capture = null, background = null;
        TMP_FontAsset regular = null, bold = null;
        try
        {
            var cameraObject = new GameObject("UI Preview Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene; camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = InGameHudArtBuilder.Hex("343c32");
            camera.nearClipPlane = .01f; camera.farClipPlane = 100;
            camera.allowHDR = camera.allowMSAA = false;
            var lightObject = new GameObject("UI Preview Light", typeof(Light));
            lightObject.GetComponent<Light>().type = LightType.Directional;
            SceneManager.MoveGameObjectToScene(lightObject, scene);
            var canvasObject = new GameObject("PreviewCanvas", typeof(RectTransform));
            canvasObject.SetActive(false);
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera; canvas.planeDistance = 1; canvas.referencePixelsPerUnit = 100;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            // Explicit render scale uses the same 16:9 scale as 1920x1080 / Match 0.5.
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = width / 1920f; scaler.referencePixelsPerUnit = 100;
            var root = canvasObject.transform;
            if (mode.StartsWith("draw"))
            {
                background = new Texture2D(2,2);
                ImageConversion.LoadImage(background, File.ReadAllBytes(FrontendUiArtBuilder.ArtFolder + "unity-v9-fixed-camera-clean.png"));
                var bg = InGameHudArtBuilder.Rect("CapturedWorldBackground", root, 0, 0, 1920, 1080).gameObject.AddComponent<RawImage>();
                bg.texture = background; bg.raycastTarget = false;
                Instance(InGame + "PF_InGamePaletteVisual.prefab", root, 32, 202);
                Instance(InGame + "PF_InGameDrawingToolbarVisual.prefab", root, 32, 564);
                var session = Instance(FrontendUiArtBuilder.Paths[5], root, 1468, 24);
                if (mode == "draw-long-topic")
                    session.transform.Find("DrawingTopicLabel").GetComponent<TMP_Text>().text = "비 오는 날 우산을 잃어버린 고양이와 그 친구들";
                Instance(FrontendUiArtBuilder.Paths[6], root, 836, 1016);
            }
            else if (mode.StartsWith("waiting"))
            {
                var roster = Instance(FrontendUiArtBuilder.Paths[0], root, 520, 24);
                roster.transform.Find("RosterExpandedBody").gameObject.SetActive(mode != "waiting-collapsed");
                Instance(FrontendUiArtBuilder.Paths[1], root, 1548, 24);
                Instance(FrontendUiArtBuilder.Paths[2], root, 32, 24);
                Instance(FrontendUiArtBuilder.Paths[3], root, 1488, 704);
                InGameHudArtBuilder.Label("WorldSpaceExplanation", root, "월드 캐릭터 · 준비/시작/퇴장 패드 영역", 480, 690, 900, 60, 30, false, InGameHudArtBuilder.Hex("b8bea6"), TextAlignmentOptions.Center);
            }
            else
            {
                InGameHudArtBuilder.Label("EndingTitle", root, "오늘의 전시가 끝났습니다", 460, 256, 1000, 100, 48, true, InGameHudArtBuilder.Hex("fff2d3"), TextAlignmentOptions.Center);
                InGameHudArtBuilder.Label("EndingDescription", root, "최고 작품과 순위 표시 영역 · 기존 결과 데이터 유지", 460, 388, 1000, 60, 28, false, InGameHudArtBuilder.Hex("d5c9ad"), TextAlignmentOptions.Center);
                Instance(FrontendUiArtBuilder.Paths[4], root, 650, 920);
            }
            regular = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(Fonts + "HeritageCare-Regular.ttf"));
            bold = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(Fonts + "HeritageCare-Bold.ttf"));
            foreach (var label in canvasObject.GetComponentsInChildren<TMP_Text>(true))
                label.font = label.font.name.Contains("Bold") ? bold : regular;
            rt = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32); rt.Create(); camera.targetTexture = rt;
            canvasObject.SetActive(true); Canvas.ForceUpdateCanvases();
            var result = new Frame { scene = mode, width = width, height = height };
            foreach (var t in canvasObject.GetComponentsInChildren<Transform>(true))
                result.missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            foreach (var label in canvasObject.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate(); result.labels++;
                if (label.isTextOverflowing || label.isTextTruncated)
                    throw new InvalidOperationException(mode + " 글자 넘침: " + label.transform.parent.name + "/" + label.name + " — " + label.text);
            }
            foreach (var image in canvasObject.GetComponentsInChildren<Image>(true))
            {
                if (!image.sprite || image.raycastTarget) throw new InvalidOperationException("스프라이트 참조 또는 입력 차단 설정 오류: " + image.name);
                result.images++;
            }
            if (result.missingScripts != 0) throw new InvalidOperationException("누락된 스크립트가 있습니다.");
            // Measured from the develop fixed camera in Play Mode, normalized to 1920x1080.
            if (mode.StartsWith("draw"))
            {
                var surface = new Rect(.315618f * 1920, .076271f * 1080, .368764f * 1920, .847458f * 1080);
                foreach (Transform child in root)
                {
                    if (child.name == "CapturedWorldBackground") continue;
                    var rect = (RectTransform)child;
                    var logical = new Rect(rect.anchoredPosition.x, -rect.anchoredPosition.y, rect.rect.width, rect.rect.height);
                    if (surface.Overlaps(logical)) throw new InvalidOperationException("그림 영역을 가리는 HUD: " + child.name);
                }
            }
            Canvas.ForceUpdateCanvases(); camera.Render(); RenderTexture.active = rt;
            capture = new Texture2D(width,height,TextureFormat.RGBA32,false);
            capture.ReadPixels(new Rect(0,0,width,height),0,0); capture.Apply();
            File.WriteAllBytes(FrontendUiArtBuilder.ArtFolder + "unity-v9-" + mode + "-" + width + ".png", capture.EncodeToPNG());
            return result;
        }
        finally
        {
            RenderTexture.active = previousRt;
            EditorSceneManager.ClosePreviewScene(scene);
            if (rt) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            if (capture) UnityEngine.Object.DestroyImmediate(capture);
            if (background) UnityEngine.Object.DestroyImmediate(background);
            DestroyFont(regular); DestroyFont(bold);
        }
    }
    private static void DestroyFont(TMP_FontAsset font)
    {
        if (!font) return;
        foreach (var texture in font.atlasTextures) if (texture) UnityEngine.Object.DestroyImmediate(texture);
        if (font.material) UnityEngine.Object.DestroyImmediate(font.material);
        UnityEngine.Object.DestroyImmediate(font);
    }
}
#endif
