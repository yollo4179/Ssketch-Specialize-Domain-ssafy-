using UnityEngine;

/// <summary>
/// 클릭음을 이미 건 버튼이라는 표시입니다. 값은 없고 존재 자체가 표시입니다.
/// </summary>
/// <remarks>
/// 정적 <see cref="System.Collections.Generic.HashSet{T}"/>로 기억하지 않는 이유는 씬을
/// 갈아탈 때입니다. 버튼은 파괴되는데 집합은 남아, 파괴된 항목이 계속 쌓입니다. 표시를
/// 버튼에 붙여 두면 버튼과 함께 사라집니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class UIClickSfxMark : MonoBehaviour
{
}
