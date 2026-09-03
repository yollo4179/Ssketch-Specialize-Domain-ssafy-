using System;
using System.Collections.Generic;

/// <summary>
/// Entity 종류별로 어떤 프리팹을 쓸지 정합니다.
/// </summary>
/// <remarks>
/// 스포너가 프리팹 ID를 직접 들고 있으면 종류가 늘 때마다 스포너를 고쳐야 합니다.
/// 서버 <c>EntityId</c>가 이미 구간으로 종류를 나눠 두었으므로, 클라이언트도 "이 종류는
/// 이 프리팹"이라는 표를 밖에서 넣어 줍니다.
/// </remarks>
public interface INetworkEntityPrefabCatalog
{
    /// <summary>
    /// 모르는 종류면 false입니다. 스포너는 그 Entity를 만들지 않고 넘어갑니다 —
    /// 서버가 새 종류를 먼저 추가해도 클라이언트가 죽지 않습니다.
    /// </summary>
    bool TryResolve(EntityKind kind, out ePrefabId prefabId);
}

/// <summary>
/// 표 기반 기본 구현입니다.
/// </summary>
/// <remarks>
/// 지금 등록되는 것은 <see cref="EntityKind.Character"/> 하나뿐입니다. NPC나 월드
/// 오브젝트가 생기면 <see cref="Register"/> 한 줄이면 됩니다 — 스포너는 그대로입니다.
/// </remarks>
public sealed class NetworkEntityPrefabCatalog : INetworkEntityPrefabCatalog
{
    private readonly Dictionary<EntityKind, ePrefabId> _prefabsByKind = new();

    public NetworkEntityPrefabCatalog Register(EntityKind kind, ePrefabId prefabId)
    {
        if (kind == EntityKind.Invalid || kind == EntityKind.Unknown)
            throw new ArgumentOutOfRangeException(
                nameof(kind), "Invalid/Unknown 종류에는 프리팹을 붙일 수 없습니다.");

        _prefabsByKind[kind] = prefabId;
        return this;
    }

    public bool TryResolve(EntityKind kind, out ePrefabId prefabId) =>
        _prefabsByKind.TryGetValue(kind, out prefabId);

    /// <summary>캐릭터 하나만 등록된 표를 만듭니다.</summary>
    public static NetworkEntityPrefabCatalog ForCharacters(ePrefabId characterPrefab) =>
        new NetworkEntityPrefabCatalog().Register(EntityKind.Character, characterPrefab);
}
