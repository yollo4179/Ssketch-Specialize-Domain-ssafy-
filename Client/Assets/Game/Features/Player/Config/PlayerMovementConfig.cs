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

    [Tooltip("그림 등 무거운 물체를 든 동안 걷기/달리기 속도에 곱해지는 배율. "
        + "기획서 7.3 임시값 10%에서 테스트 후 30% 감속으로 조정. 맵 크기 확정 후 재조정 필요.")]
    [SerializeField, Range(0.1f, 1f)] private float _carrySpeedMultiplier = 0.7f;

    [Tooltip("3인칭에서 캐릭터가 이동 방향이 아니라 늘 카메라 쪽을 보게 할지입니다. "
        + "끄면(기본) D를 누를 때 화면은 그대로고 캐릭터만 오른쪽으로 돌아 걸어갑니다. "
        + "켜면 슈터처럼 정면을 본 채 옆걸음합니다. 1인칭은 이 값과 무관하게 항상 "
        + "카메라를 봅니다.")]
    [SerializeField] private bool _faceCameraDirection;

    [Tooltip("폭발 등 외력으로 받은 수평 속도가 초당 얼마나 줄어드는지(m/s per second). "
        + "클수록 넉백이 짧게 끝납니다.")]
    [SerializeField, Min(0f)] private float _knockbackDamping = 4f;

    [Tooltip("넉백을 받는 순간, 그 직전까지 달리던 속도를 얼마나 이어받을지입니다. "
        + "이 프로젝트의 이동은 입력 기반이라 관성이 없어서, 0이면 달리던 방향이 무시되고 "
        + "폭발 방향으로만 날아갑니다. 1이면 달리던 속도가 그대로 더해집니다.")]
    [SerializeField, Range(0f, 1f)] private float _knockbackMomentumRetention = 1f;

    public float WalkSpeed => _walkSpeed;
    public float RunSpeed => _runSpeed;
    public float RotationSpeed => _rotationSpeed;
    public float JumpHeight => _jumpHeight;
    public float Gravity => _gravity;
    public float GroundedVelocity => _groundedVelocity;
    public float MovementThreshold => _movementThreshold;
    public float CarrySpeedMultiplier => _carrySpeedMultiplier;
    public bool FaceCameraDirection => _faceCameraDirection;
    public float KnockbackDamping => _knockbackDamping;
    public float KnockbackMomentumRetention => _knockbackMomentumRetention;
}
