using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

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

    private PlayableGraph _reactionGraph;
    private AnimationClipPlayable _reactionPlayable;
    private double _reactionClipLength;
    private bool _isStunned;

    /// <summary>머리 위 기절 표시입니다. 처음 기절할 때 한 번 답니다.</summary>
    private StunReaction _stunReaction;
    private bool _playingStunClip;
    private float _stunClipStartsAt;

    private PlayerAnimationConfig _config;
    [SerializeField] private AnimationClip _humanoidHitReactionClip;
    [SerializeField] private AnimationClip _humanoidStunClip;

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
    /// 기절 시작에는 현재 캐릭터 리그용 피격 모션을 짧게 보여 준 뒤 기절 모션으로
    /// 넘기고, 종료에는 현재 장비 Controller를 다시 활성화합니다. 서버 상태가 아니라
    /// 표시만 담당합니다.
    /// </summary>
    public void SetStunned(bool stunned)
    {
        ThrowIfNotConfigured();
        if (_isStunned == stunned) return;

        _isStunned = stunned;

        // 머리 위 기절 표시도 여기서 함께 켜고 끕니다.
        //
        // <b>여기가 유일한 합류점입니다.</b> 기절한 캐릭터가 화면에 보이는 경로는 셋인데
        // (내 캐릭터 예측, 호스트가 도는 남의 캐릭터, 게스트가 보는 남의 캐릭터) 셋 다
        // 이 메서드를 부릅니다. 스폰 자리마다 따로 붙이면 한 곳을 빠뜨렸을 때
        // "어떤 사람만 기절 표시가 없다"가 되고, 그것은 눈으로 재현하기 전에는
        // 드러나지 않습니다.
        //
        // 이 메서드는 상태가 <b>바뀔 때만</b> 몸통까지 옵니다(위 early return). 그래서
        // 여기서 컴포넌트를 찾아도 매 프레임 비용이 아닙니다.
        if (_stunReaction == null) _stunReaction = StunReaction.Install(gameObject);
        if (_stunReaction != null) _stunReaction.SetStunned(stunned);

        if (!stunned)
        {
            StopReaction(restoreController: true);
            return;
        }

        AnimationClip hit = _humanoidHitReactionClip != null
            ? _humanoidHitReactionClip
            : _config.HitReactionClip;
        if (hit != null)
        {
            PlayReaction(hit);
            _playingStunClip = false;
            _stunClipStartsAt = Time.unscaledTime + Mathf.Min(
                Mathf.Max(0f, _config.HitReactionLeadSeconds),
                Mathf.Max(0.01f, hit.length));
        }
        else
        {
            PlayStunClip();
        }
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
        if (_isStunned && !_playingStunClip && Time.unscaledTime >= _stunClipStartsAt)
            PlayStunClip();

        // 기절 클립이 Loop로 임포트되어 있어도 동작을 반복하지 않도록 마지막 자세에서
        // 재생 시간을 멈춥니다.
        if (_playingStunClip && _reactionPlayable.IsValid() &&
            _reactionPlayable.GetTime() >= _reactionClipLength)
        {
            _reactionPlayable.SetTime(_reactionClipLength);
            _reactionPlayable.SetSpeed(0d);
        }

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

    private void PlayStunClip()
    {
        AnimationClip stun = _humanoidStunClip != null
            ? _humanoidStunClip
            : _config.StunClip;
        if (stun != null) PlayReaction(stun);
        _playingStunClip = true;
    }

    private void PlayReaction(AnimationClip clip)
    {
        StopReaction(restoreController: false);

        _reactionGraph = PlayableGraph.Create($"PlayerReaction_{GetInstanceID()}");
        _reactionGraph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
        AnimationPlayableOutput output = AnimationPlayableOutput.Create(
            _reactionGraph, "PlayerReaction", _animator);
        _reactionPlayable = AnimationClipPlayable.Create(_reactionGraph, clip);
        _reactionPlayable.SetApplyFootIK(false);
        _reactionPlayable.SetApplyPlayableIK(false);
        _reactionClipLength = Math.Max(0.01, clip.length);
        output.SetSourcePlayable(_reactionPlayable);
        _reactionGraph.Play();
    }

    private void StopReaction(bool restoreController)
    {
        if (_reactionGraph.IsValid()) _reactionGraph.Destroy();
        _reactionPlayable = default;
        _reactionClipLength = 0d;
        _playingStunClip = false;

        if (!restoreController || _animator == null) return;

        // Playable이 Animator 출력을 소유하던 동안에도 장비 모드가 바뀔 수 있으므로,
        // 캐시가 아니라 현재 runtimeAnimatorController를 그대로 다시 시작합니다.
        _animator.Rebind();
        _animator.Update(0f);
        _attackLayerWeight = 0f;
    }

    private void OnDisable()
    {
        if (_reactionGraph.IsValid()) _reactionGraph.Destroy();
        _reactionPlayable = default;
        _reactionClipLength = 0d;
        _isStunned = false;
        _playingStunClip = false;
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
