using System;

/*
 * 상호작용 wire 계약(7100 / 7101 / 7102)입니다.
 *
 * 이 세 패킷은 아직 서버에 없습니다. Jira가 "공유 상태를 변경하는 상호작용 요청/결과"를
 * TCP로 규정했고, 배치 규칙이 공통 상호작용 요청을 7000번대로 모으도록 정했습니다.
 * 클라이언트 쪽 제안이므로 서버와 합의되면 이 파일과 코덱만 맞추면 됩니다.
 *
 * 원래 3100~3102였으나 통신 설계 표준안이 3101~3104를 호스트 권위 입력/스냅샷에
 * 쓰므로 7100~7102로 옮겼습니다.
 *
 * 상호작용 종류를 위한 별도 enum을 만들지 않고 CharacterActionState를 그대로 씁니다.
 * 승인된 상호작용이 곧 UDP CharacterState의 ActionState로 흘러 남의 화면에서 재생되므로,
 * 두 개의 분류 체계를 두면 그 사이를 매핑하는 코드만 늘고 어긋날 자리가 생깁니다.
 */

/// <summary>상호작용 대상의 종류입니다.</summary>
public enum InteractionTargetKind : byte
{
    /// <summary>같은 방의 다른 플레이어입니다. 대상 ID는 PlayerId입니다.</summary>
    Player = 0,

    /// <summary>
    /// 월드에 놓인 오브젝트입니다. 대기실에 오브젝트가 생기면 쓸 자리이며 지금은
    /// 예약입니다 — ID 체계와 소유권 규칙이 정해지지 않았습니다.
    /// </summary>
    WorldObject = 1
}

// ---------------------------------------------------------------- C2S (7100)

/// <summary>
/// 대상에게 상호작용을 요청합니다. 승인 여부는 서버가 정합니다.
/// </summary>
/// <remarks>
/// 대상을 <b>EntityId가 아니라 PlayerId</b>로 지목합니다. EntityId를 발급하는 쪽이 TCP
/// 방 입장이므로, TCP 패킷이 EntityId에 의존하면 순환이 됩니다.
/// </remarks>
public sealed class CharacterInteractionRequest : INetworkMessage
{
    public CharacterInteractionRequest(
        InteractionTargetKind targetKind, ulong targetIdentifier, CharacterActionState action)
    {
        TargetKind = targetKind;
        TargetIdentifier = targetIdentifier;
        Action = action;
    }

    public InteractionTargetKind TargetKind { get; }

    /// <summary><see cref="TargetKind"/>가 Player면 PlayerId입니다.</summary>
    public ulong TargetIdentifier { get; }

    public CharacterActionState Action { get; }
}

// ---------------------------------------------------------------- S2C (7101)

/// <summary>
/// 요청의 승인·거절만 담습니다.
/// </summary>
/// <remarks>
/// 상태는 여기서 바꾸지 않습니다(정책 A). 승인됐더라도 실제 연출은 방 전체가 함께 받는
/// <see cref="CharacterInteractionNotification"/>에서 시작합니다 — 요청자와 관찰자가
/// 같은 경로를 타야 어긋나지 않습니다.
/// </remarks>
public sealed class CharacterInteractionResponse : INetworkMessage
{
    public CharacterInteractionResponse(PacketResultCode result, CharacterActionState action)
    {
        Result = result;
        Action = action;
    }

    public PacketResultCode Result { get; }

    /// <summary>어떤 요청에 대한 응답인지 확인하기 위해 되돌려 주는 값입니다.</summary>
    public CharacterActionState Action { get; }
}

// ---------------------------------------------------------------- Broad (7102)

/// <summary>
/// 서버가 확정한 상호작용을 방 전체에 알립니다. 요청자도 포함합니다.
/// </summary>
public sealed class CharacterInteractionNotification : INetworkMessage
{
    public CharacterInteractionNotification(
        ushort actorEntityIdentifier,
        InteractionTargetKind targetKind,
        ulong targetIdentifier,
        CharacterActionState action)
    {
        ActorEntityIdentifier = actorEntityIdentifier;
        TargetKind = targetKind;
        TargetIdentifier = targetIdentifier;
        Action = action;
    }

