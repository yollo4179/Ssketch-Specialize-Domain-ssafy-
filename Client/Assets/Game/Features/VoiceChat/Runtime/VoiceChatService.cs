using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Vivox;
using UnityEngine;

public interface IVoiceChatService : IDisposable
{
    VoiceChatSnapshot Current { get; }
    IReadOnlyList<VoiceParticipantSnapshot> Participants { get; }
    event Action<VoiceChatSnapshot> Changed;
    event Action ParticipantsChanged;
    Task EnsureLoggedInAsync(CancellationToken cancellationToken = default);
    Task SynchronizeRoomAsync(ulong roomId, CancellationToken cancellationToken = default);
    void SetInputMuted(bool muted);
}

/// <summary>게임 로그인 세션과 Vivox 초기화·로그인 수명을 연결합니다.</summary>
public sealed class VoiceChatService : IVoiceChatService
{
    private readonly IVivoxSdkGateway _vivox;
    private readonly UserSessionManager _session;
    private readonly IRoomService _room;
    private readonly IUnityAuthenticationGateway _fallbackAuthentication;
    private readonly IVivoxTokenProvider _tokenProvider;
    private readonly SemaphoreSlim _lifecycle = new SemaphoreSlim(1, 1);
    private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
    private bool _disposed;
    private readonly Dictionary<string, VoiceParticipantSnapshot> _participants =
        new Dictionary<string, VoiceParticipantSnapshot>();

    public VoiceChatService(
        IVivoxSdkGateway vivox,
        UserSessionManager session,
        IRoomService room,
        IUnityAuthenticationGateway fallbackAuthentication,
        IVivoxTokenProvider tokenProvider = null)
    {
        _vivox = vivox ?? throw new ArgumentNullException(nameof(vivox));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _tokenProvider = tokenProvider;
        _fallbackAuthentication = fallbackAuthentication;
        if (_tokenProvider == null && _fallbackAuthentication == null)
            throw new ArgumentException("Vivox 토큰 공급자 또는 개발용 인증이 필요합니다.");
        Current = new VoiceChatSnapshot(VoiceChatState.Uninitialized);

        _session.Changed += OnSessionChanged;
        _room.Changed += OnRoomChanged;
        _room.Exited += OnRoomExited;
        _vivox.ParticipantChanged += OnParticipantChanged;
        _vivox.ParticipantRemoved += OnParticipantRemoved;
        if (_session.IsAuthenticated)
            _ = EnsureLoggedInSafelyAsync();
    }

    public VoiceChatSnapshot Current { get; private set; }
    public IReadOnlyList<VoiceParticipantSnapshot> Participants =>
        new List<VoiceParticipantSnapshot>(_participants.Values).AsReadOnly();
    public event Action<VoiceChatSnapshot> Changed;
    public event Action ParticipantsChanged;

