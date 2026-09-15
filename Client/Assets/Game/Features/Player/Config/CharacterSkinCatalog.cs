using System;
using UnityEngine;

/// <summary>스킨 번호 하나가 고르는 캐릭터입니다.</summary>
[Serializable]
public sealed class CharacterSkinDefinition
{
    [Tooltip("이 스킨이 세울 캐릭터입니다. 부품 구성이 LOCAL_PLAYER 계열과 같아야 합니다 — "
        + "CharacterRig·PlayerInputReader·CharacterMotor·CameraTarget 이 없으면 무대가 서지 않습니다.")]
    [SerializeField] private ePrefabId _characterPrefab = ePrefabId.LOCAL_PLAYER_PIG;

    [Tooltip("대기실 명단에 보일 이름입니다.")]
    [SerializeField] private string _displayName = string.Empty;

    public ePrefabId CharacterPrefab => _characterPrefab;
    public string DisplayName => _displayName;
}

/// <summary>
/// 방 스킨 번호(1019/1023 의 <c>skinIdentifier</c>)를 캐릭터 프리팹으로 옮기는 표입니다.
/// </summary>
/// <remarks>
/// 서버는 이 번호를 <b>검증하지 않습니다</b> — <c>Player::m_skinIdentifier</c> 에 그대로
/// 담아 두었다가 1023 으로 중계할 뿐이라 어떤 <c>uint32</c> 든 도착할 수 있습니다. 그래서
/// 의미는 전적으로 클라이언트가 정하고, 표 밖의 값은 여기서 접습니다.
///
/// 표의 <b>순서가 곧 스킨 번호</b>입니다. 중간에 항목을 끼워 넣으면 이미 그 번호를 고른
/// 사람의 캐릭터가 바뀌므로, 새 캐릭터는 뒤에 붙이십시오.
/// </remarks>
[CreateAssetMenu(
    fileName = "CharacterSkinCatalog",
    menuName = "Game/Player/Character Skin Catalog")]
public sealed class CharacterSkinCatalog : ScriptableObject
{
    [SerializeField] private CharacterSkinDefinition[] _skins = Array.Empty<CharacterSkinDefinition>();

    public int Count => _skins.Length;

    /// <summary>
    /// 스킨 번호를 캐릭터로 옮깁니다. 표가 비어 있으면 <see cref="ePrefabId.NONE"/> 을
    /// 돌려주니, 부르는 쪽은 자기 기본 캐릭터로 물러나면 됩니다.
    /// </summary>
    public ePrefabId Resolve(uint skinIdentifier)
    {
        if (_skins.Length == 0) return ePrefabId.NONE;
        return _skins[ClampIndex(skinIdentifier)].CharacterPrefab;
    }

    /// <summary>
    /// 캐릭터를 스킨 번호로 되돌립니다. 표에 없으면 false 입니다.
    /// </summary>
    /// <remarks>
    /// <see cref="Resolve"/> 의 반대 방향입니다. 거울처럼 <b>캐릭터를 먼저 고르는</b>
    /// 장치가 필요로 합니다 — 거울은 자기가 맡은 캐릭터를 알고 있고, 그것을 방에 알리려면
    /// 번호로 바꿔야 합니다.
    ///
    /// 같은 캐릭터가 표에 두 번 들어 있으면 <b>앞의 번호</b>를 돌려줍니다. 뒤엣것을
    /// 고르면 같은 모습인데 번호만 다른 상태가 되어, 명단 이름이 엉뚱하게 보입니다.
    /// </remarks>
    public bool TryResolveIdentifier(ePrefabId characterPrefab, out uint skinIdentifier)
    {
        skinIdentifier = 0u;
        if (characterPrefab == ePrefabId.NONE) return false;

        for (int index = 0; index < _skins.Length; index++)
        {
            if (_skins[index] == null || _skins[index].CharacterPrefab != characterPrefab) continue;

            skinIdentifier = (uint)index;
            return true;
        }

        return false;
    }

    /// <summary>명단에 보일 이름입니다. 이름을 비워 두면 번호로 보여 줍니다.</summary>
    public string DisplayName(uint skinIdentifier)
    {
        if (_skins.Length == 0) return $"스킨 {skinIdentifier}";

        string name = _skins[ClampIndex(skinIdentifier)].DisplayName;
        return string.IsNullOrWhiteSpace(name) ? $"스킨 {skinIdentifier}" : name;
    }

    /// <summary>
    /// 표 안에서 앞뒤로 한 칸 돌립니다. 끝에서 반대편으로 넘어갑니다 — 목록이 다섯인데
    /// 번호만 끝없이 올라가면 고를 수 없는 스킨이 생깁니다.
    /// </summary>
    public uint Step(uint skinIdentifier, int direction)
    {
        if (_skins.Length == 0) return 0u;

        int count = _skins.Length;
        int next = (ClampIndex(skinIdentifier) + direction) % count;
        if (next < 0) next += count;
        return (uint)next;
    }

    /// <summary>표 밖의 번호는 0번으로 봅니다. 아무도 안 보이는 것보다 낫습니다.</summary>
    private int ClampIndex(uint skinIdentifier) =>
        skinIdentifier < (uint)_skins.Length ? (int)skinIdentifier : 0;
}
