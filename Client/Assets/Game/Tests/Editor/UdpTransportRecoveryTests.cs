using System;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using NUnit.Framework;

/// <summary>서버의 짧은 재시작이 연결형 UDP 수명을 끝내지 않는지 실제 소켓으로 검증합니다.</summary>
public sealed class UdpTransportRecoveryTests
{
    [Test]
    public void 서버가_재시작되어도_기존_UDP_소켓으로_송수신을_재개한다()
    {
        UdpClient server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        int port = ((IPEndPoint)server.Client.LocalEndPoint).Port;
        IUdpNetworkClient client = NetworkClientFactory.CreateUdp(new NetworkLimits(
            UdpPacketHeader.RecommendedMaxPayloadSize,
            UdpPacketHeader.RecommendedMaxDatagramSize));

        try
        {
            NetworkTestPump.Run(client, () => client.ConnectAsync(
                new NetworkEndpoint("127.0.0.1", port, TimeSpan.FromSeconds(2))));

            Task<UdpReceiveResult> firstReceive = server.ReceiveAsync();
            SendProbe(client, 1u);
            UdpReceiveResult first = Await(firstReceive, "재시작 전 probe를 받지 못했다.");
            AssertPacket(first.Buffer, 2505);

            server.Close();
            server = null;

            // 닫힌 포트로 보내 Windows의 ICMP Port Unreachable 경로를 발생시킵니다.
            // 예전 구현은 다음 ReceiveAsync의 WSAECONNRESET으로 수신 루프를 끝냈습니다.
            SendProbe(client, 2u);
            NetworkTestPump.For(client, 100);
            Assert.AreEqual(NetworkConnectionState.Connected, client.State,
                "서버의 짧은 중단을 UDP 연결 종료로 처리했다.");

            server = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
            Task<UdpReceiveResult> resumedReceive = server.ReceiveAsync();
            SendProbe(client, 3u);
            UdpReceiveResult resumed = Await(
                resumedReceive, "서버 재시작 뒤 기존 UDP 소켓에서 송신이 재개되지 않았다.");
            AssertPacket(resumed.Buffer, 2505);
        }
        finally
        {
            if (client != null)
                NetworkTestPump.Run(client, () => client.DisposeAsync().AsTask(), 2000);
            server?.Close();
        }
    }

    private static void SendProbe(IUdpNetworkClient client, uint probeIdentifier) =>
        NetworkTestPump.Run(client, () => client.SendAsync(new HostClockProbeRequest(
            new HostWorldContext(1u, 1u, 1u),
            probeIdentifier,
            1u,
            probeIdentifier * 1_000UL)).AsTask());

    private static UdpReceiveResult Await(Task<UdpReceiveResult> receive, string failure)
    {
        Assert.IsTrue(receive.Wait(TimeSpan.FromSeconds(2)), failure);
        return receive.GetAwaiter().GetResult();
    }

    private static void AssertPacket(byte[] datagram, ushort expectedPacketIdentifier)
    {
        Assert.GreaterOrEqual(datagram.Length, UdpPacketHeader.Size);
        Assert.AreEqual(datagram.Length,
            BinaryPrimitives.ReadUInt16LittleEndian(datagram.AsSpan(0, 2)));
        Assert.AreEqual(expectedPacketIdentifier,
            BinaryPrimitives.ReadUInt16LittleEndian(datagram.AsSpan(2, 2)));
    }
}
