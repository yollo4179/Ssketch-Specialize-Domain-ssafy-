using NUnit.Framework;

public sealed class NetworkDebugTransportTests
{
    private sealed class FormattingProbe
    {
        public int GetterCalls;
        public string Detail
        {
            get
            {
                GetterCalls++;
                return "detail";
            }
        }
    }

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

    [Test]
    public void PlayerInputBatchNotificationIsCategorizedAsPlayerMovement()
    {
        NetworkDebugCategorizer categorizer = new();

        Assert.AreEqual(
            NetworkDebugDomain.PlayerMovement,
            categorizer.GetDomain(PacketId.PlayerInputBatchNotification));
    }

    [Test]
    public void NormalPlayerInputBatchDetailIsSkippedBeforeFormattingByDefault()
    {
        NetworkDebugStream stream = new();
        FormattingProbe payload = new();
        int notifications = 0;
        stream.RecordAdded += _ => notifications++;

        NetworkDebugRecord added = stream.Add(
            NetworkDebugDirection.Receive,
            NetworkDebugTransport.Udp,
            PacketId.PlayerInputBatchNotification,
            1,
            System.Array.Empty<byte>(),
            payload,
            NetworkDebugRecordStatus.Received);

        stream.PumpNotifications();

        Assert.IsNull(added);
        Assert.AreEqual(0, payload.GetterCalls, "상세 포맷터가 opt-in 전에 실행됐다.");
        Assert.AreEqual(0, stream.Count);
        Assert.AreEqual(0, notifications);
    }

    [Test]
    public void PlayerInputBatchDetailOptInBypassesGeneralHighFrequencySwitch()
    {
        NetworkDebugStream stream = new()
        {
            IsHighFrequencyCaptureEnabled = false,
            IsPlayerInputBatchDetailCaptureEnabled = true
        };
        FormattingProbe payload = new();
        int notifications = 0;
        stream.RecordAdded += _ => notifications++;

        NetworkDebugRecord added = stream.Add(
            NetworkDebugDirection.Receive,
            NetworkDebugTransport.Udp,
            PacketId.PlayerInputBatchNotification,
            2,
            System.Array.Empty<byte>(),
            payload,
            NetworkDebugRecordStatus.Received);

        stream.PumpNotifications();

        Assert.IsNotNull(added);
        Assert.AreEqual(NetworkDebugDomain.PlayerMovement, added.Domain);
        Assert.Greater(payload.GetterCalls, 0);
        Assert.AreEqual(1, stream.Count);
        Assert.AreEqual(1, notifications);
    }

    [Test]
    public void PlayerInputBatchFailureIsRecordedWithoutDetailOptIn()
    {
        NetworkDebugStream stream = new()
        {
            IsHighFrequencyCaptureEnabled = false,
            IsPlayerInputBatchDetailCaptureEnabled = false
        };

        NetworkDebugRecord added = stream.Add(
            NetworkDebugDirection.Receive,
            NetworkDebugTransport.Udp,
            PacketId.PlayerInputBatchNotification,
            3,
            System.Array.Empty<byte>(),
            null,
            NetworkDebugRecordStatus.DeserializationFailed,
            "invalid input batch");

        Assert.IsNotNull(added);
        Assert.AreEqual(NetworkDebugDomain.PlayerMovement, added.Domain);
        Assert.AreEqual(NetworkDebugRecordStatus.DeserializationFailed, added.Status);
        Assert.AreEqual(1, stream.Count);
    }

    [Test]
    public void GlobalCaptureOffStillSuppressesPlayerInputBatchFailures()
    {
        NetworkDebugStream stream = new() { IsCaptureEnabled = false };

        NetworkDebugRecord added = stream.Add(
            NetworkDebugDirection.Receive,
            NetworkDebugTransport.Udp,
            PacketId.PlayerInputBatchNotification,
            4,
            System.Array.Empty<byte>(),
            null,
            NetworkDebugRecordStatus.DeserializationFailed,
            "invalid input batch");

        Assert.IsNull(added);
        Assert.AreEqual(0, stream.Count);
    }
}
