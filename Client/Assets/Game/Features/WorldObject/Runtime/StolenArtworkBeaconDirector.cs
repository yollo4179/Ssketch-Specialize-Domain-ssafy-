using System;
using UnityEngine;

/// <summary>
/// 서버가 확정한 소유권을 보고 빛기둥을 켜고 끕니다.
/// </summary>
/// <remarks>
/// <b>밖에 떨어져 있는 그림에만 켭니다.</b> 누가 들고 있거나 어느 집에 들어가 있는
/// 동안에는 켜지 않습니다. 판정은 <see cref="ArtworkOwnershipSnapshot.IsLyingOutside"/>
/// 하나뿐이고, 그림 자체의 상태라 방 전원이 같은 기둥을 봅니다.
///
/// <b>그림을 찾는 열쇠는 창작자(OriginalOwner)입니다.</b> 서버는 그림을
/// <c>ArtworkIdentifier</c>(u64)로 부르는데 클라이언트에는 그 번호와 씬의 그림을 잇는
/// 표가 없습니다. 창작자는 훔쳐 가도 바뀌지 않고 라운드마다 사람당 한 점이라 이름 노릇을
/// 합니다. 소유자로 찾으면 안 됩니다 — 그 값이 남의 집에 들어가는 순간 바뀝니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class StolenArtworkBeaconDirector : MonoBehaviour
{
    private IArtworkOwnershipService _ownership;
    private IEntityIdRegistry _entities;
    private Func<Painting[]> _resolvePaintings;
    private bool _configured;

    public void Configure(
        IArtworkOwnershipService ownership,
        IEntityIdRegistry entities,
        Func<Painting[]> resolvePaintings = null)
    {
        if (_configured) return;

        _ownership = ownership ?? throw new ArgumentNullException(nameof(ownership));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _resolvePaintings = resolvePaintings ??
            (() => FindObjectsByType<Painting>(FindObjectsSortMode.None));
        _configured = true;

        _ownership.Changed += Refresh;
        Refresh(_ownership.Current);
    }

    private void OnDestroy()
    {
        if (_ownership != null) _ownership.Changed -= Refresh;
    }

    private void Refresh(ArtworkOwnershipSnapshot snapshot)
    {
        if (!_configured || snapshot == null) return;

        Painting[] paintings = _resolvePaintings();
        if (paintings == null) return;

        for (int index = 0; index < paintings.Length; index++)
        {
            Painting painting = paintings[index];
            if (painting == null) continue;

            Apply(painting, ShouldShow(snapshot, painting));
        }
    }

    private bool ShouldShow(ArtworkOwnershipSnapshot snapshot, Painting painting)
    {
        if (!TryResolveCreator(painting, out ulong creatorPlayerIdentifier)) return false;
        if (!snapshot.TryFindByOriginalOwner(creatorPlayerIdentifier, out ArtworkOwnershipRecord record))
        {
            return false;
        }

        return ArtworkOwnershipSnapshot.IsLyingOutside(record);
    }

    /// <summary>그림을 그린 사람의 PlayerId 입니다. 아직 못 풀면 false 입니다.</summary>
    private bool TryResolveCreator(Painting painting, out ulong playerIdentifier)
    {
        playerIdentifier = 0UL;

        PaintingRecord record = painting.Record;
        if (record == null) return false;

        uint creatorActorIdentifier = record.CreatorActorId;
        if (creatorActorIdentifier == 0u || creatorActorIdentifier > ushort.MaxValue) return false;

        return _entities.TryGetPlayerIdentifier(
            (ushort)creatorActorIdentifier, out playerIdentifier) && playerIdentifier != 0UL;
    }

    /// <summary>
    /// 기둥을 붙이고 켭니다.
    /// </summary>
    /// <remarks>
    /// <b>꺼야 할 때 없으면 만들지 않습니다.</b> 매 알림마다 그림 전부에 컴포넌트를
    /// 달면, 한 번도 도난당한 적 없는 그림에도 실린더와 머티리얼이 생깁니다.
    /// </remarks>
    private static void Apply(Painting painting, bool visible)
    {
        StolenArtworkBeacon beacon = painting.GetComponent<StolenArtworkBeacon>();
        if (beacon == null)
        {
            if (!visible) return;
            beacon = painting.gameObject.AddComponent<StolenArtworkBeacon>();
        }

        beacon.SetVisible(visible);
    }
}
