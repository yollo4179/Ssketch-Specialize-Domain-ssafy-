using System;
using UnityEngine;

/// <summary>
/// 게임 상태를 Animator 파라미터로 번역하는 전용 어댑터입니다.
/// 상태 클래스가 문자열이나 특정 AnimatorController 구조에 직접 의존하지 않게 합니다.
/// </summary>
public sealed class PlayerAnimatorDriver : MonoBehaviour
{
    private Animator _animator;
    private int _horizontalHash;
    private int _verticalHash;
    private int _speedHash;
    private int _runHash;
    private int _jumpHash;
    private int _groundedHash;
    private int _basicAttackHash;
    private int _basicAttackStateHash;

    /// <summary>
    /// 사용할 Animator와 파라미터 이름이 담긴 설정 에셋을 연결합니다.
    /// 다른 캐릭터는 별도의 설정 에셋을 연결하여 같은 드라이버를 재사용할 수 있습니다.
    /// </summary>
    public void Configure(
        Animator animator,
        PlayerAnimationConfig config)
    {
        _animator = animator
            ?? throw new ArgumentNullException(nameof(animator));
        if (config == null)
        {
            throw new ArgumentNullException(nameof(config));
        }

        // Pool에서 재대여된 플레이어가 이전 Animation State를 이어서 재생하지 않게 합니다.
        _animator.Rebind();
        _animator.Update(0f);

        _horizontalHash = CreateHash(config.HorizontalParameter);
        _verticalHash = CreateHash(config.VerticalParameter);
        _speedHash = CreateHash(config.SpeedParameter);
        _runHash = CreateHash(config.RunParameter);
        _jumpHash = CreateHash(config.JumpParameter);
        _groundedHash = CreateHash(config.GroundedParameter);
        _basicAttackHash = CreateHash(config.BasicAttackParameter);
        _basicAttackStateHash = CreateHash(config.BasicAttackState);
    }

    public void SetMovement(Vector2 input, bool isRunning)
    {
        ThrowIfNotConfigured();
        _animator.SetFloat(_horizontalHash, input.x);
        _animator.SetFloat(_verticalHash, input.y);
        _animator.SetFloat(_speedHash, input.sqrMagnitude);
        _animator.SetBool(_runHash, isRunning);
    }

    public void TriggerJump()
    {
        ThrowIfNotConfigured();
        _animator.SetTrigger(_jumpHash);
    }

    public void TriggerGrounded()
    {
        ThrowIfNotConfigured();
        _animator.SetTrigger(_groundedHash);
    }

    public void TriggerBasicAttack()
    {
        ThrowIfNotConfigured();
        _animator.SetTrigger(_basicAttackHash);
    }

    /// <summary>
    /// 기본 공격 상태에 실제로 진입했는지와 재생 진행률을 반환합니다.
    /// 전이 중이면 다음 상태도 검사하므로 공격 상태가 너무 일찍 종료되지 않습니다.
    /// </summary>
    public bool TryGetBasicAttackProgress(out float normalizedTime)
    {
        ThrowIfNotConfigured();

        AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(0);
        if (current.fullPathHash == _basicAttackStateHash)
        {
            normalizedTime = current.normalizedTime;
            return true;
        }

        if (_animator.IsInTransition(0))
        {
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(0);
            if (next.fullPathHash == _basicAttackStateHash)
            {
                normalizedTime = next.normalizedTime;
                return true;
            }
        }

        normalizedTime = 0f;
        return false;
    }

    private void ThrowIfNotConfigured()
    {
        if (_animator == null)
        {
            throw new InvalidOperationException(
                "플레이어 Animator가 연결되지 않았습니다.");
        }
    }

    private static int CreateHash(string parameterName)
    {
        if (string.IsNullOrWhiteSpace(parameterName))
        {
            throw new InvalidOperationException(
                "Animator 파라미터 또는 상태 이름이 비어 있습니다.");
        }

        return Animator.StringToHash(parameterName);
    }
}
