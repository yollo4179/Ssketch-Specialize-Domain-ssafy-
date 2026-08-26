using System;
using UnityEngine;

/// <summary>
/// 캐릭터 Prefab의 외형, Animator와 자주 사용하는 뼈를 명시적으로 연결합니다.
/// 사용하는 쪽은 계층 이름을 문자열로 검색하지 않고 이 컴포넌트를 통해 접근합니다.
/// </summary>
public sealed class CharacterRig : MonoBehaviour
{
    [Header("외형과 애니메이션")]
    [SerializeField] private Transform _visualRoot;
    [SerializeField] private Animator _animator;

    [Header("주요 Humanoid 뼈")]
    [SerializeField] private Transform _head;
    [SerializeField] private Transform _leftHand;
    [SerializeField] private Transform _rightHand;

    public Transform VisualRoot => _visualRoot;
    public Animator Animator => _animator;
    public Transform Head => _head;
    public Transform LeftHand => _leftHand;
    public Transform RightHand => _rightHand;

    /// <summary>
    /// Inspector에 별도 슬롯을 만들지 않은 Humanoid 뼈도 Unity enum으로 조회합니다.
    /// 예: GetBoneTransform(HumanBodyBones.RightFoot)
    /// </summary>
    public Transform GetBoneTransform(HumanBodyBones bone)
    {
        ValidateConfiguration();
        return _animator.GetBoneTransform(bone);
    }

    public void ValidateConfiguration()
    {
        if (_visualRoot == null || _animator == null
            || _head == null || _leftHand == null || _rightHand == null)
        {
            throw new InvalidOperationException(
                $"{name}의 CharacterRig 참조가 완성되지 않았습니다.");
        }
    }
}
