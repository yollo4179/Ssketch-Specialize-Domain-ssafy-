using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>Create separate Humanoid players and switch only the game catalog links.</summary>
public static class HumanoidPlayerMigration
{
    private const string PlayerFolder = "Assets/Game/Features/Player/Prefabs/ConceptCharacters/";
    private const string HumanoidPlayerFolder = PlayerFolder + "Humanoid/";
    private const string ModelFolder = "Assets/ThirdParty/Characters/Humanoid/Prefabs/";
    private const string ClipFolder = "Assets/ThirdParty/Characters/Humanoid/Animation/PlayerAnimations/";
    private const string ControllerFolder = "Assets/Game/Features/Player/Animations/Humanoid/";
    private const string ModeCatalogPath = "Assets/Game/Features/Player/Animation/Modes/CharacterModeCatalog.asset";
    private const string PrefabCatalogPath = "Assets/Game/Infrastructure/AssetManagement/Catalogs/PrefabCatalog.asset";
    private const string SourceControllerFolder = "Assets/Game/Features/Player/Animations/ConceptCharacters/";
    private const string SourceModeFolder = "Assets/Game/Features/Player/Animation/Modes/";
    private const string HumanoidUpperBodyMaskPath = "Assets/Game/Features/Player/Animation/UpperBodyMask.mask";

    private static readonly (string player, string model, ePrefabId id)[] Characters =
    {
        ("Pig", "Pig", ePrefabId.LOCAL_PLAYER_PIG),
        ("Dog", "Dog", ePrefabId.LOCAL_PLAYER_DOG),
        ("Cat", "Cat", ePrefabId.LOCAL_PLAYER_CAT),
        ("Chick", "Chick", ePrefabId.LOCAL_PLAYER_CHICK),
        ("Bunny", "Rabbit", ePrefabId.LOCAL_PLAYER_BUNNY_CONCEPT)
    };

    private static readonly Dictionary<string, string> CommonMotions = new Dictionary<string, string>
    {
        { "Idle", "idle" }, { "Walk", "Walk" }, { "PickUp", "PickUp" },
        { "HoldItem", "HoldItem" }, { "Carry", "Carry" }, { "Draw", "Draw" },
        { "BasicAttack", "BatAttack" }
    };

    [MenuItem("Tools/Player/Create Separate Humanoid Players And Connect To Game")]
    public static void Apply()
    {
        try
        {
            ValidateInputs();
            if (!AssetDatabase.IsValidFolder(ControllerFolder))
                AssetDatabase.CreateFolder("Assets/Game/Features/Player/Animations", "Humanoid");
            if (!AssetDatabase.IsValidFolder(HumanoidPlayerFolder))
                AssetDatabase.CreateFolder(PlayerFolder.TrimEnd('/'), "Humanoid");

            AnimatorController defaultController = CreateController(
                SourceControllerFolder + "CatPlayer.controller", ControllerFolder + "Player.controller", null);
            AnimatorController batController = CreateController(
                SourceModeFolder + "Bat/animator_motion_bat_cat.controller",
                ControllerFolder + "PlayerBat.controller", "Bat");
            AnimatorController gunController = CreateController(
                SourceModeFolder + "Gun/animator_motion_gun_cat.controller",
                ControllerFolder + "PlayerGun.controller", "Gun");

            foreach (var character in Characters)
                CreatePlayer(character.player, character.model, defaultController);
            RegisterModes(defaultController, batController, gunController);
            ConnectCatalog();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[HumanoidPlayerMigration] Separate Humanoid players are connected. Legacy prefabs and controllers remain intact. Check Play Mode movement, equipment, attack and camera framing.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            throw;
        }
    }

