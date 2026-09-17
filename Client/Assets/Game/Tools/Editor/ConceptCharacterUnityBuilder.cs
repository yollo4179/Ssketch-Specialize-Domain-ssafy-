#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>콘셉트 캐릭터 FBX를 프로젝트 표준 컨트롤러와 플레이어 프리팹으로 반입합니다.</summary>
[InitializeOnLoad]
public static class ConceptCharacterUnityBuilder
{
    private const string ModelRoot = "Assets/Game/Features/Player/Models/ConceptCharacters";
    private const string AnimationRoot = "Assets/Game/Features/Player/Animations/ConceptCharacters";
    private const string PrefabRoot = "Assets/Game/Features/Player/Prefabs/ConceptCharacters";
    private const string CatalogPath = "Assets/Game/Infrastructure/AssetManagement/Catalogs/PrefabCatalog.asset";
    private const string AutoRunKey = "SSketch.ConceptCharacters.V3.UnityBuild";

    private sealed class Definition
    {
        public readonly string Name;
        public readonly ePrefabId Id;
        public readonly float AuthoredSpeed;

        public Definition(string name, ePrefabId id, float authoredSpeed)
        {
            Name = name;
            Id = id;
            AuthoredSpeed = authoredSpeed;
        }
    }

    private static readonly Definition[] Definitions =
    {
        new("Dog", (ePrefabId)103, 0.338f),
        new("Cat", (ePrefabId)104, 0.330f),
        new("Chick", (ePrefabId)105, 0.326f),
        new("Bunny", (ePrefabId)106, 0.284f),
        new("Pig", (ePrefabId)107, 0.316f),
    };

    static ConceptCharacterUnityBuilder()
    {
        // 생성물이 이미 있으면 에디터를 열 때마다 컨트롤러/마스크 GUID를 바꾸지 않습니다.
        if (Definitions.All(definition => AssetDatabase.LoadAssetAtPath<GameObject>(
                $"{PrefabRoot}/PF_{definition.Name}Player.prefab") != null)) return;
        if (SessionState.GetBool(AutoRunKey, false)) return;
        SessionState.SetBool(AutoRunKey, true);
        EditorApplication.delayCall += BuildAllSafe;
    }

