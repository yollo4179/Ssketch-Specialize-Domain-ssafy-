using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class NetworkTestEntryPoint : MonoBehaviour
{
    private INetworkClient _network;
    private IDisposable _messageSubscription;

    // ===================================

    public TMPro.TMP_InputField ipinput;
    public TMPro.TMP_InputField portinput;


    // ===================================


    public async void onConnectButtonClick()
    {
        Connect(ipinput.text, int.Parse(portinput.text));
    }

    public async void onSendButtonClick()
    {
        await SendExampleAsync();
    }


    // ===================================

    private void Start()
    {
        AppServices services = GameInstance.Instance.Services;
        _network = services.Network;

        _messageSubscription =
            _network.Messages.Subscribe<ExamplePayload>(
                this,
                OnExamplePayloadReceived);

        _network.StateChanged += OnNetworkStateChanged;
        _network.Faulted += OnNetworkFaulted;
    }

    private async void Connect(string ip, int port)
    {
        try
        {
            if (_network.State == NetworkConnectionState.Disconnected)
            {
                var endpoint = new NetworkEndpoint(
                    ip,
                    port,
                    TimeSpan.FromSeconds(5));

                await _network.ConnectAsync(endpoint);

                Debug.Log("connected!");
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    private async Task SendExampleAsync()
    {
        Debug.Log("전송 시도중");
        await _network.SendAsync(
            new ExamplePayload(5, 10.5));
    }

    private void OnExamplePayloadReceived(ExamplePayload message)
    {
        // GameInstance.Update()에서 Pump된 후 메인 스레드에서 호출됩니다.
        Debug.Log("Message 수신");
    }

    private void OnNetworkStateChanged(NetworkConnectionState state)
    {
        Debug.Log($"Network state: {state}");
    }

    private void OnNetworkFaulted(NetworkError error)
    {
        Debug.LogError(error.Message);
    }

    private void OnDestroy()
    {
        _messageSubscription?.Dispose();

        if (_network != null)
        {
            _network.StateChanged -= OnNetworkStateChanged;
            _network.Faulted -= OnNetworkFaulted;
        }
    }
}
