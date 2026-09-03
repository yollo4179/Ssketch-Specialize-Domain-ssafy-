using UnityEngine;

/// <summary>
/// 이동 동기화 수치입니다. 코드에 숫자를 박지 않고 여기서 조정합니다.
/// </summary>
[CreateAssetMenu(fileName = "PlayerNetworkConfig", menuName = "Game/PlayerMovement/Player Network Config")]
public sealed class PlayerNetworkConfig : ScriptableObject
{
    [Header("송신")]
    [Tooltip("로컬 상태를 초당 몇 번 보낼지입니다. 명세 기준 30Hz입니다.")]
    [SerializeField, Range(5f, 60f)] private float _sendHz = 30f;

    [Header("보간")]
    [Tooltip("얼마나 과거를 그릴지입니다. 이 값이 클수록 부드럽지만 반응이 늦습니다. "
        + "Jira 기준 66~100ms입니다 — snapshot 두세 개가 항상 앞서 있어야 보간할 수 있습니다.")]
    [SerializeField, Range(0.03f, 0.25f)] private float _interpolationDelaySeconds = 0.08f;

    [Tooltip("다음 snapshot이 늦을 때 최신 속도로 밀어 볼 최대 시간입니다. "
        + "이 시간을 넘으면 외삽을 멈추고 마지막 위치에 세웁니다 — 유실 시 순간이동보다 "
        + "제한적 보정이라는 Jira 요구입니다.")]
    [SerializeField, Range(0f, 0.5f)] private float _maximumExtrapolationSeconds = 0.15f;

    [Tooltip("이 거리보다 멀리 튀는 갱신은 보간하지 않고 즉시 붙입니다. "
        + "순간이동이나 리스폰이 고무줄처럼 끌려가지 않게 합니다.")]
    [SerializeField, Min(0.5f)] private float _snapDistance = 4f;

    [Header("애니메이션")]
    [Tooltip("원격 Animator의 Speed 파라미터를 정규화할 기준 속력입니다. "
        + "보통 PlayerMovementConfig의 RunSpeed와 같게 둡니다.")]
    [SerializeField, Min(0.1f)] private float _animatorReferenceSpeed = 7f;

    [Tooltip("이 속력 아래는 정지로 봅니다. 미세한 잔여 속도로 걷기 모션이 떨리는 것을 막습니다.")]
    [SerializeField, Min(0f)] private float _animatorIdleThreshold = 0.15f;

    public float SendHz => _sendHz;
    public float InterpolationDelaySeconds => _interpolationDelaySeconds;
    public float MaximumExtrapolationSeconds => _maximumExtrapolationSeconds;
    public float SnapDistance => _snapDistance;
    public float AnimatorReferenceSpeed => _animatorReferenceSpeed;
    public float AnimatorIdleThreshold => _animatorIdleThreshold;

    /// <summary>
    /// 에셋을 아직 만들지 않았을 때 쓰는 기본값 인스턴스입니다. 맵/드로잉 설정이
    /// 하는 것과 같은 방식으로, 에셋이 없다고 기능이 죽지 않게 합니다.
    /// </summary>
    public static PlayerNetworkConfig CreateDefault()
    {
        PlayerNetworkConfig config = CreateInstance<PlayerNetworkConfig>();
        config.name = "PlayerNetworkConfig (기본값)";
        return config;
    }
}
