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

    [Header("Item grip")]
    [SerializeField] private Vector3 _itemGripCorrectionEuler;

    public Transform VisualRoot => _visualRoot;
    public Animator Animator => _animator;
    public Transform Head => _head;
    public Transform LeftHand => _leftHand;
    public Transform RightHand => _rightHand;
    public Quaternion ItemGripCorrection => Quaternion.Euler(_itemGripCorrectionEuler);

    /// <summary>
    /// Inspector에 별도 슬롯을 만들지 않은 Humanoid 뼈도 Unity enum으로 조회합니다.
    /// 예: GetBoneTransform(HumanBodyBones.RightFoot)
    /// </summary>
    public Transform GetBoneTransform(HumanBodyBones bone)
    {
        ValidateConfiguration();
        return _animator.GetBoneTransform(bone);
    }

    /// <summary>
    /// 외형 계층을 통째로 갈아 끼운 뒤 참조를 다시 겁니다
    /// (대기 마당의 <see cref="SkinMirror"/>가 씁니다).
    ///
    /// 인스펙터에서 연결하는 것이 원칙이고 이 메서드는 <b>런타임 교체 전용</b>입니다 —
    /// 프리팹 원본이 아니라 씬 인스턴스에만 씁니다. 다섯 참조를 한 번에 받는 이유는
    /// 하나만 바꾸면 머리·손이 옛 외형의 뼈를 가리킨 채 남아 무기가 허공에 붙기
    /// 때문입니다.
    /// </summary>
    public void Rebind(
        Transform visualRoot, Animator animator,
        Transform head, Transform leftHand, Transform rightHand)
    {
        _visualRoot = visualRoot;
        _animator = animator;
        _head = head;
        _leftHand = leftHand;
        _rightHand = rightHand;
        ValidateConfiguration();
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
