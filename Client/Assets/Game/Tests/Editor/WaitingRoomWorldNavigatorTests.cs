using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

public sealed class WaitingRoomWorldNavigatorTests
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
    public void ReadyPad_Attach_UsesReadyTextureWithoutCreatingDuplicates()
    {
        ReadyPad pad = CreateReadyPad(Vector3.right * 5f);

        WaitingRoomWorldNavigator first =
            WaitingRoomWorldNavigator.AttachToReadyPad(pad);
        WaitingRoomWorldNavigator second =
            WaitingRoomWorldNavigator.AttachToReadyPad(pad);

        Assert.That(second, Is.SameAs(first));
        Assert.That(
            _padObject.GetComponents<WaitingRoomWorldNavigator>(),
            Has.Length.EqualTo(1));
        Assert.That(first.Image, Is.Not.Null);
        Assert.That(first.Image.texture, Is.Not.Null);
        Assert.That(first.Image.texture.name, Is.EqualTo("UI_World_Ready_Zone"));
        Assert.That(first.Image.material, Is.Not.Null);
        Assert.That(
            first.Image.material.shader.name,
            Is.EqualTo("SSketch/UI/WaitingRoomWorldNavigatorGlow"));
        Assert.That(first.Image.material.GetColor("_GlowColor").r, Is.GreaterThan(1f));
        Assert.That(first.CanvasGroup.blocksRaycasts, Is.False);
        Assert.That(first.CanvasGroup.interactable, Is.False);
    }

    [Test]
    public void PadOverlap_FadesAlphaOutAndBackInWithoutChangingScale()
    {
        ReadyPad pad = CreateReadyPad(Vector3.right * 5f);
        WaitingRoomWorldNavigator navigator =
            WaitingRoomWorldNavigator.AttachToReadyPad(pad);
        Transform visual = _padObject.transform.Find("WorldNavigatorVisual");
        Vector3 initialScale = visual.localScale;

        _localPlayer.transform.position = Vector3.zero;
        Tick(pad);
        InvokeFade(navigator, shouldHide: true, deltaTime: .4f);
        Assert.That(navigator.CanvasGroup.alpha, Is.Zero.Within(.001f));
        Assert.That(visual.localScale, Is.EqualTo(initialScale));

        _localPlayer.transform.position = Vector3.right * 5f;
        Tick(pad);
        // 페이드 인도 0.4초입니다(WaitingRoomWorldNavigator.FadeInDuration). 0.3초면 0.75 에 머뭅니다.
        InvokeFade(navigator, shouldHide: false, deltaTime: .4f);
        Assert.That(navigator.CanvasGroup.alpha, Is.EqualTo(1f).Within(.001f));
        Assert.That(visual.localScale, Is.EqualTo(initialScale));
    }

    [Test]
    public void BillboardRotation_KeepsPitchAndRollLevel()
    {
        ReadyPad pad = CreateReadyPad(Vector3.right * 5f);
        WaitingRoomWorldNavigator navigator =
            WaitingRoomWorldNavigator.AttachToReadyPad(pad);
        Transform visual = _padObject.transform.Find("WorldNavigatorVisual");
        visual.position = Vector3.up * 3.4f;
        Vector3 cameraPosition = new(8f, 12f, -5f);

        typeof(WaitingRoomWorldNavigator)
            .GetMethod("FaceCameraHorizontally", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(navigator, new object[] { cameraPosition });

        Vector3 expectedForward = visual.position - cameraPosition;
        expectedForward.y = 0f;
        Assert.That(Vector3.Dot(visual.forward, expectedForward.normalized), Is.GreaterThan(.999f));
        Assert.That(Mathf.Abs(visual.forward.y), Is.LessThan(.001f));
        Assert.That(Mathf.Abs(visual.right.y), Is.LessThan(.001f));
    }

    private ReadyPad CreateReadyPad(Vector3 localPlayerPosition)
    {
        _padObject = new GameObject("ReadyPad");
        BoxCollider trigger = _padObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(2.5f, 1.8f, 2.5f);
        trigger.center = Vector3.up * .9f;

        _localPlayer = new GameObject("LocalPlayer");
        _localPlayer.transform.position = localPlayerPosition;
        BoxCollider playerCollider = _localPlayer.AddComponent<BoxCollider>();
        playerCollider.size = new Vector3(.6f, 1.65f, .6f);
        playerCollider.center = Vector3.up * .825f;

        ReadyPad pad = _padObject.AddComponent<ReadyPad>();
        pad.Configure(
            _localPlayer.transform,
            (_, _) => Task.FromResult(new RoomCommandResult(PacketResultCode.Success)),
            () => true,
            initialReady: false);
        return pad;
    }

    private static void Tick(ReadyPad pad)
    {
        Physics.SyncTransforms();
        typeof(ReadyPad)
            .GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(pad, null);
    }

    private static void InvokeFade(
        WaitingRoomWorldNavigator navigator,
        bool shouldHide,
        float deltaTime)
    {
        typeof(WaitingRoomWorldNavigator)
            .GetMethod("UpdateFade", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(navigator, new object[] { shouldHide, deltaTime });
    }
}
