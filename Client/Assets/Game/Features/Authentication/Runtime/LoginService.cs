using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 로그인 한 건의 결과입니다. 전송 실패(연결 끊김·timeout)는 예외로 올라오고, <b>서버가
/// 판단한 결과</b>만 이 타입으로 표현합니다 — 화면은 <see cref="IsSuccess"/>와
/// <see cref="Message"/>만 보면 됩니다.
/// </summary>
public sealed class LoginResult
{
    private LoginResult(bool isSuccess, PacketResultCode result, ulong playerId, string message)
    {
        IsSuccess = isSuccess;
        Result = result;
        PlayerId = playerId;
        Message = message;
    }

    public bool IsSuccess { get; }
    public PacketResultCode Result { get; }
    public ulong PlayerId { get; }
    public string Message { get; }

    public static LoginResult Success(ulong playerId) =>
        new LoginResult(true, PacketResultCode.Success, playerId, string.Empty);

    public static LoginResult Failure(PacketResultCode result, string message) =>
        new LoginResult(false, result, 0UL, message);
}

/// <summary>
/// 로그인 기능 서비스입니다. 화면은 패킷을 몰라야 하므로
/// (<c>HowToUseNetworkClasses.md</c> §16.1) 로그인에 필요한 것을 여기서 전부 처리합니다 —
/// 인자 검증, 요청 전송, 서버 결과 코드 해석, 내 세션 갱신.
///
/// 담당 범위 밖: 연결 자체의 수명(<see cref="INetworkClient"/>), 재접속 정책(미정),
/// 화면 전환(EntryPoint).
/// </summary>
public sealed class LoginService
{
    /// <summary><c>PACKET_SPEC.md</c> §1.4 닉네임 제한입니다.</summary>
    public const int MinimumNicknameLength = 1;
    public const int MaximumNicknameLength = 20;

    private readonly INetworkClient _network;
    private readonly UserSessionManager _session;

    public LoginService(INetworkClient network, UserSessionManager session)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _session = session ?? throw new ArgumentNullException(nameof(session));

        // 연결이 끊기면 PlayerId는 더 이상 유효하지 않다. 남겨두면 다음 화면이
        // "로그인된 상태"로 착각한다.
        _network.StateChanged += OnNetworkStateChanged;
    }

    /// <summary>구독을 정리합니다. 앱 종료 시 <see cref="AppServices"/> 경로에서 호출합니다.</summary>
    public void Dispose() => _network.StateChanged -= OnNetworkStateChanged;

    /// <summary>
    /// 서버에 연결합니다. 이미 연결되어 있으면 아무것도 하지 않습니다
    /// (<c>HowToUseNetworkClasses.md</c> §6.4의 중복 연결 정책).
    /// </summary>
    public async Task ConnectAsync(NetworkEndpoint endpoint,
        CancellationToken cancellationToken = default)
    {
        if (endpoint == null) throw new ArgumentNullException(nameof(endpoint));

        switch (_network.State)
        {
            case NetworkConnectionState.Connected:
                return;
            case NetworkConnectionState.Connecting:
            case NetworkConnectionState.Disconnecting:
            case NetworkConnectionState.Reconnecting:
                throw new InvalidOperationException(
                    $"연결 작업이 이미 진행 중입니다({_network.State}).");
        }

        await _network.ConnectAsync(endpoint, cancellationToken);
    }

    /// <summary>
    /// 닉네임으로 로그인합니다. 성공하면 <see cref="UserSessionManager"/>에 내 PlayerId가
    /// 기록됩니다.
    /// </summary>
    /// <exception cref="ArgumentException">닉네임이 규격을 벗어난 경우. 서버까지 보내지 않습니다.</exception>
    /// <exception cref="NetworkException">연결이 끊겼거나 응답이 오지 않은 경우.</exception>
    public async Task<LoginResult> LoginAsync(string nickname, TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        string validated = ValidateNickname(nickname);

        LoginResponse response = await _network.RequestAsync<LoginRequest, LoginResponse>(
            new LoginRequest(validated), timeout, cancellationToken);

        if (response.Result != PacketResultCode.Success)
        {
            _session.Clear();
            return LoginResult.Failure(response.Result, DescribeFailure(response.Result));
        }

        _session.SetLoggedIn(response.PlayerIdentifier, validated);
        return LoginResult.Success(response.PlayerIdentifier);
    }

    /// <summary>
    /// 서버에 보내기 전에 걸러냅니다. 규격을 넘는 값을 보내면 서버가
    /// <see cref="PacketResultCode.InvalidNickname"/>로 되돌려줄 뿐이라, 왕복 한 번을 아끼고
    /// 사용자에게 즉시 알려주는 편이 낫습니다.
    /// </summary>
    public static string ValidateNickname(string nickname)
    {
        if (nickname == null) throw new ArgumentNullException(nameof(nickname));

        string trimmed = nickname.Trim();
        if (trimmed.Length < MinimumNicknameLength || trimmed.Length > MaximumNicknameLength)
            throw new ArgumentException(
                $"닉네임은 {MinimumNicknameLength}~{MaximumNicknameLength}자여야 합니다.", nameof(nickname));

        foreach (char character in trimmed)
        {
            if (char.IsControl(character))
                throw new ArgumentException("닉네임에 제어 문자를 쓸 수 없습니다.", nameof(nickname));
        }

        // 길이 필드는 글자 수가 아니라 UTF-8 바이트 수다(PACKET_SPEC.md §1.4).
        int byteLength = Encoding.UTF8.GetByteCount(trimmed);
        if (byteLength > LobbyProtocolLimits.MaximumNicknameBytes)
            throw new ArgumentException(
                $"닉네임이 UTF-8 {byteLength}바이트로 제한({LobbyProtocolLimits.MaximumNicknameBytes})을 넘습니다.",
                nameof(nickname));

        return trimmed;
    }

    private static string DescribeFailure(PacketResultCode result)
    {
        switch (result)
        {
            case PacketResultCode.InvalidNickname: return "사용할 수 없는 닉네임입니다.";
            case PacketResultCode.InvalidPacket: return "요청 형식이 올바르지 않습니다.";
            case PacketResultCode.InternalError: return "서버 오류로 로그인하지 못했습니다.";
            default: return $"로그인에 실패했습니다. (코드 {(ushort)result})";
        }
    }

    private void OnNetworkStateChanged(NetworkConnectionState state)
    {
        if (state == NetworkConnectionState.Disconnected
            || state == NetworkConnectionState.Faulted)
        {
            _session.Clear();
        }
    }
}
