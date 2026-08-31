using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public sealed class MainMenuEntryPoint : MonoBehaviour
{
    [SerializeField] private UI_StartBG _startView;
    [SerializeField] private string _serverHost = "127.0.0.1";
    [SerializeField] private int _serverPort = 7777;
    [SerializeField] private int _udpServerPort = 7777;
    [SerializeField] private float _requestTimeoutSeconds = 5f;

    private UIManager _uiManager;
    private SceneFlowManager _sceneFlow;
    private bool _isRegistered;
    private INetworkClient _network;
    private IUdpNetworkClient _udpNetwork;
    private LoginService _loginService;
    private CancellationTokenSource _loginCancellation;

    private void Start()
    {
        if (_startView == null)
        {
            throw new InvalidOperationException(
                "MainMenuEntryPoint에 시작 화면이 연결되지 않았습니다.");
        }

        AppServices services = GameInstance.Instance.Services;
        _uiManager = services.UI;
        _sceneFlow = services.SceneFlow;
        _network = services.Network;
        _udpNetwork = services.UdpNetwork;
        _loginService = services.Login;
        _uiManager.RegisterAll(new List<UIBase> { _startView });
        _isRegistered = true;

        _startView.StartRequested += OnStartRequested;
        _startView.SettingsRequested += OnSettingsRequested;
        _startView.ExitRequested += OnExitRequested;
        _startView.ConnectRequested += OnConnectRequested;

        _uiManager.Open<UI_StartBG>();
    }

    private void OnDestroy()
    {
        if (_startView == null)
        {
            return;
        }

        _startView.StartRequested -= OnStartRequested;
        _startView.SettingsRequested -= OnSettingsRequested;
        _startView.ExitRequested -= OnExitRequested;
        _startView.ConnectRequested -= OnConnectRequested;
        _loginCancellation?.Cancel();
        _loginCancellation?.Dispose();

        if (_isRegistered && _uiManager != null)
        {
            _uiManager.Unregister(_startView);
            _isRegistered = false;
        }

        Destroy(_startView.gameObject);
    }

    private void OnStartRequested()
    {
        // View가 닉네임 패널을 표시한다. 서버 로그인 성공 전에는 씬을 전환하지 않는다.
    }

    private async void OnConnectRequested(string nickname)
    {
        if (_loginCancellation != null) return;

        _loginCancellation = new CancellationTokenSource();
        CancellationToken token = _loginCancellation.Token;
        _startView.SetConnecting(true, "서버에 연결 중...");

        try
        {
            NetworkEndpoint tcpEndpoint = new(
                _serverHost, _serverPort, TimeSpan.FromSeconds(5));
            NetworkEndpoint udpEndpoint = new(
                _serverHost, _udpServerPort, TimeSpan.FromSeconds(5));

            await Task.WhenAll(
                _loginService.ConnectAsync(tcpEndpoint, token),
                _udpNetwork.ConnectAsync(udpEndpoint, token));

            _startView.SetConnecting(true, "닉네임을 확인 중...");
            LoginResult result = await _loginService.LoginAsync(
                nickname, TimeSpan.FromSeconds(_requestTimeoutSeconds), token);

            if (!result.IsSuccess)
            {
                await DisconnectAfterLoginFailureAsync();
                _startView.ShowConnectionError(result.Message);
                return;
            }

            _sceneFlow.Load(eSceneId.Lobby);
        }
        catch (OperationCanceledException)
        {
            await DisconnectNetworksAsync(DisconnectReason.UserRequested);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            await DisconnectAfterLoginFailureAsync();
            if (_startView != null)
                _startView.ShowConnectionError("서버에 접속할 수 없습니다. 잠시 후 다시 시도해 주세요.");
        }
        finally
        {
            _loginCancellation?.Dispose();
            _loginCancellation = null;
        }
    }

    private async Task DisconnectAfterLoginFailureAsync()
    {
        await DisconnectNetworksAsync(DisconnectReason.AuthenticationFailed);
    }

    private async Task DisconnectNetworksAsync(DisconnectReason reason)
    {
        Task tcpDisconnect = _network.State != NetworkConnectionState.Disconnected
            ? _network.DisconnectAsync(reason)
            : Task.CompletedTask;
        Task udpDisconnect = _udpNetwork.State != NetworkConnectionState.Disconnected
            ? _udpNetwork.DisconnectAsync(reason)
            : Task.CompletedTask;
        await Task.WhenAll(tcpDisconnect, udpDisconnect);
    }

    private static void OnSettingsRequested()
    {
        Debug.Log("Settings UI is not implemented yet.");
    }

    private static void OnExitRequested()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
