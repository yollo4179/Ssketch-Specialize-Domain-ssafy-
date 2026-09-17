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
    public void 선택한_그림_하나만_열고_좌우_전환_버튼을_표시하지_않는다()
    {
        List<PaintingReview> reviews = Reviews(3);
        _card.BeginReview(reviews[1], "테스트 주제");

        TextMeshProUGUI progress = Find<TextMeshProUGUI>("ProgressLabel");
        Transform previous = _card.transform.Find("Panel/PreviousButton");
        Transform next = _card.transform.Find("Panel/NextButton");

        Assert.AreEqual("이 그림 평가", progress.text);
        Assert.IsTrue(previous == null || !previous.gameObject.activeSelf);
        Assert.IsTrue(next == null || !next.gameObject.activeSelf);
    }

    [Test]
    public void 평가를_제출하면_선택한_그림만_저장하고_카드를_닫는다()
    {
        List<PaintingReview> reviews = Reviews(3);
        PaintingReview selected = reviews[1];
        PaintingReview submitted = null;
        _card.Submitted += review =>
        {
            submitted = review;
            _ui.Close<UI_MorningReview>();
        };
        _card.BeginReview(selected, null);

        Slider score = Find<Slider>("ScoreSlider");
        Button submit = Find<Button>("SubmitButton");

        score.value = 8f;
        submit.onClick.Invoke();

        Assert.AreSame(selected, submitted);
        Assert.AreEqual(8, selected.LocalScore);
        Assert.IsFalse(reviews[0].HasLocalReview);
        Assert.IsFalse(reviews[2].HasLocalReview);
        Assert.IsFalse(_card.IsOpen);
        Assert.IsFalse(PlayerActionGate.IsUIBlocking);
    }

    [Test]
    public void 평가_카드가_열리면_게임플레이_입력을_모두_차단한다()
    {
        GameObject player = new GameObject("ReviewInputTest");
        _created.Add(player);
        PlayerInputReader reader = player.AddComponent<PlayerInputReader>();

        Assert.IsTrue(PlayerActionGate.IsUIBlocking);

        PlayerInputFrame frame = reader.ReadFrame();
        Assert.AreEqual(Vector2.zero, frame.Move);
        Assert.AreEqual(eKeyState.None, frame.GetState(ePlayerInputAction.Jump));
        Assert.AreEqual(eKeyState.None, frame.GetState(ePlayerInputAction.BasicAttack));
        Assert.IsFalse(reader.IsPressed("Aim"));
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
