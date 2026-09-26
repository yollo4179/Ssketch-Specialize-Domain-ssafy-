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
        _card.BeginReview(reviews[1], "테스트 주제", "테스트 평가자");

        // 7927dc6a 에서 "이 그림 평가" 진행 문구(ProgressLabel)가 빠지고, 주제와 평가자를
        // 보여 주는 두 줄로 바뀌었습니다.
        Transform previous = _card.transform.Find("Panel/PreviousButton");
        Transform next = _card.transform.Find("Panel/NextButton");

        Assert.AreEqual("주제: 테스트 주제", Find<TextMeshProUGUI>("PromptLabel").text);
        Assert.AreEqual("평가자: 테스트 평가자", Find<TextMeshProUGUI>("RatorLabel").text);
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
        _card.BeginReview(selected, null, null);

        Slider score = Find<Slider>("ScoreSlider");
        Button submit = Find<Button>("SubmitButton");

        score.value = 4f;
        submit.onClick.Invoke();

        Assert.AreSame(selected, submitted);
        Assert.AreEqual(4, selected.LocalScore);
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

    [Test]
    public void 재평가하면_기존점수와_60자_한줄평을_복원한다()
    {
        var review = Reviews(1)[0];
        var comment = new string('림',60);
        review.SubmitLocalReview(UI_MorningReview.MaximumScore,comment);
        _card.BeginReview(review,"긴 주제와 평가 입력", "테스트 평가자");
        Assert.AreEqual(UI_MorningReview.MaximumScore,Find<Slider>("ScoreSlider").value);
        Assert.AreEqual(comment,Find<TMP_InputField>("CommentInput").text);
        Assert.AreEqual("60 / 60",Find<TextMeshProUGUI>("CommentCountLabel").text);
        // 제출 버튼은 7927dc6a 부터 글자 없는 그림 버튼이라 "평가 수정" 문구가 없습니다.
        Assert.IsTrue(Find<Button>("SubmitButton").interactable);
        Find<TMP_InputField>("CommentInput").text = "저장하지 않음";
        _ui.Close<UI_MorningReview>();
        _ui.Open<UI_MorningReview>();
        _card.BeginReview(review,"긴 주제와 평가 입력", "테스트 평가자");
        Assert.AreEqual(comment,Find<TMP_InputField>("CommentInput").text);
    }

    [Test]
    public void 그림이_없으면_등록하지_않고_미리보기를_지운다()
    {
        _card.BeginReview(null,null,null);
        Assert.IsFalse(Find<Button>("SubmitButton").interactable);
        Assert.IsNull(Find<RawImage>("PaintingImage").texture);
        Assert.AreEqual(0,Find<RawImage>("PaintingImage").color.a);
        Assert.AreEqual("0 / 60",Find<TextMeshProUGUI>("CommentCountLabel").text);
    }

    [Test]
    public void 입력은_60자_평문이며_점수는_0부터5까지_정수다()
    {
        _card.BeginReview(Reviews(1)[0],"<b>태그도 주제의 일부</b>", "테스트 평가자");
        var input = Find<TMP_InputField>("CommentInput");
        Assert.AreEqual(60,input.characterLimit);
        Assert.IsFalse(input.richText);
        // text 프로퍼티 대입은 TMP의 사용자 입력 제한을 우회하므로 실제 문자 입력 경로를 쓴다.
        input.text = string.Empty;
        for (int i=0;i<80;i++)
            input.ProcessEvent(new Event { type = EventType.KeyDown, character = '가' });
        Assert.AreEqual(60,input.text.Length);
        Assert.AreEqual("60 / 60",Find<TextMeshProUGUI>("CommentCountLabel").text);
        var slider = Find<Slider>("ScoreSlider");
        Assert.AreEqual(0,slider.minValue);
        Assert.AreEqual(UI_MorningReview.MaximumScore,slider.maxValue);
        Assert.IsTrue(slider.wholeNumbers);
        slider.value = 0;
        Assert.AreEqual("0점",Find<TextMeshProUGUI>("ScoreLabel").text);
        slider.value = UI_MorningReview.MaximumScore;
        Assert.AreEqual(UI_MorningReview.MaximumScore + "점",Find<TextMeshProUGUI>("ScoreLabel").text);
    }

    [TestCase(3f)]
    [TestCase(.3f)]
    public void 그림_종횡비가_달라도_미리보기_경계를_넘지_않는다(float aspect)
    {
        var image = Find<RawImage>("PaintingImage");
        var fitter = image.GetComponent<AspectRatioFitter>();
        Assert.AreEqual(AspectRatioFitter.AspectMode.FitInParent,fitter.aspectMode);
        fitter.aspectRatio = aspect;
        Canvas.ForceUpdateCanvases();
        var parent = (RectTransform)image.transform.parent;
        Assert.LessOrEqual(image.rectTransform.rect.width,parent.rect.width+.1f);
        Assert.LessOrEqual(image.rectTransform.rect.height,parent.rect.height+.1f);
        Assert.AreEqual(aspect,image.rectTransform.rect.width/image.rectTransform.rect.height,.01f);
    }

    [Test]
    public void 입력영역은_종이안에_서로_겹치지_않고_트랙전체가_클릭된다()
    {
        Canvas.ForceUpdateCanvases();
        // MorningReviewPreviewRenderer.VerifyLayout 은 7927dc6a 이전 구조(FormPaper, ArtworkMat,
        // ProgressLabel, CloseHint)를 찾아 지금 프리팹에서는 쓸 수 없습니다. 새 디자인은 배경
        // 그림 위에 글자 칸을 겹쳐 놓으므로, 누르는 입력 세 개만 창 안에서 서로 겹치지 않는지 봅니다.
        RectTransform panel = (RectTransform)_card.transform.Find("Panel");
        Rect panelRect = WorldRect(panel);
        var inputs = new[] { "ScoreSlider", "CommentInput", "SubmitButton" };
        for (int i = 0; i < inputs.Length; i++)
        {
            Rect rect = WorldRect(Find<RectTransform>(inputs[i]));
            Assert.IsTrue(panelRect.Contains(rect.min) && panelRect.Contains(rect.max),
                inputs[i] + " 이 평가 창 밖으로 나갔습니다.");
            for (int j = 0; j < i; j++)
            {
                Assert.IsFalse(rect.Overlaps(WorldRect(Find<RectTransform>(inputs[j]))),
                    inputs[i] + " 와 " + inputs[j] + " 가 겹칩니다.");
            }
        }

        var hit = Find<Slider>("ScoreSlider").GetComponent<Image>();
        Assert.IsNotNull(hit);
        Assert.IsTrue(hit.raycastTarget);
        Assert.GreaterOrEqual(hit.rectTransform.rect.height,48);
    }

    private List<PaintingReview> Reviews(int count)
    {
        List<PaintingReview> reviews = new List<PaintingReview>(count);
        for (int i = 0; i < count; i++)
        {
            GameObject paintingObject = new GameObject("Painting_" + i);
            _created.Add(paintingObject);
            paintingObject.AddComponent<BoxCollider>();
            Painting painting = paintingObject.AddComponent<Painting>();
            Assert.IsNotNull(painting, "평가 테스트 그림을 생성하지 못했습니다.");
            reviews.Add(new PaintingReview(
                painting, "Owner_" + i, autoScore: 0,
                targetPlayerIdentifier: (ulong)(i + 1)));
        }

        return reviews;
    }

    private static Rect WorldRect(RectTransform rect)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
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
