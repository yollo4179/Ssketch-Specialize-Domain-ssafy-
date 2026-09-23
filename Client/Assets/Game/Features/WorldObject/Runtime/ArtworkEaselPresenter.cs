using System;
using UnityEngine;

/// <summary>
/// 창작자의 집 안에 있는 그림을 그 집 화판에 겁니다.
/// </summary>
/// <remarks>
/// <b>새 와이어 상태를 만들지 않습니다.</b> 필요한 두 값이 이미 2415로 방 전체에 옵니다 —
/// 누가 그렸는지(<c>OriginalOwnerPlayerIdentifier</c>)와 지금 어느 집에 있는지
/// (<c>CurrentHouseOwnerPlayerIdentifier</c>). 둘이 같으면 창작자의 집에 있는 것이고,
/// 모든 클라이언트가 같은 값을 보므로 각자 같은 결론을 냅니다.
///
/// 처음에는 <c>HostObjectAction.PlacePainting</c>(8번)으로 걸기를 확정하려 했습니다.
/// 그런데 서버가 <c>Mode=Placed</c> 커밋을 <b>파싱 단계에서 버립니다</b> —
/// <c>HostAuthorityHandler.ParseObjectCommit</c>에 그 갈래가 없고, 거절이 로그도 남기지
/// 않아 화면에는 "E를 눌렀는데 아무 일도 없다"로만 보였습니다. 프로토콜을 늘리는 대신
/// 이미 흐르는 값으로 같은 결과를 냅니다.
///
/// <b>자리는 여기서 계산하지 않습니다.</b> 원장의 상태만 <see cref="ePaintingState.InHome"/>로
/// 맞추고, 실제로 거는 것은 0.25초마다 도는 <see cref="HousePaintingDisplay"/>입니다 —
/// 창작자 본인 그림은 화판, 훔쳐 온 그림은 벽으로 가르는 규칙이 이미 거기 있습니다.
/// 두 곳에서 자리를 정하면 서로 덮어씁니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class ArtworkEaselPresenter : MonoBehaviour
{
    private IArtworkOwnershipService _ownership;
    private IEntityIdRegistry _entities;
    private Func<Painting[]> _resolvePaintings;
    private Func<Painting, bool> _isHeldByAnyone;
    private bool _configured;

    /// <summary>다시 판단하기까지 기다리는 시간(초)입니다.</summary>
    /// <remarks>
    /// 소유권 알림(2415)만으로는 부족합니다. 거는 조건이 <b>그림의 자리</b>에도 걸려
    /// 있는데, 집 안에서 그림을 화판 앞으로 옮기는 동안에는 소유권이 바뀌지 않아
    /// 알림이 오지 않습니다. 그것만 기다리면 <b>영영 걸리지 않습니다</b>.
    ///
    /// <see cref="HousePaintingDisplay"/>의 레이아웃 갱신과 같은 주기입니다 — 어차피
    /// 실제로 거는 것은 그쪽이라 더 자주 볼 이유가 없습니다.
    /// </remarks>
    private const float ReevaluateIntervalSeconds = .25f;

    private float _nextEvaluation;


    /// <param name="isHeldByAnyone">
    /// <b>서버 확정 기준</b>으로 누군가 들고 있는지 묻습니다. 로컬
    /// <c>CarryableObject.IsHeld</c> 로는 안 됩니다 — 그 깃발은 내 손에 들 때만 서고,
    /// 남이 든 그림을 붙이는 <c>PaintingNetworkBridge.AttachTo</c> 는 세우지 않습니다.
    /// 그것만 보면 남이 창작자 집 안에서 그림을 들고 걸어 다니는 동안 원장이
    /// <c>InHome</c>이 되어 화면마다 그림 자리가 갈립니다.
    /// </param>
    public void Configure(
        IArtworkOwnershipService ownership,
        IEntityIdRegistry entities,
        Func<Painting, bool> isHeldByAnyone,
        Func<Painting[]> resolvePaintings = null)
    {
        if (_configured) return;

        _ownership = ownership ?? throw new ArgumentNullException(nameof(ownership));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _isHeldByAnyone = isHeldByAnyone ?? throw new ArgumentNullException(nameof(isHeldByAnyone));
        _resolvePaintings = resolvePaintings ??
            (() => FindObjectsByType<Painting>(FindObjectsSortMode.None));
        _configured = true;

        _ownership.Changed += Refresh;
        Refresh(_ownership.Current);
    }

    private void Update()
    {
        if (!_configured) return;
        if (Time.unscaledTime < _nextEvaluation) return;

        _nextEvaluation = Time.unscaledTime + ReevaluateIntervalSeconds;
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
            if (painting == null || painting.IsArchived ||
                painting.HasPresentationOverride)
            {
                continue;
            }

            // 손이 임자인 동안에는 건드리지 않습니다. 들고 있는 그림을 화판 상태로
            // 바꾸면 손과 화판이 같은 그림을 두고 싸웁니다.
            //
            // <b>남의 손도 손입니다.</b> 판정은 서버 확정으로 합니다 — 자세한 이유는
            // Configure 의 isHeldByAnyone 주석에 있습니다.
            if (_isHeldByAnyone(painting)) continue;

            ReportHouseZone(snapshot, painting);

            // <b>2415 소유권은 보지 않습니다.</b> 그 값을 세우는 배달 존은 문 바깥
            // 앞마당(z=-5.8 ~ -7.8, 반경 4m)에 있고 이젤은 집 안쪽(-3.1, 1.2, 0.2)이라,
            // 둘이 6.8~8.6m 떨어져 있습니다. <b>이젤에 다가갈수록 "집 안에 있다"가
            // 거짓이 됩니다</b> — 그 조건을 쓰면 영영 걸리지 않습니다.
            //
            // 대신 그림의 주인 라벨로 창작자의 집을 찾고, 그 집 화판 존 안인지만 봅니다.
            // 훔친 그림이 도둑 집에 있어도 창작자 집 화판 존은 아니므로 걸리지 않습니다.
            House house = House.FindByOwner(painting.OwnerLabel);
            if (house == null) continue;

            // <b>화판 앞까지 가져와야 걸립니다.</b> 소유권은 집 둘레 4m 짜리 배달 존이
            // 정하지만, 거는 것까지 그 범위로 묶으면 마당을 지나가기만 해도 그림이
            // 화판으로 순간이동합니다 — 실제로 "문 바깥에서 기단까지" 그랬습니다.
            if (!house.IsAtDisplaySlot(painting)) continue;

            // <b>이미 걸려 있으면 아무것도 하지 않습니다.</b> 이 루프는 0.25초마다 도는데,
            // 그때마다 원장을 쓰고 2414 를 보내면 그림 하나당 초당 네 통이 나갑니다.
            PaintingRecord ledgerRecord = painting.Record;
            if (ledgerRecord != null &&
                ledgerRecord.State == ePaintingState.InHome &&
                ledgerRecord.LastSecuredHouseId == house.HouseId)
            {
                continue;
            }

            PaintingAuthorityService.Ledger.ApplyAuthoritativeState(
                painting.PaintingId,
                ePaintingState.InHome,
                PaintingActors.None,
                house.HouseId,
                House.DisplaySlotId);
        }
    }

    /// <summary>
    /// 그림이 지금 어느 집 배달 존에 있는지를 서버에 알립니다.
    /// </summary>
    /// <remarks>
    /// <b>트리거로는 못 잡습니다.</b> 들고 있는 동안에는 <c>AttachTo</c> 가 콜라이더를
    /// 꺼 버려서, 그림을 <b>들고 문을 통과하는 순간</b>에 <c>OnTriggerEnter</c> 가
    /// 발생하지 않습니다. 집 안에서 내려놓을 때 다시 켜지며 나기를 기대해야 하는데
    /// 그 창이 좁습니다. 실제로 "훔친 그림을 자기 집에 가져다 놓았는데 빛기둥이 그대로"가
    /// 이것입니다 — 점수 귀속은 로컬 원장이라 바뀌는데, 빛기둥이 읽는 서버 기록만 안
    /// 바뀝니다.
    ///
    /// 나가는 쪽은 이미 같은 이유로 트리거를 포기했습니다
    /// (<c>ArtworkHouseReporter.ReportLeftAnyHouse</c>). 들어오는 쪽도 같게 맞춥니다.
    ///
    /// <b>서버가 이미 아는 것과 다를 때만 보냅니다.</b> 이 루프는 0.25초마다 도는데
    /// 매번 보내면 그림 하나당 초당 네 통이 나갑니다. 호스트가 아니면
    /// <c>ArtworkHouseReporter</c> 가 자체 게이트로 막으므로 여기서는 따로 보지 않습니다.
    ///
    /// <b>"직전에 내가 보낸 값"으로 걸러서는 안 됩니다.</b> 서버 기록을 바꾸는 길이
    /// 여기 말고도 있습니다 — 그림을 집는 순간
    /// <c>HostAuthorityPaintingObjectController.OnStateCommitted</c> 가
    /// <see cref="ArtworkHouseReporter.ReportLeftAnyHouse"/> 를 직접 부릅니다. 로컬
    /// 캐시로 거르면 그 길을 못 보고 <b>집 안에서 집었다 놓는 순간 캐시와 서버가
    /// 어긋난 채 굳습니다</b>: 캐시는 "57집"인데 서버는 0 이라, 같은 집에 다시 놓아도
    /// "안 바뀌었다"며 건너뛰고 빛기둥이 켜진 채 남습니다. 실제로 그랬습니다.
    /// 그래서 기준을 서버 기록 자체로 둡니다 — 누가 어디서 바꾸든 0.25초 안에 맞춰집니다.
    /// </remarks>
    private void ReportHouseZone(ArtworkOwnershipSnapshot snapshot, Painting painting)
    {
        House zoneHouse = House.FindByDeliveryZone(painting.transform.position);

        // <b>화판도 "그 집 안"입니다.</b> 이젤은 배달 존 바깥(집 중심에서 6.8~8.6m)이라
        // 이것 없이는 화판에 걸어 두어도 서버가 "밖에 있다"로 보고 빛기둥이 안 꺼집니다.
        if (zoneHouse == null)
        {
            House creatorHouse = House.FindByOwner(painting.OwnerLabel);
            if (creatorHouse != null && creatorHouse.IsAtDisplaySlot(painting))
                zoneHouse = creatorHouse;
        }

        // 집을 못 풀면 보낼 값을 모릅니다. 0(집 밖)으로 단정하면 <b>멀쩡히 집에 있는
        // 그림을 밖으로 되돌려</b> 버리므로, 아무것도 하지 않고 다음 주기를 기다립니다.
        ulong desiredHouseOwner = 0UL;
        if (zoneHouse != null &&
            !TryResolveHouseOwner(zoneHouse, out desiredHouseOwner))
        {
            return;
        }

        if (IsServerAlreadyAt(snapshot, painting, desiredHouseOwner)) return;

        if (zoneHouse != null) ArtworkHouseReporter.ReportEntered(zoneHouse, painting);
        else ArtworkHouseReporter.ReportLeftAnyHouse(painting);
    }

    /// <summary>
    /// 서버 기록이 이미 <paramref name="houseOwnerPlayerIdentifier"/> 인지입니다.
    /// </summary>
    /// <remarks>
    /// 기록을 못 찾으면 <c>false</c> 입니다 — 아직 2415 가 오기 전이라 모르는 것이고,
    /// 모를 때는 보내는 쪽이 안전합니다. 한 번 보내면 답이 와서 다음 주기부터 조용해집니다.
    /// </remarks>
    private bool IsServerAlreadyAt(
        ArtworkOwnershipSnapshot snapshot, Painting painting, ulong houseOwnerPlayerIdentifier)
    {
        if (snapshot == null) return false;
        if (!TryResolveCreator(painting, out ulong creatorPlayerIdentifier)) return false;
        if (!snapshot.TryFindByOriginalOwner(
                creatorPlayerIdentifier, out ArtworkOwnershipRecord record))
        {
            return false;
        }

        return record.CurrentHouseOwnerPlayerIdentifier == houseOwnerPlayerIdentifier;
    }

    /// <summary>집주인의 PlayerId 입니다. 주인이 없거나 아직 못 풀면 false 입니다.</summary>
    private bool TryResolveHouseOwner(House house, out ulong playerIdentifier)
    {
        playerIdentifier = 0UL;

        uint ownerActorIdentifier = house.HouseId;
        if (ownerActorIdentifier == 0u || ownerActorIdentifier > ushort.MaxValue) return false;

        return _entities.TryGetPlayerIdentifier(
            (ushort)ownerActorIdentifier, out playerIdentifier) && playerIdentifier != 0UL;
    }

    /// <summary>그림을 그린 사람의 PlayerId 입니다. 아직 못 풀면 false 입니다.</summary>
    /// <remarks>
    /// <see cref="StolenArtworkBeaconDirector"/>와 같은 방식입니다 — 소유자가 아니라
    /// <b>창작자</b>로 찾습니다. 소유자는 남의 집에 들어가는 순간 바뀌어 그림을 놓칩니다.
    /// </remarks>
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
}
