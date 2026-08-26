using UnityEngine;

/// <summary>
/// PlayerInteractor가 집어 들고, 옮기고, 내려놓을 수 있는 모든 오브젝트의 마커입니다.
/// Drawing Feature의 Painting 등 상위 Feature가 이 컴포넌트를 요구해 자신을 들 수 있는
/// 오브젝트로 등록합니다.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class CarryableObject : MonoBehaviour
{
    /// <summary>PlayerInteractor가 들고 있는 동안 true입니다. House처럼 "내려놓아진 상태"와
    /// "들려 있는 상태"를 구분해야 하는 상위 시스템이 참조합니다.</summary>
    public bool IsHeld { get; set; }
}
