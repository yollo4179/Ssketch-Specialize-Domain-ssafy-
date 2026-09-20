using System;
using NUnit.Framework;

public sealed class UdpSnapshotPumpDiagnosticsTests
{
    [Test]
    public void UDP_snapshot_진단은_소켓수신과_메인스레드대기를_분리한다()
    {
        DateTimeOffset origin = new DateTimeOffset(
            2026, 9, 18, 0, 0, 0, TimeSpan.Zero);
        UdpSnapshotPumpDiagnostics diagnostics =
            new UdpSnapshotPumpDiagnostics(0f, 0);

        diagnostics.ObserveSnapshot(
            origin,
            origin.AddMilliseconds(5),
            0.01f);
        diagnostics.ObserveSnapshot(
            origin.AddMilliseconds(33),
            origin.AddMilliseconds(48),
            0.05f);
        diagnostics.ObservePump(
            snapshotPackets: 2,
            queueDepthAtStart: 7,
            frameMilliseconds: 40f);

        Assert.IsTrue(diagnostics.TryFlush(1.01f, 61, out UdpSnapshotPumpMetrics metrics));
        Assert.AreEqual(2, metrics.Packets);
        Assert.AreEqual(33f, metrics.SocketIntervalAverageMilliseconds, 0.001f);
        Assert.AreEqual(40f, metrics.PumpIntervalAverageMilliseconds, 0.001f);
        Assert.AreEqual(10f, metrics.QueueDelayAverageMilliseconds, 0.001f);
        Assert.AreEqual(15f, metrics.QueueDelayMaximumMilliseconds, 0.001f);
        Assert.AreEqual(1, metrics.SamePumpPackets);
        Assert.AreEqual(2, metrics.MaximumPumpBatch);
        Assert.AreEqual(7, metrics.MaximumQueueDepth);
        Assert.AreEqual(40f, metrics.MaximumFrameMilliseconds, 0.001f);

        string line = metrics.ToLogLine(1.01f, 61, true);
        StringAssert.Contains("[rubber-banding][udp-pump]", line);
        StringAssert.Contains("focused=1", line);
        StringAssert.Contains("pumpBatchMax=2", line);
    }
}
