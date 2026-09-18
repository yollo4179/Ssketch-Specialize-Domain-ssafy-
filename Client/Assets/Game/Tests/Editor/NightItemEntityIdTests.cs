using System.Collections.Generic;
using NUnit.Framework;

public sealed class NightItemEntityIdTests
{
    [Test]
    public void FiveRoundsAndSixPlayers_AreUniqueAndWithinObjectRange()
    {
        var identifiers = new HashSet<uint>();
        for (byte round = 1; round <= 5; round++)
            for (int player = 0; player < 6; player++)
            {
                Assert.IsTrue(NightItemEntityIds.TryGet(1024, round, player, out uint entity));
                Assert.IsTrue(EntityIdRange.IsWorldObject((ushort)entity));
                Assert.IsTrue(identifiers.Add(entity));
                Assert.IsTrue(NightItemEntityIds.IsReserved(1024, entity));
            }
        Assert.AreEqual(30, identifiers.Count);
        Assert.IsTrue(identifiers.Contains(1536));
        Assert.IsTrue(identifiers.Contains(1565));
        Assert.IsFalse(NightItemEntityIds.IsReserved(1024, 1535));
        Assert.IsFalse(NightItemEntityIds.IsReserved(1024, 1566));
    }

    [Test]
    public void InvalidSlotsAndOutOfRangeBases_AreRejectedWithoutOverflow()
    {
        Assert.IsFalse(NightItemEntityIds.TryGet(1024, 0, 0, out _));
        Assert.IsFalse(NightItemEntityIds.TryGet(1024, 6, 0, out _));
        Assert.IsFalse(NightItemEntityIds.TryGet(1024, 1, -1, out _));
        Assert.IsFalse(NightItemEntityIds.TryGet(1024, 1, 6, out _));
        Assert.IsFalse(NightItemEntityIds.TryGet(999, 1, 0, out _));
        Assert.IsFalse(NightItemEntityIds.TryGet(uint.MaxValue, 1, 0, out _));
        Assert.IsTrue(NightItemEntityIds.TryGet(4458, 5, 5, out uint last));
        Assert.AreEqual(4999u, last);
        Assert.IsFalse(NightItemEntityIds.TryGet(4459, 1, 0, out _));
    }
}
