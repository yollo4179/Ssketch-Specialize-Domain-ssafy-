using UnityEngine;

/// <summary>
/// 평가 갤러리를 세우기 직전에, 그 자리에 서 있는 사람을 바깥으로 내보냅니다.
///
/// <b>호스트에서만 돕니다.</b> 위치는 호스트 권위이고, 클라이언트가 스스로 자기를 옮기면
/// 다음 snapshot이 그것을 오차로 보고 원래 자리로 끌고 갑니다
/// (<see cref="HomecomingDirector"/> 머리말과 같은 이유입니다). 호스트가 권위 위치를
/// 바꾸고 <c>Teleport</c>로 표시하면 받는 쪽은 이미 있는 경로가 알아서 스냅합니다.
///
/// <b>왜 이것이 필요한가</b> — 갤러리는 원래 씬 시작에 세워 두는 상설물이었습니다. 평가
/// 때만 세우면 광장이 낮과 밤에 비지만, 대신 <b>전시 벽이 생기는 순간 그 자리에 서 있던
/// 사람이 벽에 갇힙니다.</b> 그 하나 때문에 상설로 두었던 것이라, 평가 때만 세우려면
/// 비우는 일을 누군가는 해야 합니다. 이 클래스가 그 일입니다.
/// </summary>
public static class GalleryClearanceDirector
{
    /// <summary>
    /// 갤러리가 설 자리에 있는 사람을 모두 소파 뒤로 내보냅니다. 옮긴 인원 수를
    /// 돌려줍니다.
    /// </summary>
    /// <remarks>
    /// 호스트가 아니거나 bridge·config가 없으면 아무것도 하지 않고 0을 돌려줍니다 —
    /// 로컬 전용 씬과 단독 테스트에서도 페이즈 흐름은 그대로 돌아야 합니다.
    /// </remarks>
    public static int ClearFootprint(
        HostAuthorityWorldBridge bridge, EvaluationGalleryConfig config)
    {
        if (bridge == null || !bridge.IsLocalAuthorityHost) return 0;
        if (config == null) return 0;

        int moved = 0;
        foreach (HostAuthoritativeCharacter actor in bridge.Actors)
        {
            if (actor == null) continue;

            Vector3 position = actor.CaptureMotorState().Position;
            if (!config.IsInsideClearance(position)) continue;

            actor.TeleportTo(config.ResolveClearancePosition(position), config.ClearanceYaw);
            moved++;
        }

        return moved;
    }
}
