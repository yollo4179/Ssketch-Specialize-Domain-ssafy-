using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 서버가 확정한 오브젝트 상태를 실제 <see cref="Painting"/> 오브젝트에 반영합니다.
/// </summary>
/// <remarks>
/// <b>읽기 방향만 담당합니다.</b> 입력을 받아 서버에 요청하는 것은 상호작용 쪽 일이고,
/// 여기는 "서버가 이렇게 됐다고 한다"를 화면으로 옮기기만 합니다. 둘을 한 곳에 두면
/// 내가 한 행동과 서버가 확정한 결과가 뒤섞여 무엇이 원인인지 분간이 안 됩니다.
///
/// <b>그림과 EntityId를 잇는 규칙</b>은 주인입니다. 서버가 "오브젝트 1001의 주인은 E2"라고
/// 하면, 클라이언트는 <see cref="Painting.OwnerLabel"/>이 <c>"E2"</c>인 그림에 그 번호를
/// 붙입니다. 참가자마다 그림이 한 장이라는 지금 규칙에서만 성립하며, 한 사람이 여러 장을
/// 갖게 되면 서버가 생성 시점에 번호를 알려주는 방식이 필요합니다.
///
/// 캔버스 이미지는 다루지 않습니다(1차 범위 제외). 소유권과 위치만 맞춥니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class PaintingNetworkBridge : MonoBehaviour
{
    private IWorldObjectService _objects;
    private IEntityIdRegistry _entities;
    private Func<ushort, Transform> _resolveHolderAnchor;
    private Func<int, House> _resolveHouse;

    private readonly Dictionary<ushort, Painting> _paintingsByEntity = new();
    private bool _configured;

    /// <summary>모르는 오브젝트라 반영하지 못한 알림 수입니다. 진단용입니다.</summary>
    public int UnresolvedUpdates { get; private set; }

    /// <summary>
    /// 서버는 아는데 아직 화면의 그림과 잇지 못한 수입니다.
    /// </summary>
    /// <remarks>
    /// 값을 들고 있지 않고 그때그때 셉니다. 전체 훑기와 개별 알림이 각자 더하고 빼면
    /// 두 경로가 어긋나 실제로는 다 이었는데도 계속 훑거나, 반대로 남았는데 멈춥니다.
    /// 오브젝트가 넷뿐이라 세는 비용이 어긋남을 관리하는 비용보다 쌉니다.
    /// </remarks>
    public int PendingBindings
    {
        get
        {
            if (!_configured) return 0;

            int paintings = 0;
            IReadOnlyList<WorldObjectState> objects = _objects.Objects;
            for (int i = 0; i < objects.Count; i++)
                if (objects[i].Kind == WorldObjectKind.Painting) paintings++;

            return paintings - _paintingsByEntity.Count;
        }
    }

    /// <summary>재시도로 실제로 다시 훑은 횟수입니다. 진단용입니다.</summary>
    public int RebindAttempts { get; private set; }

    /// <summary>아직 못 이은 그림이 있을 때 다시 훑는 간격(초)입니다.</summary>
    private const float RebindInterval = 0.5f;

    private float _nextRebindTime;

    /// <param name="resolveHolderAnchor">
    /// 캐릭터 EntityId를 받아 그림을 매달 Transform을 돌려줍니다. 그 캐릭터가 화면에
    /// 없으면 null을 돌려주면 됩니다.
    /// </param>
    /// <param name="resolveHouse">
    /// 자리 인덱스를 받아 그 집을 돌려줍니다. 없으면 null입니다.
    /// </param>
    public void Configure(
        IWorldObjectService objects,
        IEntityIdRegistry entities,
        Func<ushort, Transform> resolveHolderAnchor,
        Func<int, House> resolveHouse)
    {
        _objects = objects ?? throw new ArgumentNullException(nameof(objects));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _resolveHolderAnchor = resolveHolderAnchor
            ?? throw new ArgumentNullException(nameof(resolveHolderAnchor));
        _resolveHouse = resolveHouse ?? throw new ArgumentNullException(nameof(resolveHouse));

        _objects.Changed += OnObjectChanged;
        _objects.Resynchronized += OnResynchronized;
        _configured = true;

        ApplyAll();
    }

    /// <summary>
    /// 아직 못 이은 그림이 있으면 주기적으로 다시 훑습니다.
    /// </summary>
    /// <remarks>
    /// 서버는 라운드 시작에 참가자 수만큼 그림 오브젝트를 미리 만들지만, 화면의
    /// <see cref="Painting"/>은 각자 <b>다 그린 뒤에야</b> 생깁니다. 그 사이에 온 알림은
    /// 이을 대상이 없어 버려지는데, 그림이 생긴 뒤에 서버가 그 오브젝트에 대해 다시
    /// 알림을 보낸다는 보장이 없습니다(아무도 건드리지 않으면 보낼 이유가 없습니다).
    ///
    /// 그러면 그 그림은 영영 번호를 못 받고, 집으려 할 때 <c>0</c>이 나와 서버를 거치지
    /// 않는 로컬 처리로 새 버립니다. 화면에서는 멀쩡히 집히므로 알아채기도 어렵습니다.
    ///
    /// 참가자가 넷이라 다시 훑는 비용은 무시할 만하고, 다 이어지면 멈춥니다.
    /// </remarks>
    private void Update()
    {
        if (!_configured) return;
        if (Time.time < _nextRebindTime) return;

        _nextRebindTime = Time.time + RebindInterval;
        if (PendingBindings <= 0) return;

        RebindAttempts++;
        ApplyAll();
    }

    private void OnDestroy()
    {
        if (_objects == null) return;
        _objects.Changed -= OnObjectChanged;
        _objects.Resynchronized -= OnResynchronized;
    }

    /// <summary>EntityId로 그림을 찾습니다. 상호작용 쪽이 대상을 지목할 때 씁니다.</summary>
    public bool TryGetPainting(ushort entityIdentifier, out Painting painting) =>
        _paintingsByEntity.TryGetValue(entityIdentifier, out painting);

    /// <summary>그림으로 EntityId를 찾습니다. 명령을 보낼 때 씁니다.</summary>
    public bool TryGetEntityIdentifier(Painting painting, out ushort entityIdentifier)
    {
        entityIdentifier = 0;
        if (painting == null) return false;

        foreach (KeyValuePair<ushort, Painting> pair in _paintingsByEntity)
        {
            if (pair.Value != painting) continue;
            entityIdentifier = pair.Key;
            return true;
        }

        return false;
    }

    private void OnResynchronized() => ApplyAll();

    private void OnObjectChanged(WorldObjectChange change) => Apply(change.Current);

    /// <summary>
    /// 전체 목록을 다시 받았을 때 화면을 통째로 맞춥니다.
    /// </summary>
    /// <remarks>
    /// 매핑을 지우고 다시 만듭니다. 증분으로 고치면 그 사이 그림이 새로 생기거나 사라진
    /// 경우를 놓치는데, 참가자가 넷이라 다시 만드는 비용이 무시할 만합니다.
    /// </remarks>
    private void ApplyAll()
    {
        if (!_configured) return;

        _paintingsByEntity.Clear();
        IReadOnlyList<WorldObjectState> objects = _objects.Objects;

        for (int i = 0; i < objects.Count; i++) Apply(objects[i]);
    }

    private void Apply(WorldObjectState state)
    {
        if (!_configured) return;
        if (state.Kind != WorldObjectKind.Painting) return;

        Painting painting = Resolve(state);
        if (painting == null)
        {
            // 아직 그려지지 않았거나 이 클라이언트에 없는 그림입니다. 다음 알림이나
            // 전체 목록에서 다시 시도합니다 — 여기서 만들지는 않습니다.
            UnresolvedUpdates++;
            return;
        }

        _paintingsByEntity[state.EntityIdentifier] = painting;
        ApplyPlacement(painting, state);
    }

    /// <summary>
    /// 이미 번호가 붙은 그림이면 그대로 쓰고, 아니면 주인 라벨로 찾습니다.
    /// </summary>
    private Painting Resolve(WorldObjectState state)
    {
        if (_paintingsByEntity.TryGetValue(state.EntityIdentifier, out Painting known) &&
            known != null)
            return known;

        if (state.OwnerEntityIdentifier == 0) return null;

        string ownerLabel = MatchIdentity.LabelFor(state.OwnerEntityIdentifier);
        foreach (Painting painting in
            UnityEngine.Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            if (painting != null && painting.OwnerLabel == ownerLabel) return painting;
        }

        return null;
    }

    /// <summary>
    /// 소지자와 자리를 화면에 반영합니다.
    /// </summary>
    /// <remarks>
    /// 들고 있는 사람이 있으면 그 캐릭터에 매답니다. 위치를 따로 보내지 않는 것은
    /// 의도입니다 — 손에 붙어 있으면 캐릭터의 30Hz 스냅샷을 그대로 따라가므로
    /// 오브젝트 위치를 위해 트래픽을 더 쓸 이유가 없습니다.
    /// </remarks>
    private void ApplyPlacement(Painting painting, WorldObjectState state)
    {
        string ownerLabel = MatchIdentity.LabelFor(state.OwnerEntityIdentifier);
        painting.SetOwnerLabel(ownerLabel);
        painting.EnsureRegistered();

        PaintingRecord record = painting.Record;
        uint lastSecuredHouseId = record != null ? record.LastSecuredHouseId : 0;

        if (state.IsHeld)
        {
            uint carrierActorId = PaintingActors.IdOf(
                MatchIdentity.LabelFor(state.HolderEntityIdentifier));
            PaintingAuthorityService.Ledger.ApplyAuthoritativeState(
                painting.PaintingId,
                ePaintingState.Carried,
                carrierActorId,
                lastSecuredHouseId,
                0);

            // 내가 든 것은 건드리지 않습니다. 로컬 소지는 PlayerInteractor가
            // 소유하고 있고(이동 속도 감속, E로 놓기, 기절 시 놓침이 거기 묶여 있음),
            // 여기서도 붙이면 부모가 두 번 바뀌며 서로 뺏습니다.
            // 확정을 받아 실제로 손에 붙이는 것은 NetworkedCarryArbiter입니다.
            if (state.HolderEntityIdentifier == _objects.LocalEntityIdentifier) return;

            Transform anchor = _resolveHolderAnchor(state.HolderEntityIdentifier);
            if (anchor == null) return; // 그 캐릭터가 아직 화면에 없습니다.

            AttachTo(painting, anchor);
            return;
        }

        if (state.IsPlaced)
        {
            House house = _resolveHouse(state.LocationSlot);
            if (house == null) return;

            PaintingAuthorityService.Ledger.ApplyAuthoritativeState(
                painting.PaintingId,
                ePaintingState.InHome,
                PaintingActors.None,
                house.HouseId,
                House.DisplaySlotId);

            Detach(painting);
            house.ApplyConfirmedPainting(painting);
            return;
        }

        // 들려 있지도 걸려 있지도 않은 상태 — 바닥에 놓인 것입니다.
        PaintingAuthorityService.Ledger.ApplyAuthoritativeState(
            painting.PaintingId,
            ePaintingState.Dropped,
            PaintingActors.None,
            lastSecuredHouseId,
            0);
        Detach(painting);
    }

    private static void AttachTo(Painting painting, Transform anchor)
    {
        Transform target = painting.transform;
        if (target.parent == anchor) return;

        Rigidbody body = painting.GetComponent<Rigidbody>();
        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            body.isKinematic = true;
            body.detectCollisions = false;
        }

        Collider collider = painting.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;

        target.SetParent(anchor, false);
        target.localPosition = Vector3.zero;
        target.localRotation = Quaternion.identity;
    }

    private static void Detach(Painting painting)
    {
        Transform target = painting.transform;
        if (target.parent == null) return;

        target.SetParent(null, true);

        Collider collider = painting.GetComponent<Collider>();
        if (collider != null) collider.enabled = true;

        Rigidbody body = painting.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.isKinematic = false;
            body.detectCollisions = true;
        }
    }
}
