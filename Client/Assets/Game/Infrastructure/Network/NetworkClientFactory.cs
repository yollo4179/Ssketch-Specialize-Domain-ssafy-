/// <summary>
/// 표준 네트워크 클라이언트 한 벌을 조립합니다.
///
/// <see cref="AppCompositionRoot"/>가 직접 조립하고 있었는데, 그러면 UIRoot·PrefabCatalog가
/// 있어야만 네트워크 클라이언트를 만들 수 있어 테스트에서 쓸 수 없었습니다
/// (<see cref="TcpNetworkClient"/>의 생성자는 internal이라 다른 어셈블리에서 부를 수도 없습니다).
/// 조립 절차를 여기로 모아 앱과 테스트가 <b>같은 구성</b>을 쓰도록 합니다.
/// </summary>
public static class NetworkClientFactory
{
    /// <summary>
    /// <c>PACKET_SPEC.md</c> 규격(8바이트 헤더 / Little Endian)으로 동작하는 클라이언트를
    /// 만듭니다. 등록되는 패킷은 <see cref="MessageRegistry.CreateDefault"/>가 정합니다.
    /// </summary>
    /// <param name="debug">
    /// 패킷 디버그 UI가 보는 기록 스트림입니다. 비우면 이 인스턴스가 하나 만들어 씁니다 —
    /// 테스트처럼 UI가 없는 경우입니다.
    /// </param>
    public static INetworkClient Create(
        NetworkLimits limits = null,
        HeartbeatOptions heartbeat = null,
        NetworkDebugStream debug = null)
    {
        NetworkLimits effectiveLimits = limits ?? NetworkLimits.Default;
        MessageRegistry registry = MessageRegistry.CreateDefault();

        NetworkMessagePipeline pipeline = new NetworkMessagePipeline(
            new TcpTransport(),
            new PacketEncoder(effectiveLimits),
            new PacketDecoder(effectiveLimits),
            new BinaryMessageSerializer(registry),
            registry,
            new MessageDispatcher(),
            new MainThreadMessageQueue(),
            new NetworkRequestManager(),
            debug ?? new NetworkDebugStream(),
            // 기본은 꺼짐이다. 서버가 아직 Ping(1)/Pong(2)을 처리하지 못하는데 켜 두면,
            // 지금의 에코 서버는 Ping을 그대로 되돌려 보내 응답 타입 불일치(Pong 아님)로
            // 연결이 끊긴다. 서버가 구현하면 ProjectConfig에서 간격을 5초로 올리면 된다.
            heartbeat ?? HeartbeatOptions.Disabled);
        return new TcpNetworkClient(pipeline);
    }

    /// <summary>
    /// TCP와 동일한 wire header, DTO/codec, main-thread dispatch 규칙을 사용하는 UDP 클라이언트를 만듭니다.
    /// UDP Connect는 원격 피어 고정이며 연결 handshake가 아닙니다.
    /// </summary>
    public static IUdpNetworkClient CreateUdp(
        NetworkLimits limits = null,
        NetworkDebugStream debug = null)
    {
        NetworkLimits effectiveLimits = limits ?? NetworkLimits.Default;
        MessageRegistry registry = MessageRegistry.CreateDefault();
        NetworkMessagePipeline pipeline = new NetworkMessagePipeline(
            new UdpTransport(),
            new PacketEncoder(effectiveLimits),
            new UdpPacketDecoder(effectiveLimits),
            new BinaryMessageSerializer(registry),
            registry,
            new MessageDispatcher(),
            new MainThreadMessageQueue(),
            new NetworkRequestManager(),
            debug ?? new NetworkDebugStream(),
            HeartbeatOptions.Disabled,
            NetworkDebugTransport.Udp,
            NetworkMessageTransport.Udp);
        return new UdpNetworkClient(pipeline);
    }
}
