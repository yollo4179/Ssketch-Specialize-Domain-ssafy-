using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class RoomLeavePadTests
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
    public void QKey_RequestsLeaveOnlyWhileLocalPlayerOverlaps()
    {
        _padObject = new GameObject("RoomLeavePad");
        BoxCollider trigger = _padObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(2.5f, 1.8f, 2.5f);
        trigger.center = Vector3.up * .9f;

        _localPlayer = new GameObject("LocalPlayer");
        _localPlayer.transform.position = Vector3.right * 5f;
        BoxCollider playerCollider = _localPlayer.AddComponent<BoxCollider>();
        playerCollider.size = new Vector3(.6f, 1.65f, .6f);
        playerCollider.center = Vector3.up * .825f;

        int leaveRequests = 0;
        eKeyState qState = eKeyState.Down;
        RoomLeavePad pad = _padObject.AddComponent<RoomLeavePad>();
        pad.Configure(
            _localPlayer.transform,
            () => { leaveRequests++; return true; },
            key => key == Key.Q ? qState : eKeyState.None,
            null);

        Tick(pad);
        Assert.That(leaveRequests, Is.Zero);

        _localPlayer.transform.position = Vector3.zero;
        Tick(pad);
        Assert.That(leaveRequests, Is.EqualTo(1));

        qState = eKeyState.Pressing;
        Tick(pad);
        Assert.That(leaveRequests, Is.EqualTo(1));

        _localPlayer.transform.position = Vector3.right * 5f;
        qState = eKeyState.Down;
        Tick(pad);
        Assert.That(leaveRequests, Is.EqualTo(1));
    }

    private static void Tick(RoomLeavePad pad)
    {
        Physics.SyncTransforms();
        pad.SendMessage("Update");
    }
}
