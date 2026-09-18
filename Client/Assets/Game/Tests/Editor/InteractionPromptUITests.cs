using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

public sealed class InteractionPromptUITests
{
    private const string PrefabPath = "Assets/Game/UI/Prefabs/UI_InteractionPrompt.prefab";

    private readonly List<GameObject> _created = new List<GameObject>();
    private UI_InteractionPrompt _prompt;

    [SetUp]
    public void SetUp()
    {
        UIRoot root = UIRoot.CreateRuntime(null);
        _created.Add(root.gameObject);
        UIManager manager = new UIManager(root);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject instance = Object.Instantiate(prefab);
        _created.Add(instance);
        _prompt = instance.GetComponent<UI_InteractionPrompt>();
        manager.RegisterAll(new List<UIBase> { _prompt });
        manager.Open<UI_InteractionPrompt>();
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = _created.Count - 1; i >= 0; i--)
        {
            if (_created[i] != null) Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
    }

    [Test]
    public void 요청된_키만_우측_목록에서_활성화한다()
    {
        object source = new object();
        _prompt.SetHints(source, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.E, "문 열기"),
            new InteractionPromptHint(eInteractionPromptKey.R, "던지기")
        });

        Assert.That(_prompt.ActiveHintCount, Is.EqualTo(2));
        Assert.That(FindText("Hint_E").gameObject.activeSelf, Is.True);
        Assert.That(FindText("Hint_E").text, Does.Contain("문 열기"));
        Assert.That(FindText("Hint_R").gameObject.activeSelf, Is.True);
        Assert.That(FindText("Hint_Q").gameObject.activeSelf, Is.False);
    }

    [Test]
    public void 한_주체를_해제해도_다른_주체의_안내는_유지한다()
    {
        object first = new object();
        object second = new object();
        _prompt.SetHints(first, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.E, "문 열기")
        });
        _prompt.SetHints(second, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.Q, "밀기")
        });

        _prompt.ClearHints(first);

        Assert.That(_prompt.ActiveHintCount, Is.EqualTo(1));
        Assert.That(FindText("Hint_E").gameObject.activeSelf, Is.False);
        Assert.That(FindText("Hint_Q").gameObject.activeSelf, Is.True);
    }

    [Test]
    public void 같은_키는_높은_우선순위의_설명을_표시한다()
    {
        object low = new object();
        object high = new object();
        _prompt.SetHints(low, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.E, "아이템 내려놓기", 10)
        });
        _prompt.SetHints(high, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.E, "문 열기", 50)
        });

        Assert.That(FindText("Hint_E").text, Does.Contain("문 열기"));

        _prompt.ClearHints(high);
        Assert.That(FindText("Hint_E").text, Does.Contain("아이템 내려놓기"));
    }

    [Test]
    public void 이젤_안내도_우측_F행을_사용한다()
    {
        _prompt.SetHints(this, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.F, "그리기 시작")
        });

        Assert.That(_prompt.ActiveHintCount, Is.EqualTo(1));
        Assert.That(FindText("Hint_F").gameObject.activeSelf, Is.True);
        Assert.That(FindText("Hint_F").text, Does.Contain("그리기 시작"));
    }

    [Test]
    public void 기본_이동키와_ESC도_우측_목록에_표시한다()
    {
        _prompt.SetHints(this, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.Move, "이동"),
            new InteractionPromptHint(eInteractionPromptKey.Escape, "메뉴")
        });

        Assert.That(_prompt.ActiveHintCount, Is.EqualTo(2));
        Assert.That(FindText("Hint_WASD").text, Does.Contain("[W] [A] [S] [D]"));
        Assert.That(FindText("Hint_WASD").text, Does.Contain("이동"));
        Assert.That(FindText("Hint_ESC").text, Does.Contain("[ESC]"));
        Assert.That(FindText("Hint_ESC").text, Does.Contain("메뉴"));
    }

    [Test]
    public void 기본_안내_아래에_구분선과_마우스_상호작용을_배치한다()
    {
        _prompt.SetHints(this, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.MouseLeft, "발사"),
            new InteractionPromptHint(eInteractionPromptKey.Move, "이동")
        });
        Transform separator = _prompt.transform.Find("HintSeparator");
        Assert.That(separator.gameObject.activeSelf, Is.True);
        Assert.That(FindText("Hint_WASD").rectTransform.offsetMax.y,
            Is.GreaterThan(FindText("Hint_좌클릭").rectTransform.offsetMax.y));
        Assert.That(FindText("Hint_좌클릭").text, Does.Contain("발사"));

        _prompt.SetHints(this, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.MouseRight, "조준")
        });
        Assert.That(separator.gameObject.activeSelf, Is.False);
        Assert.That(FindText("Hint_우클릭").gameObject.activeSelf, Is.True);
    }

    private TextMeshProUGUI FindText(string objectName)
    {
        TextMeshProUGUI[] texts = _prompt.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i].name == objectName) return texts[i];
        }

        Assert.Fail(objectName + " 텍스트를 찾지 못했습니다.");
        return null;
    }
}
