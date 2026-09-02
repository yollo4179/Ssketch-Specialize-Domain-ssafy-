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

public static class VoiceChannelName
{
    private const string RoomPrefix = "room_voice_";

    public static string FromRoomId(ulong roomId)
    {
        if (roomId == 0)
            throw new ArgumentOutOfRangeException(nameof(roomId));

        return RoomPrefix + roomId;
    }
}
