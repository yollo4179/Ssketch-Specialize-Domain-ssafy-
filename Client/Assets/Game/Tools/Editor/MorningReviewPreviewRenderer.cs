#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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

    private static Frame Render(int width, int height, string state)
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
            if (state=="long") review.SubmitLocalReview(10,new string('림',60));
            card.BeginReview(state=="empty" ? null : review, state=="long" ? "비 오는 날 우산을 잃어버린 고양이와 그 친구들이 함께 그리는 따뜻한 마을 풍경" : "잠든 찻잔");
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
                if (label.isTextOverflowing || label.isTextTruncated)
                    throw new InvalidOperationException("평가 UI 글자 넘침: "+label.name+" / "+state+" / "+width+"x"+height);
            }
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
        var names = new[] { "ScoreCaption", "ScoreStar", "ScoreLabel", "ScoreMaximum", "ScoreSlider", "ScoreMin", "ScoreMax", "CommentCaption", "CommentInput", "CommentCountLabel", "AnonymityLabel", "SubmitButton", "ReviewHelp" };
        var rects = new List<Rect>();
        foreach(var name in names)
        {
            var rect = RelativeRect(MorningReviewArtBuilder.Find<RectTransform>(instance,name),form);
            var safe = new Rect(form.rect.xMin+24,form.rect.yMin+8,form.rect.width-48,form.rect.height-16);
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
    }
    private static Rect RelativeRect(RectTransform rect,RectTransform parent)
    {
        var corners=new Vector3[4];rect.GetWorldCorners(corners);
        var min=parent.InverseTransformPoint(corners[0]);var max=parent.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
    }
    private static bool Contains(Rect parent,Rect child) => child.xMin>=parent.xMin-.1f && child.yMin>=parent.yMin-.1f && child.xMax<=parent.xMax+.1f && child.yMax<=parent.yMax+.1f;
}
#endif
