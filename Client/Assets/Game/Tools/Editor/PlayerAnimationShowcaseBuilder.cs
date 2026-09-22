using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>실제 플레이어 프리팹의 외형만 사용해 네트워크와 입력 없이 재생하는 테스트 씬을 만듭니다.</summary>
public static class PlayerAnimationShowcaseBuilder
{
    private const string ScenePath = "Assets/Game/Tools/Scenes/PlayerAnimationShowcase.unity";
    private const string PrefabFolder = "Assets/Game/Features/Player/Prefabs/ConceptCharacters/";
    private const string ConfigPath = "Assets/Game/Features/Player/Config/PlayerAnimationConfig.asset";
    private const string SkinCatalogPath = "Assets/Game/Features/Player/Config/CharacterSkinCatalog.asset";

    private static readonly string[] PrefabNames =
        { "PF_PigPlayer", "PF_DogPlayer", "PF_CatPlayer", "PF_ChickPlayer", "PF_BunnyPlayer" };
    private static readonly string[] SkinNames = { "돼지", "강아지", "고양이", "병아리", "토끼" };
    private static readonly ePrefabId[] SkinIds =
        { ePrefabId.LOCAL_PLAYER_PIG, ePrefabId.LOCAL_PLAYER_DOG, ePrefabId.LOCAL_PLAYER_CAT,
          ePrefabId.LOCAL_PLAYER_CHICK, ePrefabId.LOCAL_PLAYER_BUNNY_CONCEPT };

    [MenuItem("Tools/Player/Legacy 애니메이션 쇼케이스 씬 생성 및 열기")]
    public static void BuildAndOpen()
    {
        PlayerAnimationConfig animationConfig =
            AssetDatabase.LoadAssetAtPath<PlayerAnimationConfig>(ConfigPath);
        if (animationConfig == null)
        {
            Debug.LogError($"[PlayerAnimationShowcase] 설정 파일을 찾을 수 없습니다: {ConfigPath}");
            return;
        }
        CharacterSkinCatalog skinCatalog =
            AssetDatabase.LoadAssetAtPath<CharacterSkinCatalog>(SkinCatalogPath);
        if (skinCatalog == null || skinCatalog.Count != SkinIds.Length)
        {
            Debug.LogError("[PlayerAnimationShowcase] 현재 5종 CharacterSkinCatalog와 쇼케이스 목록이 다릅니다.");
            return;
        }
        for (int i = 0; i < SkinIds.Length; i++)
        {
            if (skinCatalog.Resolve((uint)i) != SkinIds[i])
            {
                Debug.LogError($"[PlayerAnimationShowcase] 스킨 순서가 변경되었습니다: {i}");
                return;
            }
        }

        var prefabs = new GameObject[PrefabNames.Length];
        for (int i = 0; i < prefabs.Length; i++)
        {
            string path = PrefabFolder + PrefabNames[i] + ".prefab";
            prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            CharacterRig rig = prefabs[i] != null ? prefabs[i].GetComponent<CharacterRig>() : null;
            if (rig == null || rig.VisualRoot == null || rig.Animator == null ||
                rig.Animator.runtimeAnimatorController == null)
            {
                Debug.LogError($"[PlayerAnimationShowcase] 플레이어 외형/Animator가 없습니다: {path}");
                return;
            }
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("애니메이션 쇼케이스",
                "기존 쇼케이스 씬을 다시 생성할까요?", "다시 생성", "취소")) return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateStage();
        Camera camera = CreateCamera();

        var actors = new Animator[prefabs.Length];
        var skinRoots = new GameObject[prefabs.Length];
        for (int i = 0; i < prefabs.Length; i++)
        {
            var displayRoot = new GameObject(SkinNames[i] + " — " + PrefabNames[i]);
            displayRoot.transform.position = new Vector3((i - 2) * 1.8f, 0f, 0f);
            skinRoots[i] = displayRoot;

            // 루트 PlayerInputReader, CharacterMotor, 네트워크 컴포넌트는 복제하지 않습니다.
            // 프리팹이 사용하는 모델 계층과 Animator Controller는 그대로 복제합니다.
            GameObject sourceInstance = PrefabUtility.InstantiatePrefab(prefabs[i]) as GameObject;
            if (sourceInstance == null)
            {
                Debug.LogError($"[PlayerAnimationShowcase] 프리팹 인스턴스 생성 실패: {PrefabNames[i]}");
                return;
            }
            CharacterRig sourceRig = sourceInstance.GetComponent<CharacterRig>();
            GameObject visual = Object.Instantiate(sourceRig.VisualRoot.gameObject, displayRoot.transform);
            visual.name = "PlayerVisual";
            visual.transform.localPosition = sourceRig.VisualRoot.localPosition;
            visual.transform.localRotation = sourceRig.VisualRoot.localRotation;
            visual.transform.localScale = sourceRig.VisualRoot.localScale;
            Object.DestroyImmediate(sourceInstance);

            foreach (MonoBehaviour behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.enabled = false;

            Animator animator = visual.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                Debug.LogError($"[PlayerAnimationShowcase] 복제한 외형에 Animator가 없습니다: {PrefabNames[i]}");
                return;
            }
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            actors[i] = animator;
        }

        var controller = new GameObject("Animation Showcase Controls");
        controller.AddComponent<PlayerAnimationShowcase>()
            .Configure(actors, skinRoots, SkinNames, animationConfig, camera);

        if (!EditorSceneManager.SaveScene(scene, ScenePath))
        {
            Debug.LogError($"[PlayerAnimationShowcase] 씬 저장 실패: {ScenePath}");
            return;
        }
        AssetDatabase.Refresh();
        Selection.activeGameObject = controller;
        Debug.Log($"[PlayerAnimationShowcase] 생성 완료: {ScenePath} — Play를 눌러 동작을 선택하세요.");
    }

    private static Camera CreateCamera()
    {
        var cameraObject = new GameObject("Showcase Camera");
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
        var lightObject = new GameObject("Showcase Light");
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
