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
    /// 세 경우를 가릅니다.
    /// <list type="bullet">
    /// <item>권위 호스트 — 방 전원을 옮깁니다. bridge의 액터에는 호스트 자신도 들어
    /// 있으므로 호스트도 함께 비켜납니다.</item>
    /// <item>게스트 — <b>아무것도 하지 않습니다.</b> 위치는 호스트 권위이고, 스스로
    /// 옮기면 다음 snapshot이 그것을 오차로 보고 원래 자리로 끌고 갑니다.</item>
    /// <item>오프라인 — 로컬 플레이어를 직접 옮깁니다. 스냅샷을 보내는 쪽이 없어
    /// 권위와 충돌하지 않습니다.</item>
    /// </list>
    ///
    /// <b>오프라인을 <c>bridge == null</c>로 가리면 안 됩니다.</b> 오프라인 인게임 씬에도
    /// 브리지 컴포넌트는 붙어 있고(<c>IsLocalAuthorityHost=false</c>, 액터 0), 그것을
    /// 게스트로 오인하면 아무도 비켜나지 않은 채 벽이 섭니다. 방에 붙어 있는지는 호출자가
    /// 아는 <paramref name="networkControlled"/>로만 알 수 있습니다.
    /// </remarks>
    /// <param name="networkControlled">서버가 페이즈를 모는 세션인지입니다.
    /// <c>PhaseController.NetworkControlled</c>를 그대로 넘깁니다.</param>
    public static int ClearFootprint(
        HostAuthorityWorldBridge bridge, EvaluationGalleryConfig config,
        bool networkControlled)
    {
        if (config == null) return 0;

        if (bridge != null && bridge.IsLocalAuthorityHost) return ClearHostActors(bridge, config);

        // 방에 붙어 있는데 권위 호스트가 아니면 게스트입니다. 손대지 않습니다.
        if (networkControlled) return 0;

        return ClearLocalPlayer(config);
    }

    private static int ClearHostActors(
        HostAuthorityWorldBridge bridge, EvaluationGalleryConfig config)
    {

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

    /// <summary>
    /// 오프라인 전용 경로입니다. 로컬 플레이어 하나만 옮깁니다.
    /// </summary>
    /// <remarks>
    /// <b><see cref="CharacterController"/>를 껐다 켜야 합니다.</b> 자기 위치를 스스로
    /// 관리해서, 그냥 <c>position</c>을 바꾸면 다음 <c>Move</c>에서 원래 자리로
    /// 되돌아갑니다 (<see cref="TeleportPad"/>에 같은 설명이 있습니다).
    ///
    /// 이 경로가 없으면 오프라인에서는 아무도 비켜나지 않은 채 전시 벽이 그대로 서서,
    /// 원점에 있던 로컬 플레이어가 벽 안에 갇힙니다 — 갤러리를 상설로 두었던 원래
    /// 이유가 그것이었습니다.
    /// </remarks>
    private static int ClearLocalPlayer(EvaluationGalleryConfig config)
    {
        PlayerInteractor interactor = Object.FindFirstObjectByType<PlayerInteractor>();
        if (interactor == null) return 0;

        Transform player = interactor.transform;
        if (!config.IsInsideClearance(player.position)) return 0;

        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.SetPositionAndRotation(
            config.ResolveClearancePosition(player.position),
            Quaternion.Euler(0f, config.ClearanceYaw, 0f));
        if (controller != null) controller.enabled = true;

        Physics.SyncTransforms();
        return 1;
    }
}
