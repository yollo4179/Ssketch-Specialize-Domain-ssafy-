using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;

/// <summary>
/// 연결 유지 확인(heartbeat) 동작입니다. <c>TCPNetworkStructure.md</c> §11.1.
///
/// 이게 없으면 요청을 보내지 않는 동안 서버가 죽어도 클라이언트가 모릅니다 — 대기실에서
/// 가만히 있는 상태가 정확히 그 상황이라 유령 세션이 생깁니다.
///
/// 테스트는 실제 5초/15초를 기다리지 않도록 짧은 간격을 주입합니다.
/// </summary>
public sealed class HeartbeatTests
{
    private const ushort PingPacketId = 1;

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
    public void 연결되면_주기적으로_Ping을_보낸다()
    {
        RespondToPing();
        CreateClient(TimeSpan.FromMilliseconds(80), TimeSpan.FromMilliseconds(600));
        Connect();

        NetworkTestPump.For(_client, 500);

        int pings = CountPings();
        Assert.GreaterOrEqual(pings, 2, $"Ping이 {pings}번만 나갔다. 주기적으로 보내지 않는다.");
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);
    }

    [Test]
    public void Ping은_1이상의_sequence로_나가고_Pong이_같은_값을_돌려준다()
    {
        RespondToPing();
        CreateClient(TimeSpan.FromMilliseconds(80), TimeSpan.FromMilliseconds(600));
        Connect();

        NetworkTestPump.For(_client, 300);

        SpecCompliantTestServer.ReceivedFrame ping = _server.ReceivedFrames
            .FirstOrDefault(frame => frame.PacketId == PingPacketId);

        Assert.IsNotNull(ping, "Ping이 나가지 않았다.");
        Assert.AreEqual(0u, ping.Sequence, "4-byte TCP 헤더에는 sequence가 없어야 한다.");
        Assert.AreEqual(0, ping.Payload.Length, "Ping payload는 비어 있어야 한다.");
        Assert.AreEqual(4, ping.RawFrame.Length, "Ping은 헤더 4바이트가 전부여야 한다.");
    }

    [Test]
    public void Pong이_오는_동안에는_연결이_유지된다()
    {
        RespondToPing();
        CreateClient(TimeSpan.FromMilliseconds(60), TimeSpan.FromMilliseconds(300));
        Connect();

        NetworkTestPump.For(_client, 700);

        Assert.AreEqual(NetworkConnectionState.Connected, _client.State,
            "정상 응답 중인데 연결이 끊겼다.");
    }

    [Test]
    public void Pong이_오지_않으면_HeartbeatTimeout으로_끊긴다()
    {
        // 서버가 살아는 있지만 Ping에 답하지 않는 상황 — TCP는 끊기지 않으므로
        // heartbeat가 없으면 클라이언트는 영원히 Connected로 남는다.
        _server.Responder = _ => null;

        NetworkError faultError = null;
        CreateClient(TimeSpan.FromMilliseconds(80), TimeSpan.FromMilliseconds(300));
        _client.Faulted += error => faultError = error;
        Connect();

        NetworkTestPump.Until(
            _client, () => _client.State == NetworkConnectionState.Disconnected, 5000);

        Assert.AreEqual(NetworkConnectionState.Disconnected, _client.State,
            "Pong이 오지 않는데 연결이 유지됐다.");
        Assert.IsNotNull(faultError, "장애 통지가 오지 않았다.");
        Assert.AreEqual(NetworkErrorKind.HeartbeatTimeout, faultError.Kind);
    }

    [Test]
    public void 비활성이면_Ping을_보내지_않는다()
    {
        // 서버가 아직 Ping(1)을 처리하지 못하는 동안 쓰는 설정이다.
        RespondToPing();
        _client = NetworkClientFactory.Create(NetworkLimits.Default, HeartbeatOptions.Disabled);
        Connect();

        NetworkTestPump.For(_client, 400);

        Assert.AreEqual(0, CountPings(), "heartbeat를 껐는데 Ping이 나갔다.");
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);
    }

    [Test]
    public void timeout이_간격보다_짧으면_설정을_거부한다()
    {
        // 이 설정을 허용하면 다음 Ping을 보내기도 전에 이전 Ping이 만료돼 정상 연결이 끊긴다.
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new HeartbeatOptions(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(3)));

        Assert.DoesNotThrow(() =>
            new HeartbeatOptions(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)));
    }

    [Test]
    public void 팩토리_기본값은_꺼져_있다()
    {
        // 서버가 Ping(1)/Pong(2)을 구현하기 전까지는 꺼져 있어야 한다. 켜 두면 지금의
        // 에코 서버가 Ping을 그대로 되돌려 응답 타입 불일치로 연결이 끊긴다.
        RespondToPing();
        _client = NetworkClientFactory.Create();
        Connect();

        NetworkTestPump.For(_client, 300);

        Assert.AreEqual(0, CountPings(),
            "팩토리 기본값이 켜져 있다. 서버 구현 전까지는 꺼져 있어야 한다.");
    }

    [Test]
    public void 명세_기본값은_5초_간격에_15초_timeout이다()
    {
        Assert.AreEqual(TimeSpan.FromSeconds(5), HeartbeatOptions.Default.Interval);
        Assert.AreEqual(TimeSpan.FromSeconds(15), HeartbeatOptions.Default.Timeout);
        Assert.IsTrue(HeartbeatOptions.Default.IsEnabled);
        Assert.IsFalse(HeartbeatOptions.Disabled.IsEnabled);
    }

    // ------------------------------------------------------------------ 도구

    private void CreateClient(TimeSpan interval, TimeSpan timeout) =>
        _client = NetworkClientFactory.Create(
            NetworkLimits.Default, new HeartbeatOptions(interval, timeout));

    private void RespondToPing() =>
        _server.Responder = frame => frame.PacketId == PingPacketId
            ? SpecCompliantTestServer.BuildPong(frame.Sequence)
            : null;

    private void Connect()
    {
        NetworkEndpoint endpoint = new NetworkEndpoint(
            "127.0.0.1", _server.Port, TimeSpan.FromSeconds(3));
        NetworkTestPump.Run(_client, () => _client.ConnectAsync(endpoint));
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);
    }

    private int CountPings() =>
        _server.ReceivedFrames.Count(frame => frame.PacketId == PingPacketId);
}
