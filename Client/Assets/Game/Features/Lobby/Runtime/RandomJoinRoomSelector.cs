using System;
using System.Collections.Generic;

/// <summary>
/// 전체 방 목록에서 랜덤 참가 후보를 걸러 무작위 순서로 반환합니다.
/// </summary>
public sealed class RandomJoinRoomSelector
{
    private readonly Random _random;

    public RandomJoinRoomSelector()
        : this(new Random())
    {
    }

    public RandomJoinRoomSelector(Random random)
    {
        _random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public IReadOnlyList<RoomSummary> CreateCandidates(
        IReadOnlyList<RoomSummary> rooms)
    {
        List<RoomSummary> candidates = new List<RoomSummary>();
        if (rooms != null)
        {
            foreach (RoomSummary room in rooms)
            {
                if (IsEligible(room))
                    candidates.Add(room);
            }
        }

        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int swapIndex = _random.Next(i + 1);
            RoomSummary room = candidates[i];
            candidates[i] = candidates[swapIndex];
            candidates[swapIndex] = room;
        }

        return candidates.AsReadOnly();
    }

    public static bool IsEligible(RoomSummary room) =>
        room != null &&
        room.State == RoomState.Waiting &&
        !room.IsPrivateRoom &&
        room.PlayerCount < room.MaximumPlayers;
}
