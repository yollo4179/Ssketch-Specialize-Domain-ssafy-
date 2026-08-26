using UnityEngine;

public interface ICameraViewStrategy
{
    eCameraViewMode Mode { get; }
    void Enter(CameraStrategyContext context);
    void Tick(
        CameraStrategyContext context,
        Quaternion lookRotation,
        float deltaTime);
    void Exit(CameraStrategyContext context);
}
