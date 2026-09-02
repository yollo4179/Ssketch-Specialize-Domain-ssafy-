using System;
using System.Collections.Generic;
using NUnit.Framework;

public sealed class RandomJoinRoomSelectorTests
{
    [Test]
    public void 공개_대기중_정원미달_방만_후보가_된다()
    {
        RoomSummary eligible = Room(1, RoomState.Waiting, 1, 4, false);
        IReadOnlyList<RoomSummary> candidates =
            new RandomJoinRoomSelector(new Random(7)).CreateCandidates(
                new[]
                {
                    eligible,
                    Room(2, RoomState.Playing, 1, 4, false),
                    Room(3, RoomState.Waiting, 4, 4, false),
                    Room(4, RoomState.Waiting, 1, 4, true),
                    null
                });

        Assert.AreEqual(1, candidates.Count);
        Assert.AreSame(eligible, candidates[0]);
    }

    [Test]
    public void 같은_시드는_후보를_같은_랜덤_순서로_섞는다()
    {
        RoomSummary[] rooms =
        {
            Room(1, RoomState.Waiting, 0, 4, false),
            Room(2, RoomState.Waiting, 1, 4, false),
            Room(3, RoomState.Waiting, 2, 4, false),
            Room(4, RoomState.Waiting, 3, 4, false)
        };

        IReadOnlyList<RoomSummary> first =
            new RandomJoinRoomSelector(new Random(1234)).CreateCandidates(rooms);
        IReadOnlyList<RoomSummary> second =
            new RandomJoinRoomSelector(new Random(1234)).CreateCandidates(rooms);

        Assert.AreEqual(rooms.Length, first.Count);
        for (int i = 0; i < first.Count; i++)
            Assert.AreEqual(first[i].RoomIdentifier, second[i].RoomIdentifier);
        CollectionAssert.AreEquivalent(rooms, first);
    }

    [Test]
    public void 방_목록이_없으면_빈_후보를_반환한다()
    {
        IReadOnlyList<RoomSummary> candidates =
            new RandomJoinRoomSelector(new Random(1)).CreateCandidates(null);

        Assert.IsEmpty(candidates);
    }

    private static RoomSummary Room(ulong id, RoomState state,
        byte players, byte maximumPlayers, bool isPrivate) =>
        new RoomSummary(id, state, players, maximumPlayers, 0, isPrivate, $"방 {id}");
}
