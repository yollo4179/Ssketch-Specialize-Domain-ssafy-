using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 방에 들어온 다른 유저의 캐릭터를 소환하고, 나가면 되돌립니다
/// (명세 §8의 NetworkCharacterManager).
/// </summary>
/// <remarks>
/// <b>존재의 근거는 TCP입니다.</b> 소환과 제거는 방 명단(<see cref="IEntityIdRegistry"/>)이
/// 바뀔 때만 일어나고, UDP snapshot은 이미 소환된 Entity의 상태만 갱신합니다.
/// UDP에서 처음 보는 EntityId로는 아무것도 만들지 않습니다.
///
/// <b>캐릭터에만 묶여 있지 않습니다.</b> 서버 <c>EntityId</c>가 번호를 종류별 구간으로
/// 나눠 두었으므로(<see cref="EntityIdRange"/>), 이 스포너는 EntityId에서 종류를 뽑아
/// <see cref="INetworkEntityPrefabCatalog"/>에 프리팹을 물어봅니다. NPC나 월드
/// 오브젝트가 생기면 표에 한 줄 추가하면 되고 여기는 그대로입니다.
///
/// 씬 수명입니다. 대기실이든 인게임이든 이 컴포넌트를 붙인 쪽에서 살고 죽습니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class NetworkCharacterSpawner : MonoBehaviour
{
    private readonly Dictionary<ushort, OnlineCharacter> _spawnedByEntity = new();
    private readonly List<ushort> _scratch = new();

    private IPlayerMovementService _movement;
    private IEntityIdRegistry _entities;
    private PrefabFactory _prefabs;
    private INetworkEntityPrefabCatalog _catalog;
    private PlayerNetworkConfig _config;
    private PlayerAnimationConfig _animationConfig;
    private Func<int, Vector3> _spawnPoint;
    private bool _configured;

    /// <summary>지금 소환되어 있는 원격 캐릭터입니다.</summary>
    public IReadOnlyCollection<OnlineCharacter> Spawned => _spawnedByEntity.Values;

    /// <summary>모르는 종류라 소환하지 않고 넘긴 Entity 수입니다. 진단용입니다.</summary>
    public int SkippedUnknownKinds { get; private set; }

    /// <param name="catalog">
    /// Entity 종류별 프리팹 표입니다. 캐릭터만 쓸 것이라면
    /// <see cref="NetworkEntityPrefabCatalog.ForCharacters"/>로 만들면 됩니다.
    /// </param>
    /// <param name="spawnPoint">
    /// 첫 snapshot이 오기 전에 세워 둘 자리입니다. 위치는 33ms 안에 서버 값으로
    /// 덮이므로 씨앗일 뿐입니다.
    /// </param>
    public void Configure(
        IPlayerMovementService movement,
        IEntityIdRegistry entities,
        PrefabFactory prefabs,
        INetworkEntityPrefabCatalog catalog,
        PlayerNetworkConfig config,
        PlayerAnimationConfig animationConfig,
        Func<int, Vector3> spawnPoint = null)
    {
        _movement = movement ?? throw new ArgumentNullException(nameof(movement));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _prefabs = prefabs ?? throw new ArgumentNullException(nameof(prefabs));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _config = config ? config : throw new ArgumentNullException(nameof(config));
        _animationConfig = animationConfig
            ? animationConfig
            : throw new ArgumentNullException(nameof(animationConfig));
        _spawnPoint = spawnPoint ?? DefaultSpawnPoint;

        _entities.Changed += OnEntitiesChanged;
        _configured = true;
        Synchronize();
    }

    public bool TryGet(ushort entityIdentifier, out OnlineCharacter character) =>
        _spawnedByEntity.TryGetValue(entityIdentifier, out character);

    private void OnDestroy()
    {
        if (_entities != null) _entities.Changed -= OnEntitiesChanged;
        DespawnAll();
    }

    private void OnEntitiesChanged() => Synchronize();

    /// <summary>
    /// 방 명단과 화면을 맞춥니다. "있어야 하는데 없으면 소환하고, 없어야 하는데 있으면
    /// 되돌린다"로만 씁니다 — 중복 알림이 와도 결과가 같습니다.
    /// </summary>
    private void Synchronize()
    {
        if (!_configured) return;

        _scratch.Clear();
        foreach (KeyValuePair<ushort, OnlineCharacter> pair in _spawnedByEntity)
        {
            if (_movement.TryGetRemote(pair.Key, out _)) continue;
            _scratch.Add(pair.Key);
        }

        for (int i = 0; i < _scratch.Count; i++) Despawn(_scratch[i]);

        IReadOnlyList<CharacterSnapshotBuffer> remotes = _movement.Remotes;
        for (int i = 0; i < remotes.Count; i++)
        {
            CharacterSnapshotBuffer buffer = remotes[i];
            if (_spawnedByEntity.ContainsKey(buffer.EntityIdentifier)) continue;
            Spawn(buffer, i);
        }
    }

    private void Spawn(CharacterSnapshotBuffer buffer, int slotIndex)
    {
        EntityKind kind = EntityIdRange.Classify(buffer.EntityIdentifier);
        if (!_catalog.TryResolve(kind, out ePrefabId prefabId))
        {
            // 서버가 새 종류를 먼저 추가한 경우입니다. 세션을 끊지 않고 넘어갑니다.
            SkippedUnknownKinds++;
            LogPrinter.LogWarning(
                $"[NetworkSpawner] EntityId {buffer.EntityIdentifier}({kind})에 쓸 프리팹이 " +
                "표에 없어 소환하지 않았습니다.");
            return;
        }

        GameObject instance;
        try
        {
            instance = _prefabs.Create(prefabId);
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
            return;
        }

        instance.name = $"OnlineCharacter_{buffer.EntityIdentifier}";
        instance.transform.SetPositionAndRotation(_spawnPoint(slotIndex), Quaternion.identity);

        StripLocalOnlyComponents(instance);

        CharacterRig rig = instance.GetComponent<CharacterRig>();
        if (rig == null)
        {
            LogPrinter.LogError($"{prefabId} 프리팹에 CharacterRig가 없어 원격 캐릭터를 만들 수 없습니다.");
            Destroy(instance);
            return;
        }

        rig.ValidateConfiguration();
        Animator animator = rig.Animator;
        animator.applyRootMotion = false;

        PlayerAnimatorDriver animatorDriver = instance.GetComponent<PlayerAnimatorDriver>();
        if (animatorDriver == null) animatorDriver = instance.AddComponent<PlayerAnimatorDriver>();
        animatorDriver.Configure(animator, _animationConfig);

        OnlineCharacter character = instance.AddComponent<OnlineCharacter>();
        character.Configure(buffer, _config, animatorDriver, rig.VisualRoot);

        _spawnedByEntity.Add(buffer.EntityIdentifier, character);
    }

    private void Despawn(ushort entityIdentifier)
    {
        if (!_spawnedByEntity.TryGetValue(entityIdentifier, out OnlineCharacter character)) return;
        _spawnedByEntity.Remove(entityIdentifier);
        if (character != null) Destroy(character.gameObject);
    }

    private void DespawnAll()
    {
        foreach (OnlineCharacter character in _spawnedByEntity.Values)
            if (character != null) Destroy(character.gameObject);
        _spawnedByEntity.Clear();
    }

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
        DestroyIfPresent<CharacterMotor>(instance);

        CharacterController controller = instance.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
    }

    private static void DestroyIfPresent<TComponent>(GameObject instance)
        where TComponent : Component
    {
        TComponent component = instance.GetComponent<TComponent>();
        if (component != null) Destroy(component);
    }

    /// <summary>
    /// 참가 순번대로 원형으로 세웁니다. 결정론적이라 모든 클라이언트가 새 참가자를
    /// 같은 자리에 그립니다 — 첫 snapshot이 오기 전 한 프레임이 튀지 않습니다.
    /// </summary>
    public static Vector3 DefaultSpawnPoint(int slotIndex)
    {
        const float radius = 3f;
        const int slots = 4;
        float angle = Mathf.PI * 2f * (slotIndex % slots) / slots;
        return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
    }
}
