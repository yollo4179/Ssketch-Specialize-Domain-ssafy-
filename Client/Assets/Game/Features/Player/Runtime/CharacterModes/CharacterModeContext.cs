using System;
using UnityEngine;

/// <summary>캐릭터 모드 상태들이 공유하는 Animator와 CharacterRig 의존성입니다.</summary>
public sealed class CharacterModeContext
{
    private readonly PlayerAnimatorDriver _animatorDriver;
    private readonly PlayerUpperBodyAnimator _upperBodyAnimator;

    public CharacterModeContext(
        CharacterRig rig,
        PlayerAnimatorDriver animatorDriver,
        PlayerUpperBodyAnimator upperBodyAnimator)
    {
        Rig = rig ? rig : throw new ArgumentNullException(nameof(rig));
        Animator = rig.Animator
            ? rig.Animator
            : throw new ArgumentException("CharacterRig에 Animator가 없습니다.", nameof(rig));
        _animatorDriver = animatorDriver
            ? animatorDriver
            : throw new ArgumentNullException(nameof(animatorDriver));
        _upperBodyAnimator = upperBodyAnimator
            ? upperBodyAnimator
            : throw new ArgumentNullException(nameof(upperBodyAnimator));
        DefaultController = Animator.runtimeAnimatorController;
    }

    public CharacterRig Rig { get; }
    public Animator Animator { get; }
    public RuntimeAnimatorController DefaultController { get; }

    public void ApplyAnimatorController(
        RuntimeAnimatorController controller,
        string basicAttackState = null)
    {
        RuntimeAnimatorController next = controller != null ? controller : DefaultController;
        if (Animator.runtimeAnimatorController != next)
        {
            Animator.runtimeAnimatorController = next;
            Animator.applyRootMotion = false;
            Animator.Rebind();
            Animator.Update(0f);
        }

        _animatorDriver.RefreshAnimatorController(basicAttackState);
        _upperBodyAnimator.RefreshAnimatorController();
    }

    public void TriggerBasicAttack()
    {
        _animatorDriver.TriggerBasicAttack();
    }

    public bool TryGetBasicAttackProgress(out float normalizedTime)
    {
        return _animatorDriver.TryGetBasicAttackProgress(out normalizedTime);
    }

    public void SetFullBodyWeaponMode(bool active)
    {
        _upperBodyAnimator.SetFullBodyWeaponMode(active);
    }

    public void SetNetworkEquipment(bool equipped)
    {
        _upperBodyAnimator.SetNetworkEquipment(equipped);
    }
}