    private static void ValidateInputs()
    {
        foreach (var character in Characters)
        {
            string playerPath = PlayerFolder + "PF_" + character.player + "Player.prefab";
            string modelPath = ModelFolder + "PF_" + character.model + "_Humanoid.prefab";
            GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(playerPath);
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (player == null || player.GetComponent<CharacterRig>() == null)
                throw new InvalidOperationException("Missing game player prefab or CharacterRig: " + playerPath);
            Animator animator = model != null ? model.GetComponent<Animator>() : null;
            if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                throw new InvalidOperationException("Missing valid Humanoid Avatar: " + modelPath);
        }

        foreach (string clipName in new[] { "idle", "Walk", "PickUp", "HoldItem", "Carry", "Draw", "BatIdle", "BatAttack", "GunplayAttack", "DefendGetHit", "Dizzy" })
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder + clipName + ".anim");
            if (clip == null || !clip.humanMotion)
                throw new InvalidOperationException("Missing Humanoid animation: " + clipName);
        }
        if (AssetDatabase.LoadAssetAtPath<CharacterModeCatalog>(ModeCatalogPath) == null)
            throw new InvalidOperationException("Missing character mode catalog: " + ModeCatalogPath);
        if (AssetDatabase.LoadAssetAtPath<AvatarMask>(HumanoidUpperBodyMaskPath) == null)
            throw new InvalidOperationException("Missing Humanoid upper-body mask: " + HumanoidUpperBodyMaskPath);
        if (AssetDatabase.LoadAssetAtPath<PrefabCatalog>(PrefabCatalogPath) == null)
            throw new InvalidOperationException("Missing prefab catalog: " + PrefabCatalogPath);
        PrefabCatalog prefabCatalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(PrefabCatalogPath);
        SerializedObject catalogSerialized = new SerializedObject(prefabCatalog);
        SerializedProperty entries = catalogSerialized.FindProperty("_entries");
        foreach (var character in Characters)
        {
            bool found = false;
            for (int index = 0; index < entries.arraySize; index++)
                found |= entries.GetArrayElementAtIndex(index).FindPropertyRelative("_id").intValue == (int)character.id;
            if (!found) throw new InvalidOperationException("Missing prefab ID in catalog: " + character.id);
        }
    }

    private static AnimatorController CreateController(string sourcePath, string destinationPath, string mode)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(sourcePath) == null)
            throw new InvalidOperationException("Missing controller: " + sourcePath);
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(destinationPath) == null &&
            !AssetDatabase.CopyAsset(sourcePath, destinationPath))
            throw new InvalidOperationException("Could not create controller: " + destinationPath);

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(destinationPath);
        AnimatorControllerLayer[] layers = controller.layers;
        for (int index = 0; index < layers.Length; index++)
        {
            AnimatorControllerLayer layer = layers[index];
            ReplaceMotions(layer.stateMachine, mode);
            if (layer.name == "UpperBody")
                layer.avatarMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(HumanoidUpperBodyMaskPath);
        }
        controller.layers = layers;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void ReplaceMotions(AnimatorStateMachine machine, string mode)
    {
        foreach (ChildAnimatorState child in machine.states)
        {
            string stateName = child.state.name;
            string clipName = null;
            if (mode == "Bat" && stateName == "Idle") clipName = "BatIdle";
            else if (mode == "Bat" && stateName == "BasicAttack") clipName = "BatAttack";
            else if (mode == "Gun" && stateName == "BasicAttack") clipName = "GunplayAttack";
            else CommonMotions.TryGetValue(stateName, out clipName);
            if (clipName == null) continue;
            child.state.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder + clipName + ".anim");
            EditorUtility.SetDirty(child.state);
        }
        foreach (ChildAnimatorStateMachine child in machine.stateMachines)
            ReplaceMotions(child.stateMachine, mode);
    }

    private static void RegisterModes(RuntimeAnimatorController normal, RuntimeAnimatorController bat, RuntimeAnimatorController gun)
    {
        CharacterModeCatalog catalog = AssetDatabase.LoadAssetAtPath<CharacterModeCatalog>(ModeCatalogPath);
        SerializedObject serialized = new SerializedObject(catalog);
        SerializedProperty definitions = serialized.FindProperty("_definitions");
        for (int index = 0; index < definitions.arraySize; index++)
        {
            SerializedProperty definition = definitions.GetArrayElementAtIndex(index);
            int mode = definition.FindPropertyRelative("_mode").enumValueIndex;
            RuntimeAnimatorController target = mode == (int)eCharacterMode.Bat ? bat :
                mode == (int)eCharacterMode.Gun ? gun : null;
            if (target == null) continue;

            SerializedProperty variants = definition.FindPropertyRelative("_animatorVariants");
            bool found = false;
            for (int variantIndex = 0; variantIndex < variants.arraySize; variantIndex++)
            {
                SerializedProperty variant = variants.GetArrayElementAtIndex(variantIndex);
                if (variant.FindPropertyRelative("_defaultController").objectReferenceValue != normal) continue;
                variant.FindPropertyRelative("_modeController").objectReferenceValue = target;
                found = true;
                break;
            }
            if (found) continue;
            int newIndex = variants.arraySize;
            variants.InsertArrayElementAtIndex(newIndex);
            SerializedProperty added = variants.GetArrayElementAtIndex(newIndex);
            added.FindPropertyRelative("_defaultController").objectReferenceValue = normal;
            added.FindPropertyRelative("_modeController").objectReferenceValue = target;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreatePlayer(string playerName, string modelName, RuntimeAnimatorController controller)
    {
        string legacyPath = PlayerFolder + "PF_" + playerName + "Player.prefab";
        string playerPath = HumanoidPlayerFolder + "PF_" + playerName + "Player_Humanoid.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(playerPath) == null &&
            !AssetDatabase.CopyAsset(legacyPath, playerPath))
            throw new InvalidOperationException("Could not copy player prefab: " + legacyPath);
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "PF_" + modelName + "_Humanoid.prefab");
        GameObject root = PrefabUtility.LoadPrefabContents(playerPath);
        try
        {
            root.name = "PF_" + playerName + "Player_Humanoid";
            CharacterRig rig = root.GetComponent<CharacterRig>();
            Transform oldVisual = rig.VisualRoot;
            LocomotionAnimatorSync oldSync = oldVisual != null ? oldVisual.GetComponent<LocomotionAnimatorSync>() : null;
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            visual.name = playerName + "Visual";
            visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            visual.transform.localScale = Vector3.one;

            Animator animator = visual.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (oldSync != null)
            {
                LocomotionAnimatorSync sync = visual.GetComponent<LocomotionAnimatorSync>();
                if (sync == null) sync = visual.AddComponent<LocomotionAnimatorSync>();
                EditorUtility.CopySerialized(oldSync, sync);
            }

            Transform head = FindBone(animator, HumanBodyBones.Head, "head");
            Transform leftHand = FindBone(animator, HumanBodyBones.LeftHand, "hand_L");
            Transform rightHand = FindBone(animator, HumanBodyBones.RightHand, "hand_R");
            if (head == null || leftHand == null || rightHand == null)
                throw new InvalidOperationException("Missing head or hand bone: " + modelName);

            rig.Rebind(visual.transform, animator, head, leftHand, rightHand);
            SerializedObject rigSerialized = new SerializedObject(rig);
            rigSerialized.FindProperty("_itemGripCorrectionEuler").vector3Value =
                new Vector3(0f, 0f, 180f);
            rigSerialized.ApplyModifiedPropertiesWithoutUndo();
            LocalFirstPersonVisibility visibility = root.GetComponent<LocalFirstPersonVisibility>();
            if (visibility != null)
            {
                SerializedObject serialized = new SerializedObject(visibility);
                serialized.FindProperty("_visualRoot").objectReferenceValue = visual.transform;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            if (oldVisual != null) UnityEngine.Object.DestroyImmediate(oldVisual.gameObject);
            SerializedObject reactionSerialized = new SerializedObject(root.GetComponent<PlayerAnimatorDriver>());
            reactionSerialized.FindProperty("_humanoidHitReactionClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder + "DefendGetHit.anim");
            reactionSerialized.FindProperty("_humanoidStunClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipFolder + "Dizzy.anim");
            reactionSerialized.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.SaveAsPrefabAsset(root, playerPath) == null)
                throw new InvalidOperationException("Could not save Humanoid player: " + playerPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void ConnectCatalog()
    {
        PrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(PrefabCatalogPath);
        SerializedObject serialized = new SerializedObject(catalog);
        SerializedProperty entries = serialized.FindProperty("_entries");
        foreach (var character in Characters)
        {
            GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(
                HumanoidPlayerFolder + "PF_" + character.player + "Player_Humanoid.prefab");
            bool found = false;
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(index);
                if (entry.FindPropertyRelative("_id").intValue != (int)character.id) continue;
                entry.FindPropertyRelative("_prefab").objectReferenceValue = player;
                found = true;
                break;
            }
            if (!found) throw new InvalidOperationException("Missing prefab ID in catalog: " + character.id);
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Transform FindBone(Animator animator, HumanBodyBones bone, string fallbackName)
    {
        Transform humanBone = animator.GetBoneTransform(bone);
        if (humanBone != null) return humanBone;
        foreach (Transform transform in animator.GetComponentsInChildren<Transform>(true))
            if (transform.name == fallbackName) return transform;
        return null;
    }
}
