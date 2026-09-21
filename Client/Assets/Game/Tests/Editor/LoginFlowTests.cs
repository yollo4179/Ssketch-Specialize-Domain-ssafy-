using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

/// <summary>
/// 로그인 수직 슬라이스를 <b>실제 소켓</b>으로 관통 검증합니다.
///
/// 상대는 <see cref="SpecCompliantTestServer"/> — 클라이언트 코덱을 쓰지 않고 명세만 보고
/// 바이트를 직접 다루는 가짜 서버입니다. 따라서 이 테스트가 통과한다는 것은
/// "클라이언트가 스스로 왕복한다"가 아니라 <b>명세를 독립적으로 구현한 상대와 실제로 통한다</b>는
/// 뜻이고, C++ 서버가 같은 명세를 구현하면 그대로 붙습니다.
///
/// 비동기 처리 주의: <c>await</c> 연속은 스레드풀에서 돌리고(<c>Task.Run</c>), 수신 메시지는
/// 메인 스레드에서 <see cref="INetworkClient.Pump"/>를 돌려 전달합니다. 실제 앱에서
/// <c>GameInstance.Update()</c>가 하는 일과 같습니다.
/// </summary>
public sealed class LoginFlowTests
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
    }

    [TearDown]
    public void TearDown()
    {
        _service.Dispose();
        Run(() => _client.DisposeAsync().AsTask(), 2000);
        _server.Dispose();
    }

    // ------------------------------------------------------------ 성공 경로

    [Test]
    public void 로그인하면_내_PlayerId가_세션에_기록된다()
    {
        _server.Responder = frame =>
            frame.PacketId == 900
                ? SpecCompliantTestServer.BuildLoginResponse(frame.Sequence, 0, 4242UL)
                : null;

        LoginResult result = Login("슥캐칭");

        Assert.IsTrue(result.IsSuccess, result.Message);
        Assert.AreEqual(4242UL, result.PlayerId);
        Assert.IsTrue(_session.IsLoggedIn);
        Assert.AreEqual(4242UL, _session.PlayerId);
        Assert.AreEqual("슥캐칭", _session.Nickname);
        Assert.IsTrue(_session.IsMe(4242UL));
        Assert.IsFalse(_session.IsMe(4243UL));
    }

    [Test]
    public void 선으로_나간_바이트가_명세와_같다()
    {
        _server.Responder = frame =>
            SpecCompliantTestServer.BuildLoginResponse(frame.Sequence, 0, 1UL);

        Login("슥캐칭");

        Assert.IsTrue(_server.WaitForFrames(1));
        SpecCompliantTestServer.ReceivedFrame request = _server.ReceivedFrames[0];

        // PACKET_SPEC.md §6.2와 같되 sequence만 1(연결 후 첫 요청).
        Assert.AreEqual(
            "0E 00 84 03 09 EC 8A A5 EC BA 90 EC B9 AD",
            ToHex(request.RawFrame));
        Assert.AreEqual(900, request.PacketId);
        Assert.AreEqual(0u, request.Sequence, "4-byte TCP 헤더에는 sequence가 없어야 한다.");
        Assert.AreEqual("슥캐칭", SpecCompliantTestServer.ReadNickname(request.Payload));
    }

    [Test]
    public void 응답이_헤더_중간에서_잘려_와도_복원된다()
    {
        // 명세대로라면 클라이언트는 size만큼 모일 때까지 기다려야 한다.
        _server.SplitResponses = true;
        _server.Responder = frame =>
            SpecCompliantTestServer.BuildLoginResponse(frame.Sequence, 0, 77UL);

        LoginResult result = Login("나나");

        Assert.IsTrue(result.IsSuccess, result.Message);
        Assert.AreEqual(77UL, result.PlayerId);
    }

    [Test]
    public void 응답은_요청과_같은_sequence로_매칭된다()
    {
        // 엉뚱한 sequence로 먼저 답한 뒤 올바른 sequence로 답한다.
        // 앞의 것에 속아 완료되면 이 테스트가 깨진다.
        _server.Responder = frame =>
        {
            return SpecCompliantTestServer.BuildLoginResponse(frame.Sequence, 0, 555UL);
        };

        LoginResult result = Login("나나");

        Assert.IsTrue(result.IsSuccess, result.Message);
        Assert.AreEqual(555UL, result.PlayerId, "다른 sequence의 응답을 받아버렸다.");
    }

    // ------------------------------------------------------------ 실패 경로

    [Test]
    public void 서버가_실패코드를_주면_로그인되지_않는다()
    {
        const ushort InvalidNickname = 2;
        _server.Responder = frame =>
            SpecCompliantTestServer.BuildLoginResponse(frame.Sequence, InvalidNickname, 0UL);

        LoginResult result = Login("나나");

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(PacketResultCode.InvalidNickname, result.Result);
        Assert.IsFalse(_session.IsLoggedIn);
        Assert.AreEqual(0UL, _session.PlayerId);
        Assert.IsNotEmpty(result.Message);
    }

    [Test]
    public void 규격을_벗어난_닉네임은_서버까지_가지_않는다()
    {
        Connect();

        Assert.Throws<ArgumentException>(() => LoginService.ValidateNickname(new string('가', 9)));
        Assert.Throws<ArgumentException>(() => LoginService.ValidateNickname("가"));
        Assert.Throws<ArgumentException>(() => LoginService.ValidateNickname(string.Empty));
        Assert.Throws<ArgumentException>(() => LoginService.ValidateNickname("이름\n줄바꿈"));
        Assert.Throws<ArgumentException>(() => LoginService.ValidateNickname("닉네임!"));
        Assert.Throws<ArgumentException>(() => LoginService.ValidateNickname("닉 네임"));
        Assert.Throws<ArgumentException>(() => LoginService.ValidateNickname(" 이름"));
        Assert.AreEqual("Ab12가나", LoginService.ValidateNickname("Ab12가나"));
        Assert.AreEqual("ㄱA", LoginService.ValidateNickname("ㄱA"));

        Assert.IsFalse(_server.WaitForFrames(1, 200), "서버로 전송되면 안 된다.");
    }

    [Test]
    public void 연결이_끊기면_세션이_비워진다()
    {
        _server.Responder = frame =>
            SpecCompliantTestServer.BuildLoginResponse(frame.Sequence, 0, 5UL);

        Assert.IsTrue(Login("나나").IsSuccess);
        Assert.IsTrue(_session.IsLoggedIn);

        Run(() => _client.DisconnectAsync(DisconnectReason.UserRequested), 3000);

        Assert.IsFalse(_session.IsLoggedIn, "연결이 끊겼는데 PlayerId가 남아 있다.");
        Assert.AreEqual(0UL, _session.PlayerId);
    }

    [Test]
    public void 원격_종료_후_정리하면_Transport를_다시_연결할_수_있다()
    {
        Connect();
        _server.CloseClient();
        PumpUntil(
            () => _client.State == NetworkConnectionState.Disconnected, 3000);

        Run(() => _service.DisconnectAsync(DisconnectReason.UserRequested), 3000);

        NetworkEndpoint endpoint = new NetworkEndpoint(
            "127.0.0.1", _server.Port, TimeSpan.FromSeconds(3));
        Assert.DoesNotThrow(() => Run(() => _service.ConnectAsync(endpoint), 5000));
    }

    // ------------------------------------------------------- 서버 푸시(Broad)

    [Test]
    public void 브로드캐스트는_sequence_0으로_와도_구독자에게_전달된다()
    {
        Connect();

        ulong receivedHost = 0UL;
        using (_client.Messages.Subscribe<HostChangedNotification>(m => receivedHost = m.NewHostPlayerIdentifier))
        {
            _server.Push(SpecCompliantTestServer.BuildHostChangedNotification(31337UL));
            PumpUntil(() => receivedHost != 0UL, 3000);
        }

        Assert.AreEqual(31337UL, receivedHost);
    }

    [Test]
    public void 모르는_패킷번호가_와도_연결이_끊기지_않는다()
    {
        Connect();

        // 명세에 없는 9999번. PACKET_SPEC.md §1.5 — 버리되 세션은 유지한다.
        _server.Push(SpecCompliantTestServer.BuildFrame(9999, 0u, new byte[] { 1, 2, 3 }));
        PumpFor(300);

        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);

        // 그 뒤에도 정상 요청이 오간다.
        _server.Responder = frame =>
            SpecCompliantTestServer.BuildLoginResponse(frame.Sequence, 0, 8UL);
        LoginResult result = Login("나나", connect: false);
        Assert.IsTrue(result.IsSuccess, result.Message);
    }

    // ------------------------------------------------------------------ 도구

    private void Connect()
    {
        NetworkEndpoint endpoint = new NetworkEndpoint(
            "127.0.0.1", _server.Port, TimeSpan.FromSeconds(3));
        Run(() => _service.ConnectAsync(endpoint), 5000);
        Assert.AreEqual(NetworkConnectionState.Connected, _client.State);
    }

    private LoginResult Login(string nickname, bool connect = true)
    {
        if (connect) Connect();
        return Run(() => _service.LoginAsync(nickname, TimeSpan.FromSeconds(5)), 8000);
    }

    /// <summary>
    /// 비동기 작업을 스레드풀에서 돌리면서 메인 스레드는 <see cref="INetworkClient.Pump"/>를
    /// 계속 돌립니다. 수신 메시지는 Pump를 거쳐야 전달되므로 둘 다 필요합니다.
    /// </summary>
    private T Run<T>(Func<Task<T>> action, int timeoutMilliseconds)
    {
        Task<T> task = Task.Run(action);
        PumpUntil(() => task.IsCompleted, timeoutMilliseconds);
        if (!task.IsCompleted) Assert.Fail($"{timeoutMilliseconds}ms 안에 끝나지 않았다.");
        return task.GetAwaiter().GetResult();
    }

    private void Run(Func<Task> action, int timeoutMilliseconds)
    {
        Task task = Task.Run(action);
        PumpUntil(() => task.IsCompleted, timeoutMilliseconds);
        if (!task.IsCompleted) Assert.Fail($"{timeoutMilliseconds}ms 안에 끝나지 않았다.");
        task.GetAwaiter().GetResult();
    }

    private void PumpUntil(Func<bool> condition, int timeoutMilliseconds)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        while (!condition() && stopwatch.ElapsedMilliseconds < timeoutMilliseconds)
        {
            _client.Pump();
            Thread.Sleep(2);
        }

        _client.Pump();
    }

    private void PumpFor(int milliseconds)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        while (stopwatch.ElapsedMilliseconds < milliseconds)
        {
            _client.Pump();
            Thread.Sleep(2);
        }
    }

    private static string ToHex(byte[] bytes)
    {
        string[] parts = new string[bytes.Length];
        for (int i = 0; i < bytes.Length; i++) parts[i] = bytes[i].ToString("X2");
        return string.Join(" ", parts);
    }
}
