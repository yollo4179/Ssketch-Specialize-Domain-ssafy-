using System;
using System.Collections.Generic;

public sealed class VoiceTokenRequestCodec : IPayloadCodec<VoiceTokenRequest>
{
    private const int PrefixSize = 19;

    public byte[] Encode(VoiceTokenRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        ValidateAction(message.Action);
        byte[] issuer = PacketWriter.Utf8Bytes(message.Issuer,
            VoiceTokenProtocolLimits.MaximumIssuerBytes, nameof(message.Issuer));
        byte[] target = PacketWriter.Utf8Bytes(message.TargetUserUri,
            VoiceTokenProtocolLimits.MaximumUriBytes, nameof(message.TargetUserUri));
        byte[] channel = PacketWriter.Utf8Bytes(message.ChannelUri,
            VoiceTokenProtocolLimits.MaximumUriBytes, nameof(message.ChannelUri));
        byte[] from = PacketWriter.Utf8Bytes(message.FromUserUri,
            VoiceTokenProtocolLimits.MaximumUriBytes, nameof(message.FromUserUri));
        byte[] realm = PacketWriter.Utf8Bytes(message.Realm,
            VoiceTokenProtocolLimits.MaximumRealmBytes, nameof(message.Realm));

        PacketWriter writer = new PacketWriter(
            PrefixSize + issuer.Length + target.Length + channel.Length + from.Length + realm.Length);
        writer.WriteUInt32(message.RequestId);
        writer.WriteUInt8((byte)message.Action);
        writer.WriteUInt32(message.RequestedExpirationSeconds);
        writer.WriteUInt16((ushort)issuer.Length);
        writer.WriteUInt16((ushort)target.Length);
        writer.WriteUInt16((ushort)channel.Length);
        writer.WriteUInt16((ushort)from.Length);
        writer.WriteUInt16((ushort)realm.Length);
        writer.WriteRaw(issuer);
        writer.WriteRaw(target);
        writer.WriteRaw(channel);
        writer.WriteRaw(from);
        writer.WriteRaw(realm);
        return writer.ToArray();
    }

    public VoiceTokenRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        uint requestId = reader.ReadUInt32();
        VoiceTokenAction action = ReadAction(ref reader);
        uint expiration = reader.ReadUInt32();
        ushort issuerLength = reader.ReadUInt16();
        ushort targetLength = reader.ReadUInt16();
        ushort channelLength = reader.ReadUInt16();
        ushort fromLength = reader.ReadUInt16();
        ushort realmLength = reader.ReadUInt16();
        ValidateLength(issuerLength, VoiceTokenProtocolLimits.MaximumIssuerBytes, "issuer");
        ValidateLength(targetLength, VoiceTokenProtocolLimits.MaximumUriBytes, "targetUserUri");
        ValidateLength(channelLength, VoiceTokenProtocolLimits.MaximumUriBytes, "channelUri");
        ValidateLength(fromLength, VoiceTokenProtocolLimits.MaximumUriBytes, "fromUserUri");
        ValidateLength(realmLength, VoiceTokenProtocolLimits.MaximumRealmBytes, "realm");
        int declaredBytes = issuerLength + targetLength + channelLength + fromLength + realmLength;
        if (reader.Remaining != declaredBytes)
            throw new ProtocolViolationException(
                $"Voice token request declares {declaredBytes} string byte(s), but {reader.Remaining} remain.");

        string issuer = reader.ReadUtf8(issuerLength);
        string target = reader.ReadUtf8(targetLength);
        string channel = reader.ReadUtf8(channelLength);
        string from = reader.ReadUtf8(fromLength);
        string realm = reader.ReadUtf8(realmLength);
        reader.EnsureFullyConsumed(nameof(VoiceTokenRequest));
        return new VoiceTokenRequest(
            requestId, action, expiration, issuer, target, channel, from, realm);
    }

    internal static VoiceTokenAction ReadAction(ref PacketReader reader)
    {
        VoiceTokenAction action = (VoiceTokenAction)reader.ReadUInt8();
        ValidateAction(action);
        return action;
    }

    private static void ValidateAction(VoiceTokenAction action)
    {
        if (action != VoiceTokenAction.Login && action != VoiceTokenAction.Join)
            throw new ProtocolViolationException($"Unknown VoiceTokenAction: {(byte)action}.");
    }

    private static void ValidateLength(int actual, int maximum, string field)
    {
        if (actual > maximum)
            throw new ProtocolViolationException(
                $"Voice token {field} length {actual} exceeds {maximum} bytes.");
    }
}

public sealed class VoiceTokenResponseCodec : IPayloadCodec<VoiceTokenResponse>
{
    private const int PrefixSize = 17;

    public byte[] Encode(VoiceTokenResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        byte[] token = PacketWriter.Utf8Bytes(message.Token,
            VoiceTokenProtocolLimits.MaximumTokenBytes, nameof(message.Token));
        if (message.IsSuccess && token.Length == 0)
            throw new ArgumentException("A successful voice token response requires a token.");
        if (!message.IsSuccess && token.Length != 0)
            throw new ArgumentException("A failed voice token response cannot contain a token.");

        PacketWriter writer = new PacketWriter(PrefixSize + token.Length);
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt32(message.RequestId);
        writer.WriteUInt8((byte)message.Action);
        writer.WriteUInt64(message.ExpiresAtUnixSeconds);
        writer.WriteUInt16((ushort)token.Length);
        writer.WriteRaw(token);
        return writer.ToArray();
    }

