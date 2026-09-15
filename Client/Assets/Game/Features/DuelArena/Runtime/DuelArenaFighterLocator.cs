using UnityEngine;

/// <summary>
/// 참가자 라벨로 "그 사람이 지금 어디 서 있는가"를 찾습니다.
/// </summary>
/// <remarks>
/// <b>찾을 곳이 넷입니다.</b> 로컬 플레이어는 씬에 직접 서 있고, 남들은 이 클라이언트가
/// 물리 호스트인지에 따라 다른 곳에 있습니다 — 호스트면 권위 actor
/// (<see cref="HostAuthorityWorldBridge"/>), 아니면 호스트가 확정해 준 표시용 캐릭터
/// (<see cref="HostAuthorityCharacterSpawner"/>), 옛 3003/3004 경로면
/// <see cref="NetworkCharacterSpawner"/>. 결투 판정이 이 갈래를 알 필요는 없으므로
/// 여기서 한 번만 풀고 <see cref="DuelArenaBout"/>에는 좌표만 넘깁니다.
///
/// <b>못 찾으면 null 입니다.</b> "0,0,0" 같은 기본값을 돌려주면 결투 판정이 그것을
/// 장외로 읽어 멀쩡한 사람을 탈락시킵니다. 모르는 것은 모른다고 답해야 합니다
/// (<see cref="DuelArenaBout.MissingGraceSeconds"/>가 그 상태를 봐 줍니다).
///
/// 찾은 컴포넌트는 들고 있되 파괴되면 다시 찾습니다 — 씬 전환과 호스트 전환에서
/// 이들이 통째로 갈립니다.
/// </remarks>
public sealed class DuelArenaFighterLocator
{
    private HostAuthorityWorldBridge _bridge;
    private HostAuthorityCharacterSpawner _hostSpawner;
    private NetworkCharacterSpawner _legacySpawner;
    private PlayerInteractor _localPlayer;

    /// <summary>로컬 플레이어의 몸입니다. 아직 안 섰으면 null 입니다.</summary>
    public Transform LocalPlayer
    {
        get
        {
            if (_localPlayer == null)
                _localPlayer = Object.FindFirstObjectByType<PlayerInteractor>();

            return _localPlayer != null ? _localPlayer.transform : null;
        }
    }

    /// <summary>라벨이 가리키는 사람의 지금 위치입니다. 모르면 null 입니다.</summary>
    public Vector3? PositionOf(string label)
    {
        if (MatchIdentity.IsLocal(label))
        {
            Transform local = LocalPlayer;
            return local != null ? local.position : (Vector3?)null;
        }

        if (!MatchIdentity.TryParseEntityId(label, out ushort entityIdentifier)) return null;

        Transform remote = RemoteTransform(entityIdentifier);
        return remote != null ? remote.position : (Vector3?)null;
    }

    private Transform RemoteTransform(ushort entityIdentifier)
    {
        if (_bridge == null) _bridge = Object.FindFirstObjectByType<HostAuthorityWorldBridge>();
        if (_bridge != null && _bridge.TryGetActorTransform(entityIdentifier, out Transform actor))
            return actor;

        if (_hostSpawner == null)
            _hostSpawner = Object.FindFirstObjectByType<HostAuthorityCharacterSpawner>();
        if (_hostSpawner != null
            && _hostSpawner.TryGet(entityIdentifier, out HostAuthorityRemoteCharacter remote)
            && remote != null)
        {
            return remote.transform;
        }

        if (_legacySpawner == null)
            _legacySpawner = Object.FindFirstObjectByType<NetworkCharacterSpawner>();
        if (_legacySpawner != null
            && _legacySpawner.TryGet(entityIdentifier, out OnlineCharacter online)
            && online != null)
        {
            return online.transform;
        }

        return null;
    }

    /// <summary>
    /// 로컬 플레이어를 결투장 자리로 옮깁니다.
    /// </summary>
    /// <remarks>
    /// <b>남은 옮기지 않습니다.</b> 원격 캐릭터의 위치는 호스트가 확정해 보내 주는
    /// 값이라, 여기서 옮겨 봐야 다음 스냅샷에 원래 자리로 돌아갑니다. 넷이 각자 자기
    /// 캐릭터만 내려보내면 결과적으로 넷 다 결투장에 섭니다.
    ///
    /// <see cref="CharacterController"/>는 자기 위치를 스스로 관리하므로 껐다 옮기고
    /// 다시 켜야 합니다 — 그냥 <c>position</c>을 바꾸면 다음 <c>Move</c>에서 되돌아갑니다
    /// (<see cref="TeleportPad"/>와 같은 이유).
    /// </remarks>
    public bool MoveLocalPlayerTo(Vector3 destination)
    {
        Transform local = LocalPlayer;
        if (local == null) return false;

        var controller = local.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        local.position = destination;
        if (controller != null) controller.enabled = true;

        return true;
    }
}
