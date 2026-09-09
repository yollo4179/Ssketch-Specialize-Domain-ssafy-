using System;
using System.Collections.Generic;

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

/// <summary>
/// 방 참가자의 서버 PlayerId와 Vivox 사용자 URI를 연결하는 알림입니다.
/// 서버의 S2CVoiceIdentityNtfPrefix와 동일한 순서로 직렬화합니다.
/// </summary>
public sealed class VoiceIdentityNotification : INetworkMessage
{
    public VoiceIdentityNotification(ulong playerIdentifier, string vivoxUserUri)
    {
        if (playerIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(playerIdentifier));
        PlayerIdentifier = playerIdentifier;
        VivoxUserUri = vivoxUserUri ?? string.Empty;
    }

    public ulong PlayerIdentifier { get; }
    public string VivoxUserUri { get; }
}

/// <summary>현재 방의 서버 검증 완료 음성 사용자 목록 요청입니다.</summary>
public sealed class VoiceMemberListRequest : INetworkMessage
{
}

public sealed class VoiceMemberSummary
{
    public VoiceMemberSummary(ulong playerIdentifier, string vivoxUserUri)
    {
        if (playerIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(playerIdentifier));
        PlayerIdentifier = playerIdentifier;
        VivoxUserUri = vivoxUserUri ?? string.Empty;
    }

    public ulong PlayerIdentifier { get; }
    public string VivoxUserUri { get; }
}

/// <summary>현재 방에서 음성 식별이 완료된 참가자 목록입니다.</summary>
public sealed class VoiceMemberListResponse : INetworkMessage
{
    private readonly VoiceMemberSummary[] _members;

    public VoiceMemberListResponse(
        PacketResultCode result,
        IReadOnlyList<VoiceMemberSummary> members)
    {
        Result = result;
        int count = members?.Count ?? 0;
        if (count > byte.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(members));

        _members = new VoiceMemberSummary[count];
        for (int index = 0; index < count; index++)
            _members[index] = members[index] ??
                throw new ArgumentException("Voice member cannot be null.", nameof(members));
    }

    public PacketResultCode Result { get; }
    public IReadOnlyList<VoiceMemberSummary> Members => _members;
    public bool IsSuccess => Result == PacketResultCode.Success;
}
