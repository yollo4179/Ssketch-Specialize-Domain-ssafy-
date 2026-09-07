using System;
using System.Collections.Generic;
using UnityEngine;
// InGameScene 진입 시 로컬 플레이어와 카메라를 런타임에서 조립하는 역할
public sealed class InGameEntryPoint : MonoBehaviour
{
    [SerializeField] private PoolRegistrationInfo[] _poolRegistrations =
        Array.Empty<PoolRegistrationInfo>();
    [Tooltip("조종할 캐릭터입니다. 부품 구성이 같은 프리팹이면 무엇이든 됩니다 — "
        + "지금은 LOCAL_PLAYER(유니티짱)와 LOCAL_PLAYER_BLACKCAT(직접 만든 검은 고양이).")]
    [SerializeField] private ePrefabId _playerCharacter = ePrefabId.LOCAL_PLAYER;

    [SerializeField] private PlayerInputConfig _playerInputConfig;
    [SerializeField] private PlayerMovementConfig _playerMovementConfig;
    [SerializeField] private PlayerAnimationConfig _playerAnimationConfig;
    [SerializeField] private PhaseConfig _phaseConfig;

    [Tooltip("전송 주기·보간 지연 등 네트워크 수치입니다. 비워 두면 코드 기본값으로 "
        + "돕니다 - Create > Game > Player > Player Network Config.")]
    [SerializeField] private PlayerNetworkConfig _playerNetworkConfig;

    [Tooltip("맵 배치 수치입니다. 비워 두면 코드의 기본값으로 도는 임시 인스턴스를 만듭니다 — "
        + "조정하려면 Project 창에서 Create > Game > Map > Map Layout Config로 에셋을 만들어 연결하세요.")]
    [SerializeField] private MapLayoutConfig _mapLayoutConfig;

    [Tooltip("드로잉 도구 수치입니다(팔레트·굵기·브러쉬). 비워 두면 코드의 기본값으로 돕니다 — "
        + "Create > Game > Drawing > Drawing Config로 에셋을 만들어 연결하세요.")]
    [SerializeField] private DrawingConfig _drawingConfig;

    [Tooltip("라운드 주제로 쓰는 접두사/접미사 목록입니다. 비워 두면 코드의 기본 목록으로 "
        + "돕니다 — Create > Game > Drawing > Prompt Config로 에셋을 만들어 연결하세요.")]
    [SerializeField] private PromptConfig _promptConfig;

    [Tooltip("날씨별 보정 수치입니다. 비워 두면 코드의 기본값으로 돕니다 — "
        + "Create > Game > Environment > Weather Config로 에셋을 만들어 연결하세요.")]
    [SerializeField] private WeatherConfig _weatherConfig;

    [Tooltip("무기 20종의 정의입니다. 비워 두면 무기가 배치되지 않습니다 — 맵 배치/드로잉과 "
        + "달리 기본값 인스턴스를 만들지 않습니다. 수치와 이펙트 참조가 들어 있어 "
        + "코드가 만든 기본값은 이펙트가 전부 비어 있고, 그러면 '무기는 있는데 아무것도 "
        + "안 보이는' 상태가 되어 원인을 찾기 어렵습니다.")]
    [SerializeField] private WeaponCatalog _weaponCatalog;

    // 에셋이 연결되지 않았을 때만 만드는 기본값 인스턴스. 기본값을 이 파일에 다시
    // 적어두면 두 곳이 어긋나므로, MapLayoutConfig의 필드 초기값을 그대로 쓴다.
    private MapLayoutConfig _fallbackMapLayout;
    private DrawingConfig _fallbackDrawingConfig;
    private PromptConfig _fallbackPromptConfig;

    private PoolScope _poolScope;
    private GameObject _player;
    private System.Threading.CancellationTokenSource _drawingLifetime;
    private DrawingService _drawing;
    private AppServices _services;
    private double _drawingClockRemainder;

    private void Update()
    {
        if (_drawing == null || !_drawing.SimulationRunning || _services.UserSession.PlayerId != _drawing.HostPlayerId) return;
        _drawingClockRemainder += Time.unscaledDeltaTime * _drawing.SimulationHz;
        uint ticks = (uint)_drawingClockRemainder;
        _drawingClockRemainder -= ticks;
        if (ticks > 0) _drawing.AdvanceHostClock(checked(_drawing.HostTick + ticks));
    }

