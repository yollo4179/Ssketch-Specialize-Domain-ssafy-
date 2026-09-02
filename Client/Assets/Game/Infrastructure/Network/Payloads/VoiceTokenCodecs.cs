using System;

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
