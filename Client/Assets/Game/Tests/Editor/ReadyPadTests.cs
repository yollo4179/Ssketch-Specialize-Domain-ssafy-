using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ReadyPadTests
{
    private GameObject _padObject;
    private GameObject _localPlayer;
    private GameObject _otherPlayer;

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_padObject);
        Object.DestroyImmediate(_localPlayer);
        Object.DestroyImmediate(_otherPlayer);
    }

    [Test]
    public void LocalPlayer_OverlapChange_TogglesReady()
    {
        var requests = new List<bool>();
        ReadyPad pad = CreatePad(requests, localPlayerPosition: Vector3.right * 5f);

        Tick(pad);
        Assert.IsEmpty(requests);

        _localPlayer.transform.position = Vector3.zero;
        Tick(pad);
        CollectionAssert.AreEqual(new[] { true }, requests);

        _localPlayer.transform.position = Vector3.right * 5f;
        Tick(pad);
        CollectionAssert.AreEqual(new[] { true, false }, requests);
    }

    [Test]
    public void RemotePlayer_DoesNotChangeReady()
    {
        var requests = new List<bool>();
        ReadyPad pad = CreatePad(requests, localPlayerPosition: Vector3.right * 5f);
        _otherPlayer.transform.position = Vector3.zero;
        _otherPlayer.AddComponent<BoxCollider>();

        Tick(pad);

        Assert.IsEmpty(requests);
    }

    [Test]
    public void IneligiblePlayer_DoesNotChangeReady()
    {
        var requests = new List<bool>();
        ReadyPad pad = CreatePad(requests, canSetReady: false);

        Tick(pad);

        Assert.IsEmpty(requests);
    }

    [Test]
    public void Host_EKeyInsidePad_UsesGameStartCallback()
    {
        _padObject = new GameObject("StartPad");
        BoxCollider trigger = _padObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(2.5f, 1.8f, 2.5f);
        trigger.center = Vector3.up * .9f;

        _localPlayer = new GameObject("LocalHost");
        _localPlayer.transform.position = Vector3.right * 5f;
        BoxCollider playerCollider = _localPlayer.AddComponent<BoxCollider>();
        playerCollider.size = new Vector3(.6f, 1.65f, .6f);
        playerCollider.center = Vector3.up * .825f;
        _otherPlayer = new GameObject("RemotePlayer");

        int startRequests = 0;
        eKeyState eState = eKeyState.Down;
        ReadyPad pad = _padObject.AddComponent<ReadyPad>();
        pad.ConfigureStartPad(
            _localPlayer.transform,
            () => { startRequests++; return true; },
            key => key == Key.E ? eState : eKeyState.None,
            null);

        Tick(pad);
        Assert.That(startRequests, Is.Zero);

        _localPlayer.transform.position = Vector3.zero;
        Tick(pad);
        Assert.That(startRequests, Is.EqualTo(1));

        eState = eKeyState.Pressing;
        Tick(pad);
        Assert.That(startRequests, Is.EqualTo(1));
    }

    [Test]
    public void GuestPad_ReconfiguredAsHost_UsesGameStartCallback()
    {
        var readyRequests = new List<bool>();
        ReadyPad pad = CreatePad(readyRequests, localPlayerPosition: Vector3.right * 5f);
        int startRequests = 0;

        pad.ConfigureStartPad(
            _localPlayer.transform,
            () => { startRequests++; return true; },
            key => key == Key.E ? eKeyState.Down : eKeyState.None,
            null);

        _localPlayer.transform.position = Vector3.zero;
        Tick(pad);

        Assert.IsEmpty(readyRequests);
        Assert.That(startRequests, Is.EqualTo(1));
    }

    private ReadyPad CreatePad(
        List<bool> requests,
        bool canSetReady = true,
        Vector3 localPlayerPosition = default)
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

        _otherPlayer = new GameObject("RemotePlayer");
        ReadyPad pad = _padObject.AddComponent<ReadyPad>();
        pad.Configure(
            _localPlayer.transform,
            (ready, _) => Complete(requests, ready),
            () => canSetReady,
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

    private static Task<RoomCommandResult> Complete(List<bool> requests, bool ready)
    {
        requests.Add(ready);
        return Task.FromResult(new RoomCommandResult(PacketResultCode.Success));
    }
}
