using System;
using System.Collections.Generic;
using UnityEngine;
// InGameScene 진입 시 로컬 플레이어와 카메라를 런타임에서 조립하는 역할
public sealed class InGameEntryPoint : MonoBehaviour
{
    [SerializeField] private PoolRegistrationInfo[] _poolRegistrations =
        Array.Empty<PoolRegistrationInfo>();
    [SerializeField] private PlayerInputConfig _playerInputConfig;
    [SerializeField] private PlayerMovementConfig _playerMovementConfig;
    [SerializeField] private PlayerAnimationConfig _playerAnimationConfig;
    [SerializeField] private PhaseConfig _phaseConfig;

    [Tooltip("맵 배치 수치입니다. 비워 두면 코드의 기본값으로 도는 임시 인스턴스를 만듭니다 — "
        + "조정하려면 Project 창에서 Create > Game > Map > Map Layout Config로 에셋을 만들어 연결하세요.")]
    [SerializeField] private MapLayoutConfig _mapLayoutConfig;

    [Tooltip("드로잉 도구 수치입니다(팔레트·굵기·브러쉬). 비워 두면 코드의 기본값으로 돕니다 — "
        + "Create > Game > Drawing > Drawing Config로 에셋을 만들어 연결하세요.")]
    [SerializeField] private DrawingConfig _drawingConfig;

    [Tooltip("날씨별 보정 수치입니다. 비워 두면 코드의 기본값으로 돕니다 — "
        + "Create > Game > Environment > Weather Config로 에셋을 만들어 연결하세요.")]
    [SerializeField] private WeatherConfig _weatherConfig;

    // 에셋이 연결되지 않았을 때만 만드는 기본값 인스턴스. 기본값을 이 파일에 다시
    // 적어두면 두 곳이 어긋나므로, MapLayoutConfig의 필드 초기값을 그대로 쓴다.
    private MapLayoutConfig _fallbackMapLayout;
    private DrawingConfig _fallbackDrawingConfig;

    private PoolScope _poolScope;
    private GameObject _player;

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

        _poolScope = services.Pools.CreateScope(eSceneId.InGame);

        try
        {
            _poolScope.Register(_poolRegistrations);
            CreateGroundIfMissing(ResolveMapLayout().GroundSize);

            PoolableObject pooledPlayer = _poolScope.Rent(
                ePrefabId.LOCAL_PLAYER);
            _player = pooledPlayer.gameObject;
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
                    "UnityChanVisual 프리팹에 Animator Controller가 연결되지 않았습니다.");
            }

            animator.applyRootMotion = false;

            PlayerAnimatorDriver animatorDriver =
                _player.GetComponent<PlayerAnimatorDriver>();
            animatorDriver.Configure(animator, _playerAnimationConfig);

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
                    "UnityChanPlayer 프리팹에 CameraTarget이 없습니다.");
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

            PlayerInteractor interactor = _player.GetComponent<PlayerInteractor>();
            if (interactor == null)
            {
                interactor = _player.AddComponent<PlayerInteractor>();
            }

            UI_InteractionPrompt promptUI = CreateInteractionPromptUI(services);
            interactor.Configure(inputReader, playerController, promptUI);

            CreateCrosshairUI(services);

            MapLayoutConfig mapLayout = ResolveMapLayout();

            DrawingSliceBootstrap.EnsureBuilt(
                services.Prefabs, mapLayout, _phaseConfig, ResolveDrawingConfig());
            CombatSliceBootstrap.EnsureBuilt(_poolScope, services.Prefabs, mapLayout);
            MapDressingBootstrap.EnsureBuilt(services.Prefabs, mapLayout);
            WhaleBootstrap.EnsureBuilt(services.Prefabs, mapLayout);
            CatBootstrap.EnsureBuilt(services.Prefabs, mapLayout);
            WeatherBootstrap.EnsureBuilt(mapLayout, _weatherConfig);
        }
        catch
        {
            ReleasePlayer();
            throw;
        }
    }

    private void OnDestroy()
    {
        ReleasePlayer();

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
