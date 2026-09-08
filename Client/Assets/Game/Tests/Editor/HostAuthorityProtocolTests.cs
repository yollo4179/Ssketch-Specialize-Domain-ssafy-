using System;
using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// 통신 설계 표준안(호스트 권위 v3) wire 계약 회귀 테스트입니다.
/// </summary>
/// <remarks>
/// 왕복만 검증하면 클라이언트가 혼자 틀린 규격으로 <b>일관되게</b> 동작해도 통과합니다.
/// 그래서 C++ 서버·Unity 호스트와 맞춰야 하는 값은 고정 바이트로 못박습니다.
///
/// <see cref="_3101_표준안_제공_fixture와_바이트가_같다"/>는 표준안이 함께 준
/// <c>input_fixture.bin</c>(47 bytes)을 그대로 옮긴 것입니다. 이 테스트가 깨지면
/// 클라이언트가 표준안과 어긋난 것이고, 표준안을 고쳐야 한다면 이 배열도 함께 고쳐
/// 합의 사실을 남깁니다.
/// </remarks>
public sealed class HostAuthorityProtocolTests
{
    private MessageRegistry _registry;
    private UdpPacketEncoder _udpEncoder;

    [SetUp]
    public void SetUp()
    {
        _registry = MessageRegistry.CreateDefault();
        _udpEncoder = new UdpPacketEncoder(new NetworkLimits(
            UdpPacketHeader.RecommendedMaxPayloadSize,
            UdpPacketHeader.RecommendedMaxDatagramSize));
    }

    private static readonly HostWorldContext SampleWorld = new HostWorldContext(7u, 1u, 1u);

    /// <summary>파이프라인이 하는 것과 같은 순서로 datagram 하나를 만듭니다.</summary>
    private byte[] FrameUdp(INetworkMessage message, uint sequence) =>
        _udpEncoder.Encode(new PacketEnvelope(
            _registry.GetId(message.GetType()), _registry.Serialize(message), sequence));

    private byte[] Body(INetworkMessage message) => _registry.Serialize(message);

    private TMessage RoundTrip<TMessage>(TMessage message)
        where TMessage : class, INetworkMessage =>
        (TMessage)_registry.Deserialize(_registry.GetId(typeof(TMessage)), Body(message));

    // ------------------------------------------------------- 번호 계약

    /// <summary>
    /// 번호가 바뀌면 서버·호스트와 조용히 어긋납니다. 어긋난 결과는 "패킷이 그냥 안
    /// 온다"로 나타나 원인을 찾기 어려우므로 값을 직접 못박습니다.
    /// </summary>
    [Test]
    public void 패킷_번호는_배치_규칙과_표준안을_따른다()
    {
        // 표준안 번호를 그대로 쓰는 것들입니다.
        Assert.AreEqual(3101, (ushort)PacketId.PlayerInputBatchRequest);
        Assert.AreEqual(3102, (ushort)PacketId.PlayerInputBatchNotification);
        Assert.AreEqual(3103, (ushort)PacketId.HostWorldSnapshotRequest);
        Assert.AreEqual(3104, (ushort)PacketId.WorldSnapshotNotification);
        Assert.AreEqual(9111, (ushort)PacketId.HostClockProbeRequest);
        Assert.AreEqual(9112, (ushort)PacketId.HostClockProbeNotification);
        Assert.AreEqual(9113, (ushort)PacketId.HostClockReplyRequest);
        Assert.AreEqual(9114, (ushort)PacketId.HostClockProbeResponse);

        // Common/System 권위 제어는 표준안 번호를 그대로 사용합니다.
        Assert.AreEqual(9101, (ushort)PacketId.ProtocolCapabilityRequest);
        Assert.AreEqual(9102, (ushort)PacketId.ProtocolCapabilityResponse);
        Assert.AreEqual(9103, (ushort)PacketId.AuthorityContextNotification);
        Assert.AreEqual(9104, (ushort)PacketId.SimulationReadyRequest);
        Assert.AreEqual(9105, (ushort)PacketId.SimulationStartedNotification);
        Assert.AreEqual(9106, (ushort)PacketId.SimulationEndedNotification);
        Assert.AreEqual(9107, (ushort)PacketId.MembershipChangeNotification);

        // 월드 변경은 프로젝트의 7000번대 배치 규칙을 따릅니다.
        Assert.AreEqual(7014, (ushort)PacketId.WorldTransactionNotification);
        Assert.AreEqual(7060, (ushort)PacketId.HostGameLifecycleRequest);
        Assert.AreEqual(7061, (ushort)PacketId.GameLifecycleNotification);
        Assert.AreEqual(7062, (ushort)PacketId.GameLifecycleReadyRequest);
        Assert.AreEqual(7063, (ushort)PacketId.GameLifecycleReadyNotification);
        Assert.AreEqual(7000, (ushort)PacketId.CharacterInteractionRequest);
    }

    /// <summary>
    /// 3003/3004의 enum과 codec은 과거 캡처를 읽는 회귀 fixture로 남겨 두지만,
    /// 기본 registry에서는 제거해 실행 중 송수신할 수 없게 합니다.
    /// </summary>
    [Test]
    public void 기존_3003_3004는_런타임_registry에서_비활성이다()
    {
        Assert.AreEqual(3003, (ushort)PacketId.UpdateCharacterStateRequest);
        Assert.AreEqual(3004, (ushort)PacketId.RoomCharacterSnapshotNotification);
        Assert.IsFalse(_registry.IsRegistered(PacketId.UpdateCharacterStateRequest));
        Assert.IsFalse(_registry.IsRegistered(PacketId.RoomCharacterSnapshotNotification));
    }

    /// <summary>
    /// 이동 상태는 최신 값이 이전 값을 대체하므로 UDP, 확정 사실은 TCP입니다.
    /// 잘못 태우면 파이프라인이 송신 직전에 거부해야 합니다.
    /// </summary>
    [Test]
    public void 전송로가_계약대로_제한된다()
    {
        Assert.IsTrue(_registry.IsAllowed(
            PacketId.PlayerInputBatchRequest, NetworkMessageTransport.Udp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.PlayerInputBatchRequest, NetworkMessageTransport.Tcp));

        Assert.IsTrue(_registry.IsAllowed(
            PacketId.WorldSnapshotNotification, NetworkMessageTransport.Udp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.WorldSnapshotNotification, NetworkMessageTransport.Tcp));

        Assert.IsTrue(_registry.IsAllowed(
            PacketId.WorldTransactionNotification, NetworkMessageTransport.Tcp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.WorldTransactionNotification, NetworkMessageTransport.Udp));

        Assert.IsTrue(_registry.IsAllowed(
            PacketId.AuthorityContextNotification, NetworkMessageTransport.Tcp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.AuthorityContextNotification, NetworkMessageTransport.Udp));

        Assert.IsTrue(_registry.IsAllowed(
            PacketId.GameLifecycleNotification, NetworkMessageTransport.Tcp));
        Assert.IsFalse(_registry.IsAllowed(
            PacketId.GameLifecycleNotification, NetworkMessageTransport.Udp));
    }

