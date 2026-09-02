using System;

public static class VoiceTokenProtocolLimits
{
    public const int MaximumIssuerBytes = 128;
    public const int MaximumRealmBytes = 128;
    public const int MaximumUriBytes = 512;
    public const int MaximumTokenBytes = 2048;
}

public sealed class VoiceTokenRequest : INetworkMessage
{
    public VoiceTokenRequest(
        uint requestId,
        VoiceTokenAction action,
        uint requestedExpirationSeconds,
        string issuer,
        string targetUserUri,
        string channelUri,
        string fromUserUri,
        string realm)
    {
        if (requestId == 0) throw new ArgumentOutOfRangeException(nameof(requestId));
        if (requestedExpirationSeconds == 0)
            throw new ArgumentOutOfRangeException(nameof(requestedExpirationSeconds));
        RequestId = requestId;
        Action = action;
        RequestedExpirationSeconds = requestedExpirationSeconds;
        Issuer = issuer ?? string.Empty;
        TargetUserUri = targetUserUri ?? string.Empty;
        ChannelUri = channelUri ?? string.Empty;
        FromUserUri = fromUserUri ?? string.Empty;
        Realm = realm ?? string.Empty;
    }

    public uint RequestId { get; }
    public VoiceTokenAction Action { get; }
    public uint RequestedExpirationSeconds { get; }
    public string Issuer { get; }
    public string TargetUserUri { get; }
    public string ChannelUri { get; }
    public string FromUserUri { get; }
    public string Realm { get; }
}

public sealed class VoiceTokenResponse : INetworkMessage
{
    public VoiceTokenResponse(
        PacketResultCode result,
        uint requestId,
        VoiceTokenAction action,
        ulong expiresAtUnixSeconds,
        string token)
    {
        if (requestId == 0) throw new ArgumentOutOfRangeException(nameof(requestId));
        Result = result;
        RequestId = requestId;
        Action = action;
        ExpiresAtUnixSeconds = expiresAtUnixSeconds;
        Token = token ?? string.Empty;
    }

    public PacketResultCode Result { get; }
    public uint RequestId { get; }
    public VoiceTokenAction Action { get; }
    public ulong ExpiresAtUnixSeconds { get; }
    public string Token { get; }
    public bool IsSuccess => Result == PacketResultCode.Success;
}
