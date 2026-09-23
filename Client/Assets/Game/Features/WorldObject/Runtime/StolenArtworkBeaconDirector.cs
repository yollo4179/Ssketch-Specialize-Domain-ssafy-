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

    /// <summary>기둥에 쓸 프리팹입니다. 없으면 기둥이 실린더로 섭니다.</summary>
    private GameObject _beamPrefab;

    /// <summary>직전 프레임에 기둥을 세울 수 있는 시간이었는지입니다.</summary>
    private bool _wasBeaconSeason;

    /// <param name="beamPrefab">
    /// 기둥 프리팹입니다(<see cref="ePrefabId.FX_STOLEN_ARTWORK_BEAM"/>). <c>null</c> 이면
    /// 기둥이 실린더로 섭니다 — 서드파티 팩이 반출되지 않은 저장소 대비입니다.
    /// </param>
    public void Configure(
        IArtworkOwnershipService ownership,
        IEntityIdRegistry entities,
        Func<Painting[]> resolvePaintings = null,
        GameObject beamPrefab = null)
    {
        if (_configured) return;

        _beamPrefab = beamPrefab;

        _ownership = ownership ?? throw new ArgumentNullException(nameof(ownership));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _resolvePaintings = resolvePaintings ??
            (() => FindObjectsByType<Painting>(FindObjectsSortMode.None));
        _configured = true;

        _ownership.Changed += Refresh;
        Refresh(_ownership.Current);
    }

    /// <summary>밤이 끝나는 것을 잡습니다.</summary>
    /// <remarks>
    /// <see cref="Refresh"/> 는 2415가 올 때만 돕니다. 페이즈가 바뀌는 순간에는 2415가
    /// 올 이유가 없으므로, 그것만 기다리면 <b>밤이 끝나도 기둥이 그대로 서 있습니다</b>.
    /// </remarks>
    private void Update()
    {
        if (!_configured) return;

        bool season = IsBeaconSeason();
        if (season == _wasBeaconSeason) return;

        _wasBeaconSeason = season;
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

    /// <summary>
    /// 기둥을 세울 수 있는 시간인지입니다.
    /// </summary>
    /// <remarks>
    /// <b>밤에만 세웁니다.</b> 기둥은 "주인 없이 굴러다니는 그림이 저기 있다"는 표시라
    /// 훔치고 되찾는 시간에만 뜻이 있습니다. 아침 평가에서는 그림이 심사대로 옮겨져
    /// 어느 집에도 없는 상태가 되는데, 그대로 두면 평가 내내 기둥이 서 있습니다.
    /// </remarks>
    private static bool IsBeaconSeason()
    {
        PhaseController phase = PhaseController.Instance;
        return phase != null && phase.CurrentPhase == GamePhase.Night;
    }

    private bool ShouldShow(ArtworkOwnershipSnapshot snapshot, Painting painting)
    {
        if (!IsBeaconSeason()) return false;

        // 그림을 찾는 열쇠는 <b>창작자</b>입니다. 소유자로 찾으면 훔쳐 가는 순간
        // 값이 바뀌어 그림을 놓칩니다 — 그 이유는 ArtworkOwnershipSnapshot 주석에
        // 적어 두었습니다.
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
    private void Apply(Painting painting, bool visible)
    {
        StolenArtworkBeacon beacon = painting.GetComponent<StolenArtworkBeacon>();
        if (beacon == null)
        {
            if (!visible) return;
            beacon = painting.gameObject.AddComponent<StolenArtworkBeacon>();
        }

        // 프리팹은 기둥을 세우기 전에 알려 줍니다 — 세운 뒤에는 바뀌지 않습니다.
        beacon.UsePrefab(_beamPrefab);
        beacon.SetVisible(visible);
    }
}
