using UnityEngine;

[CreateAssetMenu(menuName = "Game/Environment/Fall Recovery", fileName = "FallRecoveryConfig")]
public sealed class FallRecoveryConfig : ScriptableObject
{
    [Tooltip("맵 원점 기준 추락 복귀 영역. 정상 지형보다 아래에 둡니다.")]
    [SerializeField] private Bounds _recoveryBounds =
        new Bounds(new Vector3(0f, -130f, 0f), new Vector3(512f, 240f, 512f));
    [Tooltip("중앙 개울을 피해 선택한 평지 위의 복귀 위치입니다.")]
    [SerializeField] private Vector3 _returnLocalPosition = new Vector3(-2f, 0.3f, 4f);

    [Tooltip("복귀시킬 때 거는 기절 시간(초)입니다. 0이면 기절 없이 제자리로만 돌려보냅니다.")]
    [Min(0f)]
    [SerializeField] private float _stunSecondsOnRecovery;

    [Tooltip("복귀 영역에 진입한 뒤 실제로 더 떨어질 거리입니다. 0이면 즉시 복귀합니다.")]
    [SerializeField, Min(0f)] private float _presentationFallDepth;
    public float PresentationFallDepth => _presentationFallDepth;

    public Bounds RecoveryBounds => _recoveryBounds;
    public Vector3 ReturnLocalPosition => _returnLocalPosition;

    /// <summary>
    /// 복귀와 함께 거는 기절입니다.
    /// </summary>
    /// <remarks>
    /// 대기실은 0입니다 — 실수로 떨어진 사람을 벌줄 이유가 없습니다. 메인 맵의 용암은
    /// 다릅니다. 벽을 넘어간 대가가 "제자리로 돌아오기"뿐이면 그게 지름길이 됩니다.
    /// </remarks>
    public float StunSecondsOnRecovery => _stunSecondsOnRecovery;
}
