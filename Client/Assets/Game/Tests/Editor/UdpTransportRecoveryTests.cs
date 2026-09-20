using System;
using System.Buffers.Binary;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using NUnit.Framework;

/// <summary>서버의 짧은 재시작이 연결형 UDP 수명을 끝내지 않는지 실제 소켓으로 검증합니다.</summary>
public sealed class UdpTransportRecoveryTests
{
    [Test]
    public void _2001은_Update_Pump보다_먼저_전용_Pump에서_한번만_발행된다()
    {
        UdpClient server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        int port = ((IPEndPoint)server.Client.LocalEndPoint).Port;
        NetworkDebugStream debug = new NetworkDebugStream
        {
            IsHighFrequencyCaptureEnabled = false,
            IsPlayerInputBatchDetailCaptureEnabled = false
        };
        IUdpNetworkClient client = NetworkClientFactory.CreateUdp(new NetworkLimits(
            UdpPacketHeader.RecommendedMaxPayloadSize,
            UdpPacketHeader.RecommendedMaxDatagramSize), debug);

        try
        {
            // UDP Connect는 게임 메시지 응답을 기다리지 않으므로 별도 작업에서 완료하고,
            // 이 구간에는 일반 Update Pump를 끼우지 않는 과정입니다.
            Task connect = Task.Run(() => client.ConnectAsync(new NetworkEndpoint(
                "127.0.0.1",
                port,
                TimeSpan.FromSeconds(2))));
            Assert.IsTrue(connect.Wait(TimeSpan.FromSeconds(2)), "UDP 연결이 완료되지 않았다.");
            connect.GetAwaiter().GetResult();

            // 먼저 송신해 서버가 연결형 UDP 클라이언트의 실제 로컬 endpoint를 아는 과정입니다.
            Task<UdpReceiveResult> endpointProbe = server.ReceiveAsync();
            SendProbe(client, 1u);
            UdpReceiveResult probe = Await(endpointProbe, "클라이언트 endpoint를 확인하지 못했다.");

            PlayerInputBatchNotification received = null;
            int published = 0;
            using IDisposable subscription =
                client.Messages.Subscribe<PlayerInputBatchNotification>(message =>
                {
                    received = message;
                    published++;
                });

            HostWorldContext world = new HostWorldContext(7u, 1u, 1u);
            PlayerInputBatchNotification notification = new PlayerInputBatchNotification(
                world,
                3u,
                new[]
                {
                    new PlayerInputCommand(
                        1000u,
                        127,
                        0,
                        0,
                        0,
                        HeldInputButtons.None,
                        PressedInputButtons.None,
                        0u,
                        1000u)
                });
            MessageRegistry registry = MessageRegistry.CreateDefault();
            byte[] payload = new BinaryMessageSerializer(registry).Serialize(notification);
            byte[] datagram = new UdpPacketEncoder().Encode(new PacketEnvelope(
                PacketId.PlayerInputBatchNotification,
                payload,
                1u));
            server.Send(datagram, datagram.Length, probe.RemoteEndPoint);

            PlayerInputBatchPumpResult pumpResult = default;
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
            while (DateTime.UtcNow < deadline && pumpResult.ProcessedBatches == 0)
            {
                // 일반 Update Pump를 호출하지 않고 2001 전용 큐만 확인하는 과정입니다.
                pumpResult = client.PumpPlayerInputBatches(1);
                if (pumpResult.ProcessedBatches == 0)
                    System.Threading.Thread.Sleep(5);
            }

            Assert.AreEqual(1, pumpResult.ProcessedBatches);
            Assert.AreEqual(0, pumpResult.RemainingBatches);
            Assert.IsFalse(pumpResult.BudgetExhausted);
            Assert.AreEqual(1, published);
            Assert.IsNotNull(received);
            Assert.AreEqual(1000u, received.Commands[0].InputTick);
            Assert.Greater(received.ReceiveQueueEnteredTimestamp, 0L);
            Assert.GreaterOrEqual(
                received.MainThreadDispatchedTimestamp,
                received.ReceiveQueueEnteredTimestamp);
            Assert.AreEqual(0, debug.GetSnapshot().Count(record =>
                record.PacketId == PacketId.PlayerInputBatchNotification &&
                record.Status == NetworkDebugRecordStatus.Received));

            // 전용 큐에서 제거된 같은 이벤트가 기존 Update Pump에서 다시 발행되지 않는 상태입니다.
            client.Pump();
            Assert.AreEqual(1, published);

            // 일반 고빈도 캡처는 끈 채 2001 전용 opt-in만 켜도 기록되며,
            // 디버그 정책과 관계없이 같은 입력은 동일하게 발행됩니다.
            debug.IsPlayerInputBatchDetailCaptureEnabled = true;
            byte[] optedInDatagram = new UdpPacketEncoder().Encode(new PacketEnvelope(
                PacketId.PlayerInputBatchNotification,
                payload,
                2u));
            server.Send(optedInDatagram, optedInDatagram.Length, probe.RemoteEndPoint);

            pumpResult = default;
            deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
            while (DateTime.UtcNow < deadline && pumpResult.ProcessedBatches == 0)
            {
                pumpResult = client.PumpPlayerInputBatches(1);
                if (pumpResult.ProcessedBatches == 0)
                    System.Threading.Thread.Sleep(5);
            }

            Assert.AreEqual(1, pumpResult.ProcessedBatches);
            Assert.AreEqual(2, published);
            Assert.AreEqual(1000u, received.Commands[0].InputTick);
            Assert.AreEqual(1, debug.GetSnapshot().Count(record =>
                record.PacketId == PacketId.PlayerInputBatchNotification &&
                record.Status == NetworkDebugRecordStatus.Received));

            client.Pump();
            Assert.AreEqual(2, published);
        }
        finally
        {
            if (client != null)
                NetworkTestPump.Run(client, () => client.DisposeAsync().AsTask(), 2000);
            server.Close();
        }
    }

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
