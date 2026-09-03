/// <summary>Entity가 무엇인지 나타냅니다. EntityId가 속한 구간으로 정해집니다.</summary>
public enum EntityKind
{
    /// <summary>할당되지 않은 값입니다.</summary>
    Invalid = 0,

    /// <summary>플레이어 캐릭터입니다.</summary>
    Character = 1,

    /// <summary>
    /// 이 클라이언트가 모르는 구간입니다. 서버가 새 종류를 먼저 추가한 경우이며,
    /// 무시하되 연결은 유지합니다.
    /// </summary>
    Unknown = 255
}

/// <summary>
/// 서버 <c>EntityId</c> enum의 구간 정의를 클라이언트에 옮긴 것입니다.
/// </summary>
/// <remarks>
/// 서버 정의:
/// <code>
/// enum class EntityId : uint16
/// {
///     Invalid       = 0,
///     TestCharacter = 1,
///     CharacterEnd  = 999
/// };
/// </code>
///
/// EntityId는 개별 값이 아니라 <b>종류별로 나뉜 번호 공간</b>입니다. 1~999가 캐릭터
/// 몫이고, 그 위는 NPC나 월드 오브젝트처럼 나중에 붙을 종류를 위해 비어 있습니다.
/// 서버가 구간을 늘리면 <see cref="Classify"/>에 한 줄만 추가하면 됩니다.
///
/// <b>이 값들을 코드 여기저기에 직접 쓰지 마십시오.</b> 서버 enum이 바뀔 때 고칠 곳이
/// 한 군데로 모여 있어야 합니다.
/// </remarks>
public static class EntityIdRange
{
    /// <summary>할당되지 않음을 뜻합니다. 서버 <c>EntityId::Invalid</c>.</summary>
    public const ushort Invalid = 0;

    /// <summary>
    /// 캐릭터 구간의 시작입니다. 서버 enum의 <c>TestCharacter = 1</c>이 이 자리입니다 —
    /// 특정 캐릭터를 가리키는 이름이 아니라 구간의 첫 번호로 봅니다.
    /// </summary>
    public const ushort CharacterBegin = 1;

    /// <summary>캐릭터 구간의 끝입니다. 서버 <c>EntityId::CharacterEnd</c>.</summary>
    public const ushort CharacterEnd = 999;

    /// <summary>캐릭터 구간이 담을 수 있는 Entity 수입니다.</summary>
    public const int CharacterCapacity = CharacterEnd - CharacterBegin + 1;

    public static bool IsValid(ushort entityIdentifier) => entityIdentifier != Invalid;

    public static bool IsCharacter(ushort entityIdentifier) =>
        entityIdentifier >= CharacterBegin && entityIdentifier <= CharacterEnd;

    /// <summary>
    /// EntityId가 어느 종류인지 판정합니다. 새 구간이 생기면 여기에 분기를 추가합니다.
    /// </summary>
    public static EntityKind Classify(ushort entityIdentifier)
    {
        if (!IsValid(entityIdentifier)) return EntityKind.Invalid;
        if (IsCharacter(entityIdentifier)) return EntityKind.Character;
        return EntityKind.Unknown;
    }

    /// <summary>
    /// 서버가 EntityId를 실어 주기 전까지 쓰는 <b>임시</b> 규칙입니다.
    /// </summary>
    /// <remarks>
    /// PlayerId를 캐릭터 구간 안으로 접습니다. 순수 함수라 모든 클라이언트가 같은 값을
    /// 얻고, 참가자 목록 순서나 입·퇴장 이력에 좌우되지 않습니다.
    ///
    /// 목록 index를 쓰는 안은 버렸습니다 — 한 명이 나가면 뒤 사람들의 번호가 밀려
    /// 원격 캐릭터끼리 정체가 뒤바뀝니다.
    ///
    /// PlayerId가 999 차이로 겹치면 충돌합니다. 서버 <c>PlayerManager</c>가 1부터
    /// 증가시키므로 개발 중에는 나지 않지만, <b>실서버 연동 전에 반드시 걷어내야 합니다.</b>
    /// </remarks>
    public static bool TryDeriveInterimCharacterId(ulong playerIdentifier, out ushort entityIdentifier)
    {
        if (playerIdentifier == 0UL)
        {
            entityIdentifier = Invalid;
            return false;
        }

        entityIdentifier = (ushort)(CharacterBegin + (playerIdentifier - 1UL) % (ulong)CharacterCapacity);
        return true;
    }
}
