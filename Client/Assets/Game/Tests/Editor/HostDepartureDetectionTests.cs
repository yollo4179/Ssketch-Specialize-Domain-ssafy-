using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class HostDepartureDetectionTests
{
    private static readonly MethodInfo DetectMethod = typeof(InGameMenuController).GetMethod(
        "IsHostDepartureForGuest",
        BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly MethodInfo ResultPolicyMethod = typeof(InGamePhaseCoordinator).GetMethod(
        "ShouldApplyLoopEndToResults",
        BindingFlags.Static | BindingFlags.NonPublic);

    [TestCase(LeaveReasonCode.SelfLeave)]
    [TestCase(LeaveReasonCode.Disconnected)]
    public void HostDeparture_IsDetectedForGuest(LeaveReasonCode reason)
    {
        RoomSnapshot snapshot = Snapshot(hostPlayerId: 10UL);

        bool detected = Detect(snapshot, new PlayerLeft(10UL, reason), localPlayerId: 20UL);

        Assert.IsTrue(detected);
    }

    [Test]
    public void GuestDeparture_IsNotDetectedAsHostDeparture()
    {
        RoomSnapshot snapshot = Snapshot(hostPlayerId: 10UL);

        bool detected = Detect(snapshot,
            new PlayerLeft(30UL, LeaveReasonCode.Disconnected), localPlayerId: 20UL);

        Assert.IsFalse(detected);
    }

    [TestCase(RoomState.Waiting)]
    [TestCase(RoomState.Loading)]
    public void HostDeparture_OutsidePlaying_DoesNotTriggerPopup(RoomState state)
    {
        RoomSnapshot snapshot = Snapshot(hostPlayerId: 10UL, state: state);

        bool detected = Detect(snapshot,
            new PlayerLeft(10UL, LeaveReasonCode.Disconnected), localPlayerId: 20UL);

        Assert.IsFalse(detected);
    }

    [Test]
    public void LocalHostDeparture_IsNotShownToDepartingHost()
    {
        RoomSnapshot snapshot = Snapshot(hostPlayerId: 10UL);

        bool detected = Detect(snapshot,
            new PlayerLeft(10UL, LeaveReasonCode.SelfLeave), localPlayerId: 10UL);

        Assert.IsFalse(detected);
    }

    [Test]
    public void HostMigrationEvent_DoesNotTriggerDeparturePopup()
    {
        RoomSnapshot snapshot = Snapshot(hostPlayerId: 20UL);

        bool detected = Detect(snapshot, new HostChanged(20UL), localPlayerId: 20UL);

        Assert.IsFalse(detected);
    }

    [Test]
    public void HostLeft_DoesNotEnterResultsFlow()
    {
        Assert.IsFalse(ShouldApplyToResults(GameLoopEndReason.HostLeft));
    }

    [TestCase(GameLoopEndReason.Completed)]
    [TestCase(GameLoopEndReason.HostStalled)]
    [TestCase(GameLoopEndReason.ServerError)]
    [TestCase(GameLoopEndReason.Aborted)]
    public void OtherLoopEndReasons_KeepExistingResultsFlow(GameLoopEndReason reason)
    {
        Assert.IsTrue(ShouldApplyToResults(reason));
    }

    [Test]
    public void HostDepartureReturn_LoadsStartWithoutLoadingScene()
    {
        var loader = new RecordingSceneLoader();
        var flow = new SceneFlowManager(loader);

        flow.LoadDirect(eSceneId.Start);

        Assert.AreEqual("StartScene", loader.LoadedScene);
        Assert.IsFalse(flow.IsTransitioning);
    }

    private static bool Detect(RoomSnapshot snapshot, RoomChange change, ulong localPlayerId)
    {
        Assert.NotNull(DetectMethod, "호스트 이탈 판정 메서드를 찾지 못했습니다.");
        return (bool)DetectMethod.Invoke(null, new object[] { snapshot, change, localPlayerId });
    }

    private static bool ShouldApplyToResults(GameLoopEndReason reason)
    {
        Assert.NotNull(ResultPolicyMethod, "게임 종료 표시 정책 메서드를 찾지 못했습니다.");
        return (bool)ResultPolicyMethod.Invoke(null, new object[] { reason });
    }

    private static RoomSnapshot Snapshot(
        ulong hostPlayerId, RoomState state = RoomState.Playing)
    {
        var players = new List<RoomPlayer>
        {
            new RoomPlayer(20UL, 2, "게스트 A", false, 0),
            new RoomPlayer(30UL, 3, "게스트 B", false, 0)
        };
        return new RoomSnapshot(1UL, hostPlayerId, 4, state,
            3, false, "테스트 방", players.AsReadOnly());
    }

    private sealed class RecordingSceneLoader : ISceneLoader
    {
        public string LoadedScene { get; private set; }

        public void Load(string sceneName) => LoadedScene = sceneName;
        public AsyncOperation LoadAsync(string sceneName) => null;
    }
}
