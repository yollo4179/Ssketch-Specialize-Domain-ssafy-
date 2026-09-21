using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 호스트가 확정한 원격 캐릭터를 소환하고 제거합니다.
/// </summary>
/// <remarks>
/// <b>존재의 근거는 TCP입니다.</b> 캐릭터는 Room 명단, 동적 Entity는 2710의
/// <c>Spawn</c>/<c>Despawn</c>이 <see cref="IWorldSnapshotService"/>에 등록·해제합니다.
/// 2003 UDP는 이미 알려진 Entity의 상태만 갱신합니다. 표준안: "unknown UDP가 Spawn을
/// 만들지 않는다."
///
/// 기존 <see cref="NetworkCharacterSpawner"/>와 나눠 둔 이유는 명단의 출처가 다르기
/// 때문입니다. 저쪽은 TCP 방 명단(<see cref="IEntityIdRegistry"/>)을 보고, 이쪽은 호스트의
/// 확정 트랜잭션을 봅니다. 3003/3004 경로가 걷히면 저쪽이 사라집니다.
///
/// 씬 수명입니다. 대기실이든 인게임이든 이 컴포넌트를 붙인 쪽에서 살고 죽습니다.
/// </remarks>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-200)]
public sealed class HostAuthorityCharacterSpawner : MonoBehaviour
{
    private readonly Dictionary<uint, HostAuthorityRemoteCharacter> _spawnedByEntity = new();
    // 어떤 캐릭터로 세웠는지 기억해야 스킨이 바뀜을 때 갈아끼울 수 있습니다.
    private readonly Dictionary<uint, ePrefabId> _prefabByEntity = new();
    private readonly List<uint> _scratch = new();

    private IWorldSnapshotService _snapshots;
    private IHostAuthoritySession _session;
    private PrefabFactory _prefabs;
    private ePrefabId _characterPrefab;
    private PlayerNetworkConfig _config;
    private PlayerAnimationConfig _animationConfig;
    private Func<int, Vector3> _spawnPoint;
    private RoomCharacterResolver _characters;
    private bool _configured;

    /// <summary>지금 소환되어 있는 원격 캐릭터입니다.</summary>
    public IReadOnlyCollection<HostAuthorityRemoteCharacter> Spawned => _spawnedByEntity.Values;

    /// <param name="spawnPoint">
    /// 첫 확정 상태가 오기 전에 세워 둘 자리입니다. 위치는 33ms 안에 호스트 값으로
    /// 덮이므로 씨앗일 뿐입니다.
    /// </param>
    public void Configure(
        IWorldSnapshotService snapshots,
        IHostAuthoritySession session,
        PrefabFactory prefabs,
        ePrefabId characterPrefab,
        PlayerNetworkConfig config,
        PlayerAnimationConfig animationConfig,
        Func<int, Vector3> spawnPoint = null,
        RoomCharacterResolver characters = null)
    {
        _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _prefabs = prefabs ?? throw new ArgumentNullException(nameof(prefabs));
        _characterPrefab = characterPrefab;
        _config = config ? config : throw new ArgumentNullException(nameof(config));
        _animationConfig = animationConfig
            ? animationConfig
            : throw new ArgumentNullException(nameof(animationConfig));
        _spawnPoint = spawnPoint ?? NetworkCharacterSpawner.DefaultSpawnPoint;
        _characters = characters;

        _session.WorldChanged += OnWorldChanged;
        _configured = true;
    }

    public bool TryGet(uint entityIdentifier, out HostAuthorityRemoteCharacter character) =>
        _spawnedByEntity.TryGetValue(entityIdentifier, out character);

    private void OnDestroy()
    {
        if (_session != null) _session.WorldChanged -= OnWorldChanged;
        DespawnAll();
    }

    private void OnDisable()
    {
        // 물리 호스트로 전환되면 권위 actor가 별도로 생성됩니다. 전환 전에 만들어 둔
        // 보간 캐릭터와 캡슐을 남기면 같은 Entity가 이중 충돌하므로 함께 제거합니다.
        if (_configured) DespawnAll();
    }

