using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class SkinChangePadTests
{
    private GameObject _padObject;
    private GameObject _localPlayer;

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_padObject);
        Object.DestroyImmediate(_localPlayer);
    }

    [Test]
    // 스킨 전환 키는 Q(이전) / E(다음)입니다(SkinChangePad.PromptText, cb85d510).
    public void QEKeys_OnlyRequestSkinStepWhileLocalPlayerOverlaps()
    {
        var requests = new List<int>();
        Key pressedKey = Key.None;
        SkinChangePad pad = CreatePad(
            requests,
            key => key == pressedKey ? eKeyState.Down : eKeyState.None,
            Vector3.right * 5f);

        pressedKey = Key.E;
        Tick(pad);
        Assert.IsEmpty(requests);

        _localPlayer.transform.position = Vector3.zero;
        Tick(pad);
        CollectionAssert.AreEqual(new[] { 1 }, requests);

        pressedKey = Key.Q;
        Tick(pad);
        CollectionAssert.AreEqual(new[] { 1, -1 }, requests);

        _localPlayer.transform.position = Vector3.right * 5f;
        Tick(pad);
        CollectionAssert.AreEqual(new[] { 1, -1 }, requests);
    }

    [Test]
    public void HeldKey_DoesNotRepeatWithoutNewDownState()
    {
        var requests = new List<int>();
        eKeyState state = eKeyState.Down;
        SkinChangePad pad = CreatePad(
            requests,
            key => key == Key.E ? state : eKeyState.None,
            Vector3.zero);

        Tick(pad);
        state = eKeyState.Pressing;
        Tick(pad);

        CollectionAssert.AreEqual(new[] { 1 }, requests);
    }

    private SkinChangePad CreatePad(
        List<int> requests,
        System.Func<Key, eKeyState> getKeyState,
        Vector3 localPlayerPosition)
    {
        _padObject = new GameObject("SkinChangePad");
        BoxCollider trigger = _padObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(2.5f, 1.8f, 2.5f);
        trigger.center = Vector3.up * .9f;

        _localPlayer = new GameObject("LocalPlayer");
        _localPlayer.transform.position = localPlayerPosition;
        BoxCollider playerCollider = _localPlayer.AddComponent<BoxCollider>();
        playerCollider.size = new Vector3(.6f, 1.65f, .6f);
        playerCollider.center = Vector3.up * .825f;

        SkinChangePad pad = _padObject.AddComponent<SkinChangePad>();
        pad.Configure(
            _localPlayer.transform,
            direction => { requests.Add(direction); return true; },
            getKeyState,
            null);
        return pad;
    }

    private static void Tick(SkinChangePad pad)
    {
        Physics.SyncTransforms();
        // SendMessage("Update") 는 에디트 모드에서 'ShouldRunBehaviour()' 단언 로그를 남겨
        // 테스트가 실패로 잡힙니다. 옆 테스트들처럼 Update 를 직접 부릅니다.
        typeof(SkinChangePad)
            .GetMethod("Update", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic)
            .Invoke(pad, null);
    }
}
