using UnityEngine;

/// <summary>
/// 이 캐릭터가 <b>지금 입고 있는</b> 외형입니다.
/// </summary>
/// <remarks>
/// <para>
/// 외형을 갈아입히는 입구가 여럿일 수 있습니다 — 지금은 대기방의 스킨 패드
/// (<see cref="SkinChangePad"/>)이고, 한때 대기 마당의 거울도 같은 씬에 함께 있었습니다.
/// 입은 외형을 입구마다 따로 기억하면 <b>같은 외형을 두 번</b> 갈아입습니다 — 한 입구가
/// 먼저 바꾸고, 그 뒤 방 명단 갱신을 본 다른 입구가 한 번 더 바꿉니다.
/// </para>
/// <para>
/// 그래서 답을 캐릭터 자신이 들고 있게 합니다. 누가 물어도 같은 답이 나오므로
/// <see cref="CharacterSkinSwapper.TrySwapVisual"/>이 이미 입은 외형이면 그냥 돌아갑니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class AppliedCharacterSkin : MonoBehaviour
{
    /// <summary>입고 있는 외형입니다. <see cref="ePrefabId.NONE"/>이면 모릅니다.</summary>
    public ePrefabId Skin { get; private set; } = ePrefabId.NONE;

    public void Set(ePrefabId skin) => Skin = skin;
}
