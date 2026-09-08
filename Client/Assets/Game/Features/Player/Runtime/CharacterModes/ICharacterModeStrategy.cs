using UnityEngine;

/// <summary>
/// 아이템 모드의 상태 생명주기와 행동 계약입니다. 기존 플레이어 이동과 같은
/// CharacterStateMachine을 사용하면서, 전략별 공격과 소켓 정책을 함께 제공합니다.
/// </summary>
public interface ICharacterModeStrategy : ICharacterState<CharacterModeContext>
{
    eCharacterMode Mode { get; }

    bool TryUsePrimaryAction(CharacterModeContext context);

    bool TryGetMeleeSocketPose(
        CharacterModeContext context,
        out Transform parent,
        out Vector3 localPosition,
        out Quaternion localRotation);
}
