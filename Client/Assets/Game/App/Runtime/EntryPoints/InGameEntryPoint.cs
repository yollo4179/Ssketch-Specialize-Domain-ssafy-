using System;
using System.Collections.Generic;
using UnityEngine;
// InGameScene 진입 시 로컬 플레이어와 카메라를 런타임에서 조립하는 역할
public sealed class InGameEntryPoint : MonoBehaviour
{
    private enum eBasicPromptState
    {
        None,
        Default,
        Menu,
        Chat,
        Painting,
        Review,
        EvaluationResult,
        EvaluationResultClosable,
        Hidden
    }

    private static readonly InteractionPromptHint[] DefaultHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.Move, "이동"),
        new InteractionPromptHint(eInteractionPromptKey.Shift, "달리기"),
        new InteractionPromptHint(eInteractionPromptKey.Space, "점프"),
        new InteractionPromptHint(eInteractionPromptKey.Escape, "메뉴")
    };

    private static readonly InteractionPromptHint[] MenuHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.Escape, "메뉴 닫기")
    };

    private static readonly InteractionPromptHint[] ChatHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.Escape, "채팅 나가기")
    };

    private static readonly InteractionPromptHint[] PaintingHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.Escape, "그리기 나가기")
    };

    private static readonly InteractionPromptHint[] ReviewHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.Escape, "평가 나가기")
    };

    private static readonly InteractionPromptHint[] EvaluationResultHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.A, "이전 그림"),
        new InteractionPromptHint(eInteractionPromptKey.D, "다음 그림")
    };

    private static readonly InteractionPromptHint[] EvaluationResultClosableHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.A, "이전 그림"),
        new InteractionPromptHint(eInteractionPromptKey.D, "다음 그림"),
        new InteractionPromptHint(eInteractionPromptKey.Escape, "결과 닫기")
    };

    [SerializeField] private PoolRegistrationInfo[] _poolRegistrations =
        Array.Empty<PoolRegistrationInfo>();
    [Tooltip("조종할 캐릭터입니다. 부품 구성이 같은 프리팹이면 무엇이든 됩니다 — "
        + "지금은 LOCAL_PLAYER(유니티짱)와 LOCAL_PLAYER_BLACKCAT(직접 만든 검은 고양이).")]
    [SerializeField] private ePrefabId _playerCharacter = ePrefabId.LOCAL_PLAYER;
    [Tooltip("방 스킨 번호를 캐릭터로 옥기는 표입니다. 없으면 위의 캐릭터 하나로 세웁니다.")]
    [SerializeField] private CharacterSkinCatalog _skinCatalog;

    [SerializeField] private PlayerInputConfig _playerInputConfig;
    [SerializeField] private PlayerMovementConfig _playerMovementConfig;
    [SerializeField] private PlayerAnimationConfig _playerAnimationConfig;
    [SerializeField] private PhaseConfig _phaseConfig;

    [Tooltip("최종 점수가 동점일 때 내려가는 결투장의 배치 수치입니다. 비워 두면 코드 "
        + "기본값으로 결투장을 세웁니다 — Create > Game > Map > Duel Arena Config.")]
    [SerializeField] private DuelArenaConfig _duelArenaConfig;

    [Tooltip("마을 한가운데 평가 전시장의 배치 수치입니다. 비워 두면 코드 기본값으로 "
        + "세웁니다 — Create > Game > Map > Evaluation Gallery Config.")]
    [SerializeField] private EvaluationGalleryConfig _evaluationGalleryConfig;

    [Tooltip("전송 주기·보간 지연 등 네트워크 수치입니다. 비워 두면 코드 기본값으로 "
        + "돕니다 - Create > Game > Player > Player Network Config.")]
    [SerializeField] private PlayerNetworkConfig _playerNetworkConfig;

    [Tooltip("맵 배치 수치입니다. 비워 두면 코드의 기본값으로 도는 임시 인스턴스를 만듭니다 — "
        + "조정하려면 Project 창에서 Create > Game > Map > Map Layout Config로 에셋을 만들어 연결하세요.")]
    [SerializeField] private MapLayoutConfig _mapLayoutConfig;

    [Tooltip("맵 아래 대기 마당의 배치 수치입니다. 비워 두면 코드 기본값으로 마당을 세웁니다 — "
        + "Create > Game > Map > Waiting Yard Config. 마당을 아예 만들지 않으려면 "
        + "_buildWaitingYard 를 끄세요.")]
    [SerializeField] private WaitingYardConfig _waitingYardConfig;

    [Tooltip("맵 아래 대기 마당과 마을 승강장을 만들지 여부입니다. **임시 · 테스트용**이라 "
        + "정식 대기실 씬 흐름이 붙으면 이 옵션과 관련 코드를 지웁니다.")]
    [SerializeField] private bool _buildWaitingYard = true;

    [Tooltip("버드나무 개울 숲의 배치표입니다. 비워 두면 숲을 세우지 않습니다 — "
        + "Create > Game > Environment > WillowCreek Layout. 표만 있고 메쉬는 Synty 원본을 "
        + "가리키므로, 구워진 프리팹(967MB) 대신 이것을 씁니다.")]
    [SerializeField] private WillowCreekLayout _willowCreekLayout;

    [Tooltip("개울 숲을 세울 자리입니다. 승강장 좌표는 노선표(_teleportNetwork)가 들고 "
        + "있으므로, 여기를 옮기면 노선표의 해당 맵 좌표도 함께 고쳐야 합니다.")]
    [SerializeField] private Vector3 _willowCreekOrigin = new Vector3(0f, -900f, 0f);

    [Tooltip("맵과 맵을 잇는 승강장 노선표입니다. 비워 두면 승강장을 세우지 않습니다 — "
        + "Create > Game > Teleport > Teleport Network.")]
    [SerializeField] private TeleportNetworkConfig _teleportNetwork;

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

    [Header("Offline item playtest only")]
    [SerializeField] private bool _implementedItemPlaytest;

    // 에셋이 연결되지 않았을 때만 만드는 기본값 인스턴스. 기본값을 이 파일에 다시
    // 적어두면 두 곳이 어긋나므로, MapLayoutConfig의 필드 초기값을 그대로 쓴다.
    private MapLayoutConfig _fallbackMapLayout;
    private DrawingConfig _fallbackDrawingConfig;
    private PromptConfig _fallbackPromptConfig;

    private PoolScope _poolScope;
    private GameObject _player;
    private RoomCharacterResolver _characters;
    private System.Threading.CancellationTokenSource _drawingLifetime;
    private DrawingService _drawing;
    private AppServices _services;
    private ReviewService _reviews;
    private double _drawingClockRemainder;
    private bool _hostPhaseSendPending;
    private DrawingSessionPhase _confirmedHostPhase = DrawingSessionPhase.Waiting;
    private byte _confirmedHostRoundIndex;
    private uint _confirmedHostPhaseEndTick;
    private uint _confirmedHostRuleRevision;
    private float _nextHostPhaseSendAt;
    private InGamePhaseCoordinator _phaseCoordinator;
    private AiReviewCoordinator _aiReviews;
    private NightItemEquipmentBinder _nightItemBinder;
    private bool _simulationReadySent;
    private MatchArrivalCamera _arrivalCamera;
    private UI_InteractionPrompt _interactionPrompt;
    private eBasicPromptState _basicPromptState;

    private void Update()
    {
        if (_implementedItemPlaytest && _services != null &&
            _services.Room.Current == null &&
            UnityEngine.InputSystem.Keyboard.current?.gKey.wasPressedThisFrame == true &&
            !PlayerActionGate.IsUIBlocking)
        {
            HeldItemUtility.DropCurrent();
        }

        RefreshBasicInteractionHints();

        // EntityId가 늦게 오는 참가자를 기다리느라 마을을 못 세웠으면 여기서 다시
        // 시도합니다. 기다리는 중이 아니면 곧바로 돌아옵니다.
        DrawingSliceBootstrap.RetryPendingBuild();

        if (_drawing == null || !_drawing.SimulationRunning || _services.UserSession.PlayerId != _drawing.HostPlayerId) return;

        _drawingClockRemainder += Time.unscaledDeltaTime * _drawing.SimulationHz;
        uint ticks = (uint)_drawingClockRemainder;
        _drawingClockRemainder -= ticks;
        if (ticks > 0) _drawing.AdvanceHostClock(checked(_drawing.HostTick + ticks));

        // 2900 세대에서는 서버 GameLoop만 Phase를 바꿀 수 있습니다. 공식 Debug Skip
        // 요청이 아직 없으므로 F12와 2710 기반 host timer는 구형 서버 fallback에서만 둡니다.
        if (_services.GameLoop.HasState) return;

        if (UnityEngine.InputSystem.Keyboard.current?.f12Key.wasPressedThisFrame == true)
            RequestDebugHostPhaseAdvance();

        DriveHostPhase();
    }

    private PlayerNetworkConfig _fallbackNetworkConfig;
    private HostAuthorityCharacterSpawner _hostSpawner;

    /// <summary>상호작용 잠금이 부르는 이동 on/off입니다.
    ///
    /// 호스트 권위가 로컬 조작기를 정지시킨 동안에는 그 컨트롤러를 건드리지 않고
    /// 입력만 중립으로 만듭니다. 그 외(오프라인/샌드박스)에는 예전처럼 컨트롤러를
    /// 끄고 켭니다.</summary>
    private void SetLocalMovementEnabled(bool enabled)
    {
        if (_hostLocalCharacter != null && _hostLocalCharacter.IsSuspendingLocalControl)
        {
            _hostLocalCharacter.SetMovementEnabled(enabled);
            return;
        }

        if (_offlinePlayerController != null) _offlinePlayerController.enabled = enabled;
    }
    private HostAuthorityWorldBridge _hostWorldBridge;
    private HostAuthorityLocalCharacter _hostLocalCharacter;
    private OfflinePlayerController _offlinePlayerController;
    private PaintingNetworkBridge _paintingBridge;
    private StolenArtworkBeaconDirector _stolenArtworkBeacons;
    private NetworkedCarryArbiter _carryArbiter;

    private void Start()
    {
        AppServices services = GameInstance.Instance.Services;
        if (FindFirstObjectByType<OfflinePlayerController>() != null &&
            (services == null || services.Room.Current == null))
        {
            return;
        }

        Camera playerCamera = Camera.main;
        if (playerCamera == null)
        {
            throw new InvalidOperationException("InGameScene에 MainCamera가 없습니다.");
        }

        _services = services;

        InGameMenuController.Install(transform);

        // 들고 있던 아이템 레지스트리는 static 이라 지난 판의 값이 남아 있습니다.
        // 그대로 두면 이번 판을 "이미 무기를 든 상태"로 시작해 맨손 공격이 막히고,
        // 입력에 실리는 장비 fence 가 지난 판 Object 를 가리켜 호스트가 발사를 거부합니다.
        HeldItemUtility.Reset();

        _poolScope = services.Pools.CreateScope(eSceneId.InGame);

        try
        {
            _poolScope.Register(_poolRegistrations);
            CreateGroundIfMissing(ResolveMapLayout());

            // 대기실에서 고른 스킨 그대로 게임에 들어와야 합니다.
            _characters = new RoomCharacterResolver(services.Room, _skinCatalog, _playerCharacter);
            ePrefabId localCharacter = _characters.ForPlayer(services.UserSession.PlayerId);

            // 고를 수 있게 하려면 등록도 선택에 따라가야 합니다. 인스펙터의 풀 등록
            // 목록에는 기본 캐릭터만 들어 있어서, 다른 캐릭터를 고르면 여기서 등록합니다.
            if (!_poolScope.TryGetPoolInfo(localCharacter, out _))
            {
                _poolScope.Register(localCharacter,
                    initialCount: 1, expandCount: 1, maxRetainedCount: 1);
            }

            PoolableObject pooledPlayer = _poolScope.Rent(localCharacter);
            _player = pooledPlayer.gameObject;

            // 이전 버전의 InGameEntryPoint가 풀 인스턴스에 동적으로 붙인 3003 송신기가
            // 남아 있을 수 있습니다. 풀 반환은 GameObject를 파괴하지 않으므로 새 코드가
            // 더 이상 AddComponent하지 않는 것만으로는 부족합니다. 다른 초기화보다 먼저
            // 끄고 제거해, 등록 해제된 좌표 패킷을 LateUpdate에서 보내지 못하게 합니다.
            RemoveRetiredMovementComponents(_player);

            // 이름은 캐릭터를 바꿔도 유지해야 합니다 — 무기(CatalogWeapon 등)가
            // GameObject.Find("LocalPlayer_UnityChan")으로 플레이어를 찾습니다.
            _player.name = "LocalPlayer_UnityChan";
            _player.transform.SetPositionAndRotation(
                ResolveLocalRoomSpawnPoint(services),
                Quaternion.identity);

            CharacterController characterController =
                _player.GetComponent<CharacterController>();
            CharacterRig rig = _player.GetComponent<CharacterRig>();
            rig.ValidateConfiguration();
            if (_characters.TryGetPlayer(
                    services.EntityIds.TryGetEntityIdentifier(
                        services.UserSession.PlayerId, out ushort localEntityIdentifier)
                        ? localEntityIdentifier
                        : 0u,
                    out RoomPlayer localRoomPlayer))
            {
                PlayerNameplate.Attach(_player, rig, localRoomPlayer);
            }
            Animator animator = rig.Animator;

            if (animator.runtimeAnimatorController == null)
            {
                throw new InvalidOperationException(
                    $"{localCharacter} 프리팹의 비주얼에 Animator Controller가 없습니다.");
            }

            animator.applyRootMotion = false;
            // 1인칭은 모든 로컬 Renderer를 forceRenderingOff로 숨깁니다. 프리팹의
            // CullUpdateTransforms를 그대로 쓰면 화면 밖 판정 중 뼈 갱신이 멈췄다가
            // 3인칭 전환 시 따라잡으므로 로컬 캐릭터만 항상 갱신합니다.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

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

            // 아이템 번호에 따라 Animator와 공격/손 소켓 전략을 교체합니다. 카탈로그에
            // 현재 리그용 변형이 없으면 기본 공격 상태를 사용하는 IAttackable로 동작합니다.
            CharacterModeSelector modeSelector =
                _player.GetComponent<CharacterModeSelector>();
            if (modeSelector == null)
            {
                modeSelector = _player.AddComponent<CharacterModeSelector>();
            }
            modeSelector.Configure(
                rig,
                animatorDriver,
                upperBody,
                _playerAnimationConfig.CharacterModeCatalog);

            PlayerInputReader inputReader =
                _player.GetComponent<PlayerInputReader>();
            inputReader.Configure(services.Input, _playerInputConfig, services.Settings);

            CharacterMotor characterMotor =
                _player.GetComponent<CharacterMotor>();
            gameObject.AddComponent<FallTransitionPresenter>().Initialize(characterMotor, services.UI);
            characterMotor.Configure(
                characterController,
                rig.VisualRoot,
                playerCamera.transform,
                _playerMovementConfig);

            Transform cameraTarget = _player.transform.Find("CameraTarget");
            if (cameraTarget == null)
            {
                throw new InvalidOperationException(
                    $"{localCharacter} 프리팹에 CameraTarget이 없습니다.");
            }

            LocalFirstPersonVisibility visibility =
                _player.GetComponent<LocalFirstPersonVisibility>();
            visibility.Configure(rig.VisualRoot);

            OfflinePlayerController playerController =
                _player.GetComponent<OfflinePlayerController>();
            _offlinePlayerController = playerController;
            playerController.Configure(
                inputReader,
                characterMotor,
                animatorDriver,
                _playerAnimationConfig,
                _poolScope);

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
            SettingsValues.GameplayValues userCamera =
                GameInstance.Instance.Services.Settings.Current.gameplay;
            cameraController.ApplyUserSettings(
                SettingsService.MapMouseSensitivity(userCamera.mouseSens),
                userCamera.fov);
            GameInstance.Instance.Services.Settings.ApplyCurrentGraphicsToCameras();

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

            EnsureTrapReceivers(_player);

            PlayerInteractor interactor = _player.GetComponent<PlayerInteractor>();
            if (interactor == null)
            {
                interactor = _player.AddComponent<PlayerInteractor>();
            }

            UI_InteractionPrompt promptUI = CreateInteractionPromptUI(services);
            _interactionPrompt = promptUI;
            RefreshBasicInteractionHints();
            CreateWeaponCooldownUI(services);
            UI_DayStatus dayStatus = UI_DayStatus.Create();
            RegisterSceneUI(services, dayStatus);
            services.UI.Open<UI_DayStatus>();
            // 이동 잠금을 OfflinePlayerController.enabled로 처리하면 안 됩니다.
            // 호스트 권위 세션에서는 그 컨트롤러가 이미 꺼져 있어서, 그리기를 끝낼 때
            // 잠금 해제가 그것을 <b>켜 버리고</b> 권위 경로와 동시에 캐릭터를 움직여
            // 이동속도가 두 배가 됩니다. 정지 중일 때는 입력만 중립으로 만듭니다.
            interactor.Configure(inputReader, SetLocalMovementEnabled, promptUI);

            CreateCrosshairUI(services);
            HomeMarkerBeacon.Create();

            MapLayoutConfig mapLayout = ResolveMapLayout();

            if (services.Room.Current != null)
            {
                _drawing = services.Drawing;
                PhaseController.Instance.NetworkControlled = true;

                // 2710은 2900 세대를 지원하지 않는 구형 서버 fallback으로만 소비합니다.
                // 신규 서버의 Phase/Round 권위는 앱 수명 GameLoopClientService가 가집니다.
                services.WorldEvents.PhaseChanged += OnHostPhaseChanged;
                services.WorldEvents.ReviewConfirmed += OnHostReviewConfirmed;

                // 평가 제출 경로입니다. 팀 결정에 따라 전용 패킷 2300으로 보내고,
                // 집계는 서버가 2301로 방 전체에 돌려줍니다.
                _reviews = new ReviewService(SendReviewAsync);
                PhaseController.Instance.ReviewSubmitter = SubmitReview;
                _drawingLifetime = new System.Threading.CancellationTokenSource();
                _ = ConnectDrawingAsync(services, _drawingLifetime.Token);
            }

            DrawingSliceBootstrap.EnsureBuilt(
                services.Prefabs, mapLayout, _phaseConfig, ResolveDrawingConfig(),
                // 2100~2105 중계형 드로잉 서비스를 넘겨 각 참가자의 이젤을 서버 원장에
                // 연결합니다. 완성된 그림의 운반은 별도 2400~2409 경로가 담당합니다.
                ResolvePromptConfig(), networkService: _drawing,
                totalRounds: services.Room.Current?.MaxDay,
                installDoorLocks: false,
                duelArenaConfig: _duelArenaConfig,
                creekLayout: _willowCreekLayout);
            if (_drawing != null)
            {
                _drawing.StateChanged += OnDrawingStateChanged;
                // 현재 C++ 통합 서버는 manifest가 확정되기 전이라 contentHash=0을
                // 광고합니다. 이 엔트리만 개발 sentinel을 명시적으로 허용하며, 서버가
                // 0이 아닌 hash를 광고하는 순간에는 계산값 완전 일치를 다시 강제합니다.
                _drawing.PrepareScene(
                    ComputeDrawingContentHash(mapLayout, ResolveDrawingConfig()),
                    allowDevelopmentContentHash: true);
            }
            // 필드 테스트 배치를 대신해 서버 밤 배정으로 무기를 생성합니다.
            CombatSliceBootstrap.PrepareSharedCombat(_poolScope);
            if (_implementedItemPlaytest && services.Room.Current == null)
            {
                CombatSliceBootstrap.EnsurePistolAndClubTestBuilt(
                    _poolScope, services.Prefabs, mapLayout, _weaponCatalog);
                PlayerActionGate.AllowOfflineItemPlaytest = true;
            }
            HostAuthorityWeaponSpawnBinder weaponSpawnBinder =
                gameObject.GetComponent<HostAuthorityWeaponSpawnBinder>();
            if (weaponSpawnBinder == null)
                weaponSpawnBinder = gameObject.AddComponent<HostAuthorityWeaponSpawnBinder>();
            weaponSpawnBinder.Configure(services, ResolveHostEntityTransform, grantedOnly: true);
            _nightItemBinder = gameObject.AddComponent<NightItemEquipmentBinder>();
            _nightItemBinder.Configure(services, _poolScope, _weaponCatalog,
                weaponSpawnBinder, ResolveHostEntityTransform);
            // 나무·산은 Random.Range로 배치되므로 시드를 맞추지 않으면 참가자마다
            // 다른 숲을 보게 된다. 서버가 GameStart로 준 시드를 쓴다.
            //
            // INACTIVE: 고양이·고래 더미는 매 프레임 각 클라이언트에서 따로 움직여
            // 네트워크 월드가 불일치합니다. 구현은 보존하되 인게임 엔트리 포인트에서만
            // 생성 호출을 막습니다. 권위 호스트가 공용 오브젝트 위치를 확정하는 계약이
            // 연결되면 아래 두 호출을 다시 활성화합니다.
            WorldSeed.Run(WorldSeed.InGameDressing, () =>
            {
                MapDressingBootstrap.EnsureBuilt(services.Prefabs, mapLayout);
                // WhaleBootstrap.EnsureBuilt(services.Prefabs, mapLayout);
                // CatBootstrap.EnsureBuilt(services.Prefabs, mapLayout);
            });
            WeatherBootstrap.EnsureBuilt(mapLayout, _weatherConfig);

            // 맵 아래 대기 마당 — 화판·거울을 혼자 확인하기 위한 임시 공간입니다.
            // 마을 배치(WorldSeed)와 무관하게 y만 내려간 자리에 서므로 시드 밖에 둡니다.
            if (_buildWaitingYard)
            {
                WaitingYardBootstrap.EnsureBuilt(
                    services.Prefabs,
                    _waitingYardConfig,
                    _playerAnimationConfig,
                    _playerMovementConfig,
                    _skinCatalog);
            }

            // 버드나무 개울 숲 — 대기 마당과 같은 이유로 y만 내려간 자리에 섭니다.
            // 대기 마당이 하던 일(화판·거울)도 이 숲이 맡습니다.
            GameObject creekForest =
                WillowCreekBootstrap.EnsureBuilt(_willowCreekLayout, _willowCreekOrigin);
            CreekForestLoungeBootstrap.EnsureBuilt(
                services.Prefabs, _waitingYardConfig,
                _playerAnimationConfig, _playerMovementConfig, creekForest, _skinCatalog);

            // 평가 전시장 — 아침마다 그 라운드의 그림이 걸리는 마을 한가운데 야외
            // 갤러리입니다. 여기서는 설정만 맡기고 세우지 않습니다. 평가가 시작될 때
            // 세우고 끝나면 치웁니다 — 상설로 두면 소파와 액자가 낮에도 밤에도 광장에
            // 서 있습니다.
            //
            // 상설로 두었던 원래 이유(전시 벽이 생기는 순간 그 자리에 서 있던 사람이
            // 벽에 갇히는 것)는 세우기 직전 GalleryClearanceDirector 가 자리를 비워
            // 대신합니다.
            EvaluationGalleryBootstrap.Configure(_evaluationGalleryConfig);

            // 결투장 — 동점일 때 장외패로 가리는 무대입니다. 개울 숲 대기방과 같은
            // 지형을 쓰되 막이를 꺼서, 걸어 나가면 떨어지게 만듭니다. 승부가 날 때만
            // 쓰지만 씬 시작에 세웁니다 — 노선표에 결투장 승강장이 있어서 결투와
            // 무관하게 걸어 내려올 수 있어야 하고, 무대가 없으면 내려서자마자
            // 무한 낙하합니다.
            DuelArenaBootstrap.EnsureBuilt(_willowCreekLayout, _duelArenaConfig);

            // 맵끼리 잇는 승강장. 맵이 다 선 뒤에 세웁니다 — 노선표의 도착 좌표가
            // 각 맵의 지면을 전제로 하므로, 지면이 없으면 내려서자마자 떨어집니다.
            TeleportNetworkBootstrap.EnsureBuilt(services.Prefabs, _teleportNetwork);

            // 마을과 그림이 다 선 뒤에 붙입니다 - 다리가 붙는 순간 서버 상태를
            // 반영하려 하는데, 그때 오두막이 없으면 걸 곳을 못 찾습니다.
            AttachNetworking(services, interactor);

            // 호스트 권위 경로는 방 여부와 무관하게 붙입니다. 2502 권위 구성을 받기
            // 전에는 스스로 아무것도 하지 않으므로, 씬을 직접 열어 혼자 도는 샌드박스는
            // 예전과 똑같이 동작합니다.
            AttachHostAuthority(
                services, characterController, characterMotor, rig, animatorDriver,
                inputReader, playerCamera, stunnable, playerController);
            _paintingBridge?.RefreshCarryingStates();

            // GameStart 뒤 서버가 보낸 2502 권위 구성을 적용한 다음 ready barrier를
            // 통과해야 서버가 2600과 GameLoop(2900)를 시작합니다.
            if (services.Room.Current != null)
            {
                _arrivalCamera = gameObject.AddComponent<MatchArrivalCamera>();
                _arrivalCamera.Initialize(playerCamera, services.GameLoop,
                    () => TrySendSimulationReady(services));
            }
            TrySendSimulationReady(services);

            if (services.Room.Current != null)
            {
                // 월드와 host bridge가 모두 준비된 뒤 붙여야, 씬보다 먼저 수신한 2906을
                // 재생할 때 귀가/그림 정리가 빈 월드를 대상으로 실행되지 않습니다.
                _phaseCoordinator = new InGamePhaseCoordinator(
                    services.GameLoop,
                    PhaseController.Instance,
                    SetLocalMovementEnabled,
                    () => ApplyHomecoming(
                        DrawingSessionPhase.Drawing, DrawingSessionPhase.Chaos),
                    phase => _drawing?.ApplyServerPhase(phase));

                // 페이즈 조정자 다음에 붙여야, 아침이 열릴 때 평가 목록이 이미 채워진
                // 뒤에 판정합니다. 호스트 판별은 서버가 2304 를 받는 기준(방 호스트)과 같습니다.
                _aiReviews = new AiReviewCoordinator(
                    services.GameLoop,
                    services.Network,
                    () => services.Room.Current != null &&
                          services.Room.Current.HostPlayerId == services.UserSession.PlayerId,
                    // 방을 만들 때 고른 "인공지능 평가자"입니다. 방을 만든 사람만 압니다.
                    () => services.Room.Current != null &&
                          AiEvaluatorRoomSetting.IsEnabledFor(services.Room.Current.RoomId),
                    services.ProjectConfig.ServerHost,
                    ResolveDrawingConfig().CanvasBaseColor);
            }
        }
        catch
        {
            ReleasePlayer();
            throw;
        }
    }

    /// <summary>
    /// 이 씬이 소유하는 HUD입니다. 씬이 끝날 때 여기 담긴 것만 정리하면 됩니다.
    /// </summary>
    /// <remarks>
    /// UIManager와 UIRoot는 GameInstance(DontDestroyOnLoad) 아래에 있어 <b>씬보다 오래
    /// 삽니다</b>. 등록한 HUD도 UIRoot 밑으로 옮겨지므로 씬이 내려가도 살아남고, 다음 판에
    /// 같은 타입을 다시 등록하려다 "이미 등록되어 있습니다" 예외로 진입점이 통째로
    /// 중단되었습니다.
    ///
    /// 목록을 따로 적어 두지 않고 <see cref="RegisterSceneUI"/>가 채웁니다 — 두 곳에
    /// 나눠 적으면 HUD가 늘 때 한쪽만 고쳐져 같은 증상이 다시 납니다.
    /// </remarks>
    private readonly List<UIBase> _sceneScopedUI = new List<UIBase>();

    /// <summary>씬 소유 HUD를 등록하고 정리 목록에 넣습니다.</summary>
    private void RegisterSceneUI(AppServices services, UIBase view)
    {
        services.UI.RegisterAll(new List<UIBase> { view });
        _sceneScopedUI.Add(view);
    }

    /// <summary>등록했던 HUD를 해제하고 파괴합니다.</summary>
    private void ReleaseSceneUI()
    {
        for (int i = 0; i < _sceneScopedUI.Count; i++)
        {
            UIBase view = _sceneScopedUI[i];
            if (view == null) continue;

            _services?.UI.Unregister(view);
            Destroy(view.gameObject);
        }

        _sceneScopedUI.Clear();
    }

    private void OnDestroy()
    {
        if (_implementedItemPlaytest) PlayerActionGate.AllowOfflineItemPlaytest = false;
        _nightItemBinder?.DisposeBindings();
        ReleaseSceneUI();

        // 씬과 함께 사라지지 않는 static 상태입니다. 나가는 쪽에서도 비워 두어야
        // 다음 씬이 어떤 경로로 들어오든 깨끗한 상태에서 시작합니다.
        HeldItemUtility.Reset();

        // 구독이 남으면 다음 매치에서 이전 씬의 이젤을 찾으려 합니다.

        _phaseCoordinator?.Dispose();
        _phaseCoordinator = null;
        _aiReviews?.Dispose();
        _aiReviews = null;

        if (_services != null)
        {
            _services.HostSession.WorldChanged -= OnHostAuthorityWorldChanged;
            if (_drawing != null) _drawing.StateChanged -= OnDrawingStateChanged;
            _services.WorldEvents.PhaseChanged -= OnHostPhaseChanged;
            _services.WorldEvents.ReviewConfirmed -= OnHostReviewConfirmed;
        }

        // Current 를 쓰는 것이 중요합니다. 이 시점에는 씬이 언로드되어 페이즈
        // 컨트롤러가 이미 파괴됐고, Instance 는 없으면 새로 만들면서 그 Awake 가
        // MatchResult 를 비웁니다 — 방금 만든 성적표가 지워집니다.
        if (PhaseController.Current != null)
        {
            PhaseController.Current.ReviewSubmitter = null;
        }

        _reviews = null;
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

    private void TrySendSimulationReady(AppServices services)
    {
        if (_simulationReadySent) return;
        _services = services;
        services.HostSession.WorldChanged -= OnHostAuthorityWorldChanged;
        services.HostSession.WorldChanged += OnHostAuthorityWorldChanged;
        if (_arrivalCamera != null && !_arrivalCamera.CameraArrived) return;
        if (services.HostSession.HasWorld)
        {
            _simulationReadySent = true;
            LogPrinter.Log(LogTag.HostAuthority, "[HostAuthority] SimulationReady 전송");
            _ = services.HostSession.MarkReadyAsync(0);
            return;
        }

    }

    private void OnHostAuthorityWorldChanged(HostWorldContext world)
    {
        if (_services != null) TrySendSimulationReady(_services);
    }

    private void OnDrawingStateChanged()
    {
        if (_services != null && _services.GameLoop.HasState) return;
        // 씬을 떠나는 중에도 이 알림이 올 수 있습니다. Instance 로 받으면 파괴된
        // 컨트롤러를 새로 만들면서 성적표를 지웁니다.
        PhaseController controller = PhaseController.Current;
        if (controller != null) controller.ApplyNetworkPhase(_drawing.Phase);
    }

    /// <summary>호스트가 확정한 라운드·페이즈를 페이즈 컨트롤러에 넘깁니다.</summary>
    private void OnHostPhaseChanged(ConfirmedPhase phase)
    {
        if (_services != null && _services.GameLoop.HasState) return;
        _confirmedHostPhaseEndTick = phase.PhaseEndTick;
        ApplyConfirmedPhase(
            phase.Phase, phase.RoundIndex, phase.SecondsRemaining, phase.RuleRevision);
    }

    /// <summary>
    /// 구형 2710 호스트 Phase를 반영하는 fallback 진입점입니다. 2900 세대는
    /// <see cref="InGamePhaseCoordinator"/>가 별도로 처리합니다.
    /// </summary>
    private void ApplyConfirmedPhase(
        DrawingSessionPhase phase, int roundIndex, float secondsRemaining, uint ruleRevision)
    {
        DrawingSessionPhase previous = _confirmedHostPhase;
        bool phaseChanged = _hasConfirmedHostPhase && previous != phase;
        _hasConfirmedHostPhase = true;

        _confirmedHostPhase = phase;
        _confirmedHostRoundIndex = checked((byte)Mathf.Max(0, roundIndex));
        _confirmedHostRuleRevision = ruleRevision;

        // 귀가는 페이즈를 반영하기 <b>전에</b> 합니다. ApplyNetworkPhase가 이젤을 강제로
        // 끝내고 밤 연출을 켜는데, 그 뒤에 캐릭터를 옮기면 한 프레임 동안 옛 자리에서
        // 밤이 시작되는 것이 보입니다.
        if (phaseChanged) ApplyHomecoming(previous, phase);

        PhaseController controller = PhaseController.Current;
        if (controller == null) return;
        controller.ApplyNetworkPhase(phase, roundIndex, secondsRemaining, ruleRevision);
    }

    /// <summary>
    /// 확정된 낮→밤 전환에서 전원을 각자의 집 앞으로 돌려보냅니다 (S15P21D204-422).
    ///
    /// <b>호스트만 옮깁니다.</b> 위치는 호스트 권위라, 각자 자기를 옮기면 다음 snapshot이
    /// 그것을 오차로 보고 되돌립니다. 게스트는 <c>Teleport</c>로 표시된 snapshot을 받아
    /// 기존 경로대로 스냅합니다.
    ///
    /// 카메라는 옮긴 쪽·받는 쪽 모두 스냅해야 합니다. 3인칭 카메라가 SmoothDamp로
    /// 따라오기 때문에, 스냅하지 않으면 지도를 가로질러 날아가며 그 사이 지형을 뚫습니다.
    ///
    /// <b>Seal(2107)은 아직 없습니다.</b> 계획서는 "서버 Seal 이후"를 조건으로 두지만
    /// 그 패킷은 Role A 선행이라, 지금은 확정된 페이즈 전환을 트리거로 씁니다. Seal이
    /// 나오면 이 조건만 바꿉니다.
    /// </summary>
    private void ApplyHomecoming(DrawingSessionPhase previous, DrawingSessionPhase next)
    {
        if (previous != DrawingSessionPhase.Drawing || next != DrawingSessionPhase.Chaos)
            return;

        if (_hostWorldBridge != null && _hostWorldBridge.IsLocalAuthorityHost)
        {
            int moved = HomecomingDirector.SendEveryoneHome(_hostWorldBridge);
            LogPrinter.Log(LogTag.귀가, $"[귀가] 밤 전환에서 {moved}명을 집 앞으로 돌려보냈습니다.");
        }

        PlayerCameraController.Local?.SnapToTarget();
    }

    /// <summary>확정 페이즈를 한 번이라도 받았는지입니다. 첫 수신을 전환으로 오인하지
    /// 않게 합니다 — 첫 확정이 Chaos면 귀가가 잘못 돌 수 있습니다.</summary>
    private bool _hasConfirmedHostPhase;

    /// <summary>
    /// 실제 권위 호스트만 절대 host tick 경계에서 다음 페이즈를 제안합니다.
    /// 적용은 이 메서드가 직접 하지 않고 서버가 되돌려 준 2710에서만 수행합니다.
    /// </summary>
    private void DriveHostPhase() =>
        TryRequestPhaseTransition(PhaseTransitionTrigger.PhaseTimer);

    /// <summary>호스트가 F12로 다음 페이즈를 즉시 제안하는 개발용 진입점입니다.</summary>
    private void RequestDebugHostPhaseAdvance() =>
        TryRequestPhaseTransition(PhaseTransitionTrigger.DebugKey);

    /// <summary>페이즈 전환을 요청한 쪽입니다. 로그와 <b>시간 조건</b>만 다릅니다.</summary>
    private enum PhaseTransitionTrigger
    {
        /// <summary>페이즈 종료 tick에 도달해 자동으로 넘깁니다.</summary>
        PhaseTimer,

        /// <summary>개발용 F12입니다. 남은 시간을 무시하고 즉시 넘깁니다.</summary>
        DebugKey,
    }

    /// <summary>
    /// 페이즈 전환 제안의 <b>유일한 경로</b>입니다 (S15P21D204-422).
    ///
    /// 예전에는 타이머 구동과 F12가 재진입 가드·전환 결정·"넘길 페이즈가 있는가" 판단을
    /// 각자 복사해 갖고 있었습니다. 이 저장소에서 가장 자주 사고를 낸 형태입니다
    /// (같은 규칙이 여러 곳에 복사되어 한쪽만 갱신됨). 한쪽만 고치면 F12로는 넘어가는데
    /// 타이머로는 안 넘어가는, 재현이 까다로운 어긋남이 생깁니다.
    ///
    /// 적용은 여기서 하지 않습니다. 서버가 되돌려 준 확정 전환(2710)에서만 반영합니다 —
    /// 제안한 쪽이 먼저 적용해 버리면 호스트만 다른 페이즈를 보게 됩니다.
    /// </summary>
    private void TryRequestPhaseTransition(PhaseTransitionTrigger trigger)
    {
        // 연타·중복 전송 가드입니다. F12를 연달아 눌러도, 타이머와 F12가 같은 프레임에
        // 겹쳐도 제안은 한 번만 나갑니다.
        if (_hostPhaseSendPending || Time.unscaledTime < _nextHostPhaseSendAt)
            return;

        PhaseController controller = PhaseController.Current;
        if (controller == null || !controller.HasNetworkPhase)
        {
            if (trigger == PhaseTransitionTrigger.DebugKey)
                LogPrinter.Log(LogTag.HostAuthority, "[HostAuthority][페이즈] F12: Drawing 시작 요청");
            _ = SendHostPhaseAsync(DrawingSessionPhase.Drawing, 0);
            return;
        }

        if (_confirmedHostPhase == DrawingSessionPhase.GameResult)
        {
            if (trigger == PhaseTransitionTrigger.DebugKey)
                LogPrinter.Log(LogTag.HostAuthority, "[HostAuthority][페이즈] 게임 결과 이후에는 넘길 페이즈가 없습니다.");
            return;
        }

        // 남은 시간 검사는 타이머 구동에만 겁니다. F12는 "지금 넘겨라"라는 뜻입니다.
        if (trigger == PhaseTransitionTrigger.PhaseTimer &&
            (_confirmedHostPhaseEndTick == 0 ||
             unchecked((int)(_confirmedHostPhaseEndTick - _drawing.HostTick)) > 0))
        {
            return;
        }

        ResolveNextHostPhase(out DrawingSessionPhase next, out byte roundIndex);

        if (trigger == PhaseTransitionTrigger.DebugKey)
            LogPrinter.Log(LogTag.HostAuthority, $"[HostAuthority][페이즈] F12: {_confirmedHostPhase} -> {next} 요청");

        _ = SendHostPhaseAsync(next, roundIndex);
    }

    private void ResolveNextHostPhase(
        out DrawingSessionPhase next, out byte roundIndex)
    {
        roundIndex = _confirmedHostRoundIndex;
        switch (_confirmedHostPhase)
        {
            case DrawingSessionPhase.Drawing:
                next = DrawingSessionPhase.Chaos;
                break;
            case DrawingSessionPhase.Chaos:
                next = DrawingSessionPhase.Evaluation;
                break;
            case DrawingSessionPhase.Evaluation:
                int totalRounds = PhaseController.Instance.TotalRounds;
                next = roundIndex + 1 >= totalRounds
                    ? DrawingSessionPhase.GameResult
                    : DrawingSessionPhase.EvaluationResult;
                break;
            case DrawingSessionPhase.EvaluationResult:
                roundIndex = checked((byte)(roundIndex + 1));
                next = DrawingSessionPhase.Drawing;
                break;
            default:
                next = DrawingSessionPhase.Drawing;
                roundIndex = 0;
                break;
        }
    }

    private async System.Threading.Tasks.Task SendHostPhaseAsync(
        DrawingSessionPhase phase, byte roundIndex)
    {
        if (_hostPhaseSendPending || _drawing == null || _services == null)
            return;

        _hostPhaseSendPending = true;
        try
        {
            int simulationHz = Mathf.Max(1, _drawing.SimulationHz);
            float seconds = ResolveHostPhaseSeconds(phase);
            uint durationTicks = seconds <= 0f
                ? 0u
                : (uint)Math.Ceiling(seconds * simulationHz);
            if (seconds > 0f && durationTicks == 0) durationTicks = 1;
            uint phaseEndTick = durationTicks == 0
                ? 0u
                : unchecked(_drawing.HostTick + durationTicks);
            uint ruleRevision = unchecked(_confirmedHostRuleRevision + 1u);
            if (ruleRevision == 0) ruleRevision = 1;
            uint eventSequence = unchecked(_drawing.EventSequence + 1u);
            if (eventSequence == 0) eventSequence = 1;

            PhaseChange change = new PhaseChange(
                phase, roundIndex, phaseEndTick, ruleRevision);
            await _services.Network.SendAsync(new HostWorldTransactionRequest
            {
                World = _drawing.World,
                EventSequence = eventSequence,
                HostTick = _drawing.HostTick,
                ActorId = 0,
                RequestId = 0,
                Changes = new[]
                {
                    new DrawingWorldChange
                    {
                        Kind = (ushort)WorldChangeKind.Phase,
                        Audience = 0,
                        Payload = WorldChangePayloads.WritePhase(change)
                    }
                }
            });
        }
        catch (Exception exception)
        {
            LogPrinter.LogWarning($"[HostAuthority][페이즈 전송 실패] {exception.Message}");
        }
        finally
        {
            _hostPhaseSendPending = false;
            // 2710이 아직 오지 않은 한 같은 프레임마다 요청하지 않습니다.
            _nextHostPhaseSendAt = Time.unscaledTime + 1f;
        }
    }

    /// <summary>
    /// 페이즈 길이 세 갈래 중 <b>"Unity 호스트 권위"</b> 갈래입니다. 2900 세대를 지원하지
    /// 않는 구형 서버에서만 돕니다 — 그때는 Unity 호스트가 여기서 계산한 초를
    /// HostWorldTransaction(Phase)으로 방 전체에 알립니다.
    ///
    /// 값의 원본은 <see cref="PhaseConfig"/> 에셋이므로, 이 함수를 고치지 말고 에셋을
    /// 고치십시오. 신규 서버에서는 이 경로가 아예 돌지 않고 C++
    /// <c>GameLoopService.h</c>의 상수가 쓰입니다.
    /// 세 갈래 표: <c>Client/Docs/Project/Dev/PHASE_TIMING.md</c>
    /// </summary>
    /// <remarks>
    /// EvaluationResult 의 5초만 에셋이 아니라 여기 박혀 있습니다(점수 표시 시간).
    /// 조정이 필요해지면 <see cref="PhaseConfig"/>로 옮기는 편이 맞습니다.
    /// </remarks>
    private float ResolveHostPhaseSeconds(DrawingSessionPhase phase)
    {
        float unit = _phaseConfig != null
            ? _phaseConfig.BaseSecondsPerRatioUnit
            : 60f;
        switch (phase)
        {
            case DrawingSessionPhase.Drawing:
                return unit * (_phaseConfig != null ? _phaseConfig.DayRatio : 2);
            case DrawingSessionPhase.Chaos:
                return unit * (_phaseConfig != null ? _phaseConfig.NightRatio : 3);
            case DrawingSessionPhase.Evaluation:
                return unit * (_phaseConfig != null ? _phaseConfig.MorningRatio : 1);
            case DrawingSessionPhase.EvaluationResult:
                return 5f;
            default:
                return 0f;
        }
    }

    /// <summary>
    /// 호스트가 확정한 평가 결과를 이번 라운드 목록에 반영합니다.
    /// </summary>
    /// <remarks>
    /// 지금이 몇 라운드인지는 페이즈 컨트롤러가 호스트에게서 받아 들고 있습니다. 그
    /// 값과 어긋나는 확정은 <see cref="MatchDirector.ApplyConfirmedReview"/>가 버립니다 —
    /// 라운드가 넘어간 뒤 늦게 도착한 확정이 다음 라운드 그림에 붙지 않게 합니다.
    /// </remarks>
    private void OnHostReviewConfirmed(ConfirmedReview review)
    {
        PhaseController controller = PhaseController.Current;
        GameLoopSnapshot loop = _services?.GameLoop?.Current;
        if (controller == null || controller.Match == null || loop == null ||
            loop.GameLoopId != review.GameLoopId) return;

        controller.Match.ApplyConfirmedReview(
            review.ArtworkIdentifier, review.CurrentRound, review.AverageScore,
            review.Comments, controller.RoundNumber);
    }


    /// <summary>
    /// 평가 제출을 서버로 보냅니다 (전용 패킷 2300).
    /// </summary>
    /// <remarks>
    /// 응답을 기다리지 않습니다 — 서버가 집계를 갱신하면 방 전체에 2301로 오고, 그
    /// 경로가 점수를 반영합니다. 여기서는 <b>보냈는지</b>만 돌려줍니다.
    /// </remarks>
    private async System.Threading.Tasks.Task<bool> SendReviewAsync(
        SubmitReviewRequest request, System.Threading.CancellationToken cancellationToken)
    {
        if (_services == null) return false;

        try
        {
            await _services.Network.SendAsync(request, cancellationToken);
            return true;
        }
        catch (System.OperationCanceledException)
        {
            return false;
        }
        catch (System.Exception)
        {
            // 연결이 끊긴 경우입니다. 부르는 쪽은 "닿지 않았다"만 알면 됩니다.
            return false;
        }
    }

    /// <summary>평가 화면이 낸 점수를 서버로 보냅니다.</summary>
    private void SubmitReview(PaintingReview review)
    {
        if (_reviews == null || review == null || !review.HasLocalReview) return;

        PhaseController controller = PhaseController.Current;
        if (controller == null) return;

        GameLoopSnapshot loop = _services?.GameLoop?.Current;
        if (loop == null || loop.GameLoopId == 0 || loop.CurrentRound == 0) return;

        // 결과를 기다리지 않습니다. 화면은 이미 로컬 점수를 반영했고, 확정이 오면
        // ReviewConfirmed 경로가 값을 갱신합니다. 여기서 await하면 평가창의 다음 그림
        // 넘김이 네트워크 왕복만큼 멈춥니다.
        _ = _reviews.SubmitAsync(
            review, loop.GameLoopId, loop.CurrentRound, review.LocalScore,
            _drawingLifetime != null ? _drawingLifetime.Token : default);
    }

    public static ulong ComputeDrawingContentHash(MapLayoutConfig layout, DrawingConfig config)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes("drawing-scene-v1\n" + JsonUtility.ToJson(layout) + "\n" + JsonUtility.ToJson(config));
        using (var hash = System.Security.Cryptography.SHA256.Create())
            return System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(hash.ComputeHash(bytes));
    }


    private async System.Threading.Tasks.Task ConnectDrawingAsync(AppServices services, System.Threading.CancellationToken token)
    {
        var result = await services.Drawing.NegotiateAsync(TimeSpan.FromSeconds(5), token);
        if (!token.IsCancellationRequested && result != DrawingError.None)
            LogPrinter.LogWarning("[Drawing] 서버의 v3 그리기 지원을 확인하지 못했습니다: " + result);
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
        PlayerInteractor interactor)
    {
        if (services.Room == null || services.Room.Current == null) return;

        // 캐릭터 이동은 이 메서드에서 다루지 않습니다. 인게임의 유일한 이동 경로는
        // 2000 입력 → 2001 호스트 전달 → Unity 물리 → 2002 확정 상태 → 2003 배포입니다.
        // 구형 3003 좌표 업로드와 3004 좌표 snapshot 부품은 의도적으로 붙이지 않습니다.

        // (1) 서버가 정한 그림의 위치를 화면에 옮깁니다.
        _paintingBridge = gameObject.AddComponent<PaintingNetworkBridge>();
        _paintingBridge.Configure(
            services.WorldObjects,
            services.EntityIds,
            services.HostObjects,
            services.HostSession,
            () => services.UserSession.PlayerId == services.HostSession.HostPlayerIdentifier,
            ResolveHolderAnchor,
            ResolveHouse,
            ApplyNetworkCarrying,
            // 서버는 그림 등록을 밤에만 받습니다(Room::AcceptHostObjectSpawn). 낮에
            // 보내면 응답 없이 버려지므로 같은 조건을 여기서 봅니다.
            () =>
            {
                GameLoopSnapshot loop = services.GameLoop.Current;
                return loop != null && loop.Phase == ServerGameLoopPhase.Night;
            },
            // 게스트가 호스트 확정 좌표를 따르게 합니다. 이것이 없으면 그림 위치가
            // 네트워크로 흐르지 않아 화면마다 다른 자리에 놓입니다.
            services.WorldSnapshots,
            // 남이 던진 그림의 방향입니다. 운반 앵커의 forward 는 캐릭터마다 부모가
            // 달라(VisualRoot 또는 회전하지 않는 충돌 root) 믿을 수 없습니다. 모터가
            // 확정한 몸 yaw 와 입력의 조준 pitch 를 합쳐 씁니다.
            entityIdentifier => ResolveHostEntityTransform(entityIdentifier),
            entityIdentifier =>
                _hostWorldBridge != null &&
                _hostWorldBridge.TryGetActor(entityIdentifier, out HostAuthoritativeCharacter carrier)
                    ? ResolveAimDirection(carrier)
                    : (Vector3?)null);

        // (1-1) 밖에 떨어져 있는 그림에 빛기둥을 세웁니다. 들려 있거나 집 안에 있는
        // 동안에는 켜지 않습니다. 어디에 있는지는 서버가 2415로 확정해 주고 여기서는
        // 보여만 줍니다.
        _stolenArtworkBeacons = gameObject.AddComponent<StolenArtworkBeaconDirector>();
        _stolenArtworkBeacons.Configure(
            services.ArtworkOwnership,
            services.EntityIds,
            resolvePaintings: null,
            beamPrefab: ResolveBeaconPrefab(services.Prefabs));

        // (1-2) 창작자의 집에 있는 그림을 화판에 겁니다. 서버에 새 상태를 만들지
        // 않고 2415 의 소유권만으로 판단합니다 — ArtworkEaselPresenter 주석 참고.
        ArtworkEaselPresenter easels = gameObject.AddComponent<ArtworkEaselPresenter>();
        easels.Configure(
            services.ArtworkOwnership,
            services.EntityIds,
            painting => _paintingBridge != null && _paintingBridge.IsHeldByAnyone(painting));

        // (2) 집기·놓기를 서버 확정 경로로 돌립니다.
        _carryArbiter = new NetworkedCarryArbiter(
            services.WorldObjects,
            ResolveCarryableEntityId,
            entityIdentifier => GrantToLocal(interactor, entityIdentifier),
            interactor.ReleaseFromArbiter);
        CarryArbiter.Bind(_carryArbiter);
    }

    /// <summary>
    /// 호스트 권위 이동·공격을 붙입니다 (통신 설계 표준안 v4.1).
    /// </summary>
    /// <remarks>
    /// 붙이기만 하고 켜지는 않습니다. 2502 권위 구성과 2600 시작 알림이 와야
    /// <see cref="HostAuthorityLocalCharacter"/>가 입력을 보내기 시작합니다. 게스트는
    /// 로컬 예측 후 2003로 재조정합니다. 호스트 본인의 명령은 권위 Runner에 즉시
    /// 제출하면서 2000도 전송하고, 되돌아온 2001는 같은 입력 버퍼에서 중복 제거합니다.
    ///
    /// 일반 인게임은 실제 C++ 서버와 <see cref="WorldEventService"/>를 사용합니다.
    /// <see cref="HostAuthorityLoopbackHost"/>는 개발 전용 러너를 명시적으로 켠 경우에만
    /// 사용하는 별도 검증 도구이며 이 진입점에서는 생성하지 않습니다.
    /// </remarks>
    private void AttachHostAuthority(
        AppServices services,
        CharacterController controller,
        CharacterMotor characterMotor,
        CharacterRig rig,
        PlayerAnimatorDriver animatorDriver,
        PlayerInputReader inputReader,
        Camera playerCamera,
        StunnableActor stunnable,
        Behaviour offlineController)
    {
        HostAuthorityLocalCharacter local =
            _player.AddComponent<HostAuthorityLocalCharacter>();
        _hostLocalCharacter = local;

        local.Configure(
            services.HostSession,
            services.PlayerInput,
            services.WorldSnapshots,
            controller,
            rig.VisualRoot,
            playerCamera.transform,
            _playerMovementConfig,
            animatorDriver,
            inputReader,
            () => _hostWorldBridge != null && _hostWorldBridge.IsLocalAuthorityHost,
            offlineController);

        _hostSpawner = gameObject.AddComponent<HostAuthorityCharacterSpawner>();
        _hostSpawner.Configure(
            services.WorldSnapshots,
            services.HostSession,
            services.Prefabs,
            _playerCharacter,
            NetworkConfig,
            _playerAnimationConfig,
            spawnPoint: null,
            characters: _characters);

        // 모든 참가자는 2000 입력만 올립니다. 서버가 actorEntityId를 세션 값으로
        // 확정해 2001로 전달하고, 방의 권위 호스트만 이 브리지에서 충돌/중력/넉백을
        // 계산해 2002 snapshot을 만듭니다. 서버는 호스트 출처와 epoch를 검사한 뒤
        // 같은 바이트를 2003로 전체 참가자에게 배포합니다.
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
            _playerCharacter,
            _playerMovementConfig,
            _playerAnimationConfig,
            _player,
            characterMotor,
            _hostSpawner,
            spawnPoint: null,
            characters: _characters,
            isActorCarrying: IsActorCarryingPainting);

        HostAuthorityCombatPresenter combat =
            gameObject.AddComponent<HostAuthorityCombatPresenter>();
        combat.Configure(
            services.WorldEvents,
            services.HostSession,
            local,
            stunnable,
            ResolveHostEntityTransform,
            services.HostWeaponObjects,
            _poolScope);

        HostAuthorityAttackController attack =
            gameObject.AddComponent<HostAuthorityAttackController>();
        attack.Configure(
            services.WorldEvents,
            services.HostSession,
            _hostWorldBridge,
            services.HostWeaponObjects,
            _poolScope);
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

        // 권위 호스트에서는 실제 물리 actor가 곧 화면 캐릭터입니다. 게스트에서는
        // 브리지가 월드를 만들지 않으므로 아래 2003 보간 표현을 사용합니다.
        if (_hostWorldBridge != null &&
            _hostWorldBridge.TryGetActorTransform(entityIdentifier, out Transform actor))
        {
            return actor;
        }

        if (_hostSpawner == null) return null;
        if (!_hostSpawner.TryGet(entityIdentifier, out HostAuthorityRemoteCharacter character))
            return null;

        return character != null ? character.transform : null;
    }

    /// <summary>
    /// 그 사람이 조준하고 있는 방향입니다. 던지기가 씁니다.
    /// </summary>
    /// <remarks>
    /// <b>공격 판정과 같은 식입니다</b>(<c>HostAuthorityCombatPresenter.ResolveAttackDirection</c>).
    /// 좌우는 모터가 확정한 몸 yaw 에서, 위아래는 입력에 실려 온 조준 pitch 에서 옵니다 —
    /// 카메라만 돌렸다고 탄이 따라가지 않게 하려는 425 규칙입니다. pitch 는 2000/2001 에
    /// 이미 실려 오므로 패킷을 바꿀 필요가 없습니다.
    /// </remarks>
    /// <summary>빛기둥에 쓸 프리팹을 카탈로그에서 꺼냅니다.</summary>
    /// <remarks>
    /// <b>못 찾아도 그냥 둡니다.</b> 그러면 기둥이 실린더로 섭니다 — Synty
    /// PolygonParticleFX 는 <c>.gitignore</c> 대상이라 팩을 받지 않은 저장소에서는
    /// 카탈로그 항목이 비어 있을 수 있습니다(<c>CatBootstrap</c> 의 기절 별과 같은 처리).
    /// </remarks>
    private static GameObject ResolveBeaconPrefab(PrefabFactory prefabs)
    {
        if (prefabs == null) return null;

        return prefabs.TryGetPrefab(ePrefabId.FX_STOLEN_ARTWORK_BEAM, out GameObject prefab)
            ? prefab
            : null;
    }

    private static Vector3 ResolveAimDirection(HostAuthoritativeCharacter actor)
    {
        float yaw = actor.VisualYaw * Mathf.Deg2Rad;
        float pitch = actor.LastResolvedInput.Command.AimPitchDegrees * Mathf.Deg2Rad;
        float horizontal = Mathf.Cos(pitch);
        return new Vector3(Mathf.Sin(yaw) * horizontal, -Mathf.Sin(pitch),
            Mathf.Cos(yaw) * horizontal).normalized;
    }

    /// <summary>남이 든 그림을 매달 자리입니다.</summary>
    /// <remarks>
    /// 아직 그 사람의 캐릭터가 안 떠 있으면 null을 돌려줍니다. 다리는 그때 그림을
    /// 건드리지 않고 다음 갱신을 기다립니다 - 들고 있는 사람이 화면 밖에 있다고
    /// 그림을 원점으로 보내면 더 이상합니다.
    /// </remarks>
    private Transform ResolveHolderAnchor(ushort entityIdentifier)
    {
        Transform character = ResolveHostEntityTransform(entityIdentifier);
        if (character == null) return null;

        // 원격 보간 캐릭터는 충돌용 root를 회전시키지 않고 VisualRoot만 회전합니다.
        // root 밑에 그림을 달면 이동은 따라가도 방향은 월드 한쪽으로 고정됩니다.
        CharacterRig rig = character.GetComponent<CharacterRig>();
        Transform anchorParent = rig != null && rig.VisualRoot != null
            ? rig.VisualRoot
            : character;
        Transform anchor = anchorParent.Find(RemoteCarryAnchorName);
        if (anchor == null)
        {
            // 이전 실행 경로에서 root 밑에 만든 앵커가 있으면 새로 만들지 않고 옮깁니다.
            anchor = character.Find(RemoteCarryAnchorName);
        }

        if (anchor == null)
        {
            anchor = new GameObject(RemoteCarryAnchorName).transform;
        }

        if (anchor.parent != anchorParent) anchor.SetParent(anchorParent, false);
        anchor.localPosition = HeldItemUtility.RemoteCarryOffset;
        anchor.localRotation = Quaternion.identity;

        return anchor;
    }

    private const string RemoteCarryAnchorName = "RemoteCarryAnchor";

    /// <summary>서버에서 확정된 플레이어의 그림 운반 자세와 이동 감속을 적용합니다.</summary>
    private void ApplyNetworkCarrying(ushort entityIdentifier, bool carrying)
    {
        _hostWorldBridge?.SetActorCarrying(entityIdentifier, carrying);

        if (_services != null &&
            entityIdentifier == _services.HostSession.SelfEntityIdentifier)
        {
            _hostLocalCharacter?.SetCarrying(carrying);
            return;
        }

        Transform character = ResolveHostEntityTransform(entityIdentifier);
        if (character == null) return;

        PlayerUpperBodyAnimator upperBody = character.GetComponent<PlayerUpperBodyAnimator>();
        if (upperBody != null) upperBody.SetNetworkCarrying(carrying);
    }

    /// <summary>
    /// 호스트 권위 actor를 새로 만들 때 서버가 이미 알고 있던 Holder 상태를 복원합니다.
    /// 소유자는 의도적으로 비교하지 않습니다 — 어떤 그림이든 들고 있으면 감속합니다.
    /// </summary>
    private bool IsActorCarryingPainting(uint entityIdentifier)
    {
        if (_services?.WorldObjects == null || entityIdentifier == 0 ||
            entityIdentifier > ushort.MaxValue)
        {
            return false;
        }

        IReadOnlyList<WorldObjectState> objects = _services.WorldObjects.Objects;
        for (int index = 0; index < objects.Count; index++)
        {
            WorldObjectState state = objects[index];
            if (state.Kind == WorldObjectKind.Painting &&
                state.HolderEntityIdentifier == (ushort)entityIdentifier)
            {
                return true;
            }
        }

        return false;
    }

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
        interactor.AttachFromArbiter(painting.GetComponent<CarryableObject>());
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

    /// <summary>
    /// 방 참가 순번을 시작 위치로 사용합니다. 모든 클라이언트가 원점에서 시작해 서로
    /// 겹친 상태에서 첫 입력을 보내는 것을 막고, 첫 2003 snapshot 전에도 같은 배치를 봅니다.
    /// </summary>
    private static Vector3 ResolveLocalRoomSpawnPoint(AppServices services)
    {
        RoomSnapshot room = services?.Room?.Current;
        if (room == null) return Vector3.zero;

        ulong localPlayerIdentifier = services.UserSession.PlayerId;
        for (int i = 0; i < room.Players.Count; i++)
        {
            if (room.Players[i].Id == localPlayerIdentifier)
                return NetworkCharacterSpawner.DefaultSpawnPoint(i);
        }

        LogPrinter.LogWarning(
            "[InGame] 방 명단에서 로컬 플레이어를 찾지 못해 원점에서 시작합니다.");
        return Vector3.zero;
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
            // 1이면 근거리 폭발에 초속 35m로 날아가 버립니다. 호스트가 남의 캐릭터를
            // 계산할 때도 같은 값을 써야 해서 상수를 공유합니다.
            body.mass = BlastImpulse.PlayerMass;
        }

        return stunnable;
    }

    /// <summary>
    /// 함정을 밟았을 때 효과를 받을 부품을 붙입니다.
    /// </summary>
    /// <remarks>
    /// 암전은 카메라 설정을 바꾸므로 캐릭터 모델 루트를 알아야 합니다 — 어둠 속에 남길
    /// 대상이 그 모델이기 때문입니다. 없으면 화면이 완전히 검게만 됩니다.
    /// </remarks>
    private static void EnsureTrapReceivers(GameObject player)
    {
        TrapDarknessEffect darkness = player.GetComponent<TrapDarknessEffect>();
        if (darkness == null) darkness = player.AddComponent<TrapDarknessEffect>();

        CharacterRig rig = player.GetComponent<CharacterRig>();
        if (rig != null && rig.VisualRoot != null) darkness.Configure(rig.VisualRoot);

        if (player.GetComponent<TrapTriggerWatcher>() == null)
        {
            player.AddComponent<TrapTriggerWatcher>();
        }
    }

    /// <summary>
    /// 풀에 남아 있을 수 있는 폐기된 3003 좌표 송신 부품을 제거합니다.
    /// </summary>
    private static void RemoveRetiredMovementComponents(GameObject player)
    {
        if (player == null) return;

        LocalCharacterStateReporter reporter =
            player.GetComponent<LocalCharacterStateReporter>();
        if (reporter == null) return;

        // Destroy는 프레임 끝에 실행되므로 먼저 비활성화해야 이번 프레임 LateUpdate도
        // 차단됩니다. 다음 풀 대여부터는 컴포넌트 자체가 존재하지 않습니다.
        reporter.enabled = false;
        Destroy(reporter);
    }

    /// <summary>아이템을 든 동안 화면 중앙에 십자 조준선을 띄웁니다. 프리팹이 아직 없어
    /// 런타임에 만들고 UIManager에 등록합니다 - 프롬프트와 같은 Fixed 레이어 상주 UI입니다.</summary>
    private void CreateCrosshairUI(AppServices services)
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

        RegisterSceneUI(services, crosshair);
        services.UI.Open<UI_Crosshair>();
    }

    private UI_InteractionPrompt CreateInteractionPromptUI(AppServices services)
    {
        GameObject promptObject = services.Prefabs.Create(ePrefabId.INTERACTION_PROMPT);
        UI_InteractionPrompt promptUI = promptObject.GetComponent<UI_InteractionPrompt>();
        if (promptUI == null)
        {
            throw new InvalidOperationException(
                "INTERACTION_PROMPT 프리팹에 UI_InteractionPrompt 컴포넌트가 없습니다.");
        }

        RegisterSceneUI(services, promptUI);
        services.UI.Open<UI_InteractionPrompt>();
        return promptUI;
    }

    /// <summary>현재 입력을 소유한 화면에 맞춰 기본 조작 안내를 교체합니다.</summary>
    private void RefreshBasicInteractionHints()
    {
        if (_interactionPrompt == null) return;

        eBasicPromptState next;
        if (PlayerActionGate.IsMenuBlocking)
            next = eBasicPromptState.Menu;
        else if (EvaluationCutscene.IsBrowsing)
            next = EvaluationCutscene.CanClose
                ? eBasicPromptState.EvaluationResultClosable
                : eBasicPromptState.EvaluationResult;
        else if (PlayerActionGate.IsCutscenePlaying)
            next = eBasicPromptState.Hidden;
        else if (PlayerActionGate.IsChatBlocking)
            next = eBasicPromptState.Chat;
        else if (PlayerActionGate.IsPainting)
            next = eBasicPromptState.Painting;
        else if (_services?.UI?.TopWindow is UI_MorningReview)
            next = eBasicPromptState.Review;
        else if (PlayerActionGate.IsUIBlocking)
            next = eBasicPromptState.Hidden;
        else
            next = eBasicPromptState.Default;

        if (_basicPromptState == next) return;
        _basicPromptState = next;
        switch (next)
        {
            case eBasicPromptState.Menu:
                _interactionPrompt.SetHints(this, MenuHints);
                break;
            case eBasicPromptState.Chat:
                _interactionPrompt.SetHints(this, ChatHints);
                break;
            case eBasicPromptState.Painting:
                _interactionPrompt.SetHints(this, PaintingHints);
                break;
            case eBasicPromptState.Review:
                _interactionPrompt.SetHints(this, ReviewHints);
                break;
            case eBasicPromptState.EvaluationResult:
                _interactionPrompt.SetHints(this, EvaluationResultHints);
                break;
            case eBasicPromptState.EvaluationResultClosable:
                _interactionPrompt.SetHints(this, EvaluationResultClosableHints);
                break;
            case eBasicPromptState.Hidden:
                _interactionPrompt.ClearHints(this);
                break;
            default:
                _interactionPrompt.SetHints(this, DefaultHints);
                break;
        }
    }

    /// <summary>무기 쿨타임 HUD를 등록/오픈합니다. 상호작용 프롬프트와 같은 Fixed 레이어라
    /// 절차도 같습니다 — UI는 등록 후 계속 열어 두되, 밤이 아닐 때는 본체를 숨기고
    /// 밤에 무기가 없을 때는 배경만 남깁니다.</summary>
    private void CreateWeaponCooldownUI(AppServices services)
    {
        GameObject cooldownObject = services.Prefabs.Create(ePrefabId.WEAPON_COOLDOWN);
        UI_WeaponCooldown cooldownUI = cooldownObject.GetComponent<UI_WeaponCooldown>();
        if (cooldownUI == null)
        {
            throw new InvalidOperationException(
                "WEAPON_COOLDOWN 프리팹에 UI_WeaponCooldown 컴포넌트가 없습니다.");
        }

        RegisterSceneUI(services, cooldownUI);
        services.UI.Open<UI_WeaponCooldown>();
    }

    private static void CreateGroundIfMissing(MapLayoutConfig layout)
    {
        // 첫 물리 스텝 전에 지하 환경의 콜라이더가 원점에 남아 있으면
        // 메인 바닥이 있다고 오인한다. 씬 Transform을 반영한 뒤 검사한다.
        Physics.SyncTransforms();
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
        ground.transform.localScale = new Vector3(layout.GroundSize, 1f, layout.GroundSize);

        Renderer groundRenderer = ground.GetComponent<Renderer>();
        groundRenderer.sharedMaterial = layout.GroundMaterial != null
            ? BuildTiledGroundMaterial(layout.GroundMaterial, layout.GroundSize)
            : BuildFallbackGroundMaterial();
    }

    /// <summary>잔디 한 장이 늘 <see cref="GroundTextureMeters"/>가 되도록 타일링을 다시 잡는다.
    ///
    /// 바닥은 Cube 하나라 윗면 UV가 0~1이다. 즉 타일 수는 바닥 크기에 비례해야 하는데,
    /// 머티리얼 에셋에 숫자를 박아 두면 <c>GroundSize</c>를 바꾼 순간 잔디 결이 늘어나거나
    /// 자잘해진다. 공유 에셋을 건드리지 않으려고 인스턴스를 만들어 쓴다.</summary>
    private static Material BuildTiledGroundMaterial(Material source, float groundSize)
    {
        var material = new Material(source) { name = source.name + "_Runtime" };
        var tiling = new Vector2(
            groundSize / GroundTextureMeters, groundSize / GroundTextureMeters);
        material.SetTextureScale("_BaseMap", tiling);
        if (material.HasProperty("_BumpMap"))
        {
            material.SetTextureScale("_BumpMap", tiling);
        }
        return material;
    }

    /// <summary>잔디 텍스처 한 장이 덮는 실제 크기(m)입니다.</summary>
    private const float GroundTextureMeters = 4f;

    /// <summary>바닥 머티리얼이 설정에 없을 때 쓰는 단색 대체본.
    ///
    /// 원래는 이게 유일한 경로였다("기본 회색 프리미티브라 밋밋하다"는 피드백에 잔디색을
    /// 넣었다). 지금은 <see cref="MapLayoutConfig.GroundMaterial"/>에 Synty 잔디 텍스처를
    /// 입힌 머티리얼이 있고, 이건 그 에셋을 못 받은 상태에서도 맵이 뜨게 하는 대비책이다.
    ///
    /// 이 Ground는 프리팹으로 저장되지 않고 씬에 직접 생성/유지되는 인스턴스라
    /// (DrawingSliceBootstrap.RuntimeMaterial과 같은 이유로) 런타임 new Material로 충분하다.</summary>
    private static Material BuildFallbackGroundMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material material = new Material(shader) { name = "Env_Ground_Runtime" };
        material.SetColor("_BaseColor", new Color(0.35f, 0.52f, 0.27f));
        return material;
    }
}
