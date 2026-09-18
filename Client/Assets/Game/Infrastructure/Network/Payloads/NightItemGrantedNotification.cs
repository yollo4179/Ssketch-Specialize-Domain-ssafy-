using System;

/// <summary>2200: 서버가 해당 밤에 배정한 아이템. 인벤토리 적용 명령이 아닙니다.</summary>
public sealed class NightItemGrantedNotification : INetworkMessage
{
    public NightItemGrantedNotification(uint gameLoopId, byte round, ulong playerIdentifier, uint itemDefinitionId)
    {
        GameLoopId = gameLoopId;
        Round = round;
        PlayerIdentifier = playerIdentifier;
        ItemDefinitionId = itemDefinitionId;
    }

    public uint GameLoopId { get; }
    public byte Round { get; }
    public ulong PlayerIdentifier { get; }
    public uint ItemDefinitionId { get; }
}

public sealed class NightItemGrantedNotificationCodec : IPayloadCodec<NightItemGrantedNotification>
{
    public byte[] Encode(NightItemGrantedNotification message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        Validate(message);
        var writer = new PacketWriter(17);
        writer.WriteUInt32(message.GameLoopId);
        writer.WriteUInt8(message.Round);
        writer.WriteUInt64(message.PlayerIdentifier);
        writer.WriteUInt32(message.ItemDefinitionId);
        return writer.ToArray();
    }

    public NightItemGrantedNotification Decode(ReadOnlyMemory<byte> payload)
    {
        var reader = new PacketReader(payload.Span);
        var message = new NightItemGrantedNotification(reader.ReadUInt32(), reader.ReadUInt8(),
            reader.ReadUInt64(), reader.ReadUInt32());
        reader.EnsureFullyConsumed(nameof(NightItemGrantedNotification));
        Validate(message);
        return message;
    }

    private static void Validate(NightItemGrantedNotification message)
    {
        if (message.GameLoopId == 0 || message.Round == 0 || message.PlayerIdentifier == 0 ||
            message.ItemDefinitionId < 1 || message.ItemDefinitionId > 11)
            throw new ProtocolViolationException("Invalid night item grant.");
    }
}
