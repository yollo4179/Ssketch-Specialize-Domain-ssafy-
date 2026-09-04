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
    /// TCP 규격(4바이트 헤더 <see cref="PacketHeader"/> / Little Endian)으로 동작하는 클라이언트를
    /// 만듭니다. 등록되는 패킷은 <see cref="MessageRegistry.CreateDefault"/>가 정합니다.
    /// </summary>
    /// <param name="debug">
    /// 패킷 디버그 UI가 보는 기록 스트림입니다. 비우면 이 인스턴스가 하나 만들어 씁니다 —
    /// 테스트처럼 UI가 없는 경우입니다.
    /// </param>
    public static INetworkClient Create(
        NetworkLimits limits = null,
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
            debug ?? new NetworkDebugStream());
        return new TcpNetworkClient(pipeline);
    }

    /// <summary>
    /// TCP와 동일한 DTO/codec, main-thread dispatch 규칙을 쓰되 <b>헤더는 다릅니다</b> —
    /// UDP는 8바이트(<see cref="UdpPacketHeader"/>)이고 sequence를 wire에 기록합니다.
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
            new UdpPacketEncoder(effectiveLimits),
            new UdpPacketDecoder(effectiveLimits),
            new BinaryMessageSerializer(registry),
            registry,
            new MessageDispatcher(),
            new MainThreadMessageQueue(),
            new NetworkRequestManager(),
            debug ?? new NetworkDebugStream(),
            NetworkDebugTransport.Udp,
            NetworkMessageTransport.Udp);
        return new UdpNetworkClient(pipeline);
    }
}
