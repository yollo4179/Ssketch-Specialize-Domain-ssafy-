using UnityEngine;

/// <summary>
/// 결투장 아래로 떨어진 로컬 플레이어를 원판 위로 돌려놓습니다.
/// </summary>
/// <remarks>
/// <b>결투가 아닐 때만 받습니다.</b> 결투장은 노선표(<c>duelarena</c>)로 걸어 내려올 수
/// 있는데, 원판은 둘레가 낭떠러지고 그 아래에는 아무 바닥도 없습니다. 받아 주는 것이
/// 없으면 구경하러 내려온 사람이 <b>무한히 떨어집니다</b> — 죽지도 돌아오지도 못합니다.
///
/// 반대로 <b>결투 중에는 이 그물을 걷습니다</b>(<see cref="DuelArenaStage"/>가 승강장과
/// 함께 끕니다). 떨어진 사람을 다시 원판에 올려놓으면 장외패가 성립하지 않고, 이미
/// 탈락한 사람이 남은 사람을 밀 수 있게 됩니다. 결투 중에 원판을 벗어나는 길은
/// <b>장외뿐</b>이어야 합니다.
///
/// 로컬 플레이어만 옮깁니다. 원격 캐릭터의 위치는 호스트가 확정하므로 여기서 옮겨도
/// 다음 스냅샷에 되돌아갑니다 — 각자의 클라이언트가 자기 몫을 받습니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class DuelArenaFallCatcher : MonoBehaviour
{
    private Vector3 _returnPoint;

    public void Configure(Vector3 returnPoint)
    {
        _returnPoint = returnPoint;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null) return;

        // 로컬 플레이어인지 판정하는 근거입니다 — 조종되는 캐릭터에만 붙어 있습니다.
        var interactor = other.GetComponentInParent<PlayerInteractor>();
        if (interactor == null) return;

        Transform player = interactor.transform;

        // CharacterController 는 자기 위치를 스스로 관리하므로 껐다 옮기고 다시 켭니다
        // (TeleportPad 와 같은 이유).
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.position = _returnPoint;
        if (controller != null) controller.enabled = true;

        LogPrinter.Log(LogTag.DuelArena, "[DuelArena] 결투장 아래로 떨어져 원판 위로 돌려놓았습니다.");
    }
}
