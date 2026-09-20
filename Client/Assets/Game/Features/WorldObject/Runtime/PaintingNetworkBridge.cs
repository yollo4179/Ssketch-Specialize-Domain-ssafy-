using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 완성된 그림을 Host Object Entity에 연결하고 서버 확정 상태를 화면에 반영합니다.
/// </summary>
/// <remarks>
/// 호스트는 새 <see cref="Painting"/>을 2400으로 등록하고, 이 컴포넌트가 소유한
/// <see cref="HostAuthorityPaintingObjectController"/>가 2405를 판정합니다. 모든 참가자는
/// 2401로 그림과 EntityId를 잇고 2409 확정만 화면에 적용합니다.
///
/// <b>그림과 EntityId를 잇는 규칙</b>은 2401의 최초 창작자와 생성 위치입니다. 같은 창작자의 그림이
/// 여러 장이면 아직 연결되지 않은 그림 중 spawn 위치와 가장 가까운 것을 선택합니다.
///
/// 캔버스 이미지는 Day 종료 때 각 클라이언트가 같은 authoritative Drawing 원장으로
/// 재구성합니다. 최초 창작자는 그림 식별용 불변값이고, 밤 도난 뒤의 점수 귀속 소유자는
/// 배치된 집으로 따로 판정합니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class PaintingNetworkBridge : MonoBehaviour
{
    private const uint PaintingDefinitionIdentifier = 646;
    private const uint FirstPaintingEntityOffset = 100;

    private IWorldObjectService _objects;
    private IEntityIdRegistry _entities;
    private IHostAuthorityObjectService _hostObjects;
    private IHostAuthoritySession _hostSession;
    private Func<bool> _isLocalAuthorityHost;

    /// <summary>
    /// 서버가 그림 등록을 받아 줄 상태인지입니다.
    /// </summary>
    /// <remarks>
    /// 서버 <c>Room::AcceptHostObjectSpawn</c>은 그림에 한해 <b>게임 루프가 Running이고
    /// 페이즈가 Night일 때만</b> 받습니다. 여기서 같은 조건을 보지 않으면 낮에 보내고
    /// 거부당합니다 — 그리고 서버는 거부를 <b>무응답</b>으로 처리하므로 보낸 쪽은
    /// 실패한 줄도 모릅니다.
    /// </remarks>
    private Func<bool> _canRegisterPaintings;

    private Func<ushort, Transform> _resolveHolderAnchor;
    private Func<int, House> _resolveHouse;
    private Action<ushort, bool> _applyHolderCarrying;
    private HostAuthorityPaintingObjectController _hostController;

    /// <summary>등록을 다시 시도하기까지 기다리는 시간(초)입니다.</summary>
    /// <remarks>
    /// 거부가 무응답이라 실패를 감지할 방법이 없습니다. 바인딩될 때까지 주기적으로
    /// 다시 보내는 것이 유일한 수단입니다. 너무 짧으면 낮 내내 초당 여러 번 거부당한
    /// 요청을 흘리게 되므로 넉넉히 둡니다.
    /// </remarks>
    private const float SpawnRetrySeconds = 2f;

    private readonly Dictionary<ushort, Painting> _paintingsByEntity = new();
    private readonly Dictionary<ushort, HostObjectSpawnRequest> _spawnsByEntity = new();

    /// <summary>
    /// 그림마다 <b>마지막으로 등록을 시도한 시각</b>입니다.
    /// </summary>
    /// <remarks>
    /// 예전에는 "보냈다"는 <c>HashSet</c>이었습니다. 그래서 <b>한 번 거부당하면 그 판
    /// 내내 다시 보내지 않았고</b>, 그림은 EntityId 없이 남아 아무도 집을 수 없었습니다
    /// (E를 눌러도 반응이 없는 증상의 정체입니다). 목록에서 빼는 곳이 전송 예외
    /// 처리뿐이었는데, 서버 거부는 예외를 내지 않습니다.
    /// </remarks>
    private readonly Dictionary<Painting, float> _spawnAttemptedAt = new();

    /// <summary>
    /// 그림에 처음 할당한 EntityId 입니다. <b>재시도할 때 같은 번호를 다시 씁니다.</b>
    /// </summary>
    /// <remarks>
    /// 매번 새 번호를 뽑으면 두 가지가 깨집니다. 첫째, 거부가 반복되는 동안 동적 구간을
    /// 계속 태웁니다. 둘째, 서버가 실은 받아들였는데 2401만 늦은 경우 <b>같은 그림이 두
    /// 번 등록</b>됩니다. 같은 번호로 다시 보내면 서버가 <c>Duplicate</c>로 처리해
    /// 멱등해집니다.
    /// </remarks>
    private readonly Dictionary<Painting, ushort> _spawnEntityByPainting = new();
    private readonly HashSet<ushort> _networkCarriers = new();
    private readonly HashSet<ushort> _carrierScratch = new();
    private uint _nextPaintingEntityIdentifier;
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

            int pending = 0;
            foreach (KeyValuePair<ushort, HostObjectSpawnRequest> pair in _spawnsByEntity)
                if (!_paintingsByEntity.ContainsKey(pair.Key)) pending++;

            IReadOnlyList<WorldObjectState> objects = _objects.Objects;
            for (int i = 0; i < objects.Count; i++)
                if (objects[i].Kind == WorldObjectKind.Painting &&
                    !_paintingsByEntity.ContainsKey(objects[i].EntityIdentifier)) pending++;

            return pending;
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
        IHostAuthorityObjectService hostObjects,
        IHostAuthoritySession hostSession,
        Func<bool> isLocalAuthorityHost,
        Func<ushort, Transform> resolveHolderAnchor,
        Func<int, House> resolveHouse,
        Action<ushort, bool> applyHolderCarrying,
        Func<bool> canRegisterPaintings = null)
    {
        _objects = objects ?? throw new ArgumentNullException(nameof(objects));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _hostObjects = hostObjects ?? throw new ArgumentNullException(nameof(hostObjects));
        _hostSession = hostSession ?? throw new ArgumentNullException(nameof(hostSession));
        _isLocalAuthorityHost = isLocalAuthorityHost
            ?? throw new ArgumentNullException(nameof(isLocalAuthorityHost));
        _resolveHolderAnchor = resolveHolderAnchor
            ?? throw new ArgumentNullException(nameof(resolveHolderAnchor));
        _resolveHouse = resolveHouse ?? throw new ArgumentNullException(nameof(resolveHouse));
        _applyHolderCarrying = applyHolderCarrying
            ?? throw new ArgumentNullException(nameof(applyHolderCarrying));

        // 없으면 "항상 보낸다"로 둡니다 — 샌드박스·플레이테스트 러너처럼 게임 루프가
        // 없는 경로에서 이 조건 때문에 그림이 영영 등록되지 않으면 더 나쁩니다.
        _canRegisterPaintings = canRegisterPaintings;

        _objects.Changed += OnObjectChanged;
        _objects.Resynchronized += OnResynchronized;
        _hostObjects.ObjectSpawned += OnObjectSpawned;
        _hostController = new HostAuthorityPaintingObjectController(
            _hostObjects, _hostSession);
        _nextPaintingEntityIdentifier = _hostSession.DynamicEntityBase +
            FirstPaintingEntityOffset;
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
        BindPendingSpawns();
        RequestNewPaintingSpawns();
        if (PendingBindings > 0)
        {
            RebindAttempts++;
            ApplyAll();
            return;
        }

        // 캐릭터가 그림 상태보다 늦게 생성될 수 있으므로 현재 운반자를 주기적으로
        // 다시 적용합니다. bool 상태 적용은 멱등이므로 중복 호출해도 안전합니다.
        SyncCarryingPresentation();
    }

    private void OnDestroy()
    {
        if (_objects == null) return;
        _objects.Changed -= OnObjectChanged;
        _objects.Resynchronized -= OnResynchronized;
        if (_hostObjects != null) _hostObjects.ObjectSpawned -= OnObjectSpawned;
        _hostController?.Dispose();
        foreach (ushort carrier in _networkCarriers)
            _applyHolderCarrying?.Invoke(carrier, false);
        _networkCarriers.Clear();
        _spawnsByEntity.Clear();
        _spawnAttemptedAt.Clear();
        _spawnEntityByPainting.Clear();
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

    private void OnObjectSpawned(ObjectSpawnNotification notification)
    {
        HostObjectSpawnRequest spawn = notification?.Spawn;
        if (spawn == null || spawn.PrefabDefinitionIdentifier != PaintingDefinitionIdentifier ||
            spawn.EntityIdentifier > ushort.MaxValue ||
            spawn.OwnerEntityIdentifier > ushort.MaxValue)
        {
            return;
        }

        ushort entityIdentifier = (ushort)spawn.EntityIdentifier;
        if (!EntityIdRange.IsWorldObject(entityIdentifier)) return;

        _spawnsByEntity[entityIdentifier] = spawn;
        TryBindSpawn(entityIdentifier, spawn);
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][그림 2401 수신] entity={entityIdentifier} " +
            $"owner={spawn.OwnerEntityIdentifier} revision={spawn.SpawnRevision}");
    }

    /// <summary>
    /// 호스트에서 아직 등록되지 않은 그림마다 동적 Entity를 발급합니다.
    /// </summary>
    /// <remarks>
    /// <b>바인딩될 때까지 다시 시도합니다.</b> 서버는 그림 등록을 거부할 때 아무것도
    /// 돌려주지 않으므로(2401을 안 보낼 뿐), 보낸 쪽은 실패를 알 수 없습니다. 한 번만
    /// 보내고 마는 구조에서는 거부당한 그림이 그 판 내내 EntityId 없이 남아 아무도
    /// 집을 수 없었습니다.
    ///
    /// 그리고 <b>서버가 받아 줄 때만 보냅니다</b>(<see cref="_canRegisterPaintings"/>).
    /// 재시도만 넣고 조건을 안 보면 낮 내내 거부될 요청을 계속 흘리게 됩니다.
    /// </remarks>
    private void RequestNewPaintingSpawns()
    {
        if (_hostSession == null || !_hostSession.IsSimulating ||
            _isLocalAuthorityHost == null || !_isLocalAuthorityHost())
        {
            return;
        }

        // 서버가 그림을 받지 않는 페이즈입니다. 보내 봐야 조용히 버려집니다.
        if (_canRegisterPaintings != null && !_canRegisterPaintings()) return;

        float now = Time.unscaledTime;
        foreach (Painting painting in
            UnityEngine.Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            if (painting == null || painting.IsArchived || IsBound(painting) ||
                !TryResolveOwnerEntity(painting, out ushort ownerEntityIdentifier))
            {
                continue;
            }

            if (_spawnAttemptedAt.TryGetValue(painting, out float attemptedAt) &&
                now - attemptedAt < SpawnRetrySeconds)
            {
                continue;
            }

            // 재시도면 처음 뽑은 번호를 그대로 씁니다. 새로 뽑으면 중복 등록이 됩니다.
            if (!_spawnEntityByPainting.TryGetValue(painting, out ushort entityIdentifier))
            {
                if (!TryAllocatePaintingEntity(out entityIdentifier)) return;
                _spawnEntityByPainting[painting] = entityIdentifier;
            }

            // 2400의 Owner는 PlayerId가 아니라 서버가 발급한 Room-local EntityId입니다.
            // 이젤 owner label과 같은 참가자 Entity를 찾아 창작자 매핑을 보존합니다.
            _spawnAttemptedAt[painting] = now;
            SendPaintingSpawn(painting, entityIdentifier, ownerEntityIdentifier);
        }
    }

    private async void SendPaintingSpawn(
        Painting painting,
        ushort entityIdentifier,
        ushort ownerEntityIdentifier)
    {
        Transform target = painting.transform;
        try
        {
            await _hostObjects.SendHostSpawnAsync(new HostObjectSpawnRequest(
                _hostSession.World,
                entityIdentifier,
                PaintingDefinitionIdentifier,
                1,
                target.position.x,
                target.position.y,
                target.position.z,
                target.rotation.x,
                target.rotation.y,
                target.rotation.z,
                target.rotation.w,
                ownerEntityIdentifier));
            LogPrinter.Log(LogTag.HostObject, $"[HostObject][그림 2400 전송] entity={entityIdentifier} " +
                $"owner={ownerEntityIdentifier}");
        }
        catch (Exception exception)
        {
            // 전송 자체가 터졌습니다. 다음 프레임에 바로 다시 시도하도록 대기 시간을
            // 지웁니다(할당한 번호는 남겨 같은 번호로 재시도합니다).
            _spawnAttemptedAt.Remove(painting);
            LogPrinter.LogException(exception);
        }
    }

    private bool TryAllocatePaintingEntity(out ushort entityIdentifier)
    {
        while (_nextPaintingEntityIdentifier <= EntityIdRange.WorldObjectEnd)
        {
            uint candidate = _nextPaintingEntityIdentifier++;
            if (NightItemEntityIds.IsReserved(_hostSession.DynamicEntityBase, candidate)) continue;
            if (_spawnsByEntity.ContainsKey((ushort)candidate)) continue;
            entityIdentifier = (ushort)candidate;
            return true;
        }

        entityIdentifier = 0;
        LogPrinter.LogError("[HostObject][그림 등록 실패] 동적 Entity 구간을 모두 사용했습니다.");
        return false;
    }

    private void BindPendingSpawns()
    {
        foreach (KeyValuePair<ushort, HostObjectSpawnRequest> pair in _spawnsByEntity)
        {
            if (!_paintingsByEntity.ContainsKey(pair.Key))
                TryBindSpawn(pair.Key, pair.Value);
        }
    }

    private void TryBindSpawn(ushort entityIdentifier, HostObjectSpawnRequest spawn)
    {
        if (_paintingsByEntity.TryGetValue(entityIdentifier, out Painting existing) &&
            existing != null)
        {
            return;
        }

        string ownerLabel = MatchIdentity.LabelFor((ushort)spawn.OwnerEntityIdentifier);
        Vector3 spawnPosition = new Vector3(spawn.PositionX, spawn.PositionY, spawn.PositionZ);
        Painting closest = FindClosestUnboundPainting(spawnPosition, ownerLabel);

        // 무작위 소유자는 호스트만 정합니다. 다른 클라이언트의 씬 오브젝트는 2401을
        // 받기 전까지 원래 라벨을 가지고 있으므로, 라벨로 못 찾으면 spawn 위치로 묶습니다.
        if (closest == null)
            closest = FindClosestUnboundPainting(spawnPosition, null);

        if (closest == null) return;

        closest.SetOwnerLabel(ownerLabel);
        closest.EnsureRegistered();
        _paintingsByEntity[entityIdentifier] = closest;
        _hostController.Register(
            entityIdentifier,
            closest,
            (ushort)spawn.OwnerEntityIdentifier,
            spawn.SpawnRevision,
            spawn.PrefabDefinitionIdentifier);
    }

    private bool IsBound(Painting painting)
    {
        foreach (Painting bound in _paintingsByEntity.Values)
            if (bound == painting) return true;
        return false;
    }

    private Painting FindClosestUnboundPainting(Vector3 spawnPosition, string ownerLabel)
    {
        Painting closest = null;
        float closestDistance = float.PositiveInfinity;

        foreach (Painting painting in
            UnityEngine.Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            if (painting == null || painting.IsArchived || IsBound(painting) ||
                (ownerLabel != null && painting.OwnerLabel != ownerLabel))
            {
                continue;
            }

            float distance = (painting.transform.position - spawnPosition).sqrMagnitude;
            if (distance >= closestDistance) continue;
            closest = painting;
            closestDistance = distance;
        }

        return closest;
    }

    private bool TryResolveOwnerEntity(Painting painting, out ushort entityIdentifier)
    {
        IReadOnlyList<ushort> candidates = _entities.EntityIdentifiers;
        if (painting == null || candidates == null || candidates.Count == 0)
        {
            entityIdentifier = 0;
            return false;
        }

        for (int i = 0; i < candidates.Count; i++)
        {
            ushort candidate = candidates[i];
            if (!EntityIdRange.IsCharacter(candidate) ||
                !_entities.TryGetPlayerIdentifier(candidate, out _) ||
                MatchIdentity.LabelFor(candidate) != painting.OwnerLabel)
            {
                continue;
            }

            entityIdentifier = candidate;
            return true;
        }

        entityIdentifier = 0;
        return false;
    }

    private void OnResynchronized() => ApplyAll();

    private void OnObjectChanged(WorldObjectChange change)
    {
        Apply(change.Current);
        SyncCarryingPresentation();
    }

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

        BindPendingSpawns();
        IReadOnlyList<WorldObjectState> objects = _objects.Objects;

        for (int i = 0; i < objects.Count; i++) Apply(objects[i]);
        SyncCarryingPresentation();
    }

    /// <summary>
    /// 서버가 확정한 그림 Holder를 원격 캐릭터의 운반 애니메이션 상태로 반영합니다.
    /// 로컬 캐릭터의 자세는 PlayerInteractor가 직접 관리합니다.
    /// </summary>
    private void SyncCarryingPresentation()
    {
        if (!_configured) return;

        // 아침에는 같은 Painting 인스턴스를 평가 기둥이 표시합니다. 서버의 마지막 밤
        // Holder 상태가 남아 있어도 캐릭터가 계속 운반 자세를 취하지 않게 합니다.
        if (PhaseController.Current != null &&
            PhaseController.Current.CurrentPhase == GamePhase.Morning)
        {
            foreach (ushort previousCarrier in _networkCarriers)
                _applyHolderCarrying(previousCarrier, false);
            _networkCarriers.Clear();
            return;
        }

        _carrierScratch.Clear();
        IReadOnlyList<WorldObjectState> objects = _objects.Objects;
        ushort localEntityIdentifier = _objects.LocalEntityIdentifier;

        for (int i = 0; i < objects.Count; i++)
        {
            WorldObjectState state = objects[i];
            if (state.Kind != WorldObjectKind.Painting || !state.IsHeld ||
                state.HolderEntityIdentifier == localEntityIdentifier)
            {
                continue;
            }

            _carrierScratch.Add(state.HolderEntityIdentifier);
        }

        foreach (ushort previousCarrier in _networkCarriers)
        {
            if (!_carrierScratch.Contains(previousCarrier))
                _applyHolderCarrying(previousCarrier, false);
        }

        foreach (ushort currentCarrier in _carrierScratch)
            _applyHolderCarrying(currentCarrier, true);

        _networkCarriers.Clear();
        foreach (ushort currentCarrier in _carrierScratch)
            _networkCarriers.Add(currentCarrier);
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

        ushort creatorEntityIdentifier = ResolveCreatorEntityIdentifier(state);
        if (creatorEntityIdentifier == 0) return null;

        string ownerLabel = MatchIdentity.LabelFor(creatorEntityIdentifier);
        foreach (Painting painting in
            UnityEngine.Object.FindObjectsByType<Painting>(FindObjectsSortMode.None))
        {
            if (painting != null && !painting.IsArchived && painting.OwnerLabel == ownerLabel)
                return painting;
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
        ushort creatorEntityIdentifier = ResolveCreatorEntityIdentifier(state);
        if (creatorEntityIdentifier != 0)
            painting.SetOwnerLabel(MatchIdentity.LabelFor(creatorEntityIdentifier));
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

            if (painting.HasPresentationOverride) return;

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

            if (painting.HasPresentationOverride) return;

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
        if (painting.HasPresentationOverride) return;
        Detach(painting);
    }

    /// <summary>
    /// 그림을 만든 사람은 2401 spawn 값으로 고정합니다. 훔쳐서 다른 집에 배치되더라도
    /// 창작자는 바뀌지 않고, 현재 점수 귀속 소유자는 LastSecuredHouseId로 따로 관리됩니다.
    /// </summary>
    private ushort ResolveCreatorEntityIdentifier(WorldObjectState state)
    {
        if (_spawnsByEntity.TryGetValue(state.EntityIdentifier, out HostObjectSpawnRequest spawn) &&
            spawn.OwnerEntityIdentifier <= ushort.MaxValue
            && spawn.OwnerEntityIdentifier != 0)
        {
            return (ushort)spawn.OwnerEntityIdentifier;
        }

        // 2401을 받기 전에 legacy 전체 상태가 먼저 들어온 경우에만 쓰는 복구 경로입니다.
        return state.OwnerEntityIdentifier;
    }

    private static void AttachTo(Painting painting, Transform anchor)
    {
        Transform target = painting.transform;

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

        if (target.parent != anchor) target.SetParent(anchor, false);
        // 같은 부모여도 물리나 다른 표현 코드가 로컬 포즈를 건드릴 수 있습니다.
        // 확정 상태를 적용할 때마다 소켓 정면으로 되돌립니다.
        target.localPosition = Vector3.zero;
        target.localRotation = Quaternion.identity;
    }

    private static void Detach(Painting painting)
    {
        Transform target = painting.transform;
        if (target.parent != null) target.SetParent(null, true);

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

/// <summary>
/// 그림 Entity들을 한 번에 관리하며 호스트에게 전달된 2405를 2408/2406으로 확정합니다.
/// 개별 그림마다 네트워크 서비스를 만들지 않고 방의 다리가 이 컨트롤러 하나를 소유합니다.
/// </summary>
internal sealed class HostAuthorityPaintingObjectController : IDisposable
{
    private sealed class PaintingObject
    {
        public Painting Painting;
        public uint CreatorEntityIdentifier;
        public uint DefinitionIdentifier;
        public uint Revision;
        public uint HolderEntityIdentifier;
    }

    private const ushort CarryAttachmentIdentifier = 3;

    private readonly IHostAuthorityObjectService _objects;
    private readonly IHostAuthoritySession _session;
    private readonly Dictionary<uint, PaintingObject> _paintings = new();
    private readonly HashSet<uint> _processingObjectEntities = new();
    private uint _commitSequence;
    private bool _disposed;

    public HostAuthorityPaintingObjectController(
        IHostAuthorityObjectService objects,
        IHostAuthoritySession session)
    {
        _objects = objects ?? throw new ArgumentNullException(nameof(objects));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _objects.HostInteractionReceived += OnInteraction;
        _objects.StateCommitted += OnStateCommitted;
    }

    public void Register(
        uint entityIdentifier,
        Painting painting,
        uint creatorEntityIdentifier,
        uint revision,
        uint definitionIdentifier)
    {
        if (_disposed || painting == null || entityIdentifier == 0 ||
            creatorEntityIdentifier == 0 || revision == 0 || definitionIdentifier == 0)
        {
            return;
        }

        _paintings[entityIdentifier] = new PaintingObject
        {
            Painting = painting,
            CreatorEntityIdentifier = creatorEntityIdentifier,
            DefinitionIdentifier = definitionIdentifier,
            Revision = revision,
            HolderEntityIdentifier = 0
        };
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][그림 등록] entity={entityIdentifier} " +
            $"creator={creatorEntityIdentifier} revision={revision}");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _objects.HostInteractionReceived -= OnInteraction;
        _objects.StateCommitted -= OnStateCommitted;
        _paintings.Clear();
        _processingObjectEntities.Clear();
    }

    private void OnStateCommitted(ObjectStateCommitNotification notification)
    {
        if (_disposed || notification == null ||
            !_session.Accepts(notification.Commit.World))
        {
            return;
        }

        for (int i = 0; i < notification.Commit.Changes.Count; i++)
        {
            HostObjectChangeRecord change = notification.Commit.Changes[i];
            if (change.Kind != HostObjectChangeKind.ObjectState) continue;

            HostObjectStateRecord state = HostAuthorityObjectCodec.ReadObjectState(change);
            if (!_paintings.TryGetValue(state.ObjectEntityIdentifier, out PaintingObject painting))
                continue;

            painting.Revision = state.ObjectRevision;
            painting.HolderEntityIdentifier = state.Mode == HostObjectMode.Carried
                ? state.HolderEntityIdentifier
                : 0;
        }
    }

    private async void OnInteraction(HostObjectInteractionNotification notification)
    {
        if (_disposed || notification == null ||
            !_session.Accepts(notification.Request.World))
        {
            return;
        }

        ObjectInteractionRequest request = notification.Request;
        if (!_paintings.TryGetValue(request.ObjectEntityIdentifier, out PaintingObject painting))
        {
            // 무기 등 다른 Object 컨트롤러가 담당합니다.
            return;
        }

        if (!_processingObjectEntities.Add(request.ObjectEntityIdentifier))
        {
            await SendResult(notification, HostObjectResultCode.Rejected, 0);
            return;
        }

        try
        {
            if (painting.Painting == null)
            {
                await SendResult(notification, HostObjectResultCode.InvalidState, 0);
                return;
            }

            if (request.ExpectedObjectRevision != 0 &&
                request.ExpectedObjectRevision != painting.Revision)
            {
                await SendResult(notification, HostObjectResultCode.RevisionMismatch, 0);
                return;
            }

            bool pickup = request.Action == HostObjectAction.BeginCarryPainting ||
                request.Action == HostObjectAction.PickupDroppedPainting;
            bool drop = request.Action == HostObjectAction.DropPainting;
            uint actorEntityIdentifier = notification.ActorEntityIdentifier;

            if ((!pickup && !drop) ||
                (pickup && painting.HolderEntityIdentifier != 0) ||
                (drop && painting.HolderEntityIdentifier != actorEntityIdentifier))
            {
                await SendResult(notification, HostObjectResultCode.InvalidState, 0);
                return;
            }

            uint sequence = NextSequence();
            uint revision = painting.Revision + 1;
            if (revision == 0) revision = 1;

            Transform transform = painting.Painting.transform;
            HostObjectStateRecord objectState = new HostObjectStateRecord(
                request.ObjectEntityIdentifier,
                revision,
                painting.DefinitionIdentifier,
                (byte)WorldObjectKind.Painting,
                pickup ? HostObjectMode.Carried : HostObjectMode.WorldDynamic,
                pickup ? actorEntityIdentifier : 0,
                pickup ? CarryAttachmentIdentifier : (ushort)0,
                0,
                request.ObjectEntityIdentifier,
                0,
                0,
                transform.position.x,
                transform.position.y,
                transform.position.z,
                transform.rotation.x,
                transform.rotation.y,
                transform.rotation.z,
                transform.rotation.w,
                0, 0, 0, 0, 0, 0);
            HostEquipmentStateRecord equipment = new HostEquipmentStateRecord(
                actorEntityIdentifier,
                revision,
                0,
                pickup ? request.ObjectEntityIdentifier : 0);
            HostInventoryStateRecord inventory = new HostInventoryStateRecord(
                actorEntityIdentifier,
                revision,
                0,
                0);

            await _objects.SendHostCommitAsync(new HostObjectStateCommitRequest(
                request.World,
                sequence,
                _session.EstimatedHostTick,
                actorEntityIdentifier,
                request.RequestIdentifier,
                new[]
                {
                    HostAuthorityObjectCodec.CreateObjectState(objectState),
                    HostAuthorityObjectCodec.CreateEquipmentState(equipment),
                    HostAuthorityObjectCodec.CreateInventoryState(inventory)
                }));
            LogPrinter.Log(LogTag.HostObject, $"[HostObject][그림 2408 전송] request={request.RequestIdentifier} " +
                $"object={request.ObjectEntityIdentifier} revision={revision} mode={objectState.Mode}");
            await SendResult(notification, HostObjectResultCode.Success, sequence);
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
            await SendResult(notification, HostObjectResultCode.Rejected, 0);
        }
        finally
        {
            _processingObjectEntities.Remove(request.ObjectEntityIdentifier);
        }
    }

    private async System.Threading.Tasks.Task SendResult(
        HostObjectInteractionNotification notification,
        HostObjectResultCode result,
        uint committedSequence)
    {
        try
        {
            await _objects.SendHostResultAsync(new HostObjectInteractionResultRequest(
                notification.Request.World,
                notification.Request.RequestIdentifier,
                notification.ActorEntityIdentifier,
                result,
                committedSequence,
                notification.Request.AttemptIdentifier,
                _session.EstimatedHostTick));
            LogPrinter.Log(LogTag.HostObject, $"[HostObject][그림 2406 전송] request=" +
                $"{notification.Request.RequestIdentifier} result={result} " +
                $"commit={committedSequence}");
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
        }
    }

    private uint NextSequence() =>
        ++_commitSequence == 0 ? ++_commitSequence : _commitSequence;
}