    private PlayerNetworkConfig _fallbackNetworkConfig;
    private NetworkCharacterSpawner _spawner;
    private HostAuthorityCharacterSpawner _hostSpawner;
    private PaintingNetworkBridge _paintingBridge;
    private NetworkedCarryArbiter _carryArbiter;

    private void Start()
    {
        if (FindFirstObjectByType<OfflinePlayerController>() != null)
        {
            return;
        }

        Camera playerCamera = Camera.main;
        if (playerCamera == null)
        {
            throw new InvalidOperationException("InGameScene에 MainCamera가 없습니다.");
        }

        AppServices services = GameInstance.Instance.Services;
        _services = services;

        _poolScope = services.Pools.CreateScope(eSceneId.InGame);

        try
        {
            _poolScope.Register(_poolRegistrations);
            CreateGroundIfMissing(ResolveMapLayout().GroundSize);

            // 고를 수 있게 하려면 등록도 선택에 따라가야 합니다. 인스펙터의 풀 등록
            // 목록에는 기본 캐릭터만 들어 있어서, 다른 캐릭터를 고르면 여기서 등록합니다.
            if (!_poolScope.TryGetPoolInfo(_playerCharacter, out _))
            {
                _poolScope.Register(_playerCharacter,
                    initialCount: 1, expandCount: 1, maxRetainedCount: 1);
            }

            PoolableObject pooledPlayer = _poolScope.Rent(_playerCharacter);
            _player = pooledPlayer.gameObject;
            // 이름은 캐릭터를 바꿔도 유지해야 합니다 — 무기(CatalogWeapon 등)가
            // GameObject.Find("LocalPlayer_UnityChan")으로 플레이어를 찾습니다.
            _player.name = "LocalPlayer_UnityChan";
            _player.transform.SetPositionAndRotation(
                Vector3.zero,
                Quaternion.identity);

            CharacterController characterController =
                _player.GetComponent<CharacterController>();
            CharacterRig rig = _player.GetComponent<CharacterRig>();
            rig.ValidateConfiguration();
            Animator animator = rig.Animator;

            if (animator.runtimeAnimatorController == null)
            {
                throw new InvalidOperationException(
                    $"{_playerCharacter} 프리팹의 비주얼에 Animator Controller가 없습니다.");
            }

            animator.applyRootMotion = false;

            PlayerAnimatorDriver animatorDriver =
                _player.GetComponent<PlayerAnimatorDriver>();
            animatorDriver.Configure(animator, _playerAnimationConfig);

            // 상체 동작(운반·그리기·아이템)을 애니메이터에 알리는 역할입니다.
            // 컨트롤러에 해당 파라미터가 없는 캐릭터(유니티짱)에서는 SetBool이 조용히
            // 무시되므로, 캐릭터를 가려 붙일 필요가 없습니다.
            PlayerUpperBodyAnimator upperBody =
                _player.GetComponent<PlayerUpperBodyAnimator>();
            if (upperBody == null)
            {
                upperBody = _player.AddComponent<PlayerUpperBodyAnimator>();
            }
            upperBody.Configure(animator);

            PlayerInputReader inputReader =
                _player.GetComponent<PlayerInputReader>();
            inputReader.Configure(services.Input, _playerInputConfig);

            CharacterMotor characterMotor =
                _player.GetComponent<CharacterMotor>();
            characterMotor.Configure(
                characterController,
                rig.VisualRoot,
                playerCamera.transform,
                _playerMovementConfig);

            Transform cameraTarget = _player.transform.Find("CameraTarget");
            if (cameraTarget == null)
            {
                throw new InvalidOperationException(
                    $"{_playerCharacter} 프리팹에 CameraTarget이 없습니다.");
            }

            LocalFirstPersonVisibility visibility =
                _player.GetComponent<LocalFirstPersonVisibility>();
            visibility.Configure(rig.VisualRoot);

            OfflinePlayerController playerController =
                _player.GetComponent<OfflinePlayerController>();
            playerController.Configure(
                inputReader,
                characterMotor,
                animatorDriver,
                _playerAnimationConfig);

            PlayerCameraController cameraController =
                playerCamera.GetComponent<PlayerCameraController>();
            if (cameraController == null)
            {
                cameraController = playerCamera.gameObject
                    .AddComponent<PlayerCameraController>();
            }

            cameraController.Configure(
                playerCamera,
                cameraTarget,
                visibility);

            // 플레이어는 CharacterController로 움직여서 Rigidbody가 없었고, 그래서
            // 폭발/테이저 같은 피격이 통째로 통과했습니다(Physics.OverlapSphere가 모으는
            // attachedRigidbody가 null이라 조용히 걸러짐). 여기서 판정기를 붙여 줍니다.
            StunnableActor stunnable = EnsurePlayerStunnable(_player);
            PlayerActionGate.BindLocalPlayer(stunnable);

            // ITM-014 시야 방해(연막탄·섬광탄)를 받을 대상입니다. 없으면 무기 쪽이
            // 조용히 건너뛰므로, 붙이지 않으면 효과가 아무 데도 걸리지 않습니다.
            if (_player.GetComponent<PlayerVisionEffects>() == null)
            {
                _player.AddComponent<PlayerVisionEffects>();
            }

            PlayerInteractor interactor = _player.GetComponent<PlayerInteractor>();
            if (interactor == null)
            {
                interactor = _player.AddComponent<PlayerInteractor>();
            }

            UI_InteractionPrompt promptUI = CreateInteractionPromptUI(services);
            CreateWeaponCooldownUI(services);
            interactor.Configure(inputReader, playerController, promptUI);

            CreateCrosshairUI(services);

            MapLayoutConfig mapLayout = ResolveMapLayout();

            if (services.Room.Current != null)
            {
                _drawing = services.Drawing;
                PhaseController.Instance.NetworkControlled = true;
                _drawingLifetime = new System.Threading.CancellationTokenSource();
                _ = ConnectDrawingAsync(services, _drawingLifetime.Token);
            }

            DrawingSliceBootstrap.EnsureBuilt(
                services.Prefabs, mapLayout, _phaseConfig, ResolveDrawingConfig(),
                ResolvePromptConfig(), _drawing);
            if (_drawing != null)
            {
                services.HostCanvas.CanBeginEdit = ValidateCanvasEdit;
                services.HostCanvas.ResolveCanvas = ResolveCanvasId;
                services.HostCanvas.PaletteCount = (byte)ResolveDrawingConfig().PaletteCount;
                services.HostCanvas.MinimumWidth = ResolveDrawingConfig().MinStrokeWidth;
                services.HostCanvas.MaximumWidth = ResolveDrawingConfig().MaxStrokeWidth * ResolveDrawingConfig().EraserWidthMultiplier;
                _drawing.StateChanged += OnDrawingStateChanged;
                _drawing.PrepareScene(ComputeDrawingContentHash(mapLayout, ResolveDrawingConfig()));
            }
            CombatSliceBootstrap.EnsureBuilt(_poolScope, services.Prefabs, mapLayout, _weaponCatalog);
            // 나무·산은 Random.Range로 배치되므로 시드를 맞추지 않으면 참가자마다
            // 다른 숲을 보게 된다. 서버가 GameStart로 준 시드를 쓴다.
            //
            // 고양이·고래도 같은 시드로 만들지만 이것만으로는 부족하다. 둘은 매 프레임
            // 무작위로 방향을 바꾸며 돌아다니고(WanderingCat/WanderingWhale), 게다가
            // CarryableObject라 집을 수 있다. 시드는 "몇 마리가 어디서 시작하는지"까지만
            // 맞추고, 그 뒤로는 각자 다른 곳을 돌아다닌다.
            //
            // 제대로 맞추려면 공용 오브젝트로 다뤄야 하는데, 지금 WorldObjectRecord는
            // 소지자와 자리 번호만 나르고 위치가 없어서 표현할 수단이 없다. 계약을
            // 늘리는 문제라 팀 합의가 필요하다 — PACKET_SPEC.md 7절에 남겨 두었다.
            WorldSeed.Run(WorldSeed.InGameDressing, () =>
            {
                MapDressingBootstrap.EnsureBuilt(services.Prefabs, mapLayout);
                WhaleBootstrap.EnsureBuilt(services.Prefabs, mapLayout);
                CatBootstrap.EnsureBuilt(services.Prefabs, mapLayout);
            });
            WeatherBootstrap.EnsureBuilt(mapLayout, _weatherConfig);

            // 마을과 그림이 다 선 뒤에 붙입니다 - 다리가 붙는 순간 서버 상태를
            // 반영하려 하는데, 그때 오두막이 없으면 걸 곳을 못 찾습니다.
            AttachNetworking(services, interactor, characterController, rig, inputReader);

            // 호스트 권위 경로는 방 여부와 무관하게 붙입니다. 7003 권위 구성을 받기
            // 전에는 스스로 아무것도 하지 않으므로, 씬을 직접 열어 혼자 도는 샌드박스는
            // 예전과 똑같이 동작합니다.
            AttachHostAuthority(
                services, characterController, rig, inputReader, playerCamera, stunnable,
                playerController);
        }
        catch
        {
            ReleasePlayer();
            throw;
        }
    }

