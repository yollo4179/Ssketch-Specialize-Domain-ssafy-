using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine;

/// <summary>애플리케이션 코드가 정적 VivoxService에 직접 결합되지 않게 하는 SDK 경계입니다.</summary>
public interface IVivoxSdkGateway : IDisposable
{
    bool IsInitialized { get; }
    bool IsLoggedIn { get; }
    bool IsInputMuted { get; }
    IReadOnlyList<string> OutputDeviceNames { get; }
    IReadOnlyList<string> InputDeviceNames { get; }
    event Action<VoiceParticipantSnapshot> ParticipantChanged;
    event Action<string, string> ParticipantRemoved;
    Task InitializeAsync(IVivoxTokenProvider tokenProvider = null);
    Task LoginAsync(string playerId, string displayName);
    Task LogoutAsync();
    Task JoinRoomChannelAsync(string channelName);
    Task LeaveChannelAsync(string channelName);
    Task LeaveAllChannelsAsync();
    void SetInputMuted(bool muted);
    Task SetOutputDeviceAsync(string deviceName);
    Task SetInputDeviceAsync(string deviceName);
    void SetOutputVolume(int percent);
}

public sealed class VivoxSdkGateway : IVivoxSdkGateway
{
    private const string DefaultSystemDevice = "Default System Device";
    // Vivox 16.11.0의 공개 확장 메서드는 연결값만 덮어쓰므로, 에디터의
    // Settings.json에 남은 Test Mode도 서버 토큰 경로에 맞게 명시적으로 끈다.
    private const string VivoxTestModeOption = "com.unity.services.vivox.is-test-mode";
    private readonly string _server;
    private readonly string _domain;
    private readonly string _issuer;
    private IVivoxService _service;
    private readonly Dictionary<VivoxParticipant, Action> _participantHandlers =
        new Dictionary<VivoxParticipant, Action>();
    private bool _eventsAttached;

    public bool IsInitialized =>
        _service != null &&
        _service.InitializationState == VivoxInitializationState.Initialized;
    public bool IsLoggedIn => _service != null && _service.IsLoggedIn;
    public bool IsInputMuted => _service != null && _service.IsInputDeviceMuted;
    public IReadOnlyList<string> OutputDeviceNames => GetOutputDeviceNames();
    public IReadOnlyList<string> InputDeviceNames => GetInputDeviceNames();
    public event Action<VoiceParticipantSnapshot> ParticipantChanged;
    public event Action<string, string> ParticipantRemoved;

    public VivoxSdkGateway(string server, string domain, string issuer)
    {
        _server = RequiredCredential(server, nameof(server));
        _domain = RequiredCredential(domain, nameof(domain));
        _issuer = RequiredCredential(issuer, nameof(issuer));
    }

