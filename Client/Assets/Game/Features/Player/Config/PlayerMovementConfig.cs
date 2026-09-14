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

    // 운반 감속 배율은 여기 두지 않습니다. 같은 값이 와이어(basis point)로도 나가야 해서
    // 두 곳에 적어 두었더니 한쪽만 고쳐질 자리가 됐습니다. 정의는 PaintingLedger 한 곳입니다.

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

    [Header("경사")]
    [Tooltip("이 각도를 넘는 경사에서는 미끄러집니다. CharacterController.slopeLimit(45도)와 "
        + "같은 값을 기본으로 둡니다 — 오를 수 있는 경사와 서 있을 수 있는 경사를 하나의 "
        + "기준으로 묶으면 규칙이 단순해집니다. 이 각도 이하의 완만한 경사에서는 미끄러지지 "
        + "않습니다.")]
    [SerializeField, Range(0f, 89f)] private float _slideSlopeLimit = 45f;

    [Tooltip("미끄러질 때 경사면 마찰입니다. 0이면 중력 성분 그대로 가속하고, 값이 클수록 "
        + "덜 미끄러집니다(초당 감속 m/s).")]
    [SerializeField, Min(0f)] private float _slideFriction = 2f;

    [Tooltip("완만한 경사·평지에 도달했을 때 남은 미끄럼 속도를 지우는 감속도(m/s2)입니다. "
        + "경사 마찰과 같은 값을 쓰면 평지에서 몇 초나 미끄러집니다 — 발이 땅을 잡는 것은 "
        + "경사를 뒤밀던 힘과 다른 일이므로 따로 둡니다.")]
    [SerializeField, Min(0f)] private float _slideStopDeceleration = 30f;

    [Tooltip("미끄러지는 급경사에서 점프가 경사면 바깥으로 튀는 정도입니다. 0이면 경사와 "
        + "무관하게 똑바로 위로 뛰고, 1이면 지면 법선 방향 그대로 뛰어 튕겨 나가는 느낌이 "
        + "강합니다. 값이 클수록 뛰어오르는 높이는 낮아지고 비탈 밖으로 밀려나는 거리는 "
        + "길어집니다. "
        + "약 0.5 아래로 내리면 공중에서 오르막 키를 계속 누르고 있을 때 45~55도 구간에서 "
        + "점프 연타로 경사를 오를 수 있게 됩니다. 경계는 AirAcceleration / |Gravity| 로 "
        + "정해지므로(현재 8/20), 더 낮추고 싶으면 AirAcceleration 을 함께 낮춰야 합니다.")]
    [SerializeField, Range(0f, 1f)] private float _slopeJumpNormalBlend = 0.5f;

    [Tooltip("가장 가파른 곳에서의 점프 높이 배율입니다. SlideSlopeLimit 에서 1배로 "
        + "시작해 SlopeJumpFalloffDegrees 만큼 더 가파른 지점에서 이 값에 도달합니다. "
        + "1이면 이 기능이 꺼집니다. 비탈 밖으로 튕겨 나가는 거리도 함께 줄어듭니다 — "
        + "튕김은 배율의 제곱에 비례합니다. "
        + "SlopeJumpNormalBlend 와 달리 이 값은 아무리 낮춰도 점프 연타로 경사를 오를 수 "
        + "있게 되지 않습니다. 도약의 방향(수직 대 수평의 비율)은 그대로이고 크기만 "
        + "줄어들기 때문입니다.")]
    [SerializeField, Range(0f, 1f)] private float _slopeJumpMinHeightScale = 0.5f;

    [Tooltip("점프 높이가 최소 배율까지 떨어지는 데 걸리는 각도 폭입니다. SlideSlopeLimit "
        + "에서 시작해 이만큼 더 가파르면 SlopeJumpMinHeightScale 에 도달하고, 그보다 "
        + "가파른 곳은 모두 같습니다.\n"
        + "이 값이 실제 체감을 좌우합니다. 맵의 경사는 대부분 45~65도에 몰려 있으므로, "
        + "45도에서 90도까지 넓게 펴면 배율이 거의 변하지 않아 아무리 조절해도 티가 나지 "
        + "않습니다. 좁힐수록 조금만 가팔라져도 점프가 확 낮아집니다.")]
    [SerializeField, Range(1f, 45f)] private float _slopeJumpFalloffDegrees = 20f;

    [Tooltip("미끄러지는 속도의 상한(m/s)입니다. 가파른 경사에서 무한정 빨라지지 않게 합니다.")]
    [SerializeField, Min(0f)] private float _maxSlideSpeed = 12f;

    [Header("지상 가속")]
    [Tooltip("지상에서 목표 속도까지 붙는 가속도(m/s2)입니다. 0이면 예전처럼 키를 누른 "
        + "즉시 목표 속도에 도달합니다. 12면 정지에서 달리기(7m/s)까지 약 0.6초, "
        + "걷기에서 달리기까지 약 0.25초 걸립니다.")]
    [SerializeField, Min(0f)] private float _groundAcceleration = 12f;

    [Tooltip("지상에서 목표 속도까지 줄어드는 감속도(m/s2)입니다. 가속과 따로 두는 이유는 "
        + "멈추는 맛이 달라서입니다 — 가속을 자연스럽게 낮추면 감속까지 느려져 키를 떼도 "
        + "한참 미끄러집니다. 40이면 달리기에서 정지까지 약 0.18초입니다.")]
    [SerializeField, Min(0f)] private float _groundDeceleration = 40f;

    [Header("공중")]
    [Tooltip("공중에서 입력 방향으로 붙는 가속도(m/s2)입니다. 0이면 뜨기 직전의 속도와 "
        + "방향을 그대로 유지합니다. 값이 클수록 공중 조작이 세집니다 — 지상 속도를 "
        + "넘지는 못하며, 입력이 없으면 관성을 그대로 둡니다.")]
    [SerializeField, Min(0f)] private float _airAcceleration = 8f;

    public float WalkSpeed => _walkSpeed;

    public float RunSpeed => _runSpeed;
    public float RotationSpeed => _rotationSpeed;
    public float JumpHeight => _jumpHeight;
    public float Gravity => _gravity;
    public float GroundedVelocity => _groundedVelocity;
    public float MovementThreshold => _movementThreshold;
    /// <summary>
    /// 그림을 든 동안 걷기·달리기 속도에 곱하는 배율입니다.
    /// </summary>
    /// <remarks>
    /// <b>정의는 <see cref="PaintingLedger.CarryMoveSpeedRateBp"/> 한 곳</b>입니다. 같은 감속이
    /// 스냅샷의 <c>MoveSpeedRateBp</c>로 게스트에게도 나가야 하는데, 예전에는 이 설정 에셋과
    /// 원장 상수 두 곳에 같은 숫자가 적혀 있어 한쪽만 고쳐질 수 있었습니다.
    /// </remarks>
    public float CarrySpeedMultiplier => PaintingLedger.CarryMoveSpeedRateBp / 10000f;
    public bool FaceCameraDirection => _faceCameraDirection;
    public float SlideSlopeLimit => _slideSlopeLimit;
    public float SlideFriction => _slideFriction;
    public float MaxSlideSpeed => _maxSlideSpeed;
    public float AirAcceleration => _airAcceleration;
    public float GroundAcceleration => _groundAcceleration;
    public float GroundDeceleration => _groundDeceleration;
    public float SlideStopDeceleration => _slideStopDeceleration;
    public float SlopeJumpNormalBlend => _slopeJumpNormalBlend;
    public float SlopeJumpMinHeightScale => _slopeJumpMinHeightScale;
    public float SlopeJumpFalloffDegrees => _slopeJumpFalloffDegrees;
    public float KnockbackDamping => _knockbackDamping;
    public float KnockbackMomentumRetention => _knockbackMomentumRetention;
}
