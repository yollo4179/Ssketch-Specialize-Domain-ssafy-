using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>공용 Humanoid 클립과 대체 플레이어 5종만 사용하는 별도 테스트 씬 생성기.</summary>
public static class HumanoidAnimationShowcaseBuilder
{
    private const string ScenePath = "Assets/Game/Tools/Scenes/HumanoidAnimationShowcase.unity";
    private const string PrefabFolder = "Assets/ThirdParty/Characters/Humanoid/Prefabs/";
    private const string ClipFolder = "Assets/ThirdParty/Characters/Humanoid/Animation/PlayerAnimations/";

    private static readonly string[] PrefabNames =
        { "PF_Pig_Humanoid", "PF_Dog_Humanoid", "PF_Cat_Humanoid",
          "PF_Chick_Humanoid", "PF_Rabbit_Humanoid" };
    private static readonly string[] SkinNames = { "돼지", "강아지", "고양이", "병아리", "토끼" };
    private static readonly string[] ClipFiles =
        { "idle", "Walk", "PickUp", "Carry", "Draw", "HoldItem",
          "BatIdle", "BatAttack", "GunplayAttack", "DefendGetHit", "Dizzy" };
    private static readonly string[] ClipNames =
        { "대기", "걷기", "집기", "그림 들기", "그리기", "아이템 들기",
          "방망이 대기", "방망이 공격", "권총 공격", "피격", "기절" };

    [MenuItem("Tools/Player/Humanoid 공용 애니메이션 쇼케이스 씬 생성 및 열기")]
    public static void BuildAndOpen()
    {
        var prefabs = new GameObject[PrefabNames.Length];
        for (int i = 0; i < prefabs.Length; i++)
        {
            string path = PrefabFolder + PrefabNames[i] + ".prefab";
            prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Animator actor = prefabs[i] != null ? prefabs[i].GetComponent<Animator>() : null;
            if (actor == null || actor.avatar == null || !actor.avatar.isValid || !actor.avatar.isHuman)
            {
                Debug.LogError($"[HumanoidAnimationShowcase] 유효한 Humanoid 프리팹이 아닙니다: {path}");
                return;
            }
        }

        var clips = new AnimationClip[ClipFiles.Length];
        for (int i = 0; i < clips.Length; i++)
        {
            string path = ClipFolder + ClipFiles[i] + ".anim";
            clips[i] = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clips[i] == null || !clips[i].humanMotion)
            {
                Debug.LogError($"[HumanoidAnimationShowcase] Humanoid 클립이 아닙니다: {path}");
                return;
            }
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Humanoid 애니메이션 쇼케이스",
                "기존 Humanoid 쇼케이스 씬을 다시 생성할까요?", "다시 생성", "취소")) return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateStage();
        Camera camera = CreateCamera();
        var actors = new Animator[prefabs.Length];
        var skinRoots = new GameObject[prefabs.Length];

        for (int i = 0; i < prefabs.Length; i++)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(prefabs[i]) as GameObject;
            if (instance == null)
            {
                Debug.LogError($"[HumanoidAnimationShowcase] 프리팹 인스턴스 생성 실패: {PrefabNames[i]}");
                return;
            }
            instance.name = SkinNames[i] + " — " + PrefabNames[i];
            instance.transform.position = new Vector3((i - 2) * 1.8f, 0f, 0f);
            skinRoots[i] = instance;
            Animator actor = instance.GetComponent<Animator>();
            actor.runtimeAnimatorController = null;
            actor.applyRootMotion = false;
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            actors[i] = actor;

            // 대체 프리팹에 시험용 스크립트가 추가되어 있어도 애니메이션만 실행합니다.
            foreach (MonoBehaviour behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.enabled = false;
        }

        var controls = new GameObject("Humanoid Animation Showcase Controls");
        controls.AddComponent<HumanoidAnimationShowcase>()
            .Configure(actors, skinRoots, SkinNames, clips, ClipNames, camera);

        if (!EditorSceneManager.SaveScene(scene, ScenePath))
        {
            Debug.LogError($"[HumanoidAnimationShowcase] 씬 저장 실패: {ScenePath}");
            return;
        }
        AssetDatabase.Refresh();
        Selection.activeGameObject = controls;
        Debug.Log($"[HumanoidAnimationShowcase] 생성 완료: {ScenePath} — Play를 눌러 확인하세요.");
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