    public VoiceTokenResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        uint requestId = reader.ReadUInt32();
        VoiceTokenAction action = VoiceTokenRequestCodec.ReadAction(ref reader);
        ulong expiresAt = reader.ReadUInt64();
        ushort tokenLength = reader.ReadUInt16();
        if (tokenLength > VoiceTokenProtocolLimits.MaximumTokenBytes)
            throw new ProtocolViolationException(
                $"Voice token length {tokenLength} exceeds {VoiceTokenProtocolLimits.MaximumTokenBytes} bytes.");
        if (reader.Remaining != tokenLength)
            throw new ProtocolViolationException(
                $"Voice token response declares {tokenLength} byte(s), but {reader.Remaining} remain.");
        string token = reader.ReadUtf8(tokenLength);
        reader.EnsureFullyConsumed(nameof(VoiceTokenResponse));
        if (result == PacketResultCode.Success && token.Length == 0)
            throw new ProtocolViolationException("Successful voice token response has an empty token.");
        if (result != PacketResultCode.Success && token.Length != 0)
            throw new ProtocolViolationException("Failed voice token response contains a token.");
        return new VoiceTokenResponse(result, requestId, action, expiresAt, token);
    }
}

public sealed class VoiceIdentityNotificationCodec : IPayloadCodec<VoiceIdentityNotification>
{
    private const int PrefixSize = 10;

    public byte[] Encode(VoiceIdentityNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        byte[] uri = VoicePresenceCodecUtilities.EncodeUri(message.VivoxUserUri);
        PacketWriter writer = new PacketWriter(PrefixSize + uri.Length);
        writer.WriteUInt64(message.PlayerIdentifier);
        writer.WriteUInt16((ushort)uri.Length);
        writer.WriteRaw(uri);
        return writer.ToArray();
    }

    public VoiceIdentityNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ulong playerIdentifier = reader.ReadUInt64();
        string uri = VoicePresenceCodecUtilities.ReadUri(ref reader, nameof(VoiceIdentityNotification));
        reader.EnsureFullyConsumed(nameof(VoiceIdentityNotification));
        return new VoiceIdentityNotification(playerIdentifier, uri);
    }
}

public sealed class VoiceMemberListRequestCodec : IPayloadCodec<VoiceMemberListRequest>
{
    public byte[] Encode(VoiceMemberListRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        return Array.Empty<byte>();
    }

    public VoiceMemberListRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        reader.EnsureFullyConsumed(nameof(VoiceMemberListRequest));
        return new VoiceMemberListRequest();
    }
}

public sealed class VoiceMemberListResponseCodec : IPayloadCodec<VoiceMemberListResponse>
{
    private const int PrefixSize = 3;
    private const int MemberPrefixSize = 10;

    public byte[] Encode(VoiceMemberListResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        var encodedUris = new byte[message.Members.Count][];
        int capacity = PrefixSize;
        for (int index = 0; index < message.Members.Count; index++)
        {
            encodedUris[index] = VoicePresenceCodecUtilities.EncodeUri(
                message.Members[index].VivoxUserUri);
            capacity = checked(capacity + MemberPrefixSize + encodedUris[index].Length);
        }

        PacketWriter writer = new PacketWriter(capacity);
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt8(checked((byte)message.Members.Count));
        for (int index = 0; index < message.Members.Count; index++)
        {
            VoiceMemberSummary member = message.Members[index];
            writer.WriteUInt64(member.PlayerIdentifier);
            writer.WriteUInt16((ushort)encodedUris[index].Length);
            writer.WriteRaw(encodedUris[index]);
        }
        return writer.ToArray();
    }

    public VoiceMemberListResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        int count = reader.ReadUInt8();
        var members = new List<VoiceMemberSummary>(count);
        for (int index = 0; index < count; index++)
        {
            ulong playerIdentifier = reader.ReadUInt64();
            string uri = VoicePresenceCodecUtilities.ReadUri(
                ref reader, $"{nameof(VoiceMemberListResponse)}[{index}]");
            members.Add(new VoiceMemberSummary(playerIdentifier, uri));
        }
        reader.EnsureFullyConsumed(nameof(VoiceMemberListResponse));
        return new VoiceMemberListResponse(result, members);
    }
}

internal static class VoicePresenceCodecUtilities
{
    public static byte[] EncodeUri(string uri)
    {
        byte[] bytes = PacketWriter.Utf8Bytes(
            uri, VoiceTokenProtocolLimits.MaximumUriBytes, nameof(uri));
        if (bytes.Length == 0)
            throw new ArgumentException("Vivox user URI cannot be empty.", nameof(uri));
        return bytes;
    }

    public static string ReadUri(ref PacketReader reader, string packetName)
    {
        ushort length = reader.ReadUInt16();
        if (length == 0)
            throw new ProtocolViolationException($"{packetName} has an empty Vivox user URI.");
        if (length > VoiceTokenProtocolLimits.MaximumUriBytes)
            throw new ProtocolViolationException(
                $"{packetName} URI length {length} exceeds " +
                $"{VoiceTokenProtocolLimits.MaximumUriBytes} bytes.");
        return reader.ReadUtf8(length);
    }
}
