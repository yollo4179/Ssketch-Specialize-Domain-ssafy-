using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class DrawingToolUITests
{
    private const string PrefabPath =
        "Assets/Game/UI/InGame/Resources/Drawing/PF_InGameDrawingPanel.prefab";

    [Test]
    public void 프리팹은_공용_UIRoot에_붙는_입력_패널만_가진다()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

        Assert.That(prefab, Is.Not.Null);
        Assert.That(prefab.GetComponentInChildren<Canvas>(true), Is.Null,
            "별도 Canvas를 만들면 FixedRoot 스케일·정렬과 입력 우선순위가 어긋납니다.");
        Assert.That(prefab.GetComponentsInChildren<Button>(true), Has.Length.EqualTo(11),
            "색 8 + 붓 + 지우개 + 되돌리기");
        Assert.That(prefab.GetComponentsInChildren<Slider>(true), Has.Length.EqualTo(1));

        Image[] images = prefab.GetComponentsInChildren<Image>(true);
        foreach (Image image in images)
        {
            Assert.That(image.sprite, Is.Not.Null, image.name);
            bool ownsInput = image.GetComponent<Button>() != null ||
                image.GetComponent<Slider>() != null || image.name == "Handle";
            Assert.That(image.raycastTarget, Is.EqualTo(ownsInput), image.name);
        }
    }

    [Test]
    public void 오른쪽_패널은_화면_오른쪽에_붙고_그림_면_여백에_들어간다()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.That(prefab, Is.Not.Null);
        RectTransform panel = prefab.GetComponentsInChildren<RectTransform>(true)
            .First(item => item.name == "RightPanel");

        Assert.That(panel.anchorMin, Is.EqualTo(new Vector2(1f, 0.5f)));
        Assert.That(panel.pivot, Is.EqualTo(new Vector2(1f, 0.5f)));

        // 16:9 고정 시점의 그림 면 오른쪽 끝은 1314px이다. 기본 배율로도 그 앞을 넘지 않아야 한다.
        float left = 1920f + panel.anchoredPosition.x - panel.sizeDelta.x * panel.localScale.x;
        Assert.That(left, Is.GreaterThan(1314f));
    }

    [Test]
    public void 모든_선택_도구는_명시적인_선택_표시를_가진다()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.That(prefab, Is.Not.Null);
        Transform[] all = prefab.GetComponentsInChildren<Transform>(true);

        Assert.That(all.Count(item => item.name.StartsWith("SwatchSelected_")), Is.EqualTo(8));
        foreach (string name in new[] { "BrushSelected", "EraserSelected", "BrushBaseSelected",
                     "EraserBaseSelected", "BrushBaseNormal", "EraserBaseNormal" })
            Assert.That(all.Count(item => item.name == name), Is.EqualTo(1), name);
    }

    [Test]
    public void 붓을_직접_고르면_지우개가_해제된다()
    {
        GameObject owner = new GameObject("CanvasPainterTest");
        try
        {
            CanvasPainter painter = owner.AddComponent<CanvasPainter>();
            painter.EraserActive = true;

            painter.SelectBrush(eBrushType.Spray);

            Assert.That(painter.Brush, Is.EqualTo(eBrushType.Spray));
            Assert.That(painter.EraserActive, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(owner);
        }
    }
}
