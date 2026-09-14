using System;

/// <summary>
/// 플레이어 상태들이 공유하는 의존성과 현재 프레임 입력을 모읍니다.
/// 상태가 Scene 객체를 직접 검색하지 않도록 조립 단계에서 전달합니다.
/// </summary>
public sealed class PlayerStateContext
{
    public PlayerStateContext(
        CharacterMotor motor,
        PlayerAnimatorDriver animator,
        PlayerAnimationConfig animationConfig,
        PoolScope poolScope = null)
    {
        PoolScope = poolScope;
        Motor = motor
            ? motor
            : throw new ArgumentNullException(nameof(motor));
        Animator = animator
            ? animator
            : throw new ArgumentNullException(nameof(animator));
        AnimationConfig = animationConfig
            ? animationConfig
            : throw new ArgumentNullException(nameof(animationConfig));
    }

    public CharacterMotor Motor { get; }
    public PlayerAnimatorDriver Animator { get; }
    public PlayerAnimationConfig AnimationConfig { get; }

    /// <summary>타격 이펙트를 빌릴 Pool입니다. 없으면 이펙트만 생략됩니다.</summary>
    public PoolScope PoolScope { get; }
    public PlayerInputFrame Input { get; private set; }

    public void SetInput(PlayerInputFrame input)
    {
        Input = input;
    }
}