    private void OnDestroy()
    {
        if (_services != null)
        {
            _services.HostCanvas.CanBeginEdit = null;
            _services.HostCanvas.ResolveCanvas = null;
            if (_drawing != null) _drawing.StateChanged -= OnDrawingStateChanged;
        }
        if (_drawingLifetime != null)
        {
            _drawingLifetime.Cancel(); _drawingLifetime.Dispose();
            _drawing.Reset();
        }

        // 중재자를 먼저 떼어냅니다. 씬을 나가는 중에 확정 알림이 오면 이미 사라진
        // PlayerInteractor를 건드리게 됩니다.
        CarryArbiter.Clear();
        if (_carryArbiter != null)
        {
            _carryArbiter.Dispose();
            _carryArbiter = null;
        }

        ReleasePlayer();

        if (_fallbackNetworkConfig != null)
        {
            Destroy(_fallbackNetworkConfig);
            _fallbackNetworkConfig = null;
        }

        if (_fallbackMapLayout != null)
        {
            Destroy(_fallbackMapLayout);
            _fallbackMapLayout = null;
        }

        if (_fallbackDrawingConfig != null)
        {
            Destroy(_fallbackDrawingConfig);
            _fallbackDrawingConfig = null;
        }

        if (_fallbackPromptConfig != null)
        {
            Destroy(_fallbackPromptConfig);
            _fallbackPromptConfig = null;
        }
    }

