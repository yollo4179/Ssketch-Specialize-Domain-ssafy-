using System;
using UnityEngine;

/// <summary>
/// 대기실에 넓은 자연 지형과 로컬/원격 캐릭터 이동 동기화를 붙입니다.
/// </summary>
/// <remarks>
/// <c>WaitingRoomScene</c>에는 EntryPoint · Light · Camera만 있으므로 실행 시점에 바닥,
/// Low Poly 숲·산 지형과 캐릭터를 조립합니다. 로컬 캐릭터는 직접 조종하고, 원격 캐릭터는
/// TCP Room 명단의 EntityId를 기준으로 <see cref="NetworkCharacterSpawner"/>가 동적으로
/// 생성합니다.
///
/// 조립 순서는 <c>MyWorldEntryPoint</c>를 본떴습니다 — <c>InGameEntryPoint</c>를 복사하면
/// Drawing·Combat·Map·Weather 부트스트랩이 통째로 딸려옵니다.
///
/// 클래스명은 기존 개발용 도구와의 호환 때문에 유지하지만 정상 WaitingRoom과 빌드에서도
/// 사용합니다. 프로젝트 에셋 자동 검색만 Unity Editor에서 사용할 수 있습니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class DevWaitingRoomStage : MonoBehaviour
{
    [SerializeField] private ePrefabId _characterPrefab = ePrefabId.LOCAL_PLAYER;
    [SerializeField] private PlayerInputConfig _inputConfig;
    [SerializeField] private PlayerMovementConfig _movementConfig;
    [SerializeField] private PlayerAnimationConfig _animationConfig;
    [SerializeField] private PlayerNetworkConfig _networkConfig;
    [SerializeField] private MapLayoutConfig _mapLayoutConfig;

    private PlayerNetworkConfig _fallbackNetworkConfig;
    private MapLayoutConfig _fallbackMapLayout;
    private GameObject _ground;
    private Material _groundMaterial;
    private GameObject _localPlayer;
    // 폐기된 3003/3004 구현을 아래에 주석으로 보존하는 동안 참조부도 컴파일되게 둡니다.
    // 명시적 null 초기화는 의도적인 비활성 상태임을 나타내고 CS0649 경고를 막습니다.
    private NetworkCharacterSpawner _spawner = null;
    private LocalCharacterStateReporter _reporter = null;
    private IRoomInteractionService _interaction;

    /// <summary>설정 에셋이 없어도 뜨도록 코드 기본값으로 만든 인스턴스를 씁니다.</summary>
    private PlayerNetworkConfig NetworkConfig
    {
        get
        {
            if (_networkConfig != null) return _networkConfig;
            if (_fallbackNetworkConfig == null)
                _fallbackNetworkConfig = PlayerNetworkConfig.CreateDefault();
            return _fallbackNetworkConfig;
        }
    }

    /// <summary>대기실 씬에 이 무대를 붙입니다. 이미 있으면 아무것도 하지 않습니다.</summary>
    public static DevWaitingRoomStage EnsureBuilt(
        PlayerInputConfig inputConfig,
        PlayerMovementConfig movementConfig,
        PlayerAnimationConfig animationConfig,
        PlayerNetworkConfig networkConfig = null,
        ePrefabId characterPrefab = ePrefabId.LOCAL_PLAYER,
        MapLayoutConfig mapLayoutConfig = null)
    {
        DevWaitingRoomStage existing = FindFirstObjectByType<DevWaitingRoomStage>();
        if (existing != null) return existing;

        GameObject host = new GameObject("@DevWaitingRoomStage");
        DevWaitingRoomStage stage = host.AddComponent<DevWaitingRoomStage>();
        stage._inputConfig = inputConfig;
        stage._movementConfig = movementConfig;
        stage._animationConfig = animationConfig;
        stage._networkConfig = networkConfig;
        stage._characterPrefab = characterPrefab;
        stage._mapLayoutConfig = mapLayoutConfig;
        return stage;
    }

    /// <summary>
    /// 프로젝트에 있는 Player 설정 에셋을 찾아 무대를 세웁니다.
    /// </summary>
    /// <remarks>
    /// 설정은 씬이 인스펙터로 물고 있는 ScriptableObject라 코드에서 참조할 길이 없습니다.
    /// 에디터에서는 AssetDatabase로 찾아 씁니다. 빌드에서는 찾을 수 없으므로 무대가 서지
    /// 않고, 그때는 정식 대기실이 자기 설정으로 세우면 됩니다.
    /// </remarks>
    public static DevWaitingRoomStage EnsureBuiltFromProjectAssets()
    {
#if UNITY_EDITOR
        PlayerInputConfig input = FindFirstAsset<PlayerInputConfig>();
        PlayerMovementConfig movement = FindFirstAsset<PlayerMovementConfig>();
        PlayerAnimationConfig animation = FindFirstAsset<PlayerAnimationConfig>();
        MapLayoutConfig mapLayout = FindFirstAsset<MapLayoutConfig>();

        if (input == null || movement == null || animation == null)
        {
            Debug.LogError(
                "[DevStage] Player 설정 에셋을 찾지 못했습니다 " +
                $"(input={input != null}, movement={movement != null}, animation={animation != null}).");
            return null;
        }

        return EnsureBuilt(
            input,
            movement,
            animation,
            FindFirstAsset<PlayerNetworkConfig>(),
            ePrefabId.LOCAL_PLAYER,
            mapLayout);
#else
        Debug.LogWarning("[DevStage] 빌드에서는 설정 에셋을 찾을 수 없어 무대를 세우지 않습니다.");
        return null;
#endif
    }

#if UNITY_EDITOR
    private static TAsset FindFirstAsset<TAsset>() where TAsset : ScriptableObject
    {
        string[] guids = UnityEditor.AssetDatabase.FindAssets($"t:{typeof(TAsset).Name}");
        if (guids.Length == 0) return null;
        return UnityEditor.AssetDatabase.LoadAssetAtPath<TAsset>(
            UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]));
    }
