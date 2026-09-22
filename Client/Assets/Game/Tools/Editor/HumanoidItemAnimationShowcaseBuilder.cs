using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Build a visual animation matrix for the seven implemented item definitions.</summary>
public static class HumanoidItemAnimationShowcaseBuilder
{
    private const string ScenePath = "Assets/Game/Tools/Scenes/HumanoidItemAnimationShowcase.unity";
    private const string PrefabFolder = "Assets/Game/Features/Player/Prefabs/ConceptCharacters/Humanoid/";
    private const string WeaponCatalogPath = "Assets/Game/Features/Combat/Config/WeaponCatalog.asset";
    private const string ModeCatalogPath = "Assets/Game/Features/Player/Animation/Modes/CharacterModeCatalog.asset";

    private static readonly string[] PrefabNames =
    {
        "PF_PigPlayer_Humanoid", "PF_DogPlayer_Humanoid", "PF_CatPlayer_Humanoid",
        "PF_ChickPlayer_Humanoid", "PF_BunnyPlayer_Humanoid"
    };
    private static readonly string[] SkinNames = { "돼지", "강아지", "고양이", "병아리", "토끼" };

    [MenuItem("Tools/Player/Build Implemented Item Animation Showcase")]
    public static void BuildAndOpen()
    {
        WeaponCatalog weapons = AssetDatabase.LoadAssetAtPath<WeaponCatalog>(WeaponCatalogPath);
        CharacterModeCatalog modes = AssetDatabase.LoadAssetAtPath<CharacterModeCatalog>(ModeCatalogPath);
        if (weapons == null || modes == null ||
            weapons.Count < (int)NightItemEquipmentBinder.ImplementedItemCount)
        {
            Debug.LogError("[HumanoidItemShowcase] WeaponCatalog or CharacterModeCatalog is missing or incomplete.");
            return;
        }

        for (int i = 0; i < (int)NightItemEquipmentBinder.ImplementedItemCount; i++)
        {
            WeaponDefinition item = weapons.Get(i);
            if (item == null || item.NetworkDefinitionId == ePrefabId.NONE)
            {
                Debug.LogError($"[HumanoidItemShowcase] Implemented item {i} is missing its network definition.");
                return;
            }
        }

        GameObject[] prefabs = new GameObject[PrefabNames.Length];
        for (int i = 0; i < prefabs.Length; i++)
        {
            string path = PrefabFolder + PrefabNames[i] + ".prefab";
            prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            CharacterRig rig = prefabs[i] != null ? prefabs[i].GetComponent<CharacterRig>() : null;
            if (rig == null || rig.VisualRoot == null || rig.Animator == null ||
                rig.Animator.avatar == null || !rig.Animator.avatar.isHuman ||
                rig.Animator.runtimeAnimatorController == null)
            {
                Debug.LogError("[HumanoidItemShowcase] Generate the separate Humanoid players first: " + path);
                return;
            }
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Humanoid item showcase",
                "기존 아이템 애니메이션 테스트 씬을 다시 생성할까요?", "다시 생성", "취소")) return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateStage();
        Camera camera = CreateCamera();
        Animator[] actors = new Animator[prefabs.Length];
        Transform[] hands = new Transform[prefabs.Length];
        Quaternion[] gripCorrections = new Quaternion[prefabs.Length];
        GameObject[] roots = new GameObject[prefabs.Length];

        for (int i = 0; i < prefabs.Length; i++)
        {
            GameObject display = new GameObject(SkinNames[i] + " - " + PrefabNames[i]);
            display.transform.position = new Vector3((i - 2) * 1.8f, 0f, 0f);
            roots[i] = display;

            // The scene uses the exact in-game visual and controller without player input or network scripts.
            GameObject source = PrefabUtility.InstantiatePrefab(prefabs[i]) as GameObject;
            CharacterRig rig = source.GetComponent<CharacterRig>();
            gripCorrections[i] = rig.ItemGripCorrection;
            GameObject visual = Object.Instantiate(rig.VisualRoot.gameObject, display.transform);
            visual.name = "PlayerVisual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            Object.DestroyImmediate(source);

            foreach (MonoBehaviour behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.enabled = false;
            Animator animator = visual.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogError("[HumanoidItemShowcase] Visual Animator is invalid: " + PrefabNames[i]);
                return;
            }
            actors[i] = animator;
            hands[i] = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hands[i] == null)
            {
                Debug.LogError("[HumanoidItemShowcase] Right hand bone is missing: " + PrefabNames[i]);
                return;
            }
        }

        GameObject controls = new GameObject("Humanoid Item Animation Showcase Controls");
        controls.AddComponent<HumanoidItemAnimationShowcase>()
            .Configure(actors, hands, gripCorrections, roots, SkinNames, weapons, modes, camera);

        if (!EditorSceneManager.SaveScene(scene, ScenePath))
        {
            Debug.LogError("[HumanoidItemShowcase] Could not save scene: " + ScenePath);
            return;
        }
        AssetDatabase.Refresh();
        Selection.activeGameObject = controls;
        Debug.Log("[HumanoidItemShowcase] Scene ready: " + ScenePath);
    }

    private static Camera CreateCamera()
    {
        GameObject cameraObject = new GameObject("Showcase Camera");
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.12f, 0.17f, 0.22f);
        camera.fieldOfView = 48f;
        cameraObject.tag = "MainCamera";
        cameraObject.AddComponent<AudioListener>();
        cameraObject.transform.position = new Vector3(0f, 2.1f, 11f);
        cameraObject.transform.LookAt(new Vector3(0f, 1.05f, 0f));
        return camera;
    }

    private static void CreateStage()
    {
        GameObject lightObject = new GameObject("Showcase Light");
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.5f;
        lightObject.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
        RenderSettings.ambientLight = new Color(0.52f, 0.55f, 0.6f);

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Showcase Floor";
        floor.transform.localScale = new Vector3(1.3f, 1f, 0.65f);
        floor.transform.position = new Vector3(0f, -0.035f, 0f);
        Object.DestroyImmediate(floor.GetComponent<Collider>());
    }
}
