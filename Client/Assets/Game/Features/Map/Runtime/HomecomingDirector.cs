using UnityEngine;

/// <summary>
/// 확정된 페이즈 전환에서 전원을 각자의 집으로 돌려보냅니다 (S15P21D204-422 귀가).
///
/// <b>호스트에서만 돕니다.</b> 위치는 호스트 권위이고, 클라이언트가 스스로 자기를 옮기면
/// 다음 snapshot이 그것을 오차로 보고 원래 자리로 끌고 갑니다. 호스트가 권위 위치를 바꾸고
/// <c>Teleport</c>로 표시하면, 받는 쪽은 이미 있는 경로가 알아서 스냅합니다
/// (<see cref="HostAuthorityLocalCharacter"/>는 보정 offset을 버리고,
/// <see cref="HostAuthorityRemoteCharacter"/>는 보간을 건너뜁니다).
///
/// 자리는 <see cref="WorldLayoutPresenter"/>가 들고 있는 확정 Layout에서 가져옵니다.
/// 여기서 다시 계산하지 않는 이유는 <see cref="HomeBinding"/> 머리말과 같습니다 — 각자
/// 계산하면 "내 집이 남의 집"이 됩니다.
/// </summary>
public static class HomecomingDirector
{

    /// <summary>
    /// 확정 Layout의 주인들을 각자 집 앞으로 옮깁니다. 옮긴 인원 수를 돌려줍니다.
    /// </summary>
    /// <remarks>
    /// 주인 없는 자리는 건너뜁니다. 라벨은 있는데 액터가 아직 없는 자리도 건너뜁니다 —
    /// Entity 생성과 페이즈 전환은 순서가 보장되지 않으므로(트러블슈팅 유형 4),
    /// 없으면 실패로 보지 않고 그냥 두는 편이 안전합니다.
    /// </remarks>
    public static int SendEveryoneHome(HostAuthorityWorldBridge bridge)
    {
        if (bridge == null || !bridge.IsLocalAuthorityHost) return 0;

        WorldLayout layout = WorldLayoutPresenter.Current;
        if (layout == null)
        {
            LogPrinter.LogWarning("[귀가] 확정 Layout이 없어 귀가를 건너뜁니다.");
            return 0;
        }

        int moved = 0;
        for (int i = 0; i < layout.Bindings.Count; i++)
        {
            HomeBinding binding = layout.Bindings[i];
            if (!binding.HasOwner) continue;

            // 라벨은 ushort EntityId로 만들어지지만 액터 조회는 uint입니다
            // (MatchIdentity.LabelFor ↔ HostAuthoritativeCharacter.EntityIdentifier).
            if (!MatchIdentity.TryParseEntityId(binding.OwnerLabel, out ushort entityIdentifier))
                continue;

            if (!bridge.TryGetActor(entityIdentifier, out HostAuthoritativeCharacter actor))
                continue;

            ResolveDoorstep(binding, out Vector3 position, out float yaw);
            actor.TeleportTo(position, yaw);
            moved++;
        }

        return moved;
    }

    /// <summary>
    /// 문 앞 자리와 바라볼 방향을 정합니다.
    ///
    /// <b>집의 정면은 마을 중심 쪽입니다.</b> <see cref="WorldLayoutBuilder"/>가 집을
    /// <c>LookOutward</c>로 세우기 때문에 <c>HouseRotation * Vector3.forward</c>는
    /// 중심의 <b>반대쪽</b>을 가리킵니다 — 그쪽으로 옮기면 집 뒤·집 안으로 들어갑니다.
    /// 문 앞은 <b>중심 쪽</b>이고, 거리는 마을 길이 멈추는 자리와 같은
    /// <see cref="VillagePaths.HouseStopDistance"/>입니다.
    ///
    /// 캐릭터는 <b>마을 중심을 보고</b> 섭니다. 집에서 막 나온 자세라야 그대로 걸어
    /// 나갈 수 있습니다 — 밤에 남의 집으로 가야 하는데 벽을 보고 서 있으면 안 됩니다.
    ///
    /// 높이는 집 pose의 것을 그대로 씁니다. 링 좌표는 y=0이고
    /// (<see cref="MapLayoutConfig.PositionOnRing"/>), 이는 최초 스폰
    /// (<see cref="NetworkCharacterSpawner.DefaultSpawnPoint"/>)과 같은 규약이라
    /// CharacterController가 지면에 정확히 섭니다.
    /// </summary>
    private static void ResolveDoorstep(
        HomeBinding binding, out Vector3 position, out float yaw)
    {
        Vector3 outward = binding.HouseRotation * Vector3.forward;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.0001f) outward = Vector3.forward;
        outward.Normalize();

        Vector3 towardVillage = -outward;

        position = binding.HousePosition + towardVillage * VillagePaths.HouseStopDistance;
        position.y = binding.HousePosition.y;
        yaw = Quaternion.LookRotation(towardVillage, Vector3.up).eulerAngles.y;
    }
}
