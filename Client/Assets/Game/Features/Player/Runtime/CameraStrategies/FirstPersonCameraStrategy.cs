using UnityEngine;

public sealed class FirstPersonCameraStrategy : ICameraViewStrategy
{
    private readonly Vector3 _localOffset;

    public FirstPersonCameraStrategy(Vector3 localOffset)
    {
        _localOffset = localOffset;
    }

    public eCameraViewMode Mode => eCameraViewMode.FirstPerson;

    public void Enter(CameraStrategyContext context)
    {
        context.Visibility.SetFirstPerson(true);
    }

    public void Tick(
        CameraStrategyContext context,
        Quaternion lookRotation,
        float deltaTime)
    {
        Transform cameraTransform = context.CameraTransform;
        cameraTransform.SetPositionAndRotation(
            context.Target.position + lookRotation * _localOffset,
            lookRotation);
    }

    public void Exit(CameraStrategyContext context)
    {
        context.Visibility.SetFirstPerson(false);
    }
}