    public async Task InitializeAsync(IVivoxTokenProvider tokenProvider = null)
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            var options = new InitializationOptions();
            options.SetVivoxCredentials(_server, _domain, _issuer);
            options.SetOption(VivoxTestModeOption, false);
            await UnityServices.InitializeAsync(options);
        }

        _service = VivoxService.Instance ??
            throw new InvalidOperationException("Unity Services 초기화 후 VivoxService를 찾을 수 없습니다.");
        AttachEvents();

        if (tokenProvider != null)
            _service.SetTokenProvider(tokenProvider);

        if (!IsInitialized)
            await _service.InitializeAsync();
    }

    public Task LoginAsync(string playerId, string displayName)
    {
        EnsureInitialized();
        if (string.IsNullOrWhiteSpace(playerId))
            throw new ArgumentException("Vivox 사용자 식별자가 필요합니다.", nameof(playerId));
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Vivox 표시 이름이 필요합니다.", nameof(displayName));
        if (_service.IsLoggedIn)
            return Task.CompletedTask;

        return _service.LoginAsync(new LoginOptions
        {
            PlayerId = playerId.Trim(),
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

    public Task SetOutputDeviceAsync(string deviceName)
    {
        if (!IsInitialized)
            return Task.CompletedTask;
        // An empty setting means "let Vivox use the system default". Do not send
        // a request for the synthetic default device while the device list is
        // being refreshed; Vivox can reject that stale object with error 1001.
        if (string.IsNullOrWhiteSpace(deviceName))
            return Task.CompletedTask;

        string target = deviceName;
        foreach (VivoxOutputDevice device in _service.AvailableOutputDevices)
        {
            if (string.Equals(device.DeviceName, target, StringComparison.Ordinal))
                return SetOutputDeviceSafelyAsync(device);
        }

        // A saved device can disappear after a USB/Bluetooth device change.
        // Keep the current/system device instead of applying an invalid object.
        return Task.CompletedTask;
    }

    public Task SetInputDeviceAsync(string deviceName)
    {
        if (!IsInitialized)
            return Task.CompletedTask;
        // An empty setting means "let Vivox use the system default". Do not
        // explicitly set Default System Device during device-list refreshes.
        if (string.IsNullOrWhiteSpace(deviceName))
            return Task.CompletedTask;

        string target = deviceName;
        foreach (VivoxInputDevice device in _service.AvailableInputDevices)
        {
            if (string.Equals(device.DeviceName, target, StringComparison.Ordinal))
                return SetInputDeviceSafelyAsync(device);
        }

        // A saved device can disappear after a USB/Bluetooth device change.
        // Keep the current/system device instead of applying an invalid object.
        return Task.CompletedTask;
    }

    private async Task SetOutputDeviceSafelyAsync(VivoxOutputDevice device)
    {
        try
        {
            await _service.SetActiveOutputDeviceAsync(device);
        }
        catch (VivoxApiException exception) when (IsMissingDeviceException(exception))
        {
            LogPrinter.LogWarning("Vivox 출력 장치가 갱신되어 선택한 장치를 적용하지 못했습니다. 시스템 기본 출력 장치를 사용합니다.");
        }
    }

    private async Task SetInputDeviceSafelyAsync(VivoxInputDevice device)
    {
        try
        {
            await _service.SetActiveInputDeviceAsync(device);
        }
        catch (VivoxApiException exception) when (IsMissingDeviceException(exception))
        {
            LogPrinter.LogWarning("Vivox 입력 장치가 갱신되어 선택한 마이크를 적용하지 못했습니다. 현재 마이크 목록을 유지합니다.");
        }
    }

    private static bool IsMissingDeviceException(VivoxApiException exception) =>
        exception != null &&
        exception.Message.IndexOf("Target Object Does Not Exist", StringComparison.OrdinalIgnoreCase) >= 0;

    public void SetOutputVolume(int percent)
    {
        if (IsInitialized)
            _service.SetOutputDeviceVolume(Math.Max(-50, Math.Min(50, percent - 50)));
    }

    private IReadOnlyList<string> GetOutputDeviceNames()
    {
        if (!IsInitialized)
            return Array.Empty<string>();
        var names = new List<string>();
        foreach (VivoxOutputDevice device in _service.AvailableOutputDevices)
            if (!string.Equals(device.DeviceName, DefaultSystemDevice, StringComparison.Ordinal))
                names.Add(device.DeviceName);
        return names;
    }

    private IReadOnlyList<string> GetInputDeviceNames()
    {
        if (!IsInitialized)
            return Array.Empty<string>();
        var names = new List<string>();
        foreach (VivoxInputDevice device in _service.AvailableInputDevices)
            if (!string.Equals(device.DeviceName, DefaultSystemDevice, StringComparison.Ordinal))
                names.Add(device.DeviceName);
        return names;
    }

    public void Dispose()
    {
        if (_service != null && _eventsAttached)
        {
            _service.ParticipantAddedToChannel -= OnParticipantAdded;
            _service.ParticipantRemovedFromChannel -= OnParticipantRemoved;
        }
        foreach (KeyValuePair<VivoxParticipant, Action> pair in _participantHandlers)
            DetachParticipant(pair.Key, pair.Value);
        _participantHandlers.Clear();
        _eventsAttached = false;
        ParticipantChanged = null;
        ParticipantRemoved = null;
    }

    private void AttachEvents()
    {
        if (_eventsAttached) return;
        _service.ParticipantAddedToChannel += OnParticipantAdded;
        _service.ParticipantRemovedFromChannel += OnParticipantRemoved;
        _eventsAttached = true;
    }

    private void OnParticipantAdded(VivoxParticipant participant)
    {
        if (participant == null || _participantHandlers.ContainsKey(participant)) return;
        Action changed = () => ParticipantChanged?.Invoke(Map(participant));
        _participantHandlers.Add(participant, changed);
        participant.ParticipantSpeechDetected += changed;
        participant.ParticipantMuteStateChanged += changed;
        participant.ParticipantAudioStateChanged += changed;
        ParticipantChanged?.Invoke(Map(participant));
    }

    private void OnParticipantRemoved(VivoxParticipant participant)
    {
        if (participant == null) return;
        if (_participantHandlers.TryGetValue(participant, out Action changed))
        {
            DetachParticipant(participant, changed);
            _participantHandlers.Remove(participant);
        }
        ParticipantRemoved?.Invoke(participant.PlayerId, participant.ChannelName);
    }

    private static void DetachParticipant(VivoxParticipant participant, Action changed)
    {
        participant.ParticipantSpeechDetected -= changed;
        participant.ParticipantMuteStateChanged -= changed;
        participant.ParticipantAudioStateChanged -= changed;
    }

    private static VoiceParticipantSnapshot Map(VivoxParticipant participant) =>
        new VoiceParticipantSnapshot(
            participant.PlayerId,
            participant.DisplayName,
            participant.ChannelName,
            participant.SpeechDetected,
            participant.IsMuted,
            participant.IsSelf);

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

    private static string RequiredCredential(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Vivox 연결 설정이 필요합니다.", parameterName);
        return value.Trim();
    }
}