    /// <summary>
    /// 3102와 3103도 실제 registry에 있어야 Unity 물리 호스트가 입력을 받고 확정
    /// snapshot을 올릴 수 있습니다. 선언만 있고 codec 등록이 빠지는 회귀를 막습니다.
    /// </summary>
    [Test]
    public void 호스트_방향_입력과_snapshot이_등록된다()
    {
        Assert.IsTrue(_registry.IsRegistered(PacketId.PlayerInputBatchNotification));
        Assert.IsTrue(_registry.IsRegistered(PacketId.HostWorldSnapshotRequest));
        Assert.IsTrue(_registry.IsAllowed(
            PacketId.PlayerInputBatchNotification, NetworkMessageTransport.Udp));
        Assert.IsTrue(_registry.IsAllowed(
            PacketId.HostWorldSnapshotRequest, NetworkMessageTransport.Udp));
        Assert.IsTrue(_registry.IsAllowed(
            PacketId.HostClockProbeNotification, NetworkMessageTransport.Udp));
        Assert.IsTrue(_registry.IsAllowed(
            PacketId.HostClockReplyRequest, NetworkMessageTransport.Udp));
    }

    [Test]
    public void _3102는_서버가_확정한_actor와_입력을_보존한다()
    {
        PlayerInputBatchNotification decoded = RoundTrip(
            new PlayerInputBatchNotification(
                SampleWorld, 3u, new[] { FixtureCommand() }));

        Assert.AreEqual(3u, decoded.ActorEntityIdentifier);
        Assert.AreEqual(1, decoded.Commands.Count);
        Assert.AreEqual(102u, decoded.Commands[0].InputTick);
        Assert.AreEqual(42u, decoded.Commands[0].ShotIdentifier);
    }

    // ------------------------------------------------------- 3101 golden

    private static PlayerInputCommand FixtureCommand() =>
        new PlayerInputCommand(
            inputTick: 102u,
            moveX: 127,
            moveZ: -127,
            aimYaw: 16384,
            aimPitch: -1500,
            heldButtons: HeldInputButtons.Sprint,
            pressedButtons: PressedInputButtons.Jump | PressedInputButtons.Fire,
            shotIdentifier: 42u,
            viewTick: 96u);

    [Test]
    public void _3101은_헤더8_고정부17_명령22바이트다()
    {
        Assert.AreEqual(17, HostAuthorityProtocol.InputBatchPrefixBodySize);
        Assert.AreEqual(22, HostAuthorityProtocol.InputCommandSize);

        PlayerInputBatchRequest request = new PlayerInputBatchRequest(
            SampleWorld, 2u, new[] { FixtureCommand() });

        Assert.AreEqual(47, FrameUdp(request, 9u).Length);
    }

    /// <summary>
    /// 표준안이 함께 제공한 <c>input_fixture.bin</c>과 1바이트도 다르면 안 됩니다.
    /// </summary>
    [Test]
    public void _3101_표준안_제공_fixture와_바이트가_같다()
    {
        PlayerInputBatchRequest request = new PlayerInputBatchRequest(
            SampleWorld, actorEntityIdentifier: 2u, new[] { FixtureCommand() });

        byte[] expected =
        {
            0x2F, 0x00,             // size 47
            0x1D, 0x0C,             // type 3101
            0x09, 0x00, 0x00, 0x00, // sequence 9
            0x07, 0x00, 0x00, 0x00, // roomId 7
            0x01, 0x00, 0x00, 0x00, // worldEpoch 1
            0x01, 0x00, 0x00, 0x00, // authorityEpoch 1
            0x02, 0x00, 0x00, 0x00, // actorEntityId 2
            0x01,                   // commandCount 1
            0x66, 0x00, 0x00, 0x00, // inputTick 102
            0x7F,                   // moveX 127
            0x81,                   // moveZ -127
            0x00, 0x40,             // aimYaw 16384 (= 90도)
            0x24, 0xFA,             // aimPitch -1500 (= -15도)
            0x01, 0x00,             // heldButtons Sprint
            0x03, 0x00,             // pressedButtons Jump|Fire
            0x2A, 0x00, 0x00, 0x00, // shotId 42
            0x60, 0x00, 0x00, 0x00  // viewTick 96
        };

        CollectionAssert.AreEqual(expected, FrameUdp(request, 9u));
    }

    [Test]
    public void _3101은_왕복해도_값이_보존된다()
    {
        PlayerInputCommand second = new PlayerInputCommand(
            103u, -1, 0, 0, 9000, HeldInputButtons.InteractHold, PressedInputButtons.None, 0u, 97u);

        PlayerInputBatchRequest decoded = RoundTrip(
            new PlayerInputBatchRequest(SampleWorld, 5u, new[] { FixtureCommand(), second }));

        Assert.AreEqual(SampleWorld, decoded.World);
        Assert.AreEqual(5u, decoded.ActorEntityIdentifier);
        Assert.AreEqual(2, decoded.Commands.Count);
        Assert.AreEqual(102u, decoded.Commands[0].InputTick);
        Assert.AreEqual(127, decoded.Commands[0].MoveX);
        Assert.AreEqual(-127, decoded.Commands[0].MoveZ);
        Assert.AreEqual(-1500, decoded.Commands[0].AimPitch);
        Assert.IsTrue(decoded.Commands[0].HasFire);
        Assert.AreEqual(42u, decoded.Commands[0].ShotIdentifier);
        Assert.AreEqual(-1, decoded.Commands[1].MoveX);
        Assert.AreEqual(9000, decoded.Commands[1].AimPitch);
        Assert.AreEqual(HeldInputButtons.InteractHold, decoded.Commands[1].HeldButtons);
    }

    /// <summary>표준안: batch에는 1~8개만 실립니다.</summary>
    [Test]
    public void _3101은_명령이_0개거나_8개를_넘으면_거부한다()
    {
        PlayerInputBatchRequestCodec codec = new PlayerInputBatchRequestCodec();

        Assert.Throws<ProtocolViolationException>(() => codec.Encode(
            new PlayerInputBatchRequest(SampleWorld, 1u, Array.Empty<PlayerInputCommand>())));

        PlayerInputCommand[] tooMany = new PlayerInputCommand[9];
        for (int i = 0; i < tooMany.Length; i++)
            tooMany[i] = new PlayerInputCommand(
                (uint)i, 0, 0, 0, 0, HeldInputButtons.None, PressedInputButtons.None, 0u, 0u);

        Assert.Throws<ProtocolViolationException>(() => codec.Encode(
            new PlayerInputBatchRequest(SampleWorld, 1u, tooMany)));
    }

