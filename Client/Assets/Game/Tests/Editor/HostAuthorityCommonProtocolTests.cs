using System;
using NUnit.Framework;

public sealed class HostAuthorityCommonProtocolTests
{
    private readonly HostAuthorityWorldContext _context =
        new HostAuthorityWorldContext(7, 8, 9);

    [Test]
    public void 공통_권위_ID는_요구된_7000번대다()
    {
        Assert.AreEqual(7000, (ushort)PacketId.CharacterInteractionRequest);
        Assert.AreEqual(7020, (ushort)PacketId.HostObjectSpawnRequest);
        Assert.AreEqual(7023, (ushort)PacketId.ObjectDespawnNotification);
        Assert.AreEqual(7040, (ushort)PacketId.HostStateEffectApplyRequest);
        Assert.AreEqual(7043, (ushort)PacketId.StateEffectRemovedNotification);
        Assert.AreEqual(7060, (ushort)PacketId.HostGameLifecycleRequest);
        Assert.AreEqual(7063, (ushort)PacketId.GameLifecycleReadyNotification);
    }

    [Test]
    public void 공통_권위_메시지는_TCP에서만_허용된다()
    {
        MessageRegistry registry = MessageRegistry.CreateDefault();
        PacketId[] ids =
        {
            PacketId.HostObjectSpawnRequest,
            PacketId.ObjectSpawnNotification,
            PacketId.HostObjectDespawnRequest,
            PacketId.ObjectDespawnNotification,
            PacketId.HostStateEffectApplyRequest,
            PacketId.StateEffectAppliedNotification,
            PacketId.HostStateEffectRemoveRequest,
            PacketId.StateEffectRemovedNotification,
            PacketId.HostGameLifecycleRequest,
            PacketId.GameLifecycleNotification,
            PacketId.GameLifecycleReadyRequest,
            PacketId.GameLifecycleReadyNotification,
        };

        foreach (PacketId id in ids)
        {
            Assert.IsTrue(registry.IsAllowed(id, NetworkMessageTransport.Tcp), id.ToString());
            Assert.IsFalse(registry.IsAllowed(id, NetworkMessageTransport.Udp), id.ToString());
        }
    }

    [Test]
    public void Object_Spawn과_Despawn이_왕복한다()
    {
        AuthorityObjectSpawnRecord spawn = new AuthorityObjectSpawnRecord(
            10, 11, 12,
            1f, 2f, 3f,
            0f, 0f, 0f, 1f,
            13);
        ObjectSpawnNotificationCodec spawnCodec = new ObjectSpawnNotificationCodec();
        ObjectSpawnNotification restoredSpawn = spawnCodec.Decode(
            spawnCodec.Encode(new ObjectSpawnNotification(_context, spawn)));
        Assert.AreEqual(_context, restoredSpawn.Context);
        Assert.AreEqual(10, restoredSpawn.Record.EntityIdentifier);
        Assert.AreEqual(11u, restoredSpawn.Record.PrefabDefinitionIdentifier);
        Assert.AreEqual(13, restoredSpawn.Record.OwnerEntityIdentifier);

        AuthorityObjectDespawnRecord despawn =
            new AuthorityObjectDespawnRecord(10, 14, 2, 15);
        ObjectDespawnNotificationCodec despawnCodec = new ObjectDespawnNotificationCodec();
        ObjectDespawnNotification restoredDespawn = despawnCodec.Decode(
            despawnCodec.Encode(new ObjectDespawnNotification(_context, despawn)));
        Assert.AreEqual(14u, restoredDespawn.Record.StateRevision);
        Assert.AreEqual(15u, restoredDespawn.Record.HostTick);
    }

    [Test]
    public void _7020_ObjectSpawn_골든벡터()
    {
        byte[] body = new HostObjectSpawnRequestCodec().Encode(
            new HostObjectSpawnRequest(
                _context,
                new AuthorityObjectSpawnRecord(
                    10, 11, 12,
                    1f, 2f, 3f,
                    0f, 0f, 0f, 1f,
                    13)));

        CollectionAssert.AreEqual(ParseHex(
            "07 00 00 00 00 00 00 00 08 00 00 00 09 00 00 00 " +
            "0A 00 0B 00 00 00 0C 00 00 00 " +
            "00 00 80 3F 00 00 00 40 00 00 40 40 " +
            "00 00 00 00 00 00 00 00 00 00 00 00 00 00 80 3F 0D 00"), body);
    }

