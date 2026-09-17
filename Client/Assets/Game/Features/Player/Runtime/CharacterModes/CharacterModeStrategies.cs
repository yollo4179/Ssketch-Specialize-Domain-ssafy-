using UnityEngine;

/// <summary>모드에 해당하지 않는 아이템 또는 맨손에서 원래 컨트롤러를 복원합니다.</summary>
public sealed class DefaultCharacterModeStrategy : ICharacterModeStrategy
{
    public eCharacterMode Mode => eCharacterMode.Default;

    public void Enter(CharacterModeContext context)
    {
        context.SetFullBodyWeaponMode(false);
        context.ApplyAnimatorController(context.DefaultController);
    }

    public void Tick(CharacterModeContext context, float deltaTime)
    {
    }

    public void Exit(CharacterModeContext context)
    {
    }

    public bool TryUsePrimaryAction(CharacterModeContext context)
    {
        context.TriggerBasicAttack();
        return true;
    }

    public bool TryGetMeleeSocketPose(
        CharacterModeContext context,
        out Transform parent,
        out Vector3 localPosition,
        out Quaternion localRotation)
    {
        parent = null;
        localPosition = Vector3.zero;
        localRotation = Quaternion.identity;
        return false;
    }
}

/// <summary>카탈로그 정의 하나를 실행하는 Bat/Gun 공통 모드 전략입니다.</summary>
public sealed class ConfiguredCharacterModeStrategy : ICharacterModeStrategy
{
    private const float AttackEnterTimeout = 0.5f;
    private const float AttackExitNormalizedTime = 0.95f;

    private readonly CharacterModeDefinition _definition;
    private bool _attackRequested;
    private bool _attackEntered;
    private float _attackElapsed;

    public ConfiguredCharacterModeStrategy(CharacterModeDefinition definition)
    {
        _definition = definition;
    }

    public eCharacterMode Mode => _definition.Mode;

    public void Enter(CharacterModeContext context)
    {
        ResetAttackLayer(context);
        RuntimeAnimatorController controller =
            _definition.ResolveController(context.DefaultController);
        if (controller == null)
        {
            LogPrinter.LogWarning(
                $"{context.DefaultController.name}에 맞는 {_definition.Mode} Animator 변형이 없습니다.");
        }
        context.ApplyAnimatorController(
            controller,
            _definition.BasicAttackState);
    }

    public void Tick(CharacterModeContext context, float deltaTime)
    {
        if (!_attackRequested)
        {
            return;
        }

        _attackElapsed += deltaTime;
        if (context.TryGetBasicAttackProgress(out float normalizedTime))
        {
            _attackEntered = true;
            if (normalizedTime >= AttackExitNormalizedTime)
            {
                ResetAttackLayer(context);
            }
        }
        else if (_attackEntered || _attackElapsed >= AttackEnterTimeout)
        {
            ResetAttackLayer(context);
        }
    }

    public void Exit(CharacterModeContext context)
    {
        ResetAttackLayer(context);
    }

    public bool TryUsePrimaryAction(CharacterModeContext context)
    {
        if (!_definition.TriggerBasicAttack)
        {
            return false;
        }

        _attackRequested = true;
        _attackEntered = false;
        _attackElapsed = 0f;
        context.SetFullBodyWeaponMode(true);
        context.TriggerBasicAttack();
        return true;
    }

    public bool TryGetMeleeSocketPose(
        CharacterModeContext context,
        out Transform parent,
        out Vector3 localPosition,
        out Quaternion localRotation)
    {
        parent = context.Rig.RightHand;
        localPosition = _definition.MeleeSocketLocalPosition;
        localRotation = _definition.MeleeSocketLocalRotation;
        return _definition.AttachMeleeSocketToRightHand && parent != null;
    }

    private void ResetAttackLayer(CharacterModeContext context)
    {
        _attackRequested = false;
        _attackEntered = false;
        _attackElapsed = 0f;
        context.SetFullBodyWeaponMode(false);
    }
}
