using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 대기실에 넓은 자연 지형과 입력 기반 호스트 권위 캐릭터 동기화를 붙입니다.
/// </summary>
/// <remarks>
/// <c>WaitingRoomScene</c>에는 EntryPoint · Light · Camera만 있으므로 실행 시점에 바닥,
/// Low Poly 숲·산 지형과 캐릭터를 조립합니다. 로컬 캐릭터는 직접 조종하고, 원격 캐릭터는
/// TCP Room 명단의 EntityId를 기준으로 <see cref="HostAuthorityCharacterSpawner"/>와
/// <see cref="HostAuthorityWorldBridge"/>가 동적으로 생성합니다.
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
    [Tooltip("대기실로 쓰는 개울 숲 배치표입니다. 검증된 대기방 프리팹을 물고 있습니다.")]
    [SerializeField] private WillowCreekLayout _creekLayout;
    [Tooltip("방 스킨 번호를 캐릭터로 옥기는 표입니다. 없으면 위의 기본 캐릭터 하나로 세웁니다.")]
    [SerializeField] private CharacterSkinCatalog _skinCatalog;
    [Tooltip("화판·거울이 설 두 링의 반지름과 거울이 맡을 캐릭터 목록입니다. "
        + "비워 두면 WaitingYardConfig 기본값을 씁니다 — 인게임도 같은 방식입니다.")]
    [SerializeField] private WaitingYardConfig _waitingYardConfig;
    private bool _readyPadUseAutomaticPlacement = true;
    private Vector3 _readyPadLocalPosition;
    private float _readyPadYaw;
    private bool _readyPadSnapToTerrain = true;

    /// <summary>개울가 스폰 자리를 고를 때 쓰는 기준입니다. 실측으로 정했습니다 —
    /// 물 표면은 y=-1.2 평면이고 복귀 평지의 지면은 y=0 입니다.</summary>
    private const float CreekSpawnSlopeLimit = 25f;
    private const float CreekSpawnHeightBand = 0.6f;
    private const int CreekSpawnAngles = 12;
    private const int CreekSpawnSlots = 8;
    private const float ProbeHeight = 8f;

    /// <summary>캐릭터가 들어갈 틈을 볼 때 쓰는 부피입니다. UnityChan CC(반지름 0.3 ·
    /// 높이 1.65)보다 조금 크게 잡아 나뭇가지에 끼는 자리를 걸러냅니다.</summary>
    private const float CharacterRadius = 0.35f;
    private const float CharacterHeight = 1.7f;

    private static readonly float[] CreekSpawnRings = { 2f, 3f, 4f, 5f, 6f, 7f };

    private PlayerNetworkConfig _fallbackNetworkConfig;
    private MapLayoutConfig _fallbackMapLayout;
    private GameObject _ground;
    private GameObject _environmentRoot;
    private Vector3[] _creekSpawnPoints;
    private RoomCharacterResolver _characters;
    private Material _groundMaterial;
    private GameObject _localPlayer;
    private HostAuthorityCharacterSpawner _hostSpawner;
    private HostAuthorityWorldBridge _hostWorldBridge;
    private IRoomInteractionService _interaction;
    private Func<int, bool> _requestSkinStep;
    private Func<Key, eKeyState> _getKeyState;
    private UI_InteractionPrompt _skinChangePrompt;
    private Func<bool> _requestGameStart;
    private Func<Key, eKeyState> _startPadGetKeyState;
    private UI_InteractionPrompt _startPadPrompt;
    private bool _skinPadUseAutomaticPlacement = true;
    private Vector3 _skinPadLocalPosition = new(3.33f, .6f, 11.32f);
    private float _skinPadYaw;
    private bool _skinPadSnapToTerrain = true;
    private Func<bool> _requestRoomLeave;
    private Func<Key, eKeyState> _leavePadGetKeyState;
    private UI_InteractionPrompt _leavePadPrompt;
    private bool _leavePadUseAutomaticPlacement = true;
    private Vector3 _leavePadLocalPosition = new(-12f, .6f, 6.75f);
    private float _leavePadYaw;
    private bool _leavePadSnapToTerrain = true;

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
        MapLayoutConfig mapLayoutConfig = null,
        WillowCreekLayout creekLayout = null,
        CharacterSkinCatalog skinCatalog = null,
        WaitingYardConfig waitingYardConfig = null,
        bool readyPadUseAutomaticPlacement = true,
        Vector3 readyPadLocalPosition = default,
        float readyPadYaw = 0f,
        bool readyPadSnapToTerrain = true)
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
        stage._creekLayout = creekLayout;
        stage._skinCatalog = skinCatalog;
        stage._waitingYardConfig = waitingYardConfig;
        stage._readyPadUseAutomaticPlacement = readyPadUseAutomaticPlacement;
        stage._readyPadLocalPosition = readyPadLocalPosition;
        stage._readyPadYaw = readyPadYaw;
        stage._readyPadSnapToTerrain = readyPadSnapToTerrain;
        return stage;
    }

    /// <summary>
    /// WaitingRoom UI의 기존 스킨 좌/우 동작과 월드 발판을 연결합니다.
    /// 무대 Start 전후 어느 시점에 호출해도 로컬 플레이어가 준비되는 즉시 생성됩니다.
    /// </summary>
    public void ConfigureSkinChangePad(
        Func<int, bool> requestSkinStep,
        Func<Key, eKeyState> getKeyState,
        UI_InteractionPrompt prompt,
        bool useAutomaticPlacement,
        Vector3 localPosition,
        float localYaw,
        bool snapToTerrain)
    {
        _requestSkinStep = requestSkinStep ?? throw new ArgumentNullException(nameof(requestSkinStep));
        _getKeyState = getKeyState ?? throw new ArgumentNullException(nameof(getKeyState));
        _skinChangePrompt = prompt;
        _skinPadUseAutomaticPlacement = useAutomaticPlacement;
        _skinPadLocalPosition = localPosition;
        _skinPadYaw = localYaw;
        _skinPadSnapToTerrain = snapToTerrain;
        BuildSkinChangePadIfReady();
    }

    public void ConfigureStartPad(
        Func<bool> requestGameStart,
        Func<Key, eKeyState> getKeyState,
        UI_InteractionPrompt prompt)
    {
        _requestGameStart = requestGameStart ?? throw new ArgumentNullException(nameof(requestGameStart));
        _startPadGetKeyState = getKeyState ?? throw new ArgumentNullException(nameof(getKeyState));
        _startPadPrompt = prompt;
        BuildReadyOrStartPadIfReady();
    }

    public void ConfigureRoomLeavePad(
        Func<bool> requestRoomLeave,
        Func<Key, eKeyState> getKeyState,
        UI_InteractionPrompt prompt,
        bool useAutomaticPlacement,
        Vector3 localPosition,
        float localYaw,
        bool snapToTerrain)
    {
        _requestRoomLeave = requestRoomLeave ?? throw new ArgumentNullException(nameof(requestRoomLeave));
        _leavePadGetKeyState = getKeyState ?? throw new ArgumentNullException(nameof(getKeyState));
        _leavePadPrompt = prompt;
        _leavePadUseAutomaticPlacement = useAutomaticPlacement;
        _leavePadLocalPosition = localPosition;
        _leavePadYaw = localYaw;
        _leavePadSnapToTerrain = snapToTerrain;
        BuildRoomLeavePadIfReady();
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
        WillowCreekLayout creek = FindFirstAsset<WillowCreekLayout>();
        CharacterSkinCatalog skins = FindFirstAsset<CharacterSkinCatalog>();

        if (input == null || movement == null || animation == null)
        {
            LogPrinter.LogError(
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
            mapLayout,
            creek,
            skins);
#else
        LogPrinter.LogWarning("[DevStage] 빌드에서는 설정 에셋을 찾을 수 없어 무대를 세우지 않습니다.");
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
                LogPrinter.LogError("[DevStage] GameInstance가 초기화되지 않았습니다.");
                return;
            }

            if (_inputConfig == null || _movementConfig == null || _animationConfig == null)
            {
                LogPrinter.LogError("[DevStage] Player 설정 에셋이 연결되지 않아 무대를 세울 수 없습니다.");
                return;
            }

            // 로컬 · 권위 actor · 원격 표시가 같은 표를 보게 합니다.
            _characters = new RoomCharacterResolver(services.Room, _skinCatalog, _characterPrefab);

            MapLayoutConfig mapLayout = ResolveMapLayout();
            // 개울 지형을 먼저 세웁니다. 큐브 바닥을 먼저 깔면 개울과 비탈을 뚫고 올라와
            // 평평한 판이 위에 덮입니다.
            _environmentRoot = BuildEnvironment(services, mapLayout);
            if (_environmentRoot == null) CreateGroundIfMissing(mapLayout.GroundSize);
            BuildLocalPlayer(services);
            if (_environmentRoot != null && _localPlayer != null)
            {
                BuildReadyOrStartPadIfReady();
                BuildSkinChangePadIfReady();
                BuildRoomLeavePadIfReady();
            }
            AttachNetworking(services);

            // 자기 외형은 아무도 갈아끼워 주지 않습니다. 원격 캐릭터는 스포너가
            // ShouldReplace 로 다시 세우지만, 자기 캐릭터는 이 무대가 소유하고 카메라·
            // 입력·손 부착점이 물려 있어 통째로 다시 만들 수 없습니다. 그래서 명단을
            // 직접 보고 외형만 갈아입습니다.
            if (services.Room != null) services.Room.Changed += OnRoomChangedForLocalSkin;
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
        }
    }

    private void BuildReadyOrStartPadIfReady()
    {
        if (_environmentRoot == null || _localPlayer == null) return;

        AppServices services = GameInstance.Instance.Services;
        WaitingRoomReadyPadBootstrap.EnsureBuilt(
            services.Prefabs,
            _environmentRoot,
            _localPlayer.transform,
            services.Room,
            services.UserSession,
            services.ProjectConfig.RequestTimeout,
            _readyPadUseAutomaticPlacement,
            _readyPadLocalPosition,
            _readyPadYaw,
            _readyPadSnapToTerrain,
            _requestGameStart,
            _startPadGetKeyState,
            _startPadPrompt);
    }

    private void BuildSkinChangePadIfReady()
    {
        if (_environmentRoot == null || _localPlayer == null ||
            _requestSkinStep == null || _getKeyState == null)
            return;

        AppServices services = GameInstance.Instance.Services;
        WaitingRoomSkinChangePadBootstrap.EnsureBuilt(
            services.Prefabs,
            _environmentRoot,
            _localPlayer.transform,
            _requestSkinStep,
            _getKeyState,
            _skinChangePrompt,
            _skinPadUseAutomaticPlacement,
            _skinPadLocalPosition,
            _skinPadYaw,
            _skinPadSnapToTerrain);
    }

    private void BuildRoomLeavePadIfReady()
    {
        if (_environmentRoot == null || _localPlayer == null ||
            _requestRoomLeave == null || _leavePadGetKeyState == null)
            return;

        AppServices services = GameInstance.Instance.Services;
        WaitingRoomLeavePadBootstrap.EnsureBuilt(
            services.Prefabs,
            _environmentRoot,
            _localPlayer.transform,
            _requestRoomLeave,
            _leavePadGetKeyState,
            _leavePadPrompt,
            _leavePadUseAutomaticPlacement,
            _leavePadLocalPosition,
            _leavePadYaw,
            _leavePadSnapToTerrain);
    }

    /// <summary>
    /// 방 명단의 내 스킨이 바뀌었으면 자기 외형을 갈아입습니다.
    /// </summary>
    /// <remarks>
    /// 스킨 패드(Q/E)로 바꾸면 <see cref="IRoomService.ChangeSkinAsync"/>가 명단의
    /// SkinId 만 갱신하고 화면은 건드리지 않습니다. 그래서 예전에는 <b>남의 화면에서만</b>
    /// 바뀌고 자기 화면은 예전 모습 그대로였습니다.
    ///
    /// 마당의 거울과 <b>같은 절차</b>(<see cref="CharacterSkinSwapper"/>)를 씁니다 —
    /// 나눠 두면 한쪽만 고쳐져 입구에 따라 동작이 달라집니다.
    /// </remarks>
    private void OnRoomChangedForLocalSkin(RoomSnapshot room, RoomChange change)
    {
        if (_localPlayer == null || _characters == null) return;

        AppServices services = GameInstance.Instance?.Services;
        if (services == null) return;

        // 이미 입고 있으면 TrySwapVisual 이 그냥 돌아갑니다. 명단 변경은 준비 상태나
        // 입·퇴장으로도 오므로, 그 판단을 여기서 또 하지 않습니다.
        CharacterSkinSwapper.TrySwapVisual(
            _localPlayer,
            _characters.ForPlayer(services.UserSession.PlayerId),
            services.Prefabs,
            _animationConfig,
            _movementConfig,
            this);
    }

    private void OnDestroy()
    {
        AppServices services = GameInstance.Instance?.Services;
        if (services?.Room != null) services.Room.Changed -= OnRoomChangedForLocalSkin;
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
            LogPrinter.LogError("[DevStage] 씬에 MainCamera가 없습니다.");
            return;
        }

        ePrefabId skin = _characters.ForPlayer(services.UserSession.PlayerId);
        _localPlayer = services.Prefabs.Create(skin);

        // 처음 입은 외형을 캐릭터에 적어 둡니다. 적지 않으면 첫 명단 갱신에서 이미 입고
        // 있는 외형을 한 번 더 갈아입습니다.
        CharacterSkinSwapper.MarkApplied(_localPlayer, skin);
        _localPlayer.name = "LocalPlayer_WaitingRoom";
        _localPlayer.transform.SetPositionAndRotation(
            ResolveLocalRoomSpawnPoint(services), Quaternion.identity);

        CharacterController controller = _localPlayer.GetComponent<CharacterController>();
        CharacterRig rig = _localPlayer.GetComponent<CharacterRig>();
        rig.ValidateConfiguration();

        Animator animator = rig.Animator;
        animator.applyRootMotion = false;
        // 1인칭에서 로컬 Renderer를 숨겨도 뼈와 상태 전이가 계속 진행돼야 합니다.
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        PlayerAnimatorDriver animatorDriver = _localPlayer.GetComponent<PlayerAnimatorDriver>();
        animatorDriver.Configure(animator, _animationConfig);

        PlayerInputReader inputReader = _localPlayer.GetComponent<PlayerInputReader>();
        inputReader.Configure(services.Input, _inputConfig, services.Settings);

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

            SettingsValues.GameplayValues userCamera = services.Settings.Current.gameplay;
            cameraController.ApplyUserSettings(
                SettingsService.MapMouseSensitivity(userCamera.mouseSens),
                userCamera.fov);
        }

        // INACTIVE: 3003 좌표 업로드는 호스트 권위 2000 입력 경로로 대체됐습니다.
        // MessageRegistry에서도 3003 codec을 제거했으므로 아래 부품을 다시 붙이면
        // "Unregistered message type: UpdateCharacterStateRequest"가 발생합니다.
        // 실제 대기실 동기화는 AttachNetworking에서 2502/2600 뒤 2000~2003 호스트
        // 권위 경로로 붙입니다. 아래 코드는 구형 규격 참고용으로만 남겨 둡니다.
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

        if (_localPlayer == null) return;

        Camera playerCamera = Camera.main;
        CharacterController controller = _localPlayer.GetComponent<CharacterController>();
        CharacterRig rig = _localPlayer.GetComponent<CharacterRig>();
        CharacterMotor motor = _localPlayer.GetComponent<CharacterMotor>();
        PlayerAnimatorDriver animator = _localPlayer.GetComponent<PlayerAnimatorDriver>();
        PlayerInputReader input = _localPlayer.GetComponent<PlayerInputReader>();
        OfflinePlayerController offline = _localPlayer.GetComponent<OfflinePlayerController>();
        if (playerCamera == null || controller == null || rig == null || motor == null ||
            animator == null || input == null || offline == null)
        {
            LogPrinter.LogError("[WaitingRoom] 호스트 권위 이동에 필요한 캐릭터 부품이 없습니다.");
            return;
        }

        // 2000 입력을 보내고, 게스트는 2003 확정 위치로 로컬 예측을 재조정합니다.
        // 호스트 자신의 입력은 권위 Runner에 즉시 넣고 같은 2000도 서버에 보냅니다.
        // 돌아온 2001는 tick 중복 제거되므로 물리는 여전히 Runner 한 곳에서만 처리됩니다.
        HostAuthorityLocalCharacter local =
            _localPlayer.GetComponent<HostAuthorityLocalCharacter>();
        if (local == null) local = _localPlayer.AddComponent<HostAuthorityLocalCharacter>();
        local.Configure(
            services.HostSession,
            services.PlayerInput,
            services.WorldSnapshots,
            controller,
            rig.VisualRoot,
            playerCamera.transform,
            _movementConfig,
            animator,
            input,
            () => _hostWorldBridge != null && _hostWorldBridge.IsLocalAuthorityHost,
            offline);

        _hostSpawner = gameObject.AddComponent<HostAuthorityCharacterSpawner>();
        _hostSpawner.Configure(
            services.WorldSnapshots,
            services.HostSession,
            services.Prefabs,
            _characterPrefab,
            NetworkConfig,
            _animationConfig,
            RoomSpawnPoint,
            _characters);

        _hostWorldBridge = gameObject.AddComponent<HostAuthorityWorldBridge>();
        _hostWorldBridge.Configure(
            services.HostSession,
            services.UdpNetwork,
            services.WorldSnapshots,
            services.PlayerInput,
            services.UserSession,
            services.Room,
            services.EntityIds,
            services.Prefabs,
            _characterPrefab,
            _movementConfig,
            _animationConfig,
            _localPlayer,
            motor,
            _hostSpawner,
            RoomSpawnPoint,
            _characters);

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
        if (interaction.IsLocalTarget)
            LogPrinter.Log(LogTag.DevStage, $"[DevStage] {interaction.ActorPlayerIdentifier}가 나에게 {interaction.Action}");
    }

    // ---------------------------------------------------------------- 상호작용 입력

    private void Update()
    {
        if (_hostSpawner == null || _localPlayer == null) return;

        UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard == null || !keyboard.gKey.wasPressedThisFrame) return;

        if (!TryFindNearestRemotePlayer(out ulong targetPlayerIdentifier))
        {
            LogPrinter.Log(LogTag.DevStage, "[DevStage] 근처에 상호작용할 사람이 없습니다.");
            return;
        }

        RequestGreeting(targetPlayerIdentifier);
    }

    private bool TryFindNearestRemotePlayer(out ulong playerIdentifier)
    {
        playerIdentifier = 0;
        AppServices services = GameInstance.Instance?.Services;
        RoomSnapshot room = services?.Room?.Current;
        if (room == null) return false;

        const float maximumDistance = 3f;
        const float maximumAngle = 120f;
        float nearestSquared = maximumDistance * maximumDistance;
        float cosineLimit = Mathf.Cos(Mathf.Deg2Rad * maximumAngle * 0.5f);
        Vector3 origin = _localPlayer.transform.position;
        Vector3 flatForward = Vector3.ProjectOnPlane(
            _localPlayer.transform.forward, Vector3.up).normalized;

        for (int index = 0; index < room.Players.Count; index++)
        {
            RoomPlayer player = room.Players[index];
            if (services.UserSession.IsMe(player.Id) || player.EntityIdentifier == 0) continue;

            Transform candidate = null;
            if (_hostWorldBridge != null &&
                _hostWorldBridge.TryGetActorTransform(player.EntityIdentifier, out Transform actor))
            {
                candidate = actor;
            }
            else if (_hostSpawner.TryGet(
                player.EntityIdentifier, out HostAuthorityRemoteCharacter remote) &&
                remote != null && !remote.IsWaitingForFirstSnapshot)
            {
                candidate = remote.transform;
            }

            if (candidate == null) continue;
            Vector3 offset = candidate.position - origin;
            offset.y = 0f;
            float squared = offset.sqrMagnitude;
            if (squared > nearestSquared) continue;
            if (squared > 0.0001f && flatForward.sqrMagnitude > 0.0001f &&
                Vector3.Dot(flatForward, offset.normalized) < cosineLimit)
            {
                continue;
            }

            nearestSquared = squared;
            playerIdentifier = player.Id;
        }

        return playerIdentifier != 0;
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
                LogPrinter.LogWarning($"[DevStage] 상호작용 거절: {result.Result}");
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { LogPrinter.LogException(exception); }
    }

    /// <summary>모든 참가자에게 같은 숲과 산이 보이도록 고정 난수로 장식 에셋을 배치합니다.</summary>
    /// <remarks>
    /// 시드를 방마다 다르게 하려고 RoomId를 씁니다. 게임 시작 전이라 서버가 주는
    /// <see cref="GameStartInfo.RandomSeed"/>는 아직 없지만, RoomId는 모든 참가자가
    /// 같은 값을 알고 있어 같은 목적에 쓸 수 있습니다.
    /// </remarks>
    private GameObject BuildEnvironment(AppServices services, MapLayoutConfig mapLayout)
    {
        RoomSnapshot room = services.Room?.Current;
        WorldSeed.Bind(room != null ? unchecked((uint)room.RoomId) : 0u);

        // 개울 대기방은 사람이 배치한 풍경을 구워 둔 것이라 시드가 필요 없습니다. 모두가
        // 같은 프리팹을 세우므로 방마다 그림이 갈리지 않습니다.
        if (_creekLayout != null)
        {
            GameObject creek = WillowCreekBootstrap.EnsureBuilt(_creekLayout, Vector3.zero);
            if (creek != null)
            {
                // 지형만 옮기면 빈 숫입니다. 그림 화판과 스킨 거울은 이 숨에 따로 않혀야
                // 합니다 — 인게임의 개울 숨도 같은 Bootstrap 을 부릅니다
                // (InGameEntryPoint). 이걸 빼먹어 대기방에 화판·거울이 없었습니다.
                CreekForestLoungeBootstrap.EnsureBuilt(
                    services.Prefabs,
                    _waitingYardConfig,
                    _animationConfig,
                    _movementConfig,
                    creek,
                    _skinCatalog);

                return creek;
            }

            LogPrinter.LogWarning("[WaitingRoom] 개울 대기방을 세우지 못해 기존 장식으로 돌아갑니다.");
        }

        WorldSeed.Run(WorldSeed.WaitingRoomDressing,
            () => MapDressingBootstrap.EnsureBuilt(services.Prefabs, mapLayout));
        return null;
    }

    /// <summary>
    /// 이 대기실에서 참가자를 세울 자리입니다. 로컬 캐릭터·호스트 권위 actor·원격 표시용
    /// 캐릭터가 <b>같은 함수</b>를 써야 합니다. 한 곳만 개울을 피하면 나머지는 물 위에 섭니다.
    /// </summary>
    private Func<int, Vector3> RoomSpawnPoint => _environmentRoot != null
        ? CreekSpawnPoint
        : (Func<int, Vector3>)NetworkCharacterSpawner.DefaultSpawnPoint;

    /// <summary>
    /// 개울이 원점을 가로질러 흐르므로 원점 링(<see cref="NetworkCharacterSpawner.DefaultSpawnPoint"/>)에
    /// 세우면 물 위나 비탈에 섭니다. 추락 복귀가 쓰는 검증된 평지를 중심으로 자리를 찾습니다.
    /// </summary>
    private Vector3 CreekSpawnPoint(int slotIndex)
    {
        if (_creekSpawnPoints == null) _creekSpawnPoints = BuildCreekSpawnPoints();
        if (_creekSpawnPoints.Length == 0)
            return SnapToGround(_environmentRoot.transform.TransformPoint(CreekSpawnCenterLocal()));

        return _creekSpawnPoints[Mathf.Abs(slotIndex) % _creekSpawnPoints.Length];
    }

    /// <summary>
    /// 복귀 평지를 중심으로 바깥으로 훑어 설 만한 자리를 모읍니다.
    /// </summary>
    /// <remarks>
    /// 반경 2.5m 고정 링을 그대로 쓰면 네 자리 중 둘이 33도 개울 둑과 66도 바위 더미 위에
    /// 떨어집니다. 그래서 네 가지를 함께 봅니다 — 나무·바위가 아닌 <b>지형</b> 위인지,
    /// 경사가 완만한지, 캐릭터가 들어갈 틈이 있는지, 개울 바닥으로 내려가지 않았는지.
    ///
    /// 무작위가 아니라 링과 각도를 <b>정해진 순서</b>로 훑습니다. 참가자마다 같은 표가 나와야
    /// 슬롯 번호만으로 서로 겹치지 않게 설 수 있습니다.
    /// </remarks>
    private Vector3[] BuildCreekSpawnPoints()
    {
        Transform root = _environmentRoot.transform;
        Vector3 anchor = SnapToGround(root.TransformPoint(CreekSpawnCenterLocal()));
        Vector3 anchorLocal = root.InverseTransformPoint(anchor);
        var points = new List<Vector3>(CreekSpawnSlots);

        for (int ring = 0; ring < CreekSpawnRings.Length && points.Count < CreekSpawnSlots; ring++)
        {
            for (int step = 0; step < CreekSpawnAngles && points.Count < CreekSpawnSlots; step++)
            {
                float angle = Mathf.PI * 2f * step / CreekSpawnAngles;
                Vector3 local = anchorLocal + new Vector3(
                    Mathf.Cos(angle) * CreekSpawnRings[ring], 0f,
                    Mathf.Sin(angle) * CreekSpawnRings[ring]);

                if (TryResolveStandingPoint(root.TransformPoint(local), anchor.y, out Vector3 standing))
                    points.Add(standing);
            }
        }

        if (points.Count == 0)
            LogPrinter.LogWarning("[WaitingRoom] 개울가에서 설 만한 자리를 찾지 못해 복귀 지점에 겹쳐 세웁니다.");

        return points.ToArray();
    }

    /// <summary>
    /// 이 자리에 사람을 세워도 되는지 봅니다. 지면 높이까지 돌려줍니다.
    /// </summary>
    private static bool TryResolveStandingPoint(Vector3 probe, float anchorHeight, out Vector3 standing)
    {
        standing = default;
        if (!Physics.Raycast(probe + Vector3.up * ProbeHeight, Vector3.down,
                out RaycastHit hit, ProbeHeight * 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        // 나무·바위 위는 안 됩니다. 바위 더미 꼭대기(66도)에 세우면 미끄러져 내려옵니다.
        if (!(hit.collider is TerrainCollider)) return false;
        if (Vector3.Angle(hit.normal, Vector3.up) > CreekSpawnSlopeLimit) return false;

        // 개울은 지형에 파인 골입니다. 복귀 평지보다 눈에 띄게 낮으면 물길 안입니다.
        if (Mathf.Abs(hit.point.y - anchorHeight) > CreekSpawnHeightBand) return false;

        // 덤불이나 나무 줄기 속에 끼어 들어가지 않도록 캐릭터 부피만큼 비었는지 봅니다.
        Vector3 bottom = hit.point + Vector3.up * (CharacterRadius + 0.05f);
        Vector3 top = hit.point + Vector3.up * (CharacterHeight - CharacterRadius);
        if (Physics.CheckCapsule(bottom, top, CharacterRadius, ~0, QueryTriggerInteraction.Ignore))
            return false;

        standing = hit.point;
        return true;
    }

    private Vector3 CreekSpawnCenterLocal()
    {
        FallRecoveryZone zone = _environmentRoot.GetComponent<FallRecoveryZone>();
        if (zone != null && zone.TryGetReturnLocalPosition(out Vector3 local)) return local;

        LogPrinter.LogWarning("[WaitingRoom] 개울 복귀 지점을 찾지 못해 지형 중앙에 세웁니다.");
        return Vector3.zero;
    }

    private static Vector3 SnapToGround(Vector3 point)
    {
        return Physics.Raycast(point + Vector3.up * 8f, Vector3.down,
            out RaycastHit hit, 24f, ~0, QueryTriggerInteraction.Ignore)
            ? hit.point
            : point;
    }

    private Vector3 ResolveLocalRoomSpawnPoint(AppServices services)
    {
        RoomSnapshot room = services?.Room?.Current;
        if (room == null) return RoomSpawnPoint(0);

        for (int index = 0; index < room.Players.Count; index++)
        {
            if (services.UserSession.IsMe(room.Players[index].Id))
                return RoomSpawnPoint(index);
        }

        LogPrinter.LogWarning("[WaitingRoom] 방 명단에서 로컬 플레이어를 찾지 못했습니다.");
        return RoomSpawnPoint(0);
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