    private uint ResolveCanvasId(uint painting)
    {
        foreach (var binding in FindObjectsByType<NetworkCanvasBinding>(FindObjectsSortMode.None))
            if (binding.PaintingId == painting) return binding.CanvasId;
        return 0;
    }

    private void OnDrawingStateChanged() => PhaseController.Instance.ApplyNetworkPhase(_drawing.Phase);

    public static ulong ComputeDrawingContentHash(MapLayoutConfig layout, DrawingConfig config)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes("drawing-scene-v1\n" + JsonUtility.ToJson(layout) + "\n" + JsonUtility.ToJson(config));
        using (var hash = System.Security.Cryptography.SHA256.Create())
            return System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(hash.ComputeHash(bytes));
    }

    private bool ValidateCanvasEdit(uint actor, uint painting, CanvasEditMode mode)
    {
        if (_services.Room.Current == null || !_drawing.CanEdit) return false;
        RoomPlayer player = null;
        foreach (var candidate in _services.Room.Current.Players)
            if (candidate.EntityIdentifier == actor) { player = candidate; break; }
        if (player == null) return false;
        Transform actorTransform = null;
        if (player.Id == _services.UserSession.PlayerId) actorTransform = _player.transform;
        else if (actor <= ushort.MaxValue && _spawner != null
            && _spawner.TryGet((ushort)actor, out var remote) && !remote.IsWaitingForFirstSnapshot)
            actorTransform = remote.transform;
        if (actorTransform == null) return false;
        foreach (var easel in FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            var binding = easel.GetComponent<CanvasPainter>().NetworkBinding;
            if (binding == null || binding.PaintingId != painting) continue;
            bool owns = easel.OwnerLabel == "Player:" + player.Id;
            bool night = _drawing.Phase == DrawingSessionPhase.Chaos;
            return Vector3.Distance(actorTransform.position, easel.transform.position) <= easel.InteractionRange &&
                ((owns && !night && mode == CanvasEditMode.Original) || (owns && night && mode == CanvasEditMode.Reinforce) ||
                 (!owns && night && mode == CanvasEditMode.Sabotage));
        }
        return false;
    }

    private async System.Threading.Tasks.Task ConnectDrawingAsync(AppServices services, System.Threading.CancellationToken token)
    {
        var result = await services.Drawing.NegotiateAsync(TimeSpan.FromSeconds(5), token);
        if (!token.IsCancellationRequested && result != DrawingError.None)
            Debug.LogWarning("[Drawing] 서버의 v3 그리기 지원을 확인하지 못했습니다: " + result);
    }

    /// <summary>설정 에셋이 없어도 뜨도록 코드 기본값 인스턴스를 씁니다.</summary>
    private PlayerNetworkConfig NetworkConfig
    {
        get
        {
            if (_playerNetworkConfig != null) return _playerNetworkConfig;
            if (_fallbackNetworkConfig == null)
                _fallbackNetworkConfig = PlayerNetworkConfig.CreateDefault();
            return _fallbackNetworkConfig;
        }
    }

    /// <summary>
    /// 방에 들어와 있을 때만 네트워크 부품을 붙입니다.
    /// </summary>
    /// <remarks>
    /// 방이 없으면 아무것도 하지 않으므로, 씬을 직접 열어 혼자 도는 샌드박스는
    /// 예전과 똑같이 동작합니다. <see cref="CarryArbiter"/>도 비어 있는 채로 남아
    /// 집기·놓기가 로컬에서 즉시 처리됩니다.
    /// </remarks>
    private void AttachNetworking(
        AppServices services,
        PlayerInteractor interactor,
        CharacterController controller,
        CharacterRig rig,
        PlayerInputReader inputReader)
    {
        if (services.Room == null || services.Room.Current == null) return;

        // (1) 내 위치를 보냅니다. (2) 남을 띄웁니다.
        // 대기실에서 쓰던 것과 같은 부품입니다 - 인게임에는 아직 없었습니다.
        LocalCharacterStateReporter reporter =
            _player.AddComponent<LocalCharacterStateReporter>();
        reporter.Configure(
            services.PlayerMovement, controller, rig.VisualRoot,
            _playerMovementConfig, inputReader);

        _spawner = gameObject.AddComponent<NetworkCharacterSpawner>();
        _spawner.Configure(
            services.PlayerMovement,
            services.EntityIds,
            services.Prefabs,
            NetworkEntityPrefabCatalog.ForCharacters(_playerCharacter),
            NetworkConfig,
            _playerAnimationConfig);

        // (3) 서버가 정한 그림의 위치를 화면에 옮깁니다.
        _paintingBridge = gameObject.AddComponent<PaintingNetworkBridge>();
        _paintingBridge.Configure(
            services.WorldObjects, services.EntityIds, ResolveHolderAnchor, ResolveHouse);

        // (4) 집기·놓기를 서버 확정 경로로 돌립니다.
        _carryArbiter = new NetworkedCarryArbiter(
            services.WorldObjects,
            ResolveCarryableEntityId,
            entityIdentifier => GrantToLocal(interactor, entityIdentifier),
            interactor.ReleaseFromArbiter);
        CarryArbiter.Bind(_carryArbiter);
    }

    /// <summary>
    /// 호스트 권위 이동·공격을 붙입니다 (통신 설계 표준안 v3).
    /// </summary>
    /// <remarks>
    /// 붙이기만 하고 켜지는 않습니다. 7003 권위 구성과 7005 시작 알림이 와야
    /// <see cref="HostAuthorityLocalCharacter"/>가 입력을 보내기 시작하고, 그때
    /// 오프라인 조작기와 구형 좌표 업로드를 스스로 멈춥니다 — 표준안이 금지한 "구형
    /// 좌표 업로드와 새 입력 업로드 동시 활성화"를 구조적으로 막는 자리입니다.
    ///
    /// 서버가 아직 없으면 <see cref="HostAuthorityLoopbackHost"/>를 씬에 올려
    /// 인게임에서 그대로 검증할 수 있습니다.
    /// </remarks>
    private void AttachHostAuthority(
        AppServices services,
        CharacterController controller,
        CharacterRig rig,
        PlayerInputReader inputReader,
        Camera playerCamera,
        StunnableActor stunnable,
        Behaviour offlineController)
    {
        HostAuthorityLocalCharacter local =
            _player.AddComponent<HostAuthorityLocalCharacter>();

        // 시뮬레이션이 도는 동안 멈출 부품입니다. 오프라인 조작기를 켜 둔 채로 두면
        // 캐릭터가 예측과 오프라인 조작 양쪽으로 움직여 두 배 속도로 갑니다.
        LocalCharacterStateReporter legacyReporter =
            _player.GetComponent<LocalCharacterStateReporter>();

        local.Configure(
            services.HostSession,
            services.PlayerInput,
            services.WorldSnapshots,
            controller,
            rig.VisualRoot,
            playerCamera.transform,
            _playerMovementConfig,
            inputReader,
            offlineController,
            legacyReporter);

        _hostSpawner = gameObject.AddComponent<HostAuthorityCharacterSpawner>();
        _hostSpawner.Configure(
            services.WorldSnapshots,
            services.HostSession,
            services.Prefabs,
            _playerCharacter,
            NetworkConfig,
            _playerAnimationConfig);

        HostAuthorityCombatPresenter combat =
            gameObject.AddComponent<HostAuthorityCombatPresenter>();
        combat.Configure(
            services.WorldEvents,
            services.HostSession,
            local,
            stunnable,
            ResolveHostEntityTransform);
    }

    /// <summary>
    /// 호스트 EntityId로 그 캐릭터의 Transform을 찾습니다.
    /// </summary>
    /// <remarks>
    /// 아직 소환되지 않았거나 이미 사라진 Entity면 null입니다. 연출 쪽은 그때
    /// 아무것도 그리지 않고 넘어갑니다 — 없는 대상에 이펙트를 붙이려다 예외를 내는
    /// 것보다 낫습니다.
    /// </remarks>
    private Transform ResolveHostEntityTransform(uint entityIdentifier)
    {
        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        if (services != null && entityIdentifier == services.HostSession.SelfEntityIdentifier)
            return _player != null ? _player.transform : null;

        if (_hostSpawner == null) return null;
        if (!_hostSpawner.TryGet(entityIdentifier, out HostAuthorityRemoteCharacter character))
            return null;

        return character != null ? character.transform : null;
    }

    /// <summary>남이 든 그림을 매달 자리입니다.</summary>
    /// <remarks>
    /// 아직 그 사람의 캐릭터가 안 떠 있으면 null을 돌려줍니다. 다리는 그때 그림을
    /// 건드리지 않고 다음 갱신을 기다립니다 - 들고 있는 사람이 화면 밖에 있다고
    /// 그림을 원점으로 보내면 더 이상합니다.
    /// </remarks>
    private Transform ResolveHolderAnchor(ushort entityIdentifier)
    {
        if (_spawner == null) return null;
        if (!_spawner.TryGet(entityIdentifier, out OnlineCharacter character)) return null;
        if (character == null) return null;

        Transform anchor = character.transform.Find(RemoteCarryAnchorName);
        if (anchor == null)
        {
            anchor = new GameObject(RemoteCarryAnchorName).transform;
            anchor.SetParent(character.transform, false);
            anchor.localPosition = HeldItemUtility.RemoteCarryOffset;
        }

        return anchor;
    }

    private const string RemoteCarryAnchorName = "RemoteCarryAnchor";

    /// <summary>서버가 준 자리 번호를 오두막으로 바꿉니다.</summary>
    /// <remarks>
    /// 번호는 참가자 순서와 같습니다 - <c>DrawingSliceBootstrap</c>이 i번 오두막의
    /// 주인을 <c>participants[i]</c>로 정하기 때문입니다. 그래서 순서만 서버와 맞으면
    /// 오두막에 따로 번호를 붙일 필요가 없습니다.
    /// </remarks>
    private static House ResolveHouse(int slot)
    {
        PhaseController phase = PhaseController.Instance;
        if (phase == null || phase.Match == null) return null;

        IReadOnlyList<MatchParticipant> participants = phase.Match.Participants;
        if (slot < 0 || slot >= participants.Count) return null;

        return House.FindByOwner(participants[slot].Label);
    }

    /// <summary>눈앞의 물건이 서버가 아는 오브젝트인지 봅니다. 모르면 0 - 로컬 처리입니다.</summary>
    private ushort ResolveCarryableEntityId(CarryableObject carryable)
    {
        if (_paintingBridge == null || carryable == null) return 0;

        // 1차 범위는 그림뿐입니다. 무기·문은 아직 서버가 모르므로 예전 경로로 갑니다.
        Painting painting = carryable.GetComponent<Painting>();
        if (painting == null) return 0;

        return _paintingBridge.TryGetEntityIdentifier(painting, out ushort entityIdentifier)
            ? entityIdentifier
            : (ushort)0;
    }

    /// <summary>서버가 "네가 들었다"고 확정했을 때 실제로 손에 붙입니다.</summary>
    private void GrantToLocal(PlayerInteractor interactor, ushort entityIdentifier)
    {
        if (interactor == null || _paintingBridge == null) return;
        if (!_paintingBridge.TryGetPainting(entityIdentifier, out Painting painting)) return;
        if (painting == null) return;

        // Painting은 [RequireComponent(typeof(CarryableObject))]라 항상 있습니다.
        interactor.Attach(painting.GetComponent<CarryableObject>());
    }

    /// <summary>연결된 맵 배치 에셋을 돌려줍니다. 없으면 기본값 인스턴스를 한 번 만들어
    /// 재사용합니다 — 에셋이 없다고 씬이 안 뜨면 개발 중에 불편하기 때문입니다.</summary>
    private MapLayoutConfig ResolveMapLayout()
    {
        if (_mapLayoutConfig != null)
        {
            return _mapLayoutConfig;
        }

        if (_fallbackMapLayout == null)
        {
            _fallbackMapLayout = ScriptableObject.CreateInstance<MapLayoutConfig>();
            _fallbackMapLayout.name = "MapLayoutConfig (기본값)";
        }

        return _fallbackMapLayout;
    }

    /// <summary>연결된 드로잉 설정 에셋을 돌려줍니다. 없으면 기본값 인스턴스를 한 번
    /// 만들어 재사용합니다 — 맵 배치 설정과 같은 이유(에셋이 없다고 씬이 안 뜨면 개발 중에
    /// 불편하다)입니다.</summary>
    private DrawingConfig ResolveDrawingConfig()
    {
        if (_drawingConfig != null)
        {
            return _drawingConfig;
        }

        if (_fallbackDrawingConfig == null)
        {
            _fallbackDrawingConfig = ScriptableObject.CreateInstance<DrawingConfig>();
            _fallbackDrawingConfig.name = "DrawingConfig (기본값)";
        }

        return _fallbackDrawingConfig;
    }

    /// <summary>연결된 주제 단어 목록을 돌려줍니다. 없으면 기본 목록 인스턴스를 한 번
    /// 만들어 재사용합니다 — 목록을 이 파일에 다시 적으면 두 곳이 어긋나므로
    /// <see cref="PromptConfig"/>의 필드 초기값을 그대로 씁니다.</summary>
    private PromptConfig ResolvePromptConfig()
    {
        if (_promptConfig != null)
        {
            return _promptConfig;
        }

        if (_fallbackPromptConfig == null)
        {
            _fallbackPromptConfig = ScriptableObject.CreateInstance<PromptConfig>();
            _fallbackPromptConfig.name = "PromptConfig (기본값)";
        }

        return _fallbackPromptConfig;
    }

    private void ReleasePlayer()
    {
        // GameInstance(DontDestroyOnLoad)와 이 씬 오브젝트의 OnDestroy 순서는 보장되지
        // 않는다. PoolManager.Dispose가 먼저 이 Scope를 정리했다면 Return을 건너뛴다 —
        // 이미 그 정리 과정에서 대여 중이던 인스턴스도 함께 처리된다.
        if (_player != null && _poolScope != null && !_poolScope.IsDisposed)
        {
            _poolScope.Return(_player);
            _player = null;
        }

        if (_poolScope != null && !_poolScope.IsDisposed)
        {
            _poolScope.Dispose();
        }

        _player = null;
        _poolScope = null;
    }

    /// <summary>상호작용 안내 HUD를 UI 시스템에 등록/오픈합니다. UI_DEVELOPMENT_RULES.md
    /// 절차: Prefab 생성(ePrefabId) → RegisterAll → Open&lt;T&gt;. Fixed 레이어는 등록 후
    /// 계속 열려있는 채로 유지되고, PlayerInteractor가 텍스트 표시만 매 프레임 토글합니다.</summary>
    /// <summary>플레이어에 피격 판정기를 붙입니다.
    ///
    /// StunnableActor는 Rigidbody를 요구하므로 함께 생기는데, 플레이어는 이동을
    /// CharacterController가 맡으므로 이 Rigidbody는 <b>반드시 kinematic</b>이어야 합니다.
    /// 아니면 물리와 CharacterController가 서로 위치를 밀어 캐릭터가 떨립니다.
    /// 넉백은 StunnableActor가 CharacterMotor로 전달합니다.</summary>
    private static StunnableActor EnsurePlayerStunnable(GameObject player)
    {
        StunnableActor stunnable = player.GetComponent<StunnableActor>();
        if (stunnable == null)
        {
            stunnable = player.AddComponent<StunnableActor>();
        }

        Rigidbody body = player.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.isKinematic = true;
            body.useGravity = false;

            // 폭발 위력을 속도로 바꿀 때 나누는 값입니다(임펄스 / 질량).
            // 1이면 근거리 폭발에 초속 35m로 날아가 버립니다.
            body.mass = 3f;
        }

        return stunnable;
    }

    /// <summary>아이템을 든 동안 화면 중앙에 십자 조준선을 띄웁니다. 프리팹이 아직 없어
    /// 런타임에 만들고 UIManager에 등록합니다 - 프롬프트와 같은 Fixed 레이어 상주 UI입니다.</summary>
    private static void CreateCrosshairUI(AppServices services)
    {
        // UIBase.Initialize()가 RectTransform을 transform에서 캐스팅해 가져가므로,
        // 반드시 RectTransform을 가진 채로 만들어야 합니다. 일반 Transform으로 만들면
        // 등록은 되지만 Canvas 아래에서 레이아웃이 잡히지 않아 화면에 아무것도 안 나옵니다.
        GameObject crosshairObject = new GameObject(nameof(UI_Crosshair), typeof(RectTransform));

        RectTransform crosshairRect = crosshairObject.GetComponent<RectTransform>();
        crosshairRect.anchorMin = Vector2.zero;
        crosshairRect.anchorMax = Vector2.one;
        crosshairRect.offsetMin = Vector2.zero;
        crosshairRect.offsetMax = Vector2.zero;

        UI_Crosshair crosshair = crosshairObject.AddComponent<UI_Crosshair>();

        services.UI.RegisterAll(new List<UIBase> { crosshair });
        services.UI.Open<UI_Crosshair>();
    }

    private static UI_InteractionPrompt CreateInteractionPromptUI(AppServices services)
    {
        GameObject promptObject = services.Prefabs.Create(ePrefabId.INTERACTION_PROMPT);
        UI_InteractionPrompt promptUI = promptObject.GetComponent<UI_InteractionPrompt>();
        if (promptUI == null)
        {
            throw new InvalidOperationException(
                "INTERACTION_PROMPT 프리팹에 UI_InteractionPrompt 컴포넌트가 없습니다.");
        }

        services.UI.RegisterAll(new List<UIBase> { promptUI });
        services.UI.Open<UI_InteractionPrompt>();
        return promptUI;
    }

    /// <summary>무기 쿨타임 HUD를 등록/오픈합니다. 상호작용 프롬프트와 같은 Fixed 레이어라
    /// 절차도 같습니다 — 등록 후 계속 열려 있고, 무기를 안 들었을 때는 HUD 자신이 내부
    /// 표시만 끕니다.</summary>
    private static void CreateWeaponCooldownUI(AppServices services)
    {
        GameObject cooldownObject = services.Prefabs.Create(ePrefabId.WEAPON_COOLDOWN);
        UI_WeaponCooldown cooldownUI = cooldownObject.GetComponent<UI_WeaponCooldown>();
        if (cooldownUI == null)
        {
            throw new InvalidOperationException(
                "WEAPON_COOLDOWN 프리팹에 UI_WeaponCooldown 컴포넌트가 없습니다.");
        }

        services.UI.RegisterAll(new List<UIBase> { cooldownUI });
        services.UI.Open<UI_WeaponCooldown>();
    }

    private static void CreateGroundIfMissing(float groundSize)
    {
        if (Physics.Raycast(
                new Vector3(0f, 2f, 0f),
                Vector3.down,
                5f,
                ~0,
                QueryTriggerInteraction.Ignore))
        {
            return;
        }

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "DevelopmentGround";
        ground.transform.position = new Vector3(0f, -0.5f, 0f);
        // Drawing 마을(오두막 반경 42m)까지 덮도록 30x30에서 확장 — 원래 30x30은 좁아서
        // 마을이 바닥 밖 허공에 뜨는 문제가 있었다.
        ground.transform.localScale = new Vector3(groundSize, 1f, groundSize);

        Renderer groundRenderer = ground.GetComponent<Renderer>();
        groundRenderer.sharedMaterial = BuildGroundMaterial();
    }

    /// <summary>맵이 기본 회색 프리미티브 재질 그대로라 밋밋하다는 피드백 — 잔디 톤으로
    /// 바꾼다. 이 Ground는 프리팹으로 저장되지 않고 씬에 직접 생성/유지되는 인스턴스라
    /// (DrawingSliceBootstrap.RuntimeMaterial과 같은 이유로) 런타임 new Material로 충분함 —
    /// 문제가 되는 건 프리팹 저장 시 유실되는 경우뿐.</summary>
    private static Material BuildGroundMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material material = new Material(shader) { name = "Env_Ground_Runtime" };
        material.SetColor("_BaseColor", new Color(0.35f, 0.52f, 0.27f));
        return material;
    }
}