    [Test]
    public void StateEffect_적용과_해제가_왕복한다()
    {
        AuthorityStateEffectRecord effect =
            new AuthorityStateEffectRecord(20, 10, 3, 100, 160, 11);
        StateEffectAppliedNotificationCodec applyCodec =
            new StateEffectAppliedNotificationCodec();
        StateEffectAppliedNotification applied = applyCodec.Decode(
            applyCodec.Encode(new StateEffectAppliedNotification(_context, effect)));
        Assert.AreEqual(20u, applied.Record.EffectInstanceIdentifier);
        Assert.AreEqual(160u, applied.Record.EndTick);

        AuthorityStateEffectRemovalRecord removal =
            new AuthorityStateEffectRemovalRecord(20, 10, 140, 4);
        StateEffectRemovedNotificationCodec removeCodec =
            new StateEffectRemovedNotificationCodec();
        StateEffectRemovedNotification removed = removeCodec.Decode(
            removeCodec.Encode(new StateEffectRemovedNotification(_context, removal)));
        Assert.AreEqual(140u, removed.Record.EndTick);
        Assert.AreEqual(4, removed.Record.Reason);
    }

    [Test]
    public void Lifecycle과_Ready가_왕복한다()
    {
        AuthorityGameLifecycleRecord lifecycle = new AuthorityGameLifecycleRecord(
            30, AuthorityGamePhase.Playing, 300, 0x11223344);
        GameLifecycleNotificationCodec lifecycleCodec =
            new GameLifecycleNotificationCodec();
        GameLifecycleNotification restored = lifecycleCodec.Decode(
            lifecycleCodec.Encode(new GameLifecycleNotification(_context, lifecycle)));
        Assert.AreEqual(AuthorityGamePhase.Playing, restored.Record.Phase);
        Assert.AreEqual(300u, restored.Record.EffectiveTick);

        AuthorityGameReadyRecord ready = new AuthorityGameReadyRecord(10, 30, 2, true);
        GameLifecycleReadyNotificationCodec readyCodec =
            new GameLifecycleReadyNotificationCodec();
        GameLifecycleReadyNotification restoredReady = readyCodec.Decode(
            readyCodec.Encode(new GameLifecycleReadyNotification(_context, ready)));
        Assert.AreEqual(10, restoredReady.Record.ActorEntityIdentifier);
        Assert.AreEqual(2u, restoredReady.Record.BaselineRevision);
        Assert.IsTrue(restoredReady.Record.IsReady);
    }

    [Test]
    public void _7060_Lifecycle_골든벡터()
    {
        byte[] body = new HostGameLifecycleRequestCodec().Encode(
            new HostGameLifecycleRequest(
                _context,
                new AuthorityGameLifecycleRecord(
                    30, AuthorityGamePhase.Playing, 300, 0x11223344)));

        CollectionAssert.AreEqual(ParseHex(
            "07 00 00 00 00 00 00 00 08 00 00 00 09 00 00 00 " +
            "1E 00 00 00 03 2C 01 00 00 44 33 22 11"), body);
    }

    [Test]
    public void Spawn의_NaN과_비정규화_회전은_거부한다()
    {
        HostObjectSpawnRequestCodec codec = new HostObjectSpawnRequestCodec();
        Assert.Throws<System.ArgumentOutOfRangeException>(() => codec.Encode(
            new HostObjectSpawnRequest(
                _context,
                new AuthorityObjectSpawnRecord(
                    1, 1, 1,
                    float.NaN, 0f, 0f,
                    0f, 0f, 0f, 1f,
                    0))));
        Assert.Throws<System.ArgumentOutOfRangeException>(() => codec.Encode(
            new HostObjectSpawnRequest(
                _context,
                new AuthorityObjectSpawnRecord(
                    1, 1, 1,
                    0f, 0f, 0f,
                    0f, 0f, 0f, 2f,
                    0))));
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
