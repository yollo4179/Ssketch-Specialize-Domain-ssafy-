using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public sealed class GenericToHumanoidEditor : EditorWindow
{
    private const string MenuPath = "Tools/Animation/Generic To Humanoid Baker";
    private const float DefaultFrameRate = 60f;

    [SerializeField] private GameObject _skeletonFbx;
    [SerializeField] private Avatar _avatar;
    [SerializeField] private AnimationClip _genericClip;
    [SerializeField] private bool _bakeRootMotion = true;

    [MenuItem(MenuPath)]
    private static void Open()
    {
        var window = GetWindow<GenericToHumanoidEditor>();
        window.titleContent = new GUIContent("Generic to Humanoid");
        window.minSize = new Vector2(430f, 260f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Generic → Humanoid", EditorStyles.boldLabel);
        EditorGUILayout.Space(4f);
        EditorGUILayout.HelpBox(
            "Generic 클립을 Skeleton FBX에 프레임별로 적용한 뒤, 지정한 Avatar의 " +
            "Human Pose(muscle 및 root)를 새 .anim 파일로 베이크합니다.",
            MessageType.Info);

        EditorGUILayout.Space(6f);
        _skeletonFbx = (GameObject)EditorGUILayout.ObjectField(
            new GUIContent("Skeleton FBX", "Generic 클립의 Transform 경로와 일치하는 모델 FBX"),
            _skeletonFbx,
            typeof(GameObject),
            false);
        _avatar = (Avatar)EditorGUILayout.ObjectField(
            new GUIContent("Humanoid Avatar", "Skeleton FBX의 본 구조에 대응하는 유효한 Humanoid Avatar"),
            _avatar,
            typeof(Avatar),
            false);
        _genericClip = (AnimationClip)EditorGUILayout.ObjectField(
            new GUIContent("Generic Clip", "변환할 Generic AnimationClip"),
            _genericClip,
            typeof(AnimationClip),
            false);
        _bakeRootMotion = EditorGUILayout.Toggle(
            new GUIContent("Bake Root Motion", "Body position/rotation을 RootT/RootQ 커브로 기록합니다."),
            _bakeRootMotion);

        EditorGUILayout.Space(8f);
        DrawSelectionStatus();

        GUILayout.FlexibleSpace();
        using (new EditorGUI.DisabledScope(!CanBake()))
        {
            if (GUILayout.Button("Bake Humanoid Animation", GUILayout.Height(34f)))
                BakeWithSaveDialog();
        }
    }

    private void DrawSelectionStatus()
    {
        if (_skeletonFbx != null)
        {
            string modelPath = AssetDatabase.GetAssetPath(_skeletonFbx);
            if (!modelPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
            {
                EditorGUILayout.HelpBox(
                    "Skeleton FBX에는 Project 창의 .fbx 모델 에셋을 지정해 주세요.",
                    MessageType.Warning);
            }
        }

        if (_avatar != null && (!_avatar.isValid || !_avatar.isHuman))
            EditorGUILayout.HelpBox("선택한 Avatar가 유효한 Humanoid Avatar가 아닙니다.", MessageType.Error);

        if (_genericClip != null)
        {
            float frameRate = GetFrameRate(_genericClip);
            int sampleCount = GetSampleCount(_genericClip.length, frameRate);
            EditorGUILayout.LabelField(
                "Sampling",
                $"{frameRate:0.###} fps / {sampleCount:N0} samples / {_genericClip.length:0.###} sec");

            if (_genericClip.humanMotion)
                EditorGUILayout.HelpBox("입력 클립이 이미 Humanoid 형식입니다.", MessageType.Warning);
        }

        EditorGUILayout.HelpBox(
            "본 회전/이동은 Humanoid muscle로 변환됩니다. BlendShape, Material, " +
            "커스텀 컴포넌트 커브는 결과에 포함되지 않습니다.",
            MessageType.None);
    }

    private bool CanBake()
    {
        return _skeletonFbx != null &&
               _avatar != null &&
               _avatar.isValid &&
               _avatar.isHuman &&
               _genericClip != null;
    }

    private void BakeWithSaveDialog()
    {
        if (!TryValidateInputs(out string validationError))
        {
            EditorUtility.DisplayDialog("Generic to Humanoid", validationError, "확인");
            return;
        }

        string sourcePath = AssetDatabase.GetAssetPath(_genericClip);
        string initialDirectory = string.IsNullOrEmpty(sourcePath)
            ? "Assets"
            : Path.GetDirectoryName(sourcePath)?.Replace('\\', '/') ?? "Assets";
        string defaultName = SanitizeFileName(_genericClip.name + "_Humanoid");
        string outputPath = EditorUtility.SaveFilePanelInProject(
            "Save Humanoid Animation",
            defaultName,
            "anim",
            "Humanoid AnimationClip을 저장할 위치를 선택하세요.",
            initialDirectory);

        if (string.IsNullOrEmpty(outputPath))
            return;

        try
        {
            AnimationClip bakedClip = Bake(_skeletonFbx, _avatar, _genericClip, _bakeRootMotion);
            if (!SaveClip(bakedClip, outputPath))
            {
                DestroyImmediate(bakedClip);
                return;
            }

            Selection.activeObject = AssetDatabase.LoadAssetAtPath<AnimationClip>(outputPath);
            EditorGUIUtility.PingObject(Selection.activeObject);
            EditorUtility.DisplayDialog(
                "Generic to Humanoid",
                $"변환을 완료했습니다.\n\n{outputPath}",
                "확인");
        }
        catch (BakeCanceledException)
        {
            // 사용자가 ProgressBar에서 취소한 정상 흐름입니다.
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
            EditorUtility.DisplayDialog(
                "Generic to Humanoid",
                "변환 중 오류가 발생했습니다. 자세한 내용은 Console을 확인해 주세요.\n\n" + exception.Message,
                "확인");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private bool TryValidateInputs(out string error)
    {
        if (_skeletonFbx == null)
        {
            error = "Skeleton FBX를 지정해 주세요.";
            return false;
        }

        string skeletonPath = AssetDatabase.GetAssetPath(_skeletonFbx);
        if (string.IsNullOrEmpty(skeletonPath) ||
            !skeletonPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
        {
            error = "Skeleton FBX에는 Project 창의 .fbx 모델 에셋을 지정해 주세요.";
            return false;
        }

        if (_avatar == null || !_avatar.isValid || !_avatar.isHuman)
        {
            error = "유효한 Humanoid Avatar를 지정해 주세요.";
            return false;
        }

        if (_genericClip == null)
        {
            error = "Generic AnimationClip을 지정해 주세요.";
            return false;
        }

        if (_genericClip.humanMotion)
        {
            error = "입력 클립이 이미 Humanoid 형식입니다. Generic 클립을 지정해 주세요.";
            return false;
        }

        error = null;
        return true;
    }

    private static AnimationClip Bake(
        GameObject skeletonAsset,
        Avatar avatar,
        AnimationClip sourceClip,
        bool bakeRootMotion)
    {
        GameObject instance = null;
        HumanPoseHandler poseHandler = null;
        Avatar samplingAvatar = null;

        try
        {
            instance = Instantiate(skeletonAsset);
            instance.name = skeletonAsset.name + "_HumanoidBakePreview";
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var transformSampler = new TransformCurveSampler(instance.transform, sourceClip);
            samplingAvatar = BuildSamplingAvatar(instance, avatar);
            Animator animator = PrepareAnimator(instance, samplingAvatar);

            poseHandler = new HumanPoseHandler(samplingAvatar, instance.transform);

            float frameRate = GetFrameRate(sourceClip);
            int sampleCount = GetSampleCount(sourceClip.length, frameRate);
            var curves = new HumanoidCurves(bakeRootMotion);
            var pose = new HumanPose { muscles = new float[HumanTrait.MuscleCount] };

            for (int sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
            {
                float time = GetSampleTime(sampleIndex, sampleCount, sourceClip.length, frameRate);
                if (EditorUtility.DisplayCancelableProgressBar(
                        "Baking Humanoid Animation",
                        $"Sampling {sampleIndex + 1:N0} / {sampleCount:N0} ({time:0.###} sec)",
                        sampleCount <= 1 ? 1f : sampleIndex / (float)(sampleCount - 1)))
                {
                    throw new BakeCanceledException();
                }

                transformSampler.Sample(time);
                poseHandler.GetHumanPose(ref pose);
                curves.AddPose(time, pose);
            }

            var output = new AnimationClip
            {
                name = sourceClip.name + "_Humanoid",
                frameRate = frameRate,
                legacy = false,
                wrapMode = sourceClip.wrapMode
            };

            curves.WriteTo(output);
            AnimationUtility.SetAnimationEvents(output, AnimationUtility.GetAnimationEvents(sourceClip));
            AnimationUtility.SetAnimationClipSettings(
                output,
                AnimationUtility.GetAnimationClipSettings(sourceClip));
            output.EnsureQuaternionContinuity();
            return output;
        }
        finally
        {
            poseHandler?.Dispose();
            if (samplingAvatar != null)
                DestroyImmediate(samplingAvatar);
            if (instance != null)
                DestroyImmediate(instance);
        }
    }

    private static Avatar BuildSamplingAvatar(GameObject instance, Avatar sourceAvatar)
    {
        Avatar samplingAvatar = AvatarBuilder.BuildHumanAvatar(instance, sourceAvatar.humanDescription);
        if (samplingAvatar == null || !samplingAvatar.isValid || !samplingAvatar.isHuman)
        {
            if (samplingAvatar != null)
                DestroyImmediate(samplingAvatar);
            throw new InvalidOperationException(
                "선택한 Avatar의 Humanoid 매핑을 Skeleton FBX 계층에 적용하지 못했습니다. " +
                "Avatar가 이 FBX에서 생성되었으며 Configure Avatar의 본 매핑과 T-Pose가 " +
                "올바른지 확인해 주세요.");
        }

        samplingAvatar.name = sourceAvatar.name + "_BakeInstance";
        samplingAvatar.hideFlags = HideFlags.HideAndDontSave;
        return samplingAvatar;
    }

    private static Animator PrepareAnimator(GameObject instance, Avatar avatar)
    {
        Animator animator = instance.GetComponent<Animator>();
        if (animator == null)
            animator = instance.AddComponent<Animator>();

        foreach (Animator candidate in instance.GetComponentsInChildren<Animator>(true))
        {
            if (candidate != animator)
                candidate.enabled = false;
        }

        animator.runtimeAnimatorController = null;
        animator.avatar = avatar;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.enabled = true;
        animator.Rebind();
        animator.Update(0f);
        return animator;
    }

    private static bool SaveClip(AnimationClip bakedClip, string outputPath)
    {
        UnityEngine.Object existingMainAsset = AssetDatabase.LoadMainAssetAtPath(outputPath);
        if (existingMainAsset == null)
        {
            AssetDatabase.CreateAsset(bakedClip, outputPath);
        }
        else
        {
            var existingClip = existingMainAsset as AnimationClip;
            if (existingClip == null)
            {
                EditorUtility.DisplayDialog(
                    "Generic to Humanoid",
                    "선택한 경로에 AnimationClip이 아닌 에셋이 이미 존재합니다.",
                    "확인");
                return false;
            }

            if (!EditorUtility.DisplayDialog(
                    "Overwrite AnimationClip",
                    $"기존 클립을 덮어쓸까요? GUID와 참조는 유지됩니다.\n\n{outputPath}",
                    "덮어쓰기",
                    "취소"))
            {
                return false;
            }

            EditorUtility.CopySerialized(bakedClip, existingClip);
            EditorUtility.SetDirty(existingClip);
            DestroyImmediate(bakedClip);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(outputPath, ImportAssetOptions.ForceUpdate);
        return true;
    }

    private static float GetFrameRate(AnimationClip clip)
    {
        return clip.frameRate > 0f ? clip.frameRate : DefaultFrameRate;
    }

    private static int GetSampleCount(float length, float frameRate)
    {
        return Mathf.Max(1, Mathf.CeilToInt(length * frameRate) + 1);
    }

    private static float GetSampleTime(int index, int count, float length, float frameRate)
    {
        if (count <= 1)
            return 0f;
        if (index == count - 1)
            return length;
        return index / frameRate;
    }

    private static string SanitizeFileName(string fileName)
    {
        foreach (char invalidCharacter in Path.GetInvalidFileNameChars())
            fileName = fileName.Replace(invalidCharacter, '_');
        return fileName;
    }

    private sealed class TransformCurveSampler
    {
        private readonly List<TransformCurves> _transformCurves = new List<TransformCurves>();

        public TransformCurveSampler(Transform root, AnimationClip clip)
        {
            var curvesByPath = new Dictionary<string, TransformCurves>(StringComparer.Ordinal);
            var missingPaths = new HashSet<string>();
            int transformBindingCount = 0;
            int supportedBindingCount = 0;

            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.type != typeof(Transform))
                    continue;

                transformBindingCount++;
                Transform target = string.IsNullOrEmpty(binding.path) ? root : root.Find(binding.path);
                if (target == null)
                {
                    missingPaths.Add(binding.path);
                    continue;
                }

                if (!curvesByPath.TryGetValue(binding.path, out TransformCurves transformCurves))
                {
                    transformCurves = new TransformCurves(target);
                    curvesByPath.Add(binding.path, transformCurves);
                }

                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (curve != null && transformCurves.TryAdd(binding.propertyName, curve))
                    supportedBindingCount++;
            }

            if (transformBindingCount == 0)
                throw new InvalidOperationException("입력 클립에 Transform 애니메이션 커브가 없습니다.");

            if (missingPaths.Count > 0)
                ThrowMissingPathException(missingPaths);

            if (supportedBindingCount == 0)
            {
                throw new InvalidOperationException(
                    "입력 클립에서 지원되는 Transform 좌표 커브를 찾지 못했습니다. " +
                    "Local Position, Rotation 또는 Scale 커브가 필요합니다.");
            }

            _transformCurves.AddRange(curvesByPath.Values);
        }

        public void Sample(float time)
        {
            foreach (TransformCurves transformCurves in _transformCurves)
                transformCurves.Sample(time);
        }

        private static void ThrowMissingPathException(HashSet<string> missingPaths)
        {
            string[] paths = new string[missingPaths.Count];
            missingPaths.CopyTo(paths);
            Array.Sort(paths, StringComparer.Ordinal);
            int visibleCount = Mathf.Min(paths.Length, 8);
            string visiblePaths = string.Join("\n- ", paths, 0, visibleCount);
            string remainder = paths.Length > visibleCount
                ? $"\n... 외 {paths.Length - visibleCount:N0}개"
                : string.Empty;
            throw new InvalidOperationException(
                $"Skeleton FBX에서 Generic 클립의 본 경로 {paths.Length:N0}개를 찾지 못했습니다. " +
                $"클립과 같은 스켈레톤을 선택했는지 확인해 주세요.\n\n- {visiblePaths}{remainder}");
        }

        private sealed class TransformCurves
        {
            private readonly Transform _target;
            private readonly Vector3 _basePosition;
            private readonly Quaternion _baseRotation;
            private readonly Vector3 _baseEulerAngles;
            private readonly Vector3 _baseScale;
            private readonly AnimationCurve[] _position = new AnimationCurve[3];
            private readonly AnimationCurve[] _rotation = new AnimationCurve[4];
            private readonly AnimationCurve[] _eulerAngles = new AnimationCurve[3];
            private readonly AnimationCurve[] _scale = new AnimationCurve[3];
            private bool _hasQuaternionCurve;
            private bool _hasEulerCurve;

            public TransformCurves(Transform target)
            {
                _target = target;
                _basePosition = target.localPosition;
                _baseRotation = target.localRotation;
                _baseEulerAngles = target.localEulerAngles;
                _baseScale = target.localScale;
            }

            public bool TryAdd(string propertyName, AnimationCurve curve)
            {
                if (TryGetAxis(propertyName, "m_LocalPosition.", 3, out int positionAxis))
                {
                    _position[positionAxis] = curve;
                    return true;
                }

                if (TryGetAxis(propertyName, "m_LocalRotation.", 4, out int rotationAxis))
                {
                    _rotation[rotationAxis] = curve;
                    _hasQuaternionCurve = true;
                    return true;
                }

                if (TryGetEulerAxis(propertyName, out int eulerAxis))
                {
                    _eulerAngles[eulerAxis] = curve;
                    _hasEulerCurve = true;
                    return true;
                }

                if (TryGetAxis(propertyName, "m_LocalScale.", 3, out int scaleAxis))
                {
                    _scale[scaleAxis] = curve;
                    return true;
                }

                return false;
            }

            public void Sample(float time)
            {
                _target.localPosition = EvaluateVector3(_position, _basePosition, time);
                _target.localScale = EvaluateVector3(_scale, _baseScale, time);

                // Unity가 실제 재생에 사용하는 Quaternion 커브를 우선한다. Euler 편집
                // 커브를 Vector3로 다시 조립하면 본의 회전 순서/기준축에 따라 동작 축이
                // 달라질 수 있으므로 Quaternion이 없는 클립에만 Euler를 사용한다.
                if (_hasQuaternionCurve)
                {
                    Quaternion rotation = new Quaternion(
                        Evaluate(_rotation[0], _baseRotation.x, time),
                        Evaluate(_rotation[1], _baseRotation.y, time),
                        Evaluate(_rotation[2], _baseRotation.z, time),
                        Evaluate(_rotation[3], _baseRotation.w, time));
                    float magnitudeSquared = rotation.x * rotation.x + rotation.y * rotation.y +
                                             rotation.z * rotation.z + rotation.w * rotation.w;
                    _target.localRotation = magnitudeSquared > 0.000001f
                        ? Normalize(rotation, magnitudeSquared)
                        : _baseRotation;
                }
                else if (_hasEulerCurve)
                {
                    _target.localEulerAngles = EvaluateVector3(_eulerAngles, _baseEulerAngles, time);
                }
                else
                {
                    _target.localRotation = _baseRotation;
                }
            }

            private static bool TryGetEulerAxis(string propertyName, out int axis)
            {
                return TryGetAxis(propertyName, "localEulerAnglesRaw.", 3, out axis) ||
                       TryGetAxis(propertyName, "localEulerAnglesBaked.", 3, out axis) ||
                       TryGetAxis(propertyName, "localEulerAngles.", 3, out axis);
            }

            private static bool TryGetAxis(
                string propertyName,
                string prefix,
                int axisCount,
                out int axis)
            {
                axis = -1;
                if (!propertyName.StartsWith(prefix, StringComparison.Ordinal) ||
                    propertyName.Length != prefix.Length + 1)
                {
                    return false;
                }

                axis = propertyName[prefix.Length] switch
                {
                    'x' => 0,
                    'y' => 1,
                    'z' => 2,
                    'w' => 3,
                    _ => -1
                };
                return axis >= 0 && axis < axisCount;
            }

            private static Vector3 EvaluateVector3(
                AnimationCurve[] curves,
                Vector3 fallback,
                float time)
            {
                return new Vector3(
                    Evaluate(curves[0], fallback.x, time),
                    Evaluate(curves[1], fallback.y, time),
                    Evaluate(curves[2], fallback.z, time));
            }

            private static float Evaluate(AnimationCurve curve, float fallback, float time)
            {
                return curve == null ? fallback : curve.Evaluate(time);
            }

            private static Quaternion Normalize(Quaternion rotation, float magnitudeSquared)
            {
                float inverseMagnitude = 1f / Mathf.Sqrt(magnitudeSquared);
                return new Quaternion(
                    rotation.x * inverseMagnitude,
                    rotation.y * inverseMagnitude,
                    rotation.z * inverseMagnitude,
                    rotation.w * inverseMagnitude);
            }
        }
    }

    private sealed class HumanoidCurves
    {
        private static readonly string[] RootPositionProperties =
        {
            "RootT.x", "RootT.y", "RootT.z"
        };

        private static readonly string[] RootRotationProperties =
        {
            "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w"
        };

        private readonly AnimationCurve[] _muscleCurves;
        private readonly AnimationCurve[] _rootPositionCurves;
        private readonly AnimationCurve[] _rootRotationCurves;
        private Quaternion _previousRootRotation;
        private bool _hasPreviousRootRotation;

        public HumanoidCurves(bool bakeRootMotion)
        {
            _muscleCurves = CreateCurves(HumanTrait.MuscleCount);
            if (!bakeRootMotion)
                return;

            _rootPositionCurves = CreateCurves(3);
            _rootRotationCurves = CreateCurves(4);
        }

        public void AddPose(float time, HumanPose pose)
        {
            if (pose.muscles == null || pose.muscles.Length != _muscleCurves.Length)
                throw new InvalidOperationException("Avatar에서 올바른 Humanoid muscle pose를 읽지 못했습니다.");

            for (int muscleIndex = 0; muscleIndex < _muscleCurves.Length; muscleIndex++)
                _muscleCurves[muscleIndex].AddKey(time, pose.muscles[muscleIndex]);

            if (_rootPositionCurves == null)
                return;

            Quaternion rotation = pose.bodyRotation;
            if (_hasPreviousRootRotation && Quaternion.Dot(_previousRootRotation, rotation) < 0f)
                rotation = new Quaternion(-rotation.x, -rotation.y, -rotation.z, -rotation.w);

            _previousRootRotation = rotation;
            _hasPreviousRootRotation = true;

            _rootPositionCurves[0].AddKey(time, pose.bodyPosition.x);
            _rootPositionCurves[1].AddKey(time, pose.bodyPosition.y);
            _rootPositionCurves[2].AddKey(time, pose.bodyPosition.z);
            _rootRotationCurves[0].AddKey(time, rotation.x);
            _rootRotationCurves[1].AddKey(time, rotation.y);
            _rootRotationCurves[2].AddKey(time, rotation.z);
            _rootRotationCurves[3].AddKey(time, rotation.w);
        }

        public void WriteTo(AnimationClip clip)
        {
            for (int muscleIndex = 0; muscleIndex < _muscleCurves.Length; muscleIndex++)
            {
                WriteCurve(
                    clip,
                    HumanTrait.MuscleName[muscleIndex],
                    _muscleCurves[muscleIndex]);
            }

            if (_rootPositionCurves == null)
                return;

            for (int axis = 0; axis < _rootPositionCurves.Length; axis++)
                WriteCurve(clip, RootPositionProperties[axis], _rootPositionCurves[axis]);
            for (int axis = 0; axis < _rootRotationCurves.Length; axis++)
                WriteCurve(clip, RootRotationProperties[axis], _rootRotationCurves[axis]);
        }

        private static AnimationCurve[] CreateCurves(int count)
        {
            var curves = new AnimationCurve[count];
            for (int index = 0; index < count; index++)
                curves[index] = new AnimationCurve();
            return curves;
        }

        private static void WriteCurve(AnimationClip clip, string propertyName, AnimationCurve curve)
        {
            SetLinearTangents(curve);
            AnimationUtility.SetEditorCurve(
                clip,
                EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), propertyName),
                curve);
        }

        private static void SetLinearTangents(AnimationCurve curve)
        {
            for (int keyIndex = 0; keyIndex < curve.length; keyIndex++)
            {
                AnimationUtility.SetKeyLeftTangentMode(
                    curve,
                    keyIndex,
                    AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(
                    curve,
                    keyIndex,
                    AnimationUtility.TangentMode.Linear);
            }
        }
    }

    private sealed class BakeCanceledException : Exception
    {
    }
}
