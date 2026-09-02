using System;
using System.Threading.Tasks;
using Unity.Services.Core;
using Unity.Services.Vivox;

/// <summary>애플리케이션 코드가 정적 VivoxService에 직접 결합되지 않게 하는 SDK 경계입니다.</summary>
public interface IVivoxSdkGateway
{
    bool IsInitialized { get; }
    bool IsLoggedIn { get; }
    bool IsInputMuted { get; }
    Task InitializeAsync(IVivoxTokenProvider tokenProvider = null);
    Task LoginAsync(string displayName);
    Task LogoutAsync();
    Task JoinRoomChannelAsync(string channelName);
    Task LeaveChannelAsync(string channelName);
    Task LeaveAllChannelsAsync();
    void SetInputMuted(bool muted);
}

public sealed class VivoxSdkGateway : IVivoxSdkGateway
{
    private IVivoxService _service;

    public bool IsInitialized =>
        _service != null &&
        _service.InitializationState == VivoxInitializationState.Initialized;
    public bool IsLoggedIn => _service != null && _service.IsLoggedIn;
    public bool IsInputMuted => _service != null && _service.IsInputDeviceMuted;

    public async Task InitializeAsync(IVivoxTokenProvider tokenProvider = null)
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            await UnityServices.InitializeAsync();

        _service = VivoxService.Instance ??
            throw new InvalidOperationException("Unity Services 초기화 후 VivoxService를 찾을 수 없습니다.");

        if (tokenProvider != null)
            _service.SetTokenProvider(tokenProvider);

        if (!IsInitialized)
            await _service.InitializeAsync();
    }

    public Task LoginAsync(string displayName)
    {
        EnsureInitialized();
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Vivox 표시 이름이 필요합니다.", nameof(displayName));
        if (_service.IsLoggedIn)
            return Task.CompletedTask;

        return _service.LoginAsync(new LoginOptions
        {
            DisplayName = displayName.Trim()
        });
    }

    public Task LogoutAsync()
    {
        EnsureInitialized();
        return _service.IsLoggedIn ? _service.LogoutAsync() : Task.CompletedTask;
    }

    public Task JoinRoomChannelAsync(string channelName)
    {
        EnsureLoggedIn();
        if (string.IsNullOrWhiteSpace(channelName))
            throw new ArgumentException("Vivox 채널 이름이 필요합니다.", nameof(channelName));

        return _service.JoinGroupChannelAsync(channelName, ChatCapability.AudioOnly);
    }

    public Task LeaveChannelAsync(string channelName)
    {
        EnsureInitialized();
        if (string.IsNullOrWhiteSpace(channelName))
            throw new ArgumentException("Vivox 채널 이름이 필요합니다.", nameof(channelName));

        return _service.LeaveChannelAsync(channelName);
    }

    public Task LeaveAllChannelsAsync()
    {
        EnsureInitialized();
        return _service.LeaveAllChannelsAsync();
    }

    public void SetInputMuted(bool muted)
    {
        EnsureInitialized();
        if (muted)
            _service.MuteInputDevice();
        else
            _service.UnmuteInputDevice();
    }

    private void EnsureInitialized()
    {
        if (!IsInitialized)
            throw new InvalidOperationException("Vivox가 초기화되지 않았습니다.");
    }

    private void EnsureLoggedIn()
    {
        EnsureInitialized();
        if (!_service.IsLoggedIn)
            throw new InvalidOperationException("Vivox 채널 참가 전에 로그인이 필요합니다.");
    }
}
