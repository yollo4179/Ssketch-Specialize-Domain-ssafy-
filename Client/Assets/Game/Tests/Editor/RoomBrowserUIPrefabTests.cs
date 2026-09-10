using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class RoomBrowserUIPrefabTests
{
    private const string FlowPath = "Assets/Game/UI/Prefabs/UI_StartRoomFlow.prefab";
    private const string RowPath = "Assets/Game/UI/Prefabs/UI_StartRoomRow.prefab";
    private const string FontPath =
        "Assets/Game/Shared/Fonts/Resources/Fonts/KCC-Ganpan SDF.asset";

    [Test]
    public void FlowPrefab_KeepsV3TypographyModalAndTableContracts()
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        Assert.That(font, Is.Not.Null);

        GameObject prefab = PrefabUtility.LoadPrefabContents(FlowPath);
        try
        {
            Transform create = prefab.transform.Find("UI_CreateRoom");
            Transform list = prefab.transform.Find("UI_RoomJoin");
            Transform modal = prefab.transform.Find("UI_RoomPasswordModal");

            Assert.That(create, Is.Not.Null);
            Assert.That(list, Is.Not.Null);
            Assert.That(modal, Is.Not.Null);
            Assert.That(create.gameObject.activeSelf, Is.False);
            Assert.That(list.gameObject.activeSelf, Is.False);
            Assert.That(modal.gameObject.activeSelf, Is.False);

            TMP_Text[] texts = prefab.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(texts.All(text => text.font == font), Is.True);
            Assert.That(texts.All(text => text.fontSharedMaterial == font.material), Is.True);

            RectTransform createWindow =
                (RectTransform)create.Find("CreateWindow");
            Assert.That(createWindow.anchorMin, Is.EqualTo(new Vector2(0.425f, 0.06f)));
            Assert.That(createWindow.anchorMax, Is.EqualTo(new Vector2(0.975f, 0.94f)));

            Transform back = create.Find("CreateWindow/Content/CreateBackButton");
            Assert.That(back, Is.Not.Null);
            Assert.That(back.gameObject.activeSelf, Is.True);
            Assert.That(back.Find("CreateBackLabel").GetComponent<TMP_Text>().text,
                Is.EqualTo("뒤로 가기"));

            UI_CreateRoom createView = create.GetComponent<UI_CreateRoom>();
            bool escapeRequestedBack = false;
            createView.BackRequested += () => escapeRequestedBack = true;
            createView.OnEscape();
            Assert.That(escapeRequestedBack, Is.True);

            AssertSelectorArrowsAreLargeAndAligned(create,
                "CreateWindow/Content/RoundFieldLabelSlot/RoundSelector");
            AssertSelectorArrowsAreLargeAndAligned(create,
                "CreateWindow/Content/VisibilityFieldLabelSlot/VisibilitySelector");

            RectTransform roomTitleInput = (RectTransform)create.Find(
                "CreateWindow/Content/RoomNameFieldLabelSlot/RoomTitleInput");
            RectTransform passwordInput = (RectTransform)create.Find(
                "CreateWindow/Content/PasswordFieldLabelSlot/CreatePasswordInput");
            Assert.That(roomTitleInput.anchorMax.x, Is.EqualTo(0.94f));
            Assert.That(passwordInput.anchorMax.x, Is.EqualTo(0.94f));

            Color dim = modal.GetComponent<Image>().color;
            Assert.That(dim.r, Is.EqualTo(74f / 255f).Within(0.001f));
            Assert.That(dim.g, Is.EqualTo(70f / 255f).Within(0.001f));
            Assert.That(dim.b, Is.EqualTo(64f / 255f).Within(0.001f));
            Assert.That(dim.a, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(modal.GetComponent<Image>().raycastTarget, Is.True);

            RectTransform modalWindow =
                (RectTransform)modal.Find("PasswordWindow");
            Assert.That(modalWindow.anchorMax.x - modalWindow.anchorMin.x,
                Is.EqualTo(0.432f).Within(0.001f));
            Assert.That(modalWindow.anchorMax.y - modalWindow.anchorMin.y,
                Is.EqualTo(0.528f).Within(0.001f));

            Transform tableHeader = list.Find("RoomListWindow/Content/ColumnHeader");
            Assert.That(tableHeader, Is.Not.Null);
            Assert.That(tableHeader.Cast<Transform>().Count(t =>
                t.name.StartsWith("GridLine")), Is.EqualTo(6));

            TextMeshProUGUI count = list.Find("RoomListWindow/Content/RoomCountLabel")
                .GetComponent<TextMeshProUGUI>();
            Assert.That(count.text, Is.Empty);
            Assert.That(count.rectTransform.anchorMin,
                Is.EqualTo(new Vector2(0f, 0.02f)));
            Assert.That(count.rectTransform.anchorMax,
                Is.EqualTo(new Vector2(0.965f, 0.608f)));
            Assert.That(count.fontSize, Is.EqualTo(42f));
            Assert.That(count.alignment, Is.EqualTo(TextAlignmentOptions.Center));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }
    }

    [Test]
    public void PasswordInputValidation_AllowsOnlyAsciiLettersAndDigits()
    {
        Assert.That(RoomPasswordValidator.ValidateInputCharacter(string.Empty, 0, 'A'),
            Is.EqualTo('A'));
        Assert.That(RoomPasswordValidator.ValidateInputCharacter(string.Empty, 0, 'z'),
            Is.EqualTo('z'));
        Assert.That(RoomPasswordValidator.ValidateInputCharacter(string.Empty, 0, '7'),
            Is.EqualTo('7'));
        Assert.That(RoomPasswordValidator.ValidateInputCharacter(string.Empty, 0, '한'),
            Is.EqualTo('\0'));
        Assert.That(RoomPasswordValidator.ValidateInputCharacter(string.Empty, 0, 'ㅎ'),
            Is.EqualTo('\0'));
        Assert.That(RoomPasswordValidator.ValidateInputCharacter(string.Empty, 0, ' '),
            Is.EqualTo('\0'));
    }

    [Test]
    public void RowPrefab_UsesFiveColumnGridAndLargeStatusPill()
    {
        GameObject prefab = PrefabUtility.LoadPrefabContents(RowPath);
        try
        {
            LayoutElement layout = prefab.GetComponent<LayoutElement>();
            Assert.That(layout.preferredHeight, Is.EqualTo(82f));
            Assert.That(prefab.transform.Cast<Transform>().Count(t =>
                t.name.StartsWith("GridLine")), Is.EqualTo(5));

            RectTransform lockCell = (RectTransform)prefab.transform.Find("LockCell");
            RectTransform lockIcon = (RectTransform)lockCell.Find("LockIcon");
            Assert.That(lockIcon.anchorMin, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(lockIcon.anchorMax, Is.EqualTo(new Vector2(0.5f, 0.5f)));

            RectTransform chip =
                (RectTransform)prefab.transform.Find("StatusCell/StateChip");
            Assert.That(chip.anchorMin, Is.EqualTo(new Vector2(0.05f, 0.14f)));
            Assert.That(chip.anchorMax, Is.EqualTo(new Vector2(0.95f, 0.86f)));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }
    }

    private static void AssertSelectorArrowsAreLargeAndAligned(
        Transform create, string selectorPath)
    {
        Transform selector = create.Find(selectorPath);
        Assert.That(selector, Is.Not.Null, selectorPath);

        RectTransform previous =
            (RectTransform)selector.Find("PreviousButton");
        RectTransform next =
            (RectTransform)selector.Find("NextButton");

        Assert.That(previous.sizeDelta, Is.EqualTo(new Vector2(42f, 42f)));
        Assert.That(next.sizeDelta, Is.EqualTo(new Vector2(42f, 42f)));
        Assert.That(previous.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
        Assert.That(next.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
        Assert.That(previous.anchoredPosition, Is.EqualTo(new Vector2(34f, 0f)));
        Assert.That(next.anchoredPosition, Is.EqualTo(new Vector2(-34f, 0f)));
    }
}
