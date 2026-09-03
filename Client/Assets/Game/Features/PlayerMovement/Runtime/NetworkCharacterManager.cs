using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 원격 캐릭터를 만들고 없앱니다 (명세 §8의 NetworkCharacterManager).
/// </summary>
/// <remarks>
/// <b>존재의 근거는 TCP입니다.</b> 생성/제거는 방 명단(<see cref="IEntityIdRegistry"/>)이
/// 바뀔 때만 일어나고, UDP snapshot은 이미 만들어진 캐릭터의 상태만 갱신합니다.
/// UDP에서 처음 보는 EntityId로 캐릭터를 만들지 않습니다.
///
/// 씬 수명입니다. 대기실이든 인게임이든 이 컴포넌트를 붙인 쪽에서 살고 죽습니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class NetworkCharacterManager : MonoBehaviour
{
    private readonly Dictionary<ushort, OnlineCharacter> _charactersByEntity = new();
    private readonly List<ushort> _scratch = new();

    private IPlayerMovementService _movement;
    private IEntityIdRegistry _entities;
    private IRoomService _room;
    private PlayerNetworkConfig _config;
    private PlayerAnimationConfig _animationConfig;
    private PrefabFactory _prefabs;
    private ePrefabId _prefabId;
    private Func<int, Vector3> _spawnPoint;
    private bool _configured;

    public IReadOnlyCollection<OnlineCharacter> Characters => _charactersByEntity.Values;

    /// <param name="prefabId">
    /// 원격 캐릭터로 쓸 프리팹입니다. 전용 ONLINE_PLAYER 프리팹이 만들어지기 전까지는
    /// 로컬 캐릭터 프리팹을 빌려 쓰고 조작 컴포넌트를 실행 시점에 떼어냅니다
    /// (<see cref="StripLocalOnlyComponents"/>).
    /// </param>
    /// <param name="spawnPoint">
    /// 첫 snapshot이 오기 전에 세워 둘 자리입니다. 참가 순번을 받아 좌표를 돌려줍니다.
    /// 위치는 33ms 안에 서버 값으로 덮이므로 씨앗일 뿐입니다.
    /// </param>
    public void Configure(
        IPlayerMovementService movement,
        IEntityIdRegistry entities,
        IRoomService room,
        PrefabFactory prefabs,
        PlayerNetworkConfig config,
        PlayerAnimationConfig animationConfig,
        ePrefabId prefabId,
        Func<int, Vector3> spawnPoint = null)
    {
        _movement = movement ?? throw new ArgumentNullException(nameof(movement));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _room = room ?? throw new ArgumentNullException(nameof(room));
        _prefabs = prefabs ?? throw new ArgumentNullException(nameof(prefabs));
        _config = config ? config : throw new ArgumentNullException(nameof(config));
        _animationConfig = animationConfig
            ? animationConfig
            : throw new ArgumentNullException(nameof(animationConfig));
        _prefabId = prefabId;
        _spawnPoint = spawnPoint ?? DefaultSpawnPoint;

        _entities.Changed += OnEntitiesChanged;
        _configured = true;
        Synchronize();
    }

    private void OnDestroy()
    {
        if (_entities != null) _entities.Changed -= OnEntitiesChanged;
        RemoveAll();
    }

    private void OnEntitiesChanged() => Synchronize();

    /// <summary>
    /// 방 명단과 화면의 캐릭터를 맞춥니다. 중복 알림에도 결과가 같도록 "있어야 하는데
    /// 없으면 만들고, 없어야 하는데 있으면 지운다"로만 씁니다.
    /// </summary>
    private void Synchronize()
    {
        if (!_configured) return;

        // 없어져야 할 캐릭터부터 걷어냅니다.
        _scratch.Clear();
        foreach (KeyValuePair<ushort, OnlineCharacter> pair in _charactersByEntity)
        {
            if (_movement.TryGetRemote(pair.Key, out _)) continue;
            _scratch.Add(pair.Key);
        }

        for (int i = 0; i < _scratch.Count; i++) Remove(_scratch[i]);

        // 새로 필요한 캐릭터를 만듭니다.
        IReadOnlyList<CharacterSnapshotBuffer> remotes = _movement.Remotes;
        for (int i = 0; i < remotes.Count; i++)
        {
            CharacterSnapshotBuffer buffer = remotes[i];
            if (_charactersByEntity.ContainsKey(buffer.EntityIdentifier)) continue;
            Create(buffer, i);
        }
    }

    private void Create(CharacterSnapshotBuffer buffer, int slotIndex)
    {
        GameObject instance;
        try
        {
            instance = _prefabs.Create(_prefabId);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            return;
        }

        instance.name = $"OnlineCharacter_{buffer.EntityIdentifier}";
        instance.transform.SetPositionAndRotation(_spawnPoint(slotIndex), Quaternion.identity);

        StripLocalOnlyComponents(instance);

        CharacterRig rig = instance.GetComponent<CharacterRig>();
        if (rig == null)
        {
            Debug.LogError($"{_prefabId} 프리팹에 CharacterRig가 없습니다. 원격 캐릭터를 만들 수 없습니다.");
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

        _charactersByEntity.Add(buffer.EntityIdentifier, character);
    }

    private void Remove(ushort entityIdentifier)
    {
        if (!_charactersByEntity.TryGetValue(entityIdentifier, out OnlineCharacter character)) return;
        _charactersByEntity.Remove(entityIdentifier);
        if (character != null) Destroy(character.gameObject);
    }

    private void RemoveAll()
    {
        foreach (OnlineCharacter character in _charactersByEntity.Values)
            if (character != null) Destroy(character.gameObject);
        _charactersByEntity.Clear();
    }

    /// <summary>
    /// 로컬 전용 부품을 떼어냅니다.
    /// </summary>
    /// <remarks>
    /// 전용 원격 프리팹이 생기면 이 메서드는 통째로 사라집니다. 그때까지 로컬 프리팹을
    /// 빌려 쓰는데, 그대로 두면 원격 캐릭터가 <b>내 키보드로 같이 움직이고</b> 내가 누른
    /// E에 반응합니다. <c>CharacterController</c>도 꺼야 합니다 — 켜 두면 로컬 플레이어와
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
        const int slots = 6;
        float angle = Mathf.PI * 2f * (slotIndex % slots) / slots;
        return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
    }
}
