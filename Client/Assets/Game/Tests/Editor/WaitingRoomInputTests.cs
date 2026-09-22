using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class WaitingRoomInputTests
{
    private static readonly MethodInfo ApplyPlayerListCursorState =
        typeof(WaitingRoomEntryPoint).GetMethod(
            "ApplyPlayerListCursorState",
            BindingFlags.Static | BindingFlags.NonPublic);

    private static readonly FieldInfo RawUiBlocking =
        typeof(PlayerActionGate).GetField(
            "_isUIBlocking",
            BindingFlags.Static | BindingFlags.NonPublic);

    private bool _previousUiBlocking;
    private bool _previousSuppressCursorLock;
    private CursorLockMode _previousCursorLockMode;
    private bool _previousCursorVisible;

    [SetUp]
    public void SetUp()
    {
        Assert.That(ApplyPlayerListCursorState, Is.Not.Null);
        Assert.That(RawUiBlocking, Is.Not.Null);

        _previousUiBlocking = (bool)RawUiBlocking.GetValue(null);
        _previousSuppressCursorLock = PlayerCameraController.SuppressCursorLock;
        _previousCursorLockMode = Cursor.lockState;
        _previousCursorVisible = Cursor.visible;
    }

    [TearDown]
    public void TearDown()
    {
        RawUiBlocking.SetValue(null, _previousUiBlocking);
        PlayerCameraController.SuppressCursorLock = _previousSuppressCursorLock;
        Cursor.lockState = _previousCursorLockMode;
        Cursor.visible = _previousCursorVisible;
    }

    [Test]
    public void ExpandedPlayerList_ReleasesCursorWithoutBlockingConfiguredCommands()
    {
        RawUiBlocking.SetValue(null, false);

        ApplyPlayerListCursorState.Invoke(null, new object[] { true });

        Assert.That((bool)RawUiBlocking.GetValue(null), Is.False);
        Assert.That(PlayerCameraController.SuppressCursorLock, Is.True);
    }

    [Test]
    public void CollapsedPlayerList_DoesNotClearAnotherUiInputBlock()
    {
        RawUiBlocking.SetValue(null, true);

        ApplyPlayerListCursorState.Invoke(null, new object[] { false });

        Assert.That((bool)RawUiBlocking.GetValue(null), Is.True);
        Assert.That(PlayerCameraController.SuppressCursorLock, Is.False);
    }
}
