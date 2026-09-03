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

    [Header("요청 timeout")]
    [Tooltip("로그인·방 요청처럼 사용자가 결과를 기다리는 요청의 기본 제한 시간입니다.")]
    [SerializeField, Min(0.5f)] private float _requestTimeoutSeconds = 5f;

    [Header("Vivox 연결 (비밀키 제외)")]
    [Tooltip("Unity 계정 상태와 무관하게 Vivox를 초기화하기 위한 API endpoint입니다.")]
    [SerializeField] private string _vivoxServer;
    [SerializeField] private string _vivoxDomain;
    [SerializeField] private string _vivoxIssuer;

    public string ServerHost => _serverHost;
    public int TcpServerPort => _serverPort;
    public int UdpServerPort => _udpServerPort;
    [Obsolete("Use TcpServerPort instead.")]
    public int ServerPort => _serverPort;
    public TimeSpan ConnectTimeout => TimeSpan.FromSeconds(_connectTimeoutSeconds);
    public TimeSpan RequestTimeout => TimeSpan.FromSeconds(_requestTimeoutSeconds);
    public string VivoxServer => _vivoxServer;
    public string VivoxDomain => _vivoxDomain;
    public string VivoxIssuer => _vivoxIssuer;

    public NetworkEndpoint CreateEndpoint() =>
        new NetworkEndpoint(_serverHost, _serverPort, ConnectTimeout);

    public NetworkEndpoint CreateTcpEndpoint() =>
        new NetworkEndpoint(_serverHost, _serverPort, ConnectTimeout);

    public NetworkEndpoint CreateUdpEndpoint() =>
        new NetworkEndpoint(_serverHost, _udpServerPort, ConnectTimeout);

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(_serverHost))
        {
            _serverHost = "127.0.0.1";
        }

        _serverPort = Mathf.Clamp(_serverPort, 1, 65535);
        _udpServerPort = Mathf.Clamp(_udpServerPort, 1, 65535);

    }
}
