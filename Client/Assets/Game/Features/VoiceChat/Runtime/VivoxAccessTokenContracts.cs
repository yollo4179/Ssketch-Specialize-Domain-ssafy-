using System;
using System.Threading;
using System.Threading.Tasks;

/// <summary>C++ 서버가 Vivox Access Token을 생성하는 데 필요한 클라이언트 요청 값입니다.</summary>
public sealed class VivoxAccessTokenRequest
{
    public VivoxAccessTokenRequest(
        ulong gamePlayerId,
        ulong roomId,
        string issuer,
        int requestedLifetimeSeconds,
        string targetUserUri,
        string action,
        string channelUri,
        string fromUserUri,
        string realm)
    {
        if (gamePlayerId == 0)
            throw new ArgumentOutOfRangeException(nameof(gamePlayerId));
        if (requestedLifetimeSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(requestedLifetimeSeconds));

        GamePlayerId = gamePlayerId;
        RoomId = roomId;
        Issuer = issuer ?? string.Empty;
        RequestedLifetimeSeconds = requestedLifetimeSeconds;
        TargetUserUri = targetUserUri ?? string.Empty;
        Action = action ?? string.Empty;
        ChannelUri = channelUri ?? string.Empty;
        FromUserUri = fromUserUri ?? string.Empty;
        Realm = realm ?? string.Empty;
    }

    public ulong GamePlayerId { get; }
    public ulong RoomId { get; }
    public string Issuer { get; }
    public int RequestedLifetimeSeconds { get; }
    public string TargetUserUri { get; }
    public string Action { get; }
    public string ChannelUri { get; }
    public string FromUserUri { get; }
    public string Realm { get; }
}

/// <summary>추후 IOCP 요청/응답 패킷 구현이 채워야 하는 서버 토큰 발급 경계입니다.</summary>
public interface IVivoxAccessTokenClient
{
    Task<string> RequestTokenAsync(
        VivoxAccessTokenRequest request,
        CancellationToken cancellationToken = default);
}
