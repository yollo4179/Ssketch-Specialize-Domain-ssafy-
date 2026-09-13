using System;
using UnityEngine;
// MyWorldScene 진입 시 로컬 플레이어와 카메라를 런타임에서 조립하는 역할
public sealed class MyWorldEntryPoint : MonoBehaviour
{
    [SerializeField] private PlayerInputConfig _playerInputConfig;
    [SerializeField] private PlayerMovementConfig _playerMovementConfig;
    [SerializeField] private PlayerAnimationConfig _playerAnimationConfig;

    private void Start()
    {
        if (FindFirstObjectByType<OfflinePlayerController>() != null)
        {
            return;
        }

        Camera playerCamera = Camera.main;
        if (playerCamera == null)
        {
            throw new InvalidOperationException("MyWorldScene에 MainCamera가 없습니다.");
        }

        AppServices services = GameInstance.Instance.Services;

        CreateGroundIfMissing();

        GameObject player = services.Prefabs.Create(ePrefabId.LOCAL_PLAYER);
        player.name = "LocalPlayer_UnityChan";
        player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        CharacterController characterController =
            player.GetComponent<CharacterController>();
        CharacterRig rig = player.GetComponent<CharacterRig>();
        rig.ValidateConfiguration();
        Animator animator = rig.Animator;
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            throw new InvalidOperationException(
                "MyWorld 플레이어 Animator 설정이 올바르지 않습니다.");
        }

        animator.applyRootMotion = false;

        PlayerAnimatorDriver animatorDriver =
            player.GetComponent<PlayerAnimatorDriver>();
        animatorDriver.Configure(animator, _playerAnimationConfig);

        PlayerInputReader inputReader =
            player.GetComponent<PlayerInputReader>();
        inputReader.Configure(services.Input, _playerInputConfig, services.Settings);

        CharacterMotor characterMotor = player.GetComponent<CharacterMotor>();
        characterMotor.Configure(
            characterController,
            rig.VisualRoot,
            playerCamera.transform,
            _playerMovementConfig);

        Transform cameraTarget = player.transform.Find("CameraTarget");
        if (cameraTarget == null)
        {
            throw new InvalidOperationException(
                "UnityChanPlayer 프리팹에 CameraTarget이 없습니다.");
        }

        LocalFirstPersonVisibility visibility =
            player.GetComponent<LocalFirstPersonVisibility>();
        visibility.Configure(rig.VisualRoot);

        OfflinePlayerController playerController =
            player.GetComponent<OfflinePlayerController>();
        playerController.Configure(
            inputReader,
            characterMotor,
            animatorDriver,
            _playerAnimationConfig);

        PlayerCameraController cameraController =
            playerCamera.GetComponent<PlayerCameraController>();
        if (cameraController == null)
        {
            cameraController = playerCamera.gameObject.AddComponent<PlayerCameraController>();
        }

        cameraController.Configure(
            playerCamera,
            cameraTarget,
            visibility);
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
