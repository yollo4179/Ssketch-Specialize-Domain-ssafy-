using System;
using UnityEngine;

/// <summary>
/// 로컬 플레이어의 입력 스냅샷을 상태 머신에 전달하는 실행 진입점입니다.
/// 키 판정, 이동 계산, 애니메이션 처리는 각각 전용 객체에 위임합니다.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class OfflinePlayerController : MonoBehaviour
{
    /// <summary>맨손 기본 공격(BasicAttack) 상태 전환을 막습니다. 총/바주카를 든 채로
    /// 발사하려고 좌클릭하면, 같은 좌클릭이 BasicAttack 액션에도 동시에 들어가 캐릭터가
    /// 맨손 공격 애니메이션으로 전환되면서 이동이 멈추는 문제가 있었다 — 무기를 든
    /// 동안은 상위 Feature(Combat)가 이 값을 true로 켜서 그 전환을 막는다.</summary>
    public static bool SuppressBasicAttack { get; set; }

    private PlayerInputReader _inputReader;
    private PlayerStateContext _stateContext;
    private CharacterStateMachine<PlayerStateContext> _stateMachine;

    /// <summary>
    /// EntryPoint가 생성한 입력, 이동, 애니메이션 객체를 조립합니다.
    /// 이 메서드 호출 후부터 Update가 현재 상태만 실행합니다.
    /// </summary>
    public void Configure(
        PlayerInputReader inputReader,
        CharacterMotor motor,
        PlayerAnimatorDriver animatorDriver,
        PlayerAnimationConfig animationConfig)
    {
        _inputReader = inputReader
            ? inputReader
            : throw new ArgumentNullException(nameof(inputReader));

        _stateContext = new PlayerStateContext(
            motor,
            animatorDriver,
            animationConfig);
        _stateMachine = new CharacterStateMachine<PlayerStateContext>(
            _stateContext);

        var groundedState = new PlayerGroundedState(_stateMachine);
        var airborneState = new PlayerAirborneState(_stateMachine);
        var attackState = new PlayerBasicAttackState(_stateMachine);

        groundedState.BindTransitions(airborneState, attackState);
        airborneState.BindTransitions(groundedState);
        attackState.BindTransitions(groundedState, airborneState);

        _stateMachine.Start(groundedState);
    }

    private void Start()
    {
        if (_inputReader == null || _stateContext == null
            || _stateMachine == null)
        {
            throw new InvalidOperationException(
                "OfflinePlayerController가 조립되지 않았습니다.");
        }
    }

    private void Update()
    {
        if (_stateMachine == null)
        {
            return;
        }

        _stateContext.SetInput(_inputReader.ReadFrame());
        _stateMachine.Tick(Time.deltaTime);
    }
}
