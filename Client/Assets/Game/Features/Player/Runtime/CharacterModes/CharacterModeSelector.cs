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
                    LogPrinter.LogWarning(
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
    /// 맨손 기본 공격 모션을 재생합니다.
    /// </summary>
    /// <remarks>
    /// <see cref="TryAttack"/>와 달리 모드를 바꾸지 않습니다. 맨손은 이미
    /// <see cref="DefaultCharacterModeStrategy"/>이고, 여기서 SetNetworkEquipment(true)를
    /// 부르면 손에 없는 무기를 든 자세가 됩니다.
    ///
    /// 로컬 예측과 2708 확정 재생이 <b>같은 자리</b>를 씁니다 — 나눠 두면 내 화면과
    /// 남의 화면에서 다른 모션이 나옵니다.
    /// </remarks>
    public bool TryBareHandAttack()
    {
        if (!_configured) return false;

        // 손에 아무것도 없는데 무기 모드가 남아 있을 수 있습니다 — 원격 캐릭터는 장착
        // 확정과 공격 확정이 따로 오고, 순서가 뒤집히면 방망이 자세로 맨손을 휘두릅니다.
        // 공격이 맨손이라는 것은 곧 맨손이라는 뜻이므로 여기서 모드를 맞춥니다.
        if (_currentStrategy == null || _currentStrategy.Mode != eCharacterMode.Default)
        {
            SelectForItem(ePrefabId.NONE);
            _context.SetNetworkEquipment(false);
        }

        return _currentStrategy != null
            && _currentStrategy.TryUsePrimaryAction(_context);
    }

    /// <summary>
    /// 로컬 예측 또는 2708 확정 알림이 지정한 무기의 공격 상태를 실행합니다.
    /// 원격 캐릭터는 장착 이벤트를 직접 받지 않으므로 여기서 무기 모드도 함께 맞춥니다.
    /// </summary>
    public bool TryAttack(ePrefabId weaponPrefabId)
    {
        // 맨손입니다. 2708 이 무기 정의 번호를 그대로 실어 보내므로 그 번호로 갈립니다.
        //
        // NONE(0)도 함께 받습니다. 네트워크로 오는 맨손은 이제 BARE_HAND 이지만,
        // 무기를 들지 않은 로컬 경로가 0을 넘길 수 있고 그 뜻도 "무기 없음"이라
        // 맨손이 맞는 답입니다. 여기서 빠지면 아래로 흘러가
        // SetNetworkEquipment(true)가 불려 <b>손에 없는 무기를 든 자세</b>가 됩니다.
        if (weaponPrefabId == ePrefabId.BARE_HAND || weaponPrefabId == ePrefabId.NONE)
        {
            return TryBareHandAttack();
        }

        if (!_configured)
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
