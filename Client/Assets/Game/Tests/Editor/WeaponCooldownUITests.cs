using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class WeaponCooldownUITests
{
    private const string PrefabPath = "Assets/Game/UI/Prefabs/UI_WeaponCooldown.prefab";
    private static readonly MethodInfo UpdateMethod = typeof(UI_WeaponCooldown).GetMethod(
        "Update", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly PropertyInfo CurrentPhaseProperty = typeof(PhaseController).GetProperty(
        nameof(PhaseController.CurrentPhase), BindingFlags.Instance | BindingFlags.Public);

    private readonly List<GameObject> _created = new List<GameObject>();
    private PhaseController _phase;
    private UI_WeaponCooldown _hud;
    private GameObject _body;
    private GameObject _board;
    private Image _weaponIcon;
    private Image _weaponName;
    private GameObject _cooldownBar;
    private GameObject _timerGroup;
    private GameObject _numberGroup;

    [SetUp]
    public void SetUp()
    {
        HeldItemUtility.Reset();
        PlayerActionGate.Reset();

        _phase = PhaseController.Instance;
        _created.Add(_phase.gameObject);
        SetPhase(GamePhase.Night);

        UIRoot root = UIRoot.CreateRuntime(null);
        _created.Add(root.gameObject);
        UIManager manager = new UIManager(root);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab);
        GameObject instance = Object.Instantiate(prefab);
        _created.Add(instance);
        _hud = instance.GetComponent<UI_WeaponCooldown>();
        manager.RegisterAll(new List<UIBase> { _hud });
        manager.Open<UI_WeaponCooldown>();

        _body = Find("Body").gameObject;
        _board = Find("BoardImage").gameObject;
        _weaponIcon = Find("WeaponIconImage").GetComponent<Image>();
        _weaponName = Find("WeaponNameImage").GetComponent<Image>();
        _cooldownBar = Find("CooldownBarFill").gameObject;
        _timerGroup = Find("TimerGroup").gameObject;
        _numberGroup = Find("NumberGroup").gameObject;
    }

    [TearDown]
    public void TearDown()
    {
        HeldItemUtility.Reset();
        PlayerActionGate.Reset();
        for (int i = _created.Count - 1; i >= 0; i--)
        {
            if (_created[i] != null) Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
    }

    [Test]
    public void 밤에_무기를_버리면_주먹_UI로_교체한다()
    {
        var itemObject = new GameObject("TestWeapon");
        _created.Add(itemObject);
        var pistol = new FakeWeapon("권총", ePrefabId.PICKUP_PISTOL);

        HeldItemUtility.NotifyPickedUp(pistol, itemObject);
        Refresh();
        Assert.IsTrue(_body.activeSelf);
        Assert.IsTrue(_weaponIcon.enabled);
        Assert.IsNotNull(_weaponIcon.sprite);
        Assert.IsTrue(_weaponName.enabled);
        Assert.IsNotNull(_weaponName.sprite);
        Assert.IsTrue(_cooldownBar.activeSelf);
        Assert.IsTrue(_timerGroup.activeSelf);
        Assert.IsTrue(_numberGroup.activeSelf);
        Sprite pistolIcon = _weaponIcon.sprite;

        HeldItemUtility.NotifyDropped(pistol);
        Refresh();

        Assert.IsTrue(_body.activeSelf);
        Assert.IsTrue(_board.activeSelf);
        Assert.IsTrue(_weaponIcon.enabled);
        Assert.IsTrue(_weaponIcon.gameObject.activeSelf);
        Assert.That(_weaponIcon.sprite.name, Is.EqualTo("weapon_ui_icon_fist"));
        Assert.AreNotSame(pistolIcon, _weaponIcon.sprite);
        Assert.IsTrue(_weaponName.enabled);
        Assert.IsTrue(_weaponName.gameObject.activeSelf);
        Assert.That(_weaponName.sprite.name, Is.EqualTo("weapon_ui_name_fist"));
        Assert.IsTrue(_cooldownBar.activeSelf);
        Assert.IsTrue(_timerGroup.activeSelf);
        Assert.IsTrue(_numberGroup.activeSelf);
    }

    [Test]
    public void 맨손_공격_후_쿨타임_진행률을_표시한다()
    {
        Refresh();
        float readyWidth = _cooldownBar.GetComponent<RectTransform>().sizeDelta.x;

        PlayerActionGate.NotifyBareHandAttack();
        Refresh();

        Assert.That(_weaponIcon.sprite.name, Is.EqualTo("weapon_ui_icon_fist"));
        Assert.That(_cooldownBar.GetComponent<RectTransform>().sizeDelta.x,
            Is.LessThan(readyWidth));
        Assert.IsTrue(_timerGroup.activeSelf);
        Assert.IsTrue(_numberGroup.activeSelf);
    }

    [Test]
    public void 다른_무기를_얻으면_새_무기_아이콘으로_교체한다()
    {
        var itemObject = new GameObject("TestWeapon");
        _created.Add(itemObject);
        var pistol = new FakeWeapon("권총", ePrefabId.PICKUP_PISTOL);
        var rocketLauncher = new FakeWeapon("로켓런처", ePrefabId.PICKUP_BAZOOKA);

        HeldItemUtility.NotifyPickedUp(pistol, itemObject);
        Refresh();
        Sprite pistolIcon = _weaponIcon.sprite;

        HeldItemUtility.NotifyDropped(pistol);
        Refresh();
        HeldItemUtility.NotifyPickedUp(rocketLauncher, itemObject);
        Refresh();

        Assert.IsTrue(_body.activeSelf);
        Assert.IsTrue(_weaponIcon.enabled);
        Assert.IsNotNull(_weaponIcon.sprite);
        Assert.AreNotSame(pistolIcon, _weaponIcon.sprite);
    }

    [Test]
    public void 밤이_아니면_무기를_들어도_HUD_전체를_숨긴다()
    {
        var itemObject = new GameObject("TestWeapon");
        _created.Add(itemObject);
        var pistol = new FakeWeapon("권총", ePrefabId.PICKUP_PISTOL);
        HeldItemUtility.NotifyPickedUp(pistol, itemObject);

        SetPhase(GamePhase.Day);
        Refresh();
        Assert.IsFalse(_body.activeSelf);

        SetPhase(GamePhase.Night);
        Refresh();
        Assert.IsTrue(_body.activeSelf);
        Assert.IsTrue(_weaponIcon.gameObject.activeSelf);
        Assert.IsTrue(_weaponName.gameObject.activeSelf);

        SetPhase(GamePhase.Morning);
        Refresh();
        Assert.IsFalse(_body.activeSelf);
    }

    private void Refresh()
    {
        Assert.IsNotNull(UpdateMethod);
        UpdateMethod.Invoke(_hud, null);
    }

    private void SetPhase(GamePhase phase)
    {
        Assert.IsNotNull(CurrentPhaseProperty);
        CurrentPhaseProperty.SetValue(_phase, phase);
    }

    private Transform Find(string childName)
    {
        foreach (Transform child in _hud.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName) return child;
        }

        Assert.Fail($"{childName} 오브젝트를 찾지 못했습니다.");
        return null;
    }

    private sealed class FakeWeapon : IHeldItem, IWeaponCooldown
    {
        public FakeWeapon(string displayName, ePrefabId prefabId)
        {
            WeaponDisplayName = displayName;
            ItemPrefabId = prefabId;
        }

        public ePrefabId ItemPrefabId { get; }
        public string WeaponDisplayName { get; }
        public float CooldownDuration => 1f;
        public float CooldownRemaining => 0f;
        public void Drop() => HeldItemUtility.NotifyDropped(this);
        public void DiscardForNightEnd() => HeldItemUtility.NotifyDropped(this);
    }
}
