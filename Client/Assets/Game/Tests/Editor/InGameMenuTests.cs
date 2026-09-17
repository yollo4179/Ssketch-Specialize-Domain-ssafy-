using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class InGameMenuTests
{
    [Test]
    public void 메뉴를_닫아도_다른_UI의_차단은_유지된다()
    {
        bool previousMenu = PlayerActionGate.IsMenuBlocking;
        bool previousChat = PlayerActionGate.IsChatBlocking;
        bool previousUI = PlayerActionGate.IsUIBlocking;
        try
        {
            PlayerActionGate.IsUIBlocking = true;
            PlayerActionGate.IsMenuBlocking = true;
            PlayerActionGate.IsMenuBlocking = false;
            Assert.IsTrue(PlayerActionGate.IsUIBlocking);
            PlayerActionGate.IsMenuBlocking = true;
            PlayerActionGate.IsUIBlocking = false;
            Assert.IsTrue(PlayerActionGate.IsUIBlocking);
            PlayerActionGate.IsMenuBlocking = false;
            PlayerActionGate.IsChatBlocking = true;
            Assert.IsTrue(PlayerActionGate.IsUIBlocking);
            PlayerActionGate.IsUIBlocking = false;
            Assert.IsTrue(PlayerActionGate.IsUIBlocking);
        }
        finally
        {
            PlayerActionGate.IsMenuBlocking = false;
            PlayerActionGate.IsChatBlocking = false;
            PlayerActionGate.IsUIBlocking = previousUI;
            PlayerActionGate.IsChatBlocking = previousChat;
            PlayerActionGate.IsMenuBlocking = previousMenu;
        }
    }

    [Test]
    public void 메뉴가_열리면_이동과_행동_입력은_중립이다()
    {
        bool previous = PlayerActionGate.IsMenuBlocking;
        GameObject player = new GameObject("MenuInputTest");
        try
        {
            PlayerInputReader reader = player.AddComponent<PlayerInputReader>();
            PlayerActionGate.IsMenuBlocking = true;
            PlayerInputFrame frame = reader.ReadFrame();
            Assert.AreEqual(Vector2.zero, frame.Move);
            Assert.AreEqual(eKeyState.None, frame.GetState(ePlayerInputAction.Jump));
            Assert.AreEqual(eKeyState.None, frame.GetState(ePlayerInputAction.BasicAttack));
            Assert.IsFalse(reader.IsPressed("Aim"));
        }
        finally
        {
            PlayerActionGate.IsMenuBlocking = previous;
            Object.DestroyImmediate(player);
        }
    }

    [Test]
    public void 인게임_메뉴_프리팹의_설정_참조가_유효하다()
    {
        Assert.IsNotNull(Resources.Load<GameObject>("UI_InGameMenuInstaller"),
            "인게임 진입에서 사용하는 Resources 경로로 설치 프리팹이 로드되어야 합니다.");
        GameObject installer = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Game/UI/InGame/Resources/UI_InGameMenuInstaller.prefab");
        Assert.IsNotNull(installer);
        SerializedObject controller = new SerializedObject(installer.GetComponent<InGameMenuController>());
        foreach (string field in new[] { "_menuPrefab", "_settingsPrefab", "_modalPrefab", "_toastPrefab" })
            Assert.IsNotNull(controller.FindProperty(field).objectReferenceValue, field);
    }
}
