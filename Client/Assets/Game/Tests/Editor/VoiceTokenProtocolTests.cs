using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

public sealed class VoiceTokenProtocolTests
{
    [Test]
    public void RequestCodec_MatchesDocumentedLittleEndianPayload()
    {
        var message = new VoiceTokenRequest(
            0x01020304,
            VoiceTokenAction.Join,
            90,
            "i",
            "",
            "room_7",
            "u",
            "r");

        byte[] bytes = new VoiceTokenRequestCodec().Encode(message);

        Assert.That(bytes.Length, Is.EqualTo(28));
        CollectionAssert.AreEqual(new byte[] { 0x04, 0x03, 0x02, 0x01 }, bytes[..4]);
        Assert.That(bytes[4], Is.EqualTo((byte)VoiceTokenAction.Join));
        CollectionAssert.AreEqual(new byte[] { 90, 0, 0, 0 }, bytes[5..9]);
        CollectionAssert.AreEqual(
            new byte[] { 1, 0, 0, 0, 6, 0, 1, 0, 1, 0 },
            bytes[9..19]);
        CollectionAssert.AreEqual(
            new byte[] { (byte)'i', (byte)'r', (byte)'o', (byte)'o', (byte)'m',
                (byte)'_', (byte)'7', (byte)'u', (byte)'r' },
            bytes[19..]);
    }

    [Test]
    public void ResponseCodec_RoundTripsTokenAndExpiration()
    {
        var expected = new VoiceTokenResponse(
            PacketResultCode.Success,
            77,
            VoiceTokenAction.Login,
            1_800_000_000,
            "header.payload.signature");

        VoiceTokenResponse actual = new VoiceTokenResponseCodec().Decode(
            new VoiceTokenResponseCodec().Encode(expected));

        Assert.That(actual.Result, Is.EqualTo(PacketResultCode.Success));
        Assert.That(actual.RequestId, Is.EqualTo(77));
        Assert.That(actual.Action, Is.EqualTo(VoiceTokenAction.Login));
        Assert.That(actual.ExpiresAtUnixSeconds, Is.EqualTo(1_800_000_000));
        Assert.That(actual.Token, Is.EqualTo("header.payload.signature"));
    }

    [Test]
    public void VoicePresencePacketIds_MatchServerContract()
    {
        Assert.That((ushort)PacketId.VoiceIdentityNotification, Is.EqualTo(10004));
        Assert.That((ushort)PacketId.VoiceMemberListRequest, Is.EqualTo(10005));
        Assert.That((ushort)PacketId.VoiceMemberListResponse, Is.EqualTo(10006));

        MessageRegistry registry = MessageRegistry.CreateDefault();
        Assert.That(registry.IsAllowed(PacketId.VoiceIdentityNotification,
            NetworkMessageTransport.Tcp), Is.True);
        Assert.That(registry.IsAllowed(PacketId.VoiceMemberListRequest,
            NetworkMessageTransport.Tcp), Is.True);
        Assert.That(registry.IsAllowed(PacketId.VoiceMemberListResponse,
            NetworkMessageTransport.Tcp), Is.True);
    }

    [Test]
    public void IdentityCodec_DecodesServerPayload()
    {
        const ulong playerIdentifier = 0x0102030405060708;
        const string uri = "sip:.ssafy-player-4@example.vivox.com";
        PacketWriter writer = new PacketWriter();
        byte[] uriBytes = PacketWriter.Utf8Bytes(
            uri, VoiceTokenProtocolLimits.MaximumUriBytes, nameof(uri));
        writer.WriteUInt64(playerIdentifier);
        writer.WriteUInt16((ushort)uriBytes.Length);
        writer.WriteRaw(uriBytes);

        VoiceIdentityNotification message =
            new VoiceIdentityNotificationCodec().Decode(writer.ToArray());

        Assert.That(message.PlayerIdentifier, Is.EqualTo(playerIdentifier));
        Assert.That(message.VivoxUserUri, Is.EqualTo(uri));
    }

    [Test]
    public void MemberListCodecs_MatchEmptyRequestAndRoundTripResponse()
    {
        var requestCodec = new VoiceMemberListRequestCodec();
        Assert.That(requestCodec.Encode(new VoiceMemberListRequest()), Is.Empty);
        Assert.DoesNotThrow(() => requestCodec.Decode(Array.Empty<byte>()));

        var expected = new VoiceMemberListResponse(
            PacketResultCode.Success,
            new[]
            {
                new VoiceMemberSummary(1, "sip:player-1@example"),
                new VoiceMemberSummary(2, "sip:player-2@example")
            });
        var codec = new VoiceMemberListResponseCodec();
        VoiceMemberListResponse actual = codec.Decode(codec.Encode(expected));

        Assert.That(actual.Result, Is.EqualTo(PacketResultCode.Success));
        Assert.That(actual.Members.Count, Is.EqualTo(2));
        Assert.That(actual.Members[1].PlayerIdentifier, Is.EqualTo(2));
        Assert.That(actual.Members[1].VivoxUserUri, Is.EqualTo("sip:player-2@example"));
    }

