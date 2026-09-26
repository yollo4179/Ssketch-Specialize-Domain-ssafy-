using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public sealed class LobbyResult<T>
{
    private LobbyResult(bool isSuccess, PacketResultCode error, T value)
    { IsSuccess = isSuccess; Error = error; Value = value; }

    public bool IsSuccess { get; }
    public PacketResultCode Error { get; }
    public T Value { get; }

    public static LobbyResult<T> Success(T value) =>
        new LobbyResult<T>(true, PacketResultCode.Success, value);
    public static LobbyResult<T> Failure(PacketResultCode error) =>
        new LobbyResult<T>(false, error, default);
}

public sealed class CreateRoomCommand
{
    public CreateRoomCommand(byte maximumPlayers, byte maxDay, string title,
        bool isPrivate, string password = "", bool isAiEvaluatorEnabled = false)
    {
        MaximumPlayers = maximumPlayers;
        MaxDay = maxDay;
        Title = title;
        IsPrivate = isPrivate;
        Password = password;
        IsAiEvaluatorEnabled = isAiEvaluatorEnabled;
    }

    public byte MaximumPlayers { get; }
    public byte MaxDay { get; }
    public string Title { get; }
    public bool IsPrivate { get; }
    public string Password { get; }
    public bool IsAiEvaluatorEnabled { get; }
}

public interface ILobbyService
{
    event Action<CreatedRoomInfo> RoomCreated;
    Task<LobbyResult<IReadOnlyList<RoomSummary>>> GetRoomsAsync(
        TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<LobbyResult<ulong>> CreateRoomAsync(CreateRoomCommand command,
        TimeSpan timeout, CancellationToken cancellationToken = default);
}

/// <summary>로비 wire DTO를 게임 코드에서 숨기는 명령 계층입니다.</summary>
public sealed class LobbyService : ILobbyService
{
    private readonly INetworkClient _network;
    private readonly UserSessionManager _session;

    public LobbyService(INetworkClient network, UserSessionManager session)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    public event Action<CreatedRoomInfo> RoomCreated;

    public async Task<LobbyResult<IReadOnlyList<RoomSummary>>> GetRoomsAsync(
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        RoomListResponse response = await _network.RequestAsync<RoomListRequest, RoomListResponse>(
            new RoomListRequest(), timeout, cancellationToken);
        return response.Result == PacketResultCode.Success
            ? LobbyResult<IReadOnlyList<RoomSummary>>.Success(
                Copy(response.Rooms ?? Array.Empty<RoomSummary>()))
            : LobbyResult<IReadOnlyList<RoomSummary>>.Failure(response.Result);
    }

    public async Task<LobbyResult<ulong>> CreateRoomAsync(CreateRoomCommand command,
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        Validate(command);
        RoomCreateResponse response = await _network.RequestAsync<RoomCreateRequest, RoomCreateResponse>(
            new RoomCreateRequest(command.MaximumPlayers, command.MaxDay,
                command.IsPrivate, command.Title.Trim(), command.IsPrivate ? command.Password : string.Empty,
                command.IsAiEvaluatorEnabled),
            timeout, cancellationToken);
        if (response.Result != PacketResultCode.Success)
            return LobbyResult<ulong>.Failure(response.Result);

        // 서버 RoomHandler는 방 생성과 동시에 요청자를 방장으로 입장시킨다.
        // 응답의 RoomId와 서버가 할당한 EntityId로 초기 snapshot을 만든다.
        RaiseRoomCreated(new CreatedRoomInfo(response.RoomIdentifier,
            _session.PlayerId, response.CreatorEntityIdentifier, _session.Nickname, command.MaximumPlayers,
            command.MaxDay, command.IsPrivate, command.Title.Trim(), response.RoomCode));
        return LobbyResult<ulong>.Success(response.RoomIdentifier);
    }

    private static void Validate(CreateRoomCommand command)
    {
        if (command == null) throw new ArgumentNullException(nameof(command));
        if (command.MaximumPlayers == 0) throw new ArgumentOutOfRangeException(nameof(command.MaximumPlayers));
        if (command.MaxDay == 0) throw new ArgumentOutOfRangeException(nameof(command.MaxDay));
        if (string.IsNullOrWhiteSpace(command.Title)) throw new ArgumentException("방 제목이 비어 있습니다.", nameof(command));
        if (Encoding.UTF8.GetByteCount(command.Title.Trim()) > LobbyProtocolLimits.MaximumRoomTitleBytes)
            throw new ArgumentException("방 제목이 서버 제한을 넘습니다.", nameof(command));
        string password = command.Password ?? string.Empty;
        if (command.IsPrivate && Encoding.UTF8.GetByteCount(password) > LobbyProtocolLimits.MaximumPasswordBytes)
            throw new ArgumentException("비밀번호가 서버 제한을 넘습니다.", nameof(command));
    }

    private void RaiseRoomCreated(CreatedRoomInfo info)
    {
        Action<CreatedRoomInfo> handlers = RoomCreated;
        if (handlers == null) return;
        foreach (Action<CreatedRoomInfo> handler in handlers.GetInvocationList())
        {
            try { handler(info); }
            catch (Exception exception) { System.Diagnostics.Debug.WriteLine(exception); }
        }
    }

    private static IReadOnlyList<RoomSummary> Copy(IReadOnlyList<RoomSummary> source)
    {
        RoomSummary[] copy = new RoomSummary[source.Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
        return Array.AsReadOnly(copy);
    }
}
