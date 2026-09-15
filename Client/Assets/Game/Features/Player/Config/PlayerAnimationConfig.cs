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

    [Header("피격/기절 시험 모션")]
    [Tooltip("기절이 시작될 때 먼저 짧게 보여 줄 피격 반응 클립입니다.")]
    [SerializeField] private AnimationClip _hitReactionClip;
    [Tooltip("피격 반응 직후 기절이 끝날 때까지 보여 줄 클립입니다.")]
    [SerializeField] private AnimationClip _stunClip;
    [Tooltip("피격 클립을 보여 준 뒤 기절 클립으로 넘어가기까지의 시간입니다.")]
    [SerializeField, Min(0f)] private float _hitReactionLeadSeconds = 0.2f;
    [Tooltip("아이템 번호별 Animator/공격/손 소켓 전략입니다. 비어 있으면 기본 모드만 사용합니다.")]
    [SerializeField] private CharacterModeCatalog _characterModeCatalog;
    [SerializeField, Range(0f, 1f)] private float _attackExitNormalizedTime;
    [SerializeField, Min(0f)] private float _attackEnterTimeout;

    [Tooltip("기본 공격이 재생되는 Animator 레이어 번호입니다. 상체 마스크 레이어를 "
        + "추가하면 그 번호로 바꾸세요. 레이어가 하나뿐이면 0입니다.")]
    [SerializeField, Min(0)] private int _basicAttackLayerIndex;

    [Tooltip("공격 중 상체 레이어에 줄 가중치입니다. 레이어 번호가 0이면 무시됩니다.")]
    [SerializeField, Range(0f, 1f)] private float _basicAttackLayerWeight = 1f;

    [Tooltip("상체 레이어 가중치가 0에서 1까지 오르내리는 데 걸리는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float _basicAttackLayerFadeSeconds = 0.1f;

    public string HorizontalParameter => _horizontalParameter;
    public string VerticalParameter => _verticalParameter;
    public string SpeedParameter => _speedParameter;
    public string RunParameter => _runParameter;
    public string JumpParameter => _jumpParameter;
    public string GroundedParameter => _groundedParameter;
    public string BasicAttackParameter => _basicAttackParameter;
    public string BasicAttackState => _basicAttackState;
    public AnimationClip HitReactionClip => _hitReactionClip;
    public AnimationClip StunClip => _stunClip;
    public float HitReactionLeadSeconds => _hitReactionLeadSeconds;
    public CharacterModeCatalog CharacterModeCatalog => _characterModeCatalog;
    public float AttackExitNormalizedTime => _attackExitNormalizedTime;
    public float AttackEnterTimeout => _attackEnterTimeout;
    public int BasicAttackLayerIndex => _basicAttackLayerIndex;
    public float BasicAttackLayerWeight => _basicAttackLayerWeight;
    public float BasicAttackLayerFadeSeconds => _basicAttackLayerFadeSeconds;
}
