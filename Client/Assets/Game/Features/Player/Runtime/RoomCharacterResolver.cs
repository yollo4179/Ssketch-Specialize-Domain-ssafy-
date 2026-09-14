using UnityEngine;

/// <summary>
/// 방 명단의 스킨 번호를 캐릭터 프리팹으로 옮깁니다.
/// </summary>
/// <remarks>
/// 캐릭터를 실제로 만드는 곳이 세 군데(로컬 캐릭터 · 호스트 권위 actor · 원격 표시용
/// 캐릭터)라 해석을 한 곳에 모읍니다. 세 곳이 각자 풀면 같은 사람이 화면마다 다른 모습으로
/// 서게 됩니다.
///
/// 표나 명단이 없으면 <see cref="Fallback"/> 로 물러납니다. 스킨을 못 읽었다고 아무도
/// 안 세우는 것보다, 예전처럼 한 캐릭터로 세우는 편이 낫습니다.
/// </remarks>
public sealed class RoomCharacterResolver
{
    private readonly IRoomService _room;
    private readonly CharacterSkinCatalog _catalog;

    public RoomCharacterResolver(IRoomService room, CharacterSkinCatalog catalog, ePrefabId fallback)
    {
        _room = room;
        _catalog = catalog;
        Fallback = fallback;
    }

    /// <summary>표를 못 쓸 때 세울 캐릭터입니다. 씬이 들고 있던 값입니다.</summary>
    public ePrefabId Fallback { get; }

    /// <summary>UDP 스냅샷·권위 actor 는 사람이 아니라 엔티티 번호로 옵니다.</summary>
    public ePrefabId ForEntity(uint entityIdentifier)
    {
        RoomSnapshot room = _room?.Current;
        if (room == null || entityIdentifier == 0) return Fallback;

        for (int index = 0; index < room.Players.Count; index++)
        {
            RoomPlayer player = room.Players[index];
            if (player.EntityIdentifier == entityIdentifier) return Resolve(player.SkinId);
        }

        return Fallback;
    }

    public ePrefabId ForPlayer(ulong playerIdentifier)
    {
        RoomSnapshot room = _room?.Current;
        if (room == null) return Fallback;

        for (int index = 0; index < room.Players.Count; index++)
        {
            RoomPlayer player = room.Players[index];
            if (player.Id == playerIdentifier) return Resolve(player.SkinId);
        }

        return Fallback;
    }

    /// <summary>이 엔티티가 지금 세워야 할 캐릭터가 서 있는 것과 다른지 봅니다.</summary>
    public bool HasChanged(uint entityIdentifier, ePrefabId standing) =>
        ForEntity(entityIdentifier) != standing;

    private ePrefabId Resolve(uint skinIdentifier)
    {
        if (_catalog == null) return Fallback;

        ePrefabId resolved = _catalog.Resolve(skinIdentifier);
        return resolved == ePrefabId.NONE ? Fallback : resolved;
    }
}
