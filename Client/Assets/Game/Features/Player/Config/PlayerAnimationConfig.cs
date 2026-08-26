using UnityEngine;

[CreateAssetMenu(
    fileName = "PlayerAnimationConfig",
    menuName = "Game/Player/Animation Config")]
/// <summary>
/// 상태 로직과 AnimatorController 사이의 파라미터 이름 및 공격 종료 기준을 정의합니다.
/// 다른 모델이나 컨트롤러를 사용할 때 이 에셋을 교체해 코드의 하드코딩을 피합니다.
/// </summary>
public sealed class PlayerAnimationConfig : ScriptableObject
{
    [SerializeField] private string _horizontalParameter;
    [SerializeField] private string _verticalParameter;
    [SerializeField] private string _speedParameter;
    [SerializeField] private string _runParameter;
    [SerializeField] private string _jumpParameter;
    [SerializeField] private string _groundedParameter;
    [SerializeField] private string _basicAttackParameter;
    [SerializeField] private string _basicAttackState;
    [SerializeField, Range(0f, 1f)] private float _attackExitNormalizedTime;
    [SerializeField, Min(0f)] private float _attackEnterTimeout;

    public string HorizontalParameter => _horizontalParameter;
    public string VerticalParameter => _verticalParameter;
    public string SpeedParameter => _speedParameter;
    public string RunParameter => _runParameter;
    public string JumpParameter => _jumpParameter;
    public string GroundedParameter => _groundedParameter;
    public string BasicAttackParameter => _basicAttackParameter;
    public string BasicAttackState => _basicAttackState;
    public float AttackExitNormalizedTime => _attackExitNormalizedTime;
    public float AttackEnterTimeout => _attackEnterTimeout;
}
