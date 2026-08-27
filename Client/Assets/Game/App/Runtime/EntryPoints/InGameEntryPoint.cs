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
            CreateGroundIfMissing();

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

            PlayerInteractor interactor = _player.GetComponent<PlayerInteractor>();
            if (interactor == null)
            {
                interactor = _player.AddComponent<PlayerInteractor>();
            }

            UI_InteractionPrompt promptUI = CreateInteractionPromptUI(services);
            interactor.Configure(inputReader, playerController, promptUI);

            DrawingSliceBootstrap.EnsureBuilt(services.Prefabs, _phaseConfig);
            CombatSliceBootstrap.EnsureBuilt(_poolScope, services.Prefabs);
            MapDressingBootstrap.EnsureBuilt(services.Prefabs);
            WhaleBootstrap.EnsureBuilt(services.Prefabs);
            CatBootstrap.EnsureBuilt(services.Prefabs);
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

    private static void CreateGroundIfMissing()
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
        ground.transform.localScale = new Vector3(110f, 1f, 110f);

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