    [Test]
    public void _3101은_선언한_개수와_실제_길이가_다르면_거부한다()
    {
        PlayerInputBatchRequestCodec codec = new PlayerInputBatchRequestCodec();
        byte[] body = codec.Encode(new PlayerInputBatchRequest(
            SampleWorld, 1u, new[] { FixtureCommand() }));

        // 명령을 2개라고 선언하고 바이트는 1개만 남겨 둡니다.
        body[HostAuthorityProtocol.InputBatchPrefixBodySize - 1] = 2;

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    /// <summary>
    /// 호스트가 새 버튼을 먼저 추가해도 클라이언트 세션이 죽지 않아야 합니다.
    /// </summary>
    [Test]
    public void _3101의_모르는_버튼_비트는_버리되_끊지_않는다()
    {
        PlayerInputBatchRequestCodec codec = new PlayerInputBatchRequestCodec();
        byte[] body = codec.Encode(new PlayerInputBatchRequest(
            SampleWorld, 1u, new[] { FixtureCommand() }));

        // heldButtons는 명령 시작(고정부 17) + 10 바이트 지점입니다.
        int heldOffset = HostAuthorityProtocol.InputBatchPrefixBodySize + 10;
        body[heldOffset + 1] = 0x80; // 상위 바이트에 계약에 없는 비트를 세웁니다.

        PlayerInputBatchRequest decoded = codec.Decode(body);
        Assert.AreEqual(HeldInputButtons.Sprint, decoded.Commands[0].HeldButtons);
    }

    // ------------------------------------------------------- 인코딩 헬퍼

    /// <summary>
    /// aimYaw/aimPitch/move는 압축해서 보내므로 왕복 오차가 조작감으로 나타납니다.
    /// </summary>
    [Test]
    public void 조준과_이동_인코딩은_허용_오차_안에서_되돌아온다()
    {
        foreach (float degrees in new[] { 0f, 45f, 90f, 179.9f, 270f, 359.99f })
        {
            float decoded = HostAuthorityProtocol.DecodeAimYaw(
                HostAuthorityProtocol.EncodeAimYaw(degrees));
            float error = Math.Abs(decoded - degrees);

            // 359.99도는 360도(=0도)로 반올림될 수 있으므로 한 바퀴 접힘을 허용합니다.
            if (error > 180f) error = 360f - error;

            // 한 눈금이 360/65536 ≈ 0.0055도입니다.
            Assert.Less(error, 0.006f, $"{degrees}도의 왕복 오차가 큽니다.");
        }

        Assert.AreEqual(90f, HostAuthorityProtocol.DecodeAimYaw(
            HostAuthorityProtocol.EncodeAimYaw(90f)), 0.006f);

        // pitch는 -90~90도로 clamp됩니다.
        Assert.AreEqual(90f, HostAuthorityProtocol.DecodeAimPitch(
            HostAuthorityProtocol.EncodeAimPitch(120f)), 0.0001f);
        Assert.AreEqual(-90f, HostAuthorityProtocol.DecodeAimPitch(
            HostAuthorityProtocol.EncodeAimPitch(-120f)), 0.0001f);

        // move는 -1~1 밖이면 잘리고, 부호는 대칭이어야 합니다.
        Assert.AreEqual(127, HostAuthorityProtocol.EncodeMoveAxis(2f));
        Assert.AreEqual(-127, HostAuthorityProtocol.EncodeMoveAxis(-2f));
        Assert.AreEqual(0, HostAuthorityProtocol.EncodeMoveAxis(float.NaN));
        Assert.AreEqual(1f, HostAuthorityProtocol.DecodeMoveAxis(127), 0.0001f);
        Assert.AreEqual(-1f, HostAuthorityProtocol.DecodeMoveAxis(-127), 0.0001f);
    }

    // ------------------------------------------------------- 3104 스냅샷

    private static HostCharacterStateRecord SampleCharacter(uint entityIdentifier) =>
        new HostCharacterStateRecord(
            entityIdentifier,
            stateRevision: 3u,
            lastResolvedInputTick: 100u,
            positionX: 1f, positionY: 2f, positionZ: 3f,
            yaw: 90f,
            motorVelocityX: 4f, motorVelocityY: -9f, motorVelocityZ: 6f,
            externalVelocityX: 7f, externalVelocityY: 0f, externalVelocityZ: -8f,
            flags: HostCharacterFlags.Grounded | HostCharacterFlags.Sprinting,
            movementMode: HostMovementMode.Normal,
            moveSpeedRateBasisPoints: 10000,
            stunUntilTick: 0u,
            nextJumpTick: 110u,
            jumpBufferUntilTick: 0u,
            coyoteUntilTick: 0u,
            actionIdentifier: 5,
            actionSequence: 6u,
            actionStartTick: 99u,
            lastEffectIdentifier: 12u,
            carriedPaintingEntityIdentifier: 0u);

    private static HostBodyStateRecord SampleBody(uint entityIdentifier) =>
        new HostBodyStateRecord(
            entityIdentifier,
            stateRevision: 1u,
            positionX: 10f, positionY: 11f, positionZ: 12f,
            rotationX: 0f, rotationY: 0f, rotationZ: 0f, rotationW: 1f,
            linearVelocityX: 1f, linearVelocityY: 2f, linearVelocityZ: 3f,
            angularVelocityX: 0f, angularVelocityY: 1f, angularVelocityZ: 0f,
            flags: HostBodyFlags.Kinematic);

    [Test]
    public void _3103은_호스트가_만든_캐릭터와_body_상태를_보존한다()
    {
        HostWorldSnapshotRequest decoded = RoundTrip(
            new HostWorldSnapshotRequest(
                SampleWorld, 9u, 200u, 40u, 0, 1,
                new[] { SampleCharacter(2u) }, new[] { SampleBody(1024u) }));

        Assert.AreEqual(9u, decoded.SnapshotIdentifier);
        Assert.AreEqual(200u, decoded.HostTick);
        Assert.AreEqual(1, decoded.Characters.Count);
        Assert.AreEqual(1, decoded.Bodies.Count);
        Assert.AreEqual(2u, decoded.Characters[0].EntityIdentifier);
        Assert.AreEqual(1024u, decoded.Bodies[0].EntityIdentifier);
    }

    /// <summary>
    /// 레코드 크기가 바뀌면 그 뒤의 모든 레코드가 밀립니다. 표준안 표의 91/62를 못박습니다.
    /// </summary>
    [Test]
    public void _3104의_레코드_크기는_표준안과_같다()
    {
        Assert.AreEqual(91, HostAuthorityProtocol.CharacterStateRecordSize);
        Assert.AreEqual(62, HostAuthorityProtocol.BodyStateRecordSize);
        Assert.AreEqual(28, HostAuthorityProtocol.WorldSnapshotPrefixBodySize);

        WorldSnapshotNotification snapshot = new WorldSnapshotNotification(
            SampleWorld, 1u, 200u, 40u, 0, 1,
            new[] { SampleCharacter(2u) }, new[] { SampleBody(1024u) });

        Assert.AreEqual(
            UdpPacketHeader.Size + 28 + 91 + 62,
            FrameUdp(snapshot, 1u).Length);
    }

    [Test]
    public void _3104는_왕복해도_모터와_외력이_분리되어_보존된다()
    {
        WorldSnapshotNotification decoded = RoundTrip(new WorldSnapshotNotification(
            SampleWorld, 77u, 200u, 40u, 1, 2,
            new[] { SampleCharacter(2u), SampleCharacter(3u) },
            new[] { SampleBody(1024u) }));

        Assert.AreEqual(77u, decoded.SnapshotIdentifier);
        Assert.AreEqual(200u, decoded.HostTick);
        Assert.AreEqual(40u, decoded.EventWatermark);
        Assert.AreEqual(1, decoded.PartIndex);
        Assert.AreEqual(2, decoded.PartCount);
        Assert.AreEqual(2, decoded.Characters.Count);
        Assert.AreEqual(1, decoded.Bodies.Count);

        HostCharacterStateRecord character = decoded.Characters[0];
        Assert.AreEqual(2u, character.EntityIdentifier);
        Assert.AreEqual(100u, character.LastResolvedInputTick);
        Assert.AreEqual(-9f, character.MotorVelocityY, 0.0001f);
        Assert.AreEqual(7f, character.ExternalVelocityX, 0.0001f);
        Assert.AreEqual(-8f, character.ExternalVelocityZ, 0.0001f);
        Assert.AreEqual(10000, character.MoveSpeedRateBasisPoints);
        Assert.AreEqual(12u, character.LastEffectIdentifier);
        Assert.AreEqual(HostMovementMode.Normal, character.MovementMode);

        Assert.AreEqual(1024u, decoded.Bodies[0].EntityIdentifier);
        Assert.AreEqual(HostBodyFlags.Kinematic, decoded.Bodies[0].Flags);
    }

    /// <summary>레코드가 하나도 없는 부분도 정상입니다 (표준안: characterCount 0 허용).</summary>
    [Test]
    public void _3104는_레코드가_없어도_유효하다()
    {
        WorldSnapshotNotification decoded = RoundTrip(new WorldSnapshotNotification(
            SampleWorld, 1u, 5u, 0u, 0, 1,
            Array.Empty<HostCharacterStateRecord>(), Array.Empty<HostBodyStateRecord>()));

        Assert.AreEqual(0, decoded.Characters.Count);
        Assert.AreEqual(0, decoded.Bodies.Count);
    }

    [Test]
    public void _3104는_선언한_개수와_길이가_다르면_거부한다()
    {
        WorldSnapshotNotificationCodec codec = new WorldSnapshotNotificationCodec();
        byte[] body = codec.Encode(new WorldSnapshotNotification(
            SampleWorld, 1u, 5u, 0u, 0, 1,
            new[] { SampleCharacter(2u) }, Array.Empty<HostBodyStateRecord>()));

        // characterCount는 고정부의 끝에서 두 번째 바이트입니다.
        body[HostAuthorityProtocol.WorldSnapshotPrefixBodySize - 2] = 2;

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    [Test]
    public void _3104는_part_경계를_벗어나면_거부한다()
    {
        WorldSnapshotNotificationCodec codec = new WorldSnapshotNotificationCodec();

        // partIndex가 partCount 밖입니다.
        Assert.Throws<ProtocolViolationException>(() => codec.Encode(
            new WorldSnapshotNotification(SampleWorld, 1u, 5u, 0u, 2, 2,
                Array.Empty<HostCharacterStateRecord>(), Array.Empty<HostBodyStateRecord>())));

        // partCount 0은 "부분이 없다"는 뜻이라 성립하지 않습니다.
        Assert.Throws<ProtocolViolationException>(() => codec.Encode(
            new WorldSnapshotNotification(SampleWorld, 1u, 5u, 0u, 0, 0,
                Array.Empty<HostCharacterStateRecord>(), Array.Empty<HostBodyStateRecord>())));
    }

    /// <summary>
    /// NaN 위치가 한 번 들어가면 Transform이 되돌아오지 않습니다. wire 경계에서 막습니다.
    /// </summary>
    [Test]
    public void _3104의_NaN_좌표는_거부한다()
    {
        WorldSnapshotNotificationCodec codec = new WorldSnapshotNotificationCodec();
        HostCharacterStateRecord broken = new HostCharacterStateRecord(
            2u, 1u, 1u,
            float.NaN, 0f, 0f, 0f,
            0f, 0f, 0f, 0f, 0f, 0f,
            HostCharacterFlags.None, HostMovementMode.Normal, 10000,
            0u, 0u, 0u, 0u, 0, 0u, 0u, 0u, 0u);

        byte[] body = codec.Encode(new WorldSnapshotNotification(
            SampleWorld, 1u, 5u, 0u, 0, 1, new[] { broken },
            Array.Empty<HostBodyStateRecord>()));

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    [Test]
    public void _3104의_모르는_flag와_모드는_강등된다()
    {
        WorldSnapshotNotificationCodec codec = new WorldSnapshotNotificationCodec();
        byte[] body = codec.Encode(new WorldSnapshotNotification(
            SampleWorld, 1u, 5u, 0u, 0, 1, new[] { SampleCharacter(2u) },
            Array.Empty<HostBodyStateRecord>()));

        // flags는 레코드 시작 + 52, movementMode는 + 54입니다.
        int recordStart = HostAuthorityProtocol.WorldSnapshotPrefixBodySize;
        body[recordStart + 52 + 1] = 0x80; // 계약에 없는 상위 비트
        body[recordStart + 54] = 99;       // 모르는 조작 모드

        HostCharacterStateRecord decoded = codec.Decode(body).Characters[0];
        Assert.AreEqual(
            HostCharacterFlags.Grounded | HostCharacterFlags.Sprinting, decoded.Flags);
        Assert.AreEqual(HostMovementMode.Normal, decoded.MovementMode);
    }

    // ------------------------------------------------------- 9111~9114

    [Test]
    public void 시계_왕복_패킷은_표준안_크기와_같다()
    {
        Assert.AreEqual(28, HostAuthorityProtocol.ClockProbeBodySize);
        Assert.AreEqual(56, HostAuthorityProtocol.ClockReplyBodySize);

        HostClockProbeRequest probe = new HostClockProbeRequest(SampleWorld, 1u, 2u, 123456789UL);
        Assert.AreEqual(36, FrameUdp(probe, 1u).Length);

        HostClockProbeNotification notification = new HostClockProbeNotification(
            SampleWorld, 1u, 2u, 123456789UL);
        Assert.AreEqual(36, FrameUdp(notification, 2u).Length);
        Assert.AreEqual(2u, RoundTrip(notification).ActorEntityIdentifier);

        HostClockReplyRequest hostReply = new HostClockReplyRequest(
            SampleWorld, 1u, 2u, 123456789UL, 123456800UL, 123456900UL, 300u, 123456850UL);
        Assert.AreEqual(64, FrameUdp(hostReply, 3u).Length);
        Assert.AreEqual(300u, RoundTrip(hostReply).HostTick);

        HostClockProbeResponse reply = new HostClockProbeResponse(
            SampleWorld, 1u, 2u, 123456789UL, 123456800UL, 123456900UL, 300u, 123456850UL);
        Assert.AreEqual(64, FrameUdp(reply, 1u).Length);

        HostClockProbeResponse decoded = RoundTrip(reply);
        Assert.AreEqual(123456789UL, decoded.ClientSendMicroseconds);
        Assert.AreEqual(123456800UL, decoded.HostReceiveMicroseconds);
        Assert.AreEqual(123456900UL, decoded.HostSendMicroseconds);
        Assert.AreEqual(300u, decoded.HostTick);
        Assert.AreEqual(123456850UL, decoded.HostTickEndMicroseconds);
    }

    // ------------------------------------------------------- 7060~7063

    [Test]
    public void _7061은_서버_골든벡터와_일치한다()
    {
        GameLifecycleNotification notification = new GameLifecycleNotification(
            SampleWorld,
            new AuthorityGameLifecycleRecord(
                30u, AuthorityGamePhase.Playing, 300u, 0x11223344u));

        byte[] body = Body(notification);

        Assert.AreEqual(25, body.Length);
        CollectionAssert.AreEqual(new byte[]
        {
            0x07, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x00, 0x00,
            0x1E, 0x00, 0x00, 0x00,
            0x03,
            0x2C, 0x01, 0x00, 0x00,
            0x44, 0x33, 0x22, 0x11
        }, body);

        GameLifecycleNotification decoded = RoundTrip(notification);
        Assert.AreEqual(30u, decoded.Record.LifecycleRevision);
        Assert.AreEqual(AuthorityGamePhase.Playing, decoded.Record.Phase);
        Assert.AreEqual(300u, decoded.Record.EffectiveTick);
        Assert.AreEqual(0x11223344u, decoded.Record.RandomSeed);
    }

    [Test]
    public void 생명주기와_Ready_패킷은_서버_크기로_왕복한다()
    {
        Assert.AreEqual(25, HostAuthorityProtocol.GameLifecycleBodySize);
        Assert.AreEqual(21, HostAuthorityProtocol.GameLifecycleReadyRequestBodySize);
        Assert.AreEqual(23, HostAuthorityProtocol.GameLifecycleReadyNotificationBodySize);

        HostGameLifecycleRequest hostRequest = RoundTrip(new HostGameLifecycleRequest(
            SampleWorld,
            new AuthorityGameLifecycleRecord(
                31u, AuthorityGamePhase.Countdown, 301u, 77u)));
        Assert.AreEqual(AuthorityGamePhase.Countdown, hostRequest.Record.Phase);

        GameLifecycleReadyRequest readyRequest = RoundTrip(
            new GameLifecycleReadyRequest(SampleWorld, 31u, 9u, true));
        Assert.AreEqual(9u, readyRequest.BaselineRevision);
        Assert.IsTrue(readyRequest.IsReady);

        GameLifecycleReadyNotification readyNotification = RoundTrip(
            new GameLifecycleReadyNotification(SampleWorld, 2, 31u, 9u, true));
        Assert.AreEqual(2, readyNotification.ActorEntityIdentifier);
        Assert.AreEqual(31u, readyNotification.LifecycleRevision);
        Assert.IsTrue(readyNotification.IsReady);
    }

    [Test]
    public void _7061의_모르는_phase와_잘못된_길이는_거부한다()
    {
        GameLifecycleNotificationCodec codec = new GameLifecycleNotificationCodec();
        byte[] body = codec.Encode(new GameLifecycleNotification(
            SampleWorld,
            new AuthorityGameLifecycleRecord(
                30u, AuthorityGamePhase.Playing, 300u, 0u)));

        byte[] invalidPhase = (byte[])body.Clone();
        invalidPhase[HostAuthorityProtocol.WorldContextSize + 4] = 99;
        Assert.Throws<ProtocolViolationException>(() => codec.Decode(invalidPhase));

        byte[] truncated = new byte[body.Length - 1];
        Array.Copy(body, truncated, truncated.Length);
        Assert.Throws<ProtocolViolationException>(() => codec.Decode(truncated));
    }

    // ------------------------------------------------------- 9103~9106

    [Test]
    public void 권위_구성은_왕복해도_보존된다()
    {
        Assert.AreEqual(39, HostAuthorityProtocol.AuthorityContextBodySize);

        AuthorityContextNotification decoded = RoundTrip(new AuthorityContextNotification(
            SampleWorld, hostPlayerIdentifier: 11u, selfEntityIdentifier: 2u,
            simulationHz: 60, inputSendHz: 30, snapshotHz: 30,
            dynamicEntityBase: 1024u, contentHash: 0xDEADBEEFCAFEBABEUL, maximumPlayers: 4));

        Assert.AreEqual(11u, decoded.HostPlayerIdentifier);
        Assert.AreEqual(2u, decoded.SelfEntityIdentifier);
        Assert.AreEqual(60, decoded.SimulationHz);
        Assert.AreEqual(30, decoded.InputSendHz);
        Assert.AreEqual(1024u, decoded.DynamicEntityBase);
        Assert.AreEqual(0xDEADBEEFCAFEBABEUL, decoded.ContentHash);
        Assert.AreEqual(4, decoded.MaximumPlayers);
    }

    /// <summary>Hz가 0이면 1/Hz를 계산하는 모든 코드가 0으로 나눕니다.</summary>
    [Test]
    public void 권위_구성의_Hz가_0이면_거부한다()
    {
        AuthorityContextNotificationCodec codec = new AuthorityContextNotificationCodec();
        byte[] body = codec.Encode(new AuthorityContextNotification(
            SampleWorld, 11u, 2u, 60, 30, 30, 1024u, 0UL, 4));

        // simulationHz는 world(12) + hostPlayerId(4) + selfEntityId(4) = 20 지점입니다.
        body[20] = 0;
        body[21] = 0;

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    [Test]
    public void 시뮬레이션_시작과_종료는_왕복해도_보존된다()
    {
        SimulationStartedNotification started = RoundTrip(
            new SimulationStartedNotification(SampleWorld, 1000u, 0x12345678u));
        Assert.AreEqual(1000u, started.StartHostTick);
        Assert.AreEqual(0x12345678u, started.RandomSeed);

        SimulationEndedNotification ended = RoundTrip(
            new SimulationEndedNotification(SampleWorld, SimulationEndReason.HostLeft));
        Assert.AreEqual(SimulationEndReason.HostLeft, ended.Reason);

        SimulationReadyRequest ready = RoundTrip(
            new SimulationReadyRequest(SampleWorld, 0xAABBCCDDUL));
        Assert.AreEqual(0xAABBCCDDUL, ready.ContentHash);
    }

    /// <summary>
    /// 모르는 종료 사유로 세션을 끊지 않고 살려 두면 "호스트가 없는데 계속 도는" 상태가
    /// 됩니다. Unknown으로 강등해서 종료 자체는 진행합니다.
    /// </summary>
    [Test]
    public void 모르는_종료_사유는_Unknown으로_강등된다()
    {
        SimulationEndedNotificationCodec codec = new SimulationEndedNotificationCodec();
        byte[] body = codec.Encode(
            new SimulationEndedNotification(SampleWorld, SimulationEndReason.NormalEnd));
        body[HostAuthorityProtocol.WorldContextSize] = 200;

        Assert.AreEqual(SimulationEndReason.Unknown, codec.Decode(body).Reason);
    }

    // ------------------------------------------------------- 7014 트랜잭션

    private static ShotChange SampleShot() =>
        new ShotChange(
            actorEntityIdentifier: 2u, shotIdentifier: 42u, inputTick: 102u,
            weaponDefinitionIdentifier: 7u, attackMode: HostAttackMode.Hitscan,
            projectileEntityIdentifier: 0u,
            originX: 1f, originY: 2f, originZ: 3f,
            endPointX: 10f, endPointY: 2f, endPointZ: 3f,
            hitEntityIdentifier: 3u);

    private static MotionEffectChange SampleMotionEffect() =>
        new MotionEffectChange(
            effectIdentifier: 9u, targetEntityIdentifier: 3u, appliedTick: 103u,
            deltaVelocityX: 5f, deltaVelocityY: 2f, deltaVelocityZ: 0f,
            stunUntilTick: 163u, stateRevision: 4u);

    [Test]
    public void 변경_레코드_크기는_표준안과_같다()
    {
        Assert.AreEqual(8, HostAuthorityProtocol.ChangeHeaderSize);
        Assert.AreEqual(49, ShotChange.Size);
        Assert.AreEqual(32, MotionEffectChange.Size);
        Assert.AreEqual(23, StatusEffectChange.Size);
        Assert.AreEqual(48, SpawnChange.Size);
        Assert.AreEqual(10, DespawnChange.Size);
        Assert.AreEqual(32, ProjectileChange.Size);

        Assert.AreEqual(ShotChange.Size, WorldChangePayloads.WriteShot(SampleShot()).Length);
        Assert.AreEqual(
            MotionEffectChange.Size,
            WorldChangePayloads.WriteMotionEffect(SampleMotionEffect()).Length);
    }

    [Test]
    public void _7014는_여러_종류의_변경을_한_번에_싣는다()
    {
        WorldTransactionNotification decoded = RoundTrip(new WorldTransactionNotification(
            SampleWorld, eventSequence: 40u, hostTick: 103u, actorEntityIdentifier: 2u,
            requestIdentifier: 0UL,
            new[]
            {
                WorldChangePayloads.Create(
                    WorldChangeKind.Shot, WorldChangePayloads.WriteShot(SampleShot())),
                WorldChangePayloads.Create(
                    WorldChangeKind.MotionEffect,
                    WorldChangePayloads.WriteMotionEffect(SampleMotionEffect())),
                WorldChangePayloads.Create(
                    WorldChangeKind.StatusEffect,
                    WorldChangePayloads.WriteStatusEffect(new StatusEffectChange(
                        3u, 4u, 77u, 1, 103u, 163u, isActive: true)))
            }));

        Assert.AreEqual(40u, decoded.EventSequence);
        Assert.AreEqual(3, decoded.Changes.Count);

        Assert.IsTrue(WorldChangePayloads.TryReadShot(decoded.Changes[0], out ShotChange shot));
        Assert.AreEqual(42u, shot.ShotIdentifier);
        Assert.AreEqual(HostAttackMode.Hitscan, shot.AttackMode);
        Assert.AreEqual(3u, shot.HitEntityIdentifier);
        Assert.AreEqual(10f, shot.EndPointX, 0.0001f);

        Assert.IsTrue(WorldChangePayloads.TryReadMotionEffect(
            decoded.Changes[1], out MotionEffectChange motion));
        Assert.AreEqual(9u, motion.EffectIdentifier);
        Assert.AreEqual(163u, motion.StunUntilTick);
        Assert.AreEqual(5f, motion.DeltaVelocityX, 0.0001f);

        Assert.IsTrue(WorldChangePayloads.TryReadStatusEffect(
            decoded.Changes[2], out StatusEffectChange status));
        Assert.AreEqual(77u, status.EffectInstanceIdentifier);
        Assert.IsTrue(status.IsActive);
    }

    /// <summary>
    /// 다른 담당자가 새 변경 종류를 먼저 추가해도 이동·공격이 멈추면 안 됩니다.
    /// ChangeHeader가 길이를 싣기 때문에 모르는 레코드도 정확히 건너뛸 수 있습니다.
    /// </summary>
    [Test]
    public void _7014의_모르는_변경_종류는_뒤의_변경을_막지_않는다()
    {
        WorldTransactionNotification decoded = RoundTrip(new WorldTransactionNotification(
            SampleWorld, 41u, 104u, 0u, 0UL,
            new[]
            {
                WorldChangePayloads.Create((WorldChangeKind)9999, new byte[] { 1, 2, 3, 4, 5 }),
                WorldChangePayloads.Create(
                    WorldChangeKind.Shot, WorldChangePayloads.WriteShot(SampleShot()))
            }));

        Assert.AreEqual(2, decoded.Changes.Count);
        Assert.AreEqual((WorldChangeKind)9999, decoded.Changes[0].Kind);
        Assert.AreEqual(5, decoded.Changes[0].Payload.Length);

        Assert.IsFalse(WorldChangePayloads.TryReadShot(decoded.Changes[0], out _));
        Assert.IsTrue(WorldChangePayloads.TryReadShot(decoded.Changes[1], out ShotChange shot));
        Assert.AreEqual(42u, shot.ShotIdentifier);
    }

    /// <summary>
    /// 길이가 맞지 않는 레코드 하나 때문에 같은 트랜잭션의 다른 확정 사실까지 버리지
    /// 않습니다. 예외 대신 false를 돌려주는 것이 그래서입니다.
    /// </summary>
    [Test]
    public void 길이가_어긋난_변경은_예외가_아니라_false다()
    {
        WorldChangeRecord broken = WorldChangePayloads.Create(
            WorldChangeKind.Shot, new byte[] { 1, 2, 3 });

        Assert.IsFalse(WorldChangePayloads.TryReadShot(broken, out _));
        Assert.IsFalse(WorldChangePayloads.TryReadMotionEffect(broken, out _));
    }

    /// <summary>
    /// changeCount는 uint16이라 선언만으로 64K개의 배열을 잡게 만들 수 있습니다.
    /// 남은 바이트로 불가능한 개수는 읽기 전에 거부해야 합니다.
    /// </summary>
    [Test]
    public void _7014는_불가능한_변경_개수를_읽기_전에_거부한다()
    {
        WorldTransactionNotificationCodec codec = new WorldTransactionNotificationCodec();
        byte[] body = codec.Encode(new WorldTransactionNotification(
            SampleWorld, 1u, 1u, 0u, 0UL, Array.Empty<WorldChangeRecord>()));

        // changeCount를 65535로 바꿉니다. 뒤에는 아무 바이트도 없습니다.
        body[HostAuthorityProtocol.WorldTransactionPrefixBodySize - 2] = 0xFF;
        body[HostAuthorityProtocol.WorldTransactionPrefixBodySize - 1] = 0xFF;

        Assert.Throws<ProtocolViolationException>(() => codec.Decode(body));
    }

    [Test]
    public void _7014는_변경이_없어도_유효하다()
    {
        // 표준안: receipt-only(count 0)도 eventSequence를 진행시키는 데 필요합니다.
        WorldTransactionNotification decoded = RoundTrip(new WorldTransactionNotification(
            SampleWorld, 42u, 105u, 2u, 99UL, Array.Empty<WorldChangeRecord>()));

        Assert.AreEqual(42u, decoded.EventSequence);
        Assert.AreEqual(99UL, decoded.RequestIdentifier);
        Assert.AreEqual(0, decoded.Changes.Count);
    }

    [Test]
    public void 생성과_삭제_레코드도_왕복한다()
    {
        WorldChangeRecord spawnRecord = WorldChangePayloads.Create(
            WorldChangeKind.Spawn,
            WorldChangePayloads.WriteSpawn(new SpawnChange(
                1024u, HostEntityKind.Projectile, 7u, 1u,
                1f, 2f, 3f, 0f, 0f, 0f, 1f, 0u, 0)));

        Assert.IsTrue(WorldChangePayloads.TryReadSpawn(spawnRecord, out SpawnChange spawn));
        Assert.AreEqual(1024u, spawn.EntityIdentifier);
        Assert.AreEqual(HostEntityKind.Projectile, spawn.EntityKind);

        WorldChangeRecord despawnRecord = WorldChangePayloads.Create(
            WorldChangeKind.Despawn,
            WorldChangePayloads.WriteDespawn(new DespawnChange(1024u, 2u, 3)));

        Assert.IsTrue(WorldChangePayloads.TryReadDespawn(despawnRecord, out DespawnChange despawn));
        Assert.AreEqual(1024u, despawn.EntityIdentifier);
        Assert.AreEqual(3, despawn.Reason);

        WorldChangeRecord projectileRecord = WorldChangePayloads.Create(
            WorldChangeKind.Projectile,
            WorldChangePayloads.WriteProjectile(new ProjectileChange(
                1024u, 2u, 42u, 102u, 402u, 0f, 1f, 20f)));

        Assert.IsTrue(WorldChangePayloads.TryReadProjectile(
            projectileRecord, out ProjectileChange projectile));
        Assert.AreEqual(42u, projectile.ShotIdentifier);
        Assert.AreEqual(20f, projectile.InitialVelocityZ, 0.0001f);
    }

    // =========================================================== 라운드·평가

    /// <summary>
    /// 표준안 PhaseChange(kind 10)의 10바이트 배치를 바이트로 고정합니다.
    /// phase u8 · roundIndex u8 · phaseEndTick u32 · ruleRevision u32이고, pack(1)이라
    /// u8 두 개 뒤에 정렬 패딩이 없습니다 — 여기가 어긋나면 라운드 번호와 타이머가
    /// 통째로 밀립니다.
    /// </summary>
    [Test]
    public void PhaseChange는_10바이트_고정_배치다()
    {
        byte[] payload = WorldChangePayloads.WritePhase(new PhaseChange(
            DrawingSessionPhase.Evaluation, roundIndex: 2, phaseEndTick: 0x1234u,
            ruleRevision: 7u));

        CollectionAssert.AreEqual(
            new byte[] { 0x03, 0x02, 0x34, 0x12, 0x00, 0x00, 0x07, 0x00, 0x00, 0x00 },
            payload);
        Assert.AreEqual(PhaseChange.Size, payload.Length);
    }

    /// <summary>
    /// ReviewChange(kind 17)의 12바이트 배치입니다. <b>표준안에 없는 새 종류</b>라
    /// (잠정 적용, 안건 9 미결) 서버·호스트와 맞출 근거가 이 테스트입니다.
    /// </summary>
    [Test]
    public void ReviewChange는_12바이트_고정_배치다()
    {
        byte[] payload = WorldChangePayloads.WriteReview(new ReviewChange(
            paintingIdentifier: 0x11223344, roundIndex: 1, reviewerCount: 3,
            scoreTotal: 22, revision: 5u));

        CollectionAssert.AreEqual(
            new byte[]
            {
                0x44, 0x33, 0x22, 0x11,   // paintingId
                0x01,                     // roundIndex
                0x03,                     // reviewerCount
                0x16, 0x00,               // scoreTotal = 22
                0x05, 0x00, 0x00, 0x00    // revision
            },
            payload);
        Assert.AreEqual(ReviewChange.Size, payload.Length);
    }

    /// <summary>SubmitReview 명령(명령 kind 17)의 6바이트 배치입니다.</summary>
    [Test]
    public void SubmitReview는_6바이트_고정_배치다()
    {
        byte[] payload = WorldChangePayloads.WriteSubmitReview(
            new SubmitReviewCommand(0x0A0B0C0Du, roundIndex: 2, score: 9));

        CollectionAssert.AreEqual(
            new byte[] { 0x0D, 0x0C, 0x0B, 0x0A, 0x02, 0x09 }, payload);
        Assert.AreEqual(SubmitReviewCommand.Size, payload.Length);
    }

    /// <summary>
    /// 명령 종류와 변경 종류는 <b>별개 번호 공간</b>입니다. 같은 숫자가 양쪽에서
    /// 다른 뜻이라(명령 10 = 캔버스 편집 시작, 변경 10 = 페이즈 전환) 한쪽 표만 보고
    /// 빈 번호를 고르면 부딪힙니다. 표준안이 양쪽 1~16을 다 썼으므로 새 값은 17입니다.
    /// </summary>
    [Test]
    public void 명령과_변경의_17번은_서로_다른_공간이다()
    {
        Assert.AreEqual(17, (int)WorldChangeKind.Review);
        Assert.AreEqual(17, (int)HostWorldCommandKind.SubmitReview);
        Assert.AreEqual(16, (int)WorldChangeKind.ThiefConfirmed);
        Assert.AreEqual(16, (int)HostWorldCommandKind.ReportThief);

        // 변경 10은 페이즈, 명령 10은 캔버스 편집 시작입니다.
        Assert.AreEqual(10, (int)WorldChangeKind.Phase);
        Assert.AreEqual(10, (int)HostWorldCommandKind.BeginCanvasEdit);
    }

    [Test]
    public void 라운드_평가_레코드는_트랜잭션을_왕복해도_같다()
    {
        WorldTransactionNotification decoded = RoundTrip(new WorldTransactionNotification(
            SampleWorld, eventSequence: 41u, hostTick: 200u, actorEntityIdentifier: 0u,
            requestIdentifier: 0UL,
            new[]
            {
                WorldChangePayloads.Create(
                    WorldChangeKind.Phase,
                    WorldChangePayloads.WritePhase(new PhaseChange(
                        DrawingSessionPhase.RoundResult, 4, 900u, 12u))),
                WorldChangePayloads.Create(
                    WorldChangeKind.Review,
                    WorldChangePayloads.WriteReview(new ReviewChange(77u, 4, 4, 31, 9u)))
            }));

        Assert.IsTrue(WorldChangePayloads.TryReadPhase(decoded.Changes[0], out PhaseChange phase));
        Assert.AreEqual(DrawingSessionPhase.RoundResult, phase.Phase);
        Assert.AreEqual(4, phase.RoundIndex);
        Assert.AreEqual(900u, phase.PhaseEndTick);
        Assert.AreEqual(12u, phase.RuleRevision);

        Assert.IsTrue(WorldChangePayloads.TryReadReview(decoded.Changes[1], out ReviewChange review));
        Assert.AreEqual(77u, review.PaintingIdentifier);
        Assert.AreEqual(4, review.ReviewerCount);
        Assert.AreEqual(31, review.ScoreTotal);
        Assert.AreEqual(9u, review.Revision);
    }

    /// <summary>
    /// 모르는 phase 값은 예외도, 임의의 페이즈로의 강등도 아니라 false입니다. 던지면
    /// 같은 트랜잭션에 실린 확정 사실이 함께 사라지고, Waiting 같은 값으로 깎으면
    /// 진행 중인 평가 화면이 닫힙니다.
    /// </summary>
    [Test]
    public void 모르는_페이즈는_false로_물러난다()
    {
        Assert.IsFalse(WorldChangePayloads.TryReadPhase(
            WorldChangePayloads.Create(WorldChangeKind.Phase,
                new byte[] { 9, 0, 0, 0, 0, 0, 0, 0, 0, 0 }), out _));

        Assert.IsFalse(WorldChangePayloads.TryReadPhase(
            WorldChangePayloads.Create(WorldChangeKind.Phase, new byte[] { 1, 0, 0 }), out _));
    }

    /// <summary>
    /// 앞뒤가 맞지 않는 평가 결과는 거부합니다. 그대로 받으면 평균이 10점을 넘거나
    /// 0으로 나누게 되고, 그 증상은 점수판에서야 드러나 원인을 찾기 어렵습니다.
    /// </summary>
    [Test]
    public void 모순된_평가_결과는_거부한다()
    {
        // 평가한 사람이 없는데 점수 합이 있다.
        Assert.IsFalse(WorldChangePayloads.TryReadReview(
            WorldChangePayloads.Create(WorldChangeKind.Review,
                WorldChangePayloads.WriteReview(new ReviewChange(1u, 0, 0, 5, 1u))), out _));

        // 두 명이 만점을 줘도 20인데 합이 21이다.
        Assert.IsFalse(WorldChangePayloads.TryReadReview(
            WorldChangePayloads.Create(WorldChangeKind.Review,
                WorldChangePayloads.WriteReview(new ReviewChange(1u, 0, 2, 21, 1u))), out _));

        // 그림 ID가 0이면 어느 그림인지 알 수 없다.
        Assert.IsFalse(WorldChangePayloads.TryReadReview(
            WorldChangePayloads.Create(WorldChangeKind.Review,
                WorldChangePayloads.WriteReview(new ReviewChange(0u, 0, 1, 5, 1u))), out _));

        // 경계값은 통과해야 한다 — 두 명이 둘 다 만점.
        Assert.IsTrue(WorldChangePayloads.TryReadReview(
            WorldChangePayloads.Create(WorldChangeKind.Review,
                WorldChangePayloads.WriteReview(new ReviewChange(1u, 0, 2, 20, 1u))), out _));
    }

    [Test]
    public void 범위를_벗어난_제출_명령은_거부한다()
    {
        Assert.IsFalse(WorldChangePayloads.TryReadSubmitReview(
            WorldChangePayloads.WriteSubmitReview(
                new SubmitReviewCommand(1u, 0, 11)), out _), "11점을 받아들였습니다.");

        Assert.IsFalse(WorldChangePayloads.TryReadSubmitReview(
            WorldChangePayloads.WriteSubmitReview(
                new SubmitReviewCommand(0u, 0, 5)), out _), "그림 ID 0을 받아들였습니다.");

        Assert.IsFalse(WorldChangePayloads.TryReadSubmitReview(new byte[] { 1, 2, 3 }, out _));

        Assert.IsTrue(WorldChangePayloads.TryReadSubmitReview(
            WorldChangePayloads.WriteSubmitReview(
                new SubmitReviewCommand(5u, 1, 10)), out SubmitReviewCommand command));
        Assert.AreEqual(5u, command.PaintingIdentifier);
        Assert.AreEqual(1, command.RoundIndex);
        Assert.AreEqual(10, command.Score);
    }
}
