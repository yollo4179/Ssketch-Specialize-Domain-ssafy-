using System;
using UnityEngine;
// InGameScene 진입 시 로컬 플레이어와 카메라를 런타임에서 조립하는 역할
public sealed class InGameEntryPoint : MonoBehaviour
{
    [SerializeField] private PoolRegistrationInfo[] _poolRegistrations =
        Array.Empty<PoolRegistrationInfo>();
    [SerializeField] private PlayerInputConfig _playerInputConfig;
    [SerializeField] private PlayerMovementConfig _playerMovementConfig;
    [SerializeField] private PlayerAnimationConfig _playerAnimationConfig;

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
        if (_player != null && _poolScope != null)
        {
            _poolScope.Return(_player);
            _player = null;
        }

        _poolScope?.Dispose();
        _poolScope = null;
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
        ground.transform.localScale = new Vector3(30f, 1f, 30f);
    }
}
