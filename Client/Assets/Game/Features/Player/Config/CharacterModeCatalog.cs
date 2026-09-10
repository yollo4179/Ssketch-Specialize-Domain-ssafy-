using System;
using System.Collections.Generic;
using UnityEngine;

public enum eCharacterMode
{
    Default = 0,
    Bat = 1,
    Gun = 2
}

[Serializable]
public sealed class CharacterModeAnimatorVariant
{
    [SerializeField] private RuntimeAnimatorController _defaultController;
    [SerializeField] private RuntimeAnimatorController _modeController;

    public CharacterModeAnimatorVariant(
        RuntimeAnimatorController defaultController,
        RuntimeAnimatorController modeController)
    {
        _defaultController = defaultController;
        _modeController = modeController;
    }

    public RuntimeAnimatorController DefaultController => _defaultController;
    public RuntimeAnimatorController ModeController => _modeController;
}

/// <summary>아이템 번호 하나가 선택할 캐릭터 모드와 Animator 동작을 정의합니다.</summary>
[Serializable]
public sealed class CharacterModeDefinition
{
    [SerializeField] private ePrefabId _itemPrefabId;
    [SerializeField] private eCharacterMode _mode;
    [SerializeField] private CharacterModeAnimatorVariant[] _animatorVariants =
        Array.Empty<CharacterModeAnimatorVariant>();
    [SerializeField] private string _basicAttackState = "Base Layer.BasicAttack";
    [SerializeField] private bool _triggerBasicAttack;
    [SerializeField] private bool _attachMeleeSocketToRightHand;
    [SerializeField] private Vector3 _meleeSocketLocalPosition;
    [SerializeField] private Vector3 _meleeSocketLocalEuler;

    public CharacterModeDefinition(
        ePrefabId itemPrefabId,
        eCharacterMode mode,
        CharacterModeAnimatorVariant[] animatorVariants,
        string basicAttackState,
        bool triggerBasicAttack,
        bool attachMeleeSocketToRightHand,
        Vector3 meleeSocketLocalPosition,
        Vector3 meleeSocketLocalEuler)
    {
        _itemPrefabId = itemPrefabId;
        _mode = mode;
        _animatorVariants = animatorVariants ?? Array.Empty<CharacterModeAnimatorVariant>();
        _basicAttackState = basicAttackState;
        _triggerBasicAttack = triggerBasicAttack;
        _attachMeleeSocketToRightHand = attachMeleeSocketToRightHand;
        _meleeSocketLocalPosition = meleeSocketLocalPosition;
        _meleeSocketLocalEuler = meleeSocketLocalEuler;
    }

    public ePrefabId ItemPrefabId => _itemPrefabId;
    public eCharacterMode Mode => _mode;
    public string BasicAttackState => _basicAttackState;
    public bool TriggerBasicAttack => _triggerBasicAttack;
    public bool AttachMeleeSocketToRightHand => _attachMeleeSocketToRightHand;
    public Vector3 MeleeSocketLocalPosition => _meleeSocketLocalPosition;
    public Quaternion MeleeSocketLocalRotation => Quaternion.Euler(_meleeSocketLocalEuler);

    public RuntimeAnimatorController ResolveController(RuntimeAnimatorController defaultController)
    {
        foreach (CharacterModeAnimatorVariant variant in _animatorVariants)
        {
            if (variant != null && variant.DefaultController == defaultController)
            {
                return variant.ModeController;
            }
        }

        return null;
    }
}

[CreateAssetMenu(
    fileName = "CharacterModeCatalog",
    menuName = "Game/Player/Character Mode Catalog")]
public sealed class CharacterModeCatalog : ScriptableObject
{
    [SerializeField] private CharacterModeDefinition[] _definitions =
        Array.Empty<CharacterModeDefinition>();

    public IReadOnlyList<CharacterModeDefinition> Definitions => _definitions;

    public bool TryGet(ePrefabId itemPrefabId, out CharacterModeDefinition definition)
    {
        foreach (CharacterModeDefinition candidate in _definitions)
        {
            if (candidate != null && candidate.ItemPrefabId == itemPrefabId)
            {
                definition = candidate;
                return true;
            }
        }

        definition = null;
        return false;
    }

#if UNITY_EDITOR
    public void ReplaceDefinitionsForEditor(params CharacterModeDefinition[] definitions)
    {
        _definitions = definitions ?? Array.Empty<CharacterModeDefinition>();
    }
#endif
}
