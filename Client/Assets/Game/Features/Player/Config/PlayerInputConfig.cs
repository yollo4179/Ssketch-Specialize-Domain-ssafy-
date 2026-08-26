using UnityEngine;
using UnityEngine.InputSystem;

[CreateAssetMenu(
    fileName = "PlayerInputConfig",
    menuName = "Game/Player/Input Config")]
/// <summary>
/// 플레이어가 사용할 InputActionAsset과 Action 이름을 연결하는 설정 에셋입니다.
/// 키 변경은 코드를 수정하지 않고 PlayerControls.inputactions의 바인딩에서 처리합니다.
/// </summary>
public sealed class PlayerInputConfig : ScriptableObject
{
    [SerializeField] private InputActionAsset _actions;
    [SerializeField] private string _actionMap;
    [SerializeField] private string _moveAction;
    [SerializeField] private string _runAction;
    [SerializeField] private string _jumpAction;
    [SerializeField] private string _attackAction;
    [SerializeField] private string _interactAction;
    [SerializeField] private string _carryAction;
    [SerializeField] private string _pushAction;
    [SerializeField] private string _throwAction;

    public InputActionAsset Actions => _actions;
    public string ActionMap => _actionMap;
    public string MoveAction => _moveAction;
    public string RunAction => _runAction;
    public string JumpAction => _jumpAction;
    public string AttackAction => _attackAction;
    public string InteractAction => _interactAction;
    public string CarryAction => _carryAction;
    public string PushAction => _pushAction;
    public string ThrowAction => _throwAction;
}
