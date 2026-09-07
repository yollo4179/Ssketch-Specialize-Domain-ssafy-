using System;
using NUnit.Framework;

public sealed class HostAuthorityMovementProtocolTests
{
    private readonly HostAuthorityWorldContext _context =
        new HostAuthorityWorldContext(0x1122334455667788UL, 0x99AABBCCu, 0x01020304u);

    [Test]
    public void 패킷_ID는_충돌없는_3200번대다()
    {
        Assert.AreEqual(3200, (ushort)PacketId.PlayerInputBatchRequest);
        Assert.AreEqual(3201, (ushort)PacketId.PlayerInputBatchNotification);
        Assert.AreEqual(3202, (ushort)PacketId.HostWorldSnapshotRequest);
        Assert.AreEqual(3203, (ushort)PacketId.WorldSnapshotNotification);
    }

    [Test]
    public void HostAuthority_이동은_UDP에서만_허용된다()
    {
        MessageRegistry registry = MessageRegistry.CreateDefault();
        Assert.IsTrue(registry.IsAllowed(
            PacketId.PlayerInputBatchRequest, NetworkMessageTransport.Udp));
        Assert.IsTrue(registry.IsAllowed(
            PacketId.WorldSnapshotNotification, NetworkMessageTransport.Udp));
        Assert.IsFalse(registry.IsAllowed(
            PacketId.PlayerInputBatchRequest, NetworkMessageTransport.Tcp));
    }

    [Test]
    public void _3200_InputBatch_골든벡터()
    {
        PlayerInputBatchRequest request = new PlayerInputBatchRequest(
            _context,
            0x1234,
            new[]
            {
                new HostInputCommandRecord(
                    0x05060708,
                    -127,
                    127,
                    0x2233,
                    -9000,
                    3,
                    HostAuthorityMovementProtocol.FirePressedButton,
                    0x0A0B0C0D,
                    0x01000002),
            });

        byte[] actual = new PlayerInputBatchRequestCodec().Encode(request);
        CollectionAssert.AreEqual(
            ParseHex(
                "88 77 66 55 44 33 22 11 CC BB AA 99 04 03 02 01 " +
                "34 12 01 " +
                "08 07 06 05 81 7F 33 22 D8 DC 03 00 02 00 " +
                "0D 0C 0B 0A 02 00 00 01"),
            actual);
        Assert.AreEqual(
            HostAuthorityMovementProtocol.InputBatchPrefixSize
            + HostAuthorityMovementProtocol.InputCommandSize,
            actual.Length);
    }

    [Test]
    public void InputBatch_Request와_Notification은_같은_body를_왕복한다()
    {
        HostInputCommandRecord[] commands =
        {
            new HostInputCommandRecord(7, -1, 2, 3, -4, 1, 1, 0, 6),
            new HostInputCommandRecord(8, 0, 0, 9, 10, 0, 2, 11, 12),
        };

        PlayerInputBatchRequestCodec requestCodec = new PlayerInputBatchRequestCodec();
        PlayerInputBatchNotificationCodec notificationCodec =
            new PlayerInputBatchNotificationCodec();
        byte[] requestBody = requestCodec.Encode(
            new PlayerInputBatchRequest(_context, 2, commands));
        byte[] notificationBody = notificationCodec.Encode(
            new PlayerInputBatchNotification(_context, 2, commands));

        CollectionAssert.AreEqual(requestBody, notificationBody);
        PlayerInputBatchNotification restored = notificationCodec.Decode(notificationBody);
        Assert.AreEqual(_context, restored.Context);
        Assert.AreEqual(2, restored.ActorEntityIdentifier);
        Assert.AreEqual(2, restored.Commands.Count);
        Assert.AreEqual(11u, restored.Commands[1].ShotIdentifier);
    }

    [Test]
    public void Snapshot_Record는_고정_51바이트이고_왕복한다()
    {
        HostCharacterStateRecord state = new HostCharacterStateRecord(
            7, 8, 9,
            1f, 2f, 3f, 90f,
            4f, 5f, 6f,
            7f, 8f, 9f,
            HostAuthorityMovementProtocol.GroundedFlag
            | HostAuthorityMovementProtocol.CarryingFlag);
        HostWorldSnapshotRequestCodec codec = new HostWorldSnapshotRequestCodec();
        byte[] body = codec.Encode(
            new HostWorldSnapshotRequest(_context, 10, 11, 0, 1, new[] { state }));

        Assert.AreEqual(
            HostAuthorityMovementProtocol.SnapshotPrefixSize
            + HostAuthorityMovementProtocol.CharacterStateRecordSize,
            body.Length);
        HostWorldSnapshotRequest restored = codec.Decode(body);
        Assert.AreEqual(10u, restored.SnapshotIdentifier);
        Assert.AreEqual(11u, restored.HostTick);
        Assert.AreEqual(7, restored.Characters[0].EntityIdentifier);
        Assert.AreEqual(90f, restored.Characters[0].VisualYaw);
        Assert.IsTrue(restored.Characters[0].IsGrounded);
        Assert.IsTrue(restored.Characters[0].IsCarrying);
    }

    [Test]
    public void Input의_미지_bit와_Fire_Shot_불일치는_거부한다()
    {
        PlayerInputBatchRequestCodec codec = new PlayerInputBatchRequestCodec();
        Assert.Throws<ArgumentOutOfRangeException>(() => codec.Encode(
            new PlayerInputBatchRequest(
                _context,
                1,
                new[] { new HostInputCommandRecord(1, 0, 0, 0, 0, 4, 0, 0, 0) })));
        Assert.Throws<ArgumentException>(() => codec.Encode(
            new PlayerInputBatchRequest(
                _context,
                1,
                new[] { new HostInputCommandRecord(1, 0, 0, 0, 0, 0, 2, 0, 0) })));
    }

    [Test]
    public void Snapshot의_NaN과_잘못된_part는_거부한다()
    {
        HostCharacterStateRecord state = new HostCharacterStateRecord(
            1, 0, 0,
            float.NaN, 0f, 0f, 0f,
            0f, 0f, 0f,
            0f, 0f, 0f,
            0);
        HostWorldSnapshotRequestCodec codec = new HostWorldSnapshotRequestCodec();

        Assert.Throws<ArgumentOutOfRangeException>(() => codec.Encode(
            new HostWorldSnapshotRequest(_context, 1, 1, 0, 1, new[] { state })));
        Assert.Throws<ArgumentOutOfRangeException>(() => codec.Encode(
            new HostWorldSnapshotRequest(
                _context, 1, 1, 1, 1, Array.Empty<HostCharacterStateRecord>())));
    }

    private static byte[] ParseHex(string hex)
    {
        string[] tokens = hex.Split(
            new[] { ' ', '\n', '\r', '\t' },
            StringSplitOptions.RemoveEmptyEntries);
        byte[] bytes = new byte[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
            bytes[i] = Convert.ToByte(tokens[i], 16);
        return bytes;
    }
}
