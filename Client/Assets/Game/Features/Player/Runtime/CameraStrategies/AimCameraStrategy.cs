using UnityEngine;

/// <summary>
/// 견착 조준 시점입니다. 캐릭터 어깨 너머로 카메라를 바짝 붙여, 완전한 1인칭이 아니면서도
/// 화면 중앙과 탄착점이 사실상 일치하게 만듭니다.
///
/// 배치 규칙(거리·벽 관통 방지·따라가기 감쇠)은 3인칭과 완전히 같고 <b>수치만</b> 다릅니다.
/// 그래서 SphereCast와 SmoothDamp를 다시 쓰지 않고 <see cref="ThirdPersonCameraStrategy"/>에
/// 위임합니다 — 같은 코드를 두 벌 두면 한쪽만 고쳐지고, 벽에 붙었을 때 조준 시점만
/// 카메라가 지형을 뚫는 식으로 갈라집니다.
///
/// 시야각(FOV)은 여기서 만지지 않습니다. 조준을 풀 때도 부드럽게 돌아와야 하는데
/// <see cref="Exit"/>는 한 번만 불리므로 전환을 이어서 그릴 수 없기 때문입니다.
/// FOV는 시점 전환 양쪽을 다 보는 <see cref="PlayerCameraController"/>가 매 프레임 섞습니다.
/// </summary>
public sealed class AimCameraStrategy : ICameraViewStrategy
{
    private readonly ThirdPersonCameraStrategy _placement;

    public AimCameraStrategy(
        float distance,
        Vector3 pivotOffset,
        float collisionRadius,
        LayerMask collisionMask)
    {
        _placement = new ThirdPersonCameraStrategy(
            distance,
            pivotOffset,
            collisionRadius,
            collisionMask);
    }

    public eCameraViewMode Mode => eCameraViewMode.Aim;

    /// <summary>위임 대상의 Enter가 따라가기 속도를 0으로 되돌리므로, 평시 3인칭 위치에서
    /// 어깨 위치까지 미끄러지듯 붙습니다. 순간이동하지 않는 것이 견착처럼 보이는 핵심입니다.</summary>
    public void Enter(CameraStrategyContext context)
    {
        _placement.Enter(context);
    }

    public void Tick(
        CameraStrategyContext context,
        Quaternion lookRotation,
        float deltaTime)
    {
        _placement.Tick(context, lookRotation, deltaTime);
    }

    public void Exit(CameraStrategyContext context)
    {
        _placement.Exit(context);
    }

    public void Snap() => _placement.Snap();
}
