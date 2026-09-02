using System;
using UnityEngine;

/// <summary>
/// 앱 전역 설정입니다. 지금은 서버 접속 정보만 들고 있습니다.
///
/// <c>HowToUseNetworkClasses.md</c> §6.3: host와 port를 UI 코드에 하드코딩하지 않고 설정에서
/// 주입한다. <c>NetworkTestEntryPoint</c>가 입력 필드로 직접 받고 있는 것은 개발용 임시 경로이며,
/// 실제 화면은 이 에셋을 참조해야 합니다.
/// </summary>
[CreateAssetMenu(fileName = "ProjectConfig", menuName = "Game/App/Project Config")]
public sealed class ProjectConfig : ScriptableObject
{
    /// <summary>C++ 서버 <c>Server.cpp</c>의 <c>listener.Start(10'000)</c>와 같은 값입니다.</summary>
    public const int DefaultServerPort = 10000;

    [Header("서버 접속 (PACKET_SPEC.md)")]
    [SerializeField] private string _serverHost = "127.0.0.1";
    [SerializeField] private int _serverPort = DefaultServerPort;
    [SerializeField] private int _udpServerPort = DefaultServerPort;
    [SerializeField, Min(0.1f)] private float _connectTimeoutSeconds = 5f;

    [Header("연결 유지 확인 (TCPNetworkStructure.md §11.1)")]
    [Tooltip("Ping을 보내는 간격(초)입니다. 0이면 heartbeat를 끕니다. "
        + "서버가 Ping(1)/Pong(2)을 구현하기 전까지는 0으로 두세요 - 켜 두면 응답을 받지 못해 "
        + "연결이 끊깁니다. 구현되면 5로 올리는 것이 명세 기본값입니다.")]
    [SerializeField, Min(0f)] private float _heartbeatIntervalSeconds;

    [Tooltip("Pong을 기다리는 시간(초)입니다. 넘기면 연결 장애로 판단합니다. 간격보다 커야 합니다.")]
    [SerializeField, Min(0f)] private float _heartbeatTimeoutSeconds = 15f;

    [Header("요청 timeout")]
    [Tooltip("로그인·방 요청처럼 사용자가 결과를 기다리는 요청의 기본 제한 시간입니다.")]
    [SerializeField, Min(0.5f)] private float _requestTimeoutSeconds = 5f;

    public string ServerHost => _serverHost;
    public int TcpServerPort => _serverPort;
    public int UdpServerPort => _udpServerPort;
    [Obsolete("Use TcpServerPort instead.")]
    public int ServerPort => _serverPort;
    public TimeSpan ConnectTimeout => TimeSpan.FromSeconds(_connectTimeoutSeconds);
    public TimeSpan RequestTimeout => TimeSpan.FromSeconds(_requestTimeoutSeconds);

    public NetworkEndpoint CreateEndpoint() =>
        new NetworkEndpoint(_serverHost, _serverPort, ConnectTimeout);

    public NetworkEndpoint CreateTcpEndpoint() =>
        new NetworkEndpoint(_serverHost, _serverPort, ConnectTimeout);

    public NetworkEndpoint CreateUdpEndpoint() =>
        new NetworkEndpoint(_serverHost, _udpServerPort, ConnectTimeout);

    public HeartbeatOptions CreateHeartbeatOptions() =>
        _heartbeatIntervalSeconds <= 0f
            ? HeartbeatOptions.Disabled
            : new HeartbeatOptions(
                TimeSpan.FromSeconds(_heartbeatIntervalSeconds),
                TimeSpan.FromSeconds(_heartbeatTimeoutSeconds));

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(_serverHost))
        {
            _serverHost = "127.0.0.1";
        }

        _serverPort = Mathf.Clamp(_serverPort, 1, 65535);
        _udpServerPort = Mathf.Clamp(_udpServerPort, 1, 65535);

        // timeout이 간격보다 짧으면 다음 Ping을 보내기도 전에 이전 Ping이 만료돼
        // 정상 연결도 끊긴다. 인스펙터에서 바로 잡아 준다.
        if (_heartbeatIntervalSeconds > 0f && _heartbeatTimeoutSeconds <= _heartbeatIntervalSeconds)
        {
            _heartbeatTimeoutSeconds = _heartbeatIntervalSeconds * 3f;
        }
    }
}
