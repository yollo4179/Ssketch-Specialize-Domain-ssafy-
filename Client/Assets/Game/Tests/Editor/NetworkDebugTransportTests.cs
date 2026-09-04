using NUnit.Framework;

public sealed class NetworkDebugTransportTests
{
    [Test]
    public void AddedRecordPreservesUdpTransportAcrossStatusUpdate()
    {
        NetworkDebugStream stream = new();
        NetworkDebugRecord added = stream.Add(
            NetworkDebugDirection.Send,
            NetworkDebugTransport.Udp,
            PacketId.LoginRequest,
            7,
            System.Array.Empty<byte>(),
            new LoginRequest("tester"),
            NetworkDebugRecordStatus.SendPending);

        Assert.AreEqual(NetworkDebugTransport.Udp, added.Transport);

        stream.UpdateStatus(added.RecordId, NetworkDebugRecordStatus.Sent);
        NetworkDebugRecord updated = stream.GetSnapshot()[0];
        Assert.AreEqual(NetworkDebugTransport.Udp, updated.Transport);
        Assert.AreEqual(NetworkDebugRecordStatus.Sent, updated.Status);
    }
}
