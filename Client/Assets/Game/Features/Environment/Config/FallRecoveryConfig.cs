using UnityEngine;

[CreateAssetMenu(menuName = "Game/Environment/Fall Recovery", fileName = "FallRecoveryConfig")]
public sealed class FallRecoveryConfig : ScriptableObject
{
    [Tooltip("맵 원점 기준 추락 복귀 영역. 정상 지형보다 아래에 둡니다.")]
    [SerializeField] private Bounds _recoveryBounds =
        new Bounds(new Vector3(0f, -130f, 0f), new Vector3(512f, 240f, 512f));
    [Tooltip("중앙 개울을 피해 선택한 평지 위의 복귀 위치입니다.")]
    [SerializeField] private Vector3 _returnLocalPosition = new Vector3(-2f, 0.3f, 4f);

    public Bounds RecoveryBounds => _recoveryBounds;
    public Vector3 ReturnLocalPosition => _returnLocalPosition;
}
