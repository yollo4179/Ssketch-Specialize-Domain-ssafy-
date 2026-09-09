using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;

public sealed class CharacterModeAnimationTests
{
    private const string ModesRoot = "Assets/Game/Features/Player/Animation/Modes";
    private const string ControllersRoot =
        "Assets/Game/Features/Player/Animations/ConceptCharacters";

    private static readonly ModelSpec[] Models =
    {
        new("Dog", "DogRig"),
        new("Cat", "CatRig"),
        new("Chick", "ChickRig"),
        new("Bunny", "BunnyRig"),
        new("Pig", "PigRig", canonical: true)
    };

    [Test]
    public void 카탈로그는_클럽과_권총을_각_모드에_매핑한다()
    {
        CharacterModeCatalog catalog = AssetDatabase.LoadAssetAtPath<CharacterModeCatalog>(
            ModesRoot + "/CharacterModeCatalog.asset");

        Assert.NotNull(catalog);
        Assert.IsTrue(catalog.TryGet(ePrefabId.PICKUP_CLUB, out CharacterModeDefinition bat));
        Assert.AreEqual(eCharacterMode.Bat, bat.Mode);
        Assert.IsTrue(bat.AttachMeleeSocketToRightHand);

        Assert.IsTrue(catalog.TryGet(ePrefabId.PICKUP_PISTOL, out CharacterModeDefinition gun));
        Assert.AreEqual(eCharacterMode.Gun, gun.Mode);
        Assert.IsFalse(gun.AttachMeleeSocketToRightHand);
        Assert.IsFalse(catalog.TryGet(ePrefabId.PICKUP_BAZOOKA, out _));

        foreach (ModelSpec model in Models)
        {
            AnimatorController original = LoadController(model.DefaultControllerPath);
            Assert.AreEqual(model.BatControllerPath, AssetDatabase.GetAssetPath(
                bat.ResolveController(original)));
            Assert.AreEqual(model.GunControllerPath, AssetDatabase.GetAssetPath(
                gun.ResolveController(original)));
        }
    }

    [Test]
    public void GunMode는_각_모델의_기본상태를_유지하고_공격만_Gunplay를_쓴다()
    {
        foreach (ModelSpec model in Models)
        {
            AnimatorController original = LoadController(model.DefaultControllerPath);
            AnimatorController gun = LoadController(model.GunControllerPath);

            Assert.AreEqual(original.layers.Length, gun.layers.Length, model.Name);
            foreach (ChildAnimatorState originalChild in original.layers[0].stateMachine.states)
            {
                AnimatorState copied = FindBaseState(gun, originalChild.state.name);
                Assert.NotNull(copied, model.Name + "." + originalChild.state.name);
                Assert.AreEqual(
                    AssetDatabase.GetAssetPath(originalChild.state.motion),
                    AssetDatabase.GetAssetPath(copied.motion),
                    model.Name + "." + originalChild.state.name);
            }

            AnimatorState attack = FindBaseState(gun, "BasicAttack");
            Assert.NotNull(attack, model.Name);
            Assert.AreEqual(
                model.GunAttackPath,
                AssetDatabase.GetAssetPath(attack.motion),
                model.Name);
            Assert.IsTrue(gun.layers[0].stateMachine.anyStateTransitions.Any(
                transition => transition.destinationState == attack
                    && transition.canTransitionToSelf
                    && transition.conditions.Any(condition =>
                        condition.parameter == "OnBaseAttack")), model.Name);
        }
    }

    [Test]
    public void BatMode는_PigRig로_리타게팅된_Idle과_공격을_쓴다()
    {
        foreach (ModelSpec model in Models)
        {
            AnimatorController bat = LoadController(model.BatControllerPath);
            Assert.AreEqual(
                model.BatIdlePath,
                AssetDatabase.GetAssetPath(FindBaseState(bat, "Idle").motion),
                model.Name);
            Assert.AreEqual(
                model.BatAttackPath,
                AssetDatabase.GetAssetPath(FindBaseState(bat, "BasicAttack").motion),
                model.Name);
        }
    }

    private static AnimatorController LoadController(string path)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        Assert.NotNull(controller, path);
        return controller;
    }

    private static AnimatorState FindBaseState(AnimatorController controller, string stateName)
    {
        return controller.layers[0].stateMachine.states
            .Select(child => child.state)
            .FirstOrDefault(state => state.name == stateName);
    }

    private sealed class ModelSpec
    {
        public ModelSpec(string name, string rigName, bool canonical = false)
        {
            Name = name;
            string suffix = canonical ? string.Empty : "_" + name.ToLowerInvariant();
            DefaultControllerPath = $"{ControllersRoot}/{name}Player.controller";
            BatControllerPath = $"{ModesRoot}/Bat/animator_motion_bat{suffix}.controller";
            GunControllerPath = $"{ModesRoot}/Gun/animator_motion_gun{suffix}.controller";
            BatIdlePath = canonical
                ? $"{ModesRoot}/Bat/BatIdle_PigRig.anim"
                : $"{ModesRoot}/Bat/BatIdle_{rigName}.anim";
            BatAttackPath = canonical
                ? $"{ModesRoot}/Bat/BatAttack_PigRig.anim"
                : $"{ModesRoot}/Bat/BatAttack_{rigName}.anim";
            GunAttackPath = canonical
                ? $"{ModesRoot}/Gun/GunplayAttack.anim"
                : $"{ModesRoot}/Gun/GunplayAttack_{rigName}.anim";
        }

        public string Name { get; }
        public string DefaultControllerPath { get; }
        public string BatControllerPath { get; }
        public string GunControllerPath { get; }
        public string BatIdlePath { get; }
        public string BatAttackPath { get; }
        public string GunAttackPath { get; }
    }
}