    [MenuItem("Tools/Characters/Build Concept Characters V3")]
    public static void BuildAllSafe()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            LogPrinter.LogWarning("[ConceptCharacters] Play Mode가 끝난 뒤 다시 실행하세요.");
            return;
        }

        try
        {
            EnsureFolder(AnimationRoot);
            EnsureFolder(PrefabRoot);
            // SaveAndReimport는 자체적으로 동기 임포트를 수행하므로 StartAssetEditing 안에서
            // 호출하면 Unity 6에서 임포트 대기 상태가 길어질 수 있습니다.
            foreach (Definition definition in Definitions)
            {
                ConfigureImporter(definition);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (Definition definition in Definitions)
            {
                BuildCharacter(definition);
            }

            UpdateCatalog();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            LogPrinter.Log(LogTag.ConceptCharacters, "[ConceptCharacters] V3 컨트롤러·마스크·플레이어 프리팹 5종 생성 완료.");
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
        }
    }

    private static void ConfigureImporter(Definition definition)
    {
        string path = $"{ModelRoot}/{definition.Name}.fbx";
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter
            ?? throw new InvalidOperationException($"ModelImporter를 찾지 못했습니다: {path}");
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.importAnimation = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.isReadable = false;

        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            string shortName = ShortClipName(clip.name);
            clip.loopTime = shortName != "PickUp";
            clip.loopPose = shortName is "Walk" or "Idle";
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    private static void BuildCharacter(Definition definition)
    {
        string modelPath = $"{ModelRoot}/{definition.Name}.fbx";
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath)
            ?? throw new InvalidOperationException($"FBX를 읽지 못했습니다: {modelPath}");
        Dictionary<string, AnimationClip> clips = LoadClips(modelPath);

        GameObject visual = PrefabUtility.InstantiatePrefab(model) as GameObject
            ?? throw new InvalidOperationException($"FBX 인스턴스 생성 실패: {definition.Name}");
        visual.name = definition.Name + "Visual";
        visual.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        visual.transform.localScale = Vector3.one;

        try
        {
            AvatarMask mask = BuildMask(definition, visual.transform);
            AnimatorController controller = BuildController(definition, clips, mask);
            GameObject root = BuildPlayerRoot(definition, visual, controller);
            try
            {
                string prefabPath = $"{PrefabRoot}/PF_{definition.Name}Player.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
        catch
        {
            if (visual != null) UnityEngine.Object.DestroyImmediate(visual);
            throw;
        }
    }

    private static Dictionary<string, AnimationClip> LoadClips(string modelPath)
    {
        var result = AssetDatabase.LoadAllAssetsAtPath(modelPath)
            .OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
            .ToDictionary(clip => ShortClipName(clip.name), clip => clip, StringComparer.Ordinal);
        foreach (string required in new[] { "Idle", "Walk", "Carry", "Draw", "HoldItem", "PickUp" })
        {
            if (!result.ContainsKey(required))
                throw new InvalidOperationException($"{modelPath}에 {required} 클립이 없습니다.");
        }
        return result;
    }

    private static string ShortClipName(string value)
    {
        int separator = value.LastIndexOf('|');
        return separator >= 0 ? value[(separator + 1)..] : value;
    }

    private static AnimatorController BuildController(
        Definition definition, IReadOnlyDictionary<string, AnimationClip> clips, AvatarMask mask)
    {
        string path = $"{AnimationRoot}/{definition.Name}Player.controller";
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null)
            AssetDatabase.DeleteAsset(path);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Horizontal", AnimatorControllerParameterType.Float);
        controller.AddParameter("Vertical", AnimatorControllerParameterType.Float);
        controller.AddParameter("OnDash", AnimatorControllerParameterType.Bool);
        controller.AddParameter("OnJump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("OnGround", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("OnBaseAttack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("OnPickUp", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("IsCarrying", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsDrawing", AnimatorControllerParameterType.Bool);
        controller.AddParameter("HasItem", AnimatorControllerParameterType.Bool);
        controller.AddParameter("WalkSpeedMultiplier", AnimatorControllerParameterType.Float);

        AnimatorStateMachine baseMachine = controller.layers[0].stateMachine;
        AnimatorState idle = baseMachine.AddState("Idle");
        idle.motion = clips["Idle"];
        AnimatorState walk = baseMachine.AddState("Walk");
        walk.motion = clips["Walk"];
        walk.speedParameter = "WalkSpeedMultiplier";
        walk.speedParameterActive = true;
        baseMachine.defaultState = idle;
        AddTransition(idle, walk, AnimatorConditionMode.Greater, 0.02f, "Speed");
        AddTransition(walk, idle, AnimatorConditionMode.Less, 0.02f, "Speed");

        controller.AddLayer("UpperBody");
        AnimatorControllerLayer[] layers = controller.layers;
        AnimatorControllerLayer upper = layers[^1];
        upper.avatarMask = mask;
        upper.blendingMode = AnimatorLayerBlendingMode.Override;
        upper.defaultWeight = 0f;
        AnimatorStateMachine upperMachine = upper.stateMachine;
        AnimatorState none = upperMachine.AddState("None");
        AnimatorState carry = upperMachine.AddState("Carry"); carry.motion = clips["Carry"];
        AnimatorState draw = upperMachine.AddState("Draw"); draw.motion = clips["Draw"];
        AnimatorState hold = upperMachine.AddState("HoldItem"); hold.motion = clips["HoldItem"];
        AnimatorState pickUp = upperMachine.AddState("PickUp"); pickUp.motion = clips["PickUp"];
        upperMachine.defaultState = none;
        AddAnyTransition(upperMachine, carry, AnimatorConditionMode.If, 0, "IsCarrying");
        AddAnyTransition(upperMachine, draw, AnimatorConditionMode.If, 0, "IsDrawing");
        AddAnyTransition(upperMachine, hold, AnimatorConditionMode.If, 0, "HasItem");
        AddAnyTransition(upperMachine, pickUp, AnimatorConditionMode.If, 0, "OnPickUp");
        AddTransition(carry, none, AnimatorConditionMode.IfNot, 0, "IsCarrying");
        AddTransition(draw, none, AnimatorConditionMode.IfNot, 0, "IsDrawing");
        AddTransition(hold, none, AnimatorConditionMode.IfNot, 0, "HasItem");
        AnimatorStateTransition finishPickUp = pickUp.AddTransition(none);
        finishPickUp.hasExitTime = true;
        finishPickUp.exitTime = 0.95f;
        finishPickUp.duration = 0.08f;
        controller.layers = layers;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void AddTransition(
        AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float threshold, string parameter)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.12f;
        transition.AddCondition(mode, threshold, parameter);
    }

    private static void AddAnyTransition(
        AnimatorStateMachine machine, AnimatorState to,
        AnimatorConditionMode mode, float threshold, string parameter)
    {
        AnimatorStateTransition transition = machine.AddAnyStateTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.08f;
        transition.canTransitionToSelf = false;
        transition.AddCondition(mode, threshold, parameter);
    }

    private static AvatarMask BuildMask(Definition definition, Transform visual)
    {
        string path = $"{AnimationRoot}/{definition.Name}UpperBody.mask";
        AssetDatabase.DeleteAsset(path);
        var mask = new AvatarMask { name = definition.Name + "UpperBody" };
        mask.AddTransformPath(visual, true);
        for (int index = 0; index < mask.transformCount; index++)
        {
            string transformPath = mask.GetTransformPath(index);
            bool arm = transformPath.EndsWith("arm_L", StringComparison.Ordinal)
                || transformPath.EndsWith("arm_R", StringComparison.Ordinal)
                || transformPath.EndsWith("forearm_L", StringComparison.Ordinal)
                || transformPath.EndsWith("forearm_R", StringComparison.Ordinal)
                || transformPath.EndsWith("hand_L", StringComparison.Ordinal)
                || transformPath.EndsWith("hand_R", StringComparison.Ordinal);
            mask.SetTransformActive(index, arm);
        }
        AssetDatabase.CreateAsset(mask, path);
        return mask;
    }

    private static GameObject BuildPlayerRoot(
        Definition definition, GameObject visual, RuntimeAnimatorController controller)
    {
        var root = new GameObject("PF_" + definition.Name + "Player");
        try
        {
            visual.transform.SetParent(root.transform, false);
            Animator animator = visual.GetComponent<Animator>();
            if (!animator) animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            LocomotionAnimatorSync sync = visual.GetComponent<LocomotionAnimatorSync>();
            if (!sync) sync = visual.AddComponent<LocomotionAnimatorSync>();
            sync.Configure(definition.AuthoredSpeed);
            EditorUtility.SetDirty(sync);

            CharacterController character = root.AddComponent<CharacterController>();
            character.height = 1.65f;
            character.radius = 0.30f;
            character.center = new Vector3(0, 0.855f, 0);
            character.skinWidth = 0.03f;
            character.stepOffset = 0.30f;
            character.minMoveDistance = 0.001f;
            root.AddComponent<PlayerInputReader>();
            root.AddComponent<CharacterMotor>();
            root.AddComponent<PlayerAnimatorDriver>();
            root.AddComponent<OfflinePlayerController>();
            LocalFirstPersonVisibility visibility = root.AddComponent<LocalFirstPersonVisibility>();
            root.AddComponent<PoolableObject>();
            CharacterRig rig = root.AddComponent<CharacterRig>();

            Transform head = FindTransform(visual.transform, "head");
            Transform leftHand = FindTransform(visual.transform, "hand_L");
            Transform rightHand = FindTransform(visual.transform, "hand_R");
            if (head == null || leftHand == null || rightHand == null)
                throw new InvalidOperationException($"{definition.Name}의 head/hand_L/hand_R 본을 찾지 못했습니다.");

            SetObjectReference(visibility, "_visualRoot", visual.transform);
            SetObjectReference(rig, "_visualRoot", visual.transform);
            SetObjectReference(rig, "_animator", animator);
            SetObjectReference(rig, "_head", head);
            SetObjectReference(rig, "_leftHand", leftHand);
            SetObjectReference(rig, "_rightHand", rightHand);

            var cameraTarget = new GameObject("CameraTarget");
            cameraTarget.transform.SetParent(root.transform, false);
            cameraTarget.transform.localPosition = new Vector3(0, 1.35f, 0);
            return root;
        }
        catch
        {
            UnityEngine.Object.DestroyImmediate(root);
            throw;
        }
    }

    private static Transform FindTransform(Transform root, string targetName)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == targetName) return child;
        return null;
    }

    private static void SetObjectReference(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName)
            ?? throw new InvalidOperationException($"{target.GetType().Name}.{propertyName} 직렬화 필드가 없습니다.");
        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void UpdateCatalog()
    {
        PrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(CatalogPath)
            ?? throw new InvalidOperationException("PrefabCatalog.asset을 찾지 못했습니다.");
        var serialized = new SerializedObject(catalog);
        SerializedProperty entries = serialized.FindProperty("_entries");
        foreach (Definition definition in Definitions)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"{PrefabRoot}/PF_{definition.Name}Player.prefab");
            int found = -1;
            for (int index = 0; index < entries.arraySize; index++)
            {
                if (entries.GetArrayElementAtIndex(index).FindPropertyRelative("_id").intValue == (int)definition.Id)
                { found = index; break; }
            }
            if (found < 0)
            {
                found = entries.arraySize;
                entries.InsertArrayElementAtIndex(found);
            }
            SerializedProperty entry = entries.GetArrayElementAtIndex(found);
            entry.FindPropertyRelative("_id").intValue = (int)definition.Id;
            entry.FindPropertyRelative("_prefab").objectReferenceValue = prefab;
            entry.FindPropertyRelative("_resourcesPath").stringValue = string.Empty;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }

    private static void EnsureFolder(string path)
    {
        string current = "Assets";
        foreach (string part in path.Split('/').Skip(1))
        {
            string next = current + "/" + part;
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, part);
            current = next;
        }
    }
}
#endif
