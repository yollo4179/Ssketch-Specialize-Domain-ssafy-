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

    /// <summary>
    /// 다음 Tick을 보간 없이 제자리에서 시작합니다.
    ///
    /// 순간이동(귀가 등) 뒤에 부릅니다. 부르지 않으면 3인칭 카메라가 옛 자리에서
    /// 새 자리까지 SmoothDamp로 날아가며 그 사이 지형을 통과합니다.
    /// </summary>
    void Snap();
}