#endif

    private void Start()
    {
        try
        {
            AppServices services = GameInstance.Instance.Services;
            if (services == null)
            {
                Debug.LogError("[DevStage] GameInstance가 초기화되지 않았습니다.");
                return;
            }

            if (_inputConfig == null || _movementConfig == null || _animationConfig == null)
            {
                Debug.LogError("[DevStage] Player 설정 에셋이 연결되지 않아 무대를 세울 수 없습니다.");
                return;
            }

            MapLayoutConfig mapLayout = ResolveMapLayout();
            CreateGroundIfMissing(mapLayout.GroundSize);
            BuildEnvironment(services, mapLayout);
            BuildLocalPlayer(services);
            AttachNetworking(services);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    private void OnDestroy()
    {
        if (_interaction != null) _interaction.Confirmed -= OnInteractionConfirmed;
        if (_localPlayer != null) Destroy(_localPlayer);
        if (_ground != null) Destroy(_ground);
        if (_groundMaterial != null) Destroy(_groundMaterial);
        if (_fallbackNetworkConfig != null) Destroy(_fallbackNetworkConfig);
        if (_fallbackMapLayout != null) Destroy(_fallbackMapLayout);
    }

    // ------------------------------------------------------------------ 무대

    private void BuildLocalPlayer(AppServices services)
    {
        Camera playerCamera = Camera.main;
        if (playerCamera == null)
        {
            Debug.LogError("[DevStage] 씬에 MainCamera가 없습니다.");
            return;
        }

        _localPlayer = services.Prefabs.Create(_characterPrefab);
        _localPlayer.name = "LocalPlayer_WaitingRoom";
        _localPlayer.transform.SetPositionAndRotation(
            new Vector3(0f, 0.1f, -5f), Quaternion.identity);

        CharacterController controller = _localPlayer.GetComponent<CharacterController>();
        CharacterRig rig = _localPlayer.GetComponent<CharacterRig>();
        rig.ValidateConfiguration();

        Animator animator = rig.Animator;
        animator.applyRootMotion = false;

        PlayerAnimatorDriver animatorDriver = _localPlayer.GetComponent<PlayerAnimatorDriver>();
        animatorDriver.Configure(animator, _animationConfig);

        PlayerInputReader inputReader = _localPlayer.GetComponent<PlayerInputReader>();
        inputReader.Configure(services.Input, _inputConfig);

        CharacterMotor motor = _localPlayer.GetComponent<CharacterMotor>();
        motor.Configure(controller, rig.VisualRoot, playerCamera.transform, _movementConfig);

        LocalFirstPersonVisibility visibility =
            _localPlayer.GetComponent<LocalFirstPersonVisibility>();
        visibility.Configure(rig.VisualRoot);

        OfflinePlayerController playerController =
            _localPlayer.GetComponent<OfflinePlayerController>();
        playerController.Configure(inputReader, motor, animatorDriver, _animationConfig);

        Transform cameraTarget = _localPlayer.transform.Find("CameraTarget");
        if (cameraTarget != null)
        {
            PlayerCameraController cameraController =
                playerCamera.GetComponent<PlayerCameraController>();
            if (cameraController == null)
                cameraController = playerCamera.gameObject.AddComponent<PlayerCameraController>();
            cameraController.Configure(playerCamera, cameraTarget, visibility);
        }

        // INACTIVE: 3003 좌표 업로드는 호스트 권위 3101 입력 경로로 대체됐습니다.
        // MessageRegistry에서도 3003 codec을 제거했으므로 아래 부품을 다시 붙이면
        // "Unregistered message type: UpdateCharacterStateRequest"가 발생합니다.
        // 대기실 캐릭터 이동을 다시 동기화하려면 좌표 업로드를 살리지 말고, 대기실에서도
        // 9103/9105 협상 뒤 3101~3104 호스트 권위 경로를 시작해야 합니다.
        // _reporter = _localPlayer.AddComponent<LocalCharacterStateReporter>();
        // _reporter.Configure(
        //     services.PlayerMovement, controller, rig.VisualRoot, _movementConfig, inputReader);
    }

    /// <summary>
    /// 정식 대기실이 생기면 이 메서드의 내용만 옮기면 됩니다.
    /// </summary>
    private void AttachNetworking(AppServices services)
    {
        // INACTIVE: 이 spawner는 폐기된 3004 좌표 snapshot만 소비합니다. 3003 송신기와
        // 짝으로 비활성화하며, 구현 코드는 이전 대기실 동기화 참고용으로 보존합니다.
        // _spawner = gameObject.AddComponent<NetworkCharacterSpawner>();
        // _spawner.Configure(
        //     services.PlayerMovement,
        //     services.EntityIds,
        //     services.Prefabs,
        //     NetworkEntityPrefabCatalog.ForCharacters(_characterPrefab),
        //     NetworkConfig,
        //     _animationConfig);

        _interaction = services.Interaction;
        _interaction.Confirmed += OnInteractionConfirmed;
    }

    /// <summary>
    /// 서버가 확정한 상호작용을 연출로 옮깁니다.
    /// </summary>
    /// <remarks>
    /// 정책 A입니다 — 내가 한 동작도 요청 시점이 아니라 여기서 시작합니다. 그래야 거절된
    /// 동작이 내 화면에서만 재생되는 일이 없습니다. 남의 동작은 이 시점에 이미 UDP
    /// ActionState로 흐르고 있어 <c>RemoteAnimatorDriver</c>가 알아서 재생합니다.
    /// </remarks>
    private void OnInteractionConfirmed(RoomInteraction interaction)
    {
        if (interaction.IsLocalActor && _reporter != null)
            _reporter.PlayAction(interaction.Action);

        if (interaction.IsLocalTarget)
            Debug.Log($"[DevStage] {interaction.ActorPlayerIdentifier}가 나에게 {interaction.Action}");
    }

    // ---------------------------------------------------------------- 상호작용 입력

    private void Update()
    {
        if (_spawner == null || _localPlayer == null) return;

        UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard == null || !keyboard.gKey.wasPressedThisFrame) return;

        OnlineCharacter target = RoomInteractionTargeting.FindNearest(
            _spawner, _localPlayer.transform.position, _localPlayer.transform.forward);
        if (target == null)
        {
            Debug.Log("[DevStage] 근처에 상호작용할 사람이 없습니다.");
            return;
        }

        RequestGreeting(target.PlayerIdentifier);
    }

    private async void RequestGreeting(ulong targetPlayerIdentifier)
    {
        try
        {
            AppServices services = GameInstance.Instance.Services;
            InteractionResult result = await services.Interaction.RequestAsync(
                InteractionTargetKind.Player, targetPlayerIdentifier,
                CharacterActionState.Emote, services.ProjectConfig.RequestTimeout,
                destroyCancellationToken);

            if (!result.IsSuccess)
                Debug.LogWarning($"[DevStage] 상호작용 거절: {result.Result}");
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { Debug.LogException(exception); }
    }

    /// <summary>모든 참가자에게 같은 숲과 산이 보이도록 고정 난수로 장식 에셋을 배치합니다.</summary>
    /// <remarks>
    /// 시드를 방마다 다르게 하려고 RoomId를 씁니다. 게임 시작 전이라 서버가 주는
    /// <see cref="GameStartInfo.RandomSeed"/>는 아직 없지만, RoomId는 모든 참가자가
    /// 같은 값을 알고 있어 같은 목적에 쓸 수 있습니다.
    /// </remarks>
    private static void BuildEnvironment(AppServices services, MapLayoutConfig mapLayout)
    {
        RoomSnapshot room = services.Room?.Current;
        WorldSeed.Bind(room != null ? unchecked((uint)room.RoomId) : 0u);

        WorldSeed.Run(WorldSeed.WaitingRoomDressing,
            () => MapDressingBootstrap.EnsureBuilt(services.Prefabs, mapLayout));
    }

    private MapLayoutConfig ResolveMapLayout()
    {
        if (_mapLayoutConfig != null) return _mapLayoutConfig;

        if (_fallbackMapLayout == null)
        {
            _fallbackMapLayout = ScriptableObject.CreateInstance<MapLayoutConfig>();
            _fallbackMapLayout.name = "WaitingRoom MapLayoutConfig (기본값)";
        }

        return _fallbackMapLayout;
    }

    private void CreateGroundIfMissing(float groundSize)
    {
        if (Physics.Raycast(new Vector3(0f, 2f, 0f), Vector3.down, 5f, ~0,
                QueryTriggerInteraction.Ignore))
            return;

        _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _ground.name = "DevWaitingRoomGround";
        _ground.transform.position = new Vector3(0f, -0.5f, 0f);
        _ground.transform.localScale = new Vector3(groundSize, 1f, groundSize);

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        _groundMaterial = new Material(shader) { name = "WaitingRoom_Grass_Runtime" };
        _groundMaterial.SetColor("_BaseColor", new Color(0.35f, 0.52f, 0.27f));
        _ground.GetComponent<Renderer>().sharedMaterial = _groundMaterial;
    }
}
