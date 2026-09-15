using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class MorningReviewUITests
{
    private readonly List<GameObject> _created = new List<GameObject>();
    private UIManager _ui;
    private UI_MorningReview _card;

    [SetUp]
    public void SetUp()
    {
        UIRoot root = UIRoot.CreateRuntime(null);
        _created.Add(root.gameObject);
        _ui = new UIManager(root);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Game/UI/Prefabs/UI_MorningReview.prefab");
        GameObject instance = Object.Instantiate(prefab);
        _created.Add(instance);
        _card = instance.GetComponent<UI_MorningReview>();

        _ui.RegisterAll(new List<UIBase> { _card });
        _ui.Open<UI_MorningReview>();
    }

    [TearDown]
    public void TearDown()
    {
        PlayerActionGate.Reset();
        PlayerCameraController.SuppressCursorLock = false;

        for (int i = _created.Count - 1; i >= 0; i--)
        {
            if (_created[i] != null) Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
    }

    [Test]
    public void 좌우_버튼으로_최대_네_그림을_이동한다()
    {
        List<PaintingReview> reviews = Reviews(5);
        _card.BeginReview(reviews, "테스트 주제");

        Button previous = Find<Button>("PreviousButton");
        Button next = Find<Button>("NextButton");
        TextMeshProUGUI progress = Find<TextMeshProUGUI>("ProgressLabel");

        Assert.AreEqual("그림 1 / 4", progress.text);
        Assert.IsFalse(previous.interactable);
        Assert.IsTrue(next.interactable);

        next.onClick.Invoke();
        next.onClick.Invoke();
        next.onClick.Invoke();

        Assert.AreEqual("그림 4 / 4", progress.text);
        Assert.IsTrue(previous.interactable);
        Assert.IsFalse(next.interactable);
    }

    [Test]
    public void 제출값을_보존하고_다음_미평가_그림으로_이동한다()
    {
        List<PaintingReview> reviews = Reviews(3);
        _card.BeginReview(reviews, null);

        Slider score = Find<Slider>("ScoreSlider");
        Button submit = Find<Button>("SubmitButton");
        Button previous = Find<Button>("PreviousButton");
        TextMeshProUGUI progress = Find<TextMeshProUGUI>("ProgressLabel");

        score.value = 8f;
        submit.onClick.Invoke();

        Assert.AreEqual(8, reviews[0].LocalScore);
        Assert.AreEqual("그림 2 / 3", progress.text);

        previous.onClick.Invoke();
        Assert.AreEqual(8f, score.value);
    }

    private List<PaintingReview> Reviews(int count)
    {
        List<PaintingReview> reviews = new List<PaintingReview>(count);
        for (int i = 0; i < count; i++)
        {
            GameObject paintingObject = new GameObject("Painting_" + i);
            _created.Add(paintingObject);
            Painting painting = paintingObject.AddComponent<Painting>();
            reviews.Add(new PaintingReview(
                painting, "Owner_" + i, autoScore: 0,
                targetPlayerIdentifier: (ulong)(i + 1)));
        }

        return reviews;
    }

    private T Find<T>(string objectName) where T : Component
    {
        T[] components = _card.GetComponentsInChildren<T>(true);
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i].name == objectName) return components[i];
        }

        Assert.Fail(objectName + " 컴포넌트를 찾지 못했습니다.");
        return null;
    }
}
