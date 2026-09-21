using UnityEngine;

/// <summary>
/// 화면에 생성된 캐릭터 오브젝트와 서버의 플레이어 정보를 연결합니다.
/// PlayerId는 로그인 단위 식별자이고, EntityId는 현재 방 안에서 캐릭터를 가리키는 식별자입니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerObjectIdentity : MonoBehaviour
{
    public ulong PlayerIdentifier { get; private set; }
    public ushort EntityIdentifier { get; private set; }
    public string Nickname { get; private set; } = string.Empty;

    public void Configure(RoomPlayer player)
    {
        if (player == null) throw new System.ArgumentNullException(nameof(player));

        PlayerIdentifier = player.Id;
        EntityIdentifier = player.EntityIdentifier;
        Nickname = player.Nickname ?? string.Empty;
    }
}
