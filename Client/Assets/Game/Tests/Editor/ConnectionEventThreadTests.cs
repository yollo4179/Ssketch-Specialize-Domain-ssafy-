using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;

/// <summary>
/// 연결 상태·오류 통지가 <b>메인 스레드(Pump)에서만</b> 발생하는지 확인합니다.
/// <c>TCPNetworkStructure.md</c> §10.2는 "연결 상태 이벤트 발행"을 Unity 메인 스레드 영역으로
/// 규정합니다.
///
/// 고치기 전에는 <c>ConnectAsync</c>를 부른 스레드에서 그대로 발생했습니다. 앱에서는 UI(메인
/// 스레드)가 부르니 우연히 안전했지만, 백그라운드에서 연결하는 코드가 하나 생기면 핸들러가
/// 백그라운드에서 돌고 거기서 Unity API를 만지는 순간 터집니다. 이 테스트는 그 회귀를 잡습니다.
/// </summary>
public sealed class ConnectionEventThreadTests
{
    private SpecCompliantTestServer _server;
    private INetworkClient _client;
    private int _mainThreadId;

    [SetUp]
    public void SetUp()
    {
        _server = new SpecCompliantTestServer();
        _client = NetworkClientFactory.Create();
        _mainThreadId = Thread.CurrentThread.ManagedThreadId;
    }

    [TearDown]
    public void TearDown()
    {
        NetworkTestPump.Run(_client, () => _client.DisposeAsync().AsTask(), 2000);
        _server.Dispose();
    }

    [Test]
    public void 상태_통지는_Pump를_부른_스레드에서만_발생한다()
    {
        List<int> threadIds = new List<int>();
        List<NetworkConnectionState> states = new List<NetworkConnectionState>();
        _client.StateChanged += state =>
        {
            threadIds.Add(Thread.CurrentThread.ManagedThreadId);
            states.Add(state);
        };

        // 일부러 백그라운드에서 연결한다 — 고치기 전이라면 여기서 핸들러가 풀 스레드에서 돈다.
        Connect();
        NetworkTestPump.Until(_client, () => states.Contains(NetworkConnectionState.Connected), 3000);

        CollectionAssert.Contains(states, NetworkConnectionState.Connecting);
        CollectionAssert.Contains(states, NetworkConnectionState.Connected);
        Assert.IsNotEmpty(threadIds);

        foreach (int id in threadIds)
        {
            Assert.AreEqual(_mainThreadId, id,
                "상태 통지가 Pump를 부른 스레드가 아닌 곳에서 발생했다.");
        }
    }

    [Test]
    public void State_속성은_Pump와_무관하게_즉시_갱신된다()
    {
        // 통지만 지연시키는 것이지 상태 자체를 늦추면 안 된다 —
        // ConnectAsync 직후 State를 읽는 기존 코드가 깨진다.
        Connect();
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);
    }

    [Test]
    public void 연결_실패_통지도_Pump에서_발생한다()
    {
        int faultThreadId = 0;
        NetworkError faultError = null;
        _client.Faulted += error =>
        {
            faultThreadId = Thread.CurrentThread.ManagedThreadId;
            faultError = error;
        };

        // 아무도 듣지 않는 포트로 연결 시도 → 거절된다.
        int deadPort = FindClosedPort();
        NetworkEndpoint endpoint = new NetworkEndpoint("127.0.0.1", deadPort, TimeSpan.FromSeconds(2));

        // Pump를 한 번도 돌리지 않은 채 연결 시도만 끝낸다.
        System.Threading.Tasks.Task<bool> connect = NetworkTestPump.Start(async () =>
        {
            await _client.ConnectAsync(endpoint);
            return true;
        });

        int waited = 0;
        while (!connect.IsCompleted && waited < 6000) { Thread.Sleep(10); waited += 10; }

        Assert.IsTrue(connect.IsCompleted, "연결 시도가 끝나지 않았다.");
        Assert.IsNotNull(connect.Exception, "연결이 거절되지 않았다.");
        Assert.IsNull(faultError, "Pump 전에 Faulted가 발생했다.");

        NetworkTestPump.Until(_client, () => faultError != null, 3000);

        Assert.IsNotNull(faultError, "Faulted 통지가 오지 않았다.");
        Assert.AreEqual(_mainThreadId, faultThreadId);
        Assert.AreEqual(NetworkConnectionState.Disconnected, _client.State);
    }

    [Test]
    public void 서버가_끊으면_상태_통지가_메인_스레드로_온다()
    {
        List<int> threadIds = new List<int>();
        _client.StateChanged += _ => threadIds.Add(Thread.CurrentThread.ManagedThreadId);

        Connect();
        NetworkTestPump.For(_client, 100);
        threadIds.Clear();

        _server.CloseClient();
        NetworkTestPump.Until(_client, () => _client.State == NetworkConnectionState.Disconnected, 4000);

        Assert.AreEqual(NetworkConnectionState.Disconnected, _client.State);
        Assert.IsNotEmpty(threadIds, "원격 종료 통지가 오지 않았다.");
        foreach (int id in threadIds) Assert.AreEqual(_mainThreadId, id);
    }

    [Test]
    public void 상태_구독자가_예외를_던져도_연결이_끊기지_않는다()
    {
        // 통지를 Pump에서 발행하게 되면서, 구독자 예외가 Pump의 catch에 걸려
        // "프로토콜 위반"으로 오인될 수 있다. 격리되어야 한다.
        // 예외는 삼키지 않고 로그로 남으므로 Connecting/Connected 두 번을 기대로 등록한다.
        UnityEngine.TestTools.LogAssert.Expect(
            UnityEngine.LogType.Exception, "InvalidOperationException: 구독자 예외");
        UnityEngine.TestTools.LogAssert.Expect(
            UnityEngine.LogType.Exception, "InvalidOperationException: 구독자 예외");

        Action<NetworkConnectionState> thrower = _ => throw new InvalidOperationException("구독자 예외");
        _client.StateChanged += thrower;

        Connect();
        NetworkTestPump.For(_client, 200);

        // TearDown에서 또 던지지 않도록 떼어낸다.
        _client.StateChanged -= thrower;

        Assert.AreEqual(NetworkConnectionState.Connected, _client.State,
            "구독자 예외 때문에 연결이 끊겼다.");
    }

    private void Connect()
    {
        NetworkEndpoint endpoint = new NetworkEndpoint(
            "127.0.0.1", _server.Port, TimeSpan.FromSeconds(3));
        NetworkTestPump.Run(_client, () => _client.ConnectAsync(endpoint));
    }

    /// <summary>아무도 듣지 않는 포트를 하나 찾습니다(리스너를 열었다가 바로 닫는다).</summary>
    private static int FindClosedPort()
    {
        System.Net.Sockets.TcpListener probe =
            new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        probe.Start();
        int port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }
}
