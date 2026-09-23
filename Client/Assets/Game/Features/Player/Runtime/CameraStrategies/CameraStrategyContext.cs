using System;
using UnityEngine;

public sealed class CameraStrategyContext
{
    private Vector3 _presentationOffset;

    public CameraStrategyContext(
        Transform cameraTransform,
        Transform target,
        LocalFirstPersonVisibility visibility)
    {
        CameraTransform = cameraTransform
            ? cameraTransform
            : throw new ArgumentNullException(
                nameof(cameraTransform), "카메라 Transform이 전달되지 않았습니다.");
        Target = target
            ? target
            : throw new ArgumentNullException(
                nameof(target), "카메라 추적 대상이 전달되지 않았습니다.");
        Visibility = visibility
            ? visibility
            : throw new ArgumentNullException(
                nameof(visibility), "모델 표시 제어기가 전달되지 않았습니다.");
    }

    public Transform CameraTransform { get; }
    public Transform Target { get; }
    public LocalFirstPersonVisibility Visibility { get; }

    /// <summary>
    /// 카메라가 이번 프레임에 따라갈 화면 위치입니다. 게스트 reconcile은 물리 root를
    /// 즉시 고치고 외형만 부드럽게 잇기 때문에, 같은 표시 오프셋을 카메라에도 적용해야
    /// 배경이 스냅샷 주기로 떨리지 않습니다.
    /// </summary>
    public Vector3 TargetPosition => Target.position + _presentationOffset;

    /// <summary>카메라 충돌 검사에서 제외할 로컬 플레이어 계층입니다.</summary>
    public Transform CollisionIgnoreRoot => Target.parent != null ? Target.parent : Target;

    public void SetPresentationOffset(Vector3 offset) => _presentationOffset = offset;
}