    /// <summary>
    /// 명단과 화면을 맞춥니다.
    /// </summary>
    /// <remarks>
    /// 매 프레임 확인합니다. 이벤트로 받지 않는 이유는 소환의 근거가 여러 갈래이기
    /// 때문입니다 — Spawn 트랜잭션, Despawn 트랜잭션, 세대 교체가 모두
    /// <see cref="IWorldSnapshotService.Remotes"/>를 바꿉니다. "있어야 하는데 없으면
    /// 만들고, 없어야 하는데 있으면 지운다"는 한 규칙으로 셋을 모두 처리합니다.
    /// 4인 기준으로 매 프레임 비교하는 비용은 무시할 수 있습니다.
    /// </remarks>
    private void Update()
    {
        if (!_configured) return;

        _scratch.Clear();
        foreach (KeyValuePair<uint, HostAuthorityRemoteCharacter> pair in _spawnedByEntity)
        {
            if (_snapshots.TryGetRemote(pair.Key, out _)) continue;
            _scratch.Add(pair.Key);
        }

        for (int i = 0; i < _scratch.Count; i++) Despawn(_scratch[i]);

        // 스킨을 바꾸면 서 있던 캐릭터를 갈아끼워야 합니다. 지우기만 하면 바로 아래
        // "있어야 하는데 없으면 만든다" 규칙이 새 프리팩으로 다시 세웁니다.
        if (_characters != null)
        {
            _scratch.Clear();
            foreach (KeyValuePair<uint, ePrefabId> pair in _prefabByEntity)
                if (_characters.ShouldReplace(pair.Key, pair.Value)) _scratch.Add(pair.Key);

            for (int i = 0; i < _scratch.Count; i++) Despawn(_scratch[i]);
        }

        IReadOnlyList<HostSnapshotBuffer> remotes = _snapshots.Remotes;
        for (int i = 0; i < remotes.Count; i++)
        {
            HostSnapshotBuffer buffer = remotes[i];
            if (_spawnedByEntity.ContainsKey(buffer.EntityIdentifier)) continue;
            Spawn(buffer, i);
        }

        // 로컬 예측이 움직이기 전에 모든 원격 충돌체를 최신 확정 위치로 옮깁니다.
        // Transform 변경을 한 번에 동기화해야 CharacterController.Move가 이번 프레임의
        // 위치를 보고 막히며, 원격 캐릭터마다 SyncTransforms를 호출하는 비용도 피합니다.
        bool collisionProxyChanged = false;
        foreach (HostAuthorityRemoteCharacter character in _spawnedByEntity.Values)
        {
            if (character != null && character.SyncCollisionProxy())
                collisionProxyChanged = true;
        }

        if (collisionProxyChanged) Physics.SyncTransforms();
    }

    private void Spawn(HostSnapshotBuffer buffer, int slotIndex)
    {
        ePrefabId characterPrefab = ResolveCharacter(buffer.EntityIdentifier);
        GameObject instance;
        try
        {
            instance = _prefabs.Create(characterPrefab);
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
            return;
        }

        instance.name = $"HostRemoteCharacter_{buffer.EntityIdentifier}";
        instance.transform.SetPositionAndRotation(_spawnPoint(slotIndex), Quaternion.identity);

        CharacterController sourceController = instance.GetComponent<CharacterController>();
        CapsuleCollider predictionCollider = CreatePredictionCollider(instance, sourceController);
        StripLocalOnlyComponents(instance);

        CharacterRig rig = instance.GetComponent<CharacterRig>();
        if (rig == null)
        {
            LogPrinter.LogError(
                $"{characterPrefab} 프리팹에 CharacterRig가 없어 원격 캐릭터를 만들 수 없습니다.");
            Destroy(instance);
            return;
        }

        rig.ValidateConfiguration();
        Animator animator = rig.Animator;
        animator.applyRootMotion = false;

        PlayerAnimatorDriver animatorDriver = instance.GetComponent<PlayerAnimatorDriver>();
        if (animatorDriver == null) animatorDriver = instance.AddComponent<PlayerAnimatorDriver>();
        animatorDriver.Configure(animator, _animationConfig);

        PlayerUpperBodyAnimator upperBody = instance.GetComponent<PlayerUpperBodyAnimator>();
        if (upperBody == null) upperBody = instance.AddComponent<PlayerUpperBodyAnimator>();
        upperBody.Configure(
            animator,
            observeLocalEquipment: false,
            observeLocalCarrying: false);

        // 원격 캐릭터는 로컬 HeldItem 정적 이벤트를 구독하지 않습니다. 2708에 실린 무기
        // ID를 IAttackable이 받을 때만 해당 모드로 전환하고 공격 상태를 재생합니다.
        CharacterModeSelector attackable = instance.GetComponent<CharacterModeSelector>();
        if (attackable == null) attackable = instance.AddComponent<CharacterModeSelector>();
        attackable.Configure(rig, animatorDriver, upperBody,
            _animationConfig.CharacterModeCatalog, observeLocalEquipment: false);

        if (_characters != null &&
            _characters.TryGetPlayer(buffer.EntityIdentifier, out RoomPlayer player))
        {
            PlayerNameplate.Attach(instance, rig, player);
        }

        HostAuthorityRemoteCharacter character =
            instance.AddComponent<HostAuthorityRemoteCharacter>();
        character.Configure(
            buffer,
            _config,
            animatorDriver,
            rig.VisualRoot,
            estimatedHostTick: () => _session.EstimatedHostTick,
            simulationHz: _session.SimulationHz,
            predictionCollider: predictionCollider);

        _spawnedByEntity.Add(buffer.EntityIdentifier, character);
        _prefabByEntity[buffer.EntityIdentifier] = characterPrefab;
    }

