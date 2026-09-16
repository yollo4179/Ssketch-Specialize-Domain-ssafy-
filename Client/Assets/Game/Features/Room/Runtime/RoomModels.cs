using System;
using System.Collections.Generic;

public sealed class RoomPlayer
{
    public RoomPlayer(ulong id, ushort entityIdentifier, string nickname,
        bool isReady, uint skinId)
    {
        Id = id;
        EntityIdentifier = entityIdentifier;
        Nickname = nickname;
        IsReady = isReady;
        SkinId = skinId;
    }
    public ulong Id { get; }
    public ushort EntityIdentifier { get; }
    public string Nickname { get; }
    public bool IsReady { get; }
    public uint SkinId { get; }
}

public sealed class RoomSnapshot
{
    public RoomSnapshot(ulong roomId, ulong hostPlayerId, byte maximumPlayers,
        RoomState state, byte maxDay, bool isPrivate, string title,
        IReadOnlyList<RoomPlayer> players, uint roomCode = RoomCodes.Invalid)
    {
        RoomId = roomId; HostPlayerId = hostPlayerId; MaximumPlayers = maximumPlayers;
        State = state; MaxDay = maxDay; IsPrivate = isPrivate; Title = title;
        RoomCode = RoomCodes.IsValid(roomCode) ? roomCode : RoomCodes.Invalid;
        Players = players ?? throw new ArgumentNullException(nameof(players));
    }
    public ulong RoomId { get; }
    public uint RoomCode { get; }
    public ulong HostPlayerId { get; }
    public byte MaximumPlayers { get; }
    public RoomState State { get; }
    public byte MaxDay { get; }
    public bool IsPrivate { get; }
    public string Title { get; }
    public IReadOnlyList<RoomPlayer> Players { get; }
    public int PlayerCount => Players.Count;
    public bool IsFull => PlayerCount >= MaximumPlayers;

    public bool AreAllGuestsReady
    {
        get
        {
            for (int i = 0; i < Players.Count; i++)
            {
                RoomPlayer player = Players[i];
                if (player.Id != HostPlayerId && !player.IsReady)
                    return false;
            }
            return true;
        }
    }
}

public abstract class RoomChange { }
public sealed class RoomJoined : RoomChange { }
public sealed class RoomCreated : RoomChange { }
public sealed class PlayerJoined : RoomChange { public PlayerJoined(ulong id) => PlayerId = id; public ulong PlayerId { get; } }
public sealed class PlayerLeft : RoomChange { public PlayerLeft(ulong id, LeaveReasonCode reason) { PlayerId = id; Reason = reason; } public ulong PlayerId { get; } public LeaveReasonCode Reason { get; } }
public sealed class ReadyChanged : RoomChange { public ReadyChanged(ulong id, bool ready) { PlayerId = id; IsReady = ready; } public ulong PlayerId { get; } public bool IsReady { get; } }
public sealed class SkinChanged : RoomChange { public SkinChanged(ulong id, uint skinId) { PlayerId = id; SkinId = skinId; } public ulong PlayerId { get; } public uint SkinId { get; } }
public sealed class HostChanged : RoomChange { public HostChanged(ulong id) => HostPlayerId = id; public ulong HostPlayerId { get; } }
public sealed class RoomStateChanged : RoomChange
{
    public RoomStateChanged(RoomState previousState, RoomState state)
    { PreviousState = previousState; State = state; }
    public RoomState PreviousState { get; }
    public RoomState State { get; }
}

public sealed class GameStartInfo
{
    public GameStartInfo(uint serverTick, uint randomSeed, ushort sceneId)
    { ServerTick = serverTick; RandomSeed = randomSeed; SceneId = sceneId; }
    public uint ServerTick { get; }
    public uint RandomSeed { get; }
    public ushort SceneId { get; }
}

public sealed class RoomCommandResult
{
    public RoomCommandResult(PacketResultCode result) => Result = result;
    public PacketResultCode Result { get; }
    public bool IsSuccess => Result == PacketResultCode.Success;
}

/// <summary>
/// 코드 조회 결과입니다. 입장은 별도로 <c>JoinAsync</c> 를 불러야 합니다 — 1024 는
/// 방을 찾기만 합니다.
/// </summary>
public sealed class RoomFindResult
{
    public RoomFindResult(PacketResultCode result, ulong roomIdentifier)
    {
        Result = result;
        RoomIdentifier = roomIdentifier;
    }
    public PacketResultCode Result { get; }
    public ulong RoomIdentifier { get; }
    public bool IsSuccess => Result == PacketResultCode.Success;
}

public sealed class RoomExitedInfo
{
    public RoomExitedInfo(LeaveReasonCode reason) => Reason = reason;
    public LeaveReasonCode Reason { get; }
}

/// <summary>
/// 서버의 방 생성 성공은 생성자를 즉시 방장으로 입장시킵니다. 생성 응답에 전체 방
/// snapshot이 없으므로 생성 명령과 로그인 세션으로 복원할 수 있는 초기 상태입니다.
/// </summary>
public sealed class CreatedRoomInfo
{
    public CreatedRoomInfo(ulong roomId, ulong hostPlayerId, ushort hostEntityIdentifier,
        string hostNickname,
        byte maximumPlayers, byte maxDay, bool isPrivate, string title,
        uint roomCode = RoomCodes.Invalid)
    {
        RoomId = roomId;
        HostPlayerId = hostPlayerId;
        HostEntityIdentifier = hostEntityIdentifier;
        HostNickname = hostNickname;
        MaximumPlayers = maximumPlayers;
        MaxDay = maxDay;
        IsPrivate = isPrivate;
        Title = title;
        RoomCode = RoomCodes.IsValid(roomCode) ? roomCode : RoomCodes.Invalid;
    }

    public ulong RoomId { get; }
    public ulong HostPlayerId { get; }
    public ushort HostEntityIdentifier { get; }
    public string HostNickname { get; }
    public byte MaximumPlayers { get; }
    public byte MaxDay { get; }
    public bool IsPrivate { get; }
    public string Title { get; }
    public uint RoomCode { get; }
}
