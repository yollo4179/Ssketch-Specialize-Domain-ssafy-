using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 실제 InGame 로컬 플레이어와 Room 참가자 캐릭터를 호스트 권위 월드에 연결합니다.
/// 훈련용 DummyTarget을 만들지 않으며 TCP Room 명단만 actor 존재의 근거로 사용합니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class InGameHostAuthorityBootstrap : MonoBehaviour
{
    private readonly Dictionary<ushort, GameObject> _remoteObjects = new();
    private readonly Dictionary<ushort, HostAuthoritativeCharacter> _remoteActors = new();
    private readonly List<ushort> _removeScratch = new();

    private AppServices _services;
    private GameObject _localPlayer;
    private ePrefabId _characterPrefab;
    private PlayerMovementConfig _movementConfig;
    private PlayerAnimationConfig _animationConfig;
    private Camera _playerCamera;
    private HostWorldRunner _runner;
    private OfflinePlayerController _offlineController;
    private HostLocalInputSource _localInput;
    private HostAuthoritativeCharacter _localActor;
    private LocalCharacterStateReporter _legacyStateReporter;
    private ushort _localEntityIdentifier;
    private bool _configured;
    private bool _shutDown;
    private uint _nextSnapshotIdentifier;

    public HostWorldRunner Runner => _runner;
    public HostLocalInputSource LocalInput => _localInput;
    public IReadOnlyDictionary<ushort, HostAuthoritativeCharacter> RemoteActors => _remoteActors;

    /// <summary>
    /// 현재 사용자가 실제 Room 방장일 때만 호스트 월드를 만듭니다. 서버 capability
    /// negotiation이 추가되면 호출부의 bool을 그 결과로 교체합니다.
    /// </summary>
    public static InGameHostAuthorityBootstrap TryCreate(
        bool hostAuthorityEnabled,
        AppServices services,
        GameObject localPlayer,
        ePrefabId characterPrefab,
        PlayerMovementConfig movementConfig,
        PlayerAnimationConfig animationConfig,
        Camera playerCamera)
    {
        if (!hostAuthorityEnabled || services == null || services.Room.Current == null)
            return null;
        if (services.Room.Current.HostPlayerId != services.UserSession.PlayerId)
            return null;
        if (!services.EntityIds.TryGetEntityIdentifier(
                services.UserSession.PlayerId, out ushort localEntityIdentifier))
        {
            Debug.LogWarning("[HostAuthority] 방장의 EntityId가 없어 기존 이동 경로를 유지합니다.");
            return null;
        }

        GameObject root = new GameObject("@InGameHostAuthority");
        InGameHostAuthorityBootstrap bootstrap =
            root.AddComponent<InGameHostAuthorityBootstrap>();
        try
        {
            bootstrap.Configure(
                services,
                localPlayer,
                localEntityIdentifier,
                characterPrefab,
                movementConfig,
                animationConfig,
                playerCamera);
            return bootstrap;
        }
        catch
        {
            bootstrap.Shutdown();
            Destroy(root);
            throw;
        }
    }

    private void Configure(
        AppServices services,
        GameObject localPlayer,
        ushort localEntityIdentifier,
        ePrefabId characterPrefab,
        PlayerMovementConfig movementConfig,
        PlayerAnimationConfig animationConfig,
        Camera playerCamera)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _localPlayer = localPlayer
            ? localPlayer
            : throw new ArgumentNullException(nameof(localPlayer));
        _localEntityIdentifier = localEntityIdentifier;
        _characterPrefab = characterPrefab;
        _movementConfig = movementConfig
            ? movementConfig
            : throw new ArgumentNullException(nameof(movementConfig));
        _animationConfig = animationConfig
            ? animationConfig
            : throw new ArgumentNullException(nameof(animationConfig));
        _playerCamera = playerCamera
            ? playerCamera
            : throw new ArgumentNullException(nameof(playerCamera));

        _runner = gameObject.AddComponent<HostWorldRunner>();
        ConfigureLocalActor();

        _services.HostAuthorityNetwork.RoutedInputReceived += OnRoutedInputReceived;
        _runner.SnapshotCaptured += OnSnapshotCaptured;

        _services.EntityIds.Changed += OnEntitiesChanged;
        _services.Room.Changed += OnRoomChanged;
        _services.Room.Exited += OnRoomExited;
        _configured = true;
        SynchronizeRemoteActors();

        Debug.Log(
            $"[HostAuthority] InGame 호스트 월드를 시작했습니다. localEntity={_localEntityIdentifier}");
    }

    private void ConfigureLocalActor()
    {
        _offlineController = _localPlayer.GetComponent<OfflinePlayerController>();
        if (_offlineController == null)
            throw new InvalidOperationException("로컬 플레이어에 OfflinePlayerController가 없습니다.");
        _offlineController.enabled = false;

        // 협상된 새 경로가 활성화된 경우에만 3003 legacy 송신을 끕니다. 서버 미구현
        // InGame preview는 3200/3202를 보내지 않으므로 기존 송신 하나만 유지합니다.
        _legacyStateReporter = _localPlayer.GetComponent<LocalCharacterStateReporter>();
        if (_legacyStateReporter != null && _services.HostAuthorityNetwork.IsActive)
            _legacyStateReporter.enabled = false;

        CharacterMotor motor = _localPlayer.GetComponent<CharacterMotor>();
        PlayerInputReader inputReader = _localPlayer.GetComponent<PlayerInputReader>();
        CharacterRig rig = _localPlayer.GetComponent<CharacterRig>();
        PlayerAnimatorDriver animator = _localPlayer.GetComponent<PlayerAnimatorDriver>();
        if (motor == null || inputReader == null || rig == null || animator == null)
            throw new InvalidOperationException("로컬 플레이어의 호스트 권위 부품 구성이 완전하지 않습니다.");

        _localActor = _localPlayer.GetComponent<HostAuthoritativeCharacter>();
        if (_localActor == null)
            _localActor = _localPlayer.AddComponent<HostAuthoritativeCharacter>();
        _localActor.Configure(_localEntityIdentifier, motor, animator);
        _runner.RegisterActor(_localActor);

        _localInput = gameObject.AddComponent<HostLocalInputSource>();
        _localInput.Configure(
            inputReader,
            _runner,
            _localEntityIdentifier,
            _playerCamera.transform,
            rig.VisualRoot);
    }

    private void OnEntitiesChanged()
    {
        if (_configured) SynchronizeRemoteActors();
    }

    private void OnRoutedInputReceived(RoutedHostInputBatch batch)
    {
        if (!_configured || batch == null) return;
        _runner.Simulation.SubmitInputBatch(batch.ActorEntityIdentifier, batch.Commands);
    }

    private void OnSnapshotCaptured(HostWorldSnapshotFrame frame)
    {
        if (!_configured || !_services.HostAuthorityNetwork.IsHost) return;

        // 초기 계약은 60Hz simulation / 30Hz snapshot입니다.
        if ((frame.HostTick & 1u) != 0u) return;
        _nextSnapshotIdentifier = unchecked(_nextSnapshotIdentifier + 1u);
        if (_nextSnapshotIdentifier == 0) _nextSnapshotIdentifier = 1;
        _ = ObserveSnapshotSendAsync(
            _services.HostAuthorityNetwork.SendHostSnapshotAsync(
                frame, _nextSnapshotIdentifier));
    }

    private async System.Threading.Tasks.Task ObserveSnapshotSendAsync(
        System.Threading.Tasks.ValueTask send)
    {
        try
        {
            await send;
        }
        catch (Exception exception)
        {
            _services.HostAuthorityNetwork.Diagnostics.HostSnapshotSendFailures++;
            if (_services.HostAuthorityNetwork.Diagnostics.HostSnapshotSendFailures <= 3)
                Debug.LogWarning($"[HostAuthority] snapshot 전송 실패: {exception.Message}");
        }
    }

    private void OnRoomChanged(RoomSnapshot snapshot, RoomChange change)
    {
        if (!_configured) return;
        if (snapshot == null || snapshot.HostPlayerId != _services.UserSession.PlayerId)
        {
            // Host migration의 baseline 인계가 구현되기 전에는 이전 epoch 시뮬레이션을
            // 계속하지 않습니다. 로컬 오프라인 조작은 OnDestroy에서 복구합니다.
            Debug.LogWarning("[HostAuthority] 로컬 사용자가 더 이상 방장이 아니어서 호스트 월드를 종료합니다.");
            Shutdown();
            Destroy(gameObject);
            return;
        }

        SynchronizeRemoteActors();
    }

    private void OnRoomExited(RoomExitedInfo info)
    {
        if (!_configured) return;
        Shutdown();
        Destroy(gameObject);
    }

    private void SynchronizeRemoteActors()
    {
        IReadOnlyList<ushort> entities = _services.EntityIds.EntityIdentifiers;

        _removeScratch.Clear();
        foreach (ushort entityIdentifier in _remoteObjects.Keys)
        {
            if (entityIdentifier == _localEntityIdentifier
                || !_services.EntityIds.IsKnown(entityIdentifier))
            {
                _removeScratch.Add(entityIdentifier);
            }
        }

        for (int i = 0; i < _removeScratch.Count; i++)
            DespawnRemote(_removeScratch[i]);

        int remoteSlot = 0;
        for (int i = 0; i < entities.Count; i++)
        {
            ushort entityIdentifier = entities[i];
            if (entityIdentifier == _localEntityIdentifier) continue;
            if (!_remoteObjects.ContainsKey(entityIdentifier))
                SpawnRemote(entityIdentifier, remoteSlot);
            remoteSlot++;
        }
    }

    private void SpawnRemote(ushort entityIdentifier, int slotIndex)
    {
        GameObject instance = _services.Prefabs.Create(_characterPrefab);
        instance.name = $"HostAuthoritativeCharacter_{entityIdentifier}";
        instance.transform.SetPositionAndRotation(
            NetworkCharacterSpawner.DefaultSpawnPoint(slotIndex),
            Quaternion.identity);

        DisableAndDestroy<OfflinePlayerController>(instance);
        DisableAndDestroy<PlayerInputReader>(instance);
        DisableAndDestroy<PlayerInteractor>(instance);
        DisableAndDestroy<LocalFirstPersonVisibility>(instance);
        DisableAndDestroy<LocalCharacterStateReporter>(instance);
        DisableAndDestroy<OnlineCharacter>(instance);

        CharacterController controller = instance.GetComponent<CharacterController>();
        CharacterRig rig = instance.GetComponent<CharacterRig>();
        CharacterMotor motor = instance.GetComponent<CharacterMotor>();
        PlayerAnimatorDriver animator = instance.GetComponent<PlayerAnimatorDriver>();
        if (controller == null || rig == null || motor == null || animator == null)
        {
            Destroy(instance);
            throw new InvalidOperationException(
                $"{_characterPrefab} 프리팹에 authoritative actor 부품이 부족합니다.");
        }

        rig.ValidateConfiguration();
        controller.enabled = true;
        rig.Animator.applyRootMotion = false;
        animator.Configure(rig.Animator, _animationConfig);
        motor.ConfigureAuthoritative(controller, rig.VisualRoot, _movementConfig);

        HostAuthoritativeCharacter actor =
            instance.GetComponent<HostAuthoritativeCharacter>();
        if (actor == null) actor = instance.AddComponent<HostAuthoritativeCharacter>();
        actor.Configure(entityIdentifier, motor, animator);
        _runner.RegisterActor(actor);

        _remoteObjects.Add(entityIdentifier, instance);
        _remoteActors.Add(entityIdentifier, actor);
    }

    private void DespawnRemote(ushort entityIdentifier)
    {
        _runner?.UnregisterActor(entityIdentifier);
        _remoteActors.Remove(entityIdentifier);
        if (!_remoteObjects.TryGetValue(entityIdentifier, out GameObject instance)) return;
        _remoteObjects.Remove(entityIdentifier);
        if (instance != null) Destroy(instance);
    }

    private void OnDestroy()
    {
        Shutdown();
    }

    /// <summary>
    /// Destroy는 프레임 끝까지 미뤄지므로, 씬 EntryPoint가 캐릭터를 풀에 돌려주기 전에
    /// 구독과 이동 소유권을 즉시 정리합니다.
    /// </summary>
    public void Shutdown()
    {
        if (_shutDown) return;
        _shutDown = true;
        _configured = false;
        if (_services != null)
        {
            _services.HostAuthorityNetwork.RoutedInputReceived -= OnRoutedInputReceived;
            if (_runner != null) _runner.SnapshotCaptured -= OnSnapshotCaptured;
            _services.EntityIds.Changed -= OnEntitiesChanged;
            _services.Room.Changed -= OnRoomChanged;
            _services.Room.Exited -= OnRoomExited;
        }

        _removeScratch.Clear();
        foreach (ushort entityIdentifier in _remoteObjects.Keys)
            _removeScratch.Add(entityIdentifier);
        for (int i = 0; i < _removeScratch.Count; i++)
            DespawnRemote(_removeScratch[i]);

        if (_localInput != null)
        {
            _localInput.SetMovementEnabled(false);
            _localInput.enabled = false;
        }
        if (_offlineController != null) _offlineController.enabled = true;
        if (_legacyStateReporter != null) _legacyStateReporter.enabled = true;
    }

    private static void DisableAndDestroy<TComponent>(GameObject instance)
        where TComponent : Behaviour
    {
        TComponent component = instance.GetComponent<TComponent>();
        if (component == null) return;
        component.enabled = false;
        Destroy(component);
    }
}