    /// <summary>동작을 한 쪽의 Room 내부 EntityId입니다.</summary>
    public ushort ActorEntityIdentifier { get; }

    public InteractionTargetKind TargetKind { get; }
    public ulong TargetIdentifier { get; }
    public CharacterActionState Action { get; }
}

// ---------------------------------------------------------------- 코덱

internal static class InteractionCodecUtility
{
    internal static InteractionTargetKind ReadTargetKind(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        if (value > (byte)InteractionTargetKind.WorldObject)
            throw new ProtocolViolationException($"Unknown InteractionTargetKind: {value}.");
        return (InteractionTargetKind)value;
    }

    /// <summary>
    /// 모르는 Action은 <see cref="CharacterActionState.None"/>으로 강등합니다 —
    /// UDP 쪽 코덱과 같은 정책입니다. 연출값이라 세션을 끊을 이유가 없습니다.
    /// </summary>
    internal static CharacterActionState ReadAction(ref PacketReader reader)
    {
        byte value = reader.ReadUInt8();
        return value <= (byte)CharacterActionState.Emote
            ? (CharacterActionState)value
            : CharacterActionState.None;
    }
}

public sealed class CharacterInteractionRequestCodec : IPayloadCodec<CharacterInteractionRequest>
{
    public byte[] Encode(CharacterInteractionRequest message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(10);
        writer.WriteUInt8((byte)message.TargetKind);
        writer.WriteUInt64(message.TargetIdentifier);
        writer.WriteUInt8((byte)message.Action);
        return writer.ToArray();
    }

    public CharacterInteractionRequest Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        InteractionTargetKind kind = InteractionCodecUtility.ReadTargetKind(ref reader);
        ulong targetIdentifier = reader.ReadUInt64();
        CharacterActionState action = InteractionCodecUtility.ReadAction(ref reader);
        reader.EnsureFullyConsumed(nameof(CharacterInteractionRequest));
        return new CharacterInteractionRequest(kind, targetIdentifier, action);
    }
}

public sealed class CharacterInteractionResponseCodec : IPayloadCodec<CharacterInteractionResponse>
{
    public byte[] Encode(CharacterInteractionResponse message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(3);
        writer.WriteUInt16((ushort)message.Result);
        writer.WriteUInt8((byte)message.Action);
        return writer.ToArray();
    }

    public CharacterInteractionResponse Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        PacketResultCode result = reader.ReadResultCode();
        CharacterActionState action = InteractionCodecUtility.ReadAction(ref reader);
        reader.EnsureFullyConsumed(nameof(CharacterInteractionResponse));
        return new CharacterInteractionResponse(result, action);
    }
}

public sealed class CharacterInteractionNotificationCodec
    : IPayloadCodec<CharacterInteractionNotification>
{
    public byte[] Encode(CharacterInteractionNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        PacketWriter writer = new PacketWriter(12);
        writer.WriteUInt16(message.ActorEntityIdentifier);
        writer.WriteUInt8((byte)message.TargetKind);
        writer.WriteUInt64(message.TargetIdentifier);
        writer.WriteUInt8((byte)message.Action);
        return writer.ToArray();
    }

    public CharacterInteractionNotification Decode(ReadOnlyMemory<byte> payload)
    {
        PacketReader reader = new PacketReader(payload.Span);
        ushort actorEntityIdentifier = reader.ReadUInt16();
        InteractionTargetKind kind = InteractionCodecUtility.ReadTargetKind(ref reader);
        ulong targetIdentifier = reader.ReadUInt64();
        CharacterActionState action = InteractionCodecUtility.ReadAction(ref reader);
        reader.EnsureFullyConsumed(nameof(CharacterInteractionNotification));
        return new CharacterInteractionNotification(
            actorEntityIdentifier, kind, targetIdentifier, action);
    }
}
