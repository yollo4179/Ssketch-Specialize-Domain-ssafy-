using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 현재 장착 아이템의 ePrefabId를 비교해 Bat/Gun/Default 상태 전략을 고릅니다.
/// 각 전략은 기존 이동 코드와 같은 CharacterStateMachine의 Enter/Tick/Exit 생명주기를 씁니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class CharacterModeSelector : MonoBehaviour, IAttackable
{
    private readonly Dictionary<ePrefabId, ICharacterModeStrategy> _itemStrategies = new();

    private CharacterModeContext _context;
    private CharacterStateMachine<CharacterModeContext> _stateMachine;
    private ICharacterModeStrategy _defaultStrategy;
    private ICharacterModeStrategy _currentStrategy;
    private ePrefabId _currentItemPrefabId = ePrefabId.NONE;
    private bool _subscribed;
    private bool _configured;
    private bool _observeLocalEquipment;

    public eCharacterMode CurrentMode =>
        _currentStrategy != null ? _currentStrategy.Mode : eCharacterMode.Default;

    public ePrefabId CurrentItemPrefabId => _currentItemPrefabId;

    public void Configure(
        CharacterRig rig,
        PlayerAnimatorDriver animatorDriver,
        PlayerUpperBodyAnimator upperBodyAnimator,
        CharacterModeCatalog catalog,
        bool observeLocalEquipment = true)
    {
        RestoreAndReset();

        _context = new CharacterModeContext(rig, animatorDriver, upperBodyAnimator);
        _stateMachine = new CharacterStateMachine<CharacterModeContext>(_context);
        _defaultStrategy = new DefaultCharacterModeStrategy();
        _itemStrategies.Clear();

        if (catalog != null)
        {
            foreach (CharacterModeDefinition definition in catalog.Definitions)
            {
                if (definition == null || definition.ItemPrefabId == ePrefabId.NONE ||
                    definition.ResolveController(_context.DefaultController) == null)
                {
                    continue;
                }

                if (!_itemStrategies.TryAdd(
                        definition.ItemPrefabId,
                        new ConfiguredCharacterModeStrategy(definition)))
                {
                    Debug.LogWarning(
                        $"CharacterModeCatalog에 {definition.ItemPrefabId}가 중복되어 첫 정의를 사용합니다.",
                        this);
                }
            }
        }

        _stateMachine.Start(_defaultStrategy);
        _currentStrategy = _defaultStrategy;
        _observeLocalEquipment = observeLocalEquipment;
        _configured = true;
        if (_observeLocalEquipment)
        {
            Subscribe();
            SelectForItem(HeldItemUtility.ActiveItemPrefabId);
        }
    }

    private void Update()
    {
        if (_configured)
        {
            _stateMachine.Tick(Time.deltaTime);
        }
    }

    public bool TryUsePrimaryAction(ePrefabId itemPrefabId)
    {
        return _configured
            && HeldItemUtility.IsEquipped
            && itemPrefabId == _currentItemPrefabId
            && TryAttack(itemPrefabId);
    }

    /// <summary>
    /// 네트워크로 확정된 장착 무기를 캐릭터 모드에 반영합니다. 공격을 실행하지 않고
    /// 대기/보행 자세와 손 소켓만 전환합니다.
    /// </summary>
    public void ApplyEquippedItem(ePrefabId itemPrefabId)
    {
        if (!_configured || itemPrefabId == _currentItemPrefabId)
        {
            return;
        }

        SelectForItem(itemPrefabId);
        _context.SetNetworkEquipment(itemPrefabId != ePrefabId.NONE);
    }

    /// <summary>
    /// 로컬 예측 또는 2708 확정 알림이 지정한 무기의 공격 상태를 실행합니다.
    /// 원격 캐릭터는 장착 이벤트를 직접 받지 않으므로 여기서 무기 모드도 함께 맞춥니다.
    /// </summary>
    public bool TryAttack(ePrefabId weaponPrefabId)
    {
        if (!_configured || weaponPrefabId == ePrefabId.NONE)
        {
            return false;
        }

        if (weaponPrefabId != _currentItemPrefabId)
        {
            SelectForItem(weaponPrefabId);
        }

        // 공격 확정이 장착 확정보다 먼저 표시되는 극단적인 순서에서도 상체 자세가
        // 기본 보행으로 남지 않게 합니다. 로컬 Animator는 이 값을 읽지 않습니다.
        _context.SetNetworkEquipment(true);

        return _currentStrategy != null &&
            _currentStrategy.TryUsePrimaryAction(_context);
    }

    public bool TryGetMeleeSocketPose(
        out Transform parent,
        out Vector3 localPosition,
        out Quaternion localRotation)
    {
        if (_configured && _currentStrategy != null)
        {
            return _currentStrategy.TryGetMeleeSocketPose(
                _context, out parent, out localPosition, out localRotation);
        }

        parent = null;
        localPosition = Vector3.zero;
        localRotation = Quaternion.identity;
        return false;
    }

    private void OnEnable()
    {
        if (_configured && _observeLocalEquipment)
        {
            Subscribe();
        }
    }

    private void OnDisable()
    {
        RestoreAndReset();
    }

    private void OnDestroy()
    {
        RestoreAndReset();
    }

    private void SelectForItem(ePrefabId itemPrefabId)
    {
        if (!_configured)
        {
            return;
        }

        _currentItemPrefabId = itemPrefabId;
        ICharacterModeStrategy next = _itemStrategies.TryGetValue(itemPrefabId, out var strategy)
            ? strategy
            : _defaultStrategy;

        _stateMachine.ChangeState(next);
        _currentStrategy = next;
        HeldItemUtility.RefreshMeleeSocket(transform);
    }

    private void Subscribe()
    {
        if (_subscribed)
        {
            return;
        }

        HeldItemUtility.ActiveItemChanged += SelectForItem;
        _subscribed = true;
    }

    private void RestoreAndReset()
    {
        if (_subscribed)
        {
            HeldItemUtility.ActiveItemChanged -= SelectForItem;
            _subscribed = false;
        }

        if (_configured && _stateMachine != null && _defaultStrategy != null)
        {
            _stateMachine.ChangeState(_defaultStrategy);
            _currentStrategy = _defaultStrategy;
        }

        _configured = false;
        _observeLocalEquipment = false;
        _currentItemPrefabId = ePrefabId.NONE;
    }
}
