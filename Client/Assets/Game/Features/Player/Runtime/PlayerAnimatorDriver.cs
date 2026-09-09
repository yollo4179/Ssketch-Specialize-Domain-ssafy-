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

    private PlayerAnimationConfig _config;

    /// <summary>기본 공격이 재생되는 레이어입니다. 0이면 레이어 분리를 쓰지 않는 상태라
    /// 가중치 조절을 건너뜁니다.</summary>
    private int _attackLayer;
    private float _attackLayerWeight;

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
        _config = config;
        RefreshAnimatorController();
    }

    /// <summary>
    /// 모드 전략이 RuntimeAnimatorController를 교체한 뒤 상태 해시와 레이어를 다시 맞춥니다.
    /// 모드 전용 공격 상태를 지정하지 않으면 원래 PlayerAnimationConfig 값을 사용합니다.
    /// </summary>
    public void RefreshAnimatorController(string basicAttackStateOverride = null)
    {
        ThrowIfNotConfigured();

        string attackState = string.IsNullOrWhiteSpace(basicAttackStateOverride)
            ? _config.BasicAttackState
            : basicAttackStateOverride;
        _basicAttackStateHash = CreateHash(attackState);
        _attackLayer = Mathf.Clamp(
            _config.BasicAttackLayerIndex, 0, Mathf.Max(0, _animator.layerCount - 1));
        _attackLayerWeight = 0f;

        if (_attackLayer > 0)
        {
            _animator.SetLayerWeight(_attackLayer, 0f);
        }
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

        AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(_attackLayer);
        if (current.fullPathHash == _basicAttackStateHash)
        {
            normalizedTime = current.normalizedTime;
            return true;
        }

        if (_animator.IsInTransition(_attackLayer))
        {
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(_attackLayer);
            if (next.fullPathHash == _basicAttackStateHash)
            {
                normalizedTime = next.normalizedTime;
                return true;
            }
        }

        normalizedTime = 0f;
        return false;
    }

    /// <summary>상체 공격 레이어의 가중치를 스스로 관리합니다.
    ///
    /// 공격이 재생되는 동안만 가중치를 올려 상체가 공격을, 하체가 로코모션을 재생하게
    /// 합니다. 가중치를 항상 1로 두면 공격하지 않을 때도 상체가 그 레이어의 기본 상태에
    /// 묶여 버리므로, 재생 중일 때만 올리고 끝나면 다시 내립니다.
    ///
    /// 레이어를 아직 추가하지 않았다면(인덱스 0) 아무 일도 하지 않으므로, 애니메이터
    /// 작업 전후 모두 안전합니다.</summary>
    private void Update()
    {
        if (_animator == null || _config == null || _attackLayer <= 0)
        {
            return;
        }

        bool isAttacking = TryGetBasicAttackProgress(out _);
        float target = isAttacking ? _config.BasicAttackLayerWeight : 0f;
        float fadeSeconds = _config.BasicAttackLayerFadeSeconds;

        _attackLayerWeight = fadeSeconds > 0f
            ? Mathf.MoveTowards(_attackLayerWeight, target, Time.deltaTime / fadeSeconds)
            : target;

        _animator.SetLayerWeight(_attackLayer, _attackLayerWeight);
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
