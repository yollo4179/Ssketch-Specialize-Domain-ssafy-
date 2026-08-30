using System;

public enum NetworkDebugDirection { Receive, Send }

public enum NetworkDebugDomain
{
    All, Authentication, Lobby, Room, PlayerMovement, Combat, Drawing,
    Voting, GameFlow, System, Unknown
}

public enum NetworkDebugRecordStatus
{
    Received, SendPending, Sent, SerializationFailed, DeserializationFailed, SendFailed
}

public sealed class NetworkDebugRecord
{
    public NetworkDebugRecord(long recordId, DateTimeOffset timestamp,
        NetworkDebugDirection direction, NetworkDebugDomain domain, PacketId packetId,
        uint sequence, int payloadSize, string payloadTypeName, string payloadSummary,
        string payloadDetail, string rawHex, NetworkDebugRecordStatus status,
        string errorMessage)
    {
        RecordId = recordId;
        Timestamp = timestamp;
        Direction = direction;
        Domain = domain;
        PacketId = packetId;
        Sequence = sequence;
        PayloadSize = payloadSize;
        PayloadTypeName = payloadTypeName ?? string.Empty;
        PayloadSummary = payloadSummary ?? string.Empty;
        PayloadDetail = payloadDetail ?? string.Empty;
        RawHex = rawHex ?? string.Empty;
        Status = status;
        ErrorMessage = errorMessage ?? string.Empty;
    }

    public long RecordId { get; }
    public DateTimeOffset Timestamp { get; }
    public NetworkDebugDirection Direction { get; }
    public NetworkDebugDomain Domain { get; }
    public PacketId PacketId { get; }
    public uint Sequence { get; }
    public int PayloadSize { get; }
    public string PayloadTypeName { get; }
    public string PayloadSummary { get; }
    public string PayloadDetail { get; }
    public string RawHex { get; }
    public NetworkDebugRecordStatus Status { get; }
    public string ErrorMessage { get; }

    public NetworkDebugRecord WithStatus(NetworkDebugRecordStatus status, string errorMessage = null) =>
        new NetworkDebugRecord(RecordId, Timestamp, Direction, Domain, PacketId, Sequence,
            PayloadSize, PayloadTypeName, PayloadSummary, PayloadDetail, RawHex, status,
            errorMessage ?? ErrorMessage);
}