    private ePrefabId ResolveCharacter(uint entityIdentifier) =>
        _characters != null ? _characters.ForEntity(entityIdentifier) : _characterPrefab;

    private void Despawn(uint entityIdentifier)
    {
        if (!_spawnedByEntity.TryGetValue(entityIdentifier, out HostAuthorityRemoteCharacter character))
            return;

        _spawnedByEntity.Remove(entityIdentifier);
        _prefabByEntity.Remove(entityIdentifier);
        if (character != null) Destroy(character.gameObject);
    }

    private void DespawnAll()
    {
        foreach (HostAuthorityRemoteCharacter character in _spawnedByEntity.Values)
            if (character != null) Destroy(character.gameObject);
        _spawnedByEntity.Clear();
        _prefabByEntity.Clear();
    }

    private void OnWorldChanged(HostWorldContext world) => DespawnAll();

    /// <summary>
    /// 로컬 전용 부품을 떼어냅니다.
    /// </summary>
    /// <remarks>
    /// 전용 원격 프리팹이 생기면 이 메서드는 사라집니다. 그때까지 로컬 프리팹을 빌려
    /// 쓰는데, 그대로 두면 원격 캐릭터가 <b>내 키보드로 같이 움직이고</b> 내가 누른 E에
    /// 반응합니다. <c>CharacterController</c>도 꺼야 합니다 — 켜 두면 로컬 플레이어와
    /// 서로 밀어내 둘 다 떨립니다.
    /// </remarks>
    private static void StripLocalOnlyComponents(GameObject instance)
    {
        DestroyIfPresent<OfflinePlayerController>(instance);
        DestroyIfPresent<PlayerInputReader>(instance);
        DestroyIfPresent<PlayerInteractor>(instance);
        DestroyIfPresent<LocalFirstPersonVisibility>(instance);
        DestroyIfPresent<LocalCharacterStateReporter>(instance);
        DestroyIfPresent<HostAuthorityLocalCharacter>(instance);
        DestroyIfPresent<CharacterMotor>(instance);

        CharacterController controller = instance.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
    }

    /// <summary>
    /// 원격 표시 캐릭터의 CharacterController 형상을 복제해 로컬 예측 전용 충돌체를
    /// 만듭니다. 원본 컨트롤러는 Transform 보간과 싸우지 않도록 계속 비활성화합니다.
    /// </summary>
    private static CapsuleCollider CreatePredictionCollider(
        GameObject instance,
        CharacterController source)
    {
        if (source == null)
        {
            LogPrinter.LogWarning(
                $"{instance.name}에 CharacterController가 없어 플레이어 예측 충돌을 만들 수 없습니다.");
            return null;
        }

        CapsuleCollider collider = instance.AddComponent<CapsuleCollider>();
        collider.center = source.center;
        collider.radius = source.radius;
        collider.height = source.height;
        collider.direction = 1;
        collider.contactOffset = Mathf.Max(0.001f, source.skinWidth);
        collider.isTrigger = false;

        // 첫 snapshot 전 임시 spawn 지점이 실제 플레이어를 막으면 안 됩니다.
        collider.enabled = false;
        return collider;
    }

    private static void DestroyIfPresent<TComponent>(GameObject instance)
        where TComponent : Component
    {
        TComponent component = instance.GetComponent<TComponent>();
        if (component != null) Destroy(component);
    }
}
