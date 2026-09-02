using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;

public sealed class HeartbeatTests
{
    private const ushort HeartbeatRequestId = 902;
    private const ushort HeartbeatResponseId = 903;
    private SpecCompliantTestServer _server;
    private INetworkClient _client;

    [SetUp]
    public void SetUp() => _server = new SpecCompliantTestServer();

    [TearDown]
    public void TearDown()
    {
        if (_client != null)
        {
            NetworkTestPump.Run(_client, () => _client.DisposeAsync().AsTask(), 2000);
            _client = null;
        }
        _server.Dispose();
    }

    [Test]
    public void HeartbeatRequest를_받으면_Pump없이_즉시_Response를_보낸다()
    {
        Connect();
        _server.Push(SpecCompliantTestServer.BuildHeartbeatRequest());

        Assert.IsTrue(_server.WaitForFrames(1), "HeartbeatResponse를 받지 못했다.");
        SpecCompliantTestServer.ReceivedFrame response = _server.ReceivedFrames.Single();
        Assert.AreEqual(HeartbeatResponseId, response.PacketId);
        Assert.AreEqual(0, response.Payload.Length);
        Assert.AreEqual(4, response.RawFrame.Length);
        CollectionAssert.AreEqual(new byte[] { 0x04, 0x00, 0x87, 0x03 }, response.RawFrame);
    }

    [Test]
    public void 여러_Request에는_각각_한번씩_Response한다()
    {
        Connect();
        for (int i = 0; i < 3; i++)
            _server.Push(SpecCompliantTestServer.BuildHeartbeatRequest());

        Assert.IsTrue(_server.WaitForFrames(3));
        Assert.AreEqual(3, _server.ReceivedFrames.Count(f => f.PacketId == HeartbeatResponseId));
    }

    [Test]
    public void Request가_없으면_Response를_자발적으로_보내지_않는다()
    {
        Connect();
        Thread.Sleep(250);
        Assert.AreEqual(0, _server.ReceivedFrames.Count);
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);
    }

    [Test]
    public void HeartbeatRequest는_Gameplay_subscriber에_발행되지_않는다()
    {
        Connect();
        int published = 0;
        using IDisposable subscription =
            _client.Messages.Subscribe<HeartbeatRequest>(_ => published++);

        _server.Push(SpecCompliantTestServer.BuildHeartbeatRequest());
        Assert.IsTrue(_server.WaitForFrames(1));
        NetworkTestPump.For(_client, 100);
        Assert.AreEqual(0, published);
    }

    [Test]
    public void payload가_붙은_Request는_ProtocolViolation으로_연결을_끊는다()
    {
        NetworkError fault = null;
        Connect();
        _client.Faulted += error => fault = error;

        _server.Push(SpecCompliantTestServer.BuildFrame(
            HeartbeatRequestId, 0u, new byte[] { 0x01 }));
        NetworkTestPump.Until(
            _client, () => _client.State == NetworkConnectionState.Disconnected, 3000);

        Assert.IsNotNull(fault);
        Assert.AreEqual(NetworkErrorKind.ProtocolViolation, fault.Kind);
        Assert.AreEqual(0, _server.ReceivedFrames.Count);
    }

    [Test]
    public void Heartbeat는_TCP에만_등록된다()
    {
        MessageRegistry registry = MessageRegistry.CreateDefault();
        Assert.IsTrue(registry.IsAllowed(PacketId.HeartbeatRequest, NetworkMessageTransport.Tcp));
        Assert.IsTrue(registry.IsAllowed(PacketId.HeartbeatResponse, NetworkMessageTransport.Tcp));
        Assert.IsFalse(registry.IsAllowed(PacketId.HeartbeatRequest, NetworkMessageTransport.Udp));
        Assert.IsFalse(registry.IsAllowed(PacketId.HeartbeatResponse, NetworkMessageTransport.Udp));
        Assert.IsFalse(registry.IsRegistered((PacketId)1));
        Assert.IsFalse(registry.IsRegistered((PacketId)2));
    }

    private void Connect()
    {
        _client = NetworkClientFactory.Create();
        NetworkEndpoint endpoint = new NetworkEndpoint(
            "127.0.0.1", _server.Port, TimeSpan.FromSeconds(3));
        NetworkTestPump.Run(_client, () => _client.ConnectAsync(endpoint));
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);
    }
}
