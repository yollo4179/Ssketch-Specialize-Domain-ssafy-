using System;
using UnityEngine;

/// <summary>
/// 서버와 처음 붙일 때 쓰는 개발용 화면입니다(NetworkTest 씬). IP/포트를 입력해 연결하고
/// 로그인 패킷을 한 번 보내 봅니다.
///
/// 예전에는 서버 계약에 없는 임시 에코 패킷(<c>ExamplePayload</c>, 이것만 Big Endian이었음)을
/// 보냈지만, 로그인 흐름이 생기면서 그 패킷을 제거했습니다. 지금은 실제 계약 패킷인
/// <c>LoginRequest</c>(900)를 보냅니다.
///
/// 응답은 두 가지가 올 수 있어 둘 다 구독합니다.
/// - <see cref="LoginResponse"/> — 패킷을 처리하는 진짜 서버가 붙었을 때
/// - <see cref="LoginRequest"/> — 서버가 아직 에코만 할 때(보낸 바이트가 그대로 돌아온다).
///   에코가 보인다는 것은 <b>프레이밍이 맞다</b>는 뜻이라 그 자체로 유용한 신호입니다.
///
/// 이 화면은 개발용이라 <c>ProjectConfig</c> 대신 입력 필드를 씁니다. 실제 화면은
/// <c>HowToUseNetworkClasses.md</c> §6.3대로 설정에서 endpoint를 주입해야 합니다.
/// </summary>
[DisallowMultipleComponent]
public class NetworkTestEntryPoint : MonoBehaviour
{
    private INetworkClient _network;
    private readonly CompositeSubscription _subscriptions = new CompositeSubscription();

    // ===================================

    public TMPro.TMP_InputField ipinput;
    public TMPro.TMP_InputField portinput;

    [Tooltip("로그인에 사용할 닉네임입니다. 비우면 '테스터'로 보냅니다.")]
    public TMPro.TMP_InputField nicknameinput;

    // ===================================

    public void onConnectButtonClick()
    {
        if (!int.TryParse(portinput != null ? portinput.text : null, out int port))
        {
            LogPrinter.LogError("포트를 숫자로 입력하세요.");
            return;
        }

        Connect(ipinput != null ? ipinput.text : string.Empty, port);
    }

    public void onSendButtonClick() => SendLogin();

    // ===================================

    private void Start()
    {
        AppServices services = GameInstance.Instance.Services;
        _network = services.Network;

        _subscriptions.Add(_network.Messages.Subscribe<LoginResponse>(this, OnLoginResponse));
        _subscriptions.Add(_network.Messages.Subscribe<LoginRequest>(this, OnLoginRequestEchoed));

        _network.StateChanged += OnNetworkStateChanged;
        _network.Faulted += OnNetworkFaulted;
    }

    private async void Connect(string ip, int port)
    {
        try
        {
            if (_network.State != NetworkConnectionState.Disconnected)
            {
                LogPrinter.LogWarning($"연결할 수 없는 상태입니다: {_network.State}");
                return;
            }

            await _network.ConnectAsync(new NetworkEndpoint(ip, port, TimeSpan.FromSeconds(5)));
            LogPrinter.Log(LogTag.NetworkTest, $"connected! {ip}:{port}");
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
        }
    }

    private async void SendLogin()
    {
        string nickname = nicknameinput != null && !string.IsNullOrWhiteSpace(nicknameinput.text)
            ? nicknameinput.text
            : "테스터";

        try
        {
            // 규격 위반 닉네임을 서버까지 보내지 않도록 여기서도 같은 검증을 태운다.
            string validated = LoginService.ValidateNickname(nickname);

            LogPrinter.Log(LogTag.NetworkTest, $"LoginRequest(900) 전송: {validated}");
            await _network.SendAsync(new LoginRequest(validated));
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
        }
    }

    private void OnLoginResponse(LoginResponse message)
    {
        // GameInstance.Update()에서 Pump된 뒤 메인 스레드에서 호출됩니다.
        LogPrinter.Log(LogTag.NetworkTest, $"LoginResponse(901) 수신: result={message.Result}, playerId={message.PlayerIdentifier}");
    }

    private void OnLoginRequestEchoed(LoginRequest message)
    {
        LogPrinter.Log(LogTag.NetworkTest, $"보낸 LoginRequest(900)가 그대로 돌아왔습니다(에코 서버). nickname={message.Nickname} " +
                  "— 프레이밍은 맞다는 뜻입니다.");
    }

    private void OnNetworkStateChanged(NetworkConnectionState state)
    {
        LogPrinter.Log(LogTag.NetworkTest, $"Network state: {state}");
    }

    private void OnNetworkFaulted(NetworkError error)
    {
        LogPrinter.LogError($"[{error.Kind}] {error.Message}");
    }

    private void OnDestroy()
    {
        _subscriptions.Dispose();

        if (_network != null)
        {
            _network.StateChanged -= OnNetworkStateChanged;
            _network.Faulted -= OnNetworkFaulted;
        }
    }
}
