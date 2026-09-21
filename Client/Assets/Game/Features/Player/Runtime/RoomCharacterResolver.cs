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
    public ePrefabId ForEntity(uint entityIdentifier) =>
        TryForEntity(entityIdentifier, out ePrefabId character) ? character : Fallback;

    /// <summary>
    /// 명단으로 <b>답할 수 있을 때만</b> true 입니다.
    /// </summary>
    /// <remarks>
    /// "모른다"와 "기본 캐릭터다"를 같은 값으로 돌려주면 서 있는 캐릭터를
    /// 갈아끼울지 판단하는 쪽이 오판합니다. 방 명단이 잠시 비거나(씬 전환·퇴장)
    /// 그 엔티티가 명단에서 빠진 순간, 고양이로 서 있던 사람이 기본 캐릭터로
    /// 바뀐 것처럼 보여 지웠다 세우기를 반복합니다. 갈아끼는 쪽은 <b>확실히
    /// 다를 때만</b> 움직여야 합니다.
    /// </remarks>
    public bool TryForEntity(uint entityIdentifier, out ePrefabId character)
    {
        character = Fallback;

        RoomSnapshot room = _room?.Current;
        if (room == null || entityIdentifier == 0) return false;

        for (int index = 0; index < room.Players.Count; index++)
        {
            RoomPlayer player = room.Players[index];
            if (player.EntityIdentifier != entityIdentifier) continue;

            character = Resolve(player.SkinId);
            return true;
        }

        return false;
    }

    /// <summary>
    /// 서 있는 캐릭터를 갈아끼워야 하는지 봅니다. <b>모르면 그대로 둡니다.</b>
    /// </summary>
    public bool ShouldReplace(uint entityIdentifier, ePrefabId standing) =>
        TryForEntity(entityIdentifier, out ePrefabId character) && character != standing;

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

    /// <summary>
    /// Room 명단에서 캐릭터 EntityId에 대응하는 플레이어 정보를 찾습니다.
    /// 캐릭터 오브젝트에 PlayerId/닉네임 같은 신원을 연결할 때 사용합니다.
    /// </summary>
    public bool TryGetPlayer(uint entityIdentifier, out RoomPlayer player)
    {
        player = null;
        RoomSnapshot room = _room?.Current;
        if (room == null || entityIdentifier == 0 || entityIdentifier > ushort.MaxValue)
            return false;

        for (int index = 0; index < room.Players.Count; index++)
        {
            RoomPlayer candidate = room.Players[index];
            if (candidate.EntityIdentifier != (ushort)entityIdentifier) continue;

            player = candidate;
            return true;
        }

        return false;
    }

    private ePrefabId Resolve(uint skinIdentifier)
    {
        if (_catalog == null) return Fallback;

        ePrefabId resolved = _catalog.Resolve(skinIdentifier);
        return resolved == ePrefabId.NONE ? Fallback : resolved;
    }
}
