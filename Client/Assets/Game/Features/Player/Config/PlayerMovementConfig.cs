using UnityEngine;

[CreateAssetMenu(
    fileName = "PlayerMovementConfig",
    menuName = "Game/Player/Movement Config")]
/// <summary>
/// 캐릭터 이동 규칙에 사용되는 수치를 모아 둔 설정 데이터입니다.
/// 플레이어 프리팹마다 코드를 복사하지 않고 이 에셋만 교체해 이동감을 조절합니다.
/// </summary>
public sealed class PlayerMovementConfig : ScriptableObject
{
    [SerializeField, Min(0f)] private float _walkSpeed = 4f;
    [SerializeField, Min(0f)] private float _runSpeed = 7f;
    [SerializeField, Min(0f)] private float _rotationSpeed = 14f;
    [SerializeField, Min(0f)] private float _jumpHeight = 1.2f;
    [SerializeField] private float _gravity = -20f;
    [SerializeField] private float _groundedVelocity = -2f;
    [SerializeField, Min(0f)] private float _movementThreshold = 0.001f;

    public float WalkSpeed => _walkSpeed;
    public float RunSpeed => _runSpeed;
    public float RotationSpeed => _rotationSpeed;
    public float JumpHeight => _jumpHeight;
    public float Gravity => _gravity;
    public float GroundedVelocity => _groundedVelocity;
    public float MovementThreshold => _movementThreshold;
}
