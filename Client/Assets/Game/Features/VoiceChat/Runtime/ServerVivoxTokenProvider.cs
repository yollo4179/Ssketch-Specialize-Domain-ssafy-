using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Vivox;

/// <summary>Vivox SDK의 토큰 요청을 로그인된 게임 세션 기준의 C++ 서버 요청으로 변환합니다.</summary>
public sealed class ServerVivoxTokenProvider : IVivoxTokenProvider
{
    private const int DefaultLifetimeSeconds = 90;

    private readonly IVivoxAccessTokenClient _tokenClient;
    private readonly UserSessionManager _session;
    private readonly IRoomService _room;

    public ServerVivoxTokenProvider(
        IVivoxAccessTokenClient tokenClient,
        UserSessionManager session,
        IRoomService room)
    {
        _tokenClient = tokenClient ?? throw new ArgumentNullException(nameof(tokenClient));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _room = room ?? throw new ArgumentNullException(nameof(room));
    }

    public Task<string> GetTokenAsync(
        string issuer = null,
        TimeSpan? expiration = null,
        string targetUserUri = null,
        string action = null,
        string channelUri = null,
        string fromUserUri = null,
        string realm = null)
    {
        if (!_session.IsAuthenticated || _session.PlayerId == 0)
            throw new InvalidOperationException("Vivox 토큰 요청 전에 게임 서버 로그인이 필요합니다.");

        int lifetimeSeconds = expiration.HasValue
            ? Math.Max(1, (int)Math.Ceiling(expiration.Value.TotalSeconds))
            : DefaultLifetimeSeconds;
        ulong roomId = _room.Current?.RoomId ?? 0UL;

        var request = new VivoxAccessTokenRequest(
            _session.PlayerId,
            roomId,
            issuer,
            lifetimeSeconds,
            targetUserUri,
            action,
            channelUri,
            fromUserUri,
            realm);

        // SDK 콜백에는 CancellationToken이 없으므로 네트워크 종료는 토큰 클라이언트의 수명으로 취소합니다.
        return _tokenClient.RequestTokenAsync(request, CancellationToken.None);
    }
}