    [Test]
    public void ChannelName_UsesServerSpecification()
    {
        Assert.That(VoiceChannelName.FromRoomId(42), Is.EqualTo("room_42"));
        Assert.Throws<ArgumentOutOfRangeException>(() => VoiceChannelName.FromRoomId(0));
    }

    [Test]
    public async Task TokenClient_MatchesConcurrentResponsesByRequestId()
    {
        var network = new FakeNetworkClient();
        using var client = new NetworkVivoxAccessTokenClient(
            network,
            TimeSpan.FromSeconds(1));

        Task<string> login = client.RequestTokenAsync(Request(VoiceTokenAction.Login));
        Task<string> join = client.RequestTokenAsync(Request(VoiceTokenAction.Join));
        Assert.That(network.Sent.Count, Is.EqualTo(2));

        VoiceTokenRequest loginRequest = network.Sent[0];
        VoiceTokenRequest joinRequest = network.Sent[1];
        Assert.That(loginRequest.RequestId, Is.Not.EqualTo(joinRequest.RequestId));

        // 서버 응답 순서가 요청 순서와 달라도 각각의 Task가 올바른 토큰으로 완료돼야 합니다.
        network.Publish(new VoiceTokenResponse(
            PacketResultCode.Success, joinRequest.RequestId,
            VoiceTokenAction.Join, 1_800_000_000, "join-token"));
        network.Publish(new VoiceTokenResponse(
            PacketResultCode.Success, loginRequest.RequestId,
            VoiceTokenAction.Login, 1_800_000_000, "login-token"));

        Assert.That(await login, Is.EqualTo("login-token"));
        Assert.That(await join, Is.EqualTo("join-token"));
    }

    private static VivoxAccessTokenRequest Request(VoiceTokenAction action) =>
        new VivoxAccessTokenRequest(
            "issuer", 90, "", action,
            action == VoiceTokenAction.Join ? "sip:room_7@example" : "",
            "sip:user@example", "example");

    private sealed class FakeNetworkClient : INetworkClient
    {
        private readonly FakeMessageDispatcher _messages = new FakeMessageDispatcher();
        public readonly List<VoiceTokenRequest> Sent = new List<VoiceTokenRequest>();
        public NetworkConnectionState State => NetworkConnectionState.Connected;
        public IMessageDispatcher Messages => _messages;
        public event Action<NetworkConnectionState> StateChanged { add { } remove { } }
        public event Action<NetworkError> Faulted { add { } remove { } }

        public Task ConnectAsync(NetworkEndpoint endpoint,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DisconnectAsync(DisconnectReason reason = DisconnectReason.UserRequested) =>
            Task.CompletedTask;
        public ValueTask SendAsync<TMessage>(TMessage message,
            CancellationToken cancellationToken = default)
            where TMessage : class, INetworkMessage
        {
            if (message is VoiceTokenRequest request) Sent.Add(request);
            return default;
        }
        public Task<TResponse> RequestAsync<TRequest, TResponse>(TRequest request,
            TimeSpan timeout, CancellationToken cancellationToken = default)
            where TRequest : class, INetworkMessage
            where TResponse : class, INetworkMessage => throw new NotSupportedException();
        public void Pump(int maxMessagesPerFrame = 200) { }
        public ValueTask DisposeAsync() => default;
        public void Publish<TMessage>(TMessage message)
            where TMessage : class, INetworkMessage => _messages.Publish(message);
    }

    private sealed class FakeMessageDispatcher : IMessageDispatcher
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers =
            new Dictionary<Type, List<Delegate>>();

        public IDisposable Subscribe<TMessage>(Action<TMessage> handler)
            where TMessage : class, INetworkMessage => Subscribe(null, handler);

        public IDisposable Subscribe<TMessage>(object owner, Action<TMessage> handler)
            where TMessage : class, INetworkMessage
        {
            Type type = typeof(TMessage);
            if (!_handlers.TryGetValue(type, out List<Delegate> handlers))
            {
                handlers = new List<Delegate>();
                _handlers.Add(type, handlers);
            }
            handlers.Add(handler);
            return new Subscription(() => handlers.Remove(handler));
        }

        public void Publish<TMessage>(TMessage message)
            where TMessage : class, INetworkMessage
        {
            if (!_handlers.TryGetValue(typeof(TMessage), out List<Delegate> handlers)) return;
            Delegate[] snapshot = handlers.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
                ((Action<TMessage>)snapshot[i])(message);
        }
    }

    private sealed class Subscription : IDisposable
    {
        private Action _dispose;
        public Subscription(Action dispose) => _dispose = dispose;
        public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}
