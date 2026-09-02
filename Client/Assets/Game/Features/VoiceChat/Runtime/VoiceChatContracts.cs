using System;

public enum VoiceChatState
{
    Uninitialized,
    Initializing,
    LoggedOut,
    LoggingIn,
    Ready,
    JoiningChannel,
    JoinedChannel,
    LeavingChannel,
    Faulted
}

/// <summary>UI와 화면 진입점이 Vivox SDK 타입에 의존하지 않고 읽는 음성 상태입니다.</summary>
public sealed class VoiceChatSnapshot
{
    public VoiceChatSnapshot(
        VoiceChatState state,
        ulong playerId = 0,
        ulong roomId = 0,
        string channelName = "",
        bool isInputMuted = false,
        string error = "")
    {
        State = state;
        PlayerId = playerId;
        RoomId = roomId;
        ChannelName = channelName ?? string.Empty;
        IsInputMuted = isInputMuted;
        Error = error ?? string.Empty;
    }

    public VoiceChatState State { get; }
    public ulong PlayerId { get; }
    public ulong RoomId { get; }
    public string ChannelName { get; }
    public bool IsInputMuted { get; }
    public string Error { get; }
    public bool IsInChannel => State == VoiceChatState.JoinedChannel && RoomId != 0;
}

public sealed class VoiceParticipantSnapshot
{
    public VoiceParticipantSnapshot(
        string vivoxPlayerId,
        string displayName,
        string channelName,
        bool isSpeaking,
        bool isMuted,
        bool isSelf)
    {
        VivoxPlayerId = vivoxPlayerId ?? string.Empty;
        DisplayName = displayName ?? string.Empty;
        ChannelName = channelName ?? string.Empty;
        IsSpeaking = isSpeaking;
        IsMuted = isMuted;
        IsSelf = isSelf;
        GamePlayerId = ulong.TryParse(VivoxPlayerId, out ulong playerId) ? playerId : 0UL;
    }

    public string VivoxPlayerId { get; }
    public ulong GamePlayerId { get; }
    public string DisplayName { get; }
    public string ChannelName { get; }
    public bool IsSpeaking { get; }
    public bool IsMuted { get; }
    public bool IsSelf { get; }
}

public static class VoiceChannelName
{
    private const string RoomPrefix = "room_";

    public static string FromRoomId(ulong roomId)
    {
        if (roomId == 0)
            throw new ArgumentOutOfRangeException(nameof(roomId));

        return RoomPrefix + roomId;
    }
}
