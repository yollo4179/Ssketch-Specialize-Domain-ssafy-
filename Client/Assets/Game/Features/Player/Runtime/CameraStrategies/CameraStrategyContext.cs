using System;
using UnityEngine;

public sealed class CameraStrategyContext
{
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
}
