using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// <c>TCPNetworkStructure.md</c> §16.3(RequestManager)과 §16.4(통합)에서 요구하는
/// 요청 수명 케이스입니다. <c>NetworkRequestManager</c>는 internal이라 직접 만들 수 없으므로
/// <see cref="INetworkClient"/>와 실제 소켓을 통해 시험합니다 — 어차피 실제로 쓰이는 경로가
/// 그쪽이라 이 편이 더 믿을 만합니다.
/// </summary>
public sealed class RequestLifecycleTests
{
    private SpecCompliantTestServer _server;
    private INetworkClient _client;
    private UserSessionManager _session;
    private LoginService _service;

    [SetUp]
    public void SetUp()
    {
        _server = new SpecCompliantTestServer();
        _client = NetworkClientFactory.Create();
        _session = new UserSessionManager();
        _service = new LoginService(_client, _session);
        Connect();
    }

    [TearDown]
    public void TearDown()
    {
        _service.Dispose();
        NetworkTestPump.Run(_client, () => _client.DisposeAsync().AsTask(), 2000);
        _server.Dispose();
    }

    [Test]
    public void 응답이_없으면_timeout으로_실패한다()
    {
        _server.Responder = _ => null; // 서버가 침묵한다.

        NetworkException exception = Assert.Throws<NetworkException>(() =>
            NetworkTestPump.Run(_client,
                () => _service.LoginAsync("나", TimeSpan.FromMilliseconds(300))));

        Assert.AreEqual(NetworkErrorKind.RequestTimeout, exception.Kind);
        Assert.IsFalse(_session.IsLoggedIn);
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State,
            "요청 하나가 timeout했다고 연결까지 끊으면 안 된다.");
    }

    [Test]
    public void 취소하면_요청이_취소된다()
    {
        _server.Responder = _ => null;

        using CancellationTokenSource cancellation = new CancellationTokenSource();
        Task<LoginResult> task = NetworkTestPump.Start(
            () => _service.LoginAsync("나", TimeSpan.FromSeconds(5), cancellation.Token));

        NetworkTestPump.For(_client, 100);
        cancellation.Cancel();
        NetworkTestPump.Until(_client, () => task.IsCompleted, 3000);

        Assert.IsTrue(task.IsCompleted);
        Assert.IsTrue(task.IsCanceled || task.Exception?.InnerException is OperationCanceledException,
            "취소가 반영되지 않았다.");
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);
    }

    [Test]
    public void 연결이_끊기면_대기_중인_요청이_전부_실패한다()
    {
        _server.Responder = _ => null;

        Task<LoginResult> task = NetworkTestPump.Start(
            () => _service.LoginAsync("나", TimeSpan.FromSeconds(10)));

        NetworkTestPump.For(_client, 150); // 요청이 실제로 나갈 시간을 준다.
        Assert.IsTrue(_server.WaitForFrames(1), "요청이 서버에 도달하지 않았다.");

        NetworkTestPump.Run(_client, () => _client.DisconnectAsync(DisconnectReason.UserRequested));
        NetworkTestPump.Until(_client, () => task.IsCompleted, 3000);

        Assert.IsTrue(task.IsCompleted);
        Assert.IsInstanceOf<NetworkDisconnectedException>(task.Exception?.InnerException,
            "연결이 끊겼는데 요청이 영원히 대기한다.");
    }

    [Test]
    public void 서버가_강제로_연결을_끊어도_대기_요청이_실패한다()
    {
        _server.Responder = _ =>
        {
            _server.CloseClient(); // 응답 대신 소켓을 닫는다.
            return null;
        };

        Task<LoginResult> task = NetworkTestPump.Start(
            () => _service.LoginAsync("나", TimeSpan.FromSeconds(10)));

        NetworkTestPump.Until(_client, () => task.IsCompleted, 5000);

        Assert.IsTrue(task.IsCompleted, "서버가 끊었는데 요청이 영원히 대기한다.");
        Assert.IsNotNull(task.Exception);
    }

    [Test]
    public void 응답_타입이_다르면_프로토콜_위반이다()
    {
        // 같은 sequence로 엉뚱한 패킷(1003 RoomListResponse)을 돌려준다.
        _server.Responder = frame => SpecCompliantTestServer.BuildFrame(
            1003, frame.Sequence, new byte[] { 0, 0, 0, 0 });

        Assert.Throws<ProtocolViolationException>(() =>
            NetworkTestPump.Run(_client, () => _service.LoginAsync("나", TimeSpan.FromSeconds(3))));
    }

    [Test]
    public void 모르는_sequence의_응답은_대기_중인_요청을_건드리지_않는다()
    {
        // 요청 sequence는 1인데 99로 답한 뒤, 뒤늦게 올바른 응답을 보낸다.
        _server.Responder = frame =>
        {
            _server.Push(SpecCompliantTestServer.BuildLoginResponse(99u, 0, 111UL));
            return SpecCompliantTestServer.BuildLoginResponse(frame.Sequence, 0, 222UL);
        };

        LoginResult result = NetworkTestPump.Run(_client,
            () => _service.LoginAsync("나", TimeSpan.FromSeconds(3)));

        Assert.IsTrue(result.IsSuccess, result.Message);
        Assert.AreEqual(222UL, result.PlayerId);
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State,
            "짝 없는 응답이 연결을 끊었다.");
    }

    [Test]
    public void Pump하기_전에는_handler가_호출되지_않는다()
    {
        ulong received = 0UL;
        using IDisposable subscription = _client.Messages.Subscribe<HostChangedNotification>(
            m => received = m.NewHostPlayerIdentifier);

        _server.Push(SpecCompliantTestServer.BuildHostChangedNotification(7UL));

        // 바이트는 백그라운드에서 이미 도착했겠지만, Pump 전에는 전달되면 안 된다.
        NetworkTestPump.WithoutPump(300);
        Assert.AreEqual(0UL, received, "Pump 없이 handler가 호출되었다(메인 스레드 규칙 위반).");

        NetworkTestPump.Until(_client, () => received != 0UL, 2000);
        Assert.AreEqual(7UL, received);
    }

    [Test]
    public void 연속된_요청은_서로_다른_sequence를_쓴다()
    {
        _server.Responder = frame =>
            SpecCompliantTestServer.BuildLoginResponse(frame.Sequence, 0, frame.Sequence);

        LoginResult first = NetworkTestPump.Run(_client,
            () => _service.LoginAsync("나", TimeSpan.FromSeconds(3)));
        LoginResult second = NetworkTestPump.Run(_client,
            () => _service.LoginAsync("나", TimeSpan.FromSeconds(3)));

        Assert.AreEqual(1UL, first.PlayerId, "첫 요청의 sequence는 1이어야 한다.");
        Assert.AreEqual(2UL, second.PlayerId, "sequence가 증가하지 않았다.");
    }

    [Test]
    public void 짝_없는_응답은_경고와_함께_구독자에게_전달된다()
    {
        // 문서 §9.1은 "경고 후 폐기"지만, 폐기하면 SendAsync + Subscribe 조합이 조용히 죽는다.
        // 그래서 폐기 대신 발행하되 경고는 남긴다.
        LogAssert.Expect(LogType.Warning, new Regex("no request was waiting for it"));

        ulong receivedPlayerId = 0UL;
        using IDisposable subscription = _client.Messages.Subscribe<LoginResponse>(
            m => receivedPlayerId = m.PlayerIdentifier);

        // 아무도 기다리지 않는 sequence 99로 응답이 온다.
        _server.Push(SpecCompliantTestServer.BuildLoginResponse(99u, 0, 4321UL));
        NetworkTestPump.Until(_client, () => receivedPlayerId != 0UL, 3000);

        Assert.AreEqual(4321UL, receivedPlayerId, "짝 없는 응답이 구독자에게 전달되지 않았다.");
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);
    }

    [Test]
    public void 미등록_패킷이_계속_오면_프로토콜_불일치로_연결을_끊는다()
    {
        // 한두 개는 상대가 새 패킷을 먼저 추가한 것일 수 있어 넘어가지만(§7),
        // 계속 쌓이면 규격이 어긋난 것이다. 그동안 경고 로그가 쌓이는 것은 정상이다.
        LogAssert.ignoreFailingMessages = true;
        try
        {
            for (int i = 0; i < 70; i++)
            {
                _server.Push(SpecCompliantTestServer.BuildFrame(9999, 0u, new byte[] { 1 }));
            }

            NetworkTestPump.Until(
                _client, () => _client.State == NetworkConnectionState.Disconnected, 5000);

            Assert.AreEqual(NetworkConnectionState.Disconnected, _client.State,
                "미등록 패킷이 한계를 넘었는데도 연결이 유지됐다.");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    [Test]
    public void 미등록_패킷이_한계_안이면_연결이_유지된다()
    {
        LogAssert.ignoreFailingMessages = true;
        try
        {
            for (int i = 0; i < 10; i++)
            {
                _server.Push(SpecCompliantTestServer.BuildFrame(9999, 0u, new byte[] { 1 }));
            }

            NetworkTestPump.For(_client, 300);
            Assert.AreEqual(NetworkConnectionState.Connected, _client.State);

            // 그 뒤에도 정상 요청이 오간다.
            _server.Responder = frame =>
                SpecCompliantTestServer.BuildLoginResponse(frame.Sequence, 0, 9UL);
            LoginResult result = NetworkTestPump.Run(_client,
                () => _service.LoginAsync("나", TimeSpan.FromSeconds(3)));
            Assert.IsTrue(result.IsSuccess, result.Message);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    private void Connect()
    {
        NetworkEndpoint endpoint = new NetworkEndpoint(
            "127.0.0.1", _server.Port, TimeSpan.FromSeconds(3));
        NetworkTestPump.Run(_client, () => _service.ConnectAsync(endpoint));
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);
    }
}
