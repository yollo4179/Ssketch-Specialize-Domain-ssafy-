using UnityEngine;

/// <summary>
/// PlayerInteractor가 집어 들고, 옮기고, 내려놓을 수 있는 모든 오브젝트의 마커입니다.
/// Drawing Feature의 Painting 등 상위 Feature가 이 컴포넌트를 요구해 자신을 들 수 있는
/// 오브젝트로 등록합니다.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class CarryableObject : MonoBehaviour
{
    [Tooltip("안내 문구에 나올 이름입니다(\"E : 고양이 놓기\"). 비워 두면 \"물건\"으로 "
        + "나옵니다 — 그림은 Painting이 따로 판단하므로 채우지 않아도 됩니다.")]
    [SerializeField] private string _displayName;

    /// <summary>PlayerInteractor가 들고 있는 동안 true입니다. House처럼 "내려놓아진 상태"와
    /// "들려 있는 상태"를 구분해야 하는 상위 시스템이 참조합니다.</summary>
    public bool IsHeld { get; set; }

    /// <summary>안내 문구에 쓸 이름입니다. 비어 있으면 무난한 기본값을 돌려줍니다 —
    /// 안내가 빈칸으로 나오면 무엇을 놓는 건지 알 수 없습니다.</summary>
    public string DisplayName =>
        string.IsNullOrWhiteSpace(_displayName) ? "물건" : _displayName;

    /// <summary>런타임에 붙이는 대상(고양이·고래)이 이름을 채웁니다.</summary>
    public void Configure(string displayName)
    {
        _displayName = displayName;
    }
}