    public async Task EnsureLoggedInAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (!_session.IsAuthenticated || _session.PlayerId == 0)
            throw new InvalidOperationException("Vivox 로그인 전에 게임 서버 로그인이 필요합니다.");

        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, _lifetime.Token);
        await _lifecycle.WaitAsync(linkedCancellation.Token);
        try
        {
            ThrowIfDisposed();
            ulong playerId = _session.PlayerId;
            string nickname = _session.Nickname;

            if (_vivox.IsLoggedIn && Current.PlayerId == playerId)
                return;

            SetState(VoiceChatState.Initializing, playerId);
            await _vivox.InitializeAsync(_tokenProvider);
            linkedCancellation.Token.ThrowIfCancellationRequested();

            // C++ 토큰 공급자가 준비되기 전에는 Dashboard 검증용 익명 인증을 사용합니다.
            if (_tokenProvider == null)
                await _fallbackAuthentication.EnsureSignedInAsync(playerId);
            linkedCancellation.Token.ThrowIfCancellationRequested();

            SetState(VoiceChatState.LoggingIn, playerId);
            await _vivox.LoginAsync(playerId.ToString(), nickname);
            linkedCancellation.Token.ThrowIfCancellationRequested();
            SetState(VoiceChatState.Ready, playerId);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            SetState(VoiceChatState.Faulted, _session.PlayerId, error: exception.Message);
            throw;
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _session.Changed -= OnSessionChanged;
        _room.Changed -= OnRoomChanged;
        _room.Exited -= OnRoomExited;
        _vivox.ParticipantChanged -= OnParticipantChanged;
        _vivox.ParticipantRemoved -= OnParticipantRemoved;
        _lifetime.Cancel();
        _ = LogoutSafelyAsync();
    }

    private void OnSessionChanged()
    {
        if (_disposed)
            return;

        if (_session.IsAuthenticated)
            _ = EnsureLoggedInSafelyAsync();
        else
            _ = LogoutSafelyAsync();
    }

    private async Task EnsureLoggedInSafelyAsync()
    {
        try
        {
            await EnsureLoggedInAsync(_lifetime.Token);
            RoomSnapshot room = _room.Current;
            if (room != null)
                await SynchronizeRoomAsync(room.RoomId, _lifetime.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
        }
    }

    public async Task SynchronizeRoomAsync(
        ulong roomId,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, _lifetime.Token);
        await _lifecycle.WaitAsync(linkedCancellation.Token);
        try
        {
            if (!_vivox.IsLoggedIn)
                return;
            if (Current.State == VoiceChatState.JoinedChannel && Current.RoomId == roomId)
                return;

            if (!string.IsNullOrEmpty(Current.ChannelName))
            {
                SetState(VoiceChatState.LeavingChannel,
                    _session.PlayerId, Current.RoomId, Current.ChannelName);
                await _vivox.LeaveChannelAsync(Current.ChannelName);
                ClearParticipants();
                linkedCancellation.Token.ThrowIfCancellationRequested();
            }

            if (roomId == 0)
            {
                SetState(VoiceChatState.Ready, _session.PlayerId);
                return;
            }

            string channelName = VoiceChannelName.FromRoomId(roomId);
            SetState(VoiceChatState.JoiningChannel,
                _session.PlayerId, roomId, channelName);
            await _vivox.JoinRoomChannelAsync(channelName);
            linkedCancellation.Token.ThrowIfCancellationRequested();
            SetState(VoiceChatState.JoinedChannel,
                _session.PlayerId, roomId, channelName);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            SetState(VoiceChatState.Faulted,
                _session.PlayerId, roomId, Current.ChannelName, exception.Message);
            throw;
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    public void SetInputMuted(bool muted)
    {
        ThrowIfDisposed();
        _vivox.SetInputMuted(muted);
        SetState(Current.State, Current.PlayerId,
            Current.RoomId, Current.ChannelName, Current.Error);
    }

    private void OnRoomChanged(RoomSnapshot room, RoomChange change)
    {
        if (_disposed || room == null) return;
        _ = SynchronizeRoomSafelyAsync(room.RoomId);
    }

    private void OnRoomExited(RoomExitedInfo info)
    {
        if (_disposed) return;
        _ = SynchronizeRoomSafelyAsync(0);
    }

    private async Task SynchronizeRoomSafelyAsync(ulong roomId)
    {
        try
        {
            await SynchronizeRoomAsync(roomId, _lifetime.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
        }
    }

    private void OnParticipantChanged(VoiceParticipantSnapshot participant)
    {
        if (_disposed || participant == null) return;
        _participants[ParticipantKey(participant.VivoxPlayerId, participant.ChannelName)] = participant;
        ParticipantsChanged?.Invoke();
    }

    private void OnParticipantRemoved(string vivoxPlayerId, string channelName)
    {
        if (_disposed) return;
        if (_participants.Remove(ParticipantKey(vivoxPlayerId, channelName)))
            ParticipantsChanged?.Invoke();
    }

    private void ClearParticipants()
    {
        if (_participants.Count == 0) return;
        _participants.Clear();
        ParticipantsChanged?.Invoke();
    }

    private static string ParticipantKey(string playerId, string channelName) =>
        (channelName ?? string.Empty) + "\n" + (playerId ?? string.Empty);

    private async Task LogoutSafelyAsync()
    {
        try
        {
            await _lifecycle.WaitAsync();
            try
            {
                if (_vivox.IsLoggedIn)
                    await _vivox.LogoutAsync();
                _fallbackAuthentication?.SignOut();
                SetState(VoiceChatState.LoggedOut);
            }
            finally
            {
                _lifecycle.Release();
            }
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
        }
    }

    private void SetState(
        VoiceChatState state,
        ulong playerId = 0,
        ulong roomId = 0,
        string channelName = "",
        string error = "")
    {
        Current = new VoiceChatSnapshot(
            state,
            playerId,
            roomId,
            channelName,
            _vivox.IsInitialized && _vivox.IsInputMuted,
            error: error);
        LogPrinter.Log(LogTag.VoiceChat, string.IsNullOrEmpty(error)
            ? $"[VoiceChat] 상태={state} player_id={playerId} room_id={roomId} channel={channelName}"
            : $"[VoiceChat] 상태={state} player_id={playerId} room_id={roomId} error={error}");
        Changed?.Invoke(Current);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(VoiceChatService));
    }
}
