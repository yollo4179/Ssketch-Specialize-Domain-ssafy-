using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class InteractionPromptUITests
{
    private const string PrefabPath = "Assets/Game/UI/Prefabs/UI_InteractionPrompt.prefab";
    private const string PlayerControlsPath =
        "Assets/Game/Features/Player/Input/PlayerControls.inputactions";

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
    public void 이젤_안내도_우측_E행을_사용한다()
    {
        _prompt.SetHints(this, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.E, "그리기 시작")
        });

        Assert.That(_prompt.ActiveHintCount, Is.EqualTo(1));
        Assert.That(FindText("Hint_E").gameObject.activeSelf, Is.True);
        Assert.That(FindText("Hint_E").text, Does.Contain("그리기 시작"));
    }

    [Test]
    public void ESC는_표시하고_상시_이동키는_표시하지_않는다()
    {
        _prompt.SetHints(this, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.Move, "이동"),
            new InteractionPromptHint(eInteractionPromptKey.Shift, "달리기"),
            new InteractionPromptHint(eInteractionPromptKey.Space, "점프"),
            new InteractionPromptHint(eInteractionPromptKey.Escape, "메뉴")
        });

        Assert.That(_prompt.ActiveHintCount, Is.EqualTo(1));
        Assert.That(FindText("Hint_ESC").gameObject.activeSelf, Is.True);
        Assert.That(FindText("Hint_ESC").text, Does.Contain("메뉴"));
    }

    [Test]
    public void 결과_탐색키는_유지하고_닫기_가능할_때만_ESC를_표시한다()
    {
        object source = new object();
        _prompt.SetHints(source, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.A, "이전 그림"),
            new InteractionPromptHint(eInteractionPromptKey.D, "다음 그림")
        });

        Assert.That(FindText("Hint_A").text, Does.Contain("[A]"));
        Assert.That(FindText("Hint_D").text, Does.Contain("[D]"));
        Assert.That(FindText("Hint_ESC").gameObject.activeSelf, Is.False);

        _prompt.SetHints(source, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.A, "이전 그림"),
            new InteractionPromptHint(eInteractionPromptKey.D, "다음 그림"),
            new InteractionPromptHint(eInteractionPromptKey.Escape, "결과 닫기")
        });

        Assert.That(FindText("Hint_A").gameObject.activeSelf, Is.True);
        Assert.That(FindText("Hint_D").gameObject.activeSelf, Is.True);
        Assert.That(FindText("Hint_ESC").text, Does.Contain("결과 닫기"));
    }

    [Test]
    public void 키_힌트는_좌측_하단을_기준으로_배치된다()
    {
        RectTransform root = (RectTransform)_prompt.transform;

        Assert.That(root.anchorMin.x, Is.Zero);
        Assert.That(root.anchorMin.y, Is.Zero);
        Assert.That(root.anchorMax.x, Is.Zero);
        Assert.That(root.anchorMax.y, Is.Zero);
        Assert.That(root.pivot.x, Is.Zero);
        Assert.That(root.pivot.y, Is.Zero);
        Assert.That(root.anchoredPosition.x, Is.GreaterThan(0f));
        Assert.That(root.anchoredPosition.y, Is.GreaterThan(0f));
    }

    [Test]
    public void 모든_안내를_배경과_구분선_없이_연속으로_배치한다()
    {
        _prompt.SetHints(this, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.MouseLeft, "발사"),
            new InteractionPromptHint(eInteractionPromptKey.T, "채팅")
        });
        Transform separator = _prompt.transform.Find("HintSeparator");
        Assert.That(separator, Is.Null);
        Assert.That(_prompt.transform.Find("Panel").gameObject.activeSelf, Is.False);
        Assert.That(FindText("Hint_T").rectTransform.offsetMin.y,
            Is.EqualTo(FindText("Hint_좌클릭").rectTransform.offsetMax.y));
        Assert.That(FindText("Hint_좌클릭").text, Does.Contain("발사"));

        _prompt.SetHints(this, new[]
        {
            new InteractionPromptHint(eInteractionPromptKey.MouseRight, "조준")
        });
        Assert.That(FindText("Hint_우클릭").gameObject.activeSelf, Is.True);
    }

    [Test]
    public void 재바인딩된_채팅키_이름을_안내에_표시한다()
    {
        _prompt.SetHints(this, new[]
        {
            new InteractionPromptHint(
                eInteractionPromptKey.T,
                "채팅",
                keyLabel: "Y")
        });

        Assert.That(FindText("Hint_T").text, Does.Contain("[Y]"));
        Assert.That(FindText("Hint_T").text, Does.Not.Contain("[T]"));
    }

    [Test]
    public void 채팅키는_T_기본값과_비어있는_보조슬롯을_저장한다()
    {
        InputActionAsset source = AssetDatabase.LoadAssetAtPath<InputActionAsset>(
            PlayerControlsPath);
        Assert.That(source, Is.Not.Null);

        InputActionAsset edited = Object.Instantiate(source);
        InputActionAsset restored = Object.Instantiate(source);
        try
        {
            InputAction chat = edited.FindActionMap("Player", true)
                .FindAction("Chat", true);
            Assert.That(chat.bindings.Count, Is.EqualTo(2));
            Assert.That(chat.bindings[0].effectivePath, Is.EqualTo("<Keyboard>/t"));
            Assert.That(chat.bindings[1].name, Is.EqualTo("Secondary"));
            Assert.That(string.IsNullOrEmpty(chat.bindings[1].effectivePath), Is.True);

            chat.ApplyBindingOverride(0, "<Keyboard>/y");
            string overrides = edited.SaveBindingOverridesAsJson();
            restored.LoadBindingOverridesFromJson(overrides);

            InputAction restoredChat = restored.FindActionMap("Player", true)
                .FindAction("Chat", true);
            Assert.That(restoredChat.bindings[0].effectivePath,
                Is.EqualTo("<Keyboard>/y"));
        }
        finally
        {
            Object.DestroyImmediate(edited);
            Object.DestroyImmediate(restored);
        }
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
