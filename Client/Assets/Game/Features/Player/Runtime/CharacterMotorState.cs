using UnityEngine;

/// <summary>
/// 호스트 snapshot과 클라이언트 reconciliation이 함께 사용할 수 있는 모터 복원 상태입니다.
/// Transform만 되돌리면 중력·넉백이 다음 tick에 달라지므로 내부 속도도 함께 보존합니다.
/// </summary>
public readonly struct CharacterMotorState
{
    public CharacterMotorState(
        Vector3 position,
        float visualYaw,
        Vector3 motorVelocity,
        Vector3 externalVelocity,
        bool isGrounded,
        bool isCarrying)
    {
        Position = position;
        VisualYaw = visualYaw;
        MotorVelocity = motorVelocity;
        ExternalVelocity = externalVelocity;
        IsGrounded = isGrounded;
        IsCarrying = isCarrying;
    }

    public Vector3 Position { get; }
    public float VisualYaw { get; }

    /// <summary>입력 기반 XZ 속도와 중력/점프 Y 속도입니다.</summary>
    public Vector3 MotorVelocity { get; }

    /// <summary>넉백처럼 모터 속도와 별도로 감쇠되는 외력 속도입니다.</summary>
    public Vector3 ExternalVelocity { get; }
    public bool IsGrounded { get; }
    public bool IsCarrying { get; }
}
